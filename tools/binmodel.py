"""Load a 32-bit MinGW PE with its COFF symbols: functions, data symbols, imports,
strings, and an annotated capstone disassembler. Shared by the report writers."""
import bisect
import struct

import capstone
from capstone import x86
import pefile

from demangle import demangle

SDL_PREFIXES = ('_SDL_', '_WIN_', '_RAWINPUT_', '_HIDAPI_', '_D3D_', '_D3D11_', '_D3D12_',
                '_GL_', '_GLES2_', '_SW_', '_VULKAN_', '_GPU_', '_Blit')


def printable(ch):
    return ch.isprintable() or ch in '\t\n\r'


class Binary:
    def __init__(self, path):
        self.path = path
        self.pe = pe = pefile.PE(path)
        self.data = bytes(pe.__data__)
        self.base = pe.OPTIONAL_HEADER.ImageBase
        self.sections = []
        fh = pe.FILE_HEADER
        strtab = fh.PointerToSymbolTable + fh.NumberOfSymbols * 18
        for s in pe.sections:
            raw = s.Name.rstrip(b'\0').decode()
            if raw.startswith('/') and fh.PointerToSymbolTable:
                off = strtab + int(raw[1:])
                raw = self.data[off:self.data.index(b'\0', off)].decode()
            start = self.base + s.VirtualAddress
            self.sections.append((raw, start, start + max(s.Misc_VirtualSize, s.SizeOfRawData), s))
        self.text = next(x for x in self.sections if x[0] == '.text')
        self.image_end = max(x[2] for x in self.sections)

        # imports: IAT slot -> "dll!name"
        self.iat = {}
        for imp in getattr(pe, 'DIRECTORY_ENTRY_IMPORT', []):
            dll = imp.dll.decode(errors='replace')
            for i in imp.imports:
                nm = i.name.decode(errors='replace') if i.name else f'#{i.ordinal}'
                self.iat[i.address] = f'{dll}!{nm}'
        self.exports = {}
        if hasattr(pe, 'DIRECTORY_ENTRY_EXPORT'):
            for s in pe.DIRECTORY_ENTRY_EXPORT.symbols:
                if s.name:
                    self.exports[self.base + s.address] = s.name.decode(errors='replace')

        self._load_symbols(fh, strtab)
        self.str_cache = {}

    # ---- symbols ---------------------------------------------------------
    def _load_symbols(self, fh, strtab):
        funcs, datas = {}, {}
        i = 0
        while i < fh.NumberOfSymbols:
            off = fh.PointerToSymbolTable + i * 18
            name8, value, secnum, typ, sclass, naux = struct.unpack('<8sIhHBB', self.data[off:off + 18])
            i += 1 + naux
            if name8[:4] == b'\0\0\0\0':
                so = strtab + struct.unpack('<I', name8[4:])[0]
                name = self.data[so:self.data.index(b'\0', so)].decode(errors='replace')
            else:
                name = name8.rstrip(b'\0').decode(errors='replace')
            if not (1 <= secnum <= len(self.sections)) or name.startswith('.'):
                continue
            sname, sstart = self.sections[secnum - 1][:2]
            va = sstart + value
            if sname == '.text':
                funcs.setdefault(va, []).append((name, sclass))
            elif sname in ('.rdata', '.data', '.bss', '.tls', '.CRT'):
                datas.setdefault(va, []).append(name)
        for va, nm in self.exports.items():
            if self.text[1] <= va < self.text[2]:
                funcs.setdefault(va, []).append(('_' + nm, 2))
        self.func_addrs = sorted(funcs)
        self.funcs = {}
        tend = self.text[2]
        for k, va in enumerate(self.func_addrs):
            names = []
            for raw, _ in funcs[va]:
                d = demangle(raw)
                if d not in names:
                    names.append(d)
            # prefer the most specific name (C2 ctor vs C1 share text; keep first)
            end = self.func_addrs[k + 1] if k + 1 < len(self.func_addrs) else tend
            self.funcs[va] = {'addr': va, 'end': end, 'names': names, 'name': names[0],
                              'raw': [r for r, _ in funcs[va]]}
        self.data_addrs = sorted(datas)
        self.datas = {va: demangle(nms[0]) for va, nms in datas.items()}

    def func_at(self, va):
        k = bisect.bisect_right(self.func_addrs, va) - 1
        if k < 0:
            return None
        f = self.funcs[self.func_addrs[k]]
        return f if va < f['end'] else None

    def data_at(self, va):
        k = bisect.bisect_right(self.data_addrs, va) - 1
        if k < 0:
            return None, 0
        a = self.data_addrs[k]
        return self.datas[a], va - a

    def section_of(self, va):
        for name, s, e, _ in self.sections:
            if s <= va < e:
                return name
        return None

    # ---- raw memory --------------------------------------------------------
    def read(self, va, n):
        for name, s, e, sec in self.sections:
            if s <= va < e:
                off = va - s
                if off >= sec.SizeOfRawData:
                    return b'\0' * n
                fo = sec.PointerToRawData + off
                return self.data[fo:fo + min(n, sec.SizeOfRawData - off)]
        return b''

    def u32(self, va):
        b = self.read(va, 4)
        return struct.unpack('<I', b)[0] if len(b) == 4 else None

    # ---- strings -------------------------------------------------------------
    def string_at(self, va):
        """Decode a C string (UTF-8) or wide string (UTF-16LE) starting at va."""
        if va in self.str_cache:
            return self.str_cache[va]
        res = None
        p = self.u32(va)
        looks_like_pointer = p is not None and self.base <= p < self.image_end
        if self.section_of(va) in ('.rdata', '.data') and not looks_like_pointer:
            blob = self.read(va, 4096)
            nul = blob.find(b'\0')
            if nul >= 2:
                try:
                    t = blob[:nul].decode('utf-8')
                    if all(printable(c) for c in t):
                        res = ('a', t)
                except UnicodeDecodeError:
                    pass
            if res is None:
                units = []
                for j in range(0, len(blob) - 1, 2):
                    u = blob[j] | blob[j + 1] << 8
                    if u == 0:
                        break
                    units.append(u)
                else:
                    units = []
                if len(units) >= 1:
                    try:
                        t = struct.pack(f'<{len(units)}H', *units).decode('utf-16-le')
                        if all(printable(c) for c in t) and (len(t) >= 2 or t.isalnum()):
                            res = ('w', t)
                    except UnicodeDecodeError:
                        pass
            if res is None and nul == 1 and printable(chr(blob[0])):
                res = ('a', chr(blob[0]))
        self.str_cache[va] = res
        return res

    # ---- disassembly -----------------------------------------------------------
    def disasm(self, f):
        md = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_32)
        md.detail = True
        md.skipdata = True
        code = self.read(f['addr'], f['end'] - f['addr'])
        return list(md.disasm(code, f['addr']))

    def describe(self, v, cur=None):
        """Name an absolute address: import, function, string, data symbol."""
        if v in self.iat:
            return 'import ' + self.iat[v], 'import'
        fn = self.funcs.get(v)
        if fn:
            return fn['name'], 'func'
        if cur and cur['addr'] <= v < cur['end']:
            return f'loc_{v:08x}', 'local'
        if v in self.datas:
            return self.datas[v], 'data'
        s = self.string_at(v) if not (self.text[1] <= v < self.text[2]) else None
        if s:
            kind, t = s
            return ('L' if kind == 'w' else '') + repr_str(t), 'string'
        if self.text[1] <= v < self.text[2]:
            g = self.func_at(v)
            if g:
                return f"{g['name']}+{v - g['addr']:#x}", 'func+'
            return None, None
        if not (self.base <= v < self.image_end):
            return None, None
        dn, off = self.data_at(v)
        if dn is not None and (off == 0 or off < 0x4000):
            return dn + (f'+{off:#x}' if off else ''), 'data'
        return None, None


