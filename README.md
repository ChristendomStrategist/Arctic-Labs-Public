# Type To Continue Access

A screen reader mod for Type To Continue, the horror typing game by Shakles
(Windows). It reads the text you have to type, helps you letter by letter,
says what is behind you when you look back, and reads the counter, your record
and the end screens.

Speech goes through your screen reader (NVDA, JAWS and others), or Windows
speech when none is running. Wear headphones: the game places its whispers and
footsteps around you, and that is how you know something is coming.

## Installing

1. Unzip everything into the game's folder, the one with
   `Type To Continue.exe` in it.
2. Start the game as usual.

The first start takes about a minute longer, with no speech, while the mod
loader prepares itself. It needs an internet connection that one time to fetch
Unity's libraries. After that the mod says "Type To Continue Access" and the
first text to type.

## Playing

- There is no menu. The game opens on its first text, "Type to Continue". Type
  it to begin.
- Hold W or Up arrow to walk down the corridor. You are stopped at doors along
  the way, and each has a text to type before you can go on.
- Most texts have two parts. Type them one after the other, with no space
  between them. Capitals do not matter, and a wrong key costs only time.
- From block 6 something follows you. It comes closer while your back is
  turned, also while you type. Hold S or Down arrow to look back: it stands
  still while you look at it, and the mod says how far away it is. Do not look
  for too long.
- In some stretches you rush forward by yourself, and in one you have to run by
  holding W.
- When you are caught you start again from the beginning. The game keeps your
  best block.

See "Type To Continue Access keys.html" for all keys. In the game, F2 says
them.

## Typing help

F4 changes what is said while you type:

- Each next character (the way it starts).
- Each next word, as you reach it.
- Only the character you need, after a wrong key.

A text that cannot be typed from hearing it, such as one with digits or dots,
is also spelled out.

If your screen reader says the keys you type, turn that off for this game (in
NVDA, "Speak typed characters"), so the two do not talk over each other.

## Speech while a key is held

Windows repeats a held key about thirty times a second, and NVDA stops talking
at each repeat. So that you can hear texts that come up while you hold W, a
small helper program, `TypeToContinueAccessKeys.exe` in the mod's folder, keeps
those repeats from the screen reader. The mod starts it by itself. It works only
while the game is in front, only on letters, arrows and Space, records and sends
nothing, and closes with the game.

**For testers: antivirus programs.** Because the helper watches held keys, an
antivirus may take it for something harmful and remove it. AVG has done so once.
If yours does, please leave it removed and send a report with:

- the name of your antivirus, and what it called the file,
- when it happened: while unzipping, at the start, or during play,
- `TypeToContinueAccess.log` and `TypeToContinueAccess.prev.log` from the game's
  folder. Copy them before you start the game again. A line with
  "KEY HELPER LOST" shows when the helper went away.

If nothing happened, that is worth reporting too, with your antivirus's name.

The game goes on without the helper: a text that comes up while you hold a key
is then said again as soon as you let the key go.

## Optional add-on for NVDA

`TypeToContinueAccess.nvda-addon` does the same job from inside NVDA, so speech
is not cut off even if the helper is gone. Press Enter on it in the game's
folder, answer Yes, and let NVDA restart. It needs NVDA 2023.1 or later, and
works only while Type To Continue is in front. Control still silences speech.

## If something goes wrong

The mod writes `TypeToContinueAccess.log` in the game's folder. Send it along
with a report.

If the game freezes and its sound stops, the graphics driver may have given up;
this game is heavy for the graphics built into laptops. Close it with Alt+F4 or
Task Manager and start it again.

## Removing

Delete `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version` and the
`BepInEx` and `dotnet` folders from the game's folder. In NVDA, remove "Type
To Continue Access" in the Add-on Store.

## Contains

- BepInEx 6 (IL2CPP, 32-bit), the mod loader, under its LGPL licence.
- Tolk and the NVDA controller client, for speech.
- The mod itself, its held-key helper and its NVDA add-on. No part of the game is included.