using HearthstoneAccess.Core;
using PegasusGame;
using System;
using System.Collections.Generic;

namespace HearthstoneAccess
{
    class TaskListNarration
    {
        private MatchState m_lastDescribedState;

        private bool m_blocked;

        private bool m_canSnapshot;

        private bool m_waitingForYourTurnBanner;

        // The turn the mod started itself, as the game showed no "Your turn" banner (StartTurnWithoutBanner)
        private int m_turnStartedWithoutBanner = -1;

        private List<string> m_descriptionsWaitingForTurnChange = new List<string>();

        private TAG_STEP m_prevStep;

        private bool m_gameOfficiallyStarted;

        private bool m_turnStarted;

        internal TurnClock Clock { get; private set; } = new TurnClock();

        private static TaskListNarration s_instance;

        // Battlegrounds
        private bool m_inBattlegroundsHeroAttackPhase;

        // Mercenaries: the ability being played, said once all of it has happened
        private readonly MercenariesActionNarration m_mercAction = new MercenariesActionNarration();
        // The Mercenaries abilities whose start was said (SayMercenariesAbilityStart): each play of one, once
        private readonly HashSet<PowerTaskList> m_mercStartsSaid = new HashSet<PowerTaskList>();

        // Hearthstone Duos (the 2v2 Tavern Brawl), see Follow2v2BoardSwap: the game the last described state is from,
        // whether that was your ally's, and your own board as it was when you went to your ally's
        private GameEntity m_describedGame;
        private bool m_describedAllysGame;
        private MatchState m_ownBoardWhenLeft;

        public static TaskListNarration Get()
        {
            if (s_instance == null)
            {
                InitInstance();
            }

            return s_instance;
        }

        private static void InitInstance()
        {
            if (MatchGame.IsPlayingBattlegrounds())
            {
                s_instance = new BattlegroundsNarration();
            }
            else
            {
                s_instance = new TaskListNarration();
            }
        }

