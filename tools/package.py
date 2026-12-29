"""Builds the release zip: BepInEx 6 IL2CPP x86 loader, the plugin, Tolk, README, keys.

Unzipped into the game folder it is a complete install. The loader is taken
straight from the BepInEx release zip in vendor/, minus its .xml docs. Nothing
of the game is in it (decompiled/ never is).
"""
import os
import re
import sys
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MODS = os.path.dirname(ROOT)
BEP_ZIP = os.path.join(ROOT, 'vendor', 'BepInEx-Unity.IL2CPP-win-x86-6.0.0-be.783.zip')
DIST = os.path.join(ROOT, 'dist')
PLUGIN_DIR = 'BepInEx/plugins/TypeToContinueAccess/'
KEYS = os.path.join(MODS, 'Type To Continue Access keys.html')


def version():
    src = open(os.path.join(ROOT, 'src', 'Plugin.cs'), encoding='utf-8').read()
    return re.search(r'Version = "(\d+\.\d+\.\d+)"', src).group(1)


def main():
    ver = version()
    out = os.path.join(DIST, 'TypeToContinueAccess-%s.zip' % ver)
    files = [
        (os.path.join(DIST, 'TypeToContinueAccess.dll'), PLUGIN_DIR + 'TypeToContinueAccess.dll'),
        (os.path.join(DIST, 'TypeToContinueAccessKeys.exe'), PLUGIN_DIR + 'TypeToContinueAccessKeys.exe'),
        (os.path.join(DIST, 'TypeToContinueAccess.nvda-addon'), 'TypeToContinueAccess.nvda-addon'),
        (os.path.join(ROOT, 'vendor', 'tolk', 'Tolk.dll'), PLUGIN_DIR + 'Tolk.dll'),
        (os.path.join(ROOT, 'vendor', 'tolk', 'nvdaControllerClient32.dll'), PLUGIN_DIR + 'nvdaControllerClient32.dll'),
        (os.path.join(ROOT, 'README.md'), 'Type To Continue Access README.md'),
        (KEYS, 'Type To Continue Access keys.html'),
    ]
    missing = [s for s, _ in files + [(BEP_ZIP, '')] if not os.path.isfile(s)]
    if missing:
        sys.exit('missing: ' + ', '.join(missing))
    count = 0
    with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as z, zipfile.ZipFile(BEP_ZIP) as bep:
        for info in bep.infolist():
            if info.is_dir() or info.filename.endswith('.xml') or info.filename == 'changelog.txt':
                continue
            z.writestr(info.filename, bep.read(info.filename), zipfile.ZIP_DEFLATED)
            count += 1
        # No console window: it would take the focus from the game at every start.
        z.writestr('BepInEx/config/BepInEx.cfg', '[Logging.Console]\n\nEnabled = false\n')
        count += 1
        for s, a in files:
            z.write(s, a)
            count += 1
    print('PACKAGED -> %s (%d KB, %d files)' % (out, os.path.getsize(out) // 1024, count))


if __name__ == '__main__':
    main()
