Hearthstone Maccess for Windows (test build)

Hearthstone Maccess is an unofficial version of Hearthstone Access, the screen reader mod for Hearthstone made by the
Hearthstone Access team. Up to Rewrite 0.4.1 it was called Hearthstone Access too. This is the same mod as the Mac
version, speaking through your screen reader (NVDA, JAWS and others, through Tolk) or the Windows voice when none is
running. It isn't made, checked or supported by that team or by Blizzard, so please don't send them bug reports about it.

Before installing
- Quit Hearthstone.
- If the official Hearthstone Access is installed, remove it first: in Battle.net, select Hearthstone, open the
  options menu next to Play, choose Scan and Repair and wait for it to finish.

Installing
1. Choose Extract All on the downloaded ZIP, then open the extracted folder.
2. Open Hearthstone Maccess.exe. Keep the files folder beside it. The installer is unsigned and needs administrator
   rights. Only approve it if you trust the download.
3. Choose Install Hearthstone Maccess. If a newer download is available, the app offers it before installing.
   When it says it's done, choose OK and start Hearthstone from Battle.net as usual.

Press F1 for the current screen's keys and F3 for options. Press Control alone to stop speech.

If you have a version called Hearthstone Access Rewrite, Install or Update puts this one over it, and your settings and
your own wording are kept. Some things keep the old name: the background helper's scheduled tasks, its folder in
ProgramData, and the mod's own HearthstoneAccess folder and log.

Repair and build information
The installer keeps a copy of the app in the Hearthstone folder, under Accessibility, in "Hearthstone Maccess app".
Windows asks for administrator rights each time you open it. Choose Repair Hearthstone Maccess to reinstall your
current build. Repair stays in the menu even when Update Hearthstone Maccess is available.

Between matches, press F3, then R and Enter. Repair is the third item in the English mod options menu. The app asks
before closing Hearthstone, reinstalling the same build and restarting the game. Cancel is selected first. Older
builds of 37.2 have Repair only in the app.

Installation details lists the Hearthstone version, mod version, build IDs, helper status and last compatibility
checks. If two downloads have the same version but different build IDs, quit Hearthstone, open the download you want
and choose Install this build. Your settings are kept. If only the installer has changed, Repair asks before
replacing it.

Choose Open logs to read an available log. After you close a log, check for updates or exit the message editor,
the menu returns to your previous choice. Escape closes the menu.

Uninstalling
Quit Hearthstone, open Hearthstone Maccess.exe and choose Remove Hearthstone Maccess. Cancel is selected first.
Escape cancels either dialog. Both choices restore Hearthstone, stop this installation's helper and remove the mod.

- Uninstall and keep settings preserves your preferences, wording and saved phrase sets for your next install.
  The installer, logs and backup files stay in the Accessibility folder.
- Complete uninstall also removes the installed app, settings, personal wording, saved phrase sets, logs and
  Maccess backups. Export any wording you want to keep first. Choose Complete uninstall again to confirm.
  If you opened the installed app, it closes before Windows finishes removing it. Wait for the result.

If you kept your settings and later want to delete them, open the installer again and choose Remove Hearthstone
Maccess, then Complete uninstall. Confirm again when asked.

Other applications' files and downloaded installer folders outside the installation are left alone. If the
original game file cannot be verified, Maccess keeps the backups. Use Scan and Repair in Battle.net and try again.

From PowerShell, hsa-windows.ps1 remove keeps settings. The separate remove-complete command deletes them.
Neither command asks for confirmation. Use -GameDir followed by the Hearthstone folder to select an installation.
If Glacier runs the helper under your Windows account, uninstall Hearthstone Maccess through Glacier.

Playing: F1 says the keys of the screen you're on. They're the ones of the official Hearthstone Access.

Without a screen reader: the mod speaks with the Windows voice. In the mod options (F3), Speech, you can choose another
voice, and its speed, volume and pitch: press Enter on one of these, then use Left and Right, and Enter again when you're
done. A voice that doesn't work with the mod isn't kept: the one before comes back. To get more voices, open Windows'
Settings, Time & language, Speech, and choose Add voices. Narrator's natural voices only work in Narrator.

Change what the mod says: reword any message the mod speaks, make one silent, swap words everywhere, or switch to a
phrase set (Original wording, Short, or your own). Changes apply within a couple of seconds, even while you play.

The app checks for updates in the background. Choose Check for updates to try again.
While Hearthstone is closed, the background helper also checks every few hours, installs a new version by itself
and says so. Checking is a plain request to GitHub. Nothing about you or your games is sent. A file named
no-auto-update in the Accessibility folder turns off automatic installation. A file named no-update-check turns
off checking altogether.

A small background helper (a scheduled task called "Hearthstone Access helper", started with Windows) puts the mod
back whenever Battle.net checks the game files, and gets it ready again on its own when Hearthstone updates. It runs
with Windows' own system rights, so it can change the game file from any account. It keeps a safe copy of the mod in
C:\ProgramData\Hearthstone Access: if Battle.net clears the Accessibility folder, the helper puts it back within a few
seconds. Both uninstall choices remove this helper and its safe copy when they belong to the selected game folder.

What's new in each version is in changelog.txt. The files folder holds what the app installs: you don't need to open
anything in it.

Logs: in the Hearthstone folder, Accessibility\HearthstoneAccess (install.log, helper.log, HearthstoneAccess.log).
To report a problem, open the mod options in the game (F3), then Logs, and choose "Send a bug report with your log".
It copies the end of the mod's log and opens a new bug report on the project's GitHub page: write what happened, paste
the log after it with Control+V, and submit it (you need a GitHub account). The log never has other people's names,
your chat or what you type. After an update, an older version's log can be next to it too, as
"HearthstoneAccess (older version).log" or "HearthstoneAccess.log.1". It can have other players' names or messages in
it, so don't post it publicly.