        public void OnGameStart()
        {
            try
            {
                ModLog.Detail("PTL OnGameStart");

                m_lastDescribedState = null;
                m_describedGame = null;
                m_describedAllysGame = false;
                m_ownBoardWhenLeft = null;
                m_canSnapshot = false;
                m_waitingForYourTurnBanner = false;
                m_turnStartedWithoutBanner = -1;
                m_descriptionsWaitingForTurnChange.Clear();
                m_prevStep = TAG_STEP.INVALID;
                m_gameOfficiallyStarted = false;
                m_turnStarted = false;

                PlayNarration.Get().Reset();
                MatchState.Reset();
                BoardMarks.OnGameStart();
                m_mercAction.Reset();
                m_mercStartsSaid.Clear();
                Clock = new TurnClock();
                var state = GameState.Get();
                state?.RegisterTurnTimerUpdateListener(OnTurnTimerUpdate, state);
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
        }

        // The game has a list from the server. Usually well before it gets to it (OnPowerTaskListRuns), so nothing is
        // said yet.
        public void OnPowerTaskListStart(PowerTaskList taskList)
        {
            try
            {
                taskList.WhenEnded(OnPowerTaskListEnd);

                if (ModLog.DebugLogging)
                {
                    Network.HistBlockStart blockStart = taskList.GetBlockStart();
                    ModLog.Detail($">>> Starting PowerTaskList.Id: {taskList.GetId()}. BlockType: {blockStart?.BlockType}");
                }
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
        }

        // The game got to a list: its first task is about to run
        public void OnPowerTaskListRuns(PowerTaskList taskList)
        {
            if (GameState.Get().IsGameCreated())
            {
                SayMercenariesAbilityStart(taskList);
            }
        }

        // Mercenaries: an ability is said as soon as any part of it runs, before its animation (see
        // MercenariesActionNarration). Queued behind what's being said, without holding the game.
        private void SayMercenariesAbilityStart(PowerTaskList taskList)
        {
            if (!MercenariesWords.IsPlayingMercenaries() || !GameHasOfficiallyStarted())
            {
                return;
            }
            var origin = MercenariesActionNarration.AbilityOrigin(taskList);
            if (origin == null || !m_mercStartsSaid.Add(origin))
            {
                return;
            }
            var text = MercenariesActionNarration.StartSentence(origin);
            ModLog.Detail($"SPS Mercenaries ability starts: {text}");
            Ui.OutputAndWait(text, null, null);
            PlayHistory.Get().AddEntry(text);
        }

        public void OnPowerTaskListEnd(PowerTaskList taskList)
        {
            try
            {
                if (!GameState.Get().IsGameCreated())
                {
                    return;
                }
                if (ModLog.DebugLogging) ModLog.Detail($">>> Ending PowerTaskList. Id: {taskList.GetId()}.");
                Hooks.Guard("marked minions", BoardMarks.Look);
                ModLog.Detail("SPS blocking power processor");
                m_blocked = true;
                try
                {
                    SayMercenariesAbilityStart(taskList); // a list with no tasks never runs any
                }
                catch (Exception e)
                {
                    ModLog.Detail($"Mercenaries ability start failed: {e}");
                }

                var lines = new List<string>();

                var canDescribe = true;

                if (!GameHasOfficiallyStarted())
                {
                    canDescribe = false;
                }

                // Mercenaries: an ability is said in one sentence once all of it has happened
                // (MercenariesActionNarration). One whose end wasn't seen is said before anything after it.
                bool mercenaries = canDescribe && MercenariesWords.IsPlayingMercenaries();
                if (m_mercAction.Pending && !m_mercAction.Owns(taskList))
                {
                    var unfinishedState = m_mercAction.LatestState;
                    if (unfinishedState != null)
                    {
                        lines.AddRange(m_mercAction.Describe(taskList, m_lastDescribedState, unfinishedState, m_mercStartsSaid.Contains(m_mercAction.Origin)));
                        m_lastDescribedState = unfinishedState;
                    }
                    m_mercAction.Reset();
                }
                if (mercenaries && !m_mercAction.Pending && MercenariesActionNarration.IsAbilityPlay(taskList))
                {
                    m_mercAction.Start(taskList);
                }
                bool inMercAction = m_mercAction.Pending && m_mercAction.Owns(taskList);

                if (taskList.IsOrigin() && taskList.IsPlayBlock())
                {
                    var played = PlayNarration.Get().OnCardPlayed(taskList);
                    if (!inMercAction)
                    {
                        AddIfNotNull(lines, played);
                    }
                }
                else if (taskList.IsOrigin() && taskList.IsBlockType(HistoryBlock.Type.FATIGUE))
                {
                    ModLog.Detail("Fatigue");
                    AddIfNotNull(lines, PlayNarration.Get().OnFatigue(taskList));
                }
                else if (taskList.IsBlockType(HistoryBlock.Type.ATTACK) &&
                    (taskList.IsOrigin() || (MatchGame.IsPlayingBattlegrounds() && taskList.GetAttackType() == AttackType.REGULAR)))
                {
                    if (!inMercAction) // inside a Mercenaries ability its sentence says the attack
                    {
                        if (MatchGame.IsPlayingBattlegrounds())
                        {
                            // A late or missing LaunchAttack must still announce the attack. Combat filters out
                            // ordinary state changes below, so use the same once-per-attack path as the animation.
                            PlayNarration.Get().BattlegroundsOnAttack(taskList);
                        }
                        else
                        {
                            AddIfNotNull(lines, PlayNarration.Get().GetAttackText(taskList));
                        }
                        canDescribe = false;

                        if (PlayNarration.AttackParticipant(taskList, GAME_TAG.ATTACKING)?.IsHero() == true ||
                            PlayNarration.AttackParticipant(taskList, GAME_TAG.DEFENDING)?.IsHero() == true)
                        {
                            canDescribe = true; // Describe state when a Hero is involved as dmg taken is more important there
                        }
                        else if (mercenaries)
                        {
                            canDescribe = true; // Mercenaries has no heroes: the damage is the attack's result
                        }
                    }
                }

                if (taskList.IsOrigin() && taskList.IsTriggerBlock())
                {
                    AddIfNotNull(lines, PlayNarration.Get().OnCardTriggered(taskList));
                }

                var burnedCards = GetBurnedCards(taskList);
                if (burnedCards != null)
                {
                    lines.AddRange(PlayNarration.Get().OnCardsBurned(burnedCards, taskList));
                }

                // What changes in the tavern is always said
                SnapshotAndDescribeGameState(lines, taskList, canDescribe || BattlegroundsGame.IsShopPhase());
            }
            catch (Exception e)
            {
                m_blocked = false;
                ModLog.Error(e);
            }
        }

        // 2v2 Tavern Brawl: switching boards swaps in your ally's whole game, or yours again (MatchPlay.Track2v2Board).
        // The board before isn't compared with the board after: their cards would come out as dying, appearing or
        // turning into each other. Your ally's board starts fresh; back on yours, it's compared with how you left it,
        // so what happened there while you were away is said.
        private void Follow2v2BoardSwap()
        {
            var game = GameState.Get().GetGameEntity();
            if (game == m_describedGame)
            {
                return;
            }
            bool swapped = m_describedGame != null && m_lastDescribedState != null && GameMgr.Get().Is2v2Game();
            bool allys = MatchGame.IsAwayFromOwnBoardIn2v2();
            m_describedGame = game;
            if (!swapped)
            {
                m_describedAllysGame = allys;
                return;
            }
            if (!m_describedAllysGame)
            {
                m_ownBoardWhenLeft = m_lastDescribedState;
            }
            m_lastDescribedState = allys ? null : m_ownBoardWhenLeft;
            if (GameMgr.Get().IsSpectator())
            {
                // Spectating: there's no board of "yours" to come back to; the one shown is read fresh
                m_lastDescribedState = null;
                m_ownBoardWhenLeft = null;
            }
            if (!allys)
            {
                m_ownBoardWhenLeft = null;
            }
            m_describedAllysGame = allys;
            ModLog.Detail($"PTL 2v2 boards swapped: now {(allys ? "the ally's" : "your own")} board, compared with {(m_lastDescribedState == null ? "nothing" : "how you left it")}");
        }

        private bool GameHasOfficiallyStarted()
        {
            if (!GameState.Get().IsGameCreated())
            {
                return false;
            }

            if (m_gameOfficiallyStarted)
            {
                return true;
            }

            // Tutorial games (no mulligan) must all go through one initial MAIN_READY step before they start (or so it
            // seems)
            var step = GameState.Get().GetGameEntity().GetTag<TAG_STEP>(GAME_TAG.STEP);

            if (step == TAG_STEP.MAIN_READY)
            {
                m_gameOfficiallyStarted = true;
            }
            // Mercenaries has no mulligan and doesn't go through MAIN_READY: it has started once it's in its main steps
            else if (MercenariesWords.IsPlayingMercenaries() && step >= TAG_STEP.MAIN_BEGIN && step != TAG_STEP.FINAL_WRAPUP && step != TAG_STEP.FINAL_GAMEOVER)
            {
                m_gameOfficiallyStarted = true;
            }

            return m_gameOfficiallyStarted;
        }

        private static void AddIfNotNull(List<string> lines, string text)
        {
            if (text == null || text.Length == 0)
            {
                return;
            }

            lines.Add(text);
        }

        // Most task lists have no burns. Resolve each reported card in server order and
        // allocate the narration list only when the game still knows about a burned card.
        private static List<Entity> GetBurnedCards(PowerTaskList taskList)
        {
            List<Entity> cards = null;
            foreach (var task in taskList.GetTaskList())
            {
                if (!(task?.GetPower() is Network.HistMetaData burn) ||
                    burn.Type != Network.PowerType.META_DATA || burn.MetaType != HistoryMeta.Type.BURNED_CARD ||
                    burn.Info == null || burn.Info.Count == 0) continue;

                var game = GameState.Get();
                if (game == null) break;
                foreach (var id in burn.Info)
                {
                    var card = game.GetEntity(id);
                    if (card == null) continue;
                    if (cards == null) cards = new List<Entity>();
                    cards.Add(card);
                }
            }
            return cards;
        }

        private void WaitForTurnBanner(List<string> lines)
        {
            // Battlegrounds filters transient board changes. Its phase popups never consume a "Your turn" queue.
            if (lines.Count > 0 && !MatchGame.IsPlayingBattlegrounds())
            {
                m_descriptionsWaitingForTurnChange.AddRange(lines);
            }
            m_blocked = false;
        }

        private void SnapshotAndDescribeGameState(List<string> lines, PowerTaskList taskList, bool canDescribe = true)
        {
            ModLog.Detail($"PTL SnapshotAndDescribeGameState canDescribe={canDescribe}");

            var step = GameState.Get().GetGameEntity().GetTag<TAG_STEP>(GAME_TAG.STEP);

            if (step == TAG_STEP.MAIN_END)
            {
                ModLog.Detail($"PTL SnapshotAndDescribeGameState D1");

                if (step != m_prevStep)
                {
                    // Battlegrounds-specific stuff to narrate Hero attacks
                    m_inBattlegroundsHeroAttackPhase = false;
                    MatchPlay.Get().OnMainStepEnd();
                }

                if (m_prevStep != step && m_turnStarted)
                {
                    ModLog.Detail($"PTL SnapshotAndDescribeGameState D2");

                    if (!MatchGame.IsPlayingBattlegrounds())
                    {
                        lines.Add(CommonWords.GAMEPLAY_TURN_ENDED);
                    }

                    OnTurnEnded();
                    m_canSnapshot = true;
                }
            }
            else if (step == TAG_STEP.MAIN_READY) // Allow trigger effects to be described before turn-related stuff
            {
                lines.AddRange(OnTurnChange());
                ModLog.Detail($"PTL SnapshotAndDescribeGameState D3");
                m_canSnapshot = true;
            }
            else if (step == TAG_STEP.MAIN_START_TRIGGERS)
            {
                ModLog.Detail($"PTL SnapshotAndDescribeGameState D4");
                m_canSnapshot = true;
            }
            else if (step == TAG_STEP.MAIN_START)
            {
                ModLog.Detail($"PTL SnapshotAndDescribeGameState D5");
                m_canSnapshot = true;
            }
            else if (step == TAG_STEP.MAIN_ACTION && step != m_prevStep)
            {
                MatchPlay.Get().OnMainActionStep();
                StartTurnWithoutBanner();
            }
            else if (step == TAG_STEP.BEGIN_MULLIGAN)
            {
                ModLog.Detail($"PTL SnapshotAndDescribeGameState D6");
                m_canSnapshot = true;

                if (GameState.Get().IsFriendlySidePlayerTurn() && !m_turnStarted)
                {
                    // Start of game card (e.g. C'Thun) trigger during the mulligan and the banner comes first
                    m_waitingForYourTurnBanner = true;
                }
            }
            else if (m_prevStep == TAG_STEP.BEGIN_MULLIGAN && step != m_prevStep)
            {
                ModLog.Detail($"PTL SnapshotAndDescribeGameState D7");
                m_canSnapshot = false;
            }

            m_prevStep = step;

            if (m_lastDescribedState == null)
            {
                ModLog.Detail($"PTL SnapshotAndDescribeGameState D8");
                m_canSnapshot = true; // Start snapshotting after game starts due to tutorial stuff

                // Useful for e.g. handling reconnects in Battlegrounds
                MatchPlay.Get().OnFirstTaskListStart();
            }

            if (!m_canSnapshot)
            {
                ModLog.Detail($"PTL SnapshotAndDescribeGameState D9");

                if (!m_waitingForYourTurnBanner)
                {
                    ModLog.Detail($"PTL SnapshotAndDescribeGameState D10");
                    Output(lines);
                }
                else
                {
                    ModLog.Detail($"PTL SnapshotAndDescribeGameState D11");
                    WaitForTurnBanner(lines);
                }
                return;
            }

            Follow2v2BoardSwap();

            var newState = MatchState.GetCurrentState();

            // Mercenaries: a task list of the ability being played is said with the rest of the ability, once the last
            // one has ended (the state from before the ability is kept until then)
            if (m_mercAction.Pending && m_mercAction.Owns(taskList))
            {
                m_mercAction.Collect(taskList, lines, newState);
                if (!m_mercAction.IsLast(taskList))
                {
                    ModLog.Detail("PTL SnapshotAndDescribeGameState Mercenaries ability goes on");
                    m_blocked = false;
                    return;
                }
                lines = m_mercAction.Describe(taskList, m_lastDescribedState, newState, m_mercStartsSaid.Contains(m_mercAction.Origin));
                canDescribe = false; // the ability's sentence has the comparison in it
            }

            if (canDescribe)
            {
                ModLog.Detail($"PTL SnapshotAndDescribeGameState D12");
                try
                {
                    var description = MatchState.DescribeDiff(taskList, m_lastDescribedState, newState);

                    AddIfNotNull(lines, description);
                }
                catch (Exception e)
                {
                    // (The state is still brought up to date below, so the next comparison is right)
                    ModLog.Error(e);
                }
            }

            var prevState = m_lastDescribedState;
            m_lastDescribedState = newState;
            var canOutputStateDiff = CanOutputStateDiff(taskList, prevState, newState);

            if (canOutputStateDiff)
            {
                ModLog.Detail($"PTL SnapshotAndDescribeGameState D13");
                Output(lines);
            }
            else
            {
                ModLog.Detail($"PTL SnapshotAndDescribeGameState D14");
                WaitForTurnBanner(lines);
            }

            // Last, so it doesn't read out that your opponent's hero became Bartender Bob and the like before this
            OnNarrationEnd(taskList, prevState, newState, canOutputStateDiff);
        }

        private void OnNarrationEnd(PowerTaskList taskList, MatchState prevState, MatchState newState, bool hasOutputtedStateDiff)
        {
            // Battlegrounds follows these
            var opponentHeroChanged = MatchState.HasOpponentHeroChanged(prevState, newState);

            if (opponentHeroChanged)
            {
                MatchPlay.Get().OnOpponentHeroChanged();
            }

            var anyHeroGainedAtk = MatchState.HasAnyHeroGainedAtk(prevState, newState);

            if (anyHeroGainedAtk)
            {
                MatchPlay.Get().OnAnyHeroGainedAtk();
            }

            // Permanent effects during a Battlegrounds fight (Tarecgosa keeping what she gains)
            if (BattlegroundsGame.IsCombatPhase())
            {
                HandleNarrationEndForBattlegrounds(taskList, prevState, newState, hasOutputtedStateDiff);
            }
        }

        private void HandleNarrationEndForBattlegrounds(PowerTaskList taskList, MatchState prevState, MatchState newState, bool hasOutputtedStateDiff)
        {
            // (hasOutputtedStateDiff: the same state isn't described twice when both a trigger's card and its target
            // have permanent effects, like Tarecgosa gaining poison from SI:Sefin)
            var battlegroundsGameplay = MatchPlay.Get() as BattlegroundsPlay;

            if (battlegroundsGameplay.IsInCombatPhase() && !hasOutputtedStateDiff)
            {
                var lines = BattlegroundsCardEffects.GetTarecgosaDiffs(taskList, prevState, newState, battlegroundsGameplay.GetStateAtStartOfCombat());

                if (lines.Count > 0)
                {
                    Output(lines);
                }
            }
        }

        private bool CanOutputStateDiff(PowerTaskList taskList, MatchState prevState, MatchState newState)
        {
            // In Battlegrounds, everything is described while shopping and only what matters during a fight
            if (MatchGame.IsPlayingBattlegrounds())
            {
                return CanOutputStateDiffDuringBattlegrounds(taskList, prevState, newState);
            }

            return !m_waitingForYourTurnBanner;
        }

        private bool CanOutputStateDiffDuringBattlegrounds(PowerTaskList taskList, MatchState before, MatchState after)
        {
            if (GameState.Get().IsMulliganPhase())
            {
                // BG games start instantly for taskListDescriber
                return false;
            }

            if (MatchState.HasOpponentHeroChanged(before, after))
            {
                // Bartender Bob became X is sometimes delayed (i.e. after the recruit phase starts)
                // Need to disable this or else we'll describe the tavern, your battlefield, hero powers, etc.
                return false;
            }

            if (m_inBattlegroundsHeroAttackPhase)
            {
                if (MatchState.HasAnyHeroLostAtk(before, after))
                {
                    // Don't narrate attacks lost when the game ends. There's also a few edge cases when playing vs
                    // players where this would happen
                    return false;
                }

                if (MatchState.HasAnyHeroRecoveredHealth(before, after))
                {
                    // Kel'Thuzad (i.e. ghost/dead players) causes your opponent's Hero to recover health at the end of
                    // the combat phase due to recovering back to 0
                    return false;
                }

                // Output state as normal as soon as one Hero attacks to inform about attack, damage and narrate any
                // potential secrets (e.g. ice blocks) etc.
                return true;
            }

            if (MatchState.HasPlayerReceivedCards(before, after))
            {
                // Output any received cards for cases such as Avenge(x): draw something, buddy meters, etc.
                return true;
            }

            var battlegroundsGameplay = MatchPlay.Get() as BattlegroundsPlay;

            if (battlegroundsGameplay.IsInShopPhase())
            {
                return true;
            }
            else if (battlegroundsGameplay.IsInCombatPhase())
            {
                return BattlegroundsCardEffects.ShouldOutputStateDiff(taskList, before, after);
            }

            return false;
        }

        // The server can send a deadline without showing the rope. Keep it on
        // the turn the game delivered it for, including buffered turn updates.
        private void OnTurnTimerUpdate(TurnTimerUpdate update, object game)
        {
            var state = GameState.Get();
            if (state != null && ReferenceEquals(state, game) && update != null)
                Clock.SetDeadline(state.GetTurn(), update.GetEndTimestamp());
        }

        private List<string> OnTurnChange()
        {
            var ret = new List<string>();

            Clock.Begin(GameState.Get().GetTurn(), UnityEngine.Time.realtimeSinceStartup);
            if (m_turnStarted)
            {
                return ret;
            }

            m_turnStarted = true;

            if (GameState.Get().IsFriendlySidePlayerTurn())
            {
                m_waitingForYourTurnBanner = true;
            }
            else
            {
                if (!MatchGame.IsPlayingBattlegrounds())
                {
                    ret.Add(CommonWords.GAMEPLAY_OPPONENT_TURN);
                    DescribeInitialBoardStateIfNeeded(ret);
                }
            }

            return ret;
        }

        // Your turn starts with the game's "Your turn" banner, and what happens before it waits for it. The game shows
        // the banner only from its turn events (TurnStartManager, which holds back clicks until they've ended), and
        // some turns have none: the first turn of Faelin's prologue in the Book of Heroes (no mulligan starts them).
        // Once your turn has its main step with no turn events running, no banner is coming, so it starts here.
        private void StartTurnWithoutBanner()
        {
            var game = GameState.Get();
            if (!m_waitingForYourTurnBanner || !game.IsFriendlySidePlayerTurn() || game.IsTurnStartManagerBlockingInput()
                || MatchGame.IsPlayingBattlegrounds())
            {
                return;
            }
            ModLog.Info($"turn {game.GetTurn()}: the game shows no turn banner, so the turn starts without it");
            MatchPlay.Get().OnTurnStart();
            m_turnStartedWithoutBanner = game.GetTurn();
        }

        // A late banner must not announce a turn already reported by StartTurnWithoutBanner.
        internal void OnTurnStart(bool readMana)
        {
            if (m_turnStartedWithoutBanner == GameState.Get().GetTurn())
            {
                return;
            }
            m_waitingForYourTurnBanner = false;
            m_turnStarted = true;

            var descriptions = new List<string>();
            descriptions.Add(CommonWords.GAMEPLAY_YOUR_TURN);
            if (readMana)
            {
                descriptions.Add(Words.Format(WordKey.GAMEPLAY_PLAYER_TURN_START_READ_MANA, GameState.Get().GetFriendlySidePlayer().GetNumAvailableResources()));
            }
            DescribeInitialBoardStateIfNeeded(descriptions);
            descriptions.AddRange(m_descriptionsWaitingForTurnChange);
            m_descriptionsWaitingForTurnChange.Clear();

            Output(descriptions);
        }

        private static void DescribeInitialBoardStateIfNeeded(List<string> descriptions)
        {
            if (GameState.Get().GetTurn() != 1)
            {
                return;
            }

            // This is needed for some BoH such as Jaina 6 and Rexxar 3
            var friendlySideMinions = GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone().GetCards();
            if (friendlySideMinions.Count > 0)
            {
                var friendlySideMinionNames = EntityNames.GetNames(friendlySideMinions);
                descriptions.Add(Words.Format(WordKey.GAMEPLAY_SPECIAL_STARTING_PLAYER_BATTLEFIELD, friendlySideMinionNames));
            }

            var opposingSideMinions = GameState.Get().GetOpposingSidePlayer().GetBattlefieldZone().GetCards();
            if (opposingSideMinions.Count > 0)
            {
                var opposingSideMinionNames = EntityNames.GetNames(opposingSideMinions);
                descriptions.Add(Words.Format(WordKey.GAMEPLAY_SPECIAL_STARTING_OPPONENT_BATTLEFIELD, opposingSideMinionNames));
            }
        }

        private void Output(string text)
        {
            if (text == null || text.Length == 0)
            {
                ModLog.Detail("SPS Unblocking power processor");
                m_blocked = false;
                return;
            }

            ModLog.Detail($"SPS Describing blocked task list: {text}");
            Ui.OutputAndWait(text, OnOutputStart, OnOutputEnd);
            PlayHistory.Get().AddEntry(text);
        }

        private void Output(List<string> lines)
        {
            if (lines == null || lines.Count == 0)
            {
                ModLog.Detail("SPS Unblocking power processor");
                m_blocked = false;
            }
            else
            {
                Output(SpokenText.CombineLines(lines));
            }
        }

        internal void OnBattlegroundsHeroAttackPhase()
        {
            m_inBattlegroundsHeroAttackPhase = true;
        }

        internal void OnBattlegroundsHeroAttackPhaseEnd()
        {
            m_inBattlegroundsHeroAttackPhase = false;
        }

        private void OnOutputStart()
        {
        }

        private void OnOutputEnd()
        {
            ModLog.Detail("SPS Unblocking power processor");
            m_blocked = false;
        }

        public bool IsBusy()
        {
            return m_blocked;
        }

        #region Weapon stuff

        private void OnTurnEnded()
        {
            var curPlayer = GameState.Get().GetCurrentPlayer();
            var otherPlayer = GameState.Get().GetFirstOpponentPlayer(curPlayer);

            if (curPlayer.HasWeapon())
            {
                MatchState.MarkWeaponSheathed(curPlayer.GetHero());
            }

            if (otherPlayer.HasWeapon())
            {
                MatchState.MarkWeaponUnsheathed(otherPlayer.GetHero());
            }

            m_turnStarted = false;

            MatchPlay.Get().OnTurnEnded();
        }

        internal void OnReconnected()
        {
            ModLog.Detail("PTL OnReconnected");
            Clock = new TurnClock();
            m_gameOfficiallyStarted = true;
            m_turnStarted = true;
        }

        #endregion

        internal MatchState GetLastDescribedState()
        {
            return m_lastDescribedState;
        }
    }
}
