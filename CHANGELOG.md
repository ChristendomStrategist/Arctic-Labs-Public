# Changelog

## 2.0.0 — windowless rewrite

The mod now keeps its own model of each screen instead of echoing whatever label the game
happened to highlight. That is what makes the rest of this list possible: a model can be counted,
searched, described item by item, and asked about things the cursor is not sitting on.

### Fixed — the mod did not run

- **Entry point.** The mod overrode `OnApplicationStart`, which MelonLoader removed after 0.5.
  Against the 0.7 runtime the README asks for, it was never called — so Tolk was never
  initialised and every announcement in the mod threw. Now `OnInitializeMelon`.
- **One bad patch killed all of them.** Forty-odd `[HarmonyPatch]` attributes were applied by a
  single `PatchAll`; the first target the game had renamed threw, MelonLoader unregistered the
  mod, and everything else was lost. Patches are installed one at a time now, so a renamed method
  costs one feature. The count is reported at startup and spoken: "37 of 41 features active".
- **Tolk failures were invisible.** `DllImport` resolved the library on first use, so a missing
  or wrong-bitness DLL surfaced as an exception from whichever announcement ran first. Tolk is
  loaded explicitly at startup, and a failure names the folders searched and calls out a
  32/64-bit mismatch by name. If there is no speech at all the mod stays inert rather than
  swallowing keys.

### Fixed — the game became unplayable

- **A stuck pause flag disabled the answer buttons.** Four Harmony prefixes blocked the game's
  answer, ladder, legend and lifeline buttons whenever a static `IsPaused` was set. It was
  cleared in exactly one place, and choosing "leave game" changes scene without running it — so
  the flag stuck on and the player could not lock in an answer for the rest of the session, with
  nothing said about why. Those prefixes are gone; the mod no longer suppresses any game method.
- **Reflection ran outside try/catch inside postfixes.** A renamed field in five places threw a
  `NullReferenceException` out of the patch and into `MainMenu.MoveInMenu` and the options
  menus — breaking navigation for sighted players too. All game access goes through a helper that
  cannot throw.

### Added — things a sighted player could see and a blind player could not

- **The prize ladder.** Never read at all before. Now a screen you can walk with the arrow keys,
  with the rung in play marked, plus a one-line summary on `L`.
- **Which lifelines are left.** The old mod read a lifeline's name whether it was available or
  spent, so selecting a used one gave the same announcement followed by nothing happening.
- **What the fifty-fifty removed.** Focusing a removed answer used to produce complete silence —
  indistinguishable from a crashed mod — and the silent index was recorded as "already
  announced", so moving away and back stayed silent. The removal is now announced as it happens,
  with the remaining answers, and can be replayed.
- **Locking in an answer**, and **whether it was right**. A correct answer previously produced no
  announcement whatsoever; the player inferred it from the music.
- **Walking away and winning.** Only the defeat path had a handler, so the game could end without
  the player ever being told what they left with.
- **The countdown.** Timed mode was unplayable: nothing read the clock and the player was timed
  out mid-thought. Called out at thirty, twenty, fifteen, ten and each of the last five seconds.
- **The audience vote, automatically**, once the bars finish. Pressing the key too early used to
  say "no results visible", with no way to tell a failed lifeline from an unfinished animation.
- **List positions.** "3 of 8" appeared nowhere in the mod before.
- **The in-game controls legend**, which was patched only to block it while paused.
- **A key list in the game** (F6), a repeat key (F2), an announcement history (comma and period),
  a speech toggle (F3), and a screen dump for bug reports (F7). None of these existed.

### Fixed — screens that went silent

Every one of these was the same bug: a static "last announced index" that was never reset, so
re-entering a screen at the index you left it on announced nothing.

- Returning to the main menu from a submenu.
- Re-opening the shop — which also had no entry announcement at all.
- Re-opening Options, and moving between Options pages: all three pages shared **one** index
  field, so moving from row 1 of Audio to row 1 of Video was silent.
- Entering an Options page announced the page but never the row in focus.
- Re-entering character selection.
- A question the pack had already served once.
- The first answer after a question change, when the highlight was restored to the same index.

### Fixed — speech

- **Everything interrupted everything.** Every utterance was sent with interrupt set, so a screen
  banner was reliably cut off mid-word by the first item's announcement a few milliseconds later.
  Announcements made in the same frame are now assembled and spoken as one.
- **Mixed languages in one build.** The online status feature spoke German — "Rang", "Eliminiert",
  "Verbleibend", "Online Status Fehler" — while every other screen spoke English. All mod
  phrasing now goes through one table, in English or German, following the game.
- **Raw enum identifiers were spoken**, so the player heard "FIFTY_FIFTY" and "RESOLUTION" spelled
  out letter by letter by their screen reader.
- **Rich-text markup was read aloud**; a highlighted answer could be announced with its colour
  tags. And the old sanitiser trimmed everything before the first letter or digit, silently
  eating the currency symbol off answers like "€500".
- **Volume was announced assuming a 0–100 slider.** A normalised slider read every volume in the
  game as "0 percent". The range is read from the slider now.
- **"Won: 16,000"** was ambiguous in a way that costs money — walking away and answering wrongly
  pay differently. `W` now names the situation it is describing.

### Fixed — hotkeys

- **Alt+M fired two handlers** that cut each other off, because one checked for the modifier and
  the other did not.
- **Six of the eight keys lived inside `UIController.Update`**, so they did nothing on the main
  menu, in the shop, or during a load. All keys are read from the mod's own frame pump.
- **A key pressed in the wrong place said nothing**, which is indistinguishable from a broken mod.
  Every key answers now, with the information or with why there is none.
- `U` was undocumented.

### Changed — internals

- Six Harmony postfixes on `UIController.Update`, each doing uncached per-frame reflection in an
  undefined order, replaced by one edge-triggered watcher.
- `MelonLogger.Error` was called every frame for normal game states — a removed answer under the
  cursor, the gap between questions — which made the log useless for diagnosis. Logging is
  de-duplicated by message.
- Empty `catch {}` blocks that could hide a wholly broken feature with no evidence anywhere.
- The mod no longer references the game's assembly at compile time; every game type is resolved
  by name at runtime.
- **Two decompiled game structs that were shipped in the repo have been deleted.** They were also
  an active bug: the type lookup could return the mod's copy and then throw on every field read,
  silencing the Audio and Video option menus entirely.
- Everything moved into a namespace; the mod used to put types like `PauseState` and `ShopAccess`
  in the global namespace, where they could collide with the game's own.
- The build no longer hard-codes one machine's Steam path. `wwm.stubcheck.csproj` type-checks the
  whole mod without the game installed.

### Fixed in review

A pass over the rewrite before release, in order of what would have bitten hardest:

- **Six screen hooks could have fired at once.** Names like `StartStep` are what a shared
  step-machine base class would declare, and six screens register a hook on that name. If none of
  them overrode it, all six patches would have landed on the one base method and entering any
  screen would have opened all six. Every patch body now checks which type it was actually called
  for, and an ambiguous overload is refused rather than guessed at.
- **A fifty-fifty would have been announced on nearly every question.** Answers fade in one at a
  time, so mid-animation some slots are above the alpha threshold and some are not — read
  naively, that is indistinguishable from two answers being removed, and the phantom letters stuck
  to the board for the rest of the question. A changed board is now only believed once it has held
  still, and an answer that reappears is withdrawn. The check also moved out of the model build,
  so a refresh cannot re-announce it.
- **A destroyed Unity object read as alive.** Unity overloads `==` so a destroyed object compares
  equal to null while the reference is not, and every screen holds its game object as `object` —
  a plain reference check. Screens would never have closed themselves.
- **Three screens always opened on their first row**, because the game index was translated to a
  list position before the list existed.
- **Options pages stacked instead of replacing**, so after switching pages twice the keys went to
  the page that was no longer showing.
- **The walk-away figure is now withheld when the ladder order cannot be recovered**, rather than
  naming the rung above and overstating what the player has banked.
- Walking the prize ladder moved the answer highlight underneath it; the shop announced itself
  twice on entry; a lobby count that arrived pre-formatted would have latched on zero and gone
  silent; and the speech queue is now locked, since a network callback can reach it off the main
  thread.

### Verified against the real game

The rewrite was written without the game installed, from names the previous version used. With
the game available, every type, field and method the mod touches was checked against
`Assembly-CSharp`. All 18 game types and 41 hooks resolve. What was wrong:

