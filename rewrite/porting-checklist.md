# Every part of the game the mod reads, and what still has to be tried in play

Hearthstone Access build 54 made 285 game classes accessible. The rewrite covered each one before version 0.4.0
replaced the old framework and screen readers with readers that use the game's data. Check the
[changelog](../changelog.md) for intentional changes to wording and controls.

**Tick a box only after the check passes in play on 0.4.0 or later.** Record the tester, date and build.
Code references in parentheses are relative to `rewrite/Mod` unless a different folder is named.

If something is silent or sounds wrong, press F3, choose Logs, then choose Send a bug report with your log.
Review the report before posting it.

## Checks after the 37.2 audit

These checks still need a player. Use a disposable installation for uninstall tests. Complete uninstall deletes
saved settings, custom wording, logs and backups. Use test decks and parties for deletion checks.
Cancel purchase prompts unless you already intend to spend the in-game currency. Leave any untested step
unchecked. No real-money purchase is required.

### Live checks for the 28 December fixes

- [ ] On a disposable Mac and Windows installation, cancel each uninstall prompt with Escape. Keep settings and check that the original game runs, the helper stays off and reinstalling restores custom wording. Then clear the remaining data and check that unrelated files survive.
- [ ] Try Complete uninstall from the installed app and a separate download. Check the final message with a screen reader, restart the computer and confirm the original game remains installed. On Windows, check the scheduled tasks and the installed app after its window closes.
- [ ] When Arctic Labs packages the Glacier Mac adapter, verify ordinary removal keeps preferences. Only send the complete removal command after the player confirms. Verify that Glacier removes the library entry and leaves other games alone.
- [ ] Follow a Battlegrounds fight with on-attack effects, repeated attacks, a redirected target and hero damage. Listen for each attack once and check that hero damage and the result play in order. Compare with a regular match across a turn change.
- [ ] Switch apps during combat and return as another attack starts. Check the last twelve missed lines and the first new attack. Repeat with a quick switch, then with each other Background speech setting in F3, Announcements.
- [ ] With the Mac system voice, stop a burst of announcements with Control and request the board immediately. Listen for the new reply without the canceled lines. Repeat at a slow speaking rate. Test Shift+F10 separately.
- [ ] In Mercenaries, replace or remove a party between preview and confirmation. Repeat with a borrowed party that a friend withdraws. Verify you can still select another party and confirm it.
- [ ] In F3, open Announcements and set Tips and hints to skipped. Queue for Battlegrounds twice, including after a restart. Check that the game hides the floating tip, Space reads the queue time and Backspace cancels when available. With tips on, the tip should play just once when queue times are available. Check that a required tutorial still gives instructions.
- [ ] In Battlegrounds, move the first minion to the end and a middle minion to the front. Confirm with Enter, then with Space. Listen for a single destination and check the order with B. Move a minion during another effect and play a second copy from your hand. Only the new copy should count as a summon.
- [ ] With another app using Option+Space, select an eligible minion with B and press Option+Return. Verify activation, targeting and cancellation. F1 should name this key first. Repeat with Control+Space and Control+Enter in Windows layout.
- [ ] Check wins, losses and ties in Solo and Duos. Listen for actual triggers, named reveals and the result, with no repeated generic hero power after the result. Verify triggers return during the next fight.
- [ ] In Duos hero selection, switch boards during a confirmation and come back. The next Enter must start a fresh prompt. Check the partner's choices while waiting, after they choose, and through two consecutive Discover effects.
- [ ] In Mercenaries, preview a bounty or party, read its details, move to a different item and return. Enter should preview again. Check a locked bounty and a party that becomes invalid.
- [ ] With a friend request open, cover it with F3 while the sender withdraws it. Return and press Enter. The old action should be gone, even if another invitation arrived.
- [ ] In the shop, return from a refreshed bundle or product list with Backspace. Check the current rank and subtab. Cancel a web prompt and check that the browser stays closed.

### Live checks for the renamed 37.2 build

- [ ] On Mac and Windows, open the new installer with a previous 37.2.3 build installed. Verify that the local update is offered and that checking for updates after installing 37.2 does not offer the previous 37.2.3 release again.

- [ ] With VoiceOver, the Mac system voice, a Windows screen reader and the Windows voice, tap either Control key during a long reading. Check that speech stops and the next selection speaks. Repeat during a prompt, in a text box and during a rank announcement. A tap must leave the prompt open. Holding Control must not repeatedly silence new speech.
- [ ] Open the Mac app from the mounted DMG and eject it after installation. Check a fresh Windows installation from the extracted ZIP. Confirm that F1 and F3 work on each.

### Live checks carried over from 37.2.2

These supplement the simulated tests. Check the two layouts separately on Mac, then the Windows build on a PC with a screen reader. Where older entries say Control for a game shortcut, use Option in Mac layout.

- [ ] With a friendly minion that has an available ability, select it with B. Use either Option key in Mac layout or either Control key in Windows layout with Space, Enter and keypad Enter. Check target selection and Backspace. Repeat with the other layout’s modifier and verify no activation, pickup or sale.
- [ ] On a Tavern question, try the disabled modifier with Enter, Tab, F3, F4, arrows and digits. Verify no focus change, confirmation or dismissal. A separate Control press can stop speech. Test releasing Option first in Control+Option+Tab with VoiceOver. Only a fresh Control shortcut in Windows layout should switch boards.
- [ ] Search, edit a deck name and reply to a friend. Check word shortcuts, reserved Enter and Escape, IME composition, AltGr, password protection, Command clipboard shortcuts on Mac and Control clipboard shortcuts on Windows.
- [ ] Shift+M marks an owned minion, prevents a sale and survives combat and a triple. Shift+M again removes the mark. Off that minion check your stats. Verify H, silent Battlegrounds E and ordinary end-turn E.
- [ ] Verify Shift+O during hero selection, tavern, combat and Duos. Check stale prompts, guide search versus Tavern filters, Tab targeting and a summoned or removed target. Confirm Duos readiness, statistics, teammate transitions and combat order.
- [ ] Check multi-select Discover, Assemble, Starship, Titan cancel, replacement hands, attack announcements and an extra hero power. Compare the Journal’s Journey choices, autoplay, event countdowns, account progress and XP bonuses with the game.
- [ ] Try Arena exit and Continue, dungeon loot with voice lines, heroic power, Mercenaries plan order, maps, Pit rating, friend list and chat history, cancellation from matchmaking, login queue and recovery from reconnect.
- [ ] Preview deck completion, golden upgrades, renown, chapter unlocks, reward choices, news and Shop quantities. Cancel at the confirmation step. Verify focus and balances. No purchase is needed.

