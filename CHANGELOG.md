# Buckshot Roulette Access — Version 1.4.0

A rebuild of how the mod attaches to the game, plus a faster way to use items.

## Changed

- **The mod no longer replaces any of the game's own script files.** It used to
  ship modified copies of 34 of the game's scripts and swap them into your game
  during patching. Now it ships only its own new files and attaches to the
  game's code while it runs, leaving every original game file untouched. The
  mod announces what it hooked into at startup, so problems are far easier to
  diagnose from a log.
- Practical effects: the patcher's payload is much smaller, the mod is far more
  likely to survive a future game update instead of breaking outright, and the
  claim that the mod ships no original game code is now literally true.

## Fixed

- **Entering multiplayer crashed the game.** The mod attaches to the game's own
  scripts by swapping a script onto each node as it appears — but that swap also
  reset the values the scene had wired into that node. In the multiplayer lobby
  all 96 menu buttons lost their internal connections at once, and the game died
  a few seconds later. Those values are now carried across the swap, so nothing
  is lost. Single player was unaffected, which is why this got past the earlier
  testing; there is now a dedicated multiplayer regression test so it can't slip
  through the same gap again.

- **Multiplayer accessibility was silently doing nothing for most scripts.**
  The mod's multiplayer files were being installed to the wrong location inside
  the game — a flat folder, when the game actually keeps those scripts in two
  nested folders. The game kept using its own unmodified versions, so the
  multiplayer announcements simply never ran. All of them are now attached at
  the correct locations. This is the root cause behind a number of long-standing
  "multiplayer doesn't announce X" reports.
- **Alt+C spoke a help prompt instead of your opponent's items.** Two separate
  causes, both fixed. The keypress was clearing the opponent selection it was
  about to read, so even the documented "press F first, then Alt+C" answered
  "Press F to pick an opponent first". And Alt+C refused to do anything at all
  until you had pressed F — an instruction standing between you and what you
  asked for. **Alt+C now just works on its own**: it reads the opponent you
  picked with F if you picked one, otherwise it picks one for you, and it names
  whose items it is reading either way. In single player it reads the Dealer's
  items. (Ctrl+Alt+C reaches the same function and behaves identically.)

## New

- **Quick-activate: press 1 through 8 to use an item in your hand directly.**
  The numbers follow your item grid as it is right now, so 1 is always your
  first item — if that is a magnifying glass, 1 uses the magnifying glass. Works
  in both single player and multiplayer, and refuses with a spoken reason when
  an item cannot legally be used, exactly like Enter does.
- **The mod says its version when it starts**, so a bug report can state which
  build it came from.

## Invite friends, and the kick menu

Both of the mod's spoken pop-up lists now behave identically — the same keys do
the same things in each, instead of each having its own rules.

The kick menu (Ctrl+Alt+K) gained everything listed below that applies to it:
**F2 repeats**, only **Backspace or Escape** cancel, other keys are ignored,
**Home/End** jump to the ends, and entries are read as "name, 2 of 3". Position
matters most here — a kick is irreversible and lands on a real person, so you
should know exactly who is selected before pressing Enter.