- **Lifeline availability never worked.** `Lifeline.mUsed` is an `Image` — the game draws a cross
  over a spent lifeline — not a boolean. Read as a flag, the test never matched and every
  lifeline reported as available forever. It now reads the image's visibility.
- **Both correct-answer hooks were guesses, and both were wrong.** The real names are
  `StartVictorySingleResult` and `StartFinalVictoryResult`; none of the five spellings tried
  existed, so a correct answer would still have been announced by nothing.
- **Walking away is its own step**, `WalkAwayStep`, not a result on `StageResultStep` — which is
  why looking for it there found nothing.
- **The countdown fields were all wrong.** The real ones are `mAnswerTimerText` and
  `mClockDigital`; timed mode would have reported "no timer running" forever.
- **The shop balance field does not exist.** The currency is "neurons" and the balance lives on
  `MenuPlayerInfo.mNeurons`, reached through the menu's `mPlayerInfo` — not `mMoneyTxt` on the
  shop, which is what the previous mod looked for too. That hotkey has never worked.
- **A pack has no price of its own**; the screen has one shared `mPriceInfo` panel, so the price
  belongs to the highlighted row only.
- **`OnlineGameplay` has no `OnEnable`, and `MainMenu`/`MenuShop` have no `OnEnable` either** —
  those hook registrations were dead and have been removed.
- **The three gameplay indices are properties, not fields.** `mPyramidIndex`,
  `mCurrentAnswerHighlighted` and `mCurrentLifelineHighlighted` are auto-properties, so a
  field-only reflection helper would have returned the fallback for all three and the question
  cursor would never have synced. The property fallback added during review already covered this.

What the assembly made possible that was previously listed as out of reach:

- **The friend's answer.** `LifelineStep.CallAFriendAnswer` fires with `mCallAFriendValue` holding
  the answer and `mSurLevel` the confidence, so the lifeline now reports "Anna says B, Zeus, and
  is fairly sure" instead of nothing.
- **The fifty-fifty is now anchored on `LifelineStep.StartFiftyFifty`** rather than inferred from
  the board alone, so a fade can no longer be mistaken for a removal.
- **Your own elimination and the end of an online match**, from `mLost`, `mWon` and
  `mGameFinished`.
- **The candidate carousel is a real list** — `mAllPlayers` and `mCurrentPlayer` — so it announces
  "3 of 12" instead of a lone name.
- **Guaranteed levels are confirmed absent from the game's data**, not merely unverified: a
  `StepContainer` holds an amount and some images and nothing else. The mod's refusal to name
  safe levels is now a documented fact rather than caution.

Building against the real assemblies also caught something no stub could: MelonLoader's
`0Harmony.dll` still carries Harmony 1.x's legacy `Harmony` **namespace**, which makes the bare
type name ambiguous. The stubs now reproduce that namespace so the check build catches it too.

### Fixed by running it

Installed into the game with MelonLoader and NVDA. It loads clean — **43 hooks applied, 0
skipped, across 18 screens**, no errors — and Tolk found NVDA with speech and braille. Running it
found five things that no amount of reading could have:

- **Screens opened while the game was only preparing them.** The game calls `StartStep` on menus
  it is not showing, so on a fresh install the shop announced itself over the top of the
  first-launch language picker. Every screen now opens only when `MenuStep.IsRunning()` says it
  is the one on screen.
- **Two screens opening in the same frame merged into one utterance**, producing a run-on that
  described both at once and contradicted itself — one saying a pack was purchased and the next
  saying it was not. A screen taking over now discards whatever was queued behind it.
- **The buy prompt announced "NO" on the button that spends the money.** Its labels were composed
  from unrelated phrases while its indices assumed the opposite order to the game's, so the two
  disagreed. Both label and intent now come from the same slot of the game's own popup array,
  which is the only arrangement that cannot be got backwards.
- **The preferences file was never written.** The category was created in memory and never saved,
  so `MelonPreferences.cfg` did not exist and every setting the README documents was unreachable.
- **Every log line was double-prefixed**, and the reflection layer reported a missing field for
  every member that turned out to be a property — which is most of them.

Verified by making the mod log each utterance under `VerboseLogging`, so what the screen reader
was actually given can be read back from `MelonLoader/Latest.log`. That the mod loads and applies
its hooks says nothing about whether the right words came out.

### Fixed from a real session

A screen dump taken on the question-pack screen (F7) found four more, none of which would have
shown up at boot:

- **Screens never closed.** The dump showed four open at once — difficulty, gameplay options, main
  menu and the pack list all stacked up, because the check for "is this screen still there" asked
  whether the object existed, and menu objects outlive the screen being shown. It now asks
  `MenuStep.IsRunning()`, so a screen closes when the game moves on from it.
- **The pack count was gibberish.** "NEXT. 19 of 1" — the count of chosen packs against the
  minimum was being phrased with the list-position template, so twenty packs chosen out of a
  minimum of one read as "20 of 1". It now says "20 packs chosen", and the Continue button only
  explains itself when it is not yet usable.
- **Toggling a pack said two contradictory things.** The game fires its highlight and its activate
  callbacks in the same frame; the mod answered both, so the player heard the row read from its
  pre-toggle state and then the new state — "DC Comics, purchased, selected, 1 of 29. DC Comics,
  not selected" — on every single press. The toggle now claims the frame.
- **The timer option read as a fragment.** "With Timer. seconds left" came of borrowing the
  countdown's "{0} seconds left" with no number. Both timer options have their own phrasing now.

Added at the same time: the **question-pack buy prompt**, which was reachable from that screen
and entirely unmodelled — pressing Enter on an unowned pack opened a two-button dialog the mod
said nothing about. It is built to the same rule as the shop's, with each button labelled from the
slot it actually activates.

### Fixed from a played round

479 announcements from a real session. Zero exceptions, but the gameplay path was badly broken in
ways only playing could show:

- **"Locked in A. Cycling" fired several hundred times in one question.** `AnswerSelectionButton`
  is not an event — it is the game's per-frame input handler, and it runs on every frame the
  answer step is up. Every other announcement in the round got glued onto it: the prize ladder,
  the lifeline list, the timer, all trailed by "Locked in A. Cycling". The same was true of
  `LegendShowHideButton`, called 862 times in one session. The lock-in now triggers on
  `AnswerStep.mAnswerSelected` going true, once per question.
- **The question and answers were read as placeholders.** "Question 2. Question. A. Answer. B.
  Answer. C. Answer. D. Answer." — the game leaves design-time strings in those labels until the
  reading animation finishes, and the text-watching approach announced them and then recorded the
  placeholder as the current question, so it never corrected itself. Announcing is now anchored on
  `AnswerStep.StartStep`, the moment the board is real.
- **The audience vote was announced at the start of every question**, unanimously, for all four
  answers: "Audience vote. A 100%. B 100%. C 100%. D 100%." The percentage labels are not blank
  before the lifeline runs, they sit at 100%. It is now anchored on `LifelineStep.StartPublic` and
  waits for the figures to settle.
- **The countdown announced "15 seconds" before the clock had started**, from a stale label during
  the intro. It is now gated on a question actually being in progress.
- **The legend feature never worked and cost 3,448 log lines.** `AnswerStep` has no legend fields
  at all; the probe was speculative and found nothing on every frame. Removed — see Known limits.
- **Verbose logging could bury itself.** Debug lines are now deduplicated like warnings, so a miss
  inside a per-frame patch cannot flood the log it exists to make readable.

What already worked, unchanged: menu and list navigation with positions, the language picker, the
lifeline availability list ("Fifty Fifty, available. Call A Friend, available…"), the prize
ladder, the candidate biography, and the key list.

### Fixed from a second played run

Three faults reported from play, all confirmed against the game's own code:

- **The candidate picker was inaccessible because the mod was reading the wrong object.**
  `CharacterManager` owns the figure sitting in the studio; `CandidateSelect` is the menu the
  player chooses from, and the mod never touched it. Moving along the carousel announced nothing,
  and the one thing that did speak arrived as "Candidate Ruben" followed by "Nothing here". The
  real screen carries an information card — name, age, job and hobby, already localised — and that
  is now what is read, with the candidate's position in the roster.
- **The lifeline strip hijacked the question, and cost lifelines.** Lifeline context was inferred
  from "is a lifeline highlighted", but that index remembers the last lifeline the cursor touched
  and stays there for the rest of the question. The mod therefore believed the player was in the
  lifeline strip while they were trying to answer: it announced lifelines, and — because answer
  movement is only announced while the question board is the focused screen — stopped reporting
  answer movement entirely. Navigating blind and pressing Enter is how a lifeline gets spent by
  accident. The context now comes from `AnswerStep.mLifelineSelected`, which is the flag the game
  itself uses.
