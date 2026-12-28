"""Builds the release zip: BepInEx 5 x86 loader, the plugin, Tolk, README.

Unzipped into the game folder it is a complete install. The .xml docs that
BepInEx ships are left out to keep the download small.
"""
import os
import re
import sys
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BEP = os.path.join(ROOT, 'vendor', 'BepInEx5-x86')
DIST = os.path.join(ROOT, 'dist')
PLUGIN_DIR = 'BepInEx/plugins/AccessibleOperator/'


def version():
    src = open(os.path.join(ROOT, 'src', 'Plugin.cs'), encoding='utf-8').read()
    return re.search(r'Version = "(\d+\.\d+\.\d+)"', src).group(1)


def main():
    ver = version()
    out = os.path.join(DIST, 'AccessibleOperator-%s.zip' % ver)
    files = [
        (os.path.join(BEP, 'winhttp.dll'), 'winhttp.dll'),
        (os.path.join(BEP, 'doorstop_config.ini'), 'doorstop_config.ini'),
        (os.path.join(BEP, '.doorstop_version'), '.doorstop_version'),
    ]
    core = os.path.join(BEP, 'BepInEx', 'core')
    for name in sorted(os.listdir(core)):
        if not name.endswith('.xml'):
            files.append((os.path.join(core, name), 'BepInEx/core/' + name))
    files += [
        (os.path.join(DIST, 'AccessibleOperator.dll'), PLUGIN_DIR + 'AccessibleOperator.dll'),
        (os.path.join(ROOT, 'vendor', 'tolk', 'Tolk.dll'), PLUGIN_DIR + 'Tolk.dll'),
        (os.path.join(ROOT, 'vendor', 'tolk', 'nvdaControllerClient32.dll'), PLUGIN_DIR + 'nvdaControllerClient32.dll'),
        # Only the entrypoint setting: BepInEx's default (Application) loads too early for
        # Unity 5.4 and every game script in the scenes comes up missing.
        (os.path.join(ROOT, 'tools', 'BepInEx.cfg'), 'BepInEx/config/BepInEx.cfg'),
        (os.path.join(ROOT, 'README.md'), 'Accessible Operator README.md'),
    ]
    missing = [s for s, _ in files if not os.path.isfile(s)]
    if missing:
        sys.exit('missing: ' + ', '.join(missing))
    with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as z:
        for s, a in files:
            z.write(s, a)
    print('PACKAGED -> %s (%d KB, %d files)' % (out, os.path.getsize(out) // 1024, len(files)))


if __name__ == '__main__':
    main()
