# VI Millionaire

Screen-reader accessibility for **Who Wants to Be a Millionaire? – New Edition**. Speech goes
through **Tolk**, so it works with NVDA, JAWS and other major Windows screen readers.

## Install

1. Install [MelonLoader](https://melonwiki.xyz/) 0.7 or later, **pointing its installer at
   `WWTBAM.exe`** — not at the game folder.

   The Steam download ships a leftover Macintosh build, `WWTBAM.app`, in the same folder. Let the
   installer choose for itself and it may pick that one and install the Macintosh loader, which
   does nothing on Windows: the game starts normally, no error appears, and the mod never loads
   because the loader never ran. **Check for `version.dll` in the game folder afterwards** — if it
   is not there, MelonLoader did not install for Windows.

2. Copy everything in the release archive into your game folder and let it merge. `Mods\` lands
   where MelonLoader looks for it, and `Tolk.dll`, `nvdaControllerClient64.dll` and `SAAPI64.dll`
   land beside the executable where Tolk looks for them.

Speech is bundled, so there is nothing else to fetch. It used to be a separate download with a
trap in it: leaving out Tolk's two companion DLLs made Tolk load successfully and then produce
no sound at all, which is indistinguishable from a broken mod. All three ship here, 64-bit.

They are not part of this mod and keep their own licences — Tolk under LGPLv3, the NVDA
controller client under LGPLv2.1. See `licences/THIRD-PARTY.txt` in the archive.

Start your screen reader before the game. The mod announces itself once it is ready, and tells
you if any of its features could not attach to this version of the game.

If nothing is spoken, the MelonLoader console says why in one line — a missing `Tolk.dll` names
every folder it searched, and a 32/64-bit mismatch says so explicitly.

## Keys

### Anywhere

| Key | What it does |
|---|---|
| **Arrow keys** | Move through menus, answers and lists |
| **Enter** | Activate what is in focus. On the question packs, continue with what you have chosen |
| **Space** | Describe the focused item in full. On the question packs, select, deselect or buy it |
| **Escape / Backspace** | Back out |
| **Home / End** | Jump to the first or last item |
| **F1** | Where am I — the screen and the item in focus |
| **F2** | Repeat the last announcement |
| **F3** | Turn the mod's speech on or off |
| **F6** | Read the key list, starting with the screen you are on |
| **F7** | Write what the mod can see to a file, for bug reports |
| **Comma / Period** | Step back and forward through what has been said |
| **Shift + Comma / Period** | Jump to the oldest or newest announcement |

In lists longer than about seven items — the shop, the question packs, the online scoreboard —
typing letters jumps to a matching entry. On those screens the information keys below need
**Alt**; everywhere else they work on their own.

### During a question

| Key | What it does |
|---|---|
| **R** | Repeat the question and every answer |
| **N** | Which question you are on, out of how many |
| **L** | Open the prize ladder; arrow through it, Escape closes |
| **M** | What you are playing for |
| **W** | What walking away right now is worth |
| **J** | Every lifeline, and which are still available |
| **P** | The audience vote, and what the friend on the phone said |
| **T** | Time remaining, in timed mode |
| **I** | The candidate's job and hobby, on the character screen |
| **Alt + M** | Your coin balance |

### Online

| Key | What it does |
|---|---|
| **O** | Lobby status — players and time remaining |
| **U** | Your rank, your score, how many are out and how many are still playing |
| **S** | Open or close the standings — every player in the room, in rank order, walked with the arrows |

### The game's own controls

These belong to the game, not the mod, and are not obvious without the screen:

| Key | What it does |
|---|---|
| **Shift**, or **LB / RB** on a controller | Reach the lifelines, and leave them again |
| **Start** on a controller | Pause |

In the lifeline strip, **Backspace** also goes back to the answers without spending anything.
The game itself only offers Shift for both directions, which is easy to get wrong in the one
place where getting it wrong costs a lifeline.

## What gets read

**Automatically.** New questions, with all four answers in one announcement. The two answers a
fifty-fifty removes, and the two that remain. The audience vote, once the bars have finished
filling. What the friend on the phone answered and how sure they were. Locking in an answer, and
whether it was right. The correct answer after a wrong one, and what you are left with. Winning
the top prize, and walking away. The countdown at thirty, twenty, fifteen, ten and each of the
last five seconds. Menu and list focus, always with the position in the list. Purchases, and your
new balance. The loading screen's tips, and — the one that matters — the moment the game has
finished loading and is waiting for a key, which otherwise looks exactly like a game still
loading.

**Online.** The lobby, as soon as it opens: how many have joined, how long is left, and the name
you are playing under. The last ten seconds of the wait, and the countdown into the first
question. Every question and its four answers, which offline hooks never reached because online
runs on its own classes. Right or wrong, and what the answer was — including for the questions
you watch after being knocked out. Sudden death starting, and what it changes. The field thinning
out as players are eliminated. Your own elimination, with the rank it left you on, and that you
are now spectating. Losing the connection, which otherwise looks exactly like waiting. Why online
could not be reached, when it cannot.

**Read at your own pace.** The prize ladder and the credits are lists you walk with the arrows
rather than announcements that go past once. The answers and the question packs are read as
straight lines, not as the grids they are drawn as, so down moves from A to B rather than to
whatever sits physically below.

**On demand.** Everything in the key tables above.

## Settings

`UserData/MelonPreferences.cfg`, section `VI_Millionaire`. Among them: show MelonLoader's console
window again (`HideConsole`, hidden by default — it is a second window in alt-tab that says
nothing a player can use, and `MelonLoader/Latest.log` is written either way), turn list positions off,
turn wrap-around navigation on, stop the countdown announcements, stop answers being read
automatically, stop the loading tips, change the type-to-search threshold, and turn on verbose
logging for a bug report.

`LinearGrids` is worth knowing about. The answers and the question packs are drawn as grids and
read as straight lines; turning it off gives the game's own grid movement back, which is what you
want if you are playing alongside someone reading the screen.

## Languages

The mod speaks English or German, and follows the language you pick in the game. Anything the
game itself wrote — questions, answers, menu labels, prize amounts — is read back exactly as the
game rendered it, so it is already in your language whichever one that is.

## Known limits

Every field and method the mod uses has been checked against the game's own assembly. Two things
remain genuinely out of reach:

- **Guaranteed levels are not announced.** This is a limit of the game, not of the mod: a ladder
  rung holds only its amount and some images, with nothing marking it as a safe level. So `W`
  tells you what walking away is worth and makes no claim about what a wrong answer would leave
  you — saying you had banked money you had not would be worse than saying nothing.
- **"Ask the presenter" returns nothing.** The host's advice is voice-over with no on-screen text
  anywhere the mod can read. The other three lifelines are fully covered, including the friend's
  answer and how confident they are.
- **The additional-content panel cannot be read or left**, so its menu entry has been removed. The
  main menu offers five options rather than six. The panel the sixth opened could not be detected —
  four different signals were tried and each was either always true or never true — and the
  keyboard cannot close it, so there is no way back from it without a controller or restarting the
  game. Nothing is lost: it only ever led to a Steam store page. `CHANGELOG.md` records everything
  known about it, for anyone who wants another go.

If something else does not work on your install, press **F7** during the moment and send the file
it names along with `MelonLoader/Latest.log`.

## Building

    dotnet build wwmmod/wwm.stubcheck.csproj    # type-check, no game needed

    dotnet build wwmmod/wwm.csproj -p:GameDir="...\Who Wants To Be A Millionaire"

`GameDir` defaults to the usual Steam path and also reads a `WWTBAM_DIR` environment variable.
If MelonLoader is not installed into the game yet, point `-p:MelonDir=` at any MelonLoader
`net35` or `net472` folder — the mod only needs it for reference assemblies.

## Credits

- Original mod: Atlan, with Gemini and Claude
- Windowless rewrite: with Claude (Anthropic), using RimWorld Access as the reference architecture
- Tolk, MelonLoader, HarmonyLib

Not affiliated with or endorsed by Microids. Ships no original game code.
