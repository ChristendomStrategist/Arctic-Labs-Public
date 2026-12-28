"""Extract the game's MSVC RTTI: every vtable's RVA and the C++ class it belongs to.

Star Traders: Frontiers is a native cocos2d-x 2.x game compiled with MSVC, so
every polymorphic object starts with a vtable pointer, and each vtable is
preceded by a "complete object locator" that names the class. The companion app
reads a live object's vtable pointer, subtracts the game's load base, and looks
the RVA up in this map to learn the object's exact class ("STNewGame",
"CCLabelBMFont", ...). That is how every screen and widget is identified.

This regenerates two resources embedded into the app. Re-run after a game update:

    py tools/gen_rtti_map.py

  * rtti_vtables.tsv : vtableRVA<TAB>classOffset<TAB>demangledName
        maps a live object's vtable pointer (rebased) to its class.
  * rtti_bases.tsv   : className<TAB>ancestor1;ancestor2;...
        every base class of a class, so the app can ask "is this a CCScene /
        CCMenuItem / CCLabelBMFont?" without hardcoding class names.

It reads the installed exe directly (no game dependencies needed) via `pefile`.
"""
import os
import re
import struct
import sys

try:
    import pefile
except ImportError:
    sys.exit("pip install pefile")

EXE = os.environ.get(
    "STF_EXE",
    r"C:\Program Files (x86)\Steam\steamapps\common\Star Traders Frontiers\StarTradersFrontiers.exe",
)
HERE = os.path.dirname(__file__)
OUT = os.path.normpath(os.path.join(HERE, "..", "src", "VoiceOfTheFrontiers", "Game", "rtti_vtables.tsv"))
OUT_BASES = os.path.normpath(os.path.join(HERE, "..", "src", "VoiceOfTheFrontiers", "Game", "rtti_bases.tsv"))


def demangle(mangled):
    """.?AVFoo@ns@@ -> ns::Foo (plain classes only; templates kept mangled)."""
    body = mangled[4:-2]
    if "?$" in body or "@?" in body:
        return body
    parts = [p for p in body.split("@") if p]
    return "::".join(reversed(parts))


def main():
    pe = pefile.PE(EXE, fast_load=True)
    base = pe.OPTIONAL_HEADER.ImageBase
    img = pe.get_memory_mapped_image()

    def section(name):
        for s in pe.sections:
            if s.Name.rstrip(b"\0").decode() == name:
                return s.VirtualAddress, s.VirtualAddress + max(s.Misc_VirtualSize, s.SizeOfRawData)
        raise KeyError(name)

    text_lo, text_hi = section(".text")
    rdata_lo, rdata_hi = section(".rdata")
    data_lo, data_hi = section(".data")

    def u32(rva):
        return struct.unpack_from("<I", img, rva)[0]

    # 1. Type descriptors: [vfptr][spare][mangled name ".?AV...@@\0"]; name at +8.
    tds = {}
    for m in re.finditer(rb"\.\?A[VU][^\x00]{1,500}?@@\x00", img):
        name_rva = m.start()
        td_rva = name_rva - 8
        if data_lo <= td_rva < data_hi or rdata_lo <= td_rva < rdata_hi:
            tds[td_rva] = m.group()[:-1].decode("latin1")

    def rdata_ok(va):
        return rdata_lo <= va - base < rdata_hi

    def ancestors_of(pchd):
        """Demangled ancestor names from a Class Hierarchy Descriptor VA (self first)."""
        chd = pchd - base
        if not (0 <= chd < len(img) - 16):
            return []
        _sig, _attr, num, pbase = struct.unpack_from("<IIII", img, chd)
        if not rdata_ok(pbase) or num == 0 or num > 200:
            return []
        arr = pbase - base
        out = []
        for i in range(num):
            pbcd = u32(arr + 4 * i)
            if not rdata_ok(pbcd):
                continue
            ptd = u32(pbcd - base)  # first field of a Base Class Descriptor is the type descriptor
            td = ptd - base
            if td in tds:
                out.append(demangle(tds[td]))
        return out

    # 2. Complete object locators in .rdata: sig, offset, cdOffset, pTypeDescr, pClassHier.
    col_at = {}
    bases = {}
    for rva in range(rdata_lo, rdata_hi - 20, 4):
        sig, off, _cd, ptd, pch = struct.unpack_from("<IIIII", img, rva)
        if sig != 0:
            continue
        td = ptd - base
        if td in tds and rdata_ok(pch):
            name = demangle(tds[td])
            col_at[base + rva] = (off, name)
            if name not in bases:
                anc = ancestors_of(pch)
                if anc:
                    bases[name] = anc

    # 3. Vtables: a .rdata dword pointing at a COL; the vtable starts just after it.
    rows = []
    for rva in range(rdata_lo, rdata_hi - 4, 4):
        col = col_at.get(u32(rva))
        if col is None:
            continue
        rows.append((rva + 4, col[0], col[1]))

    rows.sort(key=lambda r: (r[2], r[1]))
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        for vt, off, name in rows:
            f.write("%08X\t%d\t%s\n" % (vt, off, name))

    with open(OUT_BASES, "w", encoding="utf-8", newline="\n") as f:
        for name in sorted(bases):
            f.write("%s\t%s\n" % (name, ";".join(bases[name])))

    print("wrote %d vtables for %d classes -> %s" % (len(rows), len({r[2] for r in rows}), OUT))
    print("wrote %d class hierarchies -> %s" % (len(bases), OUT_BASES))


if __name__ == "__main__":
    main()
