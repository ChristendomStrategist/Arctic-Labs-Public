# Darkest Underworlds

> **Status: alpha.** You can play Thousand Hells with a screen reader: the main menu,
> New Game, creating your hero, recruiting, the story with its responses, challenges
> (the tile game), the popups for your team and inventory, Options and Help. See
> *Known gaps*. Please report what breaks, with `DarkestUnderworlds.log` from the
> `DarkestUnderworlds` folder.

An accessibility mod for [Thousand Hells: The Underworld Heists](https://store.steampowered.com/app/3794210/)
(Steam version 1.0.6) that adds screen reader output (NVDA, JAWS or SAPI through Tolk)
and full keyboard control. Its keys follow Access Dragon Pass and the Six Ages
accessibility mods, so players of those will feel at home.

## Installation

1. Download the ZIP and extract it. The best place is your Thousand Hells folder (usually
   `C:\Program Files (x86)\Steam\steamapps\common\Thousand Hells`), which adds a
   folder named `DarkestUnderworlds`; but anywhere works.
2. Open the `DarkestUnderworlds` folder and run `DarkestUnderworldsInstaller.exe`. It
   finds the game in your Steam libraries, copies the mod into the game folder if you
   extracted it elsewhere, and says what it did; press Enter to close it. (Windows may
   warn that the program is from an unknown publisher: choose More info, then Run anyway.)
3. Start the game. You hear "Darkest Underworlds loaded" as it starts.
4. Press `F1` on any screen for the keys that work there.

**After every game update, run the installer again.** Steam replaces the game's
files when it updates, which removes the mod's hook; the mod is then simply silent
until you run the installer.

### What the installer changes

- It adds one call to the game's `data_HellHeist_windows_x86_64\HellHeist.dll` that
  starts the mod, and keeps the original as `HellHeist.dll.access-backup`. Every run
  starts again from that backup, so running it twice does no harm.
- It writes `override.cfg` next to the game with one setting that turns off Godot's
  own screen reader support. Without it, your screen reader would talk over the mod
  and could take the arrow keys away from the game.

### Uninstalling

Run `Uninstall.cmd` in the `DarkestUnderworlds` folder (or
`DarkestUnderworldsInstaller.exe --uninstall`). It puts back the original DLL and
removes the mod's part of `override.cfg`. Then delete the `DarkestUnderworlds` folder.
Steam's Verify integrity of game files also restores the original DLL.

## How the mod works

Thousand Hells tells its story a paragraph at a time. The mod reads each new
paragraph as it appears, then the responses you can choose, the notes and tips that
pop up, and what happens to your team ("Mesna: Bad Mood", "Ruzal joins your team").
Everything on a screen can also be reached with the arrow keys.

The mod never simulates mouse clicks. It moves the game's own keyboard focus and lets
the game press its buttons, so everything behaves exactly as the game intends.

### Anywhere

- **Up / Down** move through everything on the screen, text included.
  **Home / End** go to the first and last item; **Page Up / Page Down** jump between
  sections (the story, the responses, the top bar, your team...).
- **Tab / Shift+Tab** move between buttons and other controls only (the game's own focus).
- **Enter** or **Space** presses the button under the cursor, ticks a box, picks a
  choice. **Left / Right** change a slider. On plain text, Enter continues the story
  when it can, and otherwise says "Nothing to press here"; it never presses a button
  you moved past earlier.
- **Escape** goes back or closes a dialog. On the main menu and during the story it
  opens Options, as in the game.
- **D** reads more about the item under the cursor: a person's full profile, a tile's
  flavor text, a mission's description, a button's tooltip.
- **F5** reads the whole screen. **Control+R** repeats the screen name.
- **F7** steps back through everything the mod has said (the first press repeats the
  latest); **Shift+F7** steps forward again. Handy when something was read while you
  were busy.
- **Control+H** repeats the last tip; **Control+Shift+H** closes the tip on screen
  (Escape also closes tips).
- **F1** lists the keys for this screen.
- **F9** turns automatic reading of the story on or off (then read it with Up and Down);
  **Shift+F9** turns reading of tips on or off. **F12** turns the debug log on or off.

Text fields echo each letter you type, the letter you delete, and the letter the caret
moves onto. In a box of several lines (the feedback form), Up and Down move between its
lines, then leave it at the first or last line. A drop-down list (the screen resolution,
in windowed mode) opens with Enter; its entries are read as you move with Up and Down,
Enter picks one and Escape closes it.

### In a game

- **F2** reads your resources: connections or flashbacks, inventory, insight.
- **F3** reads your team, with anyone close to death, near despair, or whose
  requirement is not met.
- **Control+1** to **Control+5** read one person's full profile (1 is you, 5 an escort).
- **Control+I** reads the inventory: items, concerns and story tiles.
- **F4** reads the mission; **Shift+F4** reads The Story So Far.
- **F6** lists the responses you can choose now.

The counters on the top bar only animate when they change, so the mod says it:
"Flashback used, 2 left", "Connection gained, 4 now", "Inventory item used, 2 left",
"Insight gained, 2 available". It also says
who joins or leaves your team, who travels with you for a while, and each Steam
achievement you earn (Steam only shows those in its overlay).

While your team travels between places, Up and Down read where you are going and the
route so far, as the Underworld's Map tab lists it.

### New Game

Missions and hells unlock once you have played them at random. Each says whether it
is selected, locked, or not picked at random. **D** reads its description, author and
your record with it; **I** opens the game's info box for it, where **Don't choose at
random** keeps it from being picked at random (Enter ticks it; Escape closes the box).

### The story

- New text is read as it appears. **Enter** shows the next line (the game's Continue).
- **1 to 9** pick a response by its number; or move to one with Down and press Enter.
  Each response names who says or does it when that is not you. A number with no
  response says so.
- When a response is not available yet (Proceed before you have entered a name or an
  answer, or Continue before your team is complete), it says so, and the mod tells you
  when it becomes available.
- Your own choice is shown again in the story, and read, which confirms it. So are the
  lines your hero and team say after Continue.

### Creating your hero

Your archetype, trait and weakness are ordinary responses. Then the name form appears:
the name field has the focus, so just type (each letter is echoed, and Backspace says
what it deleted); Enter says the name and "done". Then move Down to the pronouns (the
one you pick says "chosen") and the Randomize name button, which says the name it
picked. The faces are listed after the sidebar text,
"Face 1 of 33" and so on, with a short description where the artists gave one.
Proceed becomes available once you have a name, a pronoun and a face.

### Recruiting

The candidates come first: name, profession, and whether they are on your team or the
one you are talking to. **D** on a candidate reads everything you know about them.
Pick one with Enter to start an interview; the interview is read like the story, and
the candidate's profile is read again whenever you learn more about them. When three
have joined, the story's Continue becomes available.

### Challenges

A challenge is played with tiles against situations: four wins before three losses.

- The score, the three situations, the tiles in your hand, the bags and the Insight
  button come first when you press Up and Down; then the story and the bars.
- **H**, **T** and **S** draw a tile from the Hero, Team and Story bags, as in the game.
  Enter on a bag draws too. Each tile you draw is read ("Drew: Aria is Robust"). Each
  bag says how many tiles are left in it, and "can't draw now" once your hand is full
  or "empty".
- Enter on the game's note ("Draw a tile") or any other text of the challenge takes you
  to what comes next: the first bag you can draw from, then your first tile, then (once
  a tile is selected) the situations.
- Enter on a tile selects it, then Enter on a situation plays it (or the other way
  round). The result is read as story text, then "Win" or "Loss" with the dice and
  the score, then any new situation.
- Tiles that leave your hand without being played are read ("Discarded: ..."), and so
  are situations removed, story tiles added to the Story Bag and tiles added to the
  Team Bag.
- **U** uses an Insight. Then each situation says the odds for the selected tile
  ("odds 6 in 9"), just as the game shows its colored pips.
- **Shift+S** reads the situations, **Shift+T** your tiles, **B** the bags,
  **W** the score, **R** the review of previous plays (Escape or R closes it).

### Popups

The top bar and your team's portraits are at the end of the story screen's list.
Enter on a portrait opens that person's panel, Enter on Inventory opens the
inventory. Their text is read when they open; **Escape** closes them.

### Help, Options and feedback

- In **Help**, Enter on a topic shows it and reads it. **Page Down** jumps from the
  topics to the topic's text and **Page Up** back. The two pictures in Help are
  described, and Enter on a link opens it in your browser.
- **Options** reads each slider, check box and radio button with its state, and says
  the new state when you change it.
- **Send Feedback** (in Options) works: the email field, the description box, Cancel and
  Send. The game remembers the email address you type there.

## Known gaps

- Played through a whole mission: hero creation, recruiting, many challenges (with story
  tiles added to the Story Bag), travel, the Underworld panel, achievements and the
  game-over screen, plus Options, Help and the feedback form. Not yet met in play: the
  error panel, shown only if the game's bug reports are turned off. It is handled but
  unproven. (The game can also ask a question you answer by typing, but no mission in
  version 1.0.6 does; only its developers' test story uses it.)
- The game has a bug: opening Help from Options leaves Options hidden but "open", and
  the Underworld button then ignores presses until Options is opened and closed again.
  The mod clears this when Help opens, so the button keeps working.
- Story illustrations are backgrounds and are not described; the text tells the story.
- "Attach more screenshots" in the feedback form works by dragging files from Explorer,
  which the mod cannot help with. Logs and the save are attached anyway.
- Tile animations are fast; if something is read before you expect, **Shift+S** and
  **Shift+T** always tell you the board as it is, and **F7** repeats what was said.
- Portraits show the game's warnings (close to death, near despair, requirement not
  met) but not every consequence; use **D** or **Control+1** to **Control+5** for
  everything.

## For developers

The mod is a C# (.NET 8) assembly loaded into the game's own runtime. Build with
`scripts\Build-Mod.ps1`, deploy with `scripts\Deploy-Mod.ps1`, package with
`scripts\Package-Mod.ps1`. `scripts\dev.ps1` has helpers to restart the game and drive
it through `DarkestUnderworlds.cmd` (see `src\DarkestUnderworlds\DevCommands.cs`).
`tools\pck.py` and `tools\gdc.py` extract and decode the game's scripts for reference
into `decompiled\`, which is never committed or shipped.

Speech uses [Tolk](https://github.com/ndarilek/tolk) (LGPL 3.0) by Davy Kager and
contributors; the installer uses [Mono.Cecil](https://github.com/jbevain/cecil) (MIT).