### Changes after the original 37.2 release on 23 December

- [ ] The fixes of 27 December, in Battlegrounds: reroll a hero, then Enter chooses the new one. Press U and don't answer,
      wait for the fight, and press Enter first thing in the next turn: nothing is bought. Open Control+F or F3 when a fight
      begins: you still hear the fight, who you face and how it ended. L during a fight reads the places on the screen. Aim
      a Tavern spell: one line per press. With a type filter on, Tab skips what it hides. In Duos, S on your teammate's
      board reads their Deity's real numbers.
- [ ] Bob's tavern in an adventure (Dalaran Heist, Tombs of Terror), the first time after starting Hearthstone: its message
      is read, Enter closes it and the match starts. (TavernIntroPopup, hook match-tavern-intro)
- [ ] A dungeon run you lose says how many opponents you defeated, one you win "Adventure complete". Enter on a boss you
      can't fight yet says "Locked", and what the wing needs if it isn't open.
- [ ] A ranked match against a deck that returns or shuffles cards: what goes back to your opponent's hand or deck is only
      "card", and nothing is said about it there. What they reveal keeps its name. (MatchState.AsShown)
- [ ] The collection: add and remove a favorite hero, coin and card back, and a Battlegrounds board and strike from its
      details. Craft something. Press Enter on Heroes quickly after changing pages. (hooks cm-refused-…)
- [ ] Windows with NVDA: the first words after starting Hearthstone come from NVDA. (WindowsSpeech.Load)
- [ ] From the audit of 24 December: in the Journal, open Quests. You're on Daily at once; Tab and
      Shift+Tab switch between Daily and Weekly, Left and Right stop silently at a group's ends, Up and Down read a quest's
      lines, Backspace goes back to the Journal. Check a group without quests, and R, A and Enter on a quest.
- [ ] The main menu right after Hearthstone starts, also while an update of the game's data is still downloading, and with
      the Black Market open: what comes later is added and you stay on your item. (HubScreen.AddLateOffers)
- [ ] A match with Mug'Zee, or another card that gives a second Hero Power: you hear that you got one, Tab goes to it, and
      E asks about it. A hero card: "Your Hero Power became …" once. In Battlegrounds, Tab with a quest reward or a trinket
      that can be used. (MatchPlay.PowersBeside, MatchState.AddNewHeroPower)
- [ ] Duos: on your teammate's board press U, R or F, then Enter. Your gold and your tavern don't change; pinging their
      buttons still works. Then Shift+Semicolon to a pinged card, also right after coming back. (BattlegroundsPlay)
- [ ] Battlegrounds hero choice: Enter, Backspace, then a reroll reads the new hero. (HeroChoiceCard)
- [ ] The Arena's deck editor after an Underground loss: moves both ways work at once. (DraftScreen.Slots)
- [ ] The first mulligan's tutorial lines: a key ends the line being said and is answered. (SpeechQueue.SkipWaiting)
- [ ] After the next Hearthstone update, without installing anything: the mod loads, and Installation details in the app says
      "Game files ready" and how many hooks were skipped. Also after an install that was interrupted. (hsa-rewrite.sh)
- [ ] Windows, on a real PC: install over an older version, update from the app's menu, and start Hearthstone while the
      helper waits. The helper's log stays readable, and after an update it says "this script was updated". On a Hearthstone
      that's newer than the mod, installing goes through and leaves out what doesn't fit. (rewrite/windows/hsa-windows.ps1)
- [ ] In Ranked Wild, press H before the rope on each player's first two turns, then while
      the rope is out. Check the estimate or elapsed time, the exact countdown and focus.
      Read Bloodbloom in the starting hand and after the deal. Shadow Spell takes one Down.
- [ ] At maximum automatic attack speed, Tab into the hand and press Shift+F with multiple
      ready attackers. Check each attack lands once, including after a busy animation.
      Try Backspace before the first click and check no target click follows.
- [ ] In both installers, check the first launch and installed menu with and without a network.
      Check the menu opens before the update result and that a new release doesn't move focus.
      Open Installation details and Open logs. Return from editing messages and checking for
      updates. Check that the previous item stays selected. Cancel Remove with Enter.
- [ ] Check the version and build IDs with two downloads of the same version. Repair should
      keep the installed build. Cancel Install this build. Check a slow repair with VoiceOver
      and with a Windows screen reader. Confirm Repair is third in F3 and Escape, Mod options.
- [ ] Open a Mercenaries pack. With Enter, hear the reward even if you press Down during
      the animation. Check each coin count and owner, each portrait and each mercenary.
      Try several quick Space presses. Wait for the rewards and the continue prompt,
      then review all five with Left and Right. Check that the next pack starts hidden.
      Compare a regular pack, mass highlights and a catch-up pack. Check a coin notice too.
- [ ] In the Hearthstone tutorial, press Escape and choose Skip. Hear the question and Cancel.
      Check Enter on Cancel, Backspace and Escape. Each should return to play and leave Skip
      available again. Try this before and during Garrosh's opening prompt. On a replay where
      you intend to skip, choose Skip again, press Down and Enter and check the next screen.
- [ ] Open the game menu during Shift+F and during a single automatic attack. After closing it,
      check that no further clicks go through and that the mana key responds. If the game is
      still asking for a target, use Backspace to cancel it.