- **The confirmation prompt was read by nothing.** The game keeps two separate popups —
  `mPausePopupAnswer` with `HighlightPause`, and `mWalkAwayPopupAnswer` with `HighlightPopup` —
  and only the pause one was modelled. The confirm prompt is the most expensive silence in the
  game: the player is asked to commit, hears nothing, and presses Enter on whichever button
  happened to be highlighted. It now announces itself, repeats the answer being confirmed, and
  labels each button from the slot it activates.

Confirmed working in the same run: real questions and answers, answer navigation with positions,
lock-in once per question, "Correct"/"Wrong" with the right answer, the prize ladder with
guaranteed amounts, the audience vote with real percentages, the lifeline availability list, and
the pause prompt.

### Fixed from a third played run

- **Lifelines could not be used.** The previous fix swapped one wrong signal for another:
  `AnswerStep.mLifelineSelected` is the sibling of `mAnswerSelected` and means "a choice has been
  committed", not "the cursor is in the strip". So the lifeline screen only opened once a lifeline
  had already been spent, and browsing the strip was silent. The context now comes from
  `AnswerStep.IsLifeline()`, which is the question actually being asked. Because this signal has
  now been wrong in both directions, both values are written to the log on every transition so the
  next run settles it from evidence rather than inference.

- **The question packs are navigated as a straight line.** They are laid out as a grid — each pack
  stores its own up, down, left and right neighbour — so the game's down arrow jumps a whole row,
  and reading twenty-nine packs meant tracking a shape rather than a list. The mod now drives the
  cursor one pack at a time.

  This is the mod's first and only suppressing patch. Unity's polled input cannot be taken from
  the game, so owning the arrows means the game would move as well and every keypress would skip;
  `PackSelection.MoveInMenuPack` is the single method it moves in, and the prefix declines it only
  on frames the mod has already handled, only while the pack list is the focused screen, and never
  while a prompt is up. Any error resolves in favour of letting the game move.

### Fixed from a fourth played run

- **Lifelines still could not be selected, and the log said why.** The diagnostic added last round
  logged one line for a whole session: `IsLifeline=False mLifelineSelected=False`. Both of
  AnswerStep's flags stay false even while the player is standing in the lifeline strip, so
  neither describes the cursor. The context now comes from the strip's own highlight images —
  whichever lifeline the cursor is on has `mHighlight` drawn, and none does when the cursor is on
  the answers. That is what a sighted player reads off the screen, and unlike a flag it cannot go
  stale. The lifeline index is read the same way.

- **The answers are navigated as a straight line.** They are a two-by-two grid — each `Answer`
  stores its own up/down and left/right neighbour — so the game's down arrow moves A to C rather
  than A to B, and reading four answers meant tracking a shape. Up and down now walk A, B, C, D in
  order, and left and right do the same, since on a grid the player may reach for either.

  `UIController.MoveInAnswer` is the single method the game moves the answer selection in, so the
  same suppression the pack grid uses applies here: declined only on frames the mod has already
  handled, only while the question board is the focused screen — never while the lifeline strip or
  the confirmation prompt is over it — and any error resolves in favour of letting the game move.

### Fixed from a fifth played run

- **Both grids fought the player for the cursor, and the game's own field names say why.** The
  previous round had the mod step its cursor on the key press and a prefix decline the game's move
  method on that same frame. That cannot work here. `PackSelection` carries `mMoveTimer`,
  `mMoveBuffer` and `mJustMoved`; `AnswerStep` carries `mWaitTimer`, `mDelay` and `mJustMoved`.
  The game rate-limits its own movement and acts on a held key several frames *after* the press,
  by which time the one-frame suppression has expired — so both cursors stepped and the board
  lurched two positions. A played log shows the pairs plainly, announcements about 130 ms apart:
  "B. Memphis. 2 of 4" then "D. Luxor. 4 of 4".

  The mod no longer competes for the keyboard on these screens. `GridNavigation` takes the move
  over instead: the game still decides *when* a move happens, with its own repeat rate, and when
  it calls its move method the mod steps one position along the list in place of it. One cursor,
  one cadence, nothing to drift out of step. The direction is read from `Input.GetKey` rather than
  from the vector the game passes, because the press frame is long gone by then and the vector's
  sign convention is not written down anywhere the mod can check. Anything unrecognised is handed
  straight back to the game, including every call made while a prompt or the lifeline strip is
  over the board. A new `LinearGrids` preference turns the whole thing off.

- **The opening screen announced France before the country the cursor was on.** `ShowHideOrange`
  is called twice per move — once to darken the country being left, once to light the one being
  arrived at — and on the first of those no country is lit at all. The mod scans for the lit one
  and was reading "none" as index zero, which is France. It now reports "none" as none, and a move
  that catches the game mid-step says nothing rather than naming the first country in the list.

- **The candidate carousel and the options tabs were a beat behind the keyboard.** Both were
  hanging off a game callback that fires when an *animation* finishes rather than when the player
  acts: the carousel repopulates its information card at the end of a turn, and the options menu
  announces a page after its transition. The log makes it unmistakable — candidate announcements
  arrived 1.07 seconds apart, over and over, which is not a person's typing rhythm. Open screens
  now get a per-frame `Tick`, and these two watch the state they care about directly, so the name
  is spoken on the first frame it exists whichever of the game's methods wrote it.

- **The answer highlight was never redrawn.** `SetHighlightedAnswer` tried five method names —
  `HighlightAnswer`, `RefreshAnswers` and so on — and a played log shows every one of them
  missing, so the call had never done anything. The game paints the highlight inside
  `MoveInAnswer`, which the mod now moves in place of, so the images are set directly instead.
  The lifelines deliberately do not get the same treatment: their highlight images are what
  `InLifelineContext` reads to decide whether the player is in the strip, and painting one there
  would make the mod its own sensor.

- **The pack buy prompt announced itself on the first screen of the game.** A fresh launch had it
  reading "French-Belgian cartoons, price 9999, NO, 1 of 2" over the top of the language picker,
  twice, before the player had touched anything. The pack screen is built in full during the
  loading scene and its popup's text components are switched on in the prefab, so both of the
  tests tried — is it drawn, is it live — answered yes. The prompt now requires the mod to have
  the pack screen open, which is only true once the player is really on it. Its name is the pack
  being bought again, rather than the price and balance; those moved into the opening
  announcement, where they belong.

- **Announcements are no longer collapsed in the log.** Every utterance went through the same
  de-duplication as warnings, which left one line per distinct sentence and a tally at the bottom.
  What that threw away was the order, and the order is where most of these bugs live — neither the
  double-stepping grid nor the France announcement was visible until the collapsing stopped.

  Still outstanding after this round: the pack screen itself is started by the game during the
  loading scene, and neither of the liveness tests available can tell that apart from the player
  actually arriving on it. Its own announcement is swallowed, so the only audible trace was the
  buy prompt, which is now gated — but the underlying spurious open remains.

### Fixed from a sixth played run

- **Every arrow press moved two answers, and always had.** With announcements no longer collapsed
  in the log the pattern is unmistakable: `B. 12 minutes. 2 of 4` at 08:44:42.508, `C. 40 minutes.
  3 of 4` at 08:44:42.579 — pairs 60 to 72 ms apart, on press after press. The game fires its own
  mover about sixty milliseconds after the press, and the previous round's repeat guard was set at
  fifty, so the second one went through.

  The doubling was not new. It has been there the whole time and was invisible, because on a
  two-by-two grid a doubled vertical move goes A to C and straight back to A. Turning the board
  into a straight line is what made it show.

  The mod now moves on the key press itself — `GetKeyDown`, which fires exactly once per press by
  definition — and declines the game's mover unconditionally for as long as it is driving that
  screen. No shared timing, nothing to inherit, and the response lands on the frame the key goes
  down rather than four frames later. That was possible only once a played run established that
  the lifeline strip has its own key: the arrows are not a route to anywhere else, so taking them
  costs the player nothing.

- **Held arrows repeat again, at a rate meant for listening to.** Moving on the press means a held
  key would otherwise move once, which is no way to cross twenty-nine question packs. The repeat
  is the mod's own now: a long first gap so a deliberate single press is never doubled, then a
  steady rate a screen reader can keep up with. Arrow keys only — a repeating Enter would lock in
  an answer the player meant to choose once.

