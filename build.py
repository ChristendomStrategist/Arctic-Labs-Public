#!/usr/bin/env python3
"""Build Accessible Operator II (a BepInEx 5 x64 plugin) with Roslyn.

112 Operator is Unity 2022.3, 64-bit Mono. The plugin compiles against the
game's own assemblies, unmodified (nothing of the game is shipped); private
members are read by reflection (src/Game/Priv.cs).

Usage:
    py build.py [--no-deploy]

Deploy copies the plugin, Tolk.dll and nvdaControllerClient64.dll to
<game>/BepInEx/plugins/AccessibleOperatorII/ (BepInEx must be installed first:
tools/install-bepinex.ps1).
"""
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent
SRC = ROOT / "src"
DIST = ROOT / "dist"
VENDOR_CORE = ROOT / "vendor" / "BepInEx5-x64" / "BepInEx" / "core"
TOLK = ROOT / "vendor" / "tolk"
OUT_DLL = DIST / "AccessibleOperatorII.dll"

GAME = Path(r"C:\Program Files (x86)\Steam\steamapps\common\112 Operator")
MANAGED = GAME / "Operator 112_Data" / "Managed"
PLUGIN_DIR = GAME / "BepInEx" / "plugins" / "AccessibleOperatorII"

BEPINEX_REFS = ["BepInEx.dll", "0Harmony.dll", "Mono.Cecil.dll"]
# Managed assemblies that are not needed and only slow the compile down.
SKIP_REFS = ("System.Web", "System.Windows.Forms", "System.Design", "Mono.WebBrowser",
             "Novell.", "System.DirectoryServices", "System.EnterpriseServices",
             "GooglePlayGames")


def find_csc():
    dotnet = shutil.which("dotnet") or r"C:\Program Files\dotnet\dotnet.exe"
    sdk_root = Path(r"C:\Program Files\dotnet\sdk")

    def ver(d):
        try:
            return tuple(int(x) for x in d.name.split("-")[0].split("."))
        except ValueError:
            return (0,)

    for sdk in sorted((d for d in sdk_root.iterdir() if d.is_dir()), key=ver, reverse=True):
        csc = sdk / "Roslyn" / "bincore" / "csc.dll"
        if csc.is_file():
            return [dotnet, "exec", str(csc)]
    raise SystemExit("ERROR: no C# compiler found. Install the .NET SDK.")


def main():
    deploy = "--no-deploy" not in sys.argv[1:]
    refs = [str(VENDOR_CORE / n) for n in BEPINEX_REFS]
    for p in sorted(MANAGED.glob("*.dll")):
        if p.name.startswith(SKIP_REFS):
            continue
        refs.append(str(p))

    sources = sorted(str(p) for p in SRC.rglob("*.cs"))
    DIST.mkdir(parents=True, exist_ok=True)
    rsp = DIST / "build.rsp"
    lines = [
        "/nologo", "/target:library", "/langversion:9.0", "/optimize+", "/debug-",
        "/nostdlib+", "/platform:anycpu", "/unsafe-",
        "/nowarn:CS1701,CS1702,CS0618,CS0649,CS0414,CS0169,CS1720,CS8632",
        f'/out:"{OUT_DLL}"',
    ]
    lines += [f'/reference:"{r}"' for r in refs]
    lines += [f'"{s}"' for s in sources]
    rsp.write_text("\n".join(lines), encoding="utf-8")

    r = subprocess.run(find_csc() + ["@" + str(rsp)], capture_output=True, text=True)
    sys.stdout.write(r.stdout)
    sys.stderr.write(r.stderr)
    if r.returncode != 0:
        print("BUILD FAILED")
        return r.returncode
    print(f"BUILD OK -> {OUT_DLL} ({OUT_DLL.stat().st_size} bytes, {len(sources)} sources)")

    if deploy:
        if not (GAME / "BepInEx" / "core" / "BepInEx.dll").is_file():
            print("BepInEx is not installed in the game yet (tools/install-bepinex.ps1); skipped deploy.")
            return 0
        PLUGIN_DIR.mkdir(parents=True, exist_ok=True)
        dst = PLUGIN_DIR / OUT_DLL.name
        try:
            shutil.copy2(OUT_DLL, dst)
        except OSError:
            # The running game holds the DLL: move it aside and copy beside it;
            # the new one loads at the next start.
            old = dst.with_suffix(".dll.old")
            try:
                if old.exists():
                    old.unlink()
                dst.rename(old)
                shutil.copy2(OUT_DLL, dst)
                print("game running: old DLL moved to .dll.old, new one loads next start")
            except OSError as e:
                print(f"Deploy failed: {e}")
                return 2
        for f in ("Tolk.dll", "nvdaControllerClient64.dll"):
            t = PLUGIN_DIR / f
            if not t.is_file():
                shutil.copy2(TOLK / f, t)
        print(f"DEPLOYED -> {PLUGIN_DIR}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
