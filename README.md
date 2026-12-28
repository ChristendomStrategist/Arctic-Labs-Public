# Accessible Operator

A screen reader mod for *911 Operator* (Steam). It speaks through NVDA, JAWS or
other screen readers via Tolk, and falls back to Windows SAPI voices.

Status: test build 0.3.0. Tested in the game: the menus, the career
tutorial (Kapolei, chapter 1), free game shifts with calls, dispatch and support
requests, the management screens and the end-of-shift summary. Not tested yet:
later career chapters, story cities, JAWS, the Search and Rescue DLC, and the
0.3.0 checks for units that can't leave a scene.

New in 0.3.0: reports close by themselves when you tab away, when the call ends
and when you send a unit, so Escape is rarely needed. Units the game won't move
say "can't go now" and why, sending a busy unit says which incident it leaves,
units say "at" or "to" an incident, and bodies count as a need. Escape on a
loading tip or tutorial message no longer opens the quit question, the
quit-duty question starts on Cancel, and the summary's totals say "all duties"
with Tab jumping between sections. Search and Rescue search areas are read.

## Install

1. Unzip the archive into the game folder, usually
   `C:\Program Files (x86)\Steam\steamapps\common\911 Operator`.
   `winhttp.dll` must end up next to `911.exe`.
2. Right-click the downloaded zip, choose Properties, and tick Unblock before
   unzipping. Otherwise Windows may refuse to load the mod.
3. Start the game from Steam. When Steam asks which program to launch, pick
   **911 Operator**, not the Call Editor.
4. A small "911 Operator Configuration" window may come first (screen size and
   quality). Press Enter there to play.
5. You will hear "Accessible Operator loaded. F1 for help." once the mod starts. Next comes the
   publisher's news page: Enter continues, and a checkbox skips it next time.
   Then the intro video, which any key skips, and the main menu.

If you already use BepInEx for other mods in this game, note that the zip
replaces `BepInEx\config\BepInEx.cfg`. The mod only needs `Type = MonoBehaviour`
under `[Preloader.Entrypoint]`; with BepInEx's default the game's own scripts fail
to load and the menus stay dead.

To uninstall, delete `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version`
and the `BepInEx` folder.

## Keys everywhere

| Key | Action |
|---|---|
| Up, Down | Move through the current list |
| Home, End, Page Up, Page Down | Jump in the list |
| Letters | Jump to the next item starting with that letter (menus) |
| Enter | Activate |
| Left, Right | Change a slider, option or checkbox |
| Shift+Enter or I | Details of the current item |
| F1 | Help for the current screen |
| F2 | Repeat the last thing spoken |

## Menus

The main menu, career and free game city choice, difficulty, options, help and
achievements are read as lists. In career, Left and Right change the city. In
free game, Left or Right on a city opens its options (update, delete). The
credits and each new career chapter card are read as they appear; Escape stops
the credits. On loading screens, Left and Right page through the tips, and once
loading is complete Escape presses Continue. Escape on a loading screen or a
tutorial message stays there; it no longer opens the game's quit question behind
it.

## On duty

Duty is split into lists. Tab and Shift+Tab move between them: incidents, units,
the open report and the radio log. Tabbing away from a report closes it, unless a
call is still going. A report also closes when its call ends, and when you send a
unit from it (during a call you stay on the call); focus lands on that incident
in the incidents list. A send-unit or move list goes back to the list it was
opened from, on the same incident or unit.

| Key | Action |
|---|---|
| Space | Answer the ringing phone |
| 1 to 9 | Say that option during a call |
| R | Repeat what the caller just said |
| Shift+R | Read the whole call |
| O | Repeat your options |
| D | Send a unit to the open incident (best fit first, then distance; the order stays put while the list is open) |
| D on a unit | Choose an incident for that unit |
| M on a unit | Move that unit to a district or building, or to a search sector |
| N | Open the newest incident |
| B | Go to the newest support request: its report and its send-unit list. B again goes to the next older one |
| Shift+B | Repeat the newest support request in full |
| T | Time left, speed, open incidents, cash and score |
| Escape | Close a menu, then the report, then ask whether to quit the duty (the question starts on Cancel) |
| P | Pause, and press again to resume at the speed you had. Calls can't be paused, and expert difficulty has no pause |
| Z, X | Slower and faster (announced) |
| Ctrl+V | Read caller lines that are voice acted as well (off by default) |
| Ctrl+M | Radio messages on or off |

