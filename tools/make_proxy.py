"""Build WINMM.dll: a tiny native 32-bit proxy that starts FtlAccess Plus.

FTLGame.exe imports WINMM.DLL, which is not a KnownDLL, so a WINMM.dll next to
the exe is loaded instead of the system one. This file is that DLL:

* Every export of the real 32-bit winmm.dll is re-exported as a forwarder to
  "<SystemRoot>\\System32\\winmm.<name>" (or "#<ordinal>"), with the same
  ordinals. The loader resolves those straight to the system DLL, so the game
  and anything else that imports winmm keep calling the real functions with no
  code of ours in between. (A 32-bit process reads System32 as SysWOW64.)
* DllMain starts one thread and returns. That thread builds
  "<folder of this DLL>\\FtlAccessPlus\\FtlAccessPlus.Boot.dll", loads it and
  calls its "Start" export. Nothing else runs inside the loader lock.

There is no C compiler on this PC, so the PE file and its ~90 bytes of x86 are
written by hand here. The code is checked with capstone after building.

Usage: py -I make_proxy.py <output WINMM.dll>
"""
import os
import struct
import sys

import capstone
import pefile

IMAGE_BASE = 0x6F200000
SECT_ALIGN = 0x1000
FILE_ALIGN = 0x200
HEADERS_SIZE = 0x400
BOOT_SUFFIX = 'FtlAccessPlus\\FtlAccessPlus.Boot.dll'
PATH_CHARS = 1024          # GetModuleFileNameW buffer, in UTF-16 units
PATH_BUFFER = 0x1000       # bytes reserved for the path (room for the suffix)


def align(v, a):
    return (v + a - 1) // a * a


class Code:
    """A byte buffer with labels, rel8 jumps and absolute (relocated) operands."""

    def __init__(self):
        self.b = bytearray()
        self.labels = {}
        self.rel8 = []      # (pos of rel8 byte, label)
        self.abs32 = []     # (pos of imm32, symbol)

    def emit(self, *parts):
        for p in parts:
            self.b += bytes(p) if not isinstance(p, int) else bytes([p])

    def label(self, name):
        self.labels[name] = len(self.b)

    def jcc(self, opcode, label):
        self.emit(opcode)
        self.rel8.append((len(self.b), label))
        self.emit(0)

    def absref(self, prefix, symbol):
        self.emit(prefix)
        self.abs32.append((len(self.b), symbol))
        self.emit(b'\0\0\0\0')

    def resolve_jumps(self):
        for pos, lab in self.rel8:
            d = self.labels[lab] - (pos + 1)
            assert -128 <= d <= 127, (lab, d)
            self.b[pos] = d & 0xff


