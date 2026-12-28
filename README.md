# Trivia TVI

> **Status: beta (0.3.0).** Every screen of the game has been opened and compared with
> what the mod says: the menus, school desks, Classmates, Permanent Record, Report Card,
> Achievements, Options and Extras, and whole games in Study mode and Exam mode (lost and
> won), alone and with three players sharing the keyboard, with multiple choice, number
> line and map questions and every cheat. Please report what breaks, with `TriviaTVI.log` from the `TriviaTVI`
> folder (see below).

An accessibility mod for [Are You Smarter Than A 5th Grader](https://store.steampowered.com/app/1521160/)
(Steam) that adds screen reader output (NVDA, JAWS or SAPI through Tolk): menus,
questions and answers with the keys that pick them, points and score, number lines
and maps you can work without seeing them.

## Installation

1. Extract the ZIP into the game's folder (usually
   `C:\Program Files (x86)\Steam\steamapps\common\AreYouSmarterThanA5thGrader`), merging folders.
   It adds two things to `FifthGrader\Binaries\Win64`: a file `XINPUT1_3.dll` and a folder
   `TriviaTVI`. No game files are replaced.
2. Start the game from Steam. You hear "Trivia TVI loaded" a moment after it starts.
3. Press `F1` at any time for the mod's keys.

`XINPUT1_3.dll` is how the mod gets started (the game loads it for gamepads); it
passes every gamepad call on to Windows' own XInput, so controllers keep working.

`TriviaTVIKeys.exe` in the `TriviaTVI` folder keeps NVDA talking while you hold a key.
Windows repeats a held key about thirty times a second, and NVDA goes quiet at each
repeat, but this game is answered by holding keys. The helper drops those repeats while
the game is in front, stores and sends nothing, and closes with the game. If an antivirus
program objects to it, you can delete it: everything else works without it. To turn it
off, put the line `SpeechWhileHolding=0` in `TriviaTVI.ini` in the same folder.

To uninstall, delete `FifthGrader\Binaries\Win64\XINPUT1_3.dll` and the
`FifthGrader\Binaries\Win64\TriviaTVI` folder. Updating: extract the new ZIP over the old one.

## Playing

The game is played with its own keys; the mod says what is on the screen and
which key does what.

- **Arrows** move through menus, desks, subjects and options. What you land on is
  read with its place in the list ("Social Studies, 2 of 4").
- **Enter** chooses. Many buttons in this game have to be **held** (the screen
  fills up while you hold); the mod says "Hold Enter to choose" on those. The
  hold time can be changed in the game's Options, Controls, *Hold Duration*.
- **Escape** goes back. During a game it opens the pause menu.
- **Page Down** and **Page Up** read any screen line by line, for what the arrows
  can't reach: a desk's report card, what is in a set, the credits. **Home** and
  **End** go to the first and last line.
- The other keys of a screen (Q and E for tabs or the order of a list, 1 and 2 on the
  school desk screens) are said when it opens. **F1** says them again.
- Every scripted part of the show (the intro, a classmate's introduction,
  scoring) can be skipped by holding Enter; the mod says which part it is, for
  example "Read Question. Hold Enter to skip."

**Questions.** The hosts read each question and its answers aloud. When you can
answer, the mod says which key picks which answer: "Hold a number. 1, Philadelphia.
2, Boston. 3, New York. 4, Cheat." Hold the number key to answer. True or false
questions work the same way. **Q** asks the classmate beside you what they think, and
**E** has the host repeat the question.

**Cheats.** Hold **4** for the cheat menu: copy a classmate, ask the class, or get a
new question (each once per game). When you copy or ask the class, you hear who picked
what: "2, Boston, picked by Ava and Isak", or on a map "Eli, Isak, Halima and Haley
chose January. Joaquín chose August.", or on a number line "5 answers, 12 stickers".

