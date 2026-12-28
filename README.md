# Voice of the Frontiers

A screen-reader accessibility companion for **Star Traders: Frontiers**, for
blind and low-vision players.

Star Traders: Frontiers is a native cocos2d-x game with no mod loader, so this
is **not an injected mod**. It is a separate small program that runs alongside
the game, reads what is on screen, and speaks it through your screen reader
(NVDA, JAWS, or SAPI). It never modifies the game or its files.

## Requirements

- Windows 10 or 11
- Star Traders: Frontiers (Steam)
- A screen reader (NVDA or JAWS); without one it falls back to SAPI voices
- .NET Framework 4.8 (already part of Windows)

## Install & run

1. Unzip anywhere (not inside Program Files).
2. Start Star Traders: Frontiers.
3. Run `VoiceOfTheFrontiers.exe`. It finds the game on its own and says
   "Connected to Star Traders Frontiers." Keep it running while you play.

You can start it before or after the game; it reconnects if you restart the
game. Starting it twice just says "Voice of the Frontiers is already running."

It reads the game's own class information when it connects, so it keeps
working after most game updates (including the November 2026 one).

## What's new in 0.5.0

- **First-letter navigation.** Press a letter to move to the next item that
  starts with it; press it again for the one after, round to the top. In a
  list it goes through the list's rows, including rows further down that are
  not on screen yet (the list is scrolled for you: the first search in a long
  list can take a few seconds, later ones are quick). On grouped screens it
  looks in your group first, then the rest of the screen, opening a closed
  group if it has to. Numbers in front of a name are skipped ("22 Strength" is
  under S). If nothing starts with the letter, the focus stays and nothing is
  said.
- **The game's letter shortcuts are now Shift and the letter.** The game uses
  most letters as shortcuts (A Star Atlas, T crew, F faction politics, C
  contacts, S ship status, X missions, ...): hold Shift with them. Number keys
  and Space are unchanged.
- **Backspace goes back.** It presses the screen's Back, Close or Cancel
  button (in the game menu, Continue). A window without one gets the game's
  Escape. On the map, in a story or in a battle it says "Nothing to go back
  to" (Escape there still opens the game menu).
- Letters and Backspace still type in text fields, also right after you press
  Enter on one, and go to the game on the Key Binding screen while it waits
  for a new key.
- Keys pressed with your screen reader's key (NVDA+T, NVDA+arrows) or the
  Windows key (Win+D) are no longer taken by the companion.

## What's new in 0.4.0

- **Combat is rebuilt, and tested in live fights.** Ship and crew combat each
  have their own layout, with your orders first, the cards next and End Turn
  after; each ship's readouts are a group of their own.
- **Each ship-combat turn starts on your first weapon in range.** Enter fires
  it ("plasma cannon, firing"), Enter again cancels it. Repeat Firing Orders
  fires last turn's weapons. Control+Enter ends the turn from anywhere. When no
  weapon can reach, the battle line says "no weapon in range".
- **Plain Enter no longer ends the turn.** The game's own End Turn key used to
  get through when you activated an item; now Enter only does what the
  focused item does.
- **Turn news is grouped by ship, with how much changed:** "Our ship: hull 1930
  of 1950 (-20), armor 19% (-10). Enemy: hull 1380 of 1500 (-120)." Shots are
  "We fire Hellfire Torpedo" or "Enemy fires ..."; the dice rolls are not read.
- **Weapon cards say what matters:** "torpedoes, firing, 20% damaged. optimal
  range 5, fires at ranges 4 and 5". The game's highlight is no longer read as
  "selected".
- **When a button is replaced by the next step** (Advance becomes Cancel
  Advance Order, Draw Card becomes Start Fight), the focus moves to the new one.
