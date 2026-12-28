# FtlAccess Plus

An add-on for FtlAccess 1.2.0. It changes two things and fixes one FtlAccess bug:

1. **First-letter navigation.** In FtlAccess's menus, press a letter to move to the
   next item whose name starts with it. Press it again for the next one. The search
   goes back to the top at the end of the list. If nothing matches, focus stays where
   it was and nothing is spoken.
   - It works in the main menu, options, ship builder (and its ship list), statistics,
     language chooser, game over screen, FtlAccess menu (F12), pause menu, events,
     dialogs, Ship Info, the Store, and Ship Review with all its lists and target
     selectors.
   - In Ship Review, letters used to run FTL's hotkeys (powering a system, opening
     doors). Now they navigate there instead. FTL's letter hotkeys still work once
     Ship Review is closed, and inside it Left, Right and Enter still act on systems.
     Number keys and the other keys are unchanged.
   - Text fields keep their letters.
   - On Ship Info and the Store, every letter navigates, including letters bound
     to FTL's screen hotkeys (Upgrades, Cargo, Jump, Options). 1.0.0 passed those
     on to keep the hotkeys working, but FtlAccess's handlers for both screens
     report every key as handled, so FTL never got them and the letter did
     nothing. With `o` bound to Options, `o` never reached Oxygen.
   - It is off on the star map, in the message history, in the tutorial and in the
     credits.
2. **Weapon hotkeys open the target selector in combat.** While an enemy ship is
   present, FTL's weapon 1 to 4 hotkeys open FtlAccess's targeting for that weapon. It
   is the same selector you reach with Tab, Weapons, Enter.
   - During normal play, the hotkey opens Ship Review, which pauses the game, and goes
     straight to targeting. It works like FtlAccess's own teleporter and hacking
     hotkeys.
   - When you choose a target, or cancel with Escape, Ship Review closes. You then
     hear whether the game resumed.
   - Inside Ship Review, the hotkey switches to that weapon's targeting.
   - With no enemy present, the hotkeys do what they always did.
3. **Fix: Space on Ship Info's Upgrades tab describes the focused system.** FtlAccess
   moves FTL's mouse over the system and copies FTL's info box straight away. FTL fills
   that box only in `Upgrades::OnLoop`, from the hovered button, and each frame
   `CommandGui::OnLoop` hovers whatever is under the real mouse pointer again. So
   FtlAccess read the description of the system under the real pointer, the same one
   for every system. The add-on hooks `InfoBoxAccess::Capture` and, when it is about
   to copy the open Upgrades tab's box (CommandGui+0x3400), runs `Upgrades::OnLoop`
   first. It checks FTL's Upgrades vtable (RVA 0x50D278) and OnLoop (RVA 0x146EF0)
   before calling anything.

FtlAccess's files are not modified. The add-on changes FtlAccess's code in memory
while the game runs. It first checks that FtlAccess.dll is exactly version 1.2.0
(by SHA-256). If the file is any other version, it changes nothing.

## How it loads

- `WINMM.dll`, next to `FTLGame.exe`, is a small native proxy.
  - FTL imports winmm, so Windows loads this file instead of the system one.
  - Every winmm function forwards straight to the real `System32\winmm.dll`.
  - On load, it starts one thread. That thread loads `FtlAccessPlus\FtlAccessPlus.Boot.dll`.
- The boot DLL is built with ilasm and has one native export, `Start`. It loads
  `FtlAccessPlus\FtlAccessPlus.dll` (C#, .NET Framework 4.8, x86).
- The add-on waits for `FtlAccess.dll` to load, checks its hash, and then installs its
  hooks: jumps at the start of 15 FtlAccess functions.
- Version 1.0.0 also rewrote one test in `StarMapHandler::MoveImportant` so that
  Control+Arrows on the beacon map visited reachable beacons. 1.0.1 removed that, so
  Control+Arrows again visit only beacons with a Store, quest or exit marker.

Each hooked function's first instructions are checked against the expected bytes
before patching. The check allows for the address relocation that ASLR applies.

The add-on writes a log to `FtlAccessPlus\FtlAccessPlus.log`.

## Building

Run `scripts\Build.ps1`. It needs:
- Python 3 with `pefile` and `capstone`;
- the .NET SDK;
- the 32-bit `ilasm` that ships with Windows.

The script regenerates `src\FtlAccessPlus\Targets.g.cs` with `tools\gen_targets.py`
when it finds FtlAccess.dll 1.2.0. By default it looks for
`..\decompiled\binaries\FtlAccess.dll`. To use another copy, such as the one in the FTL
folder, run `scripts\Build.ps1 -FtlAccessDll <path>`. Without FtlAccess.dll, the
checked-in `Targets.g.cs` is used, which is all a build needs.

`gen_targets.py` imports `binmodel.py` and `demangle.py`. They live in
`..\decompiled\tools` in the FtlAccess fork, and the source zip puts them in `tools\`.

To check the build without the game, run
`build\tests\LoaderTest.exe <folder> <FtlAccess.dll> src\FtlAccessPlus\Targets.g.cs`.
The folder must hold a copy of `build`'s output. The test loads the proxy and a copy of
FtlAccess.dll that is mapped but not run, then checks every patch.

## Packaging for players

`scripts\Package.ps1` builds, then writes two zips to `dist\` (`-NoBuild` packs the
existing build). The version comes from `Entry.Version`.

`FtlAccessPlus-<version>.zip` is for players:
- At the top of the zip: `Install.cmd`, `Uninstall.cmd`, `Read me.txt` (for
  players) and `LICENSE.txt` (GPL version 3, as FtlAccess).
- `files\` holds the three DLLs and `setup.ps1`, which the .cmd files run. It
  finds FTL through Steam's library folders or GOG's registry entries, or asks
  for the folder. It checks FtlAccess.dll's hash, refuses to replace another
  mod's WINMM.dll, and clears the "downloaded" mark from the files it copies.
- `source\` holds the same source as the source zip.

`FtlAccessPlus-<version>-source.zip` holds the source alone. It contains this
README, `LICENSE.txt`, `src`, `tools` (with `binmodel.py` and `demangle.py`),
`scripts`, `tests` and `package`, and no build output. Extracted anywhere, it
builds with `scripts\Build.ps1`. Neither zip contains any file of FTL or FtlAccess.

The templates are in `package\`. `@VERSION@` and `@FTLACCESS_SHA256@` are filled
in when packing. Keep `setup.ps1` ASCII, because Windows PowerShell reads it as ANSI.

Files unpacked from a downloaded zip carry the internet zone mark, and
`Assembly.LoadFrom` refuses such a file. For that reason the boot DLL uses
`UnsafeLoadFrom`.

## Installing and removing

- `scripts\Deploy.ps1` copies `WINMM.dll` and `FtlAccessPlus\` into the FTL folder.
- `scripts\Deploy.ps1 -Remove` deletes them.
- `-Dev` turns on test mode:
  - speech goes to `FtlAccessPlus-speech.log` and is not spoken;
  - commands in `FtlAccessPlus\dev.cmd` run on the game thread (see `tools\dev.ps1`).
