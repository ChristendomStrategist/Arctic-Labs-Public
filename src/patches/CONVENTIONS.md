# Patch-file conventions (Phase 1 — read this before writing any `*Patch.gd`)

This is the authoring guide for the windowless hook architecture established
in Phase 1. It's written for the Phase 2 agents (SP remainder + MP), but
applies equally to any future patch. If something here conflicts with the
plan doc, this file wins for the mechanics — it was written after actually
building and testing the mechanism.

## 1. The mechanism, in one paragraph

`PatchLoader.gd` (`src/scripts/PatchLoader.gd`) is the mod's only entry
point now (bootstrapped by `GlobalVariables.gd:_ready()`). It instantiates
`AccessibilityManager` exactly as before, then watches
`SceneTree.node_added`. The moment a node whose *current* script's
`resource_path` matches a key in the merged `SP_PATCHES`/`MP_PATCHES`
registry enters the tree, `PatchLoader` calls `node.set_script(load(patch_path))`
and logs `"[Buckshot Access] Patched: <original_path>"`. Every original
game script ships **byte-for-byte vanilla**; the mod ships only new files
(`AccessibilityManager.gd`, `PatchLoader.gd`, and the `*Patch.gd` files).

## 2. Empirically confirmed: the timing works

`node_added` fires at **tree-entry**, which Godot dispatches per-node,
strictly before `_ready()` is dispatched for that node (Godot defers
`_ready()` until the whole branch being added has finished entering the
tree). This was verified for real, not just assumed: the Phase 1 smoke test
(`PHASE1_TEST.md`) launched the actual patched game and confirmed, via
`godot.log`, that:
- `"[Buckshot Access] Patched: res://scripts/ShellSpawner.gd"` (and the other
  5 registered files) appears early during scene load, and
- the announcements that depend on those patched scripts' `_ready()`/other
  methods running correctly (e.g. shell-count announcements) still fire with
  correct content.

**No special handling was needed.** `set_script()` right at `node_added`
time, followed by letting the swapped-in script's own (inherited, via
`extends`) `_ready()` run normally, works exactly like Prefix/Postfix
patching in Harmony. Two things that *could* have been landmines, checked
specifically:
- **`@export`/`@onready` values across the swap.** An earlier version of this
  document claimed `@export` values "are assigned by the scene at node
  instantiation, independent of which script is attached" and so survive a
  script swap untouched. **That was wrong, and it crashed multiplayer.**
  `set_script()` builds a FRESH script instance with default values: the
  scene applies its `@export` values when the node is instantiated, which is
  *before* `node_added` fires, so swapping the script there discards every
  scene-wired reference. In `mp_lobby` that wiped `intermediary`,
  `interaction_manager`, `ui_element_to_affect` and friends on all 96
  `MP_ButtonClassMain` buttons at once, and the vanilla code behind them
  dereferences those without guarding — a hard crash on entering multiplayer,
  with nothing useful in `godot.log` because the log buffer dies with the
  process.
  `PatchLoader._try_patch()` now snapshots every
  `PROPERTY_USAGE_SCRIPT_VARIABLE` property and writes it back after the swap,
  on **both** paths. You get this for free — but do not "optimise" that
  snapshot away for the non-retroactive path, which is exactly the bug that
  shipped. See §8b.
- **`_init()` re-running**: not observed to be an issue for any of the 6
  Phase 1 files (none rely on `_init()` for anything the patch needs).

## 3. File naming and location

- One file per patched script: `<OriginalName>Patch.gd`, e.g.
  `ItemManager.gd` -> `ItemManagerPatch.gd`.
- Single-player patches live in `src/patches/`.
- Multiplayer patches live in `src/multiplayer/patches/` — **flat**, using
  the `MP_<Name>Patch.gd` naming already used by this repo's
  `src/multiplayer/scripts/`. The patch file's OWN location/resource path
  does not need to mirror the vanilla nested folder structure — see §5,
  this only matters for the `extends "res://..."` string and the registry
  key, not for where the patch file itself lives.

## 4. The `extends` line

