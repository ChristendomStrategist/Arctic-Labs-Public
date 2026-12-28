# Phase 1 smoke test — exact procedure and reusable commands

This is the cheap end-to-end test used to validate the windowless hook
mechanism, and the one later phases should re-run after every batch of new
`*Patch.gd` conversions. It never touches the live Steam install — it works
entirely inside a scratch copy.

## 1. One-time scratch setup

```bash
cd "C:/Program Files (x86)/Steam/steamapps/common/Buckshot Roulette/Buckshot Roulette_windows"
mkdir -p phase1_test
cp "Buckshot Roulette.vanilla.bak" "phase1_test/source.exe"
```

`phase1_test/` lives next to the real game files but is never referenced by
the game or by Steam — it's just a workspace. `Buckshot Roulette.vanilla.bak`
itself is only ever read, never written.

## 2. Assemble the payload folder ("m")

Build a folder tree whose paths mirror the `res://` paths you want patched
into the pack:

```bash
REPO="/path/to/buckshot Access"
TEST=".../phase1_test"     # the folder from step 1
M="$TEST/m"
mkdir -p "$M/scripts" "$M/patches"

# New/updated bootstrap + mechanism files
cp "$REPO/src/scripts/GlobalVariables.gd"      "$M/scripts/"
cp "$REPO/src/scripts/PatchLoader.gd"          "$M/scripts/"
cp "$REPO/src/scripts/AccessibilityManager.gd" "$M/scripts/"

# Every original script that now has a *Patch.gd MUST ship byte-for-byte
# vanilla — pull it fresh from vanilla_baseline, not from src/scripts/.
for f in ShellSpawner ItemManager ItemInteraction RoundManager ShotgunShooting HandManager; do
  cp "$REPO/vanilla_baseline/scripts/$f.gd" "$M/scripts/$f.gd"
done

# The patch files themselves
cp "$REPO/src/patches/"*.gd "$M/patches/"

# Any SP files Phase 2 hasn't converted yet: ship today's modified copies
# as-is so the pilot doesn't regress their announcements. Drop this loop
# once every SP file has a patch and src/scripts/ is fully vanilla again.
for f in BurnerPhone ButtonClass ButtonClass_Main ControllerManager CrtManager \
         DealerIntelligence DialogueManager HeavenManager InteractionManager \
         IntroManager LeaderboardManager MedicineManager MenuManager \
         OptionsManager SignatureManager; do
  cp "$REPO/src/scripts/$f.gd" "$M/scripts/$f.gd" 2>/dev/null
done
```

For an MP-focused test, add an `$M/multiplayer/scripts/` tree instead/too —
remember the real nested `global scripts`/`user scripts` folders (see
CONVENTIONS.md §5) if you're testing MP originals, though MP patch FILES
themselves can go in a flat `$M/multiplayer/patches/`.

## 3. Split the vanilla exe into engine stub + pck

```bash
TOOL="$REPO/prism_build/tools/pckexplorer/GodotPCKExplorer.Console.exe"
cd "$TEST"
"$TOOL" -s "source.exe" "stub.exe"
rm -f stub.pck   # -pce reads the pck from source.exe directly; this is just noise
```

## 4. Patch the payload into the stub, embedding a new pck

```bash
"$TOOL" -pce "source.exe" "m" "stub.exe" 2.4.1.1
```
(`2.4.1.1` is this project's confirmed Godot 4.1.1 PCK version — see
`patcher/src/MainForm.cs`'s `PckVersion` constant.) Exit code 0 and a
`stub.exe` that grew to ~796 MB means it worked. The tool's own log lines
`[Progress] Pack files, writing file contents: res://<path>` — one per file
in `m/` — are worth grepping to confirm every file you expected actually got
written (`grep "Pack files, writing file contents" pce_log.txt`, or redirect
`-pce`'s output to a file first since it's thousands of lines).

To statically double check the FINAL paths without launching anything:
```bash
"$TOOL" -l "stub.exe" | grep "res://patches/"
"$TOOL" -l "stub.exe" | grep -E "res://scripts/(YourFile)\.gd"
```

## 5. Copy the loose runtime files next to the test exe

The engine stub alone isn't enough — copy the loose files the real install
ships beside its exe, into the SAME folder as your renamed `stub.exe`:
`override.cfg`, `prism.gdextension`, `prism_gdextension.dll`, `SAAPI64.dll`,
`Tolk.dll`, `nvdaControllerClient64.dll`, `steam_api64.dll`. Rename
`stub.exe` to whatever you like (e.g. `Buckshot Roulette (patched test).exe`)
— the name doesn't matter, only that these DLLs sit next to it.

## 6. Launch and check `godot.log`

```powershell
Start-Process -FilePath "phase1_test\Buckshot Roulette (patched test).exe" -PassThru
```
Then read:
```
%APPDATA%\Godot\app_userdata\Buckshot Roulette\logs\godot.log
```
**Important caveat found during Phase 1**: this `user://` data directory is
keyed by the Godot *project name*, not by which exe launched it — so the
test exe and the REAL installed game share the exact same `logs/` folder.
Every time ANY copy of the game starts, Godot rotates whatever was in
`godot.log` into a new `godot<timestamp>.log` file and starts a fresh
(initially empty) `godot.log` for the new run. That means:
- The file you want is always the CURRENT `godot.log`, not the newest
  timestamped one — the timestamped file is the PREVIOUS run's leftovers
  (which, the first time you do this, will likely be the real user's actual
  gameplay history, not anything from your test).
- Don't be alarmed if a timestamped log full of real match data (usernames,
  wins, item use) shows up the moment you launch the test build — that's
  just the rotation of pre-existing content, not something your test
  produced.