- **The board stops being the mod's once an answer is locked in.** The mod writes
  `mCurrentAnswerHighlighted` as it moves, and that is the field the game commits from, so
  continuing to drive it after the player has pressed Enter would be rewriting the record of what
  they chose while the reveal plays. Unmodded, the game stops moving at that point; now so does
  this, and the arrows go back to the game untouched.

- **The board no longer goes stale underneath an overlay.** The prize ladder and the lifeline
  strip hand the arrows back to the game, so the answer highlight can move while they are up. The
  cursor now follows those moves silently — it did not before — so coming back to the board no
  longer finds it describing the answer that was focused a minute ago.

- **Two frame caches re-scanned the whole scene on every call.** `Controller` and `AnswerStep`
  keyed their per-frame cache on having *found* something rather than on having *looked*, so any
  frame where the answer was legitimately null — every frame in the menus — missed the cache on
  every call and paid for a full `FindObjectsOfType` each time.

  Still open: pressing the lifeline key raises the prize ladder immediately and the lifeline strip
  about a second later, so the ladder is announced first. Fixing it needs an earlier signal for
  "heading into the lifelines" than the strip's own highlight images, and `UIController` has two
  candidates — `IsInLifeline()` and `IsInAnswer()` — that have never been read. Both are now
  logged on every change so the next played round says whether either leads the animation. Neither
  is acted on yet, deliberately: `mCurrentLifelineHighlighted` looked exactly this promising and
  turned out to be a stale index that never cleared.

### Quality of life, from a seventh played run

- **The loading screen was completely silent, including the part that waits for you.** The game
  finishes loading and shows "press any key to continue" — and to a blind player nothing has
  happened at all. No sound, no announcement, and no way to tell a game still loading from one
  that has been waiting for thirty seconds; the only way to find out was to press something and
  see. That prompt is now announced the moment the game is ready, using the game's own label so it
  names whatever key this platform actually wants. The rotating tips are read too, at low priority
  so one can never cut off the ready prompt, and they can be turned off on their own.

- **The confirmation prompt had two faults, either of which alone would have silenced it.** It
  decided whether the popup was up by calling `IsInPopup()`, which reports false while the popup
  is plainly on screen — the fourth game state-test to do that, after `IsInLifeline()`,
  `IsInAnswer()` and `mLifelineSelected`. And it read `mPauseInYes`, the *pause* popup's flag,
  while labelling its buttons from the walk-away popup's array, so whenever the two disagreed it
  named the button the player was not on. On the one prompt in the game where being wrong costs
  the round.

  It now opens on its buttons' highlight images, watched per frame like the lifeline strip, and
  reads the flag that belongs to it.

- **Phone a friend never announced itself.** The mod read out a friend when the cursor moved onto
  one, and said nothing when the picker opened — so the player spent the lifeline, arrived in a
  list they had not been told existed, on a name they had not been heard, with no way to learn
  what else was in it except by pressing an arrow, which moves off whoever was selected. It is a
  proper screen now: arriving reads every friend with their job, then the one in focus.

- **The candidate carousel no longer waits for the animation.** It turns in about 1.07 seconds and
  does not repopulate its information card until it stops, so no amount of watching the card could
  ever be faster — the name is not written down anywhere until the turn ends. The roster is read
  from the game's own data instead, so the destination is announced as the turn begins. The card
  is still read when it arrives and the two are compared; if they ever disagree the roster is
  abandoned for the session, so a wrong assumption about its ordering costs one wrong name rather
  than becoming a permanent lie.

- **The prize ladder no longer talks over the lifelines.** Pressing the lifeline key raises the
  pyramid about a second before the strip appears — every time, in a logged round, and never once
  on its own — so the mod read out the whole ladder before getting to what the player asked for.
  The ladder now takes focus immediately, so the arrows keep working, but holds its announcement
  and drops it entirely if the lifelines arrive. The L key is unchanged and still immediate.

  This is a judgement about intent rather than a fact read off the game, and it is that way
  because there is no fact to read: `IsInLifeline()` and `IsInAnswer()` were logged through a full
  round and returned -1 every single time.

- **The purchase confirmation announced itself over the language picker, on every launch.** "French-
  Belgian cartoons, price 9999, NO, 1 of 2" was the first thing a new player heard, and it came
  back on the way out of every match. It took seven attempts, six of which fixed the wrong screen:
  the text names a question pack, so the pack picker's prompt looked like the culprit, and it was
  the *shop's* prompt all along. The lesson is cheap to state and was expensive to learn — the
  screen that produced a string is worth confirming before gating six things that did not.

  The cause underneath is real and worth recording. The game builds and highlights the shop while
  the menu scene loads, and at that moment it is indistinguishable from a shop in use by every
  measure the mod can take: alive, enabled, populated, its popup's text and highlight images all
  switched on from the prefab, its owner not yet constructed to be asked, and the loading screen
  already hidden by the time it fires. All six of those were tried and all six failed.

  A keypress is the thing a scene build cannot produce, so that is the gate: no prompt until
  somebody has actually pressed a key on the shop. Note that a pack being toggled does *not*
  count — the game calls that on every pack it restores from the save while loading, and trusting
  it put the announcement straight back.

- **The pack picker was unreachable.** Same root, different symptom. The mod opened the pack list
  during the loading scene, so by the time the player really arrived it was already on the stack
  and the mod refreshed it in silence — they were standing on a menu that had never been read to
  them. The move-as-open path that had no liveness check at all now has one, and a screen the game
  says is *starting* announces itself even if the mod thought it was already open.

### Release preparation

- **Quick mode was never in the list, rather than having gone missing from it.** `SimpleChoice`
  keeps its choices in `mGameplayChoices` and then keeps one more, `ADULT_FAST`, in a field of its
  own. The mod walked the array and nothing else, so it found every difficulty except the quick
  one and read a three-option screen out as "1 of 2". The extra container is now included when it
  is actually drawn, and which choice is lit is read from the `mOrange` highlight images rather
  than from the stored index — the index counts through the array, and quick mode is not in it.

  The jump keys deliberately refuse to move the game to quick mode. Its position sits one past
  the end of the array the index subscripts, and handing the game an index it will use to read
  that array is a crash in the game's own code rather than a missed announcement. The cursor still
  lands on it and reads it; only Home, End and type-to-search decline.

- **Backspace leaves the lifeline strip.** The game's own way out is the same key that opened it,
  which is fine once you know it and unguessable until you do — and guessing wrong there spends a
  lifeline. Backspace now puts the strip's highlight away, which is also what the mod reads to
  decide whether the player is in the lifelines, so the screen closes and the board comes back.

  It deliberately does not call `AnswerStep.LifelineSelectionButton`. Those `*Button` methods are
  the game's per-frame input handlers — they read the keyboard themselves, so invoking one does
  nothing unless that key is already down, and the one that looks like the way out may well be the
  one that spends the lifeline.

- **The options pages move on the key press.** They carry the same rate-limiting fields as the
  answer board — `mTimer`, `mBuffer`, `mFastBuffer`, `mJustMoved` — so waiting for the game meant
  waiting out its input buffer on every keypress. Only the vertical half is taken: left and right
  change the focused setting rather than moving, and the game runs both through the same method,
  so it is declined only while an up or down arrow is involved.

- **The credits are readable.** Found by auditing the main menu against the screens the mod
  models: Credits sits one keypress from the top level and had no coverage at all, so choosing it
  dropped the player into silence. It is now a list of lines walked with the arrows, rather than
  one announcement — a roll that scrolls past at the game's speed is the one presentation a screen
  reader cannot follow.

- **A distributable.** `WWTBAM_Access-2.0.0.zip` in the project root: the mod, both documents, and
  an INSTALL.txt. Tolk is not bundled — it is a separate project with its own licence, and the
  install notes say where to get it and which companion DLLs it needs to make any sound.

## 2.1.0

Everything below was found by playing the 2.0.0 build and reading the log it wrote.

### Fixed — regressions from the release build

- **No game could be started.** Declining `PackSelection.MoveInMenuPack` outright, to make the
  pack grid read as a straight line, also declined whatever else that method does — and it takes
  no direction and is polled every frame, which should have been the warning. The player could
  walk the pack list and never commit it, so choosing a difficulty looped back to the packs and no
  game began.

  It is now declined only while an arrow is actually held, which still covers the whole window in
  which the game's delayed move fires and leaves Enter, Escape and everything else untouched. The
  answer board keeps its unconditional decline: `MoveInAnswer` is handed a direction, which is the
  game saying that call is a move and nothing else.