Every vanilla script in this game declares `class_name X extends Node` (or
`extends Resource` for a few resource classes) on line 1 — **all of them**,
not a mix. This means `extends X` (using the global class name) and `extends
"res://scripts/X.gd"` (using the path) are functionally equivalent here.

**Always use the explicit path form anyway**:
```gdscript
extends "res://scripts/ItemManager.gd"
```
not
```gdscript
extends ItemManager
```
Reasons: (a) it's guaranteed correct by construction — it's literally the
registry key, so there's no risk of the global class name resolving to
something unexpected; (b) it doesn't depend on Godot's global class-name
cache being warmed in whatever order scripts happen to load; (c) it avoids
any theoretical collision if a patch file's own top-level symbols ever
shadow a class name.

Do **not** add your own `class_name` line to a `*Patch.gd` file. The patch
is never referenced by class name anywhere (only by its `res://` path, via
`load()` in the registry), and declaring one would just be a second global
name pointing at (almost) the same shape as the original — no benefit, and
one more thing that could collide.

## 5. MP script paths — READ THIS BEFORE TOUCHING `MP_PATCHES`

**The real PCK does NOT use this repo's flattened `src/multiplayer/scripts/`
layout.** Confirmed straight from `vanilla_baseline/multiplayer/scripts/`
(the byte-for-byte extraction from `Buckshot Roulette.vanilla.bak` — this is
ground truth, not `src/multiplayer/scripts/`, which is just this repo's own
flattened source organization):

```
vanilla_baseline/multiplayer/scripts/
├── MP_ControllerManager.gd      <- flat, directly under scripts/
├── MP_CursorManager.gd          <- flat
├── MP_LobbyController.gd        <- flat
├── MP_LobbyManager.gd           <- flat
├── MP_PacketManager.gd          <- flat
├── debugging/                   <- nested subfolder
│   ├── MP_EditorDebug.gd
│   ├── MP_FreeLookCamera.gd
│   └── MP_ParentTest.gd
├── global scripts/              <- nested subfolder, SPACE in the name
│   ├── MP_RoundManager.gd
│   ├── MP_ItemRemover.gd
│   ├── ... (49 files total)
└── user scripts/                <- nested subfolder, SPACE in the name
    ├── MP_HandManager.gd
    ├── MP_ItemManager.gd
    ├── MP_ShotgunInteraction.gd
    ├── ... (37 files total)
```

So the real `res://` path for e.g. `MP_RoundManager.gd` is:
```
res://multiplayer/scripts/global scripts/MP_RoundManager.gd
```
**not** `res://multiplayer/scripts/MP_RoundManager.gd`.

**This is the single biggest gotcha for MP conversion.** Two files with the
SAME short name can even exist in both subfolders at once — e.g.
`MP_ButtonClass.gd` exists in BOTH `global scripts/` and `user scripts/` as
different files. Getting the folder wrong doesn't just fail to patch — the
`extends "res://..."` line would point at a path that either doesn't exist
(load() returns null, script fails silently) or, worse, points at the WRONG
file of the same name in the other subfolder.

**Before writing any `MP_*Patch.gd`, verify the exact path** by checking
where the file actually lives under `vanilla_baseline/multiplayer/scripts/`
— don't infer it from `src/multiplayer/scripts/`'s flat layout, and don't
assume "global" vs "user" from the name alone (check both).

This also explains why `BUILDING.md` lists MP support as "NOT WORKING": the
old build pipeline's payload folder (`build-patcher.py`'s `MOD_SRC` comment
literally says `"flat: scripts\ + multiplayer\scripts\"`) shipped MP scripts
at the flat path, which never matched the PCK's real nested layout — so
`-pce` silently never patched any MP file in production. The registry keys
in `PatchLoader.gd`'s `MP_PATCHES` **must** use the nested paths for the
patching to actually take effect (they're matched against
`node.get_script().resource_path` at runtime, which will be nested, since
the vanilla files ship at their real nested location).

## 6. `super.Method(...)` — the `await` rule

**Check whether the original method uses `await` anywhere in its body (or is
otherwise a coroutine) before deciding whether to write
`super.Method(args)` or `await super.Method(args)`.**