The incidents list says how many units are on the way to each incident and how
many are at the scene, and marks incidents with an open support request. The
report lists what the incident needs (bodies to collect included), any support
request, the units that have arrived, the units on the way, and the people and
objects on scene. In the units list a unit is "at" the incident it is working
and "to" the one it is driving to, or names the station or hospital it is
heading for.

The send-unit list starts by saying what the incident needs, what is still to
send and which units are already sent. Then the units: first a service the
incident needs that nobody has been sent for yet, then needed services that are
already on the way, then the rest. When suspects or injured people are waiting
for transport, units with room come first and say how much room they have.
Units already on this incident are at the end of the list. A unit the game
would not let go says "can't go now" and comes after the free units: one in a
fight, one alone at an incident where injured people still need it, one holding
a roadblock, or one off duty. Choosing it says why, and nothing is sent; this is
checked for M as well. Sending or moving a unit that is working another incident
says which incident it leaves.

### Support requests

When a unit at a scene calls for help, you hear what it needs and what can
help, even with radio messages turned off. For example: "Support request. Unit 1
needs police transport at Vandals, 109 6th Street Northwest. 1 arrested suspect
waiting to go to jail, and Unit 1 has no room left. No police unit with room on
the way. Nearest free: Unit 3, Police car, room for 2, 4.1 kilometers west. B to
respond."

The requests are police transport, medical transport, backup for a unit under
fire, and officer down. The same request is not repeated within 45 seconds;
Shift+B gives the latest count. A request closes by itself once it is met: the
suspects are collected, the fight is over, and so on.

Incidents, results, radio messages and time warnings are announced as they happen.
A unit that spots an incident while driving past is announced once a minute at
most, and not at all when it is the incident the unit is already working or
heading to. Long pauses in calls are read as "..." instead of every dot.
Tutorial steps are read as they appear, with the mod's keys for each step
added.

### Search and Rescue

With the Search and Rescue DLC, a search shows in the incidents list as a search
area. Any unit can search; fire crews are fastest. M on a unit lists the search
area's sectors first, nearest first ("Search sector north of Missing child").
When a search finds what it was looking for, you hear it, and it joins the
incidents list as a found incident; the units that searched go there. This part
is not tested in the game yet. The DLC reinforcements (and those of Special
Resources and Emergency Lights) need the mouse and are not read yet.

## After a shift

The duty summary lists the last duty's results and money, every incident with
its outcome and reputation change (Enter reads its report and the call), staff
events, and the totals for all duties, each said with "all duties" so it is
not taken for the last duty's. Tab and Shift+Tab jump between the last duty,
its incidents and the totals. Escape or Back returns to management.
Statistics in the management overview opens the same summary; its incident list
is kept only until the game is closed.

## Between shifts (management)

Tab moves between overview, teams, unassigned staff, vehicles and equipment,
recruits, and the vehicle and equipment shops. Enter on any item lists what you
can do with it. Escape goes back to the overview; in the overview it asks
whether to quit to the main menu (the game saves first). Start deployment and
Statistics are the overview's first items.

A team needs a vehicle before it has seats. Then add staff of the same service,
and give them equipment. Buying, hiring and selling show the game's own
confirmation, which is read out.

When you choose staff for a seat, the list starts with your own staff of the
right service, then recruits of that service, then the other services. Every
assignment and hire is checked: you hear "Keba Jackson joined Unit No. 4" (or
that it did not happen) and stay in the team on its next empty seat. When the
team is full you are back on it in the Teams list. After a confirmation box or
the statistics page you return to where you were.

Staff hurt on duty can't join a team or be dismissed until they recover. They
recover a little for every duty they sit out, and the lists say how many
duties are left. A team that the game would refuse to deploy (no crew, no
vehicle, too many crew, staff of the wrong service) is marked invalid with the
reason. The game's "You have some invalid teams!" box names them.

## Options

These are saved in `BepInEx\config\com.tbgstudios.accessibleoperator.cfg`:

- `ReadVoicedLines` reads caller lines that already play as recorded speech.
- `RadioMessages` announces unit radio messages.
- `SceneEvents` announces new, resolved and failed incidents.

## Problems

The mod writes `AccessibleOperator.log` in the game folder. Please send it along
with any report.