The spoken invite picker (which replaces Steam's unreadable overlay) got a pass:

- **A stray keypress no longer throws the invite away.** Any key that wasn't
  Up, Down or Enter used to cancel it silently — including F2, the key you'd
  naturally press after mishearing a name. Now **F2 repeats** the current entry,
  only **Backspace or Escape** cancel, and anything else is ignored.
- **Entries say where you are and who can actually join:** "name, what they're
  doing, 3 of 7", instead of just a name with no position and no status.
- **Friends already in Buckshot Roulette are listed first** and counted up front
  ("2 already in Buckshot Roulette"), since they're the ones who can accept
  immediately. Order is otherwise stable between opens.
- **Home and End** jump to the first and last friend.
- Sending an invite now says what to expect — that it's a Steam invite the other
  person still has to accept.

---

# Buckshot Roulette Access — Version 1.3.1

Full gameplay-accuracy audit: every item description and item-use announcement
was checked against the game's own code and the current game version's rules.

## Fixed

- **Expired medicine description said "forty percent."** The 40/60 odds are
  from before game update 1.2.1 — the game has been a straight coin flip since
  (verified in the game's MedicineManager code: it is exactly 50/50). Space on
  expired medicine now says "Fifty fifty: regain two charges, or lose one."

## Verified correct (no changes needed)

- All other item descriptions match the current game rules (handcuffs, beer,
  magnifying glass, cigarettes, hand saw, inverter, burner phone, adrenaline,
  jammer, turn order remote).
- Burner phone: never claims the chambered shell, numbers shells the way
  players count them, and handles the "too few shells, no information" case in
  both single player and multiplayer.
- Multiplayer keeps magnifying glass and burner phone reveals PRIVATE to the
  player who used them; everyone else only hears that the item was used.
- The multiplayer match-customization item list intentionally skips item id 7,
  exactly matching the game's own customization dictionary.
- Medicine results announce the real amounts from the game event, so they can
  never drift from what actually happened.

# Buckshot Roulette Access — Version 1.3

Multiplayer fixes and new lobby tools, built from the game's own rule code.

## Fixed

- **Adrenaline now follows the game's real rules.** The game forbids stealing an
  adrenaline with adrenaline, and greys out items you can't use right now (a
  handsaw when the barrel is already sawed, a jammer with no targets, adrenaline
  when there's nothing to steal). The mod used to bypass those grey-outs — which
  is also how you could get stuck in an empty steal. It now tells you WHY
  instead: "You can't steal adrenaline", "There is nothing you can steal right
  now", and steal-grid slots holding adrenaline say "can't steal".
- **Stuck in an adrenaline steal? Backspace cancels it.** Runs the exact same
  recovery the game's own timeout uses — no more relaunching.
- **Jammer announcements say who actually skips.** "yael jams you. You will skip
  your next turn" — previously the phrasing read as if the jammer skipped.
- **Burner phone with two or fewer shells** now says what the game means: "How
  unfortunate. With two or fewer shells left, the phone has nothing to tell you."
  (Before, it silently said nothing useful.)
- **Snappier speech while arrowing through combat.** Slot names now speak
  instantly instead of waiting two physics frames for the mouse raycast.
- **Duplicate item-use announcements** (the same "uses cigarettes" twice in a
  row) are filtered.
- **"Someone joined the lobby"** — when Steam hasn't loaded a stranger's name
  yet, the mod says "Someone joined" and follows up with their real name a
  moment later, instead of announcing garbage.

## New

- **Control L — who's in this lobby?** Works on a focused lobby in the search
  list (when the host runs this mod, you hear every member's name before
  joining; otherwise the seat count) and inside a lobby you've joined.
- **Alt C — read an opponent's items.** Press F to pick an opponent, then Alt C
  lists everything in their hand. Plain C still jumps back to your own items.
- **Search range button now speaks.** Pressing it announces "Search range: near
  you / far, your wider region / worldwide" and re-runs the search.
- **Kick menu moved to Control Alt K** (was K) so it can't open by accident;
  it's a locked menu — up and down choose, Enter kicks, Backspace closes.

---

# Buckshot Roulette Access — Version 1.2.1

Multiplayer combat fixes, diagnosed from two testers' logs of the same match.

## Fixed

- **Using the wrong item ("I pressed the inverter, it used cigarettes").** Two causes,
  both fixed: key-repeat could silently bounce focus to a neighboring slot right
  before Enter landed, and the game's own Enter went through its mouse raycast,
  which lags keyboard focus. Enter on one of your item slots now uses EXACTLY the
  item the mod just announced — resolved from the game's internal inventory, the
  same way adrenaline stealing already works. You also hear "Using <item>" the
  moment you press Enter.
- **Burner phone announced stale results.** The first phone of a match was right;
  every one after that spoke the PREVIOUS phone's shell. It now always reads the
  fresh reveal for that use.
- **Shell counter (A and S keys) wrong for the joining player.** The host secretly
  withholds the live shell order from other players (anti-cheat), so counting it
  directly only ever worked for the host. Non-host players now use a tracked tally:
  seeded at each load, minus every shot and beer, adjusted when ANYONE uses an
  inverter (before, only your own inverters were counted).
- **"X shoots Y" was spoken two or three times per shot.** Now exactly once.

---

# Buckshot Roulette Access — Version 1.2

**Match Settings, rebuilt from the ground up.** The old slider system is gone;
this one reads every value straight from the game's internal state.

## Fixed

- **Arrow keys no longer "move on their own."** Holding or long-pressing an arrow
  used to let the engine's own focus jump around the settings grid, reading out
  random values (the "1, 2, 1" bug). The mod now owns all four arrows, including
  key repeats, while Match Settings is open.
- **Left/Right can no longer trigger buttons.** Previously, pressing Right while
  on "Revert to default" actually reverted all your settings, and Right on Save
  or Cancel closed the screen. Arrows now only ever adjust values; Save, Cancel
  and Revert respond to Enter alone — and speak what they did.
- **Every value is now read from the game's internal state, not the screen.**
  Starting health (drawn as pictures, never text) now speaks its real number, and
  every "random" setting actually says "random" instead of a question mark or
  nothing.
- **Shell sequences are finally usable.** Blanks and lives are read together
  ("Sequence 2, blanks 3. Lives, 1") since they share one ten-shell limit.
- **Items say their names.** "Burner phone, max per player, 4" instead of nine
  identical "per player" stops in a row.

## New

- **A sensible order:** Skip intro → Number of rounds → Editing round → Starting
  health → each item by name → shell sequences 1 to 4 → Revert / Cancel / Save.
- **Page Up / Page Down** jump between the four groups (general, items, shell
  sequences, buttons). **Home / End** jump to the first / last setting.
- **R randomizes the focused setting** — starting health, a shell sequence, or a
  sequence's item count — using the game's own random option.
- **Enter on Save / Cancel / Revert speaks the outcome**, for example "Settings
  saved. Back to lobby."

---

# Buckshot Roulette Access — Version 1.1

This update focuses on **online multiplayer**, which was previously unusable with a
screen reader. Everything below happens in the multiplayer lobby.

## Fixed

- **The lobby now takes keyboard focus the moment you enter it.** You no longer
  have to use OCR or a mouse to click the first option before the menu responds.
  Focus is also kept alive as you move around, so the menu never falls silent.
- **Every lobby screen now announces itself and lands you on the right control** —
  entering the lobby, opening Match Settings, opening Lobby Search, and any pop-up
  window.
- **The private/public setting now speaks when you change it:** "Lobby is now
  public, anyone can join" or "Lobby is now friends only, private." You can finally
  tell whether your game is open to everyone.
- **The player-limit setting now announces the new number** each time you change it.
- **Match Settings options now read their current value** — for example
  "per player, 2" or "max on table, 32" — so you know what each one is set to.
- **Error pop-ups are now read aloud.** A failed join by ID now says, for example,
  "Failed to join. The lobby no longer exists," instead of leaving you on a silent
  Close button.

## New

- **Lobby Search now tells you the result:** "3 lobbies found. Arrow down to a
  lobby, then Enter to join," or "No lobbies found. Press Refresh to search again."
- **Each search result reads out** as "Lobby 1, 2 of 4 players. Enter to join," so
  you can browse and join a game by ear.

## Reminder

- **Escape backs you out one level anywhere in the lobby:** it closes an open
  pop-up, then Match Settings or Search, then leaves the lobby, then returns to the
  main menu — announcing each step.

## Known issues

- Multiplayer lobby search is brand new. If the arrow keys don't move you onto the
  lobbies it finds, please report it.
