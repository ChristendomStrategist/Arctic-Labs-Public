"""Decode Godot 4.7 binary-token GDScript (.gdc, tokenizer version 101) back to readable source.

Reverse-engineering aid only: output goes to decompiled/ (gitignored), never shipped.
Needs 7-Zip 24+ for zstd (C:\\Program Files\\7-Zip\\7z.exe).

Usage:
    py tools/gdc.py <file.gdc|dir> [outdir]
"""
import os
import struct
import subprocess
import sys
import tempfile

SEVENZIP = r"C:\Program Files\7-Zip\7z.exe"

TOKENS = """EMPTY ANNOTATION IDENTIFIER LITERAL
< <= > >= == !=
and or not && || !
& | ~ ^ << >>
+ - * ** / %
= += -= *= **= /= %= <<= >>= &= |= ^=
if elif else for while break continue pass return match when
as assert await breakpoint class class_name const enum extends func in is namespace preload self signal static super trait var void yield
[ ] { } ( ) , ; . .. ... : $ -> _
NEWLINE INDENT DEDENT
PI TAU INF NAN
VCS_CONFLICT_MARKER ` ?
ERROR EOF""".split()


def zstd_decompress(data):
    with tempfile.TemporaryDirectory() as td:
        src = os.path.join(td, "x.zst")
        with open(src, "wb") as f:
            f.write(data)
        subprocess.run([SEVENZIP, "e", "-y", "-o" + td, src], check=True, capture_output=True)
        with open(os.path.join(td, "x"), "rb") as f:
            return f.read()


class Reader:
    def __init__(self, d, pos=0):
        self.d, self.pos = d, pos

    def u32(self):
        v = struct.unpack_from("<I", self.d, self.pos)[0]
        self.pos += 4
        return v

    def i32(self):
        v = struct.unpack_from("<i", self.d, self.pos)[0]
        self.pos += 4
        return v

    def i64(self):
        v = struct.unpack_from("<q", self.d, self.pos)[0]
        self.pos += 8
        return v

    def f32(self):
        v = struct.unpack_from("<f", self.d, self.pos)[0]
        self.pos += 4
        return v

    def f64(self):
        v = struct.unpack_from("<d", self.d, self.pos)[0]
        self.pos += 8
        return v

    def string(self):
        n = self.u32()
        s = self.d[self.pos:self.pos + n].decode("utf-8", "replace")
        self.pos += n + ((4 - n % 4) % 4)
        return s


def variant(r):
    head = r.u32()
    t, flags = head & 0xFFFF, head >> 16
    f64 = flags & 1
    if t == 0:
        return "null"
    if t == 1:
        return "true" if r.u32() else "false"
    if t == 2:
        return str(r.i64() if f64 else r.i32())
    if t == 3:
        v = r.f64() if f64 else r.f32()
        return repr(float(v))
    if t == 4:
        return '"' + r.string().replace("\\", "\\\\").replace("\n", "\\n").replace('"', '\\"') + '"'
    if t in (5, 6):  # Vector2 / Vector2i
        a = [r.f64() if (f64 and t == 5) else (r.f32() if t == 5 else r.i32()) for _ in range(2)]
        return f"Vector2{'i' if t == 6 else ''}({a[0]}, {a[1]})"
    if t in (7, 8):
        a = [r.f64() if (f64 and t == 7) else (r.f32() if t == 7 else r.i32()) for _ in range(4)]
        return f"Rect2({', '.join(map(str, a))})"
    if t in (9, 10):
        a = [r.f64() if (f64 and t == 9) else (r.f32() if t == 9 else r.i32()) for _ in range(3)]
        return f"Vector3({', '.join(map(str, a))})"
    if t == 20:
        a = [r.f32() for _ in range(4)]
        return f"Color({', '.join(f'{x:.3f}' for x in a)})"
    if t == 21:
        return '&"' + r.string() + '"'
    if t == 22:
        # NodePath: new format has high bit set on name count
        n = r.u32()
        if n & 0x80000000:
            sub = r.u32()
            fl = r.u32()
            names = [r.string() for _ in range((n & 0x7FFFFFFF) + sub)]
            return '^"' + "/".join(names) + '"'
        return '^"<old nodepath>"'
    if t == 27:
        n = r.u32() & 0x7FFFFFFF
        items = [f"{variant(r)}: {variant(r)}" for _ in range(n)]
        return "{" + ", ".join(items) + "}"
    if t == 28:
        n = r.u32() & 0x7FFFFFFF
        return "[" + ", ".join(variant(r) for _ in range(n)) + "]"
    if t == 34:
        n = r.u32()
        return "PackedStringArray(" + ", ".join('"' + r.string() + '"' for _ in range(n)) + ")"
    raise ValueError(f"variant type {t} flags {flags} at {r.pos}")


