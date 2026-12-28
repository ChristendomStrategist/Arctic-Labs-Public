"""Write src/FtlAccessPlus/Targets.g.cs from FtlAccess.dll 1.2.0.

For every FtlAccess function the add-on hooks, this finds the address by its
symbol name and works out how many whole instructions cover the 5-byte jump
that replaces its start. It refuses a site whose first instructions branch,
call, or are branched back into, since copied elsewhere they would break.
The add-on compares these bytes with memory before patching anything.

Usage: py -I -X utf8 gen_targets.py <FtlAccess.dll> <Targets.g.cs>
"""
import hashlib
import os
import sys

import capstone

HERE = os.path.dirname(os.path.abspath(__file__))
# binmodel.py and demangle.py: next to this script in the source package,
# otherwise in the FtlAccess fork's decompiled\tools.
for _d in (os.path.join(HERE, '..', '..', 'decompiled', 'tools'), HERE):
    sys.path.insert(0, _d)
from binmodel import Binary  # noqa: E402

EXPECTED_SHA256 = 'db7fec43a1a8545e4e2b0a6b9dd5c359d7880cfaf31b09eb804e3ec5bd63dfc4'

# C# name -> demangled FtlAccess symbol. Hooked sites get stolen bytes.
HOOKS = {
    'Output': 'FtlAccess::ScreenReaderService::Output(std::wstring const&, bool)',
    'HudHandleKey': 'FtlAccess::GameplayHudHandler::HandleKey(CApp*, int)',
    'HudAfterLoop': 'FtlAccess::GameplayHudHandler::AfterLoop(CApp*)',
    'MainMenuKey': 'FtlAccess::MainMenuHandler::HandleKey(MainMenu*, int)',
    'OptionsKey': 'FtlAccess::OptionsHandler::HandleKey(MainMenu*, int)',
    'ShipBuilderKey': 'FtlAccess::ShipBuilderHandler::HandleKey(MainMenu*, int)',
    'StatisticsKey': 'FtlAccess::StatisticsHandler::HandleKey(ScoreKeeper*, int)',
    'LanguageKey': 'FtlAccess::LanguageChooserHandler::HandleKey(CApp*, int)',
    'GameOverKey': 'FtlAccess::GameOverHandler::HandleKey(CApp*, int)',
    'AccessMenuKey': 'FtlAccess::FtlAccessMenuHandler::HandleKey(CApp*, int)',
    'InGameMenuKey': 'FtlAccess::InGameMenuHandler::HandleKey(CApp*, int)',
    'EventKey': 'FtlAccess::GameplayEventHandler::HandleKey(CApp*, int)',
    'DialogKey': 'FtlAccess::GameplayDialogHandler::HandleKey(CApp*, int)',
    'ShipInfoKey': 'FtlAccess::ShipInfoHandler::HandleKey(CApp*, int)',
    'StoreKey': 'FtlAccess::StoreHandler::HandleKey(CApp*, int)',
    'InfoBoxCapture': 'FtlAccess::InfoBoxAccess::Capture(void const*, bool)',
}

# C# name -> symbol, for functions the add-on only calls.
CALLS = {
    'ServiceGetInstance': 'FtlAccess::AccessibilityService::GetInstance()',
    'ServiceIsReady': 'FtlAccess::AccessibilityService::IsReady() const',
    'Announce': 'FtlAccess::AccessibilityService::Announce(std::wstring const&, bool)',
    'GetHotkey': 'Settings::GetHotkey(std::string const&)',
    'LocGet': 'FtlAccess::Loc::Get(std::string const&)',
    'HudCapture': 'FtlAccess::GameplayHudAccess::Capture(CApp*)',
    'SnapshotDtor': 'FtlAccess::GameplayHudSnapshot::~GameplayHudSnapshot()',
    'PauseForReview': 'FtlAccess::GameplayHudAccess::PauseForReview(CApp*, bool&)',
    'GetVisibility': 'FtlAccess::GameplayHudAccess::GetVisibility(CApp const*)',
    'HudGetInstance': 'FtlAccess::GameplayHudHandler::GetInstance()',
    'HudRefresh': 'FtlAccess::GameplayHudHandler::Refresh()',
    'HudExit': 'FtlAccess::GameplayHudHandler::Exit(CApp*)',
    'HudOpenWeaponTargeting': 'FtlAccess::GameplayHudHandler::OpenWeaponTargeting()',
    'HudCancelWeaponTargeting': 'FtlAccess::GameplayHudHandler::CancelWeaponTargeting()',
    'ShipBuilderTextInput': 'FtlAccess::ShipBuilderHandler::IsTextInputActive() const',
    'ShipInfoTextInput': 'FtlAccess::ShipInfoHandler::IsTextInputActive() const',
    'ShipInfoGetInstance': 'FtlAccess::ShipInfoHandler::GetInstance()',
    'StarMapGetInstance': 'FtlAccess::StarMapHandler::GetInstance()',
    'StarMapMoveImportant': 'FtlAccess::StarMapHandler::MoveImportant(int)',
}