def build_code():
    c = Code()
    # BOOL WINAPI DllMain(HINSTANCE h, DWORD reason, LPVOID reserved)
    c.label('DllMain')
    c.emit(b'\x83\x7c\x24\x08\x01')            # cmp dword [esp+8], 1 (DLL_PROCESS_ATTACH)
    c.jcc(0x75, 'dm_done')                     # jne dm_done
    c.emit(b'\x8b\x44\x24\x04')                # mov eax, [esp+4]
    c.absref(b'\xa3', 'g_hinst')               # mov [g_hinst], eax
    c.emit(b'\x6a\x00', b'\x6a\x00', b'\x6a\x00')  # lpThreadId, dwCreationFlags, lpParameter
    c.absref(b'\x68', 'ThreadProc')            # push ThreadProc
    c.emit(b'\x6a\x00', b'\x6a\x00')           # dwStackSize, lpThreadAttributes
    c.absref(b'\xff\x15', 'iat:CreateThread')  # call [CreateThread]
    c.emit(b'\x85\xc0')                        # test eax, eax
    c.jcc(0x74, 'dm_done')                     # jz dm_done
    c.emit(b'\x50')                            # push eax
    c.absref(b'\xff\x15', 'iat:CloseHandle')   # call [CloseHandle]
    c.label('dm_done')
    c.emit(b'\xb8\x01\x00\x00\x00')            # mov eax, 1
    c.emit(b'\xc2\x0c\x00')                    # ret 12

    # DWORD WINAPI ThreadProc(LPVOID)
    c.label('ThreadProc')
    c.emit(b'\x56', b'\x57')                   # push esi; push edi
    c.emit(b'\x68' + struct.pack('<I', PATH_CHARS))  # push PATH_CHARS
    c.absref(b'\x68', 'g_path')                # push g_path
    c.absref(b'\xff\x35', 'g_hinst')           # push [g_hinst]
    c.absref(b'\xff\x15', 'iat:GetModuleFileNameW')
    c.emit(b'\x85\xc0')                        # test eax, eax
    c.jcc(0x74, 'tp_fail')
    c.emit(b'\x3d' + struct.pack('<I', PATH_CHARS))  # cmp eax, PATH_CHARS
    c.jcc(0x73, 'tp_fail')                     # jae tp_fail (truncated)
    c.absref(b'\x8d\x3c\x45', 'g_path')        # lea edi, [eax*2 + g_path]
    c.label('scan')
    c.absref(b'\x81\xff', 'g_path')            # cmp edi, g_path
    c.jcc(0x76, 'tp_fail')                     # jbe tp_fail
    c.emit(b'\x83\xef\x02')                    # sub edi, 2
    c.emit(b'\x66\x83\x3f\x5c')                # cmp word [edi], '\\'
    c.jcc(0x75, 'scan')                        # jne scan
    c.emit(b'\x83\xc7\x02')                    # add edi, 2
    c.absref(b'\xbe', 'g_suffix')              # mov esi, g_suffix
    c.label('copy')
    c.emit(b'\x66\x8b\x06')                    # mov ax, [esi]
    c.emit(b'\x66\x89\x07')                    # mov [edi], ax
    c.emit(b'\x83\xc6\x02')                    # add esi, 2
    c.emit(b'\x83\xc7\x02')                    # add edi, 2
    c.emit(b'\x66\x85\xc0')                    # test ax, ax
    c.jcc(0x75, 'copy')                        # jnz copy
    c.absref(b'\x68', 'g_path')                # push g_path
    c.absref(b'\xff\x15', 'iat:LoadLibraryW')
    c.emit(b'\x85\xc0')
    c.jcc(0x74, 'tp_fail')
    c.absref(b'\x68', 'g_start')               # push "Start"
    c.emit(b'\x50')                            # push eax
    c.absref(b'\xff\x15', 'iat:GetProcAddress')
    c.emit(b'\x85\xc0')
    c.jcc(0x74, 'tp_fail')
    c.emit(b'\xff\xd0')                        # call eax  (void WINAPI Start(void))
    c.label('tp_fail')
    c.emit(b'\x5f', b'\x5e')                   # pop edi; pop esi
    c.emit(b'\x33\xc0')                        # xor eax, eax
    c.emit(b'\xc2\x04\x00')                    # ret 4
    c.resolve_jumps()
    return c


IMPORTS = ['CreateThread', 'CloseHandle', 'GetModuleFileNameW', 'LoadLibraryW', 'GetProcAddress']


def real_winmm_exports():
    sysroot = os.environ.get('SystemRoot', r'C:\Windows')
    wow = os.path.join(sysroot, 'SysWOW64', 'winmm.dll')
    pe = pefile.PE(wow, fast_load=True)
    pe.parse_data_directories(directories=[pefile.DIRECTORY_ENTRY['IMAGE_DIRECTORY_ENTRY_EXPORT']])
    exp = pe.DIRECTORY_ENTRY_EXPORT
    out = []
    for s in exp.symbols:
        out.append((s.ordinal, s.name.decode() if s.name else None))
    target = os.path.join(sysroot, 'System32', 'winmm')
    return exp.struct.Base, out, target


