# Building from Source

How the mod is built and how to modify it. Rewritten for the **windowless
(hook-based) architecture** introduced in v1.4.0 — if you remember this document
describing 22 modified copies of the game's scripts, that approach is gone; see
"What changed in 1.4.0" at the bottom.

---

## Overview

The mod ships **only its own new files**. It never modifies, and never
redistributes, any of the game's original scripts. At runtime it attaches to the
game's own code by swapping in subclasses of the original scripts as their nodes
enter the scene tree.

Patching a player's game means:

1. Split the player's exe into an engine stub + the embedded PCK.
2. Add the mod's new `.gd` files into that PCK (nothing is replaced except the
   single bootstrap file below).
3. Re-embed the PCK into the stub, and drop the screen-reader DLLs and
   `override.cfg` beside the exe.

The only original game file that is touched at all is `scripts/GlobalVariables.gd`,
which gets one added call in `_ready()` to start the mod. Everything else the mod
does hangs off that single entry point.

---

## How the hook architecture works

- **`src/scripts/PatchLoader.gd`** is the entry point. `GlobalVariables._ready()`
  creates it and calls `install_hooks(get_tree())` **synchronously**.
- `install_hooks()` connects `SceneTree.node_added` and then sweeps the nodes
  already in the tree. When a node whose script's `resource_path` matches an entry
  in the `SP_PATCHES` / `MP_PATCHES` registry appears, PatchLoader calls
  `node.set_script(<patch script>)`.
- Each **`*Patch.gd`** file `extends` the original script by path and overrides
  only the methods that need an announcement, calling `super.Method(...)` so the
  original behavior is preserved exactly. This is the GDScript equivalent of a
  Harmony Prefix/Postfix patch.

**Read [`src/patches/CONVENTIONS.md`](src/patches/CONVENTIONS.md) before writing or
editing any patch.** It is the authoritative guide and covers, with worked
examples: the A–F insertion-pattern classification (how to decide between Prefix,
Postfix, observe-and-diff, and retargeting), the `await super.Method()` rule, the
multiplayer resource-path trap, retroactive patching and `_a11y_post_swap()`, and
the smoke-test recipe.

### Source layout

```
src/
├── scripts/
│   ├── AccessibilityManager.gd   # the mod's core: TTS, hotkeys, announce queue (100% new)
│   ├── PatchLoader.gd            # the hook loader + patch registry (100% new)
│   └── GlobalVariables.gd        # the ONE touched original: one added call in _ready()
├── patches/                      # 21 single-player patches + CONVENTIONS.md
└── multiplayer/patches/          # 13 multiplayer patches
```

`vanilla_baseline/` (repo root, gitignored, never shipped) holds the game's own
`.gd` scripts, extracted from a clean copy. It is the reference you diff against
when writing a patch. Regenerate it with:

```bash
GodotPCKExplorer.Console.exe -e "<game>\Buckshot Roulette.vanilla.bak" vanilla_baseline
```

`-e` extracts the **whole** archive (~710 MB, mostly compiled scenes and imported
media under `.godot/`). Only the scripts are useful for diffing, so delete
everything else afterwards — it is the developer's copyrighted content and must
never be committed or redistributed:

```bash
find vanilla_baseline -type f ! -name "*.gd" -delete
find vanilla_baseline -type d -empty -delete
```

---

## Tools required

- **GodotPCKExplorer** — `prism_build/tools/pckexplorer/GodotPCKExplorer.Console.exe`
- **.NET SDK 8** — builds the patcher (`dotnet --version`)
- A legitimate **Buckshot Roulette** v2.2.0 hotfix 6 install

Godot PCK format version for this game: **`2.4.1.1`** (Godot 4.1.1).

---

## Building the patcher

The patcher is a self-contained WinForms app that carries the mod as an embedded
zip and rebuilds the player's game on their machine.

```bash
cd patcher/src && dotnet publish -c Release -o ../build/publish
```

Before publishing, refresh the payload so the embedded zip isn't stale:

1. Copy the current `src/scripts/{AccessibilityManager,PatchLoader,GlobalVariables}.gd`,
   `src/patches/*.gd`, and `src/multiplayer/patches/*.gd` into
   `patcher/build/payload/m/` under the matching `res://` layout
   (`m/scripts/`, `m/patches/`, `m/multiplayer/patches/`).
2. Re-zip `patcher/build/payload/` to `patcher/build/patcher_payload.zip`.
3. Publish (above), then copy the result to `patcher/dist/BuckshotAccessPatcher.exe`.

The `.csproj` embeds `../build/patcher_payload.zip` under the logical name
`payload.zip`, which `MainForm.cs` reads at runtime.

### Testing the patcher without the GUI

`Program.cs` has a hidden CLI mode used for automated smoke tests:

```bash
BuckshotAccessPatcher.exe --patch    "<path>\Buckshot Roulette_windows"
BuckshotAccessPatcher.exe --unmodify "<path>\Buckshot Roulette_windows"
```

---

## Smoke-testing a build

1. `--unmodify` to get back to a clean game, then `--patch`.
2. Launch the game and check
   `%APPDATA%\Godot\app_userdata\Buckshot Roulette\logs\godot.log`:
   - `[Buckshot Access] PatchLoader hooks installed - watching for N patch target(s)`
     should be one of the **first** lines. If it appears after the game's own scene
     logs, the bootstrap ordering has regressed and early scenes won't be patched.
   - a burst of `[Buckshot Access] Patched: <path>` lines
   - **zero** `SCRIPT ERROR`
3. The mod's own log,
   `%APPDATA%\Godot\app_userdata\Buckshot Roulette\accessibility_log.txt`, records
   every spoken string as `ANNOUNCE: <text>` — so you can verify what would be
   said, and in what order, without a screen reader running.

A clean boot proves the patch applies and the hooks attach. It does **not** prove
every announcement is right — do a real playthrough with a screen reader before
shipping.

---

## Modifying the mod

**Adding an announcement to game behavior** → add or edit a `*Patch.gd` in
`src/patches/` (or `src/multiplayer/patches/`), following
`src/patches/CONVENTIONS.md`, and register it in `PatchLoader.gd`'s `SP_PATCHES`
or `MP_PATCHES`. Never edit the game's original scripts.

**Adding a hotkey or changing speech behavior** → edit
`src/scripts/AccessibilityManager.gd` directly; it's entirely the mod's own file.
Remember to update the F6 help text, the README key table, and `CHANGELOG.md`.

**Bumping the version** → `MOD_VERSION` in `AccessibilityManager.gd` (announced at
startup) plus a `CHANGELOG.md` entry.

---

## Game information

- **Game:** Buckshot Roulette v2.2.0 hotfix 6 · **Engine:** Godot 4.1.1
- **PCK version:** 2.4.1.1 · **Platform:** Windows (Steam)

---

## What changed in 1.4.0

The mod used to ship modified copies of 34 of the game's scripts and swap them
into the PCK wholesale. That meant redistributing the developer's code, re-doing
the whole port on every game update, and — because the multiplayer files were
being written to a flat path when the game actually nests them under
`multiplayer/scripts/global scripts/` and `.../user scripts/` — multiplayer
patches that silently never applied at all.

The hook architecture replaces all of it: originals stay vanilla, the mod ships
only new files, and a mismatch now shows up as a missing `Patched:` line in the
log instead of failing silently.

---

## License & legal

The mod does not redistribute any copyrighted game code or assets — as of 1.4.0
that is literally true of every shipped file. Users must own a legitimate copy of
Buckshot Roulette. Building requires the original executable, which comes only
with purchase of the game.