def reloc_rvas(b):
    out = set()
    for blk in getattr(b.pe, 'DIRECTORY_ENTRY_BASERELOC', []):
        for e in blk.entries:
            if e.type == 3:   # IMAGE_REL_BASED_HIGHLOW
                out.add(e.rva)
    return out


def steal(b, md, f):
    code = list(md.disasm(b.read(f['addr'], f['end'] - f['addr']), f['addr']))
    n, out = 0, []
    for ins in code:
        if ins.group(capstone.CS_GRP_JUMP) or ins.group(capstone.CS_GRP_CALL) or ins.group(capstone.CS_GRP_RET):
            raise SystemExit(f"{f['name']}: branch in the first 5 bytes ({ins.mnemonic} {ins.op_str})")
        out.append(f'{ins.mnemonic} {ins.op_str}'.strip())
        n += ins.size
        if n >= 5:
            break
    for ins in code:
        if ins.group(capstone.CS_GRP_JUMP) and ins.operands and ins.operands[0].type == capstone.x86.X86_OP_IMM:
            t = ins.operands[0].imm
            if f['addr'] < t < f['addr'] + n:
                raise SystemExit(f"{f['name']}: {ins.address:#x} jumps into the stolen bytes")
    return b.read(f['addr'], n), out


def main(dll, out_cs):
    data = open(dll, 'rb').read()
    digest = hashlib.sha256(data).hexdigest()
    assert digest == EXPECTED_SHA256, digest
    b = Binary(dll)
    md = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_32)
    md.detail = True
    byname = {}
    for f in b.funcs.values():
        for n in f['names']:
            byname.setdefault(n, f)
    rva = lambda a: a - b.base
    relocs = reloc_rvas(b)
    rows = []
    for key, sym in HOOKS.items():
        f = byname[sym]
        stolen, ins = steal(b, md, f)
        r0 = rva(f['addr'])
        fix = sorted(r - r0 for r in relocs if r0 - 3 <= r < r0 + len(stolen))
        assert all(0 <= o and o + 4 <= len(stolen) for o in fix), (key, fix)
        print(f'hook {key:22} {r0:#08x} steal {len(stolen):2}  {"; ".join(ins)}' + (f'  relocs at {fix}' if fix else ''))
        rows.append((key, sym, r0, stolen, fix))
    calls = []
    for key, sym in CALLS.items():
        f = byname[sym]
        calls.append((key, sym, rva(f['addr'])))

    hx = lambda bs: ', '.join(f'0x{x:02X}' for x in bs)
    L = []
    L.append('// <auto-generated> by tools/gen_targets.py from FtlAccess.dll 1.2.0. Do not edit. </auto-generated>')
    L.append('namespace FtlAccessPlus')
    L.append('{')
    L.append('    internal static class Targets')
    L.append('    {')
    L.append(f'        public const string FtlAccessSha256 = "{digest}";')
    L.append('')
    L.append('        // Hooked functions: RVA, the whole instructions the 5-byte jump replaces (as on disk),')
    L.append('        // and where those bytes hold an absolute address the loader relocates.')
    L.append(f'        public const uint PreferredBase = 0x{b.base:08X};')
    for key, sym, r, stolen, fix in rows:
        L.append(f'        // {sym}')
        fixes = ', new[] { ' + ', '.join(str(o) for o in fix) + ' }' if fix else ''
        L.append(f'        public static readonly HookSite {key} = new HookSite("{key}", 0x{r:06X}, new byte[] {{ {hx(stolen)} }}{fixes});')
    L.append('')
    L.append('        // Functions the add-on calls (RVA).')
    for key, sym, r in calls:
        L.append(f'        public const int {key} = 0x{r:06X}; // {sym}')
    L.append('    }')
    L.append('}')
    with open(out_cs, 'w', encoding='utf-8', newline='\r\n') as fh:
        fh.write('\n'.join(L) + '\n')
    print('wrote', out_cs)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