- [ ] Copy a Mercenaries party and hear “Your party has been copied!” once. Check that
      Create a new party offers the copied party. Copy a regular deck and hear “deck.”
- [ ] In Friendly Challenge, check Standard alone on an account without Wild and both formats
      after Wild unlocks. Check that Twist is absent there and from deck conversion. Open a
      Tavern Brawl deck in the collection, edit it and return to the brawl.
- [ ] In Change what the mod says, find the four Dungeon Run help messages under Adventures
      and solo modes. Check that a saved customization still works. Check deck reading, loot
      navigation and help in a solo run. Retired Duels and Twist messages should be absent.
- [ ] In both Friends and Remove Friends, let the selected entry disappear while the list is open.
      Try an unmatched letter, a detail key or Enter. Hear the new name before any action. Back
      should still exit, and a change elsewhere should leave you on the same friend.
- [ ] From a rating or status line in Friends or Profile, use Shift+Up and Shift+Down after
      a change. Check a shorter list of details when someone goes offline.
- [ ] With a friend's menu open, join or leave a Battlegrounds party or change leaders. Enter
      on the previous action should refresh the choices without sending anything. Also check
      a pending format choice and the private-party confirmation.
- [ ] Check Solos and Duos in lobby stats and at the end of the match. Switch the lobby mode
      and repeat the rating. Check a gain, no change and a loss. A loss should be read once
      as a decrease with a positive number. Check customized and silenced messages.
- [ ] In Friends and your own Profile, check that a Battlegrounds medal reads Solos or Duos
      before its rating, even when your lobby is in the other mode. Check that a regular rank
      and a friend's activity still read correctly. Check an offline friend and a hidden BattleTag.
- [ ] On Mac and Windows, press F3 then R outside a match. Repair should be the third item.
      Enter opens the app with Cancel selected first. Cancel and check focus returns to the game.
      Confirm a repair separately and check that the game closes normally and restarts with
      your speech settings intact. While searching for a match and during play, check that
      Enter on Repair leaves Hearthstone open. Also check Escape, Mod options.
- [ ] With debug logging on before a Duos Timewarp, finish first and then try finishing second.
      After both shops close, wait without moving, then browse a Timewarped card in hand and on
      the board. Note when the sound repeats. Compare the two shop closures, hovers, voice requests
      and sound activity in the log. Verify that turning debug logging off stops the trace.
- [ ] In Arena, cancel a hero with Backspace and immediately press Enter. The cancelled pick
      should stay unconfirmed. Check that a second Backspace cannot restart the cancellation.
      Move to another hero and confirm normally. Repeat for a hero power when available.
- [ ] In Battlegrounds, check P and W before and after earning a hero power quest reward. If you
      have a regular reward too, use Left and Right after W and Down for each card's details. Confirm
      that switching back to P keeps ordinary rewards separate. Check a second or replacement power.
- [ ] In Duos, compare Shift+P and Shift+W for both upcoming opponents. Switch boards through the
      portal and check P and W for your teammate. During combat verify the opponent on each board.
      Return to your own board and compare the reward names and completion status.
- [ ] In Battlegrounds, try P before and after buying a trinket with Marin's power. Check Down for
      details and Q for all trinkets. Compare an ordinary trinket and a second power, if available.
      If you use Unmasked Identity, check P for the new power and record what Q and the game show
      about the old trinket. Compare Shift+P while shopping and in combat. Try P through the Duos portal.
- [ ] Try letters in friend requests, recent players, My Decks and the deck picker. Check that C still
      opens the collection in the picker. Back out of Social, Journal and deck submenus and check focus.
- [ ] Change difficulty from a later zone. Check both a shared zone and a missing zone. Try Tab,
      Shift+Tab and letters in bounty and party lists. Back out of Delete party. In combat leave two
      abilities unchosen and check the names with E. Cancel and choose one, then check again.
- [ ] In a timed match, try H during the starting hand, a turn and play history. Compare Tab, Shift+Tab
      and Shift+Down in both histories. Try Enter before choosing a target, then Tab and Backspace.
- [ ] In Battlegrounds, H reads the clock while choosing a hero or recruiting. E stays silent.
      Both keep your place on the leaderboard and in a confirmation. H stays silent during combat.
- [ ] In Mercenaries PvP, try H while deploying, choosing an ability and selecting its target. Try it
      again when replacing a fallen mercenary and after E asks for confirmation. Check that H keeps
      your selection, sends no action and stays quiet during combat and in untimed bounties.
- [ ] Try Shift+Up at both ends and between cards while placing a minion or location and moving a
      Battlegrounds minion. Check the side, position and neighbors without committing the move.
- [ ] In the village, Tab on the Travel Point row goes to the next building. Return to Travel Point.
      Press Enter then immediately Tab, and repeat with Shift+Tab. Listen for the new difficulty
      and zone without hearing a different building. Try with a slow load and after closing with
      Backspace. Change difficulty and back after a preview. Enter should preview again.
- [ ] In Mercenaries, use Tab or Shift+Tab at the Travel Point. Open the same zone on Normal and Heroic.
      Check that the first Enter reads the correct zone and difficulty and the second opens a board
      announcing both. Try a locked zone and, if available, Mythic. If asked to retry, check that the
      next Enter previews the selection again before you can travel. (Mercenaries/MercenariesTravel.cs)
- [ ] Set automatic attacks to the fastest speed. Try Shift+F with more than one ready minion, including
      one with Windfury. Check that each legal attack happens once and Backspace stops the remaining
      attacks. If a response is delayed, confirm nothing repeats on the same move or next turn. (Match)
- [ ] In Battlegrounds, use Space on a minion. Try both ends and a middle position with arrows and a
      number. Confirm with Enter or Space, check the actual order with B, and try Backspace to cancel.
      Repeat while the board changes. Verify that the spoken neighbours match the new order. (Battlegrounds, Match)
- [ ] In a match, place a minion and location on empty and occupied boards. For a card that can go on
      either side, switch sides and check its final position. Repeat in a window. (Match, Hooks/DropHooks)
