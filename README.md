# Access Dragon Pass

> **Status: alpha.** A whole game is playable with a screen reader: new game,
> Sacred Time, the management screens and their dialogs, story scenes with advice,
> heroquests, battles, the map, the manual, and the end of the game with its saga
> and restore. See *Known gaps* for what is still missing. Please report what
> breaks, with `AccessDragonPass.log` from the game folder.

An accessibility mod for [King of Dragon Pass](https://www.a-sharp.com/kodp/) (Steam
version 2.4.0) that adds screen reader output (NVDA, JAWS or SAPI through Tolk) and
full keyboard control. Its keys and behaviour follow the
[Six Ages](https://github.com/HappyStarfish/six-ages-2-accessibility) accessibility mods,
so players of those will feel at home.

## Installation

1. Download the latest ZIP from the Releases page.
2. Extract it into your King of Dragon Pass folder (usually
   `C:\Program Files (x86)\Steam\steamapps\common\King of Dragon Pass`), merging folders.
   It adds `extensions\AccessDragonPassBoot.dll` and an `AccessDragonPass` folder; no game files are replaced.
3. Start the game. You hear "Access Dragon Pass loaded" within a second or two.
4. Press `Shift+F1` on any screen for the keys that work there.

To uninstall, delete `extensions\AccessDragonPassBoot.dll` and the `AccessDragonPass` folder.

**Upgrading from KoDP Access** (the mod's name before 0.2.0): first delete
`extensions\KoDPAccessBoot.dll` and the `KoDPAccess` folder. If they are still there,
Access Dragon Pass says so and does not start, so the two cannot run at once.

## How the mod works

King of Dragon Pass is a storytelling strategy game: you lead a clan through the years,
each one five seasons plus Sacred Time, weighing your advisors' counsel and choosing how
the clan responds to whatever the world brings. The mod reads each screen when it
appears, reads new text as it arrives (the next page of a story, the outcome of a
choice), and lets you reach everything on screen with the keyboard.

The game's own mouse clicks are not simulated: the mod presses buttons, ticks boxes
and moves sliders through the game's own functions, so everything behaves exactly as
if you had clicked it.

### Anywhere

- **Up / Down** move through everything on the screen, text included.
- **Tab / Shift+Tab** move between buttons and other controls only.
- **Enter** or **Space** presses the focused button, ticks a box, selects a list row.
- **Left / Right** change a slider or list filter (**Page Up / Page Down** by 10,
  **Home / End** to its ends).
- **F / Shift+F** change the list filter (Known Clans, Alliances, Favors Due...).
- **Escape** closes a dialog or goes back.
- **1 to 9** pick a choice by its number; **F6** lists the choices.
- **F3** asks the next advisor for advice and says which choices they recommend
  (the game shows those in blue); **Shift+F3** asks the whole ring;
  **Ctrl+F3** reads the last advisor's profile.
- **F5** reads the whole screen. **Ctrl+R** repeats the screen name.
- **D** reads more detail about the focused item (a person's full profile).
- **H** repeats the current tutorial hint. Each hint is read once when it appears.
- A **letter** jumps to the next button starting with it.
- **Shift+F1** lists the keys for this screen. **F12** toggles the debug log.

### Management screens

Clan, Farming, Magic, Relations, Trade, War, Map, Lore, Saga and Controls.

- **Ctrl+1 to Ctrl+9** and **Ctrl+0** jump straight to them, in that order;
  **Ctrl+Tab / Ctrl+Shift+Tab** cycle through them.
- **F2** reads the season, year, clan, resources and reputation.
- **S** twice ends the season.
- **F1** opens the manual.
- The screen's own content comes first, then the blessings and resources, then the
  screen menu. Tables are read a row at a time ("Farmers: 411, 3 sick").

### Magic

- Each god in the deity list says whether you have a shrine, temple or great temple to
  them and whether you sacrificed to them this year (the icons the game draws).
- After the god's description come its blessings, each with what it does and its
  state: not learned yet, known, given by your shrine or temple (checked), or active
  this year from a sacrifice. **Space** on a known blessing puts it in the shrine or
  temple, or takes it out; when the god-house is full, the game's answer is read.
- **Build** reads each size of god-house as one line: "Build temple: 2 blessings,
  cost 50, upkeep 10 goods 5 cows a year", or Reduce for the one you have.
- In **Sacrifice**, blessings not learned yet say so and cannot be chosen, and the
  ones you already have say where from.

### Scenes

- The scene text is read when it appears; so is the outcome after you choose, with
  its gains and losses ("Weaponthanes +1. Mood up").
- **1 to 9** pick a response, **F6** lists them, **F5** rereads text and responses.
  **Y** and **N** answer a yes-or-no question.
- **F3** before choosing: each advisor's view, and which responses they back.

### Dialogs

Feast, Gifts, Caravan, Emissary, Raid, Heroquest, the tribe's moot policy and the
other dialogs opened from the management screens.

- **Ctrl+Enter** presses the dialog's action button (Send, Perform, Feast, Set...)
  from anywhere in the dialog.
- **F2** reads the clan's resources, **F3** asks the advisors, **Escape** closes.

### Heroquests

Choose the quest on the Magic screen (Quest), then the quester and helpers, and
press Perform. Each step of the quest is read like a scene; **1 to 9** pick a
response. **Hint**, after the responses, spends one of the quest's hints and says
which response the gods expect.

### Sacred Time

- On arrival you hear last year's summary, the clan's reputation (the game's
  Stickpicker-to-King dot, as a place on a scale of -15 to 15), the forecast and
  the magic in reserve.
- **Up / Down** move between the rituals; **Right** adds a point of magic, **Left**
  takes one back. The reserve is read after every change.
- **P** proceeds into the new year, and the new season is announced.

### Choosing people

- **Leader choosers** (who leads a caravan, emissary, exploration or heroquest): each
  person is read as name, age and god; **D** reads all their skills. **Enter** picks
  the focused person, **Escape** or Choose confirms. The current leader is marked.
- **Reorganize** (the clan ring): each leader says whether they are on the ring or
  chief. **Space** puts the focused leader on the ring or takes them off, **C** makes
  them chief. Press Reorganize to make the changes stick. The clan type buttons (War,
  Balanced, Peace) say which one is selected.

### The map and exploring

The Map screen (**Ctrl+7**) lists the clans you know, nearest first, with their
distance and direction from your tula ("Blackrock, 10 miles north"): the names the
map paints.

Press Explore. The first control, **Destination**, moves the exploration cross with
**Left / Right** (**Page Up / Page Down** by five). It starts on your own lands. The
list begins with the nearest unexplored land in each compass direction ("Nearest
unexplored land to the north, 18 miles"), then the named places of Dragon Pass (Kero
Fin included) and the lands of every clan you know, each with its distance, direction
and whether it is explored.

To aim anywhere, **Shift + arrow keys** move the cross one step (about five miles) at
a time across the map's exploration grid: "22 miles north, unexplored", or "9 miles
west, explored, near Gorind clan". Then choose a leader, guards and speed, and press
Send.

### Battles

The situation is read, then the preparation choices (magic, sacrifices, objective,
tactics) are ordinary controls. A pivotal moment arrives as a pop-up with numbered
responses, and the results are read as one summary, casualties per side.

### The end of the game

A victory first shows the kingdom's future as a wordless slideshow (the mod says so),
then the closing menu; a defeat goes straight to Game over. **Review Saga** reads the
clan's story year by year. Choose an earlier year and a **Restore** button appears:
it restarts the game from that year's Sacred Time, after a confirmation. The Saga
management screen (**Ctrl+9**) offers the same restore during play.

### Typing

When you press Enter on a text field (the clan name), the keyboard goes to the game:
type the name, each letter is echoed, and **Enter** finishes.

### The manual and myths

Pages are read one paragraph at a time with **Up / Down**; **Ctrl+Up / Ctrl+Down**
jump between headings; **Enter** on a link opens it and **Backspace** goes back.

## Known gaps

- **Pictures are not described**: the art of scenes, heroquests and the victory
  slideshow, and the map beyond the clans' positions (terrain, rivers, tribes'
  borders). The map's explored and unexplored land is spoken spot by spot while
  aiming an exploration, but there is no overview of its shape.
- **Tribe screens** (the moot's policy dialog, the Tribe button on Relations) were
  checked against the game's layouts but not reached in a real game: forming a tribe
  takes many years of play. Their story scenes are ordinary scenes and read as such.
- Speech is English only.

## Building from source

Requirements: Windows, the .NET SDK (`dotnet`), PowerShell, and King of Dragon Pass
installed. The mod targets the in-box .NET Framework 4.8 and needs no game DLLs to
compile. The bootstrap is assembled with the `ilasm` that ships with Windows.

```powershell
scripts\Build-Mod.ps1            # build\AccessDragonPassBoot.dll and build\AccessDragonPass.Core.dll
scripts\Deploy-Mod.ps1 -Kill     # copy into the game folder (closes the game first)
scripts\Package-Mod.ps1          # dist\AccessDragonPass-<version>.zip
```

`tools\gen_offsets.py` regenerates `src\AccessDragonPass\Game\GameOffsets.g.cs` from the game
binary if the game is ever updated. `docs\game-internals.md` explains how the mod finds
its way around the game.
