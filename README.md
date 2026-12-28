# Darkest Skies

A screen reader mod for Sunless Skies (Steam, Windows). It reads the game's
menus, stories, ports and shops aloud, and adds what a blind captain needs to
fly: a list of everything in sight with distance and direction, a steering
tone and spoken headings for flying by hand, an autopilot that flies to a port,
wreck or place and stops at its dock, and a lock-on that keeps the locomotive
facing a ship in a fight.

Speech goes through your screen reader (NVDA, JAWS and others), or Windows
speech when none is running.

Tested with Sunless Skies 2.0.6 (the current Steam version).

## Installing

1. Unzip everything into the game's folder, the one with `Sunless Skies.exe`
   in it. On Steam: right-click Sunless Skies, Manage, Browse local files.
2. Start the game as usual.

The first start takes one to three minutes longer, with no speech, while the
mod loader prepares itself. It needs an internet connection that one time to
fetch Unity's libraries. After that the game starts at its normal speed, and
the mod says the main menu.

## Updating from Sunless Skies Access

This mod was called Sunless Skies Access up to 0.1.0. Delete the old folder
`BepInEx\plugins\SunlessSkiesAccess` before you unzip this version, or both
copies will run and say everything twice. Your settings are carried over.

## Keys

See "Darkest Skies keys.html". In flight, press slash (/) to hear the
keys.

## Getting started

- The game's own story opens the voyage. Arrows move, Enter chooses.
- In flight, Page Down and Page Up step through what is in sight. Shift with
  them changes the list between everything, ports, discoveries, ships and
  places.
- To fly by hand, pick a target and turn towards the ticking tone. It becomes
  a chime when you are on course: let go of the turn key when you hear it, then
  hold W. See "Flying by hand" below.
- End flies the autopilot to the selected target. W, S, A, D, Q or E takes
  the controls back.
- Early on, the way south to New Winchester is barred by wreckage that only a
  gun can clear, and the locomotive starts without one. Pick New Winchester
  anyway: steering and autopilot lead you to a wreck first. Press R there. Its
  story repairs the locomotive and fits a cannon, and you are then led on to
  New Winchester. The autopilot shoots the barrier down on its own.
- A new game loads for up to a minute. Wait for "Loaded. Ready to fly."
- At a dock the autopilot says the game's prompt ("Dock, R"); press R to dock.
  In port, R undocks.
- Hostile ships are announced as they come for you. The autopilot keeps
  flying and usually outruns them. To fight, press V to lock on, W to close
  in (shells are slow; most hits land within about 300), and hold Space to
  fire. Firing stops short of overheating the engine on its own. A beaten
  ship leaves Loot to fly to and collect with R.

## Flying by hand

- The tone and the spoken headings lead to the selected target, round rock if
  any is in the way. They already allow for how far the locomotive keeps
  swinging after you let go of a turn.
- "Brake" comes while there is still room to stop. A dock needs a slow
  approach: hold S until you are slow, then follow the tone in until you hear
  "Dock, R".
- A low rumble is rock ahead, on the side it lies.
- B turns the tone on or off, Shift+B the spoken headings, Minus and Equals
  change the tone's volume. Headphones help, since the side matters.
- Both stop while the autopilot is flying.

### Speech while a key is held

Holding a key makes Windows repeat it about thirty times a second, and NVDA
stops talking at each repeat. So that you can hear speech while you hold W, A
or D, a small helper, `DarkestSkiesKeys.exe` in the mod's folder, keeps those
repeats from the screen reader. It works only while you are flying with the
game in front, only on letters and Space, records nothing, and closes with the
game. Your screen reader's own keys work as usual.

If an antivirus removes it, the mod still works, but speech is cut off while a
key is held. In NVDA you can get the same effect without it: turn off "Speech
interrupt for typed characters" in NVDA's keyboard settings, in a configuration
profile for the game. To switch the helper off, set `SpeechWhileHolding` to
false in `BepInEx\config\com.tbgstudios.darkestskies.cfg`.

## Removing

Delete `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version` and the
`BepInEx` and `dotnet` folders from the game's folder.

## Contains

- BepInEx 6 (IL2CPP, 32-bit), the mod loader, under its LGPL licence.
- Tolk and the NVDA controller client, for speech.
- The mod itself and its held-key helper. No part of the game is included.