- [ ] On Mac, Command+Enter must leave an ordinary confirmation open. Try both keyboard layouts, then
      check Command+C in history with the Mac layout. In each message editor, find the text box help
      and verify that its keys belong to that system. (Core/KeyBinding, rewrite/app, rewrite/windows)
- [ ] On a first Windows installation with settings from Hearthstone Access, check that speech in the
      background and battle log preferences carried over. A later update must keep your Maccess settings.
      Check VoiceOver on Mac and screen reader output and the system voice on Windows. (Ui/StoredOptions, Platform)
- [ ] On Windows, keep the installed message editor open during an update. Close it when asked. After the
      helper retries, reopen the editor and check the text box help and installer version. (rewrite/windows)

### Original 37.2 release on 23 December

- [ ] Read chat history with two different people. Try Shift+Down, interrupt with an arrow, then check the
      selected message and reply recipient. Cancel the reply and open the Journal. Check that Escape leaves
      history before closing the screen under it. Close the friends list from the keyboard. (Screens/Social, Ui)
- [ ] Choose a second Mercenaries party for deletion, cancel and verify the name on the next prompt. Cancel
      again. Try opening a party twice while it loads. (Mercenaries)
- [ ] In My Decks, change cards after a page refresh. Check the spoken name against the card opened. Search,
      clear the filter, switch tabs, open Crafting, read both dust amounts and back out. (Screens/Collection, Data)
- [ ] In Arena, select a hero, cancel and choose again. In a redraft, wait for the slots, move a card, then
      move it back. In Battlegrounds, check a timewarp choice and a Duos choice. (Screens/Arena, Battlegrounds)
- [ ] Read incomplete and completed reward previews, back out of an offer and cancel opening several packs.
      Check that changing screens does not bring back the previous selection. (Screens/Journal, Shop, Packs)
- [ ] Check installer focus and progress with VoiceOver on Mac and NVDA on Windows, including large text,
      Escape, a failed update and an unsaved message set. (rewrite/app, rewrite/windows)

## Try these first

The parts used most, where a fault would stop you playing:

- [ ] Starting Hearthstone: login popups, quests, news, then the main menu (Screens/Popups, Screens/Journal/QuestPopups,
      Screens/Dialogs, Screens/MainMenu/HubScreen)
- [ ] Play: choosing a deck, the format, finding an opponent, cancelling (Screens/MainMenu/DeckPickerScreen, DeckMenu,
      FormatPickerPopup, Screens/Popups/TransitionPopups)
- [ ] A whole ranked or casual match: the mulligan, playing cards (a minion at the left, the middle and the right, a
      spell with a target, a weapon), attacking, the hero power, choices and Discover, trading, ending the turn, what
      the opponent does (Match)
- [ ] The end of the match: rank stars, hero experience, rewards, back to the menu (Match/EndScreen, Screens/EndOfGame,
      Hooks/EndScreenHooks)