def decode(path):
    raw = open(path, "rb").read()
    assert raw[:4] == b"GDSC", path
    version, size = struct.unpack_from("<II", raw, 4)
    data = zstd_decompress(raw[12:]) if size else raw[12:]
    r = Reader(data)
    n_id, n_const, n_lines, n_tokens = r.u32(), r.u32(), r.u32(), r.u32()
    ids = []
    for _ in range(n_id):
        n = r.u32()
        chars = []
        for _ in range(n):
            b = bytes(x ^ 0xB6 for x in data[r.pos:r.pos + 4])
            r.pos += 4
            chars.append(chr(struct.unpack("<I", b)[0]))
        ids.append("".join(chars))
    consts = [variant(r) for _ in range(n_const)]
    lines = {}
    for _ in range(n_lines):
        k = r.u32()
        lines[k] = r.u32()
    cols = {}
    for _ in range(n_lines):
        k = r.u32()
        cols[k] = r.u32()
    # NEWLINE/INDENT/DEDENT are not stored; a token that starts a source line is keyed in
    # both maps (token index -> line, token index -> 1-based column, tabs counting 1).
    toks = []
    for i in range(n_tokens):
        b = data[r.pos]
        if b & 0x80:
            tok = struct.unpack_from("<I", data, r.pos)[0] & ~0x80
            r.pos += 4
        else:
            tok = b
            r.pos += 1
        r.pos += 4  # start line of the token
        ttype = tok & 0xFF
        idx = tok >> 8
        name = TOKENS[ttype] if ttype < len(TOKENS) else f"<T{ttype}>"
        if name in ("IDENTIFIER",):
            text = ids[idx]
        elif name == "ANNOTATION":
            text = ids[idx]
        elif name in ("LITERAL", "ERROR"):
            text = consts[idx]
        else:
            text = name
        if i in cols or i == 0:
            toks.append(("NEWLINE", "NEWLINE"))
            toks.append(("SETINDENT", max(0, cols.get(i, 1) - 1)))
        toks.append((name, text))
    return render(toks), (version, r.pos, len(data))


def render(toks):
    out = []
    indent = 0
    line = []
    no_space_before = {")", "]", "}", ",", ".", ":", "(", "["}
    no_space_after = {"(", "[", "{", ".", "$", "!", "~", "@"}
    prev = None
    for name, text in toks:
        if name == "NEWLINE":
            if line:
                out.append("\t" * indent + "".join(line))
            line = []
            prev = None
            continue
        if name == "SETINDENT":
            indent = text
            continue
        if name == "INDENT":
            indent += 1
            continue
        if name == "DEDENT":
            indent -= 1
            continue
        if name == "EOF":
            break
        if name == "ANNOTATION":
            text = text if text.startswith("@") else "@" + text
        if line and prev is not None:
            if text in no_space_before or prev in no_space_after:
                if text == "(" and prev in ("if", "elif", "while", "and", "or", "not", "return", "in", "=", "==", ",", "+", "-", "*", "/"):
                    line.append(" ")
                pass
            elif text == "-" and prev in ("(", "[", ",", "=", "return"):
                line.append(" ")
            else:
                line.append(" ")
        if name == "PERIOD":
            pass
        line.append(text)
        prev = text
    if line:
        out.append("\t" * indent + "".join(line))
    return "\n".join(out) + "\n"


def main():
    src = sys.argv[1]
    outdir = sys.argv[2] if len(sys.argv) > 2 else None
    files = []
    if os.path.isdir(src):
        for root, _, names in os.walk(src):
            for n in names:
                if n.endswith(".gdc"):
                    files.append(os.path.join(root, n))
    else:
        files = [src]
    for f in files:
        try:
            text, info = decode(f)
        except Exception as e:  # keep going on odd files
            print(f"FAIL {f}: {e}")
            continue
        if info[1] != info[2]:
            print(f"WARN {f}: consumed {info[1]} of {info[2]} bytes")
        if outdir:
            rel = os.path.relpath(f, src if os.path.isdir(src) else os.path.dirname(f))
            dst = os.path.join(outdir, rel[:-4] + ".gd")
            os.makedirs(os.path.dirname(dst), exist_ok=True)
            with open(dst, "w", encoding="utf-8") as o:
                o.write(text)
        else:
            sys.stdout.write(text)
    if outdir:
        print(f"decoded {len(files)} files")


if __name__ == "__main__":
    main()