- **The gameplay menus answered each other's keys.** Mode, difficulty, the pack picker and the
  candidate carousel are all children of `MenuGameplay` and all exist at once — they are
  alternatives, not layers — but the mod judged each one live on its own and kept several open
  together. The carousel went on announcing from underneath the pack list, and Page Up and Down
  moved a screen the player had left. Each now stays open only while `MenuGameplay.mCurrent` says
  it is the one showing, so the others close themselves.

- **Options and the main menu blended together.** Backspace left the options menu, the game
  started the main menu, and the mod pushed the main menu on top of option screens it had never
  been told to close. The main menu now clears the stack when the game says it is starting — it is
  where every other menu leads back to, so nothing can still be open underneath it. Only on that
  callback: the move callback is polled every frame and can run with a sub-menu on top.

- **The shop's purchase confirmation was suppressed for good.** The gate added to stop it
  announcing during the loading scene asked whether the mod had *handled* a key on the shop. The
  shop mirrors the game's cursor, so the arrows are deliberately left to the game and none of them
  is handled — a player could walk the entire shop without ever satisfying it. It now counts any
  key pressed while the shop is the focused screen, which is the question it was always meant to
  ask.

- **The final-answer and walk-away prompt was announced and then thrown away.** `CloseFromGame` ran
  from `ResetHighlightPopup`, which the game calls while the popup is still up — it clears the old
  highlight before drawing the new one. So the screen closed and reopened continuously, and each
  reopen begins by discarding queued speech, which threw away the announcement naming the prompt
  before it could be spoken. Moving between the buttons still read out, which is exactly how the
  bug was described: Yes and No are heard and nothing ever says what is being confirmed. Both this
  and the pack buy prompt now close only once the popup has genuinely gone.

### Fixed from the regression test run

- **Space chooses packs, Enter continues.** The game puts both on Enter, so the only way to start
  a round was to walk down to the Continue button past twenty-nine packs, every time. Space now
  selects, deselects or buys the pack under the cursor, and Enter continues from anywhere in the
  list. Space was reading the price and balance aloud, and those are already in the row's own
  announcement, so nothing was lost by moving it.

- **The buy prompt opened on the Continue button and never closed.** It judged itself by the
  popup's highlight images, which this screen's prefab leaves switched on permanently, so it could
  neither tell that it did not belong nor that it had been dismissed. A logged run has it opening
  as "NEXT, price 9999" and sitting on top of the pack list for three minutes — which also took
  the list's cursor, so every arrow press went to the game's grid instead of the mod's line and
  the packs jumped from 25 to 29 and back. It is now tied to the focused row being a pack the
  player does not own, so it cannot open over Continue and moving the cursor closes it.

- **"Confirm" was announced twice during the round's loading screen.** The walk-away popup's
  highlight images are drawn while the scene is still being built. Nothing can be confirmed before
  there is a question to confirm against, so the prompt now requires the question board to be open.

- **The candidate roster disabled itself over a false alarm.** The self-check compared the
  information card against the last name the roster had announced, but a player who moves twice
  before the card catches up leaves that prediction describing an index the game has already left.
  "Roster said Pablo, card says Chun" was two correct answers to two different questions. It now
  compares the card against the roster's reading of the current index.

- **A missing-member line for a field that was never expected.** Quick mode is looked for on every
  `SimpleChoice`, and the timer screen is a `SimpleOption` — which does not have it, and said so in
  the log on every visit. Only `SimpleChoice` is probed now.

### Fixed from the second regression test run

- **The confirmation prompt opened at the start of every question and never left.** With it on
  top of the board, the arrows moved between Yes and No instead of between the answers — for the
  whole question. This is the fourth test tried on that popup and the first that describes it:
  `IsInPopup()` reports false while it is plainly on screen; the buttons' highlight images are
  drawn from the prefab and never go out, so they claimed it was up permanently; and requiring a
  question to exist first only narrowed that to opening the instant the first question appeared,
  which is a smaller wrong answer rather than a fix.

  `mPopupCanvasGroup` is what `AlphaPopup` fades, so it is the thing that actually changes when
  the popup opens and closes. That is what decides it now.

- **Quick mode came and went between runs.** Two visits to the same difficulty screen read "1 of
  3" with quick mode and "1 of 2" without it. Its container is included only while it is drawn,
  and that was decided once, when the screen opened — the game fades the option in, and the screen
  sometimes opens first. The list now rebuilds on the frame that answer changes, which costs one
  visibility read per frame and no rebuild unless something actually moved.

### Fixed from the third regression test run

- **The confirmation prompt no longer sits under the whole question.** Alpha alone was not enough:
  a hidden popup is not necessarily a transparent one, and this game switches the object off and
  leaves the alpha wherever the last fade left it, so the prompt still opened during the round's
  loading screen and stayed open underneath the board. It now has to be both drawn and not faded
  out. The visible symptom was already gone — the board opens on top, so the arrows reached the
  answers — but a screen that thinks it is open is a screen that will steal them again later.

- **Quick mode is instrumented rather than guessed at a third time.** It appeared correctly on one
  run and not on the two either side, by what looked like the same route through the same menu, and
  that difference is not visible from outside. The two candidate explanations need opposite fixes:
  either the game's array sometimes holds three entries and one is being dropped for having no
  label yet, or it always holds two and the separate `ADULT_FAST` container is only sometimes
  drawn. The mod now writes out every entry in the list and the state of that container, once per
  visit, under verbose logging.

### Fixed from the fourth regression test run — with the state dumped rather than guessed

- **Quick mode: the visibility test was never the discriminator.** A dump of both lists settled it
  outright. On the difficulty screen `ADULT_FAST` holds text `QUICK` with the data value
  `ADULT_FAST`; on the mode screen it is an empty struct, text `''`, value `SOLO`. And `drawn` was
  **false on both** — so the guard that was supposed to tell them apart could never have let quick
  mode through on either. That guard was the mod's own invention, and no other entry on these
  screens has to pass one. What the container holds decides it now.

  Two guesses preceded this and both were wrong, which is what the dump was added to stop.

- **The confirmation popup is hidden by its tween, not by its canvas.** The same dump killed the
  two remaining theories in one line: `alpha=1 drawn=True` while the round was still loading, so
  neither the canvas group's alpha nor its active state is what puts this popup away. Five tests
  had been tried by then — `IsInPopup()`, the buttons' highlight images, "only once a question
  exists", canvas alpha, canvas active — and each was a guess at which piece of state moves.

  `UITween` records `mForward`: which direction it last played. `ShowPopup` drives the popup's
  tween forward and `HidePopup` drives it back, so that flag is the state that actually changes
  when the popup opens and closes — and it starts false, so a popup nobody has opened reads as
  shut.

- **Quick mode is no longer announced, because the game will not let anyone choose it.** Adding
  the row worked — it read as "QUICK. 3 of 3" — and then the game's own cursor refused to visit it,
  because the game navigates `mGameplayChoices` and quick mode is not in that array. A menu entry a
  blind player is told about and cannot reach is worse than one they are not told about, so the
  synthesised row is gone.

  What the dump did establish: `ADULT_FAST` is a real, fully populated container on the difficulty
  screen (text `QUICK`, value `ADULT_FAST`) and an empty struct on the mode screen, and it is drawn
  on neither. It is also a value of `eDifficulty`, so it is a genuine difficulty the game has some
  way of entering — just not by arrowing to it on that list. The `[choices]` line stays in, and if
  the array ever comes back holding three entries, that is the answer.

### Fixed from the fifth regression test run

- **"Press any key to continue" was never read, because the mod had already forgotten the loading
  screen.** The loading screen is the one screen in the game that spans a scene load — that is what
  it is for — and the mod wipes every screen when a scene initialises. So the reader was closed
  halfway through, its per-frame watch stopped with it, and the prompt it exists to catch went
  unannounced. A logged round shows the scene arriving 46 seconds before the first question, with
  the mod silent throughout. It is now brought back after the wipe if the game is still loading.

- **The friend picker had three faults, and the log showed all three in one sequence.**

  It closed during the game's own entrance animation, before any friend had been highlighted, so
  for eight seconds the arrows fell through to the question board underneath — the player moved
  through the answers when they meant to be choosing who to call, and the whole picker then
  announced itself a second time when it settled. Whether it is on screen now comes from
  `mTweenCallAFriendChoice`, the tween that brings it in, which covers the animation as well as
  the resting state. The confirmation popup had the same fault for the same reason.

  Its cursor alternated between two friends. Falling back to `mOrange` when none was highlighted
  looked harmless and was not: the two images mean different things, so the fallback answered a
  different question and the reading went "Zelda, 2 of 4", "Allison, 4 of 4", back and forth,
  never reaching 1 or 3. `mHighlight` alone decides it now, which is safe because whether the
  picker is up is a separate question with its own answer.

  And the focused friend was read twice — "Theo, Son, Zelda, Wife, ... Theo, Son, 1 of 4" — because
  the opening announcement listed everyone and then appended the focused entry. The position is
  attached in passing instead.