- **Crew combat says whose turn it is** ("Your turn: Mi'Tana Falston", "Enemy
  turn: ..."), moves you to that fighter's talents, and after you choose a
  talent moves you to the first enemy (or crewmate) it can reach. Hits are said
  as "Enemy Ken-Ji Neahtim: HP 11 (-24)", misses as "Miss, Octavio Aftabeze";
  a knocked-out fighter is said once. The next fighter's talents are no longer
  read out as if they were results. F5 says whose turn it is.
- Crew talents say where they reach, and area attacks say so: "burstfire
  talent. use from slots 2 to 4, hits enemy slots 1 and 2 at once". The basic
  moves are just "shoot", "slash", "skip turn". Active effects use their real
  names ("Raining Steel").
- **Choosing the boarding party** reads each slot ("Slot 1: Almara Renashai,
  prefers slot 1"), names the arrows ("Slot 2, next crew member") and keeps a
  summary in F5.
- **A battle's outcome is read when it opens**, including what you may still
  do ("We may choose up to 2 boarding aftermath effects"). Choosing one reads
  its result only, not the rows that moved.
- On the sector map, "Ship travelling to ..." while under way, instead of the
  system you just left.
- A tooltip is read the first time you reach a control, not every time.
- Tab and Shift+Tab wrap around. "Busy" is no longer said under a dialog that
  is waiting for you. One-page lists no longer show Page Up, Page Down and
  "1/1"; longer ones say "Page 2 of 3".

## Keys

The keys below work only while the game window is in the foreground.

### Grouped screens (tree view)

Busy screens are grouped the way the game lays them out, like a tree view:
the landing zone reads as Status, Ship menu, Recent events, World, Tasks,
Starport and Navigation instead of 78 separate items. Groups are named after
their headings (a crew member's "Attributes", "Skills", "Combat Stats"). Short
screens and dialogs stay a single list.

| Key | Action |
|-----|--------|
| Up / Down arrow | Previous / next thing shown. In lists this scrolls the list for you. |
| Right arrow | Open a group ("collapsed" becomes "expanded"); on an open group, go into it |
| Left arrow | Close an open group; inside a group, go back out to it |
| Enter | Activate the focused control; on a group, open or close it |
| * (or Shift+8) | Open every group at this level |
| Home / End | First / last item in this group |
| Ctrl+Home / Ctrl+End | First / last item on the whole screen |
| Tab / Shift+Tab | Next / previous top-level group (wraps around) |
| Page Up / Page Down | A page up or down in a list; elsewhere, the previous / next group |
| A to Z | Next item starting with that letter: in a list, its rows; else this group first, then the whole screen |
| F6 | Switch between groups and one flat list (remembered between sessions) |

Each item says its place in its own group ("2 of 7"), and "level 2" is said
only when you move to a different level. Going back into a group returns you to
the item you left. F5 says which group you are in.

### Flat list (F6), and every screen

| Key | Action |
|-----|--------|
| Up / Down arrow | Previous / next row. In lists this scrolls the list for you. |
| Left / Right arrow | Previous / next item, including the items within one row |
| Tab / Shift+Tab | Jump to the next / previous panel or list |
| Page Up / Page Down | A page up or down in a list; elsewhere, the previous / next panel |
| Home / End | First / last item |
| A to Z | Next item starting with that letter (in a list, the next row); again for the one after |
| Shift+letter | The game's own shortcut for that letter (Shift+A: Star Atlas) |
| Backspace | Go back: the screen's Back, Close or Cancel button |
| Enter | Activate the focused button, list row, tab, place or crew position |
| Ctrl+Enter | Ship combat: End Turn, wherever you are |
| Shift+Enter | On a landing-zone task: do it at once instead of opening its window. On a list row with a star: change the star |
| F1 | Key help |
| F2 | Repeat the last thing spoken (in a text field: what you have typed) |
| F3 | Read all the text on the current screen |
| F4 | Read the focused item's description (the game's tooltip) |
| F5 | Where am I: screen, dialog, group, number of controls, focused item |
| F12 | Verbose logging on / off (for bug reports) |

On a **slider** (buying and selling quantities): Left / Right change it by one
step (one unit on small sliders), Page Up / Page Down by a tenth, Home / End go
to its ends. The new value is spoken, with anything it changed ("1/28 Attributes
Assigned", a total price).

The game's letter shortcuts are reached with Shift: Shift+A opens the Star
Atlas, Shift+T shows the crew, Shift+F faction politics, Shift+C contacts.
Every other key goes straight to the game, so its other shortcuts work as
before: Space starts navigation, the number keys (Zone - All is 1), and
Escape, which goes back or opens the game menu. The game's Key Binding screen
lists them all; while it waits for the new key you are binding, letters go to
the game.

## What is read

- **Every screen and dialog** is announced when it opens, with its title and
  text. The focus starts on the sensible choice (Continue, the first list row),
  never on a drastic one such as Surrender.
- **Buttons** are named from their caption, their tooltip, or their picture.
  Tooltips are read with F4.
- **Changes while you stay on a screen** are spoken: new story lines (with the
  speaker's name), results of your actions, values you change, combat events.
  Clocks and counters that tick constantly are kept quiet.
- **Things that belong together are read together**, not as separate items: a
  value with what it measures ("Captain Solys, 120 HP", "Cargo 0/50",
  "HP (100/100), 100%"), a trait or heading with its one line ("Rash: +15% All
  Damage, ..."), a remark with who made it ("Apollo Essing: Fuel tanks are
  full."), a slider with its caption and explanation.
- **Landing-zone tasks** (refuel, medic, recruit, repair, spice hall, wages) are
  one item each with their status: "Refuel Tanks: price level 7. Buy 1
  water-fuel for $12". Enter opens the task's window (where you choose and pay);
  Shift+Enter does it at once, as clicking the status does. The new status is
  spoken after.
- **Stars** (bookmarks) on crew cards and list rows are part of the row: it says
  "gold star" when starred, and Shift+Enter moves through gold, red, blue, green
  and off. Star Atlas rows show two zones, each with its own star button.
- **Story and dialogue**: each line with who is speaking; Enter continues or
  picks the focused choice.
- **The sector map** is read as a list of places, nearest first, with distance
  and compass direction. Enter on a place sets course there; Enter on the system
  your ship is at enters orbit.
- **Star Atlas and other lists**: every row, with the icons on it described in
  words (services, factions, commodities and price levels). The row the game has
  selected says "selected", ticked rows say "checked" (who gets treated at the
  clinic, who goes on spice leave), and the box above such a list is "Select all".
- **Exchange**: commodity rows with prices and demand; the quantity slider.
- **Ship combat** opens with the battle in one line: turn, range, reactor
  points and both ships' hull, armor and shield. Then, in order: Fire Weapons
  and Repeat Firing Orders; the card row (Weapons, or Talents after Choose
  Talent), each card with its state ("firing", "out of range", "20% damaged")
  and ranges; the other orders; the moves (Advance, Retreat, Board Enemy Ship,
  Escape, each with its reactor cost); End Turn; then "Our ship" and "Enemy"
  groups with every readout (the enemy's captain and hostility too); then
  Combat Log, Ship Status and Consult Officers. Each turn starts on your first
  weapon in range: Enter fires it, Enter again cancels. Fire Weapons only shows
  the weapons again after Choose Talent. Changes after a turn are said per ship
  with the difference. F5 repeats the battle line.
- **Boarding**: the crew-select screen lists your crew, then Fight, then the
  boarding party slot by slot with its arrows. Enter on a crew member puts them
  in their preferred slot.
- **Crew combat** says the turn and who is acting. On your fighter's turn the
  focus goes to their talents; Enter on a talent, then Enter on the position to
  use it on (the focus goes to the first one it can reach). Positions read as
  "Our slot 1: name, HP, morale, job, ..." or "Enemy slot 2: ...". Hits and heals
  are said with whose and how much, misses with whom; knockouts once.
  Surrender is last.
- **A battle's outcome** (victory, boarding victory, defeat) is read when it
  opens, then the focus is on the first order (Leave or Depart). Choosing an
  aftermath reads its result.
- **Options**: toggles, and minus / plus buttons named with their setting
  ("Music 20% Volume, increase").
- **Text fields** (Star Atlas search, names): press Enter on the field, type,
  then press Enter to finish. NVDA speaks the letters you type; Backspace says
  what was deleted, and the number of results is read after a search.
- **New game**: templates, the five priorities (each row with its Edit, Move and
  Lock buttons), profession, ship, contacts, attribute and skill sliders by name,
  map, faction and difficulty.
- **Galactic map**: each quadrant with its zone type and controlling faction.
- **Ship Status**: the components grid as Large, Medium and Small groups, one
  line per slot ("Bridge, locked, mark 1"; weapons with the ranges they fire at).
- **Contacts**: each contact's reputation box as "personal rep 10, Cadar rep 10,
  effective rep 11".
- **Pop-ups raised over the HUD** (Warnings) read what they add first: the
  alert list, not the captain's name again.

## Learned names

Some icons (faction banners, commodity pictures) have no text. The companion
learns their names the first time it sees them explained somewhere in the game
and remembers them in `%LOCALAPPDATA%\VoiceOfTheFrontiers\names.txt`. You can
delete that file at any time; it will be relearned. Your F6 choice (groups or
flat list) is kept beside it in `settings.txt`.

## Credits

The tree navigation (keys, "N of M" within a group, speaking the level only when
it changes) follows RimWorld Access by shane12300 (MIT licence).

## Known limits

- The 0.4.0 combat was played live through a patrol fight, a boarding, the
  crew fight and both victory screens, and is also replayed offline
  ("VoiceOfTheFrontiers.exe --selftest <folder>"). Defeat and escape screens
  were not reached live. If a battle reads oddly, F6 gives the plain list, and
  the log helps.
- In ship combat a "Miss!" is read without saying whose shot missed.
- Ship talents without a learned name are read from their picture
  ("evasivemaneuvers talent").
- The galactic map does not yet say which quadrant you are in or how the
  hyperwarp routes connect them.
- The crew manifest's "row N of M" count is wrong (the game reports 12 rows for
  a 5-row grid); the list itself and its cards are right.
- A few picture-only numbers are read without saying what they count (for
  example "24/40" on the loot screen).
- Headings that type themselves out letter by letter can occasionally be read
  before they are complete. F3 re-reads the whole screen.
- NVDA echoes typed letters only when "Speak typed characters" is on. If you
  hear nothing while typing, press F2 to hear the field.

## Privacy & safety

The program only reads the game's memory to describe the screen and posts
normal mouse and keyboard input to the game window, the same thing a screen
reader does with any application. It sends nothing anywhere. It writes only a
troubleshooting log (`VoiceOfTheFrontiers.log`) next to the exe (or, if that
folder cannot be written, in the data folder above), and the learned names and
settings files. If something goes wrong while reading the game, the companion
keeps running, says once that it hit an error, and records it in the log.
