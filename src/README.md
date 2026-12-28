# Mod Source

Everything the mod ships. As of v1.4.0 these are **all new files** — none of the
game's original scripts are modified or redistributed, with one deliberate
exception noted below.

## Structure

- `scripts/AccessibilityManager.gd` — the mod's core: screen-reader speech, the
  announce queue, and every global hotkey. 100% new.
- `scripts/PatchLoader.gd` — the hook loader. Watches `SceneTree.node_added` and
  swaps in the patch scripts below as their nodes appear. Holds the
  `SP_PATCHES` / `MP_PATCHES` registry. 100% new.
- `scripts/GlobalVariables.gd` — **the one original game file the mod touches**,
  with a single added call in `_ready()` to start `PatchLoader`. Buckshot
  Roulette has no mod loader, so something has to be the entry point.
- `patches/` — 21 single-player patches, plus **`CONVENTIONS.md`**.
- `multiplayer/patches/` — 13 multiplayer patches.

## How a patch works

Each `*Patch.gd` extends an original game script by resource path and overrides
only the methods that need an announcement, calling `super.Method(...)` so the
original behavior is preserved exactly:

```gdscript
extends "res://scripts/ItemManager.gd"

func PlaceDownItem(gridIndex: int):
    await super.PlaceDownItem(gridIndex)   # the game's real logic, untouched
    _announce_item_placed(...)             # the accessibility half
```

`PatchLoader` attaches it at runtime — the game's own file on disk is never
altered.

## Before editing

Read **[`patches/CONVENTIONS.md`](patches/CONVENTIONS.md)**. It covers choosing
the right override technique, the `await super` rule, the multiplayer
resource-path trap, retroactive patching, and how to smoke-test. Diff against
`../vanilla_baseline/` (a byte-for-byte extraction of the game's PCK) to see what
a patch actually adds.

Build and packaging instructions: **[../BUILDING.md](../BUILDING.md)**.

## License

The original game scripts are proprietary to Mike Klubnika. Only the mod's own
files live here.