def build(path_out):
    code = build_code()
    base_ord, exports, target = real_winmm_exports()

    # ---- .rdata: imports, exports, strings ---------------------------------
    rdata_rva = align(0x1000 + len(code.b), SECT_ALIGN)
    rd = bytearray()
    syms = {}

    def put(blob, name=None, al=4):
        while len(rd) % al:
            rd.append(0)
        off = len(rd)
        rd.extend(blob)
        if name:
            syms[name] = rdata_rva + off
        return rdata_rva + off

    put(BOOT_SUFFIX.encode('utf-16-le') + b'\0\0', 'g_suffix')
    put(b'Start\0', 'g_start')
    dll_name = put(b'KERNEL32.dll\0')
    hint_rvas = [put(struct.pack('<H', 0) + n.encode() + b'\0', al=2) for n in IMPORTS]
    ilt = put(b''.join(struct.pack('<I', r) for r in hint_rvas) + b'\0\0\0\0')
    # import descriptor table: one entry + terminator (FirstThunk filled in once .data is placed)
    imp_desc_off = len(rd) + (-len(rd) % 4)
    imp_desc = put(b'\0' * 40)

    # Export data. The loader treats an export as a forwarder when its address
    # points inside the export data directory, so the directory structure comes
    # first and every forwarder string follows it inside the same range.
    n_funcs = max(o for o, _ in exports) - base_ord + 1
    named = sorted((n, o) for o, n in exports if n)
    exp_dir_off = len(rd) + (-len(rd) % 4)
    exp_dir = put(b'\0' * 40)
    exp_name = put(b'WINMM.dll\0')
    fwd_rvas = {}
    for o, n in exports:
        fwd = f'{target}.{n}' if n else f'{target}.#{o}'
        fwd_rvas[o] = put(fwd.encode('ascii') + b'\0', al=1)
    name_rvas = [put(n.encode('ascii') + b'\0', al=1) for n, _ in named]
    eat = put(b''.join(struct.pack('<I', fwd_rvas.get(base_ord + i, 0)) for i in range(n_funcs)))
    enpt = put(b''.join(struct.pack('<I', r) for r in name_rvas))
    eot = put(b''.join(struct.pack('<H', o - base_ord) for _, o in named), al=2)
    struct.pack_into('<IIHHIIIIIII', rd, exp_dir_off, 0, 0, 0, 0, exp_name, base_ord, n_funcs, len(named), eat, enpt, eot)
    exp_start = exp_dir
    exp_size = rdata_rva + len(rd) - exp_dir
    rdata_size = len(rd)

    # ---- .data: IAT, globals -------------------------------------------------
    data_rva = align(rdata_rva + rdata_size, SECT_ALIGN)
    dt = bytearray()
    iat = data_rva
    for i, n in enumerate(IMPORTS):
        syms['iat:' + n] = data_rva + len(dt)
        dt += struct.pack('<I', hint_rvas[i])
    dt += b'\0\0\0\0'
    syms['g_hinst'] = data_rva + len(dt)
    dt += b'\0\0\0\0'
    while len(dt) % 16:
        dt.append(0)
    syms['g_path'] = data_rva + len(dt)
    data_raw = len(dt)
    data_vsize = len(dt) + PATH_BUFFER
    iat_size = 4 * (len(IMPORTS) + 1)

    # import descriptor: OriginalFirstThunk, TimeDateStamp, ForwarderChain, Name, FirstThunk
    struct.pack_into('<IIIII', rd, imp_desc_off, ilt, 0, 0, dll_name, iat)
    assert imp_desc == rdata_rva + imp_desc_off and exp_dir == rdata_rva + exp_dir_off

    # ---- .text: resolve absolute operands, collect relocations -----------------
    text_rva = 0x1000
    for name, off in code.labels.items():
        syms.setdefault(name, text_rva + off)
    relocs = []
    for pos, sym in code.abs32:
        struct.pack_into('<I', code.b, pos, IMAGE_BASE + syms[sym])
        relocs.append(text_rva + pos)

    # ---- .reloc ----------------------------------------------------------------
    reloc_rva = align(data_rva + data_vsize, SECT_ALIGN)
    rl = bytearray()
    pages = {}
    for r in relocs:
        pages.setdefault(r & ~0xfff, []).append(r & 0xfff)
    for page, offs in sorted(pages.items()):
        entries = [0x3000 | o for o in sorted(offs)]
        if len(entries) % 2:
            entries.append(0)
        rl += struct.pack('<II', page, 8 + 2 * len(entries)) + b''.join(struct.pack('<H', e) for e in entries)

    # ---- headers + sections ---------------------------------------------------
    sections = [
        ('.text', text_rva, bytes(code.b), len(code.b), 0x60000020),        # code | exec | read
        ('.rdata', rdata_rva, bytes(rd), rdata_size, 0x40000040),           # init data | read
        ('.data', data_rva, bytes(dt), data_vsize, 0xC0000040),             # init data | read | write
        ('.reloc', reloc_rva, bytes(rl), len(rl), 0x42000040),              # init data | discardable | read
    ]
    size_of_image = align(reloc_rva + len(rl), SECT_ALIGN)
    out = bytearray(HEADERS_SIZE)
    # DOS header
    struct.pack_into('<2s58xI', out, 0, b'MZ', 0x40)
    pe_off = 0x40
    struct.pack_into('<4s', out, pe_off, b'PE\0\0')
    coff = pe_off + 4
    struct.pack_into('<HHIIIHH', out, coff, 0x14c, len(sections), 0, 0, 0, 0xE0, 0x2102)
    opt = coff + 20
    file_off = HEADERS_SIZE
    raw_layout = []
    for name, rva, blob, vsize, ch in sections:
        raw = align(len(blob), FILE_ALIGN)
        raw_layout.append((file_off, raw))
        file_off += raw
    size_code = align(len(code.b), FILE_ALIGN)
    size_idata = sum(r for (_, r) in raw_layout[1:])
    struct.pack_into('<HBBIIIIIIIIIHHHHHHIIIIHHIIIIII', out, opt,
                     0x10b, 14, 0, size_code, size_idata, 0,
                     syms['DllMain'], text_rva, rdata_rva,
                     IMAGE_BASE, SECT_ALIGN, FILE_ALIGN,
                     6, 0, 1, 0, 6, 0, 0,
                     size_of_image, HEADERS_SIZE, 0, 2, 0x0140,
                     0x100000, 0x1000, 0x100000, 0x1000, 0, 16)
    dd = opt + 96
    dirs = {0: (exp_start, exp_size), 1: (imp_desc, 40), 5: (reloc_rva, len(rl)), 12: (iat, iat_size)}
    for i in range(16):
        struct.pack_into('<II', out, dd + 8 * i, *dirs.get(i, (0, 0)))
    sh = dd + 128
    for k, (name, rva, blob, vsize, ch) in enumerate(sections):
        fo, raw = raw_layout[k]
        struct.pack_into('<8sIIIIIIHHI', out, sh + 40 * k, name.encode(), vsize, rva, raw, fo, 0, 0, 0, 0, ch)
    for k, (name, rva, blob, vsize, ch) in enumerate(sections):
        fo, raw = raw_layout[k]
        out += blob + b'\0' * (raw - len(blob))
    # PE checksum (not required for a DLL, but keeps tools quiet)
    tmp = pefile.PE(data=bytes(out))
    struct.pack_into('<I', out, opt + 64, tmp.generate_checksum())

    with open(path_out, 'wb') as f:
        f.write(out)
    return code, syms, len(exports), target