def repr_str(t, limit=300):
    t = t.replace('\\', '\\\\').replace('"', '\\"').replace('\n', '\\n').replace('\r', '\\r').replace('\t', '\\t')
    if len(t) > limit:
        t = t[:limit] + '...'
    return '"' + t + '"'


def is_sdl(raw):
    return raw.startswith(SDL_PREFIXES)


FPU_SIZES = {4: '<f', 8: '<d'}


def annotate(b, f, insn):
    """Return (comment, calls, strings) for one instruction."""
    notes, calls, strs = [], [], []
    try:
        ops = insn.operands
    except capstone.CsError:
        return '', calls, strs
    is_branch = insn.group(capstone.CS_GRP_CALL) or insn.group(capstone.CS_GRP_JUMP)
    for op in ops:
        v = None
        if op.type == x86.X86_OP_IMM:
            v = op.imm & 0xffffffff
        elif op.type == x86.X86_OP_MEM:
            d = op.mem.disp & 0xffffffff
            if b.base <= d < b.image_end:
                v = d
        if v is None or not (b.base <= v < b.image_end):
            continue
        desc, kind = b.describe(v, f)
        if desc is None:
            if op.type == x86.X86_OP_MEM and op.size in FPU_SIZES and b.section_of(v) == '.rdata':
                raw = b.read(v, op.size)
                if len(raw) == op.size:
                    val = struct.unpack(FPU_SIZES[op.size], raw)[0]
                    notes.append(f'{val:g}')
            continue
        if kind == 'local' and is_branch:
            continue
        notes.append(desc)
        if kind == 'string':
            strs.append(desc)
        if kind in ('func', 'import') and insn.group(capstone.CS_GRP_CALL):
            calls.append(desc)
        elif kind in ('func', 'import') and insn.group(capstone.CS_GRP_JUMP):
            calls.append(desc + ' (tail jump)')
    return '; '.join(notes), calls, strs