- **Quick mode is not offered by the game on that screen, and the log settles it.** With every
  entry's state now logged: `NORMAL drawn=True`, `EASY drawn=True`, `ADULT_FAST drawn=False`. So
  the visibility test is meaningful and QUICK genuinely is not on screen. And across some twenty
  arrow presses the game's own index never left 0 and 1 — there is no third position to reach.
  Whatever puts quick mode into play, it is not this list, and the mod will not invent a row for
  it.

  Keeping the reader alive across the wipe then made it say "Loading" once per scene, and a single
  load crosses three of them. The re-open is silent now — the player has already been told the game
  is loading, and a scene arriving is not news to them.

### Fixed from the sixth regression test run

- **Half the friends were unreachable.** Only two of the four could ever be chosen, on the one
  lifeline whose entire point is choosing who to ask — a played round reads "Zelda, 2 of 4" and
  "Allison, 4 of 4" back and forth and never mentions the other two at all.

  The cause was the mod reading the highlight images instead of `mCallAFriendHighlighted`, the
  game's own cursor for this picker, which it had simply never looked at. Images were chosen on
  the reasoning that indices on this game go stale — `mCurrentLifelineHighlighted` did exactly
  that — but that objection no longer holds here, because the index is only read while the
  picker's own tween says it is on screen, so a leftover value cannot be mistaken for a live one.

  Both readings are logged side by side when either changes, so if the game's index turns out to
  take only two values as well, that distinguishes a limit of the game from a limit of the mod.

- **Quick mode confirmed as the game's, not the mod's.** An OCR pass over the difficulty screen
  found no QUICK option there, which matches what the mod's own instrumentation had concluded from
  two directions: the label is not drawn, and the game's cursor has only two positions no matter
  how many arrows are pressed. Nothing further for the mod to do.
  Two further runs corrected that diagnosis twice over, and both corrections came from the dump
  rather than from reasoning.

  The first showed the game's cursor returning only `index=1 selected=1` and `index=3 selected=3`,
  from both of its accessors, however many times the player pressed. That was read as "two friends
  is the real number, and the mod is announcing four", and the extra two were filtered out as
  leftovers in unused slots.

  That was wrong. Logging the drawn state of every slot showed all four filled and all four on
  screen — Theo, Zelda, Clementine, Allison. Four friends are offered; the game simply cannot
  reach them all from the keyboard, because its only move method takes a single bool and one bit
  of direction cannot address four positions.

  So the mod drives this cursor itself, writing `mCallAFriendHighlighted` — the same field the
  game commits from, since `GetFriendSelected()` returned that value on every sample — and
  declines the game's own mover while the picker is focused. It is more than narrating, which
  this mod avoids where it can; the alternative here is a lifeline where half the people on
  screen cannot be chosen.

### Investigated — the intro load is not the mod

Reported as taking noticeably longer than it used to. Measured across ten launches, hooks-installed
to menu-ready: 20.4, 19.2, 19.5, 20.0, 20.8, 24.2, 26.6, 35.2, 57.5, 25.7 seconds. Climbing, but
not in step with the builds — the 57.5 and the 25.7 are consecutive ones — so correlation could not
separate the mod from everything else happening on the machine, including the compiler that was
running during several of those launches.

So the mod now times its own per-frame work and reports it per scene. On the build this note ships
with, the whole intro cost:

    Splash_Screen     1 frame,   2.6 ms
    FirstScene      523 frames, 18.5 ms
    Scene_Envi_FR    71 frames,  3.3 ms
    Menu             14 frames,  0.7 ms

Twenty-five milliseconds across a 23.1-second load — about a tenth of one percent, and that load
was itself back in the original range on the heaviest build yet. The mod is not what changed.

What did change over the same period is the save: packs were bought during testing, and the game
loads its question packs during that scene. Disk caching and whatever else the machine is doing
account for the rest. The measurement stays in — it costs two timestamp reads a frame, and it
turns "is the mod slowing this down" from an argument into a number.

## 2.2.0 — online multiplayer

Online was, in practice, unplayable. A logged attempt reads: the player picked ONLINE
MULTIPLAYER, the lobby scene loaded, and the mod said nothing for twenty-four seconds until they
quit to the menu. Not one online announcement in the whole attempt.

The reason is structural. Online runs on its own step classes — `AnswerOnline`,
`StageResultOnline`, `ScoreOnline`, `IntroOnline` — and none of them derives from the
single-player ones. They are siblings under `BaseStep`. So every gameplay hook the mod had was
looking at a class the mode never instantiates, and the two hooks that were online-specific
covered a lobby counter and a scoreboard that only spoke while the game was moving its own
highlight.

### Fixed — the question was never read

- **The board.** `AnswerOnline` is the same board, on the same `UIController`, with the same
  answer array and highlight index — it is only the step class that differs. The type test in
  the answer handlers now accepts both, so the existing question, answer, lock-in and linear
  navigation logic all reach online unchanged. This was the largest single gap in the mode: the
  player heard the host read a question aloud and was then asked to answer four options nothing
  had told them.
- **Right and wrong.** `StageResultOnline` announces the verdict and the correct answer, matching
  the offline phrasing. The spectator variant is hooked too, so the questions that go past after
  you are knocked out resolve instead of being unexplained noise.
- **The answer cursor kept moving after lock-in.** `Gameplay.AnswerLockedIn` read
  `AnswerStep.mAnswerSelected`, and in a match there is no `AnswerStep` — so it answered false
  for the whole question and the mod carried on writing the game's highlight while the answer was
  being revealed, over the record of what the player had actually chosen.
- **The lifeline screen could open over an online question.** Online has no lifelines at all, but
  the strip lives in the studio scene and the mod detects the context from highlight images,
  which the prefab can leave switched on. It is now refused outright in online mode.

### Added — the match, announced

- **The lobby.** Anchored on the lobby being shown rather than on its counter updating, so a room
  that fills before the first update — or never updates, which is what an empty room does — still
  announces itself. Players joined, time left, and the name you are playing under, as a list you
  can check with the arrows plus `O`. The last ten seconds are called out; the rest are not,
  because a countdown that reads itself every second is unusable.
- **The countdown into the first question**, from the game's own intro counter.
- **Sudden death**, which shortens the clock on every remaining question. It is a banner and a
  sound, so unmodded it is the one rule change in the mode a blind player cannot learn at all.
- **The field thinning out.** How many are eliminated and how many are still in, on a change
  guard and a four-second cooldown — a question that knocks out thirty players at once produces
  one announcement, not thirty.
- **Being knocked out**, with the rank it left you on, and that you are now watching the rest of
  the match rather than playing it.
- **Losing the connection.** Everything else in a match can be waited out; this cannot, and
  unmodded it looks exactly like waiting.
- **Why online could not be reached** — no connection, no answer from the server, or a service
  error — read from `OnlineChecker`'s own fail state rather than from which of its four panels
  the scene left switched on.

### Added — the standings, on `S`

The old scoreboard could only echo whichever player the game had highlighted, and it built its
list from the raw player dictionary. A dictionary has no order, so the rank it announced beside a
name was that name's position in a hash table.

It now reads the game's own rendered table — rank, name, tier reached and score, already
formatted in the player's language — falling back to the game's sorted player list and then to
the dictionary. `S` opens and closes it at any point in a match, your own row is called out as
yours, and it opens on you. While it is up the answer mover is declined, so reading the field no
longer slides the answer highlight out from under you.

### Added — the global leaderboard

The third entry in the online menu, and previously silent: choosing it dropped the player into a
paged table of a hundred names with nothing said about any of them. It is now a list you walk,
with the page range, your own place, and — the part that needed modelling rather than reading —
the difference between a slow fetch and a failed one. "Nothing is being said" had to stop meaning
the same thing as "the server did not answer".

### Verification

Twenty-six new hooks, all installed, none skipped: 87 active across 24 screens, up from 63 across
23. Online cannot be exercised from a development machine — it wants a live room of real
players — so every claim above is written against the game's own metadata and confirmed by the
next match played. An `[online]` diagnostic line now records, once per lobby, per standings visit
and per question, which of the three standings sources answered, how many rows it produced and
what the first of them look like, so a wrong table is one log line from being diagnosed instead
of another round of guessing.

### Fixed after the first played match

