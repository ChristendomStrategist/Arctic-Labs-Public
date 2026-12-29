Hearthstone Maccess @VERSION@ for Mac

Hearthstone Maccess is an unofficial version of Hearthstone Access, the screen reader mod for Hearthstone made by the
Hearthstone Access team. Up to Rewrite 0.4.1 it was called Hearthstone Access for Mac. It isn't made, checked or
supported by that team or by Blizzard, so please don't send them bug reports about it. Report problems on this
project's Issues page instead: https://github.com/@REPO@/issues

All credit for the mod itself goes to the Hearthstone Access team: its words, its keys and how each screen behaves are
theirs. This version was made with the help of an AI assistant.

The new name
It's the same mod: your settings and your own wording are kept, and nothing has to be set up again. Some things keep
the old name, so that macOS doesn't ask for its permission again and older copies can still update: Hearthstone Access
Helper in System Settings, and the HearthstoneAccess folder and log.

What's new in each version is in the changelog (changelog.txt, next to this file).

What you need
- Hearthstone installed through Battle.net, in the Applications folder.
- VoiceOver. The mod speaks through VoiceOver, or through the Mac's system voice when VoiceOver is off.
- A Mac with macOS 12 or later (what Hearthstone itself needs). Apple silicon and Intel Macs are both supported; Intel
  Macs haven't been tested yet.

Opening the app the first time
Open Hearthstone-Maccess-for-Mac.dmg in Finder, then open Hearthstone Maccess on that disk.
If you downloaded a ZIP, expand it first and open the app inside the extracted folder.
The app isn't notarized by Apple. If macOS can't verify it, proceed only if you trust this download.
Under System Settings, Privacy & Security, find Hearthstone Maccess under Security. Choose Open Anyway and confirm.
If the file is damaged, stop and download a fresh copy from https://github.com/@REPO@/releases/latest

Installing, or updating from an earlier version
1. Quit Hearthstone.
2. Open Hearthstone Maccess and choose Install Hearthstone Maccess. For an earlier version, choose Update
   Hearthstone Maccess. The menu opens while the app checks for updates.
3. When it says it's done, eject the disk image if you used one, then press Play in Battle.net.

The app keeps a copy of itself in /Applications/Hearthstone/Accessibility. Open that copy (or this one) whenever
you want to repair or remove the mod.

Repair and build information
In the app, Repair Hearthstone Maccess reinstalls the installed build. It stays in the menu when an update is
available. Between matches, you can also press F3, then R and Enter. Repair is the third item in the English
mod options menu. The app asks before closing Hearthstone, repairing it and restarting the game. Cancel is selected
first. Older builds of 37.2 have Repair only in the app.

Installation details lists the game version, installed mod, build IDs, helper status and last compatibility checks.
Two downloads can have the same version number. If the build IDs differ and you want the downloaded fixes, quit
Hearthstone, open the app from that download and choose Install this build. Your settings are kept. If only the
installer has changed, Repair asks before replacing it.

Use Open logs to pick an available log to read in TextEdit. After you check for updates or close the message
editor, the menu returns to your previous choice. Escape closes the menu.

macOS may show a "Background Items Added" notification for Hearthstone Access Helper. That's expected: the helper
puts the mod back each time Battle.net checks the game files when you press Play. It only changes the game file
when it recognises what's there, and it uses no processor time while it waits.

If macOS stops the helper from changing Hearthstone, the app explains how to allow it: turn on Hearthstone Access
Helper in System Settings > Privacy & Security > App Management. You only need to do that once.

Playing
- Press Play in Battle.net. If the game ever starts without the mod, quit it, open the Hearthstone Maccess app and
  choose Repair Hearthstone Maccess. The helper's log says what happened:
  /Applications/Hearthstone/Accessibility/keep-mod-installed.log
- Press either Control key alone to stop speech in either layout. You stay on the same item.
- F1 says the keys for the current screen. In Mac layout, Option+F searches, Option+Tab switches to your Duos
  teammate's board, Option with the arrow keys gives Home, End, Page Up and Page Down, and Command+C copies.
  Game shortcuts use Option in Mac layout and Control in Windows layout. Change Keyboard layout in F3.
  - On many Macs the function keys control brightness, volume and so on. If F3, F4, F8 or F9 to F12 don't seem
    to do anything in the game, hold Fn while pressing them.
  - macOS takes Control+Up and Control+Down for Mission Control; use Page Up and Page Down (or Option+Up and
    Option+Down) to choose the summoning side.
  - macOS takes F11 to show the desktop; use Option+F11 and Option+F12 to make the game slower or faster when you
    play against the computer.
  - VoiceOver cuts off whatever it's saying when the next message arrives, and it can't tell apps when it has
    finished. To avoid cut-offs, the mod estimates how long each message takes to say at your VoiceOver speed, and
    the next message waits until then. If the ends of messages get cut off, press Shift+F12 to make the waits
    longer; if there are gaps between messages, Shift+F11 makes them shorter. Pressing a key drops waiting
    messages, the way a screen reader stops talking when you type.
  - Shift+F9 switches to the Mac's own system voice (your VoiceOver voice when apps can use it). It never cuts
    anything off, but braille displays don't show it. In this mode Shift+F11 and Shift+F12 make it slower or
    faster. Shift+F9 again switches back to VoiceOver. The choice is remembered. Speech history tools can keep
    what the system voice says: the mod announces each line to other apps as com.hearthstoneaccess.speech.
  - Shift+F10 restarts the system voice if it ever stops speaking.
  - In the mod options (F3), Speech, you can choose another system voice, and its speed, volume and pitch: press
    Enter on one of these, then use Left and Right, and Enter again when you're done. The items for this are there
    while the system voice speaks. To get more voices, open System Settings, Accessibility, Spoken Content
    (Read & Speak in macOS 26). Apps can't use Siri's voices.
