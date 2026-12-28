#!/usr/bin/env python3
"""Build Accessible Operator (a BepInEx 5 x86 plugin) with Roslyn.

The game is Unity 5.4, 32-bit Mono, .NET 3.5 profile. The plugin compiles
against the game's own assemblies, unmodified: Unity 5.4's Mono enforces member
access at run time, so private game members are read by reflection (src/Game/Priv.cs)
and the compiler must reject any other private access.

Usage:
    py build.py [--no-deploy]

Deploy copies the plugin, Tolk.dll and nvdaControllerClient32.dll to
<game>/BepInEx/plugins/AccessibleOperator/ (BepInEx must be installed first:
tools/install-bepinex.ps1).
"""
import os
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent
SRC = ROOT / "src"
DIST = ROOT / "dist"
VENDOR_CORE = ROOT / "vendor" / "BepInEx5-x86" / "BepInEx" / "core"
TOLK = ROOT / "vendor" / "tolk"
OUT_DLL = DIST / "AccessibleOperator.dll"

GAME = Path(r"C:\Program Files (x86)\Steam\steamapps\common\911 Operator")
MANAGED = GAME / "911_Data" / "Managed"
PLUGIN_DIR = GAME / "BepInEx" / "plugins" / "AccessibleOperator"

ENGINE_REFS = [
    "mscorlib.dll",
    "System.dll",
    "System.Core.dll",
    "System.Xml.dll",
    "UnityEngine.dll",
    "UnityEngine.UI.dll",
    "Assembly-CSharp-firstpass.dll",
    "TouchScript.dll",
    "Vectrosity.dll",
]
BEPINEX_REFS = ["BepInEx.dll", "0Harmony.dll"]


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
    refs = [str(MANAGED / "Assembly-CSharp.dll")]
    for name in BEPINEX_REFS:
        refs.append(str(VENDOR_CORE / name))
    for name in ENGINE_REFS:
        p = MANAGED / name
        if not p.is_file():
            raise SystemExit(f"ERROR: missing reference {p}")
        refs.append(str(p))

    sources = sorted(str(p) for p in SRC.rglob("*.cs"))
    DIST.mkdir(parents=True, exist_ok=True)
    rsp = DIST / "build.rsp"
    lines = [
        "/nologo", "/target:library", "/langversion:7.3", "/optimize+", "/debug-",
        "/nostdlib+", "/platform:anycpu", "/unsafe-",
        "/nowarn:CS1701,CS1702,CS0618,CS0649,CS0414,CS0169,CS1720",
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
        try:
            shutil.copy2(OUT_DLL, PLUGIN_DIR / OUT_DLL.name)
            for f in ("Tolk.dll", "nvdaControllerClient32.dll"):
                dst = PLUGIN_DIR / f
                if not dst.is_file():
                    shutil.copy2(TOLK / f, dst)
        except PermissionError:
            print("Deploy failed: the game is running (file locked).")
            return 2
        print(f"DEPLOYED -> {PLUGIN_DIR}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
