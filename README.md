# Accessible Operator II

A screen reader mod for *112 Operator* (Steam). It speaks through NVDA, JAWS or
other screen readers via Tolk, and falls back to Windows SAPI voices. It was
called Accessible Operator 112 before.

Status: test build 0.2.0, for game version 1.17.14. New in 0.2.0: support
requests from units, moving units (M), and more dispatch help. Support
requests, moving units and search areas were tried in the Berlin campaign on
Easy, by reading what the mod sends to speech. 0.1.0 was tested in the game
with NVDA: the main menu and options, starting a campaign (Berlin, easy), the
tutorial, two duties with calls, incidents, dispatch and radio, the end of a
duty (game over and a passed duty), and management: units, buying a vehicle,
hiring crew, ready-made units, objectives, e-mails, weather, statistics and
districts, setting up a free game (random city, districts, options), loading
saved games, a campaign promotion with its new districts, and the scenarios
on Easy: Plane crash, California wildfires, Somewhere in the north, Pacific
Ring of Fire, Frankenstorm, Heat wave, Shootout and International Summit. Not
tested yet: boats and incidents on water, Normal and Hard scenarios, Australia on fire (DLC), choosing new
districts with career points in a free game, the facilities panel (DLC), and
JAWS.

## Install

1. Unzip the archive into the game folder, usually
   `C:\Program Files (x86)\Steam\steamapps\common\112 Operator`.
   `winhttp.dll` must end up next to `Operator 112.exe`.
2. Right-click the downloaded zip, choose Properties, and tick Unblock before
   unzipping. Otherwise Windows may refuse to load the mod.
3. Start the game from Steam. You will hear "Accessible Operator II loaded.
   F1 for help." once the mod starts.

The zip holds BepInEx 5 (64-bit), the mod and Tolk. If you already use BepInEx
in this game, you only need `BepInEx\plugins\AccessibleOperatorII`.

If you had installed it as Accessible Operator 112, delete the old folder
`BepInEx\plugins\AccessibleOperator112`, or both copies will talk at once. The
mod tells you when it finds that folder. Your settings are carried over.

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

The main menu, options, the city and district choice, career stage and
difficulty are read as lists. In the free game city search, the search and its
result are read when they appear ("Searching...", then the city). Load game
lists each save with its city, date, duty and type; Delete save follows each
one, and the game asks before deleting. Questions that would delete a save, end
the duty or lose progress start on No.

On loading screens the first aid tip is read, then the download progress of a
new city's map ("Downloading data tile 82 of 273"). Left and Right read other
tips. Start appears when loading is done, and Escape presses it too; before
that, Escape says how far loading is. If the map download fails, the error is
read.

Scenarios: the scenario list gives each scenario's title, place and date, its
description and objectives. Choose a difficulty (Easy, Normal, Hard), then
Start. A scenario starts the duty directly; the first time, downloading the
city's map can take several minutes. Cutscene subtitles are read as they appear;
Escape skips the cutscene. Tutorial messages are read as they come up. When the
tutorial asks you to click something, Enter does it ("Do it"); "Skip this step"
moves on without doing it. Messages that explain a mouse action end with the
mod's keys for it.

## On duty

Duty is split into lists. Tab and Shift+Tab move between them: incidents, units,
the open report and the radio log. When the game opens a report (a new call, an
incident you chose), the report list opens with it. Tabbing away from a report
closes it, unless a call is going.

| Key | Action |
|---|---|
| Space | Answer the ringing phone; with no call ringing, pause and resume |
| 1 to 9 | Say that option during a call (in a submenu: pick that item) |
| R | Repeat what the caller just said |
| Shift+R | Read the whole call |
| O | Repeat your options |
| L | Location trace: found, or how far along |
| D | Send a unit to the incident you are on (best fit first, then distance) |
| D on a unit | Choose an incident for that unit |
| M on a unit | Move it to a search sector, a district or a station |
| B | Go to the newest support request and its send-unit list; again for older ones |
| Shift+B | Repeat the support request |
| Enter on a unit | Its orders: send, move to a place, patrol, return to base, go to its post, details |
| N | Open the newest incident you have not looked at |
| T | Time left, speed, open incidents, support requests, free units, the duty clock (12 game hours per duty), money and reputation. After the duty time is up, the duty ends once the open incidents are done |
| P | Pause and resume |
| Z, X | Slower and faster |
| Escape | Close a list or the report; with nothing open, the game menu |
| Ctrl+V | Also read caller lines that play as recorded voice (off by default) |
| Ctrl+M | Radio messages on or off |
| Ctrl+N | New, resolved and failed incident announcements on or off |

Calls: the caller's recorded lines play as audio, and lines without a recording
are read. Your options are read when they appear. The location trace is
announced when it finds the caller.

The incidents list gives each incident's services, address and time left to
respond; an incident that travels across the map (a march, a convoy, someone
fleeing) is "on the move". A report lists the description, hints, what the incident still needs,
the units at the scene and on the way, and, once a unit has seen it, what is on
the scene. After a call, the report also has the game's report form: mark the
services the caller needs (police, medical, fire) and the send-unit list puts
those units first. A title and notes are optional.