- F8 turns the mod on and off, same as on Windows.
- Mod options: in the game menu (Escape), after Options, or F3 anywhere. Speech switches between VoiceOver and the
  system voice, and has the settings of both. Announcements chooses what's said besides what you ask for, such as
  zone names, tips, and what your Duos teammate does. The message editor, the update check and the bug report are
  there too. The order of your friends list is the last item of the social menu.

Changing what the mod says
Open the Hearthstone Maccess app and choose "Change what the mod says" (or, in the game, Mod options and then
Change what the mod says) to reword any of the mod's messages. The parts the game fills in are shown in square
brackets, like [minion name]. Empty the box to make a message silent, and choose Use Original to undo a change.
Changes apply within a couple of seconds, even while you're playing. Phrase sets let you switch between whole sets
of wording (Original, and a Short set for experienced players), save your own and share them. Your wording is kept
in /Applications/Hearthstone/Accessibility (macos-phrases.txt and the phrase-sets folder), which updates never touch.

Speech settings (optional)
The mod picks VoiceOver when it's running and the system voice otherwise. To force one, put a single word in
/Applications/Hearthstone/Accessibility/macos-speech.txt (Shift+F9 writes "voice" or "auto" there):
  auto          VoiceOver when it's on, otherwise the system voice (the default)
  voiceover     VoiceOver announcements
  applescript   VoiceOver through AppleScript; needs "Allow VoiceOver to be controlled with AppleScript"
                turned on in VoiceOver Utility
  voice         the system voice (in your VoiceOver voice while VoiceOver is on, unless you chose another one in
                the mod options)

Known limitations
- Real-money purchases aren't accessible, and the mod never makes them: Blizzard's checkout page can't be read by
  the mod or by VoiceOver. Adventure wings you don't own say "locked"; buy them in the shop.

Updates of Hearthstone Maccess
A newer version (from https://github.com/@REPO@/releases) installs itself while Hearthstone is closed: the background
helper looks for one every few hours, and says when it's done. If you're playing when it comes out, the helper says so
once. In the Hearthstone Maccess app choose Check for updates. The app asks before downloading and installing a new
version. To check right away in the game, choose "Check for a newer version of Hearthstone Maccess" in the
mod options (F3): if there is one and you choose Update, it downloads it, closes Hearthstone, installs it and starts
Hearthstone again.
Checking is a plain request to GitHub's list of releases; nothing about you or your games is sent. A file named
no-auto-update in /Applications/Hearthstone/Accessibility turns off only the automatic install, and one named
no-update-check turns off checking altogether.

When Hearthstone updates
Nothing to do, usually: when Battle.net finishes the update and you press Play, the helper says Hearthstone was
updated and that Hearthstone Maccess is getting ready, then that it's ready. If it says some of its game hooks no
longer match, everything else still works and a newer version of the mod will fix the rest. If it can't get ready at
all, it says so: open the Hearthstone Maccess app and choose Repair Hearthstone Maccess, and if that doesn't work
either, wait for a newer version.

Removing it
Quit Hearthstone, open the Hearthstone Maccess app and choose Remove Hearthstone Maccess. Both choices restore
Hearthstone and turn off its Maccess helper. Cancel is the default.

- Uninstall and keep settings saves your preferences, wording and phrase sets for a future installation.
  The installed app, logs and backups stay on your Mac.
- Complete uninstall also deletes the installed app copy, settings, saved wording, logs and
  Maccess backups, including archived Maccess copies in _to_delete. Export any wording you want to keep first.
  Choose Delete Maccess files to confirm. Escape cancels.

If you kept your settings and later want to clear them, open the app again and choose Remove remaining Maccess
files. Other files in the shared Accessibility folder and downloaded installers stay in place. If the installer
cannot verify the original game file, it keeps your recovery files.

If you installed through Glacier, use Glacier to remove its library entry. Repair in Glacier installs the mod again.

Logs, useful for bug reports
The easiest way: in the game, open the mod options (F3), then Logs, and choose "Send a bug report with your log". It
copies the end of the mod's log and opens a new bug report on the Issues page in your browser: write what happened,
paste the log after it with Command+V, and submit it (you need a GitHub account). The log never has other people's
names, your chat or what you type.
- What the app did: ~/Library/Logs/Hearthstone Maccess.log (in your home folder's Library). When something
  goes wrong, the app also puts a copy in /Applications/Hearthstone/Accessibility.
- What the helper did: /Applications/Hearthstone/Accessibility/keep-mod-installed.log
- What the mod did: /Applications/Hearthstone/Accessibility/HearthstoneAccess/HearthstoneAccess.log, and
  install.log next to it for installs and Hearthstone updates. After an update, an older version's log can be next to
  it too, as "HearthstoneAccess (older version).log" or "HearthstoneAccess.log.1". It can have other players' names or
  messages in it, so don't post it publicly.
