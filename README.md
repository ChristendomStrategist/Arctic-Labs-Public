# PIE Access 2.0 source

PIE Access is a screen reader mod for Plague Inc: Evolved and its Scenario Creator.

## What is here

- `src/mod`: the mod itself, built as Accessibility.dll.
- `src/loader`: PieLoader.dll, which Unity Doorstop runs and which starts the mod.
- `package`: the installer, uninstaller, install notes, key chart, changelog and licences that go into the release.
- `vendor`: the third-party libraries the release ships, plus Mono.Cecil (MIT License, https://github.com/jbevain/cecil), which only the build uses. The others are listed in `package/LICENSES.txt`.

No game files are included.

## Building

You need Windows, the .NET SDK in its usual folder under Program Files, and Plague Inc: Evolved with the Scenario Creator folder that comes with it. The mod is compiled against the Scenario Creator's libraries, read from your own copy of the game.

In PowerShell, from this folder:

- `.\build.ps1` builds into `out`. It then checks that everything the mod uses exists in both the game and the Scenario Creator.
- `.\build.ps1 -Deploy` also copies the result into the game. Close the game first.
- `.\package.ps1` builds, then writes the release folder and zip, `PIE-AccessV2.0`, next to this folder. It replaces any that are already there.

If the game is not in Steam's default folder, give `build.ps1` its location: `.\build.ps1 -Game "D:\SteamLibrary\steamapps\common\PlagueInc"`. `package.ps1` uses the default folder, so change the default at the top of `build.ps1` and `check-references.ps1` instead.

If PowerShell refuses to run the scripts, use `powershell -ExecutionPolicy Bypass -File .\build.ps1`.

The version number is `PIA_VERSION` in `src/mod/PlagueIncAccess/PlagueIncAccessConstants.cs`.
