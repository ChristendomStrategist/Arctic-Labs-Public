#!/usr/bin/env python
# Builds BuckshotAccessPatcher.exe with the Roslyn csc from VS Build/Community
# Tools against the in-box .NET Framework (no .NET SDK required). The patcher is a
# single self-contained exe: it embeds ONE compressed payload (patcher_payload.zip =
# GodotPCKExplorer + the mod scripts folder "m" + the screen-reader DLLs) and rebuilds
# the player's own game on their machine. It does NOT carry the 57 MB engine stub --
# that is split out of the player's own exe at patch time -- so the build is ~9 MB.
#
# SELF-CONTAINED BUILD: running this ALWAYS produces the newest mod. It (1) syncs the
# latest src/ .gd files into C:\br_build\m (the deploy tree), (2) refreshes
# C:\br_build\payload\m from it, (3) re-zips patcher_payload.zip, then (4) compiles.
# The finished, ready-to-send patcher is written to patcher\dist\BuckshotAccessPatcher.exe.
import glob
import os
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "src")           # C# patcher source (.cs)
BIN = os.path.join(HERE, "bin")           # compiler output
DIST = os.path.join(HERE, "dist")         # the copy you SEND TO CLIENTS
OUT = os.path.join(BIN, "BuckshotAccessPatcher.exe")
DIST_OUT = os.path.join(DIST, "BuckshotAccessPatcher.exe")

# Mod source of truth (.gd files) and the deploy/payload trees.
MOD_SRC   = r"C:\Users\USER\PIE access\buckshot rullette\src"   # flat: scripts\ + multiplayer\scripts\
M_DIR     = r"C:\br_build\m"                                    # nested (matches the game's pck paths)
PAYLOAD   = r"C:\br_build\payload"                              # m\ + screen-reader dlls + pckexplorer
PAYLOAD_M = os.path.join(PAYLOAD, "m")
ZIP_BASE  = r"C:\br_build\patcher_payload"                      # -> patcher_payload.zip

FW = r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
REFS = ["mscorlib.dll", "System.dll", "System.Core.dll",
        "System.Drawing.dll", "System.Windows.Forms.dll",
        "System.IO.Compression.dll", "System.IO.Compression.FileSystem.dll"]

# logical resource name -> file (names must match MainForm.cs).
PAYLOAD_RESOURCES = {"payload.zip": ZIP_BASE + ".zip"}


def find_csc():
    roots = [r"C:\Program Files\Microsoft Visual Studio",
             r"C:\Program Files (x86)\Microsoft Visual Studio"]
    for root in roots:
        if not os.path.isdir(root):
            continue
        for dp, _dn, fn in os.walk(root):
            if "csc.exe" in fn and "Roslyn" in dp:
                return os.path.join(dp, "csc.exe")
    return None


def refresh_payload():
    """Pull the newest mod into the payload, so the embedded zip is never stale."""
    if not os.path.isdir(MOD_SRC):
        sys.exit("mod source not found: " + MOD_SRC)
    if not os.path.isdir(M_DIR):
        sys.exit("deploy tree not found: " + M_DIR)

    # (1) src/*.gd -> m\ by matching each file's basename against m's existing
    #     layout (m mirrors the game's nested pck paths). A file may live in TWO
    #     m\ locations (e.g. MP_ButtonClass.gd) -- copy to all of them.
    m_index = {}
    for dp, _dn, fn in os.walk(M_DIR):
        for f in fn:
            m_index.setdefault(f, []).append(os.path.join(dp, f))
    copied, warned = 0, 0
    for dp, _dn, fn in os.walk(MOD_SRC):
        for f in fn:
            if not f.endswith(".gd"):
                continue
            targets = m_index.get(f, [])
            if not targets:
                print("  WARN: %s is new -- add it to %s manually (skipped)" % (f, M_DIR))
                warned += 1
                continue
            for t in targets:
                shutil.copy2(os.path.join(dp, f), t)
            copied += 1
    print("  synced %d script file(s) src -> m%s" % (copied, ("  (%d new, skipped)" % warned) if warned else ""))

    # (2) m\ -> payload\m  (payload also holds the dlls + pckexplorer, untouched)
    if os.path.isdir(PAYLOAD_M):
        shutil.rmtree(PAYLOAD_M)
    shutil.copytree(M_DIR, PAYLOAD_M)

    # (3) zip payload\* -> patcher_payload.zip (contents at archive root)
    if os.path.exists(ZIP_BASE + ".zip"):
        os.remove(ZIP_BASE + ".zip")
    shutil.make_archive(ZIP_BASE, "zip", root_dir=PAYLOAD)
    print("  repacked", ZIP_BASE + ".zip", "(%.1f MB)" % (os.path.getsize(ZIP_BASE + ".zip") / 1024 / 1024))


def main():
    csc = find_csc()
    if not csc:
        sys.exit("csc.exe (Roslyn) not found under Visual Studio.")
    sources = glob.glob(os.path.join(SRC, "*.cs"))
    if not sources:
        sys.exit("no sources in " + SRC)

    print("Refreshing payload from the latest mod source ...")
    refresh_payload()

    os.makedirs(BIN, exist_ok=True)
    args = [csc, "/nologo", "/noconfig", "/nostdlib+", "/target:winexe",
            "/platform:x64", "/langversion:10", "/nullable:enable", "/optimize+",
            "/out:" + OUT]
    for r in REFS:
        args.append("/reference:" + os.path.join(FW, r))
    for logical, path in PAYLOAD_RESOURCES.items():
        if not os.path.exists(path):
            sys.exit("payload file missing: " + path)
        args.append("/resource:%s,%s" % (path, logical))
    args += sources

    print("Compiling", OUT, "(%d sources)" % len(sources))
    rc = subprocess.run(args).returncode
    if rc != 0:
        sys.exit("csc failed (exit %d)." % rc)

    # Publish the ready-to-send copy.
    os.makedirs(DIST, exist_ok=True)
    shutil.copy2(OUT, DIST_OUT)
    sz = os.path.getsize(DIST_OUT)
    print("Built:", OUT, "(%.1f MB)" % (sz / 1024 / 1024))
    print("SEND THIS TO CLIENTS ->", DIST_OUT)


if __name__ == "__main__":
    main()