- [ ] With a pet in the deck: its experience after the match ("C'Thun gained 120 experience", "C'Thun has reached Level
      2") and its new skin's scroll (new on 19 December; Hooks/EndScreenHooks)
- [ ] A whole Battlegrounds game: choosing a hero, buying, selling, moving, refreshing, freezing, upgrading, combat, the
      leaderboard, the end (Battlegrounds)
- [ ] The options and the mod options (Escape, F3), with its Speech and Logs sections; the game's Privacy and Other
      menus, Credits and the signature cards' setting (new on 18 December; Screens/Options/OtherMenus, CreditsScreen)

- [ ] Updating from Rewrite 0.4.1 to Hearthstone Maccess 37.2, by itself, from the mod options and from the app: "The mod
      has a new name: Hearthstone Maccess" once at the first start, your settings and changed messages still there, the
      app under its new name in the Accessibility folder; Repair says "repaired" (new on 23 December;
      app/src/main/launch.sh, windows/hsa-windows.ps1, AccessBehaviour)
- [ ] The voice (mod options, Speech), without a screen reader or with Shift+F9: a voice from the list, a letter, another
      language, "Default voice", reset; the choice is still there after a restart; Shift+F11 and Shift+F12 as before (new
      on 23 December; Platform/MacVoices, Screens/Options/SpeechSection). On Windows: the same for the Windows voice,
      voices of both kinds ("David", "David Desktop"), headphones plugged in while playing, and a screen reader started
      and quit (Platform/WindowsVoice, WindowsSpeech)
- [ ] The sliders in Speech: Enter on "Speed", "Volume" or "Pitch", then Left, Right, Home and End, each heard in the new
      voice, and Enter or Backspace when done. With VoiceOver, "Wait for VoiceOver": Left makes the pauses shorter, Right
      longer (new on 23 December; Core/UiMenu.AddSlider, SpeechSection). The game's own sound options use the
      same slider now (SoundOptionsPopup)
- [ ] The Mac's own keys: Option+F in the guide and the collection, with nothing typed into the box by it,
      also when it's held; Option with the arrows in a list, a menu, a card with a second page and the journal; Option+Tab
      in Duos, Option+Up and Option+Down for the side of the board, Option+Return or Option+Space on a minion in the
      Tavern; Command+C on a message in the chat history; F1 names these keys. With verbose logging enabled look for "key Option+Left (Home)". Then
      "Keyboard layout" in the mod options, and the Control keys (new on 23 December; Core/Keys.KeyPress.ForLayout,
      Ui/TextBoxKeys)
- [ ] The game speed against the computer: F12 at the top says "Game speed 10, the fastest"; on a Mac Option+F11 goes down
      and Option+F12 up (new on 23 December; Ui/GameSpeed)
- [ ] Home and End in the game menu, the options, the mod options, a list to choose from, a dialog, a volume slider and the
      play history (new on 22 December; Ui/Controls, Match/PlayHistory)

### Changes across screens in the original 37.2 release

- [ ] Up at the top of a dialog says its message again, then the button you're on: "Are you sure?", an invite, an error, the
      game's news, a reward chest, a banner, the shop's question before you pay. F1 tells it (new on 23 December;
      Ui/Controls/SpokenPopup, Screens/Dialogs)
- [ ] When the opponent loses the connection: "Match paused" and the time they have left, Up says the time as it is by then,
      and the match goes on when they're back (new on 23 December; Screens/Dialogs/AlertDialogs)
- [ ] The main menu: Enter on "Game Menu" and "Social Menu" opens them; when they close, and after the journal, you're on the
      item you were on. In the modes menu S, T and M (new on 23 December; Screens/MainMenu/HubScreen, GameModesScreen)
- [ ] Down after the last line of a card goes on to its related cards, Page Down goes to them at once: see the lines under
      "In a match", "Battlegrounds" and the others (new on 23 December; Match/RelatedCards)

## In a match (Match)

- [ ] Placing a minion between others, moving a card back to the hand, trading and preparing cards (Pointer,
      Hooks/DropHooks)
- [ ] Targets: spells, battlecries, hero powers, weapons; Backspace to cancel (MatchPlay)
- [ ] Choices: Discover, Choose One, custom banners, rerolls, questlines (ChoiceBanner, CardItem)
- [ ] Starships: your pieces and launching, your opponent's (StarshipPopup)
- [ ] Assembled cards (AssemblePopup)
- [ ] Secrets, quests and side quests with their progress, enchantments with a countdown (MatchCard, CardItem)
- [ ] The opponent's kept cards in the mulligan (OpponentMulligan), the play history (PlayHistory)
- [ ] The coin, who goes first, emotes and muting, the turn timer, the game's status line (MatchPlay, Hooks/DetailHooks)
- [ ] The Mark of Evil marks with your mana, the Nature Imbue count on the hero power (new on 18 December; MatchPlay,
      CardItem)
- [ ] Spectating a friend; leaving and coming back to a match (MatchPlay)
- [ ] A 2v2 brawl: your ally's board, sending cards, choosing together (MatchPlay)
- [ ] The Lich King's victory screens (IccFinale)
- [ ] Related cards: a colossal minion's parts in your hand, a Titan's and an Old God's abilities ("Ability: ...", and
      "locked" once it's used), C'Thun's cards; not for the cards of a Discover (new on 23 December; RelatedCards)
- [ ] The play history open in your own turn: B, C, A or E closes it and does its job, Y goes to the newest play; Enter,
      Space and the numbers play nothing (new on 23 December; MatchKeys)
- [ ] The game board (Shift+B): the things in each corner by name, Tab from corner to corner, Enter clicks them with the
      game's sound, a number picks one of several, a letter you play with closes the list; also in the opponent's turn
      and in Mercenaries (new on 22 December; BoardBrowser, BoardThings)
- [ ] Your pet: petting (Enter again and again), a treat, its toy with a quick press and with Enter held, "ready to level
      up", the opponent's pet getting angry (new on 22 December; PetPlay, PetToys). The ten toys: King Krush and Ysera
      (plush toys), Rabbit'ath (a dagger), Arfus (a sword to fetch), Hogger (a training dummy), Deathling (a bag of
      toys), C'Thun (a raid), Q'onzu (a toy to throw), Mr. Bigglesworth (yarn), N'Zoth (fishing)

## Battlegrounds

- [ ] The lobby: play, solo or Duos, your stats, the party (BattlegroundsScreen, PartyPopup)
- [ ] Two friends who invite each other at the same moment, one with the lobby still loading: theirs is on the screen, Accept
      takes you into their party, and afterwards either of you can invite the other again. Best if both have the new version
      (fixed on 23 December; Screens/Social/PartyInvites)
- [ ] Swapping players in a Duos party of three or more, as its leader: "See party", Space on a player, someone of another
      team or an empty place, Enter. The teams it says are the ones the next match has, and your friends hear "Your teammate
      is now ...". Also with a player who's invited but hasn't joined yet (new in 37.2; PartyPopup, PartyTeams)
- [ ] Back in the lobby after a Duos match with swapped teams: "See party" has the same teams, for the leader and for the
      others, nothing is said about them, and the next match has them too. After a match in which someone left the party,
      the leader hears "The teams have changed" and the teams (new in 37.2; PartyTeams)
- [ ] Open the Guide with Shift+O. Move between Cards, Tab, Tier and Type with Up and Down. Change type with Tab and Shift+Tab. Check tier filters, search, golden versions and related cards. Check that the lists stop at either end (MinionPoolBrowser).
- [ ] Down after the last line of a card: Secret Deity reads the Deity with its attack and health by now; a trinket or a
      portrait its minion; a minion that gets you a spell, that spell; a "Power of" spell the hero power. Also while you
      choose a hero, in the guide and on the leaderboard (new on 23 December; RelatedCards)
- [ ] O with Aberrations in the game: the Deity they awaken, with its text; at the start of the hero choice only its name;
      the types are said there even if they come late (new on 23 December; BattlegroundsPlay)
- [ ] With the guide or the leaderboard open while you shop: C, B or G closes it and does its job. H reads the time and
      leaves it open. E is silent.
- [ ] Which types the Tavern shows. Use Option+F in Mac layout or Control+F in Windows layout.
- [ ] Cards that become cheaper in the tavern (Hostile Haggler, Crooked Banker): "now costs 2 gold"; the price on the
      card and as it arrives; cards bought with health say health (new on 22 December; TavernPrices)
- [ ] The leaderboard: hero power, quest reward, trinkets and buddy after a player's last fights, also of both Duos
      partners; Shift+P, Shift+W and Shift+Q while you shop (new on 22 December; PlayerPowers, BattlegroundsPlay)
- [ ] The leaderboard during a fight: L, N or M, then the arrows, while minions attack; G, B or F still read cards and
      close it; Backspace closes it; when the tavern opens, G and B work at once. F1 in a fight, and on the leaderboard
      (new in 37.2; BattlegroundsLeaderboard, BattlegroundsPlay)
