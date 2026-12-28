# Buckshot Roulette Accessibility Mod

Full screen-reader accessibility for **Buckshot Roulette** by Mike Klubnika —
single player, Double or Nothing, and multiplayer. Speech goes through **Tolk**,
so it works with NVDA, JAWS, and other major Windows screen readers, with the
game's built-in TTS as a fallback.

## Install

1. Own Buckshot Roulette on Steam and make sure it's a **clean, unmodified**
   install (Steam → right-click the game → Properties → Installed Files →
   Verify integrity of game files, if unsure).
2. Run `BuckshotAccessPatcher.exe` and press **Patch**. It backs up your
   original game first (`Buckshot Roulette.vanilla.bak`) and needs about 1.2 GB
   free on the game's drive.
3. Press **Unmodify** in the same patcher any time to restore the untouched
   original.
4. After a mod update, run the new patcher again — every patcher carries its
   own version of the mod.

Start the game with your screen reader running. The mod announces itself on
the main menu.

## Key reference

### Everywhere
| Key | What it does |
|---|---|
| Arrow keys | Move through menus, items, and combat controls (no wrap-around) |
| Enter | Activate the focused control |
| Space | Describe the focused item, using the game's own item descriptions |
| F1 | Current status (health, round) |
| F2 | Repeat the last announcement |
| F3 | Toggle the mod's speech on and off |
| F6 | Speak this key list in-game |
| F7 | Dump the screen to a file (attach it to bug reports) |
| Comma / Period | Step back / forward through the announcement history |
| Shift+Comma / Shift+Period | Jump to the oldest / newest announcement |

### In combat (single player and multiplayer)
| Key | What it does |
|---|---|
| B | Jump to the shotgun |
| C | Jump to your item grid (your "hand") |
| 1 – 8 | Use that item in your hand straight away, without walking the grid. The numbers follow your grid as it is right now, so 1 is always your first item |
| V | Read your own status |
| F | Read an opponent; press again for the next one (the Dealer in solo) |
| Alt+C | Read an opponent's items. Works on its own — no need to press F first; after F it reads the opponent you picked. In solo it reads the Dealer's items |
| H / Shift+H | Your health / opponent's health |
| R | Round number |
| T | Whose turn it is |
| A / S | Live / blank rounds left — counted fairly: the load announcement minus shells everyone saw ejected. After an inverter the count says one shell may differ, because nobody at the table knows |
| F4 | Shell history (last ejected shells per side) |
| F5 | Step through the dealer's items with descriptions (solo) |
| Up/Down on the aim dialog | Choose the dealer or yourself as the target |
| Tab | Step out to free look and back |
| Backspace | Back off the shotgun; cancels a stuck adrenaline steal |

### Multiplayer
| Key | What it does |
|---|---|
| Ctrl+L | In a match: read everyone at the table with seat, health, and whose turn. On lobby screens: read who is in a lobby |
| Escape | Back out of any lobby screen; leave the end-of-match results early |
| Ctrl+Alt+K | Kick-player menu (host only): Up/Down picks a player, Home/End jump to the ends, Enter kicks, F2 repeats the entry, Backspace or Escape cancels |
| Invite friends | Up/Down picks a friend, Home/End jump to the ends, Enter invites, F2 repeats the entry, Backspace or Escape cancels |
| Adrenaline steal | Up/Down picks an opponent, Left/Right walks their slots, Enter steals, Backspace cancels |

**Inviting friends:** Steam's own invite overlay can't be read by a screen
reader, so the mod replaces it with a spoken picker. Each friend is read as
"name, what they're doing, N of M" — friends already in Buckshot Roulette are
listed first, since they're the ones who can accept right away. No lobby yet?
Use "Copy lobby ID" and send someone the 18-digit code instead.

**Joining by game ID:** there is no text field — the game reads your
**clipboard**. The host presses "Copy lobby ID" and sends the 18-digit code;
copy it, then press "Join with game ID".

**Match settings:** Up/Down picks a setting, **Left decreases, Right or Enter
increases**, and every change is spoken with its real current value.

## Fair play

Parity with sighted players is a design rule of this mod: magnifying glass,
burner phone, and inverter results stay private to the player who used them,
and the A/S shell counts never read hidden game state — only what everyone at
the table has seen.

## Troubleshooting

- **No speech:** make sure your screen reader is running before the game; F3
  toggles the mod's speech; `override.cfg` must sit next to the game exe.
- **Arrows stop responding in combat:** press **B** to re-anchor on the
  shotgun or **C** for your items.
- **Patch failed:** verify game files through Steam first, then re-run the
  patcher; it needs ~1.2 GB free on the game's drive.
- **Reporting a bug:** send
  `%APPDATA%\Godot\app_userdata\Buckshot Roulette\logs\godot.log` and, if you
  can, press F7 in the moment and include
  `%APPDATA%\Godot\app_userdata\Buckshot Roulette\game_tree_dump.txt`.

## Known issues

- A rare multiplayer softlock after a heal has been reported. It is **not
  fixed yet** — if it happens, please send the log above from both players.

## Credits

- **Original mod:** lethal_lawnmower
- **Screen-reader integration, keyboard combat navigation, multiplayer
  accessibility, installer:** the Buckshot Access project (AI assistance:
  Claude, Anthropic)
- **Game:** Buckshot Roulette by Mike Klubnika
- **Tools:** Tolk, GodotPCKExplorer, Godot 4.1.1

## Legal

This mod ships no original game assets or code; it patches your own legitimate
copy in place and can fully restore it. Not affiliated with or endorsed by
Mike Klubnika.
