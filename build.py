#!/usr/bin/env python3
"""Build Darkest Skies (BepInEx 6 IL2CPP plugin, 32-bit game) with Roslyn.

The plugin is compiled TYPED against the game's generated interop assemblies
(BepInEx/interop, written on the player's own machine at first launch), so it
ships no game code. References: the .NET 6 runtime BepInEx bundles in
<game>/dotnet (the exact runtime the plugin runs on), BepInEx/core, and
BepInEx/interop.

The helper program DarkestSkiesKeys.exe (helper/HeldKeys.cs) is built against
the .NET Framework 4 that is part of Windows, so it starts without the game's
own runtime.

Usage:
    py build.py [--no-deploy] [--force]

The game must have been launched once under BepInEx so BepInEx/interop exists.
Deploying copies the DLL plus vendor/tolk (32-bit Tolk and NVDA client) into
<game>/BepInEx/plugins/DarkestSkies/.
"""
import datetime
import glob
import os
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent
DIST = ROOT / "dist"
OUT_DLL = DIST / "DarkestSkies.dll"
OUT_EXE = DIST / "DarkestSkiesKeys.exe"
GAME = Path(r"C:\Program Files (x86)\Steam\steamapps\common\Sunless Skies")
TOLK = ROOT / "vendor" / "tolk"


def when(mtime: float) -> str:
    return datetime.datetime.fromtimestamp(mtime).strftime("%Y-%m-%d %H:%M")


def find_csc():
    dotnet = shutil.which("dotnet") or r"C:\Program Files\dotnet\dotnet.exe"
    sdk_root = Path(r"C:\Program Files\dotnet\sdk")

    def ver(d: Path):
        try:
            return tuple(int(x) for x in d.name.split("-")[0].split("."))
        except ValueError:
            return (0,)

    if os.path.isfile(dotnet) and sdk_root.is_dir():
        for sdk in sorted((d for d in sdk_root.iterdir() if d.is_dir()), key=ver, reverse=True):
            csc = sdk / "Roslyn" / "bincore" / "csc.dll"
            if csc.is_file():
                return [dotnet, "exec", str(csc)]
    raise SystemExit("ERROR: no C# compiler found. Install the .NET SDK.")


NATIVE_NAMES = {
    "clrcompression.dll", "clretwrc.dll", "clrgc.dll", "clrjit.dll", "coreclr.dll",
    "hostfxr.dll", "hostpolicy.dll", "mscordaccore.dll", "mscordbi.dll", "mscorrc.dll",
    "msquic.dll", "ucrtbase.dll", "ijwhost.dll", "dbgshim.dll", "dobby.dll",
    "microsoft.diasymreader.native.x86.dll", "system.io.compression.native.dll",
}


def is_managed_ref(path: str) -> bool:
    n = os.path.basename(path).lower()
    if n.startswith("api-ms-win") or n in NATIVE_NAMES:
        return False
    if ".native." in n or n.startswith("mscordaccore_"):
        return False
    return True


def build_helper() -> bool:
    fw = Path(r"C:\Windows\Microsoft.NET\Framework\v4.0.30319")
    r = subprocess.run(find_csc() + [
        "/nologo", "/noconfig", "/target:winexe", "/platform:anycpu", "/optimize+", "/debug-", "/nostdlib+", "/deterministic+",
        f"/out:{OUT_EXE}", f"/reference:{fw / 'mscorlib.dll'}", f"/reference:{fw / 'System.dll'}",
        str(ROOT / "helper" / "HeldKeys.cs")], capture_output=True, text=True)
    out = (r.stdout + r.stderr).strip()
    if out:
        print(out)
    if r.returncode != 0:
        print("BUILD FAILED (helper)")
    return r.returncode == 0


def main() -> int:
    deploy = "--no-deploy" not in sys.argv
    force = "--force" in sys.argv
    core = GAME / "BepInEx" / "core"
    interop = GAME / "BepInEx" / "interop"
    runtime = GAME / "dotnet"
    for p in (core, runtime):
        if not p.is_dir():
            raise SystemExit(f"ERROR: missing {p}. Unpack vendor/BepInEx-Unity.IL2CPP-win-x86-*.zip into the game folder.")
    if not (interop / "Assembly-CSharp.dll").is_file():
        raise SystemExit("ERROR: BepInEx/interop is missing. Launch the game once under BepInEx, then rebuild.")

    g, iv = (GAME / "GameAssembly.dll").stat().st_mtime, (interop / "Assembly-CSharp.dll").stat().st_mtime
    if g > iv and not force:
        raise SystemExit(f"ERROR: GameAssembly.dll ({when(g)}) is newer than the interop ({when(iv)}). "
                         "Launch the game once to regenerate it (or --force).")

    sources = sorted(str(p) for p in (ROOT / "src").rglob("*.cs"))
    refs = []
    for d in (runtime, core, interop):
        refs += glob.glob(str(d / "*.dll"))
    refs = [r for r in refs if is_managed_ref(r)]

    DIST.mkdir(parents=True, exist_ok=True)
    rsp = DIST / "build.rsp"
    lines = [
        "/nologo", "/target:library", "/langversion:latest", "/optimize+", "/debug:portable",
        "/nostdlib+", "/unsafe+", "/deterministic+",
        "/nowarn:CS1701,CS1702,CS1591,CS0436,CS0649,CS0168,CS0414,CS0162,CS0169,CS0618",
        f'/out:"{OUT_DLL}"',
    ]
    seen = set()
    for r in refs:
        name = os.path.basename(r).lower()
        if name in seen:
            continue
        seen.add(name)
        lines.append(f'/reference:"{r}"')
    lines += [f'"{s}"' for s in sources]
    rsp.write_text("\n".join(lines), encoding="utf-8")

    result = subprocess.run(find_csc() + ["@" + str(rsp)], capture_output=True, text=True)
    out = (result.stdout + result.stderr).strip()
    if out:
        # Errors first, then a count, so a long warning list does not hide them.
        errs = [l for l in out.splitlines() if ": error " in l]
        rest = [l for l in out.splitlines() if ": error " not in l]
        for l in errs + rest:
            print(l)
    if result.returncode != 0:
        print(f"BUILD FAILED ({len([l for l in out.splitlines() if ': error ' in l])} errors)")
        return result.returncode
    if not build_helper():
        return 1
    print(f"BUILD OK -> {OUT_DLL} ({OUT_DLL.stat().st_size} bytes, {len(sources)} sources)")

    if deploy:
        dest = GAME / "BepInEx" / "plugins" / "DarkestSkies"
        dest.mkdir(parents=True, exist_ok=True)
        try:
            shutil.copy2(OUT_DLL, dest / OUT_DLL.name)
            shutil.copy2(OUT_EXE, dest / OUT_EXE.name)
            pdb = OUT_DLL.with_suffix(".pdb")
            if pdb.is_file():
                shutil.copy2(pdb, dest / pdb.name)
            for f in TOLK.glob("*.dll"):
                if not (dest / f.name).is_file():
                    shutil.copy2(f, dest / f.name)
            print(f"DEPLOYED -> {dest}")
        except PermissionError:
            print("BUILD OK, but deploy failed: the game is running (file locked). Close it first.")
            return 2
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
