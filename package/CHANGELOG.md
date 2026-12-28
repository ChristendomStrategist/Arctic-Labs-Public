# PIE access changelog

## 2.0 — Hear the other player

- **The other player's moves are read whether you host the match or join it.** When you hosted,
  nothing they did was read. Now both of you hear the same: traits evolved and devolved,
  flights, missiles and strikes, immune shock, benign mimic, and the co-op boosts.
- The computer's abilities in a practice match are read too, not only its traits.
- The other player's bubbles come as one line every ten seconds, such as "popped 3 bubbles".
- **Chat is read the moment it arrives**, on any screen, and so are the game's notices that the
  other player left or the connection was lost. Muted chat stays silent.
- The history buffer has its own Chat list, so messages are not lost among the moves.
- In versus, the other player's starting country is no longer given away. Finding it is part of
  the game, and it is still announced when you do.
- **Speech now goes through Prism instead of Tolk.** It works with NVDA, JAWS, System Access,
  ZoomText, Window-Eyes, SenseReader, PC-Talker, ZDSR and Boy PC Reader, and uses the voices in
  Windows when no screen reader is running.
- **What the mod says with NVDA now reaches a braille display too.** Before, NVDA only spoke it.
- If you close or restart your screen reader, or change to another, the mod follows it without
  restarting the game.

## 1.16.0 — Every way to play, start to finish

A pass over every screen before a game, every mode, multiplayer and the Scenario Creator.

### Before a game

- **Speed runs, outbreaks and custom scenarios now work like the other screens.** Each says what
  is on it when it opens, with your best times, today's outbreaks and their mutators, or the
  scenario list. Up and Down move, Left and Right change a setting, Tab changes group, Space
  reads the details.
- **Searching for custom scenarios works.** Enter in the search box used to close it without
  searching. You can also choose the category and language, and turn pages.
- **Subscribing to a scenario takes a second Enter**, so a stray key cannot do it.
- The outbreak loadout, rewards and global report can all be read and used.

### Multiplayer

- **No more "chat btn" and "scroll btn".** The chat window, the scroll arrows and the other parts
  the game keeps for the mouse no longer take over the keyboard. F10 or slash opens the chat when
  you want it, and Escape closes it.
- **Staying a minute on one screen no longer throws you back to the map.** The mod took a quiet
  minute for a crash and put the map over whatever was open: the match result, a question, a
  country you were reading.
- The lobby, plague editor and match menu are ordinary lists, in plain words.
- The same message is no longer read two or three times.
- The result screen has the outcome, both plagues' figures, the graphs and what each side evolved.
- What the game hides about the other player's countries is hidden here too, and says so.

### During a game

- **Abilities that need a target work from the keyboard.** The country list shrinks to the
  countries that will do. Vampire flights, hordes, ape travel, worm planes and missiles, which
  need two choices, never worked before.
- F9 gives each ability its number, price, uses left and description.
- Enter on a country opens its details, and Left and Right there go to the next one.
- Figures on the map stay up to date while you read.
- Simian Flu, Shadow Plague, Necroa and Xenolith show their own figures: ape colonies, lairs,
  zombies, how much of the planet is transformed.
- **Scenarios that rename things are read with their own names.** Fake News has a manifesto,
  virality and funds; Hell on Earth has sin and a ritual. The mod used to say DNA and cure.
- Ctrl+Tab from the map goes straight to the disease screen, as it says. The achievements moved
  to Ctrl+Shift+Tab.
- The disease screen's first tab lists your plague's figures.

### After a game

- The statistics screen is grouped, and has the graphs in it.
- The replay behind it no longer reads out old mutations and news as if they were happening.
- The game's disease and world keys no longer leave or restart from there without asking.

### Scenario Creator

- **Now part of PIE Access.** There is nothing separate to install or patch.
- Every editor can be used from the keyboard: scenario, disease, traits, world, countries, routes,
  government actions, events and their conditions, translations. F10 opens the menu.
- Loading, saving, publishing and deleting are all reachable, and every question the
  Creator asks is read out.

### Loading

- "Stats" and "Xenolith DLC" are no longer announced while the game loads. Those were hidden
  panels.

## 1.15.0 — Works with the November update, and stays installed after the next one

Tested with Plague Inc 1.24.0.9 (Steam build 26621768, 12 November 2026).

### Why the mod went silent

The mod was started by one call written into the game's `Assembly-CSharp.dll`. The November
update replaced that file, as any update can, and the mod was gone until the installer was run
again. Nothing the mod reads in the game had been removed or renamed.

### What changed

- **The mod no longer changes any of the game's files.** It lives in its own `PIE-Access` folder
  and is started by Unity Doorstop, a small loader beside the game. Steam updates and file
  verification leave both alone, so there is nothing to run again after an update.
- **Two ways to start.** If the game renames the code the mod starts from, the mod starts with
  the first scene instead. If a start does not finish, the next one goes the other way.
- **It tells you when something is wrong.** If the mod cannot start at all, a message box says so
  and names the log. If an update breaks part of it, the start-up self-test now counts failed
  hooks as well as missing screens, and says so aloud.
- **No .NET needed to install.** The patcher is gone. Install.cmd finds the game in any Steam
  library, removes an older PIE Access, and copies the files. Unzipping into the game folder by
  hand works too.
- **Ready for later Unity versions.** Scene searches use whichever call the engine still has, and
  the build checks every library call against both the game and the Scenario Creator.

### Fixed

- The Scenario Creator: a mod built for the game's current Unity version could not start there,
  because the Creator is still on an older one.
- Evolving or devolving no longer says "Cost" with the wrong number first. The game passes the
  total DNA spent so far there, not the price. The line with the real price was always right.
- Starting the tutorial no longer claims "The tutorial did not start" when it did, and no longer
  sets it up twice.

## 1.14.2 — The stray devolve prompt was the game's own Enter, not the mod's

1.14.1 blamed this on the mod abandoning its own confirmation. That was wrong,
and the fix shipped with it did not stop the prompt. The tester's log settles it:
at the moment the prompt appeared there is no `DevolveTech` line anywhere in the
log. **The mod never asked to devolve.** The game did.

### What actually happens

`CActionManager` polls Unity's input itself. It does not receive the mod's
events, so the game's own handlers see the very same keypress the mod is using to
drive the screen — both run, every time.

On this machine, and by default, `INPUT_CONTINUE` is bound to **Return and Tab**:
the two keys used most on the disease screen. On the upgrade panel that action
runs `CUpgradeSubScreen.OnAccept`, which is:

    if (evolve active && enabled)        OnClickEvolve();
    else if (devolve active && enabled)  OnClickDeEvolve();

Evolving a tech is precisely what takes the Evolve button out of play and makes
Devolve the live one. So buying a tech leaves the panel armed to devolve, and the
*next* Enter or Tab — continuing to evolve, or switching tabs — ran
`OnClickDeEvolve` and asked "Devolve the selected disease evolution?".

That is the whole bug, and it explains the "occasionally": it depended on what
was pressed next, not on anything the mod had done.

### The fix

`DiseaseScreenBinder` already took `INPUT_EXIT`, `INPUT_GOBACK`, `INPUT_LEFT` and
`INPUT_RIGHT` off the game while the disease screen is the mod's. It now takes
`INPUT_CONTINUE`, `INPUT_ACCEPT`, `SC_INPUT_EVOLVE` and `SC_INPUT_DEVOLVE` as
well, and gives all eight back on unbind. The mod works the Evolve and Devolve
buttons by reflection and owns Enter and Tab on that screen, so it needed none of
them.

Detached screen-wide rather than just on the panel, deliberately: `Update()`
fires only the first listener whose GameObject is active and then breaks, and
`IGameSubScreen.Initialise` registers `INPUT_CONTINUE -> Forward` on *every*
subscreen. Unhooking the panel alone would have handed Enter to whichever
subscreen was next in line — a stray screen change in place of a stray prompt.

`SC_INPUT_DEVOLVE` is the one worth noting: it runs `DevolveAction`, which calls
`acceptDevolve()` with **no confirmation at all**. It is unbound by default, so
nobody has hit it, but it was one rebind away from silently devolving a tech.

This also removes a quieter misreport. With two handlers racing for one press,
whichever ran first decided the outcome, so a tech the player had just bought
could be announced as "was already evolved".

### What 1.14.1 got right anyway

The deferred-verdict work in `DevolveTech` stands and is still wanted. Devolving
from the Purchased tab really is asynchronous — `OnClickDeEvolve` only raises the
confirmation, and `acceptDevolve` does the work afterwards — so judging it
synchronously did produce a false "the game refused it" on a devolve that
succeeded. That was a real bug. It simply was not this one.


## 1.14.1 — Devolving asks before it devolves

> Correction: this entry also claimed to fix the stray devolve prompt during
> purchasing. It did not — see 1.14.2 for the real cause. The deferred-verdict
> change described below is still correct and still in place.

The devolve confirmation turning up in the middle of evolving was the mod's own
dialog, abandoned and left on screen.

`CUpgradeSubScreen.OnClickDeEvolve` does not devolve anything. If there is a tech
on the panel it raises a Yes/No confirmation and returns; the devolve happens
afterwards in the panel's `acceptDevolve`, only if the player says Yes.

`DevolveTech` treated it as synchronous. It called `OnClickDeEvolve`, checked
`IsTechEvolved` the instant it returned, found the tech still evolved — of course
it was, nobody had answered — and announced **"was not devolved. The game refused
it."** Then it rebuilt the tech list, which re-bound the disease screen on top of
the game's still-open modal.

So every devolve produced a confirmation nobody was told about, a false report
that it had failed, and a screen that had moved on. The player carried on
evolving with an unanswered modal behind them, and it surfaced whenever focus or
the overlay binder caught up — "occasionally", during purchasing.

Now:

- If the confirmation goes up, the mod says nothing about the outcome and rebuilds
  nothing. `ConfirmOverlayBinder` reads the dialog and owns the keyboard until it
  is answered, which is what it is for.
- Once the dialog closes, the real result is reported — devolved with the DNA
  refunded or spent, or "X is still evolved" if the answer was No.
- "The game refused it" is gone from the devolve path. It was never the game
  refusing; it was the player not having been asked yet.
- Items on the Purchased tab now say "Enter asks to devolve" and "devolving
  refunds 4 DNA", rather than implying Enter devolves on the spot.

### The same mistake in multiplayer evolving

`SelectTech` checks the result straight after `OnClickEvolve`, which is right in
single player — `OnClickEvolve` evolves inline. A multiplayer client does not:
`MultiplayerGame.EvolveTech` sends `RPCTryEvolveTech` to the host and returns, and
the tech flips when the host answers. The immediate check therefore reported "was
not evolved. The game refused it." for an evolution that was simply in flight. It
now waits for the host, up to ten seconds, and says so if the host never confirms.

