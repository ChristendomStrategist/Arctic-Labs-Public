Unfair Flips Access 0.3.0
A screen reader mod for Unfair Flips. Works with NVDA, JAWS, or Windows speech (SAPI).

INSTALL
1. Find the game folder. In Steam: right-click Unfair Flips, Manage, Browse local files.
   Usually: C:\Program Files (x86)\Steam\steamapps\common\Unfair Flips
2. Extract everything in this zip into that folder, so that winhttp.dll and the
   BepInEx folder sit next to "Unfair Flips.exe". Say yes if Windows asks to replace files.
3. Start your screen reader, then start the game. The mod speaks when it loads.

The zip already contains BepInEx 5.4.21 (the mod loader), so nothing else needs downloading.

KEYS
Space         Flip the coin (the game's own key). The result is read when the coin lands.
Up / Down     Move between rows
Left / Right  Jump between sections
Enter         Use the row you are on: flip, buy, open, toggle
Backspace     Back out of Upgrades or Settings
I             Detail for the current row
A             Read the whole screen
Home / End    First / last row
S             Status: last result, money, streak, odds, next payout
1 to 7        Money, streak, odds, next payout, total flips, last result, shop summary
R             Repeat the last thing spoken
[ and ]       Older / newer speech history
H             Speak the key list

Escape is the game's quit key. Use Backspace to go back.
Upgrades and Settings are rows on the main screen: arrow to them and press Enter.
Settings also has "Read the key list" and "Run the self test".

TROUBLESHOOTING
No speech at all: make sure Tolk.dll, nvdaControllerClient64.dll and SAAPI64.dll are
in the game folder itself, next to "Unfair Flips.exe", not inside BepInEx.
The mod's log is BepInEx\plugins\UnfairFlipsAccess.log. Send it along with any bug report.

UNINSTALL
Delete from the game folder: winhttp.dll, doorstop_config.ini, changelog.txt, the BepInEx
folder, Tolk.dll, nvdaControllerClient64.dll and SAAPI64.dll.
Or in Steam: Properties, Installed Files, Verify integrity (then delete winhttp.dll).

CREDITS AND LICENSES
BepInEx (LGPL 2.1): https://github.com/BepInEx/BepInEx
Tolk (LGPL 3): https://github.com/dkager/tolk