The send-unit list says what the incident needs, then lists units: services
the incident still needs first, units with room when people are waiting to be
taken away, free units before busy ones, then by distance. Distances come with
a direction, from the unit toward the incident ("2.1 kilometers south west").
The list starts with what is needed, what is still to send and what is already
sent. "All sent" means every service the incident needs has a unit there or on
the way; when the units there have no free seats for the injured or arrested
people still waiting, the incident says so ("3 patients have no ambulance
seat") and asks for more.

A unit the game won't move says "can't go now" and comes after the others, for
example one whose patients have nobody else. Choosing it says why, and nothing
is sent. Units already on the incident are last. Sending a unit that is
working somewhere else says which incident it leaves. Sending a unit from a
report closes the report and puts you on that incident in the list; during a
call the call stays open.

### Support requests

Units at a scene radio for help, and the game shows most of that only as a
small bubble on the map. The mod reads it as a support request: which unit
asks, for what, where, what is there, who is on the way, and the nearest free
unit that can help. Units ask for police, medics, firefighters, more
firefighters for a growing fire, police transport, medical transport and
backup when attacked or shot at. A hurt crew member is reported too ("Officer
down").

B goes to the incident with the newest request and opens its send-unit list;
B again goes to the request before it. Shift+B repeats the request. The
incidents list marks these incidents ("requests medics"), and the report has a
Support line. A request closes by itself when the help is there or the
incident ends. Repeats are kept quiet while help is on the way. Support
requests are read even when radio messages are off.

### Moving units

M on a unit, or Move to a place in its orders, lists where it can go: open
search sectors first, then districts and stations, nearest first. Use it to
spread units over the city before anything happens.

A search incident (a missing child, for example) covers an area split into
sectors, and any unit can search. Sending a unit to the incident starts it in
the area; M picks a sector, and says which ones are already being searched.
The report says how many sectors are left and who is searching.

### Time

The mod warns at 5, 2 and 1 minutes before the end of the duty, and says how
many incidents are still open when the time is up. If you give orders while
the game is paused, it reminds you once that it is paused. A live call can't
be paused, and the mod says so.

A major (area) fire, as in the California wildfires scenario, is a set of
burning areas that spread, merge and go out. Each area is an incident: "New
burning area, Major fire, needs units with water". Only units with a water
tank can fight it, so only those are offered; they pick a burning sector
themselves and refill on their own. The report says how many sectors are
burning and lists each unit fighting the fire with its water level, and the
fire keeps asking for more units while it burns. "Fire out" tells you when an
area is put out.

In snow (the Somewhere in the north scenario) a unit can get stuck: it radios
"We're stuck!", a Buried unit incident appears at it, and it counts as busy,
"stuck, waiting for help", until a unit you send digs it out.

In the International Summit, a VIP drives across the city ("VIP Transit, units
cannot be sent, on the move") and incidents appear on the route ("Secure the
crossroad"). Each of those says how far the VIP still is ("VIP 800 meters
away"): secure the closest first. Someone fleeing (the final chase) is "on the
move" too; police block their way, so send several units, and "Got away" tells
you they reached the edge of the map.

Some scenario incidents cannot take units, such as a plane still in the air.
They are announced with "units cannot be sent", and they are left out of a
unit's incident list.

Units' radio messages that have text are read ("Unit #3: Fire unit needed").
Recorded radio replies play as audio. The radio log keeps the last 40.

## After a duty

The duty summary reads the statistics (each with its value), staff news such as
promotions, and every incident with its result and reputation change. Enter on
an incident reads its report and lists the call under it. Game over reads the
reason, with See summary and Retry last duty. Tab and Shift+Tab jump between
the statistics, the staff news, the incidents and the buttons. A finished scenario reads
Congratulations, the medal you won (bronze for Easy, silver for Normal, gold
for Hard) and See summary; the summary ends with Exit to main menu.

After a promotion in the campaign, Continue opens the promotion map: it names
the new districts, the campaign progress and all your districts. Continue
reloads the city with them.

## Management

Tab moves between the overview, the units, an open panel and an open shop.

- Overview: money, career points and reputation, Start duty, and the panels:
  units, objectives, e-mails, weather, statistics and districts. Enter opens a
  panel. Start duty says if the game blocks it.
- Units: one line per unit with its vehicle and crew, what makes it invalid
  (no crew, injured crew), and the district it starts the duty in. M on a unit
  moves it to another district or station; that is where it starts. Enter on a unit lists its vehicle, each crew member
  and their gear, Add crew, Starting place, Rename, Usable by dispatchers, and
  Delete (Enter twice). Enter on the vehicle, a crew member or their gear opens the game's
  shop for it.
- Shops: the garage or reserve first, then what can be bought, with prices and
  figures. Enter buys or assigns; you hear what changed in the unit and the
  money spent. Escape closes the shop.
- E-mails: each mail says if it is unread or important. Enter opens it and
  reads it; replies (such as Send next tip) and Delete this mail follow it.
  The game deletes a mail at once, without asking.
- Rename unit: the old name is selected, so typing replaces it. Enter
  finishes.
- Weather: each chart is one line, hour by hour.
- Escape closes an open panel (objectives, e-mails, weather and so on) and
  goes back to the overview.

Add new unit opens the vehicle shop; after the vehicle comes the crew shop.

Add predefined unit lists ready-made units: filters (Show all, police,
medical, fire), the sort order, then one line per unit with its service,
speed, seats, price and crew. It says "not enough money" when you cannot
afford it, or why it is unavailable (for example, only 3 of its 4 crew can be
hired now). I reads the description and each crew member's skills and gear.
Enter buys it and tells you the new unit's name and the money left.
T says money and reputation here too.

## Options

These are saved in `BepInEx\config\com.tbgstudios.accessibleoperatorii.cfg`:

- `ReadVoicedLines` reads caller lines that already play as recorded speech.
- `RadioMessages` announces unit radio messages. Support requests are read
  either way.
- `SceneEvents` announces new, resolved and failed incidents.

## Problems

The mod writes `AccessibleOperatorII.log` in the game folder. Please send it
along with any report.