## 1.14.0 — The mod stops shipping the game's own code

### What a player hit

Plague Inc updated on 22 October and replaced `Assembly-CSharp.dll`. Until now
that file was where the mod lived: ninety `AccessibilityMgr` calls were
IL-injected into it, and the release shipped the patched copy so installing the
mod meant overwriting the game's code with ours.

So the update took every hook with it — and reinstalling the mod "fixed" it by
putting the game's code back a month. That is the state the devolve bug comes
from: a September assembly running against October assets. The update's only new
types are `BugsinkSentryConfig`, `CrashMetadata`, `LegacyExportReader` and
`UnitySourceGeneratedAssemblyMonoScriptTypes_v1` — that last one is the table
Unity uses to bind serialised MonoBehaviour fields to script types, so an
assembly without it against assets that expect it is exactly how a screen comes
up with its fields unpopulated and refuses to redraw.

`CDiseaseScreen` itself is **unchanged** across the update — diffing it finds
only decompiler noise, and its serialised field layout is identical. Nothing
about devolving was redesigned. The mod was fighting its own stale copy of the
game.

### The fix

**The mod's footprint in the game's assembly is now one instruction.**
`PIEBootstrap.Initialize()` at the top of `Main.Awake()`, exactly as the
Scenario Creator has worked since 1.10.0. Everything else is Harmony at runtime.

- `GameHookPatches` replaces the other 89 injected calls — 33 methods across
  `CDiseaseScreen`, `CHUDScreen`, `CUIManager`, `CWorldScreen`, `CCountryScreen`,
  `CUpgradeSubScreen`, the ability and gem subscreens, `World`,
  `CInterfaceManager`, the tutorial overlay and the game-setup screens. Every one
  of them still exists in the updated game under the same name, which is why this
  conversion was possible at all. The log says `hooking 33 game methods (0 not
  found)`.
- **The release no longer contains `Assembly-CSharp.dll`.** It cannot be
  installed by copying over the game any more, and it can no longer put anybody's
  game back a month.
