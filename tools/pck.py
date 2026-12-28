"""Minimal Godot 4 PCK reader: list and extract files (for reverse engineering only).

Usage:
    py tools/pck.py list <pck> [substring]
    py tools/pck.py extract <pck> <outdir> <regex>

Extracted game files go under decompiled/ (gitignored) and are never shipped.
"""
import os
import re
import struct
import sys


def read_index(path):
    with open(path, "rb") as f:
        magic = f.read(4)
        if magic != b"GDPC":
            raise SystemExit(f"not a PCK: {magic!r}")
        pack_ver, major, minor, patch = struct.unpack("<4I", f.read(16))
        flags = 0
        file_base = 0
        if pack_ver >= 2:
            flags, file_base = struct.unpack("<IQ", f.read(12))
        if pack_ver >= 3:
            dir_offset = struct.unpack("<Q", f.read(8))[0]
        f.read(16 * 4)  # reserved
        if pack_ver >= 3:
            f.seek(file_base + dir_offset if False else dir_offset)
        count = struct.unpack("<I", f.read(4))[0]
        entries = []
        for _ in range(count):
            n = struct.unpack("<I", f.read(4))[0]
            name = f.read(n).rstrip(b"\0").decode("utf-8")
            ofs, size = struct.unpack("<QQ", f.read(16))
            md5 = f.read(16)
            eflags = struct.unpack("<I", f.read(4))[0] if pack_ver >= 2 else 0
            entries.append((name, file_base + ofs, size, eflags))
        return (pack_ver, major, minor, patch, flags), entries


def main():
    cmd, pck = sys.argv[1], sys.argv[2]
    header, entries = read_index(pck)
    if cmd == "list":
        sub = sys.argv[3] if len(sys.argv) > 3 else ""
        print(f"# pack_ver={header[0]} godot={header[1]}.{header[2]}.{header[3]} flags={header[4]} files={len(entries)}")
        for name, ofs, size, eflags in entries:
            if sub in name:
                print(f"{size:>10} {eflags} {name}")
    elif cmd == "extract":
        outdir, pattern = sys.argv[3], re.compile(sys.argv[4])
        n = 0
        with open(pck, "rb") as f:
            for name, ofs, size, eflags in entries:
                if not pattern.search(name):
                    continue
                if eflags & 1:
                    print(f"skip encrypted {name}")
                    continue
                rel = name.replace("res://", "").lstrip("/")
                dst = os.path.join(outdir, rel)
                os.makedirs(os.path.dirname(dst), exist_ok=True)
                f.seek(ofs)
                with open(dst, "wb") as o:
                    o.write(f.read(size))
                n += 1
        print(f"extracted {n} files")


if __name__ == "__main__":
    main()