def verify(path, code, syms, n_exports, target):
    pe = pefile.PE(path)
    assert pe.OPTIONAL_HEADER.ImageBase == IMAGE_BASE
    names = {i.name.decode() for imp in pe.DIRECTORY_ENTRY_IMPORT for i in imp.imports}
    assert names == set(IMPORTS), names
    exp = pe.DIRECTORY_ENTRY_EXPORT.symbols
    fwd = [s for s in exp if s.forwarder]
    assert len(fwd) == n_exports, (len(fwd), n_exports)
    sample = next(s for s in exp if s.name == b'timeGetTime')
    assert sample.forwarder.decode() == f'{target}.timeGetTime', sample.forwarder
    md = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_32)
    text = pe.sections[0].get_data()[:len(code.b)]
    inv = {v: k for k, v in syms.items()}
    print(f'{path}: {len(pe.__data__)} bytes, {len(fwd)} forwarders to {target}.*')
    for i in md.disasm(text, IMAGE_BASE + 0x1000):
        rva = i.address - IMAGE_BASE
        tag = inv.get(rva, '')
        print(f'  {tag:>10} {i.address:08x}  {i.mnemonic:6} {i.op_str}')
    total = sum(i.size for i in md.disasm(text, 0))
    assert total == len(code.b), 'capstone did not decode the whole code block'


if __name__ == '__main__':
    out = sys.argv[1]
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    verify(out, *build(out))