A twenty-four player round was played end to end. Every announcement above fired, and none of
these was noticed while playing — all six came out of the log.

- **"Rank 19 of 18."** `mPlayerCount` is not the size of the room, it is the number still in: it
  ran 24, 23, 21, 21, 18 across five questions while nobody new joined. Paired with
  `mCurrentPos` it produced a rank outside its own field at the exact moment the player was
  knocked out. The room is the player table, and the same moment now reads "Rank 19 of 24. 6
  eliminated. 18 still playing" — three numbers that add up.
- **The survivor count was one elimination behind.** "1 eliminated. 22 still playing" when 23
  were: the count the game hands over is how many went out on *that* question, not a running
  total, and `mPlayerCount` has already been decremented when it fires, so subtracting again
  double-counted. A round where nobody goes out no longer announces "0 eliminated" at all.
- **`OnlineGetPlayersLost` is not the question it looks like.** It returned 1 in an empty lobby
  where nobody had lost, and 24 out of 24 on the first question — which, on the `U` key, would
  have told the player everyone was already eliminated. Not used any more.
- **"The game will start in 41 seconds seconds left."** The lobby clock is not a number, it is a
  whole status sentence — it also says "Connecting to the server" and "The game will start soon."
  It is read back as the game wrote it, which is the rule for game-authored text everywhere else.
- **The lobby screen never closed.** `OnlineHideLobby` is not reliably called, so it was still
  running through the first question and announced "1 seconds left" from the lobby clock over the
  top of it. It now closes when the match state leaves `LOBBY`, whatever the game did or did not
  say.
- **The standings were a hundred rows, three quarters of them fictional.** The score table is a
  pool sized for a full room, and the unused rows are not blank — they hold the prefab's
  design-time placeholder, "SUPER LONG NOM DE JOUEUR..." on 100 000 000 points. Filtering on an
  empty label let every one of them through: in the lobby the standings were a hundred identical
  invented players, and in a room of twenty-four the player's own row announced itself as "19 of
  100". A row backed by no player object is now not a player.
- **The end of the match said the same three numbers three times.** Losing, spectating and the
  match ending arrive in one frame and are spoken as one utterance, and each was appending its
  own rank summary. Said once now.
- **A tier with nothing attached to it.** A standings row ended "1. mScarlett: 57 066. 4"; the
  bare number is the pyramid tier, and it now reads "Question 4".
- **A heading that did not match its question.** The question number is captured when the answer
  phase starts, but the label is written earlier, while the host is still reading it out — so
  pressing `R` in that window announced "Question 3. Where in Tombstone, Arizona..." when
  Tombstone was the fourth question. The heading now falls back to the ladder's live position
  whenever the text has moved on without it. This one was never online-specific, and it only
  showed up because repeats between questions turn out to be something players actually do.

The log also showed the board read twice per question. A repeat on `R` and a mod-initiated
re-announcement produce byte-identical output, so which it was could not be told from the log —
the player confirmed it was the key, working as intended. `R` now marks itself in the log so the
question does not have to be asked a second time.

One thing deliberately left alone: a repeat during the answer reveal can come back with three
answers rather than four. The board is drawn one answer at a time, and reading what is on screen
is the honest answer — a sighted player cannot see the fourth one yet either.

### Fixed after the second played match

A thirteen-player round. The lobby clock, the lobby closing at kick-off, the survivor arithmetic
and the rank all read correctly — "Rank 10 of 13. Score 23791. 4 eliminated. 9 still playing" —
and the standings came back with twelve rows instead of a hundred. Twelve, in a room of thirteen.

- **The filter deleted the player's own row.** Their line in the score table carries no player
  object, so requiring one removed exactly the row the screen exists to find: at rank 3 the table
  read 1, 2, 4; at rank 2 it read 1, 3, 4. Opening the standings on elimination then described a
  stranger — "11. Hazel: 7 654" — as where the player had finished. The local flag stands in for
  the missing object, and only one row can carry it, so the placeholders stay out. Your own
  elimination is read from the match rather than the absent object for the same reason.
- **The standings opened on the wrong row.** The game had highlighted position 10 in a table the
  mod had built with twelve rows, and the two numberings are not the same thing. Your own row now
  wins over the game's index; the index remains the fallback for mirror mode.
- **"Playing as" vanished from the lobby.** `GetLocalPlayer` throws before the local player has
  been registered — a real `TargetInvocationException` in a real lobby — and took the line with
  it for the whole wait. Read from the player table now, which cannot throw.
- **"Question 0"** on every row of the first question. That column counts questions answered, so
  it is zero until the first one is scored. Nobody has reached a question nought; it is omitted.
- **The rank summary still appeared twice** at the end, once from the standings heading and once
  from the elimination, because they are different code paths landing in the same frame. The
  once-per-frame guard now lives with the summary itself rather than in either caller, so a third
  claimant cannot bring it back. The `U` key deliberately bypasses it: an explicit question always
  gets an answer.

### Packaging — speech is now bundled

Installation used to have a trap in it. The archive carried the mod alone and told the player to
fetch Tolk themselves, with a warning that leaving out its two companion DLLs would make Tolk
load successfully and then produce no sound — a silent mod, which is exactly what a blind user
cannot diagnose. The instruction to avoid it was three paragraphs long and easy to half-follow.

`Tolk.dll`, `nvdaControllerClient64.dll` and `SAAPI64.dll` now ship in the archive, 64-bit, at the
root so they land beside the executable when the archive is merged into the game folder.
Installation is one copy step and that failure is no longer reachable.

They are not part of this mod and are redistributed unmodified under their own terms, which ship
with them in `licences/`: Tolk under LGPLv3, with the GPLv3 text it incorporates by reference, and
the NVDA controller client under LGPLv2.1. `licences/THIRD-PARTY.txt` names each library, its
author, where its source is, and the SHA-256 of each binary so anyone can check them against
Tolk's own release. Where a licence is genuinely not stated upstream — Tolk names none for the
System Access client — that file says so rather than guessing one.

The mod's own `WWTBAM_Access.dll` still carries no licence, which the notice also records: without
one, nobody has been granted permission to redistribute or modify it, whatever was intended.

## 2.3.0 — renamed to VI Millionaire

The mod was called WWTBAM Access up to 2.2.0. Nothing about how it behaves has changed. Done
now rather than later because the mod has not been released — two people have it installed —
and every one of the decisions below gets more expensive the moment that stops being true.

- **The name**, everywhere it is a name: the MelonLoader entry, the log prefix, the screen-dump
  header and folder, the Harmony id, the namespace across all 49 source files, and the docs.
- **The settings key too.** `MelonPreferences.cfg` now has a `[VI_Millionaire]` section instead
  of `[WWTBAM_Access]`. A settings key is storage, not a label — saved values are found by
  matching it against the section already in the player's file — so changing it does strand
  whatever was under the old heading. That is a real cost with users and none without them, and
  the alternative was carrying a wrong name permanently. Anyone who wants their settings back
  can rename that one line in the file; INSTALL.txt says how.