- The installer in `Patcher\` patches **the copy you actually have**, keeps the
  real vanilla file as `Assembly-CSharp.dll.pie-vanilla.bak`, and notices when a
  Steam update has replaced that file so the backup is refreshed rather than
  stale. It does the game and the Scenario Creator in one run:

      PieScPatcher --install "<Plague Inc folder>" --from "<release Managed dir>"

  Re-run it after any Plague Inc update. If Ndemic ever renames `Main.Awake`,
  that is the one thing that needs attention, and the installer says so plainly
  instead of failing silently.

### Audit

- **The startup warning was lying.** Every launch announced "The mod found 1
  mismatches with this game version. Some features may not work." The member it
  could not find was `CMainNewSubScreen.Forward`, which is right there — as a
  `protected override`. `GetMethod` throws `AmbiguousMatchException` when a member
  is both declared and inherited; the probe caught the exception and concluded the
  member was missing. It now enumerates per declaring type, which cannot be
  ambiguous. This was wrong in every released version, not just since the update.
- And the grammar: "found 1 mismatches" is now "found 1 mismatch", in both that
  warning and the spoken self-test summary.
- **"Patching exception in method null"** in both logs. A Harmony patch class
  that belongs to the other application — `SCModalPatches` in the game, the
  game's hooks in the Scenario Creator — returns an empty target list, and asking
  Harmony to patch nothing throws. The bootstrap now asks each class whether it
  has targets first and skips it with a line that says what it means: "no targets
  on this build — not applicable". Target lists are cached so asking twice costs
  nothing.
- Checked every name the mod looks up by reflection — 406 of them — against the
  updated assembly. Nothing the game provides has been renamed; the only
  unmatched names are the mod's own members and Harmony's API.
- Checked for more of the exact-signature `GetMethod(name, new[]{ ... })` trap
  that hid the localisation bug in 1.12.2. The three remaining uses are against
  Harmony's own API, which has no optional parameters, and the log confirms they
  resolve.

### Scenario Creator

- Scrollbars stop filling the log. NGUI builds one out of nested clickable
  widgets called Scrollbar, Foreground, Background and Thumb; each was reported as
  an unlabelled button on every rebuild of every screen, which buried the
  unlabelled buttons that actually need fixing.

## 1.13.0 — Shift for the other plague

### The opponent moved to its own keys

A versus match is too fast to sit through your figures and theirs on one press.
The other plague now answers to the three keys that shadow the ones it belongs
with:

- **Shift+F2** — their DNA, or resources.
- **Shift+F3** — their infected and dead, and in versus the genetic dominance
  split. In co-op, their side of the run.
- **Shift+F4** — their cure progress, and in co-op labs destroyed by each of you.

F2, F3 and F4 are back to reporting only your own side and are correspondingly
shorter. `AppendVersusStats`, which put "your infected against theirs" on F2 in
1.11.4, is gone too — Shift+F3 says the same thing in the same breath as the
dominance split, and saying it twice on the fast key was the problem.

Outside multiplayer the shifted keys say so rather than failing silently.

### The pause menu, actually fixed this time

1.12.2 resolved localisation tags in `AccessibilityUtils.CurateText` and the
confirmation dialogs came right — the log shows "Confirm Quitting. Are you sure
you wish to quit this multiplayer game?" where it used to read the tags. The
pause menu did not, and the log says why: there are **no** `CT Before` / `CT
After` lines for menu item announcements at all.

`CurateText` is only called from `AccessibilityCore.Output`. Focus
announcements — the ones that say what you just arrowed onto — call
`SpeechMgr.Speak` directly and never touch it. Curating tags in `CurateText`
covered dialogs, headers and popups, and missed every menu label in the game.

Tag resolution now sits at the head of `SpeechMgr.Speak`, which is the one call
every spoken string genuinely passes through. Already-resolved text costs a
single `IndexOf('_')` on the way past.

`GenericButtonBinder.Localise` is fixed separately so the stored label is right
and not just the spoken one. Its old guard skipped any string containing a
space, meaning to skip real sentences — but that also skipped a tag arriving with
trailing whitespace from its UILabel, which is how NGUI usually hands them over.
It now trims and tests against the shape of a tag.

## 1.12.2 — The computer opponent, and tags read as tags

### Why no opponent action was announced

The patches were installed — the log says `MpActionPatches: hooking 24
multiplayer RPCs` — and `OnMpAction` never fired once. The session log says why:

```
ActivateCurrent: invoking OnActivate on 'Practice against the computer'
VersusMPGame  script=MultiplayerGame,MPAIController
```

A practice game has no network. `MPAIController.AIUpdate` calls
`MultiplayerGame.AIEvolveTech(disease, technology)` directly; the `RPC*` methods
are what a *remote* player's client sends across the wire, so in a game against
the computer not one of them is ever called. Every hook was on the wrong side of
a connection that did not exist.

`AIEvolveTech` is now hooked on both `MultiplayerGame` and `CooperativeGame`. It
carries no `IPlayerInfo` — the computer is not a player — so the `Disease` it is
handed identifies the actor, and the announcement names the plague:
"PAX-13 evolved Cold Resistance 1."

The RPC hooks stay, and are still what covers a human opponent. The computer only
ever evolves — it uses no abilities and grabs no bubbles — so that one method is
the whole of its behaviour.

### Localisation tags were being read out as tags

Reported on the multiplayer pause menu — "IG_MP_Quit_Game", "FE_Continue" — and
it was not only that menu. The same session log shows the quit confirmation
reaching speech as:

```
CT After: Confirmation. MP Confirm Quit Title. MP Confirm Quit Body. Choices: No. Yes.
```

and the exit dialog leaking `IG_Confirm_Exit_Title` and `FE_Are_You_Sure`. Three
different code paths, so three different symptoms of one cause.

`CLocalisationManager.GetText` is declared
`GetText(string, ETextType = EAllText, GameObject = null)`. All three call sites
looked it up with `GetMethod("GetText", new[] { typeof(string) })`, which demands
an exact parameter match and therefore returned **null every time**. The lookup
has never worked in any released version; each site silently fell back to the raw
tag.

- All three now find the method by name and fill its optional arguments, through
  one cached `Loc.Resolve`.
- More importantly, resolution now also happens in `AccessibilityUtils.CurateText`,
  the single point every spoken string passes through. Any tag-shaped token —
  letters and digits joined by underscores — is resolved there, so a tag leaking
  from a path nobody has looked at yet is still read as English. Anything that
  does not resolve falls through to the existing underscore stripping and is at
  least read as words rather than spelled out.

That makes this a fix for every menu in the game at once, not for the two that
happened to be found.

## 1.12.1 — The full metric audit

Method: the set of "in-game metrics" is the set of values the game writes into a
`UILabel` on a gameplay screen. Extracting every `.text =` and `.SetText(` from the
43 in-game UI classes gave 165 assignments across 110 distinct label fields, each
traced back to the `Disease`, `LocalDisease`, `Country` or `World` member behind
it, then grepped against the mod. Seven were on screen and nowhere in speech.

**Ape populations.** Simian Flu is won when apes outnumber humans, so the ape
headcount is the score — and the mod only ever gave percentages of a total it
never stated. F3 now adds "12,400,000 apes: 9,100,000 wild, 3,000,000
intelligent, 300,000 dead", from `World.apeTotalPopulation` and the disease's
`GetCurrentTotalInfectedApes`/`GetCurrentTotalDeadApes`. The country panel gains
the same three per country, plus the country's ape population.

**Recovered people.** Cure mode's whole point. `GetCurrentTotalRecovered` now
reads on F3 in cure mode; per country it was already on screen in the row the mod
mislabelled (below).

**The country report.** `ciaText` and `ciaTextExtended` — climate, wealth,
politics, and the government actions a country has taken. Several paragraphs of
strategy that no key had ever reached. Both are now items on the country panel.

**Route totals.** The world screen's six counters — land borders, airports and
ports, open versus closed. A blind player could read each country one at a time;
this is the number a sighted player gets at a glance, and it is how you tell
whether closing borders is working. Added to F3.

**Multiplayer speed and pause requests.** The game clock is shared in
multiplayer: either player can ask to pause, resume or change speed, and
`CHUDScreen.SetButtonState` writes the request — and the resume countdown — into
a HUD banner with no announcement. `MpSpeedMessagePatch` now reads it, speaking
only on change, since `SetButtonState` runs on every tick.

**The calendar date.** F6 said "Day 214"; it now says "Day 214, 3-8-2020".
Scenarios and achievements are written in terms of the date.

**Outbreak reward level.** `tech.rewardLevel` is the star rating an Outbreak
mission puts on each upgrade. Now part of the upgrade panel announcement.

### One thing that was reported wrongly

`statsZombieValue` is reused per mode — zombies in Necroa, **recovered people** in
cure mode, crystallised terrain for Xenolith, and whatever a scenario names its
extra population. The mod labelled that row "Zombie" in every mode. It now takes
the label from `statsZombieText`, which is what the game relabels it with, so cure
mode reads "Recovered" and a scenario reads its own name for it.

### Checked and already covered

DNA and resources spent and unspent, infectivity, severity and lethality with
their evolved ceilings, air/sea/land transmission, cure percentage, stage, ETA,
research priority and leading researchers, vaccine stage and knowledge, authority
and its weekly change, non-compliance, mortality rate, global compliance,
countries with intel, daily and weekly infection and death rates, running
averages, genetic complexity, difficulty, start date and location, population,
healthy, infected, dead, zombies, crystallised terrain, per-country borders,
ports, airports, routes, neighbours, traits, lab capacity, daily research,
medical capacity, cure funding and rank, government actions, nuked and destroyed
states, public-order captions, special-plague sites, speed, day, news, the
opponent's DNA, spread, cure and genetic dominance, co-op labs destroyed, and
every end-game figure including the biohazard rating.

## 1.12.0 — The other player, and tutorial popups that read

### Multiplayer was half a game

`CHUDScreen.ShowPopup` has an early return that nobody reading single-player code
would notice:

```csharp
if (CGameManager.IsMultiplayerGame)
{
    MultiplayerEventsPopup.instance.SendPopupMessage(message);
    return;
}
```

Every popup the mod reads aloud in single player is, in multiplayer, diverted into
a silent side panel you have to look at. And the opponent's own actions never
produced a popup in the first place — a sighted player reads those off the map,
the tech hexes and the evolution history. Between the two, the entire second half
of a versus game was inaudible.

**Three hotkeys now report both sides.**

- **F2** adds the other plague's DNA — in co-op, the ally's resources.
- **F3** adds their infected and dead, and in versus the **genetic dominance**
  split: the share of all infected people that belongs to each plague, which is
  the bar the versus HUD scores you on.
- **F4** adds their cure progress, and in co-op how many cure labs each of you
  has destroyed (`CoopDisease.coopLabsDestroyed`).

Each line names them: "Opponent, PAX-12, 1,204,000 infected…". Co-op says "ally",
versus says "opponent".

**A correctness fix underneath all three.** `GetPlayerDisease` took
`World.instance.diseases[0]`, which is whichever plague registered first — as
often the opponent's as yours. In multiplayer F2, F3 and F4 could report the
opponent's numbers as though they were the player's. It now asks the game who the
local player is.

### Every opponent action, as it happens

New `MpActionPatches` hooks thirteen RPCs on `MultiplayerGame` and
`CooperativeGame` — the only place both players' actions pass through, and they
carry the `IPlayerInfo` that says whose action it was:

evolve, devolve, gem/ability use, gem moves, unscheduled flights, nuke launches
and strikes, immune shock, benign mimic, infect boost, lethal boost, bubble
grabs, and starting-country picks.

The other player's actions are **spoken as they happen** and logged to the MP
buffer; your own are buffered only, since the screen you triggered them from has
already confirmed them. `Disease.EvolveTech` was already patched, but `MPDisease`
and `CoopDisease` **override** it, so that patch has never once fired in
multiplayer — the tech buffer was empty for the whole mode.

`MultiplayerEventsPopup.SendPopupMessage` is now hooked on **both** overloads and
actually speaks, where before it only buffered. The text extraction behind it was
also broken: `PopupMessage.title` and `.message` are `ParameterisedString`, not
strings, so reading them as strings fell through to `ToString()` and buffered the
type name. They now resolve through `CLocalisationManager.GetParameterisedText`
with the message's own disease and country arrays, the way the game does it.

### Control+Space: look at their map

Sighted players **do** get to see the world from the opponent's side.
`CWorldScreenMP` carries a three-way switch — your plague, theirs, or both — on
the world screen and the minimap, bound in game to `INPUT_MINIMAP_SWITCH`.
Nothing announced it and nothing exposed it.

**Control+Space** now cycles it and says which view you landed on. It drives the
game's own private `ToggleCountryListRight` rather than setting the state field,
so the minimap, the sprites and the country lists all follow exactly as they do
for a mouse click, and the mod rebuilds the screen you are on afterwards.

To make the switch mean something, every country now reports the split:
"You 12 percent here, opponent 40 percent." A country's own `infectedPercent` in
multiplayer is the two plagues added together, which tells a versus player nothing
about who is winning it.

Control+Space stays bound to Read MP Status inside the multiplayer lobby — screen
contexts sit above the global one, so the lobby wins there and the map switch wins
in game.

### Tutorial popups read now

The tester heard nothing but "Tutorial Popup Overlay". `PIETutorialSystem` fills
the popup in the order **message, then button title, then show the overlay**, and
the mod read it on `SetMessage` — so it announced the *previous* popup's button
label, and then the overlay's `SetActive` handed the popup to the generic screen
binder, which interrupted the announcement to say the humanised type name and
nothing else.

- The screen router now leaves `TutorialPopupOverlay` alone; it has a dedicated
  reader that has the title, the message and the button label.
- That reader waits one frame, by which time every field is set.
- The text goes into the notification buffer, so it can be re-read.

**And they dismiss themselves.** Every other popup in the game closes once read —
`OnPopupMessage` dismisses after 2.5 seconds. Tutorial popups sat open until the
player pressed Enter, which is inconsistent and, because the popup blocks input
while it is up, easy to get stuck behind. The delay scales with the length of the
message (5 to 25 seconds), then the mod clicks OK exactly as a sighted player
would. Enter still dismisses early.

Popups with **no** OK button are left alone: the game closes those on its own
timeout, or when the player does the thing being taught. Clicking would fire an
empty delegate list and achieve nothing.

## 1.11.5 — Scenarios that pick your country, and the stats audit

**A scenario that fixes the starting country was a dead end.** `Nipah Virus`,
`Santa's Little Helper`, any scenario with a `scenNexus`, and every Outbreak
mission set `SetupParameters.fixedStartCountry`. The mod treated that as a
*screen-wide* block:

```csharp
if (fixedStartCountry)
    return Gate.No("this scenario fixes where the plague starts");
```

`ScreenGate` is consulted for every country, so every country came back
"unavailable" and `CommitCountry` refused all of them. You could read the list
and hear the refusal, but nothing on the screen would advance the game.

It is not a screen-wide condition. It rules out all countries **but one**, and
that one is the whole point: `CCountrySelect.SetActive` has already put the
start bubble on it and is waiting for the bubble to be popped.

- The fixed country is choosable. Enter on it runs the same commit chain as
  any other country, which is what pops the bubble.
- Every other country reads as "unavailable, this scenario starts the plague
  in Saudi Arabia", so the reason is on the country rather than the screen.
- The fixed country is **focused** when the screen opens, so Enter works
  immediately. It has to be focused after `SetActiveScreen`, because
  `AccessibleScreen.OnEnter` clears the focus.
- The header names it: "This scenario starts the plague in Saudi Arabia, which
  is already chosen and focused. Press Enter on it to begin."
- Multiplayer picks its fixed country inside `SetActive`, which runs *after*
  `AccessibilityMgr.OnScreenSetActive` has bound us, so the binder rebuilds a
  frame later and re-announces the header once the country has a name.
- The Double Strain cheat's second patient zero is exempt, matching the
  condition `CCountrySelect.OnCountryClick` uses.

### The audit

Walking every number the game draws against everything the mod says found four
that were on screen and nowhere in speech.

- **The world status line.** `CGameManager.GetWorldDefconText()` is the caption
  across the top of the world screen — "PAX-12 has been spotted", "Plague
  threatens the world", "Humanity close to extinction". It is the game's own
  read on how the run is going. **F3 now leads with it.**
- **Cure ETA, priority and who is doing the research.** The world screen shows
  all three beside the flask; F4 said only "Cure 42 percent complete". It now
  adds `CureDaysRemaining` ("86 days left at the current rate"), the research
  priority band from `cureResearchAllocationAverage` (none, low, medium, high),
  and the three countries from `GetTopCureContributors()`.
- **A country's public-order caption.** `CGameManager.GetDefconText` produces
  "Widespread disorder", "Close to anarchy", "Total anarchy", "No longer
  exists". The country screen read it, but the world-map list and the country
  select list did not. Both do now.
- **Special-plague sites, per country.** A Z Com base, a destroyed Z Com base,
  a Templar command post, an ape colony, a Gen-Sys lab, a vampire lair, where
  your vampire currently is, and how far a country has been crystallised — all
  of it was icons on the map and nothing else. Each country now reports what is
  standing in it.
- **Cure mode intel.** A country you have not investigated shows "???" for
  everything; the mod read the numbers behind that as though they were known.
  Countries now say "No intelligence on this country yet", and once you do have
  intel they add non-compliance and mortality rate, the two figures cure mode
  puts on the panel that no other mode has.

Checked and already covered, for the record: DNA and spend, infectivity,
severity and lethality with their ceilings, transmission rates, cure research
points and daily rate, weekly infection and death rates, genetic complexity,
population, healthy, infected, dead, zombies, borders, ports, airports, routes,
neighbours, country traits, lab capacity and daily research, medical capacity,
nuked and destroyed states, game speed, day, and the news feed.

## 1.11.4 — F2 reads the meters your mode actually scores you on

DNA is not the only number a run depends on. Cure mode will end the moment
Authority reaches zero, a Speed Run is graded on the day count and nothing else,
and each special plague has its own resource the wiki tells players to watch.
F2 said "500 DNA" in all of them.

**The mode was never being detected.** `GetDlcModeName` read `diseaseType` with
`GetField`. It is an abstract property backed by the disease's data object, not
a field, so the lookup returned `null` and every switch on it fell to the
default branch. That silently disabled the Simian Flu, Necroa, Fake News and
Cure cases of F3, and the Neurax and Cure branches of F4 — the code was there,
it just never ran. It now reads the property.

**F2 now appends what the current mode makes you responsible for.**

- **Cure mode** — announced as *resources*, not DNA, which is what the mode
  spends. Then Authority as a percentage with its weekly trend ("up 2 a week",
  "steady"), Non-Compliance, and the vaccine: its stage, how far along it is,
  and the research rate while development or manufacturing is running. Cure
  mode is detected from `CGameManager.IsCureGame`, not the disease type, so
  Frozen Virus and the cure tutorial count as cure mode too — `disease.isCure`
  is only ever set for `EDiseaseType.CURE` and would have missed both.
- **Speed Run** — the day count, the biohazard rating that day count currently
  earns, and how many days remain before it drops a biohazard. There is no
  clock in Speed Run; the score is `turnNumber` measured against per-disease
  thresholds. Rather than copy those thresholds into the mod and let them go
  stale, the rating comes from the game's own `GetSpeedrunScore`, and the days
  remaining are found by binary-searching that same function.
- **Necroa Virus** — the share of the world that is zombies, zombie combat
  strength, and Z Com: how many bases are standing and how many you have
  destroyed. F3 already gives the zombie head count, so F2 does not repeat it.
- **Simian Flu** — ape colonies out of the maximum you can hold, labs active
  and destroyed, and how many apes are alive.
- **Shadow Plague** — vampire health first, because losing your last vampire
  ends the run, then lairs, then the Templar command posts standing and
  destroyed.
- **Xenolith** — how much of the planet is transformed, and where humanity's
  countermeasure has got to: investigating, researching, or rolling out
  disruptors, with its percentage.
- **Versus multiplayer** — your infected against your rival's, which is what
  genetic dominance comes down to. This one asks the game which disease is
  actually yours rather than assuming the first in the list.

**F4 was fixed to match.** In cure mode it read `vaccineStage` as a field and
said "Vaccine stage: unknown"; it now gives the stage and the progress. For
Xenolith it reported a cure percentage that does not exist — Xenolith has no
cure — and now reports the research bar the game actually draws.

Z Com forts and Templar command posts are the same per-country object in the
game's code, so one walk of the country list serves both.

## 1.11.3 — "Play Plague Inc" opens Plague Inc

The Scenario Creator's own code has the wrong filename:

```csharp
public void OpenMainGame()
{
    string arguments = "OpenScreen-CMainMenuScreen:CMainCustomSubScreen";
    process.StartInfo.FileName = "PlagueIncSC.exe";   // relaunches the creator
    process.Start();
}
```

The arguments say plainly what was meant — open the main game on its custom
scenarios screen — but the executable named is the creator itself, so choosing
it left you with a second creator window.

- The menu entry no longer calls `TabManager.OpenMainGame()`. It launches
  `PlagueIncEvolved.exe`, found one level up from the creator, with the
  arguments the game's own code intended.
- If Plague Inc is **already running** it says so and switches nothing, rather
  than starting a second copy.
- If the executable cannot be found it says that too, instead of the silent
  `catch` the original had.

The scenario creator stays open either way, which is the point of the entry.

## 1.11.2 — The last of the audit: dropdowns, lost buttons, and names

Your log confirmed the previous rounds working — loading opened a scenario,
"6 more options here now" as settings revealed their panels, the F10 menu with
16 entries, and "went to Starting Stats" landing in the Disease editor, whose
34 fields all read properly. What remained were the gaps the audit named.

- **Dropdowns are usable.** `UIPopupList` was the one widget kind still never
  collected — it drives `OperatorDropdown` in the event and expression editors.
  Rather than drive NGUI's popup, which only exists while it is open and is
  hover-based, the value is cycled directly: `items` holds the options and
  setting `value` fires the same change the popup would. Left and Right move
  through it, and Space lists the options.
- **Buttons the screen names in a field are no longer dropped.** The load
  screen's Cancel was skipped as unlabelled — it is
  `BaseScenarioScreen.m_cancelButton`, an **array**, and only single-component
  fields were being scanned. Arrays are now scanned too, and any widget with a
  field name survives even when the hierarchy gives it no label.
- **Field names fill in where the hierarchy cannot.** A text field's subtree
  holds its value, not its name, which is why the start day and start year both
  read "January" — they sit beside the month button. When a label turns out to
  be a value word, or simply the field's own contents, the name the screen uses
  in code is used instead.
- **Duplicate labels are separated.** Three controls reading "January" is as
  unhelpful as none of them being named; where two or more items share a label,
  the field name distinguishes them.
- **The tech tree's add and delete are in the F10 menu**, under "This screen",
  and only while a tech screen is open. They normally live in right-click
  context menus, which a windowless mod cannot offer; `TabManager` exposes both
  and each checks the current screen itself, so calling them here is safe.

That closes every item from the 1.11.0 audit except the two label stragglers,
which these field-name rules are aimed squarely at — "Setting" and "Standard"
should now take their names from `colourToggle`, `bubbleToggle` and the
difficulty toggles.

## 1.11.1 — The editors are in the F10 menu

The sidebar is the Scenario Creator's navigation — Disease, World, Government
Actions, Events — and the router skips it as chrome so it cannot shadow the
screen you opened. Correct for the router, but it meant that once you were past
the scenario screen there was no way into any editor at all. Same shape of
mistake as Save, so it gets the same remedy.

- **F10 now opens with a "Go to" group**, listing the editors, then a "File"
  group with save, load and the rest.
- The destinations are read from the **live sidebar**, not hardcoded. Only the
  sections `CSideBar` currently has active are listed, so the menu matches the
  labs you enabled when you created the scenario, and the Government Actions
  entries follow `SetGovernmentSections`, which varies them by the disease
  types your scenario uses.
- Each entry clicks the sidebar's own button, so the game takes exactly the
  route it would for a mouse user, and the router then binds whatever screen
  that opened.

A section with one button reads as just its name — "Disease" — and one with
several is qualified, as in "Government actions: Necroa". If no scenario is
open yet, there are no active sections and the menu is the File group alone.

## 1.11.0 — Dialogs exist now, which is why the F10 menu looked dead

### The bug

The F10 commands were activating. They were raising a dialog you could neither
hear nor answer.

`TabManager.BackToStartMenu`, `NewScenario` and `CloseApplication` do not act
directly — every one of them asks first:

```csharp
public void BackToStartMenu()
{
    ConfirmationModal.Instance.ForceShow("UI_Confirm_Title",
        "UI_Confirm_Close_No_Save", CloseScenarioCallback);
}
```

And `ModalMessageBox` — the base for every dialog in the Scenario Creator —
shows itself with `gameObject.SetActive(state)` and a panel alpha. It **never
goes through CUIManager**, so not one of the seven CUIManager hooks fired, the
router never learned a dialog had appeared, and it then rebound the screen
*underneath* the invisible dialog. Save worked precisely because it is the one
command that asks nothing.

- `ModalMessageBox.EnableModal(bool)` is now hooked. It is the single show and
  hide point and no subclass overrides it, so one patch covers all seven kinds:
  Confirmation, Error, Message, Status, Rejection, Comment and AppendOverwrite.
- A dialog takes priority over everything, including our own F10 menu, and the
  router remembers it because `CurrentSurface` has nowhere else to find one.
- **Dialogs read their question.** `ModalMessageBox` exposes `Title` and
  `Content` as public properties; a Yes/No whose question you cannot hear would
  be no better than silence. Opening one now announces the title, the message
  and the available choices, with the buttons listed underneath.

### Audit of what else can hide

Everything below was checked in the decompiled Scenario Creator:

- **Dialogs bypassing CUIManager** — 7 types. *Fixed above.*
- **Panels revealed by a setting** — `UIToggledObjectStates.SetObjectState` and
  `ToggleSelector.selectionCallback` on the scenario screen (start country,
  victory condition, difficulty, disease lock, custom win data), and on the news
  overlay (news text, priority, popup title, text, icon). *Handled in 1.10.9 by
  re-walking after a change.*
- **Widget kinds the binder still does not collect**, in likely order of
  importance: `UIPopupList` (a dropdown, used by `OperatorDropdown` in the
  expression editor), `UISlider` (only the status modal's progress bar),
  `UIProgressBar` and `UIScrollBar` (presentational), `UITable` and `UIGrid`
  (16 screens, but they are layout containers whose children are already
  walked). The dropdown is the only real gap, and it is confined to the event
  and expression editors.
- **Sidebar sections** — `diseaseSection`, `worldSection`, `governmentSection`,
  `eventsSection` are switched on by which labs you enabled. The sidebar is
  chrome, so it is skipped as an active surface; its sections are reachable
  only once it has a binder of its own. This is the largest remaining gap and
  is the editor's main navigation.
- **Tab menus** — `TabMenu`/`RegisterTabMenu` dropdowns in the taskbar, plus the
  tech screen's context add and delete menus. The F10 menu replaces the taskbar
  ones; the tech context menus are not reachable yet.

## 1.10.9 — Settings that reveal more settings now reveal them

Answering "is that button hiding more customisation": yes, a lot of it, and the
mod was the reason you could not see it.

Several of the scenario screen's switches do not merely record a value — they
turn whole panels of further controls on, through `UIToggledObjectStates` and
`ToggleSelector.selectionCallback`:

```csharp
countryToggleManager.SetObjectState(startCountryItems, flag);     // start country
victoryToggleManager.SetObjectState(victoryConditionItems, flag); // victory condition
difficultyToggleManager.SetObjectState(difficultyObjects, b);     // difficulty
colourObjects.SetActive(b);  bubbleObjects.SetActive(b);          // colours, bubbles
```

Those panels are **inactive** until you flip the setting, and the binder skips
inactive objects and only re-walked on a screen change. So the controls behind
"Customise Start Country", "Customise Victory Condition", "Lock Difficulty",
"Enable custom colours" and the bubble icons existed but were never listed.

- **The screen is re-walked after any toggle or radio change**, once the game
  has applied it, and the difference is announced — "5 more options here now",
  or "3 options hidden". Your place in the list is kept.
- That is what unlocks forcing the starting country, custom victory conditions,
  difficulty locking, the nexus population fields, colours and bubble icons —
  all without a screen-specific binder.

On the button itself: it is a `ToggleSelector`, an on/off pair with a
`selectionCallback`. "Standard" is the value it is currently showing, and the
name beside it is further away in the hierarchy than the label heuristic
reaches — the same limitation that leaves one group reading "Setting".

## 1.10.8 — Loading works, F10 survives a save, and Load is in the menu

- **Loading failed because of a rule I introduced in 1.10.4.** "Toggles win"
  was right for the New Scenario labs, whose behaviour hangs off
  `UIToggle.onChange` — but the save and load lists are `ScenarioButton`s whose
  behaviour is a **Unity `OnClick()` message**, with the toggle there only for
  highlighting. Setting the toggle never called `OnClick`, so
  `OnScenarioItemClicked` never ran, `m_filename` stayed empty, and
  `OnLoadScenarioClicked` silently did nothing:

  ```csharp
  if (!string.IsNullOrEmpty(m_filename)) { /* load */ }   // never entered
  ```

  The binder now asks which one is actually wired: a toggle with `onChange`
  entries is treated as a toggle; otherwise, if anything on the object has
  `onClick` handlers or declares an `OnClick`/`OnPress` message, it is clicked.
- **F10 stopped working after a save because a text field kept focus.**
  `AccessibilityHost` deliberately swallows every watched key while an NGUI
  input is selected, so typing reaches the game — but a field left selected when
  its screen goes away swallows them permanently. The router now clears
  `UIInput.selection` as the screen changes.
- **Load scenario is in the F10 menu**, next to Save. It is not a `TabManager`
  command — only `CTitleScreen` raises `Load_Overlay` — so the menu opens the
  overlay directly, which also makes loading reachable from inside the editor
  rather than only from the title screen.

## 1.10.7 — Text fields, so a scenario can actually be named

The save screen bound cleanly and offered exactly two things:

    SCScreenRouter items [Save scenario]: [0]'Save' role=Button
                                          [1]'Untitled Scenario' role=Toggle

`SaveScenarioScreen.m_filenameInput` is a **UIInput**, and the generic binder
only ever collected buttons and toggles — so the field you type the name into
did not exist as far as the mod was concerned. You could save, but only ever as
"Untitled Scenario".

- **Text fields are now collected and editable.** A `UIInput` is exposed as an
  edit field whose value is read back, and activating it hands typing to the
  game's own input the way the main game's name screen does. This unblocks the
  scenario name and description, the e-mail fields, and the numeric fields
  scattered through the editor.
- **A text field takes its name from its surroundings**, not from its own
  subtree — the subtree holds the current value, which would have made every
  field read as its own contents.
- **Raw localisation tags are resolved.** `UI_Meta_Upload_Icon` was being read
  aloud verbatim, 22 times in one session. Labels that look like tags now go
  through `CLocalisationManager`, and fall back to a humanised form of the tag
  if it has no translation.
- Field names beginning `m_` are tidied, so `m_filenameInput` reads as
  "Filename input" rather than "M filename input".

Still outstanding, and visible in the same log: one radio group on the scenario
screen has no describing label anywhere near it and still reads as "Setting".

## 1.10.6 — Saving is reachable, and a setting is one control again

- **Save was unreachable, and that was my doing.** The router skips the taskbar
  and sidebar so they cannot shadow the screen you actually opened — but the
  Scenario Creator's File menu lives in the taskbar. `TabManager.SaveScenario()`
  sits behind hover-driven tab dropdowns, so skipping the chrome meant there was
  no way to save at all. **F10 now opens a Scenario creator menu** from
  anywhere: Save scenario, New scenario, Back to the start menu, Play Plague
  Inc, Quit. It calls `TabManager` directly rather than driving the dropdowns,
  which also sidesteps NGUI's hover model — something a windowless mod has no
  good way to operate. Closing the menu hands the screen back to the router, so
  whatever the command opened is what you land on.
- **A setting is one control again.** NGUI radio buttons are a separate
  `UIToggle` per option sharing a non-zero `group`, which is why every setting
  arrived as two items reading "On" and "Off". Members of a group are now
  presented as a **single item**: the label is the setting, the value is
  whichever option is currently chosen, and Enter moves to the next one. Space
  lists the available options. On the scenario screen that turns sixteen
  stray items into eight real settings.
- Widgets are gathered in reading order before anything is emitted, which is
  what makes grouping possible; the old walk consumed them off a stack one at a
  time and could not see a group as a whole.

Both are in the shared generic binder and the shared input layer, so the main
game gets the radio-group merge too.

## 1.10.5 — Unlabelled tick boxes now say what they control

The scenario screen's item list, from your log:

    [4]'On' [5]'Off' [12]'Yes' [13]'No' [14]'Yes' [15]'No' [16]'Yes' [17]'No'
    [18]'On' [19]'Off' [20]'On' [21]'Off' [22]'On' [23]'Off' [26]'On' [27]'Off'

Sixteen controls whose labels name their **value** and never the setting. The
name of each setting is a sibling label in the NGUI hierarchy, which a sighted
player reads next to the switch and a screen reader user never hears at all.

- **Value-only labels are now qualified from their surroundings.** When a
  widget's own label is one of on, off, yes, no, enable, disable, true, false,
  none, auto or default, the binder walks up to four levels of ancestor looking
  for the nearest describing label and puts it in front — so a bare "On" reads
  as "Custom difficulty, On". The pair of a radio group both pick up the same
  prefix, which is what you want from them.
- **Prose is no longer used as a name.** Item 6 on that screen was an entire
  paragraph explaining custom diseases, read out in full every time you arrowed
  past it. Anything over 60 characters is now cut at its first sentence for the
  label, with the whole text kept as the description — so Space still reads it,
  and moving through the screen no longer does.
- **Labels are found in reading order.** The search walked children off a stack,
  which reverses them, so a widget with several labels could take the last one
  rather than the first. It now descends in order and prefers a name-length
  label over prose wherever both exist.

All three are in the shared generic binder, so the main game's generically bound
screens get them too.

## 1.10.4 — Scenario creator: the Labs are tick boxes, not buttons

Your log showed ten activations of Disease Lab, World Lab, Events Lab and
Government Actions Lab, each one followed by nothing at all — only Cancel did
anything. The cause is in `CNewScenarioOverlay`:

```csharp
public UIToggle diseaseToggle;   // ...worldToggle, governmentToggle, eventsToggle
EventDelegate.Add(diseaseToggle.onChange, ToggleDiseaseEditor);
```

They are **UIToggles whose behaviour hangs off `onChange`**. NGUI puts a
`UIButton` on the same object for the visual press state, and that button's
`onClick` list is empty — so the generic binder found the button, listed it,
clicked it, and achieved nothing. Ten times.

- **The generic binder now understands toggles.** Where a widget has a
  `UIToggle`, it is exposed as a toggle, activating sets `value` (which is what
  fires `onChange`), and its state is read back as ticked or not ticked. A
  co-located `UIButton` no longer shadows it. NGUI toggles are everywhere in
  both applications, so this was a gap for the main game too.
- **The New Scenario overlay has a proper binder now.** The Labs are not
  navigation — they choose which editors your new scenario will include, and
  `CreateScenario()` reads their values when you commit. They read as "Disease
  lab, included / not included", and each carries the description the game
  already stores in its `LabEditorHelper` and shows sighted players on hover,
  localised through `CLocalisationManager`. The screen explains up front that
  an unticked lab just means defaults.

Both of those came out of the item list the router started logging in 1.10.3 —
without it, "I can't access the labs" would have been a hunt.

## 1.10.3 — Scenario creator: the sidebar was stealing the screen

Everything in this entry came out of one exploration log.

- **The sidebar was hijacking every screen.** The router skips the always-on
  chrome so it does not shadow what you actually opened — but the class is
  `CSideBar`, with a capital B, and the filter said `CSidebar`. So the sidebar
  matched nothing, was treated as the newest visible overlay, and was bound
  instead of the real screen. Both names are now matched case-insensitively.
- **Screens announced themselves three times.** The settle pass rebound the
  screen rather than refreshing it, and recursed twice — every screen change
  produced `bound … `, `bound …, settled`, `bound …, settled, settled`, each
  one re-announcing. `GenericButtonBinder.Refresh` was an empty method, which
  is why a rebind was the only way to pick up late widgets. It now re-walks the
  widgets in place and keeps your position, so the settle pass is silent and
  happens once. That fixes the same noise in the main game.
- **Buttons read as field names.** The title screen offered "Create Scenario
  Button", because the generic binder labelled buttons found through fields by
  the field name. It now prefers the button's visible text and falls back to
  the field name only when there is none.
- **Friendly names for the real classes.** `CNewScenarioOverlay` was reading as
  "New Overlay" off its GameObject name; the overlays, modals and chrome the
  Scenario Creator actually uses are now named properly.
- **The router logs its item list** after every bind and settle, the way
  `NewGameBinder` does. The terms screen looked healthy in the last log while
  its first row read "Don't show this again." — with the list written down,
  what a screen is really offering is a fact rather than an inference.

## 1.10.2 — Scenario creator: keys actually reach the screen

Two faults, both visible in the first `PIE-access-SC.log`.

- **Navigation did nothing because the key pump had no core.**
  `AccessibilityHost.Update()` starts with
  `AccessibilityCore core = AccessibilityMgr.Core; if (core == null) return;`.
  The Scenario Creator boots through `SCBootstrap`, not
  `AccessibilityMgr.Initialize()`, so that static was never set and the host
  returned on every frame — speech worked, because the router calls the core
  directly, but nothing that arrives by keyboard ever got dispatched. The SC
  now registers its core with `AccessibilityMgr.AdoptCore`, so the host and the
  rest of the shared infrastructure see it. (The giveaway in the log was the
  binder self-test firing on a hotkey while arrows did nothing: that path is a
  bare static call and needs no core.)
- **`Harmony.PatchAll(Type)` does not exist**, so the CUIManager hooks were
  never applied — the log said so plainly:
  `Harmony.PatchAll(Type) not available; screen announcements will not work.`
  Patching a single class goes through `CreateClassProcessor(Type).Patch()`.
  Only the startup sweep added in 1.10.1 was binding anything at all; screen
  *changes* now work too, and the log reports how many methods were patched.
- **Main-game housekeeping is disabled in the Scenario Creator.** With a core
  adopted but no registered binders, `PollRebindIfStale` would have judged the
  screen unhealthy every second and called `ForceRebindActiveScreen`, which
  rescans every MonoBehaviour in the scene. The SC has its own router, so both
  now return immediately there.

## 1.10.1 — Scenario creator: the terms screen, and a startup sweep

- **Terms and conditions binder.** The first thing the Scenario Creator shows,
  and the generic pass would have served it badly: the terms *text* is not a
  field on `CTermsScreen`, it lives in UILabels under whichever of two
  GameObjects is active, and the generic binder only collects buttons. The
  text is now walked out of the hierarchy and read as ordinary rows, so Up and
  Down move through it.
- **It has two modes**, and they need different things said. `AcceptTermsObject`
  active means first run: there is a tick box, and `acceptButton.isEnabled` is
  driven from it. `ReadTermsObject` means you have already accepted and are
  only re-reading. The binder announces which situation you are in and offers
  the right buttons for it.
- **Accept is gated deliberately.** The game disables the Accept button until
  the box is ticked, but firing `onClick` through NGUI would sail straight past
  `isEnabled` — and `OnAcceptClicked` only records acceptance when the box is
  ticked, so an ungated click would dismiss the terms and bring them back on
  every launch. Choosing Accept without ticking now explains that instead of
  doing it.
- **Startup sweep.** `CTermsScreen.Initialise()` raises itself with
  `ShowOverlay`, and Awake order between objects is not guaranteed, so that
  first overlay can appear before the Harmony patches are in place — leaving
  the screen silent with no change event ever arriving. The router now sweeps
  for whatever is already on screen at startup, and again shortly after,
  instead of only reacting to changes.
- The sweeps do not disturb a screen you are already reading, and the
  settle pass now refreshes a purpose-built binder silently rather than
  re-announcing it.

## 1.10.0 — Scenario creator: bootstrap, screen routing, and an install tool

First working increment of accessibility for the **Scenario Creator**. It is a
separate Unity application (`ScenarioCreator/PlagueIncSC.exe`) with its own
1.76 MB `Assembly-CSharp`, so nothing the mod does inside PlagueIncEvolved.exe
could ever reach it — it needed its own way in.

What the reconnaissance found, and why this was tractable: the Scenario Creator
is built on the **same foundations as the main game** — NGUI, `CUIManager`,
`CActionManager`, `CLocalisationManager`, `CGameScreen`. The mod's speech,
input, menu and NGUI-walking layers are already game agnostic, so the whole
thing is reused rather than rewritten. Only the screen routing differs: the SC
drives its UI through `CGameScreen.Enter`/`Exit` from `CUIManager`, not the
main game's `CScreen.SetActive`.

- **`PlagueIncAccess.ScenarioCreator.SCBootstrap`** — the SC entry point. Sets
  up the log (`PIE-access-SC.log`, kept separate so the two processes cannot
  overwrite each other), the NVDA/Tolk/SAPI backend chain, the input host and
  Harmony. `GameStatePoller` and `HudInfoHotkeys` are deliberately not attached:
  they poll a running plague, which does not exist here.
- **`SCScreenRouter` + `SCUIManagerPatches`** — Harmony postfixes on
  `CUIManager.SetActiveScreen`, `SetInitialScreen`, `ShowOverlay`, `HideOverlay`
  and `CloseOverlay`. On any change the router re-reads `CUIManager` rather than
  trusting the arguments (those methods take either a name or an instance),
  picks the newest visible overlay over the base screen, ignores the always-on
  Taskbar and Sidebar, and binds the screen with the existing
  `GenericButtonBinder`. Every one of the roughly 27 SC screens and overlays is
  therefore navigable from the start, with friendly titles for the known ones.
  Binding is deferred a frame and then re-confirmed, because `CGameScreen.Enter`
  fills the screen from a coroutine that yields `WaitForEndOfFrame` — the same
  trap that made the scenario lists come up empty in 1.9.74.
- **`PIE-SC-Patcher`** — a small Mono.Cecil tool that injects exactly **one**
  instruction, a call to `SCBootstrap.Initialize()` at the top of `Main.Awake()`,
  and copies the mod payload alongside. It keeps a vanilla backup and always
  re-patches from it, so running it twice cannot stack injections and a Steam
  update is picked up cleanly. `--uninstall` restores the original assembly.
  Verified on a sandbox copy of the Scenario Creator: the injection decompiles
  to `SCBootstrap.Initialize();` as the first statement, a second run still
  leaves exactly one call, and uninstall restores `Assembly-CSharp.dll`
  byte-for-byte identical to the untouched game file.

Two shared-code fixes this needed, both of which also matter for the main game:

- `PIALog.Init` takes a file name, so the two processes log separately.
- `CActionMgrGuard.Restore` matched the main game's four-argument
  `AddListener`. The Scenario Creator's overload takes three, and restoring
  would have thrown; it now matches whatever the build declares.

Not yet done: purpose-built binders per SC screen. The generic pass makes every
screen reachable and reports what it found, which is the groundwork those need.

## 1.9.76 — The New Game screen was sharing your Enter key with the game

Found by comparing the mod's own guard lines across screens in the 22:02 log:

    detached 853 listener(s) for [INPUT_ACCEPT, INPUT_GOBACK, INPUT_CONTINUE, INPUT_EXIT]   x15
    detached 851 listener(s) for [INPUT_ACCEPT, INPUT_GOBACK, INPUT_CONTINUE, INPUT_EXIT]   x2

Every setup screen — disease, difficulty, name, the confirm overlay — detaches
the game's own action listeners while the mod owns it. `CMainNewSubScreen` is
bound seven times in that log and detaches **nothing**. It was the only
mod-owned screen leaving the game's `INPUT_ACCEPT` / `INPUT_CONTINUE` handlers
live, so a single Enter was delivered twice: once to the mod's focused row, and
once to the game, which clicks whichever start button its own focus sits on —
`buttonStart`, which calls `Forward()` and begins a Classic run. That matches
what the log shows: games starting out of the New Game screen with **no**
`ActivateCurrent` line at all, seconds after an arrow key, and landing in
`CGSDiseaseSubScreen` with a full disease list.

- `NewGameBinder` now installs the same `CActionMgrGuard` every other screen
  binder uses, and restores the listeners on unbind.
- The binder logs its item list (`NewGameBinder items: [0]'Game mode' …`) on
  every rebuild, so which row sits at which index — and whether it has a focus
  handler — is a fact in the log rather than an inference.
- A Harmony probe records every `CMainNewSubScreen.SetGameType` and `Forward`
  call with the game type and the managed call stack (`PROBE Forward() …
  calledFrom: <- …`). If anything still starts a game on that screen, the log
  now names the caller outright.

Nothing about the tutorial path itself changed from 1.9.75; this removes the
input collision that was starting a normal run before the tutorial row could
ever be activated.

## 1.9.75 — The tutorial really loads now, and proves it

Correcting 1.9.74. I said the tutorial was starting and merely felt like a
casual run. Cross-referencing the Plague Inc wiki against the log shows that
was wrong.

The wiki: the tutorial is Bacteria, you are "first asked to name your disease",
and then you are "asked to select China as your starting country". The game
agrees — `IGame.CreateGame` on `GameType.Tutorial` sets `lockDiseaseType`,
`lockAllGenes` and `lockDifficulty`, and `CGSScreen.SetActive` drops every
sub-screen whose `CheckScreenLocked()` returns true. Those three return true
only for a tutorial, and `CGSNameSubScreen` has no such override. So a tutorial
that took hold goes **straight to the name screen**.

The log went somewhere else entirely:

    OnScreenSetActive CGSScreen active=True
    OnScreenSetActive CGSDiseaseSubScreen active=True
    CT Before: Disease type. 12 diseases. 6 are locked.
    CT Before: Fungus, selected.

Twelve diseases offered means `lockDiseaseType` was false, which means
`CreateGame` never ran its Tutorial branch. It was an ordinary new game.

- **The outcome check now reads the setup parameters, not the game type.**
  `CGameManager.gameType` can say Tutorial while the game underneath was built
  as a normal run — which is exactly the case that used to slip through. The
  mod now checks `game.SetupParameters.lockDiseaseType` together with
  `defaultDiseaseType == TUTORIAL`, the same facts `CGSScreen` gates on.
- **The tutorial is forwarded explicitly.** `SetGameType(Tutorial)` was only
  ever expected to forward as a side effect, and it does not always: its
  Tutorial case returns early on the Cure the World screen, and a game already
  created under another type leaves the setup screens unlocked. The mod now
  calls `Forward()` itself whenever the game is not really a tutorial yet.
- **The spoken outcome matches the wiki.** On success: name your disease and
  continue, then it plays Bacteria on Casual and asks you to start in China,
  with the disease, gene and difficulty steps skipped. On failure it says a
  normal setup opened instead, naming the mode.
- The log now carries `StartTutorial:` and `Tutorial outcome:` lines with the
  game type, whether a game exists, and whether the tutorial really loaded, so
  this is answerable from the log alone next time.


## 1.9.74 — Out-of-DNA says so, the scenario lists actually load, tutorial verified

- **"Not enough DNA."** Evolving something you cannot afford used to come back as
  the generic "was not evolved, the game refused it" — the game only plays a
  quiet fail sound, so the mod had no idea why. The evolve cost is now compared
  against your DNA before firing (and again if the game refuses anyway), and
  that case says exactly "Not enough DNA." Other refusals keep the old wording.
- **Both scenario screens were being read before the game had filled them.**
  `CMainOfficialSubScreen.SetActive` and `CMainCustomSubScreen.SetActive` call
  the mod's hook on their **first line**, before `base.SetActive` turns the
  widgets on and before `CreateButtons` / the Steam workshop query run. The
  binders cached that empty screen once and never looked again — which is why
  Official Scenarios claimed nothing was unlocked and Custom Scenarios showed
  no filter tabs, no paging buttons and no scenario slider at all. Both now
  re-read until the screen is actually populated (next frame, then a few short
  delays), restoring your place in the list each time, and only announce once
  they have seen real content. On Custom Scenarios, changing filter tab, paging
  and Refresh restart that watch, so a list fetched from Steam seconds later
  still reaches you.
- **The Official Scenarios header no longer guesses.** It reports what is on
  the screen — "12 scenarios, 8 unlocked" — and says "No scenarios on this
  screen" when it genuinely found none, instead of asserting nothing is
  unlocked. Locked scenarios read as ", locked" on the slider, and Enter on one
  now says what unlocks it rather than "Starting…": the game's
  `RunScenarioStartup` returns silently for a locked scenario, so the old
  message was never true.
- **The tutorial.** It can be started, and it does start — but it is a guided
  Classic game: `CreateGame` for `GameType.Tutorial` sets difficulty "casual"
  with `lockDiseaseType`, `lockAllGenes`, `lockDifficulty` and `lockAllCheats`,
  then routes through the ordinary setup screens. That is why it felt like a
  normal casual run, and the mod said nothing either way. It now verifies what
  the game actually entered and reports it: the tutorial started (naming the
  locks and the Casual difficulty), or which mode began instead, or that
  nothing started. One real hole is closed too — `SetGameType(Tutorial)`
  forwards into the tutorial itself, but its Tutorial case returns early on the
  Cure the World variant of the screen, so the mod now forwards explicitly
  there instead of leaving the player on a screen where nothing happened.


## 1.9.73 — Three false reports fixed, and the scenario pickers become sliders

Three of these were the same class of bug: the mod asked the game a question
using a name or a shape the game does not have, silently caught the failure,
and then narrated the failure as if it were the game's answer.

- **"X did not start the plague" on every single run.** `OurNexus()` read
  `Disease.nexus` off the *runtime* type. `SPDisease`, `MPDisease` and
  `CoopDisease` each override `nexus` with a **setter only**, so the most
  derived declaration carries no getter and `GetValue` throws
  "Property Get method was not found". The catch swallowed it and returned
  null, so the post-selection check concluded the plague never started — every
  time, in every mode. Reads now walk up to the declaration that actually has
  a getter (`ReflCache.ReadableProp` / `ReadMember`), and the same fix covers
  `secondNexus`. The check also runs once the screen transition has settled
  rather than the instant the commit chain returns, so a slow hand-off cannot
  bring the false alarm back.
- **"X was not evolved. The game refused it." after a successful evolution.**
  The disease screen confirmed evolutions by looking for a method called
  `IsEvolved`. There is no such method: the game's is `Disease.IsTechEvolved`,
  overloaded on `Technology` and on the lowercase tech id. The lookup always
  missed, so "evolved" was always false and every purchase was announced as a
  refusal — while the DNA had in fact been spent and the tech evolved. It now
  calls the real method, preferring the `Technology` overload and falling back
  to the id.
- **Purchased showed the same rows as Available, on every category.** The tech
  list is built by `WindowlessDiseaseScreen`, which keeps its own
  available/evolved flag; the binder's Tab toggle only ever changed *its own*
  copy and never told the model, so both tabs rendered the Available list.
  The tab state is now pushed into the model on every build. Purchased is
  therefore reachable for the first time, so Enter there now devolves instead
  of evolving, and devolving reports its outcome and DNA change and refreshes
  the list, the way evolving already did.

Not a bug, a rework:

- **The scenario screens now use a slider, like the game-mode picker.** Both
  Official Scenarios and Custom Scenarios expose a single "Scenario" slider:
  Left and Right change the scenario, Enter acts on it, Space reads the
  details, and arrowing onto the screen focuses the slider. On Official
  Scenarios this replaces screen-wide Left/Right cycling with a slider that
  owns its arrows, and the scenario's description follows a slide a frame
  later once the game's panel has caught up. On Custom Scenarios the workshop
  table's rows become the slider's values ("name, 3 of 12"), with Enter
  selecting the row; the filter tabs, search, paging and per-scenario buttons
  are unchanged.

## 1.9.9 — Windowless architecture, phase 1: the Country Scanner

The start of the pivot to RimWorld Access's architecture. The rule, in one
line: **build the model from the game's DATA, never from the game's UI.**

Why: decompiling rimworld_access.dll (302 types — 85 State, 73 Patch, 41
Helper, 21 `Windowless*State`) showed a mod that never reads the game's widgets.
PIE's 43 binders do the opposite — they reflect into live NGUI, read
`UILabel.text`, hunt buttons by name. That makes the game's UI our model, so we
inherit its every failure: stale labels, phantom dialogs, focus races, screens
stealing focus. Reviewing our own history, most past bugs were exactly that.

Note we do NOT hide the game's UI — RimWorld can, because it draws in immediate
mode; Plague Inc's NGUI is retained-mode. We simply stop *listening* to it.

New: `Windowless/WindowlessScreen.cs` (the base contract) and
`Windowless/WindowlessCountryScanner.cs` (the first screen that owns its model).

- The country list is now built by the scanner from `World.instance.countries`,
  not assembled from reflection with an inline filter.
- **Left/Right now cycle nine categories** instead of three: All · Infected ·
  Uninfected · Wiped out · Borders closed · Ports closed · Airports closed ·
  Open sea or air links · Largest population. Each announces its size
  ("Infected. 42 countries."). No wrap, silent at the edges.
- Rows carry a reason: "Brazil, 42% infected", "Chad, 18,000,000 people".
- **Space now reads transmission routes** — land, sea and air link counts plus
  land neighbours. Plague Inc's real spatial model is that route graph, and a
  blind player previously had no way to know where the plague could spread.
  This is the analogue of RimWorld announcing roads as you move.
- The cursor is preserved across rebuilds **by identity, not index**, so a list
  that changes length underneath you can't silently move your selection.
- Ctrl+Tab and first-letter navigation are untouched, and work inside the
  selected category.

## 1.9.5 — Active abilities: reliable targeting + you always know what's armed

Only the ACTIVE abilities (the HUD bar fired with 1-5) changed. The evolved
disease abilities in the tech tree are untouched.

Both reported problems traced to the same root cause: the mod fired the
ability and *assumed* it worked. Decompiling CHUDAbilitySubScreen.ActionAbility
shows three ways it silently does nothing — too little DNA (plays a quiet
"aafail" and returns), the same ability re-pressed (which TOGGLES IT OFF), and
game-over. Any of those left you navigating countries with nothing armed, and
Enter then just opened a country panel with no explanation.

Ported the RimWorld Access targeting-mode pattern: never trust mod-side state,
re-read the game's own, and keep the pending action audible.

- Arming is now VERIFIED, not assumed. After firing we re-read the game's
  `currentAbility`, so armed / toggled-off / failed are three distinct spoken
  outcomes instead of one ambiguous silence.
- Affordability is checked BEFORE firing: "Cannot use Nuke Strike. It needs 12
  DNA and you have 7" instead of a silent failure.
- Abilities are named properly everywhere. The old code read a label that does
  not exist on AbilityButton, so everything announced as a bare "Ability"; the
  real localised title is now resolved from ActiveAbility.title.
- While an ability is armed every country reads as "Deploy Nuke Strike on
  Brazil", so the pending action is impossible to lose track of.
- Enter says which of its two jobs it did — "Nuke Strike deployed on Brazil",
  or, when the game rejects that target, "not deployed… try another country".
- Shift+A answers "what am I aiming?"; Backspace cancels and names what it
  dropped.
- Fixed a double announcement: the StartAbility hook fired mid-arm and spoke a
  generic line before the correct one.

## 1.9.1 — Back to reliable, verified against your 1.7.1

Root cause of 1.9.0's unusable state, proven from the session log: the game
activates FOUR chat-overlay objects during boot; 1.9.0's new overlay stack
preserved them and three invisible chat panels stole every keypress — you
heard "Main menu, 8 options" but your arrows were walking "Main Chat Btn,
Scroll Up Btn…". The overlay-stack routing is REMOVED. Screens bind the way
they did in 1.7.1 (last bind wins), which is self-healing against this game's
noisy screen system — that is exactly why 1.7.1 felt reliable.

Verified against a decompile of the real 1.7.1 release: no classes, screens,
or keybindings were lost anywhere in 1.8/1.9; the only differences from 1.7.1
are the deliberate ones listed below. Boot of this build shows none of the
1.9.0 failure signatures and a clean self-test.

Kept from 1.8/1.9 (each verified as a genuine improvement over 1.7.1):
- Multiplayer Ready Up (1.7.1 provably had NO ready control — matches never
  started), the state-aware lobby, T / Ctrl+Space lobby status, countdown
  announcements, mode slider, Slash chat.
- The lean menu reading (item + value only; Shift+Up for the verbose form)
  with the 1.8.2 dialog-text fix.
- The boot self-test (61 binders verified against your game every launch).
- F11 help never dead-airs; unknown screens say they're not covered yet
  (and no longer misfire on engine noise during loading).
- Repeat-suppression for event chatter, with a tight 3-second cap so nothing
  can hold speech hostage.

## 1.9.0 — The Hearthstone Access parity wave, on the RIGHT pipeline this time

### First, an honest confession about 1.8.x

The 1.8.0 through 1.8.2 zips were built with the wrong, long-dead build
pipeline. They layered a second mod loader over your working install and mixed
old code with new — which is why 1.8 felt broken in ways that went beyond any
single bug. **That entire failure mode is gone**: the dead pipeline now refuses
to run, and 1.9.0 is built, hook-injected, and verified on the real one.

**Installing 1.9.0 — one extra step this time.** If you installed any 1.8.x
zip, first DELETE these from your Plague Inc folder (they came from the bad
zips): `winhttp.dll`, `doorstop_config.ini`, `pia-version`, and the whole
`BepInEx` folder. Then copy this patch in as usual. If you never installed
1.8.x, install normally.

### The five Hearthstone Access systems, ported

- **Overlays finally behave like overlays.** Confirm dialogs, the MP chat, and
  MP event popups now stack ON TOP of the current screen instead of replacing
  it. Close them and the screen underneath resumes exactly where your cursor
  was, announcing itself — no more dead keyboards after a popup, no more
  hunting for the world map after saying No to something. (This is the
  architecture HSA has always used; it retires PIE's oldest bug family.)
- **The mod now tests itself.** About 25 seconds after launch it verifies all
  61 binders and every declared game field against the installed game version,
  silently when all is well, out loud when something is wrong ("The mod found
  N mismatches with this game version"). Results always land in
  PIE-access.log. A game update will never again silently break a feature the
  way the lobby ready button broke multiplayer.
- **Event chatter is paced and de-duplicated.** Background announcements
  (news, bubbles, MP events) now flow one at a time at reading speed instead
  of flooding your screen reader; exact repeats within a few seconds are
  dropped and near-repeats compress to "Again." Menu navigation is never
  delayed — anything you do interrupts the chatter instantly.
- **F11 never dead-airs.** Help is now state-aware: with a message up it says
  "Press Enter to dismiss it"; while nothing is loaded it says so, instead of
  saying nothing.
- **Unknown screens say so.** A screen the mod doesn't cover announces "This
  screen is not fully accessible yet — press Backspace or Escape to leave it,
  and please report it" (once per session), instead of leaving you to wonder
  whether the mod died. Every occurrence is logged.

Verified on this build before release: clean boot, zero errors in the log,
self-test green — 61 binders, 36 game members, all present.

## 1.8.2 — CRITICAL regression fix: dialog text was unreachable

**If you are on 1.8.0 or 1.8.1, update now.** Those builds shipped a
navigation rule that skipped "empty" informational rows — but it wrongly
matched any text item whose content lives in its label. The worst casualty:
**every confirm dialog's question text became unreachable**, so all Yes/No
popups sounded identical ("Yes… No" with no question). The same rule also hid
end-of-game summaries, credits lines, and several notice messages.

Fixed: only live-status rows that are *currently blank* (like the lobby's
"Timer" row when no countdown is running) are skipped. Any text carried in an
item's label — dialog questions, summaries, notices — is always reachable
with the arrows, exactly as before 1.8.0. The rest of the 1.8 lean-speech
format (no "button, 14 of 22" chatter; Shift+Up for the verbose readback) is
unchanged, and matches how Hearthstone Access reads its menus: the item, its
value, nothing else — with the full text always one arrow press away.

## 1.8.1 — MP flow: slider mode select, Ctrl+Space lobby briefing, one less screen

Shaped by the mod author's redesign of the multiplayer flow.

- **Game mode is a slider.** On the Multiplayer screen, Left and Right arrows
  cycle Quick match ⇄ Coop ⇄ How to play — each step speaks the mode and then
  the game's own description of it. Press Enter right on the slider to hit
  Play. (Play and Back still exist below it if you prefer arrowing down.)
  Left/Right work immediately on arriving at the screen.
- **Ctrl+Space in the lobby = the full briefing** — everything the lobby shows
  on screen in one utterance: current phase, seconds left on the auto-start
  countdown, your opponent's name and what they're doing, the difficulty
  setting, and the game's own status line. T still works as an alias.
- **One less screen in the multiplayer flow.** The game has an invisible
  container screen between the main menu and mode select; the mod used to
  announce it as a phantom "Multiplayer Lobby" screen that could also steal
  focus. It's now silent — main menu → Multiplayer → mode slider → lobby.

## 1.8.0 — The lobby actually starts matches now, and menus stop rambling

Driven by a fresh dnSpy decompile of the entire multiplayer subsystem
(tools/MP_AUDIT_v1.8.md) after testers reported MP still didn't work.

### Multiplayer

- **THE fix: you can Ready Up.** The lobby's ready control
  (`p1StatusToggle` — the game wires it straight to `hasMeReadied`) was never
  bound by the mod, so a blind player could not ready up and friend and co-op
  matches could never start. "Ready up" is now the FIRST item in the lobby:
  Enter toggles it, you hear "Ready. Waiting for your opponent." — and if the
  plague editor is open (the game disables readying there) the mod tells you
  to finish editing first.
- **The mystery "timer" demystified.** That dead "Timer" item was the lobby's
  auto-start countdown: 60 seconds to edit your plague in public lobbies, 10
  seconds once both players are ready. It's no longer a list item. Press
  **T** in the lobby to hear the phase, seconds remaining, and your opponent's
  state; the mod also announces the countdown by itself at 30, 10, and 5
  seconds and calls out every phase change live — "Opponent found",
  "Both players ready. Match starting soon.", "Match starting now."
- **The lobby list is state-aware.** Only the controls that are live in the
  CURRENT lobby phase are listed (search, invite, cancel, quit…), instead of
  the old 20-item wall mixing every phase's buttons with six status labels.
  The list reshapes itself as the lobby moves through its phases and keeps
  your cursor on the item you were on.
- **Chat is on Slash.** Press **/** in a match to open chat, type, Enter to
  send, Escape to close. F10 still works as an alias. (Typing a slash inside
  the chat box is safe — the text guard eats it before the hotkey sees it.)
- **Mode select speaks the modes.** On the multiplayer mode screen, choosing
  Quick match / Coop reads the game's own live title and description of that
  mode ("who kills the world first" etc.); Space re-reads it any time. Play
  sits directly after the modes — pick, Down, Enter.

### Every menu in the game — verbosity overhaul

Arrow navigation now speaks the LEAN form: the item, its value if it has one,
and nothing else. "Quick match, button, 14 of 22" is now just "Quick match".

- **Role words dropped** for plain buttons and text ("button", "item",
  "text"). Kept where the interaction differs: edit boxes, sliders, toggles,
  tabs.
- **Section names speak once**, when you cross into a section — "Actions:
  Quick match" — instead of being separate dead list items you had to arrow
  through. Headers no longer take an arrow press; Tab still jumps sections.
- **Empty status rows are skipped.** Items like "Timer" or "Searching" that
  currently have nothing to say no longer occupy a cursor stop; they come
  back when they have content.
- **Shift+Up is the verbose readback** when you want everything: full label,
  value, role word, and true "X of N" position counted over real items only.
- Space is unchanged: full details for the focused item on demand.

## 1.7.0 — Multiplayer, for real this time

Driven by a full audit of every screen in the game against the mod (three
parallel reviews of the game's decompiled UI). Single-player came out at full
coverage; multiplayer had five real gaps, all fixed:

- **In-match chat works.** Press **F10** to open the chat, type your message,
  Enter sends it, Escape closes. Every incoming message — your opponent's or
  the system's — is read aloud as it arrives and logged to the MP notification
  buffer so you can re-read history with the bracket keys. Chat was previously
  completely silent in both directions.
- **You finally hear whether you WON.** The end-of-match popup now speaks the
  actual result — Victory, Defeat, Draw, or opponent disconnected — with the
  full summary and details readable as items. It used to say only
  "Multiplayer Result".
- **The MP world map view toggle is accessible.** In versus and co-op the game
  can show the country list for YOUR disease, the OPPONENT's, or BOTH — but
  the switch was a sighted-only button. A new "Map view" item at the top of
  the country list announces the current view, and Enter cycles it.
- **Country panels show the per-player split.** In multiplayer, a country's
  infected and dead numbers now break down into yours versus the opponent's,
  and fog-of-war countries say what little you know instead of reading nothing.
- **The lobby tells you what your opponent is doing.** A new "Opponent status"
  line reports searching / editing their plague / ready / waiting for a friend.

## Known issues

- Rare: the mod can stop responding after rapid typeahead followed by Tab
  (under investigation — enable pia-debug.txt and send the log if you hit it).
- DLC gem abilities (Necroa / Vampire / Simian) are not yet listable or
  firable from the keyboard.
- The Scenario Creator is a separate program the mod does not run inside;
  its launch button warns about this.

### 2026-06-25 — v1.6.2

- Key combos in spoken text now read naturally — "Ctrl plus Tab" instead of
  "Ctrlplus Tab".
- Fixed the world-map help dropping a line: it used "Shift+<" / "Shift+>", whose
  angle brackets were being eaten as formatting tags. It now says "Shift plus
  Comma jumps to the oldest, Shift plus Period jumps to the newest".
- The world map no longer repeats "Country list ready, 58 countries" on every
  internal refresh — it only announces when the country count actually changes
  (a playtest logged it 104 times in one game).
- Auto-collect (Ctrl+F1) no longer double-announces DNA: the existing "Plus N
  DNA" gain announcement covers it.

### 2026-06-25 — v1.6.1

- New: Ctrl+F1 toggles auto-collect of DNA / bonus bubbles. When on, bubbles
  are popped automatically as they spawn and your DNA total is announced as it
  comes in — so you no longer have to keep tapping F1 (one playtest pressed it
  over 400 times in a single game). F1 still pops manually any time. Auto-collect
  never touches the start-location bubble, so country selection is unaffected.

### 2026-06-25 — v1.6.0

- Credits screen now reads its full content. Previously, entering Credits only
  announced the Back button; now every line — the title, the studio note, and
  each role and name — is a navigable item, with Back at the end. Arrow up and
  down to read the whole roll.

### 2026-06-25 — v1.5.9

- Fixed the new resolution-confirm reader (added in 1.5.8) not actually taking
  effect: a leftover generic registration was overriding it, so the dialog
  still read its buttons as "A" and "B". The dedicated reader now wins.

### 2026-06-25 — v1.5.8

- Options settings now read their name AND current value — e.g. "Interface,
  Normal" or "Pause in background, On" — instead of an internal key like
  "Options_General_Interface". Affects every settings row (General, Video,
  Audio, Controls).
- New reader for the resolution-confirmation dialog: it announces "Keep this
  resolution setting?", the revert countdown, and the Keep Changes / Revert
  buttons by name (previously unlabeled "A" / "B").

### 2026-06-25 — v1.5.7

- New diagnostic: tap the Control key on any screen to write that screen's full
  layout to PIE-access.log. It's used to audit which menus the mod reads
  correctly. It's a tap — holding Control as part of Ctrl+Tab and similar
  combos does nothing.
- Added the groundwork for localization so the mod can speak game text in the
  player's language. Coverage will expand in later versions.

### 2026-06-24 — v1.5.3 to v1.5.6

- Braille output fixed: speech now also routes to a connected braille display.
- The end-of-game screen now reads the authoritative result — whether you won
  or lost, and the committed difficulty — from the game state rather than
  guessing from on-screen labels.
- The disease screen's Available / Purchased filter no longer resets when you
  switch tabs (Transmissions / Symptoms / Abilities).
- F3 during gameplay now reads total infected and total dead.
- Menu navigation feels snappier — removed an ~80 ms dead-air delay on moves.
- Diagnostic logging is always written to PIE-access.log in the game folder,
  and slow Shift / modifier key combinations are timed and logged to help
  track down the "Shift lags for a few seconds" reports.

### 2026-06-13 — v1.5.2

- Real fix for the upgrade/devolve pileup: the disease screen now hides the
  leftover tech tiles the game keeps from previous runs, so the Available and
  Purchased lists only ever show the current game's techs.
- Diagnostic logging is now reliable in release builds — the pia-debug.txt
  marker is detected next to the mod files, not only in the working folder.

### 2026-06-12 — v1.5.1

- The disease screen now reads evolved techs from the live game disease, so
  the Upgrade and Devolve lists no longer show purchases left over from a
  previous run.
- Backspace now exits the pathogen-select and gene screens (previous setup
  step, or back to the main menu from the first screen) instead of saying
  "No back here".
- The paused-game prompt now says "Press Escape to resume" (Alt+F1 could
  glitch the world map).
- Corrected the locked-disease message: unlocking requires Normal difficulty
  or higher, not Casual.

### 2026-06-12 — v1.5.0

- New: Shift+G during gameplay opens the gem abilities list (Necroa /
  Vampire / Simian DLC). Enter starts targeting, then arrow to a country and
  press Enter to deploy. Backspace returns to the world.
- The country filter (All / Infected / Uninfected) now survives returns from
  the disease screen and popups instead of resetting to All.
- The patch is now staged as a versioned PIE-AccessV folder with the
  changelog inside (no more readme or version sentinel files).

### 2026-06-12 — v1.4.1

- The country list now always rebuilds when you return to it — no more stale
  infection numbers.
- Returning to the world announces when the game is paused, with an Alt+F1
  reminder, so a frozen simulation is no longer silent.
- Debug logging can be enabled in release builds by placing a pia-debug.txt
  file in the game folder.

### 2026-06-11 — v1.4.0

- Fixed active abilities firing and instantly cancelling (double dispatch
  with the game's own ability keys). Keys 1-5 are now the single firing path.
- Ability keys 1-5 now work from the world map focus as well as the HUD.
- The multiplayer matchmaking and loading screen now reads its status
  instead of staying silent.

### 2026-06-11 — v1.3.1

- Added JAWS and System Access support — the full 64-bit Tolk driver set now
  ships with the patch. NVDA remains the preferred backend.
- Removed the mod's boot announcements. Loading screens now read their own
  on-screen text, at boot and when loading saves.

### 2026-06-11 — v1.3.0

- The Options screen is now two-level: Up/Down picks a category (Gameplay,
  Audio, Video, Controls, Accessibility), Enter opens ONLY that category's
  settings, Backspace returns to the category list.
- Added the About, Report a Problem, and Speed Run screens, plus the
  multiplayer end-of-match overlay (win/lose was previously silent).

### 2026-06-09 — v1.2.0

- Fixed menus reading the previous screen's options before the new menu
  ("stacked menus") — outgoing speech is now flushed on every transition.
- The disease shop's Purchased view (Tab) now lists evolved techs; Enter on
  one opens the game's devolve Yes/No confirmation.
- The disease screen announces your real DNA on entry instead of the
  placeholder 999.
- Disease lookups now use the game's own player-disease source, fixing costs
  and evolved detection in multiplayer and Cure mode.

### 2026-06-09 — v1.1.0

- Options sliders, selectors, and dropdowns are now genuinely adjustable
  with Left/Right arrows (volume, sensitivity, resolution, anti-aliasing,
  windowed mode, and the rest). They previously did nothing.
- Fixed the world map and disease screen needing an Escape press after
  Ctrl+Tab before arrow keys worked.
- The Help menu has a dedicated binder (Start tutorial / How to play).
- The Scenario Creator launch button is labeled with a warning that it opens
  a separate, not-yet-accessible program.