- [ ] Mod options, Announcements: zone names said but not whose board, your Duos teammate's news skipped, missed lines
      skipped when you come back to the game (new on 22 December; Screens/Options/ModOptionsPopup)
- [ ] Trinkets, quests, buddies, dark gifts, tavern spells (BattlegroundsPlay, BattlegroundsCard)
- [ ] Your place and rating after a game
- [ ] Your emotes (Space on your hero), and hearing the others' (new on 18 December; BattlegroundsPlay)
- [ ] An attack with Rally or "whenever this attacks" (Monstrous Macaw, Roadboar) is said once, not twice (fixed on 18
      December; Match/PlayNarration)
- [ ] Duos: your teammate's board, what they do, their choices, pings, passing a card, muting (TeammateBoard,
      TeammateActivity)
- [ ] Muting: Space on Bob (T in the tavern) or on the opponent in a fight (F) gives the game's mute buttons: Mute All,
      in Duos Mute Opponents and Mute Teammate; Enter, then the same again says Unmute (new on 19 December;
      BattlegroundsPlay, MatchPlay)
- [ ] The fight before a timewarped tavern: G, F and B read both boards, and the enemies are your opponent's, not your
      bartender's (fixed on 19 December; BattlegroundsGame.IsShopPhase)
- [ ] Duos with zone names skipped in the mod options: switching boards says nothing; with them said, "Teammate's board"
      and "Your board" (fixed on 19 December; BattlegroundsPlay)
- [ ] With Aberrations in the lobby, Secret Deity in your secrets: its name, its text, "Spell"; no blank line, "0 gold"
      or "Tier 0". A tavern spell in your hand still says its gold and tier (fixed on 21 December; BattlegroundsCard,
      CardItem)
- [ ] The board (Shift+B): the tavern's four corners knock; your pet with its treat and toy in the tavern and in a fight;
      the opponent's pet in a fight; in Duos your teammate's board and pet, and the list closing when you switch boards
      (new on 22 December; BoardThings, PetPlay)
- [ ] The Battlegrounds tutorial (Screens/Tutorial/BattlegroundsTutorial)

- [ ] A Timewarp on your teammate's board, and while you watch: "Timewarp", G reads what's for sale without Tab, A their
      chronum, F1; in your own, Tab goes through what you can buy (new on 22 December; TeammateBoard, BattlegroundsPlay)
- [ ] Tarecgosa back after a fight: only what's new is said as gained (fixed on 23 December; BattlegroundsCardEffects)

## The collection, decks and packs (Screens/Collection, Screens/Packs)

- [ ] Browsing cards, searching, the set filter, the mana filter
- [ ] A new deck: the class, a recommended deck, your own; editing, renaming, copying, deleting; a deck code
- [ ] In My Decks, choose Edit deck, New Deck and Delete deck when available. In the delete list,
      select the second deck and cancel the confirmation. Check focus before pressing Enter again. (CollectionScreen)
- [ ] Related cards with Down in the collection, a deck, a draft and opened packs: a colossal minion's parts, a Titan's
      abilities, what's inside E.T.C. and Zilliax; Page Down still turns the collection's page (new on 23 December;
      Match/RelatedCards)
- [ ] Tab and Shift+Tab through the decks, the classes and the formats, round at the ends (new on 23 December;
      Ui/Controls/HorizontalMenu)
- [ ] Renaming a deck: a few letters, then Escape: the old name is said, and it's still the name in the list of decks (fixed
      in 37.2; CollectionScreen)
- [ ] Crafting and disenchanting: what it costs, why it can't be done; disenchanting every extra card
- [ ] Hero skins, card backs, coins; Battlegrounds hero skins, bartenders and strikes
- [ ] Pets in both collections: their details, levels and skins, a favourite pet and skin, a pet you don't own, a pet in
      a deck; Battlegrounds boards, and emotes with your emote deck (new on 18 December; Screens/Collection/PetPopups,
      BaconDetailsPopup, BoardAndEmoteItems)
- [ ] A deck's own hero, card back, coin and pet from the edit-deck menu: Choose (Enter gives one to the deck), Random,
      Favorites Only; Backspace back to the deck on the same line; Add cards still shows cards after (new on
      19 December; Screens/Collection/DeckCosmetics)
- [ ] Trial cards, extra copies to exchange, loaner decks (Screens/MainMenu/LoanerDecksScreen)
- [ ] Opening one pack, many at once, catch-up packs, packs that are locked

## The shop (Screens/Shop)

- [ ] Open a ranked bundle such as a Signature bundle. Backspace from rank 1 should return to the same shop item.
      Reopen it, enter the first rank and highlight its price without confirming. Backspace should return to the ranks.
      Highlight a locked rank and press Backspace again. Check that the shop reads the same item once.
- [ ] The tabs and sections; a product and its variants; how many packs
- [ ] Buying with gold (then what's left), with Runestones; why something can't be bought. Real money is never offered
- [ ] Mini-sets and decks with their cards
- [ ] An adventure's wings or whole adventure; the Black Market; Darkmoon Faire Treasures
- [ ] A product of the Battle.net web shop, such as a free gift: Enter asks "Open Browser" first; Cancel stays (new on
      19 December; ShopPopup.OpenProduct)

## The journal and rewards (Screens/Journal)

- [ ] Opening it from the main menu and from the Battlegrounds lobby
- [ ] The Battlegrounds journal with no Battlegrounds quests: Quests says "You don't have any quests." and nothing more,
      and Down goes on from Quests (fixed on 21 December; JournalScreen.Quests)
- [ ] Daily and weekly quests, rerolling, abandoning; the special event with its letter, quests and own rewards track
- [ ] Daily and Weekly each open their own list. Press Enter to check available actions. Try Go to on
      an event quest with a destination. Check the R and A shortcuts. (JournalScreen.Quests)
- [ ] The rewards track: claiming one, claiming with a choice, the new player's track
- [ ] "Claim n rewards" with several: how far it is, then one list with Left and Right; Backspace in the middle; nothing
      comes again at the next login (new on 22 December; JournalScreen.Collect, RewardCollector). Three on the
      Battlegrounds track: played on 23 December, all right
- [ ] "Browse rewards" on the season's, the Battlegrounds, an event's and the new player's track: Left and Right, Page
      Down, Enter claims, Backspace back to the menu (new on 22 December; TrackReward, JournalScreen.Rewards). Left,
      Right, Home and Backspace on the season's and the Battlegrounds track: played on 23 December. Past level 100,
      "Bonus Rewards" says "Claimed up to level 112" (changed on 23 December)
- [ ] "Claim n achievements", first in the achievement categories while there are any (new on 22 December;
      JournalScreen.Achievements)
- [ ] Achievements: claiming, with a choice of rewards; the tavern guide
- [ ] A reward scroll, a reward shown by itself, reward boxes, a rewards track that ended
- [ ] Rewards that are a pet, a pet's skin, random cards (the Arena's prizes), a knockout prize (new on 19 December;
      RewardModelItem)