If the original is a coroutine and your patch calls `super.Method(args)`
*without* `await`, the call fires-and-forgets: your override's own function
returns immediately, without waiting for the real body to finish. If ANY
caller elsewhere in the game does `await someNode.Method(args)` expecting to
block until the whole thing completes, that caller will now return early —
a real, silent behavioral regression. Always `await super.Method(...)` when
the original has any `await` in it, even if your own prefix/postfix code has
none.

Quick check: `grep -n "await" vanilla_baseline/scripts/<File>.gd` and see if
any hit falls inside the function you're overriding.

## 7. Insertion-pattern classification (how to choose Prefix vs Postfix vs neither)

Every accessibility insertion in the old modified-copy scripts falls into one
of these. Diagnose which one you're looking at, then apply the matching
technique. Get this wrong and you either duplicate stateful logic (can
double-fire RNG, double-increment counters, etc.) or read stale/wrong state.

- **A — Trailing addition.** The insertion is the LAST thing in the
  function, or the last thing in whichever branch, with nothing of the
  original after it. -> **Postfix**: `super.Method(...)` (or
  `await super.Method(...)`, per §6) first, then your code.

- **B — Leading addition.** The insertion is the FIRST statement in the
  function, and depends on nothing computed later in that function. ->
  **Prefix**: your code first, then call super.

- **C — Mid-function insertion reading only class-MEMBER variables that are
  not mutated between function entry and the original insertion point.**
  Reading those members at function entry (Prefix, before calling super at
  all) gives identical values to reading them at the original point, because
  nothing in between changes them. This trades exact timing (your
  announcement now fires earlier than before) for simplicity and safety —
  accepted throughout Phase 1, since content correctness matters more than
  sub-second timing for a screen-reader announcement.
  **Verify the "not mutated" part by actually reading the function**, don't
  assume it.

- **D — Mid-function insertion reading a function-LOCAL variable, OR a
  member variable that IS mutated earlier in the same function before the
  insertion point, OR a value produced by something stateful/nondeterministic
  (RNG, a counter increment) that must only happen once.** You cannot safely
  Prefix this — re-deriving it would either duplicate real logic (risking a
  second RNG draw, e.g.) or read a stale/pre-mutation value. Use a genuine
  **Postfix**: `await super.Method(...)` first (the ONE real execution, with
  correct RNG/mutation), then reconstruct what you need from state that's
  still valid afterward. Two sub-techniques seen in Phase 1:
  - Reading a member the original also derives from, if it survives the call
    unmutated after (`ItemManagerPatch.PlaceDownItem` uses a simpler Pattern
    C instead, but `ShotgunShootingPatch.PlayShootingSound` re-derives
    `currentRoundInChamber` fresh, post-call, since it isn't mutated by that
    particular function).
  - **Observe-and-diff**: when the exact value needed isn't recoverable
    directly, snapshot a cheap, non-stateful member (a counter, a flag) right
    before calling super, and compare it after, purely to detect WHICH
    internal code path ran (e.g. did an early-return branch execute or not).
    See `ItemManagerPatch.GrabItem()` for a full example (the "spook" early
    return leaves `numberOfItemsGrabbed` unchanged, unlike the normal path).
  - One narrower exception: if the ONLY thing mutated between entry and the
    insertion point is a simple, deterministic, side-effect-free-to-predict
    transform on a member that nothing else can touch concurrently (e.g. a
    single `+= 1` with no `await` between it and the point where you'd read
    it), it's acceptable to predict the post-mutation value in a Prefix
    instead of falling back to Postfix+diff — `RoundManagerPatch.EndMainBatch`
    deliberately did NOT take this shortcut (chose Postfix instead) because
    the win-condition check has a `return` inside a nested branch and Postfix
    was simpler and equally correct; but the option exists if a future file
    needs it and Postfix would be awkward.