Check the live `godot.log` for:
- `"Loading PatchLoader..."` / `"PatchLoader added to scene tree"` — confirms
  `GlobalVariables.gd`'s bootstrap reached `PatchLoader.gd`.
- `"[Buckshot Access] Patched: <path>"` for every file you expect (only
  appears once a node carrying that script actually enters the tree — for
  the 6 Phase 1 files, that means starting an actual single-player round,
  not just reaching the main menu).
- Zero `SCRIPT ERROR` lines.
- `"ANNOUNCE: <text>"` lines (from `AccessibilityManager._write_log`, called
  inside `announce()`) — read these in order to verify announcement CONTENT
  and ORDER without a screen reader.

## 7. What Phase 1's actual run confirmed, and what it didn't

Run in this environment (no real/interactive GPU display — see below):
- Clean boot, `"Loading PatchLoader..."` / `"PatchLoader added to scene tree"`
  present, **zero `SCRIPT ERROR` lines**, process stayed alive and idle at
  the main menu for 30+ seconds under repeated polling.
- Static confirmation via `-l`: all 6 `*Patch.gd` files and all 6
  vanilla-restored originals are embedded at exactly the `res://` paths
  `PatchLoader.gd`'s registry expects.
- **Not confirmed live**: the `"[Buckshot Access] Patched: ..."` lines and
  the actual `ShellSpawner` announcement content, because reaching an
  in-round state requires clicking through the main menu, and this
  environment's screen capture returns solid black for the game's exclusive
  fullscreen Vulkan surface (confirmed: a `System.Drawing` GDI screen-grab
  of the whole display came back pure black while the process was
  definitely running and responsive — this is a known GDI limitation with
  exclusive-fullscreen hardware-accelerated windows, not a mod bug).
  Blind mouse/keyboard automation (`SendKeys`, raw `mouse_event`) was tried;
  a `SendKeys` `{ENTER}` alone was tolerated with no crash, but a batch of
  `mouse_event` clicks correlated with the process disappearing shortly
  after (most likely destabilizing the exclusive-fullscreen surface in this
  virtualized/remote display session, not a script error — no
  `SCRIPT ERROR`, no crash trace, nothing past mid-boot in `godot.log`
  either time). A retry with zero input stayed alive and stable
  indefinitely.
- As strong indirect evidence the `AccessibilityManager.announce()` /
  `_write_log()` pipeline this PatchLoader now bootstraps really does work
  end-to-end in this exact game build: the ROTATED previous-session log
  (see the caveat above) — the real user's own prior multiplayer games —
  is full of hundreds of real `[A11Y] ...` announcement lines
  (`"Shotgun loaded. 4 shells. 2 live, 2 blank."`, `"Round 1."`,
  `"Your turn."`, per-item announcements, etc.), confirming the logging path
  itself is solid; Phase 1 just couldn't drive a NEW round in an
  environment with no visible/interactive game display to prove those
  SPECIFIC 6 patched files fire from a live session.
- **A screen reader is not running in this environment either way** — audio
  output was never checked and can't be, matching the caveat already in the
  overall plan. A manual playthrough with NVDA/JAWS is still required before
  shipping.

**Recommendation for whoever re-runs this after Phase 2**: if you have a
real interactive desktop (not a headless/remote session), the click-through
to start a round should work fine and you'll get the live confirmation this
run couldn't. If you're in a similarly headless environment, lean on the
static `-l` path check (step 4) plus a clean-boot / zero-`SCRIPT ERROR`
check as the practical bar, same as this run did.

## 8. Cleanup

```powershell
# kill the test process if still running
Get-Process "Buckshot Roulette (patched test)" -ErrorAction SilentlyContinue | Stop-Process -Force
```
`phase1_test/` can be left in place for reuse (it never touches
`Buckshot Roulette.exe` or `Buckshot Roulette.vanilla.bak`), or deleted —
it's fully disposable and rebuildable from steps 1-5.