## The Arena (Screens/Arena)

- [ ] Starting a run with gold or a ticket; normal and Underground
- [ ] The draft: the hero, the cards, the package that comes with a legendary card; your deck so far
- [ ] Redrafting after an Underground loss, editing the deck
- [ ] The end of a run: the chest, retiring

## Adventures and brawls (Screens/Adventure, Screens/Brawl)

- [ ] A letter in the list of adventures goes to the next one that starts with it; Tab in the chapters and the practice
      opponents (new on 23 December; AdventureScreen, Core/Letters)
- [ ] The list of adventures; practice with its opponents. Every adventure the game lists is back since 0.4.1, with
      Ashes of Outland's Story and Challenge Missions after its Prologue, and a locked mode's words (Screens/Adventure/
      AdventureScreen)
- [ ] The older adventures (Naxxramas, Blackrock Mountain, the League of Explorers, Karazhan): the boss list, Class
      Challenges, Heroic; after a chapter's last boss, the big chest, then "Class Challenges Unlocked" read in the game's
      words, and Enter closes it (Hooks/AdventureHooks adv-wing-chest, Screens/Journal/RewardPopup). The League of
      Explorers' staff, after its first three chapters, is waited on as the game does: if the boss list stays silent
      after it, that's the place
- [ ] The Puzzle Lab: each puzzle's opening panel (name, goal, "Current progress is 3 out of 8", Confirm), the puzzle
      in your secret zone, Restart from the game menu (Match/PuzzleIntroPopup)
- [ ] The Witchwood's Final Challenge: the mission, "Completed", Enter starts it, Backspace (Screens/Adventure/
      BonusChallengeScreen)
- [ ] Anomaly Mode in the Dalaran Heist and the Tombs of Terror: the checkbox on a chapter, locked and unavailable
      chapters, the anomaly in the run's deck (Screens/Adventure/AdventureBookScreen)
- [ ] A dungeon run's hero in Kobolds & Catacombs, the Witchwood and Rastakhan's Rumble: the heroes under the
      adventure's name, Enter, then Enter to start; Backspace back to the run (Screens/MainMenu/DeckPickerScreen)
- [ ] Against the computer, Space on the opponent's hero: "You can't squelch this opponent." (Match/MatchPlay)
- [ ] Book adventures: chapters, missions, guest heroes (Screens/MainMenu/GuestHeroScreen). Book of Heroes tried on 18
      December (hero picker, Faelin's prologue, Valeera's first mission); its fixes (a first turn with no banner, the run
      screen read once around voice lines) not tried yet
- [ ] Dungeon runs: a shrine or a starting choice, the next opponent, loot, your deck, the run's end. Rastakhan's Rumble
      above all
- [ ] Tavern Brawl: the description, a deck for it, playing with a friend; a brawl played in runs, with its entry screen
      and rewards

## Friends (Screens/Social)

- [ ] The social menu: friends, requests, recent players, your profile, adding and removing a friend, and the friends
      list order (its last item)
- [ ] A letter in the list of friends goes to the next name that starts with it, also when you remove a friend (new on 23
      December; FriendsPopup, Core/Letters)
- [ ] Recruit A Friend: your recruits, the rewards, the link to share, how it works (new on 18 December;
      Screens/Social/RecruitFriendPopup)
- [ ] Challenging a friend, being challenged, sharing decks, the brawl with a friend; spectating
- [ ] Whispers: reading and answering
- [ ] Sending a whisper, then Backspace or an arrow at once: the key works straight away, not after about two seconds;
      the same after a collection search, renaming a deck or adding a friend (fixed on 21 December; Ui.HandleKeyboardInput)
- [ ] A text box's keys: by word (Option on a Mac, Control on Windows), selecting with Shift, deleting a word, undo and
      redo, copy, cut and paste, F1; a box that opens with text in it says it's selected (new on 22 December;
      Ui/TextBoxKeys, Ui/TextBoxEcho)

- [ ] Open chat history with Shift+Y in the menus and in a match. Check that the newest message is selected.
      Move with Up and Down. Home goes to the oldest message and End to the newest. From an older message,
      press Shift+Down to read to the end. Enter replies. Copy with Command+C or Option+C
      in Mac layout and Control+C in Windows layout. Backspace or Escape closes history. A choice that appeared
      underneath should be read when history closes (new on 22 December, Screens/Social/ChatHistory).
- [ ] Reply with Enter from Shift+Y, send the message, reopen history and close it with Backspace. In the Journal,
      arrow through Weekly quests and the Rewards Track. Only the Journal should speak. Repeat after cancelling a reply
      with Escape. Open a new text box and check that typing and arrow keys still speak (Ui/TextBoxKeys).
- [ ] With VoiceOver waiting off and then on, type a made-up phrase. Check the local log and the F3 bug report preview
      for typed letters and the phrase. Neither should appear. Check that a log from before privacy marker 5 stays out
      of the report. Do not post the test report (Platform/MacSpeech, LogPrivacy).

## Mercenaries (Mercenaries)