- **E — Branch-mirrored Prefix.** Several independent insertions, each at
  the TOP of its own `match`/`if` branch, each depending only on things
  already known at branch-entry (the switched-on value itself, or unmutated
  members/params) — not on anything that branch's OWN original code does
  first. Write a local `match`/`if` in your override, structurally mirroring
  the original's branches, containing ONLY the accessibility calls, executed
  before calling `(await) super.Method(...)`. This is Pattern C/B applied
  per-branch. See `ItemInteractionPatch.InteractWith` (9-way `match`) and
  `RoundManagerPatch.BeginPlayerTurn`/`OutOfHealth`.
  **Preserve the ORIGINAL relative order** between separate announcements
  when mirroring across branches that can both fire in the same call (see
  `BeginPlayerTurn` — the handcuffs announcement must still come before the
  turn announcement, so the mirrored Prefix code emits them in that same
  order even though both now fire earlier than the real insertion points).

- **F — Retarget to a sibling function that receives the same data as
  parameters.** Sometimes the natural insertion point sits in a big
  coroutine and depends on function-LOCAL variables from THAT function, with
  no member-variable escape hatch (Pattern D's tricks don't apply) — but
  that function calls a narrower helper, passing the exact values you need
  as plain parameters. Patch the HELPER instead (usually a clean Postfix on
  it), even though that shifts your announcement's timing relative to the
  surrounding code in the original caller. See `ShellSpawnerPatch.SpawnShells`
  — the original insertion was mid-`MainShellRoutine()` using
  `temp_live`/`temp_blank` (locals), but `MainShellRoutine()` calls
  `SpawnShells(numberOfShells, numberOfLives, numberOfBlanks, shufflingArray)`
  exactly once with those same values as arguments, so the patch overrides
  `SpawnShells()` instead. **Before doing this, confirm the helper has
  exactly one call site** (`grep -rn "FunctionName(" vanilla_baseline/`) —
  if it's called from multiple places for different reasons, hooking it
  would fire your announcement in cases the original never did.

## 8. Virtual dispatch across patched methods (important, and free)

GDScript's `set_script()` produces true virtual dispatch: once a node's
script has been swapped, ANY unqualified call to one of its own methods —
including a call made from INSIDE a `super.Method()` body, i.e. from the
*original* vanilla code — resolves to the most-derived active script. In
other words, if vanilla `BeginPlayerTurn()` internally calls
`SetupDeskUI()`, and both `BeginPlayerTurn` and `SetupDeskUI` have been
independently patched, then `super.BeginPlayerTurn()`'s internal call to
`SetupDeskUI()` invokes the PATCHED `SetupDeskUI()` — not the untouched
vanilla one — automatically.

**This means you never need to worry about call chains between two patched
methods in the same file.** Patch each method independently, using whichever
technique (A–F above) fits ITS OWN insertion point in isolation. The
composition across methods just works. This is what makes
`RoundManagerPatch.gd`'s `BeginPlayerTurn` -> `SetupDeskUI` chain (two
separate original insertions, two separate announcements, correct relative
order) come out right without any special glue code between them.

## 8b. Bootstrap timing and RETROACTIVE patching (corrected after Phase 1)

Phase 1's §2 claim that every patch lands before `_ready()` was **only half
right**, and the Phase 1/2 smoke tests didn't catch it because the log line
`"PatchLoader added to scene tree"` was printed right after a *deferred*
`add_child` — i.e. it announced success before the node had actually entered
the tree. What really happened:

- `GlobalVariables._ready()` created PatchLoader and queued it with
  `call_deferred("add_child", ...)`, so `PatchLoader._ready()` — where
  `node_added` was connected — didn't run until the END of that frame.
- By then the entire menu scene was already built, so **every menu-scene node
  had entered the tree unhooked and was never patched at all**, while
  later-loading scenes (multiplayer) patched fine. That asymmetry is exactly
  what made it look like it was working.

Fixed by splitting the hook installation out of `_ready()` into
`PatchLoader.install_hooks(tree)`, which `GlobalVariables._ready()` now calls
**synchronously** (passing its own `get_tree()`, since PatchLoader isn't in the
tree yet). Two consequences you must know when writing a patch:

1. **Some nodes are patched retroactively.** Measured on the real game: at
   `GlobalVariables._ready()` time, 56 target nodes already exist (the whole
   menu scene — 52 `ButtonClass` buttons plus `MenuManager`, `OptionsManager`,
   `ControllerManager`, `MP_LobbyManager`). `install_hooks()` sweeps the
   existing tree for these; they're logged with a `(retroactive)` suffix.
   Everything that loads later takes the normal pre-`_ready()` path.