**Points.** After a right answer you hear the points and your new score:
"Plus 150 points. Score 500." A wrong answer gets no points (in Exam mode it ends
the game). After the last question, the points are added up ("Points of this game:
2,500. Times 2.5 in Exam mode: 6,250.") and go towards the next prize of a set:
"Kindergarten Set. Eli's Experiment. 2,500 of 5,000 points." What you unlock is read,
and so are the medals you earn, one by one.

**Two or more players** (Study mode, up to 8, sharing one keyboard or controller).
Each player picks a desk in turn ("Best Friend, 2 of 8, P2"). When it is someone's
turn you hear "Best Friend, it's time to answer. Okay": press Enter, then answer.
After everyone has answered, you hear what each player chose and what they got: "Best
Friend chose France, plus 100 points, score 100." or "Nice Mom chose Canada, no
points." Party rules are announced when they start ("Special rule: Random Grouping"),
and with teams you hear who is in them: "Positive Greaser team, choose a subject.
Positive Greaser P1 and Nice Mom P3."

**Number line questions** ("Mark 350 centimeters on the line"). When answering
opens you hear the line's range and steps: "Number line from 0 centimeters to 500
centimeters, in steps of 10. Left and Right arrows move. Hold Enter to confirm.
Hold 4 for Cheat. Now at 250 centimeters." Each press of Left or Right says the
new value, as fractions where the line uses them ("1 and 3 quarters"). Hold Enter
to confirm.

**Map questions** ("Point to Utah", "Where is Cairo?", "What month is Christmas
in?"). A pin is moved over a picture: a map of the U.S. states, the world, a
calendar, the solar system, the human body. The mod names what is under the pin
as it moves ("Nevada", "Utah"), using the game's own answer data, so what you hear
is what the game will judge.

- **Arrows** move the pin. It glides while the key is held and keeps going a little
  after you let go; a short press moves it a few percent.
- **Shift and an arrow** move the pin one small step (1% of the map, 0.2% when zoomed
  in) and say where it lands.
- **Z** zooms in and out (the pin moves at half speed when zoomed in).
- **Y** shows the question again over the map.
- "Left edge", "Top edge" and so on are said when the pin can go no further.
- **"Outside June"** means the pin is in the empty space next to June. Only a pin
  inside an area counts. **F4** says the way: "June is 22 left and 3 up, in small steps".
- Hold **Enter** to confirm.

Some questions want an **exact spot** (a city, Jamestown, a place on the world map). The
mod says so when the map opens, with how close the pin must be: "An exact spot is
wanted: the pin must be within 2.5 percent of the map's width." On these maps you hear
the state (U.S. cities) or the country (world cities) under the pin and which part of
it you are in: "Virginia, east". F4 adds how far across and down it you are. Sighted
players see no city names on the map either. After the answer you hear where the
place was: "It is in Virginia, east, 3.3 percent of the map's width from your pin." The maps
are drawn roughly, so a place near a border can come out on the wrong side of it; then
the state or country next to it is named too: "It is in Wyoming, north, close to
Montana."

After a map or number line question the right answer is read when the game shows
it: "The correct answer is: California."

## Mod keys

| Key | What it does |
| --- | --- |
| F1 | The keys of the screen you are on, then these keys. |
| F2 | Repeats the last thing said. |
| F3 | Says what is selected. **Shift+F3** reads the whole screen. |
| Page Down / Page Up | Read the screen line by line. **Home** and **End** go to its first and last line. |
| F4 | Reads the question and its answers; on a number line or map, also where you are. |
| F5 | The grade you are in, the party rule, everyone's score and the cheats left. |
| F6 | Turns reading subtitles on or off (off at first: the hosts and classmates speak everything aloud). |
| F7 / F8 | Go back and forward through past subtitles, whether reading them is on or not. |
| Shift+arrows | On a map question, move the pin one small step. |

The F6 choice is remembered in `TriviaTVI.ini`.

## Game settings worth knowing

The game's **Options, Accessibility** (also in **Extras, Quiz Options**) can leave
out *Color-based questions*, *Audio-based questions* and *U.S.-based questions*.
Color-based questions are asked on a color wheel, which is a map question: the mod
names its colors as the pin moves, so they can stay on.

## Known gaps

- Games with three players sharing the keyboard have been played to the end, and one
  with five was started. Games where each player has their own controller (the second
  choice on "How would you like to play?") have not been tried.
- The helper that keeps NVDA talking while a key is held works in another game's mod,
  but has not been tried with a held key in this one. Please say if speech still stops.
- The maps of the U.S., the world and the calendar came up in test games. The color
  wheel, seasons, solar system and body maps did not; their names were only checked in
  the game's data.
- On the U.S. map the game's own data has Vermont and New Hampshire mixed up: the
  state it accepts as Vermont is the one on the coast, where New Hampshire is. The
  mod says what the game will judge, so it calls that state "Vermont", and the
  narrow state next to New York (where Vermont really is) is an unnamed region.
  The game never asks for New Hampshire.
- The game's spot for Angkor Wat lies in the sea west of the Philippines, not in
  Cambodia. The mod can only say afterwards where the game wanted it.
- One organ and two bones on the body maps have no name in the game. There you hear
  the nearest one that has: "Unnamed region near" and its name.

## What's new in 0.3.0

Every screen of the game was compared with what the mod says about it, and the gaps
were closed.

- **Maps:** empty space next to an area is now said as "Outside" it, because the game
  counts it as wrong; before, it was read as the area itself. All countries have names.
  Questions for an exact spot say so, and say which part of a state or country you are
  in. A calendar is no longer announced as a U.S. map after one, and the right answer is
  read on every map question, not only the first of a game.
- **Cheats:** who picked what is read with names, on maps too; on the number line you
  hear how many classmates agree. Used cheats say so.
- **More players:** what each player chose is read with their points. Party rules,
  teams and the score table between rounds are read.
- **End of a game:** winning or losing Exam mode, the points added up, everything you
  unlock, and achievements.
- **Screens that were silent or hard to follow:** report cards, Permanent Record sets,
  credits, achievements, icons, the title picker and desk builder, the key-changing
  window, locked items, and tabs in Options.
- **Page Down, Page Up, Home and End** read any screen line by line.
- **Other keys** of a screen are said when it opens, as you have set them in Options,
  or as controller buttons when you use a controller.
- **Held keys** no longer silence NVDA.

## Reporting problems

The mod writes `TriviaTVI.log` in `FifthGrader\Binaries\Win64\TriviaTVI`.
It records what the mod said, the keys you pressed and what was on the game's
screens. Please send it with a description of what went wrong.