- [ ] The village and its buildings: workshop, Campfire, Training Grounds, Convert Renown, the Fighting Pit
- [ ] The Campfire's Mercenary Tasks (new on 18 December; MercenariesTaskBoard): the first place in the Campfire, Enter
      opens it (the tutorial's "View your personal tasks" is then done), Backspace goes back to the visitors; claim a
      finished task in the middle of a mercenary's chain, close the rewards, and the chain's next task is read; a later
      task says "locked"; on the bounty map, the task list stop opens the same tabs. To check with sighted help: does
      the game show Abandon on a mercenary's own task? (The mod offers only Claim there.)
- [ ] The Mercenaries names in the game's words (Campfire, party, Crafting, Fighting Pit, Pick a Visitor, the treasure
      titles): each where it used to be (new on 18 December)
- [ ] The Campfire's empty places ("New Story Visitor Coming Soon", "New Visitor Tomorrow"), a task's number in its
      chain, a timed event's end (new on 18 December; MercenariesTaskBoard)
- [ ] The Travel Point, the bounty board, choosing a party; the Boss Rush help, and the Renown Treasures help in a
      mercenary's details (new on 18 December; MercenariesTutorialPopups, MercenariesTravel)
- [ ] A bounty: the map, battles (abilities, targets, speed), treasures, visitors, the end of the run
- [ ] The Tavern's Mercenary Collection: mercenaries, abilities, equipment, parties, Crafting; a mercenary's portraits
      (new on 18 December; MercenariesCollectionScreen)
- [ ] The Tavern's lists, Crafting and adding to a party: Left and Right say the name, Up and Down its lines, Tab and
      Shift+Tab the role, Control+F a search (a name, a search word, none); bounties and parties name first (new on
      19 December; MercenariesMenu, MercenariesCollectionScreen)
- [ ] PvP, a friendly match, and the tutorial
- [ ] A fight: each ability is said once, as it's used, not all of them as the round begins (fixed on 22 December;
      MatchHooks.RunTask, TaskListNarration.OnPowerTaskListRuns)
- [ ] A character talking in the village (a new building or task), also over the Workshop: nothing is said about a
      popup, and the keys go on working (fixed on 22 December; PopupWatch.Showing)
- [ ] A lost bounty: "Battle Spoils" with its rewards, Enter closes it, then "Bounty failed" and the bounties open;
      retiring gives "Battle Spoils" too. After a won one, Continue says "Loading" and the end isn't read again (new on
      22 December; MercenariesRewardPopup, MercenariesMapScreen)
- [ ] Rarer, as they come up: "Run Ended", and "Mercenary Maxed Out!" when a mercenary's last upgrade is done (new on 22
      December; MercenariesRewardPopup)
- [ ] The Travel Point, then the bounties: the village isn't read in between; claiming a task with two rewards: the
      Campfire is read once, after both (fixed on 22 December)

- [ ] Every list left and right, a thing's lines up and down, Tab for the kinds: the Training Grounds (roles), the
      Campfire (its two tabs), the Travel Point (difficulties), the bounties and the map, the Workshop, parties, equipment
      and portraits; Control+F in the Training Grounds and the Mercenary Tasks (new on 22 December; MercenariesMenu)
- [ ] A portrait or equipment: Enter equips it, Enter again gives it to the parties that have the mercenary, Shift+Enter in
      a party opens the mercenary's details for that party; the next fight has it (fixed on 22 December;
      MercenariesCollectionScreen)
- [ ] An anomaly chosen on the bounty map: its card is read, Enter goes on, and the map's list has it (fixed on 22 December;
      MercenariesMapScreen)
- [ ] A fight: beginning with the second or third mercenary keeps you there; Enter on the ability it will use takes it back;
      C goes to your bench while you choose; "Fatigue" when it goes on for too long (fixed on 22 December;
      MatchPlay.Mercenaries, MercenaryClicks)
- [ ] A mercenary's lines in a fight: after the last one the ability it has chosen and its equipment, your opponent's too; an
      ability that brings a minion says that minion's attack and health (new on 23 December; Match/RelatedCards)
- [ ] Watching a fight: "Command" and "Combat", what each mercenary will use, Enter on one reads its abilities (new on 22
      December; MatchPlay.Mercenaries)
- [ ] Keys for what Mercenaries doesn't have say nothing: A, D, W, and S, F and V while there's no secret or hero; O in
      any mode with no anomalies (changed on 22 December; MatchPlay.Mercenaries)
- [ ] A party open for editing: Up and Down through "Add a mercenary", "See party", "Rename", "Copy", "Delete" and "Done".
      In "See party", Left and Right, Enter takes one out, Shift+Enter opens their details, Backspace goes back to the
      menu. After the last free place is filled you're on "Done" (new on 23 December;
      MercenariesCollectionScreen)
- [ ] A party's "Rename", "Copy" and "Delete": the new name is said and still there
      after "Done" and after starting Hearthstone again; Escape keeps the old name; after "Copy", "Create a new party" offers
      the party, and "Yes" gives one with the same mercenaries; "Delete" asks, says which one is gone, and it stays gone
      (new in 37.2; MercenariesPartyOptions, MercenariesCollectionScreen)
- [ ] A friendly challenge: "Borrow Parties", your friend's answer, their parties, back to yours, and both ways round (new
      on 23 December; MercenariesFriendlyScreen)

## New players

- [ ] The first three fights and the screen between them (Screens/Tutorial)
- [ ] Skip Apprentice (the game menu, or the journal): "Are you sure?" with Skip and Cancel (new on 18 December;
      Screens/Dialogs/NewsDialogs)

## Never tried, because they can't be reached yet

- The page that turns Runestones into Arcane Orbs exists only in China (Screens/Shop/CurrencyConversionPopup).
- An event's featured cards at login (Screens/Dialogs/NewsDialogs, MultiPageReader): only when the game has such an
  event.

## Left out on purpose

- Developer and testing code of the old mod, and what it only did to the screen.
- The old mod's default of true for "friend invites are enabled": the game sets that from the account's privacy status.