2. **Every swap preserves member state, but a retroactive one does NOT re-run
   `_ready()`.** `PatchLoader` snapshots every
   `PROPERTY_USAGE_SCRIPT_VARIABLE` property before the swap and writes it
   back after, on both paths — see §2 for why the non-retroactive path needs
   it just as much (scene-applied `@export` values), and what broke when it
   didn't have it.

   What it can't do is re-run `_ready()` — calling the patched `_ready()` would
   re-run vanilla's body via `super._ready()`, risking double-connected signals.
   **So if your patch overrides `_ready()`, also give it an
   `_a11y_post_swap()`** containing ONLY the accessibility half (never
   `super._ready()`). `PatchLoader` calls it after a retroactive swap. See
   `ControllerManagerPatch.gd`, `MP_ControllerManagerPatch.gd`,
   `HeavenManagerPatch.gd`. If your patch doesn't override `_ready()`, ignore
   all of this — nothing to do.

**Verifying:** a correct boot logs `"PatchLoader hooks installed - watching for
N patch target(s)"` as one of the FIRST lines, then a burst of
`"Patched: ... (retroactive)"` lines, then `"Retroactively patched N node(s)"`.
If you ever see the hooks-installed line appear *after* the game's own scene
logs, the bootstrap ordering has regressed — that's the bug above coming back.

## 9. Registering a patch

Add one line to the correct dictionary in `src/scripts/PatchLoader.gd`:
```gdscript
const SP_PATCHES := {
    ...
    "res://scripts/YourFile.gd": "res://patches/YourFilePatch.gd",
    # --- Phase 2 Agent A: add remaining single-player entries BELOW this line ---
}
```
or the `MP_PATCHES` dictionary for multiplayer (get the key path right per
§5). SP and MP agents each own one dictionary — don't edit the other one, to
avoid merge collisions.

## 10. Smoke-testing your patch

See `PHASE1_TEST.md` for the exact commands. Short version: build a scratch
copy of the vanilla exe, drop your new/changed `.gd` files into a folder
tree matching their `res://` paths, run `GodotPCKExplorer.Console.exe -pce`
against it, launch the result briefly, then read
`%APPDATA%\Godot\app_userdata\Buckshot Roulette\logs\godot.log` for:
- `"[Buckshot Access] Patched: <path>"` for every file you expect patched
- no `SCRIPT ERROR` / stack trace
- for content verification without a screen reader: `AccessibilityManager.announce()`
  also logs every announced string as `"ANNOUNCE: <text>"` in the SAME log
  (via its `_write_log()` — see `AccessibilityManager.gd:85-102`), so you can
  confirm both WHAT was announced and in WHAT ORDER just by reading the log,
  even without audio.

## 11. Regression test: entering multiplayer

The multiplayer-entry crash (§2) was invisible to every earlier smoke test,
because those only ever booted to the main menu — and the menu scripts are
patched through the *retroactive* path, which was the one path that already
preserved properties. Anything loading later took the unprotected path.

Test multiplayer entry directly after any change to `PatchLoader.gd`. You do
not need to drive the UI: `MP_CommandLineChecker` jumps straight to
`mp_lobby.tscn` when the game is launched with

```
"Buckshot Roulette.exe" x +connect_lobby 109775244
```

The leading dummy argument matters — the checker reads `args[1]`/`args[2]`.
The join itself fails harmlessly (the lobby id is fake); loading the lobby
scene is what exercises the crash. A good run stays alive with ~96
`"Patched: .../MP_ButtonClassMain.gd"` lines in
`accessibility_log.txt`; the bug produced a hard exit a few seconds in.

**Check `accessibility_log.txt`, not `godot.log`, when diagnosing a crash.**
The mod's own log is written line-by-line and survives; `godot.log` is
buffered in 8 KB blocks, so a hard crash takes the most recent — i.e. most
relevant — output with it, which is why the crash first appeared to produce
no errors at all.