- **The file is now `VI_Millionaire.dll`.** The old `WWTBAM_Access.dll` is not overwritten by it,
  so copying the archive over an existing install leaves both in `Mods\` and MelonLoader loads
  the pair — two copies of the mod, every announcement spoken twice over itself. INSTALL.txt says
  to delete the old file and what the log looks like if you did not.
- **The version moved** so the two builds in circulation can be told apart in a log. Not because
  2.2.0 was released, which it was not.

What did not change: the build files are still `wwmmod/wwm.csproj` and
`wwmmod/wwm.stubcheck.csproj`, so every build command in the docs still works, and the earlier
entries in this file still name `WWTBAM_Access.dll` because that is what those builds produced.

### Not fixed — the additional-content panel

"Update the game and access the additional content" is the last item on the main menu. The panel
it opens cannot be read, and the keyboard cannot close it: Escape and Backspace do nothing and the
game carries on running behind a screen the player cannot hear. **That is still true.** Four
attempts failed and the code for them has been removed rather than shipped.

What is known about it, so the next attempt does not start from nothing:

- It is **not a page**. No scene changes, no `MenuStep` starts, and `MenuManager` never leaves
  `MAIN_MENU`, so every hook aimed at the menu state machine misses. A hook on
  `MenuWorkInProgress.StartStep` — the one state `eMenuState` leaves unaccounted for — never fired
  once.
- It is a **panel drawn over the menu**. A screen transcription shows the menu's own entries still
  listed underneath, a legend offering SELECT, BACK and NAVIGATE, and a store button under the
  description.
- **`MainMenu.mDLCCanvas` is not the signal.** It sits at `alpha=1` on an untouched main menu, so
  keying on it opened the mod's screen the instant the menu did; it then sat on top eating the
  arrow keys, welding a second announcement onto every menu entry — "Start of list. New.
  unavailable. 1 of 2. PLAY. 1 of 6" — and dismissing it blanked part of the menu.
- **`MainMenu.mShopPopupTween.mForward` is not the signal either.** It reads false while the panel
  is up as well as while it is down.
- **Comparing the menu against itself did not work.** Recording what the DLC canvas draws when the
  menu opens, and treating anything new as the panel, still never triggered — with a visible-button
  count as a second, independently scoped signal. Whatever the panel changes, it is not text or
  buttons under that canvas.
- The assembly imports `ActivateGameOverlayToWebPage` and `OpenURL`, so the store button hands off
  to Steam. That is the button's job, not the menu item's.
- Labels drawn with **TextMeshPro** are invisible to a `UnityEngine.UI.Text` sweep, and this game
  uses both. Any future attempt has to match text components by type name.

**The entry is gone from the menu.** The main menu now offers five options — Play, Shop, Options,
Credits, Exit — and the additional-content row is not among them. An item that can only lead
somewhere the player cannot read or leave is not worth offering.

Removing it from the mod's own list was not enough by itself. This screen is in mirror mode: the
game owns the arrow keys and the mod follows, so a row the mod has filtered is still a row the
game's cursor stops on, and the mod would have had nothing to say for it — silence on a menu row,
directly in front of the panel that traps you.

`MainMenu.HideDLCButton` looked like the answer, since it exists precisely because the row is not
shown on every platform. It is not: a `[menu]` diagnostic caught it hiding the button and leaving
the menu's navigable length untouched — `navigable length 6 -> 6` — so the cursor kept arriving on
a row that was no longer there.

So the bound itself is shortened. `mMainMenuContainerLenght` is what the game's own movement wraps
within, and the additional-content entry is the last element of the array, so dropping the length
by one puts the row out of reach without renumbering anything in front of it. It is only done when
that entry really is last; truncating past anything else would take a working menu item with it.

Two guards behind that. If the cursor is parked past the new end when the menu opens it is brought
back inside, and a cursor that reaches a hidden row anyway is met with the row's name and
"warning, not accessible" rather than nothing.

That warning needed a guard of its own, and its absence was a bug in the first attempt. It runs
from postfixes on both `MoveInMenu` and `HighlightSelected`, which the game calls every frame the
cursor is resting, so with no change test it produced thirty identical warnings a second, two to
an utterance. It now announces on arrival, the same rule every other row already followed.

The game is a reasonable thing to leave broken: Steam's news feed for it has been silent since
September 2024 and the shipped player binaries date from June 2021, so this is not a moving target
that will fix itself or drift further.

### Changed — the loader's console is hidden

MelonLoader opens a console beside the game. For a sighted modder that is where the log is; for
this mod's players it is a second window in the alt-tab list that never says anything they can
use, sitting between them and the game.

`HideConsole` is on by default and hides it at startup. MelonLoader's own `hide_console` in
`UserData/Loader.cfg` does it earlier still — before the window is ever shown — and the install
notes point at it, because a flag the loader already supports beats anything the mod invents. The
mod checks for a console and says so in the log when there is none to hide, so the two do not
fight.

Nothing is lost either way: `MelonLoader/Latest.log` is written in full, and it has been the only
channel this mod has actually been debugged from.

### Checked — the game itself

Worth recording, since it is the premise for leaving anything unfixed. Steam's public news feed
for app 1356240 has been silent since **17 September 2024**, and the shipped player binaries —
`WWTBAM.exe` and `UnityPlayer.dll` — carry PE build stamps of **26 June and 1 July 2021** and have
not been rebuilt since.

`Assembly-CSharp.dll` cannot be dated this way: its PE timestamp is a deterministic-build hash
rather than a time, so a silent patch to the game's own code could not be ruled out from the file
alone. Nothing suggests one. The install's `LastUpdated` of August 2026 is when this machine
downloaded the game, not when the game changed.

### Faster — the mod's share of the launch, cut by two thirds

Launch was reported as feeling longer than it used to. Measured end to end, from MelonLoader
starting to the main menu being ready, it is about twenty-one seconds, and the mod was responsible
for roughly one of them: hook installation took **978 ms** before the game had drawn anything.

Almost all of that was finding types. `AccessTools.TypeByName` walks every type in every loaded
assembly, and the mod resolves about two dozen distinct names while installing hooks. Every one of
them is a class in `Assembly-CSharp`, so the assembly is now found once and asked directly, which
turns each search into a hash probe. `TypeByName` remains the fallback for anything namespaced or
relocated — being slow on a rare miss costs nothing once the common case is a probe.

    before   Hooks installed: 87 active, 0 skipped, across 24 screens        978 ms
    after    Hooks installed: 87 active, 0 skipped, across 24 screens        241 ms (1 ms finding game types)

The line reports both numbers permanently, because startup is the one place the mod's cost lands
in front of the player rather than between their keystrokes.

**The other twenty seconds are not the mod.** Splash to the first scene is 15.7 seconds on its own,
during which the mod accounts for 17.7 ms across 442 frames. The game is reading `StreamingAssets`,
which is 2.26 GB of the 2.8 GB install, and it is already doing that from an NVMe SSD. There is
nothing there a mod can honestly claim.

### Fixed — the continue prompt spoke German

The first load screen of a session announced "Weiter mit beliebiger Knopf" to English players.

The prompt was read from the game's own `mContinueText`, on the reasoning that the game's label
names whichever button this platform actually wants and the mod should not guess. That holds up
badly on the first load: the game has not applied the player's language yet, so the label is in
German, and later loads in the same session say it in English — the prompt changed language
halfway through a session.

It uses the mod's own wording now. The rule that game-authored text is never translated exists to
protect content — question bodies, answers, prize amounts — and this prompt has none to protect.
Both wordings say press any button, and one of them was in a language the player was not playing
in.

### Measured — the launch, again

Loading was reported as still slow after the startup work above. It is, and it is not the mod.

Splash to the first scene, across ten launches on one machine on one day, with several different
builds of the mod:

    17.3  16.6  18.3  17.1  19.7  15.2  15.7  20.1  19.3  18.9   seconds

A five-second spread between identical launches, with no relationship to which build was loaded —
the slowest measurement came from the *optimised* build and the fastest from the one that spent
978 ms installing hooks. Against that, the mod's entire remaining contribution is about 300 ms of
hook installation plus roughly 20 ms spread across the several hundred frames of the load itself.

The game is mounting `StreamingAssets/AssetBundles`, which is 2.07 GB, from an NVMe SSD. That is
the number, it varies by five seconds on its own, and no mod can reach it.

`disable_start_screen` was also set in `UserData/Loader.cfg` while investigating. It removes
MelonLoader's splash window, which is worth having for the same reason the console is hidden, but
it produced no measurable change to launch time and is not claimed as one.

### Fixed — the instructions, which were missing the step that matters most

Reported as the mod not loading after a clean install, and reproduced on a fresh copy of the
game. The mod was not at fault and neither was the person installing it: **MelonLoader had
installed its Macintosh build.**

The Steam download for this game ships `WWTBAM.app` — a leftover Macintosh bundle — in the same
folder as `WWTBAM.exe`. Point MelonLoader's installer at the folder rather than at the executable
and it can pick that one. What lands is a `MelonLoader.Bootstrap.dylib` and a
`melonloader-launch.sh`, both inert on Windows, and none of the Windows side at all: no
`version.dll`, no `winhttp.dll`, no `dobby.dll`.

Nothing then reports a problem. The game starts normally, no error appears, and the mod sits
correctly in `Mods\` while nothing exists to load it. The reproduction had no
`MelonLoader\Latest.log` at all — not an empty one, not an old one — which is the signature:
MelonLoader had never run even once.

- **The install notes now lead with it.** Step one says to select `WWTBAM.exe` by name, explains
  why the folder is not good enough on this game, and gives a check to run before going further:
  `version.dll` should appear in the game folder.
- **A "nothing was spoken" section** walks the three failures in order — no log at all, a log
  without the mod's version line, and a log with it where speech failed — because they have
  nothing to do with each other and the first is not a mod problem. It also says to attach
  `Latest.log` to any report, including the case where the file's absence is itself the answer.

Worth stating plainly: no amount of work inside the mod could have caught this. Code that is
never loaded cannot warn anybody. The only available fix was in the instructions.
