using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using HearthstoneAccess.Core;
using HearthstoneAccess.Platform;

namespace HearthstoneAccess
{
    // Reading and playing a Battlegrounds match: choosing a hero, Bob's Tavern, combat, and the teammate's side in Duos
    class BattlegroundsPlay : MatchPlay
    {
        private bool m_refreshingTavern;

        private bool m_freezingTavern;
        private bool m_unfreezingTavern;

        private bool m_upgradingTavern;

        private bool m_buyingDarkGift;

        private bool m_movingMinion;
        private bool m_movingMinionWaitingForHold; // Used to prevent "Sell?" while we wait for the minion to be held

        private bool m_buyingCard;
        private bool m_sellingMinion;

        private Entity m_cardToPass; // the one Space asked about (Duos)
        private bool m_viewingTeammatesBoard;

        private bool m_isShopPhase;
        private bool m_isCombatPhase;

        internal bool CombatResolved { get; private set; }

        private bool m_wasShopPhasePopupShown; // Used for reconnects

        private MatchState m_lastDescribedState; // Used for storing the state of the board (i.e. Entity clones) at the start of a combat phase

        private int m_numTeamsAlive; // Used for saying x players died at the start of recruit phase
        private int m_previousLimit;
        private int m_firstFighter;

        private UiList<BattlegroundsCard> m_teammatesChoiceCards;

        internal override void OnBattlegroundsCombatPhasePopupShown()
        {
            TimewarpAudio.Reset();
            CombatResolved = false;
            ResetStateBetweenPhases();
            SayNews(Words.Get(WordKey.BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE));
            if (m_typeFilterMenu != null)
            {
                CancelTypeFilter(); // left open, its list would have the next turn's keys without a word
            }
            StopReadingCard();
        }

        // The match goes on behind an open menu (the social menu, the options), so its phases are said whatever has the
        // keys, as a turn is in other matches. Not behind the end screen: the match is over then.
        private void SayNews(string text) => Ui.Output(GameState.Get().IsGameOver() ? this : null, text);

        private void OnBattlegroundsCombatPhaseStart()
        {
            if (m_isCombatPhase)
            {
                // Kel'Thuzad would read twice as Bob transforms into the real Hero first and into Kel'Thuzad afterwards
                return;
            }

            m_isCombatPhase = true;
            CombatResolved = false;
            m_lastDescribedState = TaskListNarration.Get().GetLastDescribedState();
            m_opponent = 0;
            m_fighter = 0;
            m_friendlyDue = -1f;
            m_combatAnnouncementDue = -1f;
            if (IsDuos) CheckDuoFighters();

            // Combat sometimes starts a moment before the game puts the opponent's board out. With no minions yet, who
            // you face is said when they're there, or after a second, or when the fight ends.
            var opposing = GameState.Get().GetOpposingSidePlayer();
            if (!IsOpponentDead(opposing) && opposing.GetBattlefieldZone().GetCardCount() == 0)
            {
                m_combatAnnouncementDue = Time.realtimeSinceStartup + 1f;
                return;
            }
            AnnounceCombatOpponent();
        }

        private float m_combatAnnouncementDue = -1f;
        private float m_friendlyDue = -1f;
        private int m_fighter, m_opponent;

        // A Duos switch can keep the same hero card. The name banners follow
        // the two combat player IDs, which change independently of each other.
        // Event 120 is the knockout sequence. Ignore boards being restored then.
        private void CheckDuoFighters()
        {
            var state = GameState.Get();
            if (CombatResolved || state.GetGameEntity().GetTag(GAME_TAG.MISSION_EVENT) == 120) return;
            var player = state.GetFriendlySidePlayer();
            int fighter = player.GetTag(GAME_TAG.BACON_CURRENT_COMBAT_PLAYER_ID);
            if (fighter == 0) fighter = player.GetPlayerId();
            if (fighter != m_fighter)
            {
                m_fighter = fighter;
                m_friendlyDue = Time.realtimeSinceStartup + 1f;
            }
            int current = state.GetOpposingSidePlayer().GetTag(GAME_TAG.BACON_CURRENT_COMBAT_PLAYER_ID);
            if (current <= 0 && m_opponent == 0) current = player.GetTag(GAME_TAG.NEXT_OPPONENT_PLAYER_ID);
            if (current > 0 && current != m_opponent)
            {
                if (m_opponent != 0)
                {
                    if (BattlegroundsLeaderboard.IsReadingCards) BattlegroundsLeaderboard.Close();
                    m_combatAnnouncementDue = Time.realtimeSinceStartup + 1f;
                }
                m_opponent = current;
            }
        }

        private void AnnounceDuoFighter(bool now)
        {
            if (m_friendlyDue < 0f) return;
            var state = GameState.Get();
            int count = state.GetFriendlySidePlayer().GetBattlefieldZone().GetCardCount();
            if (!now && count == 0 && Time.realtimeSinceStartup < m_friendlyDue) return;
            m_friendlyDue = -1f;
            SayNews(m_fighter == state.GetFriendlyPlayerId()
                ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_YOU_FIGHT", "You fight now with {0} |4(minion,minions)", count)
                : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PARTNER_FIGHTS", "{0} fights now with {1} |4(minion,minions)", state.GetGameEntity().GetBestNameForPlayer(m_fighter), count));
        }

        // Says who you face, once their board is out (see OnBattlegroundsCombatPhaseStart)
        private void AnnounceWaitingCombatOpponent(bool now)
        {
            if (m_isCombatPhase && IsDuos)
            {
                if (!now) CheckDuoFighters();
                AnnounceDuoFighter(now);
            }
            if (m_combatAnnouncementDue < 0f)
            {
                return;
            }
            if (!m_isCombatPhase)
            {
                m_combatAnnouncementDue = -1f;
                return;
            }
            if (!now && Time.realtimeSinceStartup < m_combatAnnouncementDue
                && GameState.Get().GetOpposingSidePlayer().GetBattlefieldZone().GetCardCount() == 0)
            {
                return;
            }
            m_combatAnnouncementDue = -1f;
            AnnounceCombatOpponent();
        }

        private void AnnounceCombatOpponent()
        {
            var opponent = GameState.Get().GetOpposingSidePlayer();

            var opponentHero = opponent.GetHero();
            var faced = HeroFaced(opponent);
            if (faced == null || opponentHero == null) return;
            var opponentTier = faced.GetRealTimePlayerTechLevel();
            var opponentHealth = faced.GetCurrentHealth();
            var opponentArmor = faced.GetArmor();
            var opponentBattlefield = opponent.GetBattlefieldZone();
            var opponentMinions = opponentBattlefield.GetCards();
            var numOpponentMinions = opponentBattlefield.GetCardCount();

            var opponentHeroName = IsDuos && m_opponent > 0 && faced.GetCurrentHealth() > 0
                ? faced.GetName() : opponentHero.GetName();

            if (IsOpponentDead(opponent))
            {
                SayNews(Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_START_DESCRIBE_AGAINST_DEAD_PLAYER,
                    opponentHeroName
                ));
            }
            else if (opponentArmor > 0)
            {
                SayNews(Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_START_DESCRIBE_INCLUDE_ARMOR,
                    opponentTier, opponentHeroName, opponentHealth, numOpponentMinions, opponentArmor
                ));
            }
            else
            {
                SayNews(Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_START_DESCRIBE,
                    opponentTier, opponentHeroName, opponentHealth, numOpponentMinions
                ));
            }

            ReadOpponentMinions(opponentMinions);
        }

        // Who you face, as the leaderboard has them (the tutorials' opponents aren't on it)
        private Entity HeroFaced(Player opponent)
        {
            var player = IsDuos && m_opponent > 0 ? BattlegroundsGame.Tile(m_opponent) : BattlegroundsGame.NextOpponent;
            return player?.Entity ?? opponent.GetHero();
        }

        private bool IsOpponentDead(Player opponent) => HeroFaced(opponent)?.GetCurrentHealth() <= 0;

        private void ReadOpponentMinions(List<Card> opponentMinions)
        {
            var minionSummaries = new List<string>();

            foreach (var card in opponentMinions)
            {
                minionSummaries.Add(new BattlegroundsCard(this, card).GetMinionSummary());
            }

            SayNews(SpokenText.HumanizeList(minionSummaries));
        }

        internal override void OnBattlegroundsShopPhasePopupShown()
        {
            AnnounceWaitingCombatOpponent(true);
            OnMainStepEnd(); // During a tie the banner can precede the step's end.
            m_isCombatPhase = false;
            m_isShopPhase = false;

            // Prevent your opponent's hero became Bob speeches
            TaskListNarration.Get().OnBattlegroundsHeroAttackPhaseEnd();

            if (!m_wasShopPhasePopupShown)
            {
                SayNews(Words.Get(WordKey.BATTLEGROUNDS_GAMEPLAY_RECRUIT_PHASE));

                var numTeamsAlive = BattlegroundsLeaderboard.TeamsAlive();

                if (numTeamsAlive < m_numTeamsAlive)
                {
                    var numTeamsDied = m_numTeamsAlive - numTeamsAlive;
                    if (IsDuos)
                    {
                        SayNews(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_KNOCKED_OUT", "{0} |4(team,teams) eliminated. {1} |4(team,teams) left", numTeamsDied, numTeamsAlive));
                    }
                    else
                    {
                        SayNews(Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_ENDED_N_PLAYERS_DIED, numTeamsDied));
                        SayNews(Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_ENDED_N_PLAYERS_REMAINING, numTeamsAlive));
                    }
                }

                m_numTeamsAlive = numTeamsAlive;
            }

            m_wasShopPhasePopupShown = true;
            BattlegroundsLeaderboard.Close(); // one read in the fight: it would keep the tavern's keys to itself
            StopReadingCard();
        }

        private void OnBattlegroundsShopPhaseStart()
        {
            CombatResolved = false;
            m_isShopPhase = true;
            var player = GameState.Get().GetFriendlySidePlayer();

            if (player != null)
            {
                // Reconnects start before the player is set
                var gold = player.GetNumAvailableResources();
                var tavernTier = GetTavernTier(player);

                SayNews(BattlegroundsGame.TurnText());
                SayNews(Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_RECRUIT_PHASE_START_DESCRIBE, tavernTier, gold));
                int limit = BattlegroundsGame.DamageLimit;
                if (limit != m_previousLimit)
                {
                    SayNews(BattlegroundsGame.LimitText(limit));
                    m_previousLimit = limit;
                }
                if (GameState.Get().GetGameEntity().GetTag(GAME_TAG.BACON_TURNS_UNTIL_ALT_TAVERN) == 2)
                    SayNews(BattlegroundsGame.TimewarpInfo());
                int partner = player.GetTag(GAME_TAG.BACON_DUO_TEAMMATE_PLAYER_ID);
                if (IsDuos && partner > 0)
                {
                    int first = player.HasTag(GAME_TAG.BACON_DUO_PLAYER_FIGHTS_FIRST_NEXT_COMBAT) ? player.GetPlayerId() : partner;
                    if (first != m_firstFighter) SayNews(BattlegroundsGame.FirstFighter(first));
                    m_firstFighter = first;
                }
            }

            // Read Bob's minions
            var bob = GameState.Get().GetOpposingSidePlayer();
            var minionsForSale = bob.GetBattlefieldZone().GetCards();

            if (minionsForSale.Count > 0)
            {
                var minionNames = new List<string>();

                foreach (var minion in minionsForSale)
                {
                    if (IsHiddenByTavernFilter(minion))
                    {
                        continue;
                    }
                    minionNames.Add(EntityNames.GetEntityName(minion.GetEntity()));
                }

                if (minionNames.Count > 0)
                {
                    var newMinionsInShopMessage = EntityNames.FormatZoneMovementText(minionNames,
                        WordKey.BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_TAVERN,
                        WordKey.BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_TAVERN
                    );
                    SayNews(newMinionsInShopMessage);
                }
            }
        }

        private void ClearQuestions()
        {
            m_freezingTavern = false;
            m_unfreezingTavern = false;
            m_refreshingTavern = false;
            m_upgradingTavern = false;
            m_buyingDarkGift = false;
            m_rerollingHero = false;
            m_cardToPass = null;
        }

        private void ResetState()
        {
            ClearQuestions();
            m_movingMinion = false;
            m_movingMinionWaitingForHold = false;
            m_move = default;
            m_buyingCard = false;
            m_sellingMinion = false;
        }

        internal override void ReadPlayerResources()
        {
            if (m_viewingTeammatesBoard)
            {
                int teammateGold = TeammateBoard.Gold;
                int teammateMaxGold = TeammateBoard.MaxGold;
                if (TeammateBoard.IsTimewarpOpen)
                {
                    Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TEAMMATE_CHRONUM", "They have {0} chronum", teammateGold));
                }
                else if (teammateGold != teammateMaxGold)
                {
                    Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TEAMMATE_GOLD_OF", "They have {0} out of {1} gold", teammateGold, teammateMaxGold));
                }
                else
                {
                    Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TEAMMATE_GOLD", "They have {0} gold", teammateGold));
                }
                return;
            }

            var player = GameState.Get().GetFriendlySidePlayer();
            int availableResources = player.GetNumAvailableResources();
            int totalResources = player.GetTag(GAME_TAG.RESOURCES);

            if (availableResources != totalResources && m_curState != MatchMode.SHOP_CHOICE)
            {
                Ui.Output(this, Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_GOLD_CURRENT_AND_TOTAL, availableResources, totalResources));
            }
            else
            {
                ReadAvailablePlayerResources();
            }
            int saved = player.GetExtraResourceNextTurn();
            if (saved > 0 && m_curState != MatchMode.SHOP_CHOICE)
                Ui.Output(this, GameStrings.Format("GAMEPLAY_TOOLTIP_BACON_SAVED_GOLD", saved));
        }

        private void ReadAvailablePlayerResources()
        {
            int curResources = GameState.Get().GetFriendlySidePlayer().GetNumAvailableResources();
            WordKey key = m_curState != MatchMode.SHOP_CHOICE ? WordKey.BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_GOLD : WordKey.BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_CHRONUM;
            Ui.Output(this, Words.Format(key, curResources));
        }

        private void ReadRemainingPlayerResources()
        {
            int curGold = GameState.Get().GetFriendlySidePlayer().GetNumAvailableResources();
            Ui.Output(this, Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_REMAINING_GOLD, curGold));
        }

        public override void HandleInput()
        {
            if (GameState.Get() == null || InputManager.Get() == null)
            {
                // Game hasn't even started yet
                return;
            }

            if (GameState.Get().IsMulliganPhase())
            {
                m_curPhase = MatchPhase.MULLIGAN;
            }
            else if (GameState.Get().IsGameOver())
            {
                m_curPhase = MatchPhase.GAME_OVER;
            }
            else if (GameState.Get().IsGameCreated())
            {
                m_curPhase = MatchPhase.PLAYING;
            }
            else
            {
                m_curPhase = MatchPhase.WAITING_FOR_GAME_TO_START;
            }

            // A player used to the old timer key should not dismiss an open
            // confirmation. There is no turn to end manually in Battlegrounds.
            if (KeyBinding.END_TURN.IsPressed()) return;
            if (KeyBinding.READ_TURN_TIME.IsPressed())
            {
                if (m_curPhase == MatchPhase.MULLIGAN ||
                    (m_curPhase == MatchPhase.PLAYING && BattlegroundsGame.IsShopPhase()))
                {
                    ReadTimeRemaining();
                }
                return;
            }
            if (m_curPhase == MatchPhase.PLAYING && KeyBinding.SEE_HISTORY.IsPressed()
                && (BattlegroundsGame.IsCombatPhase() || BattlegroundsGame.IsShopPhase()))
            {
                Ui.Output(this, BattlegroundsGame.TurnText());
                return;
            }
            if (KeyBinding.READ_TOOLTIP.IsPressed())
            {
                HandleTooltipReading();
            }

            if (m_curPhase == MatchPhase.PLAYING)
            {
                HandleInGameInput();
                return;
            }
            CloseBoard();
            if (m_curPhase == MatchPhase.MULLIGAN)
            {
                HandleChooseHeroInput();
            }
        }

        private void HandleInGameInput()
        {
            if (m_justReconnected)
            {
                m_justReconnected = false;

                if (BattlegroundsGame.IsShopPhase())
                {
                    OnBattlegroundsShopPhaseStart();
                }
                else if (BattlegroundsGame.IsCombatPhase())
                {
                    OnBattlegroundsCombatPhaseStart();
                }

                GameState.Get().RegisterGameOverListener(OnGameOver);
                TaskListNarration.Get().OnReconnected();
            }

            AnnounceWaitingCombatOpponent(false);
            CloseLeaderboardForMatchKey();
            UpdateState();

            try
            {
                UpdateMousePosition();
            }
            catch (Exception e)
            {
                ModLog.Error(e);
                StopReadingCard();
            }

            // The Guide uses the game's pool, including its active tab and filters.
            bool inMatchPhase = BattlegroundsGame.IsShopPhase() || BattlegroundsGame.IsCombatPhase();
            if (inMatchPhase && HandleGuide()) return;
            // So does the game board (Shift+B). In Duos it's the board you're on, and the other one is as near as ever.
            if (IsBoardOpen && BattlegroundsGame.IsShopPhase() && GameMgr.Get().IsBattlegroundDuoGame())
            {
                HandleDuosPortalInput();
            }
            if (HandleBoard())
            {
                return;
            }
            // Your emotes (Space on your hero) have the keys while they're open
            if (inMatchPhase && HandleEmotes())
            {
                return;
            }
            if (inMatchPhase && m_typeFilterMenu == null && OpenBoard())
            {
                ResetState(); // what waited for Enter doesn't any more
                return;
            }

            if (BattlegroundsGame.IsShopPhase())
            {
                HandleShopPhaseInput();
            }
            else if (BattlegroundsGame.IsCombatPhase())
            {
                HandleCombatPhaseInput();
            }
        }

        private void UpdateMousePosition()
        {
            if (m_heldCard != null)
            {
                return;
            }

            if (m_cardBeingRead != null)
            {
                MoveMouseToCard(m_cardBeingRead.GetCard());
            }

            // The pointer is never hidden here: refreshing the tavern and other presses stop working when it is
        }

        private void HandleShopPhaseInput()
        {
            // A pass and the Tavern buttons are main options. A pending
            // question must never send the former card as a target or choice.
            if (m_curState != MatchMode.MAIN_OPTION_MODE || !GameState.Get().IsInMainOptionMode())
            {
                m_cardToPass = null;
                // On their board, keep the button selected for a ping.
                if (m_curState != MatchMode.VIEWING_TEAMMATES_BOARD && m_curState != MatchMode.TEAMMATES_CHOICES_HIDDEN)
                    ClearQuestions();
            }

            // The type filter's checklist has the keys while it's open
            if (m_typeFilterMenu != null)
            {
                if (!HandleTypeFilterSpace())
                {
                    m_typeFilterMenu.HandlePopupInput();
                }
                return;
            }
            if (KeyBinding.BATTLEGROUNDS_TYPE_FILTER.IsPressed())
            {
                ClearQuestions();
                OpenTypeFilter();
                return;
            }
            if (KeyBinding.BATTLEGROUNDS_TYPE_FILTER_PAUSE.IsPressed())
            {
                ClearQuestions();
                ToggleTypeFilterPause();
                return;
            }

            // Give pings priority, otherwise they get clobbered by virtual queries.
            HandlePingCardInput();

            // Handle virtual queries first so we can smoothly click a different key to cancel by reading something else
            // simultaneously
            if (m_upgradingTavern && HandleUpgradingTavern())
            {
                return;
            }
            else if (m_freezingTavern && HandleFreezingTavern())
            {
                return;
            }
            else if (m_unfreezingTavern && HandleUnfreezingTavern())
            {
                return;
            }
            else if (m_refreshingTavern && HandleRefreshTavern())
            {
                return;
            }
            else if (m_buyingDarkGift && HandleBuyingDarkGift())
            {
                return;
            }

            // The card Space asked to pass: Enter or Space passes it, any other key lets it be (and does what it does)
            if (m_cardToPass != null)
            {
                if (KeyBinding.CONFIRM.IsPressed() || KeyBinding.SPACE.IsPressed())
                {
                    var entity = m_cardToPass;
                    m_cardToPass = null;
                    PassToTeammate(entity);
                    return;
                }
                if (KeyContext.AnyKeyDown)
                {
                    m_cardToPass = null;
                }
            }

            if (GameMgr.Get().IsBattlegroundDuoGame() && m_heldCard == null) HandleDuosPortalInput();

            switch (m_curState)
            {
                case MatchMode.MAIN_OPTION_MODE:
                    HandleCardReadingInput();
                    HandleCheckStatusKeys();
                    HandleMainOptionMode();
                    return;
                case MatchMode.SUB_OPTION_MODE:
                    HandleCheckStatusKeys();
                    HandleSubOptionMode();
                    return;
                case MatchMode.CHOICE_MODE:
                    HandleCheckStatusKeys();
                    bool canHandleChoiceMode = HandleChoiceMode();
                    if (!canHandleChoiceMode) HandleTargetMode();
                    return;
                case MatchMode.CHOICE_MODE_CHOICES_HIDDEN:
                    HandleCheckStatusKeys();
                    HandleZoneSelection();
                    HandleZoneInput();
                    HandleCardReadingInput();
                    if (KeyBinding.READ_NEXT_VALID_ITEM.IsPressed())
                    {
                        ChoiceCardMgr.Get().GetToggleButton().TriggerRelease();
                    }
                    return;
                case MatchMode.TARGET_MODE:
                    HandleCheckStatusKeys();
                    HandleTargetMode();
                    return;
                case MatchMode.SUMMONING_MINION:
                    HandleCardPlacement();
                    return;
                case MatchMode.BUYING_CARD:
                    HandleCheckStatusKeys();
                    HandleBuyingCard();
                    return;
                case MatchMode.SELLING_MINION:
                    HandleCheckStatusKeys();
                    HandleSellingMinion();
                    return;
                case MatchMode.MOVING_MINION:
                    HandleCheckStatusKeys();
                    HandleMovingMinion();
                    return;
                case MatchMode.PLAYING_CARD:
                    if (!GameState.Get().IsInTargetMode())
                    {
                        HandleCardReadingInput(); // (choosing a target reads the lines itself)
                    }
                    HandleCheckStatusKeys();
                    HandlePlayingCard();
                    return;
                case MatchMode.READING_LEADERBOARD:
                    BattlegroundsLeaderboard.HandleInput();
                    return;
                case MatchMode.VIEWING_TEAMMATES_BOARD:
                case MatchMode.TEAMMATES_CHOICES_HIDDEN:
                case MatchMode.VIEWING_TEAMMATES_TIMEWARP:
                    HandleCardReadingInput();
                    HandleCheckStatusKeys();
                    HandleViewingTeammatesBoard();
                    return;
                case MatchMode.VIEWING_TEAMMATES_CHOICES:
                    HandleCheckStatusKeys();
                    HandleViewingTeammatesChoices();
                    return;
                case MatchMode.SHOP_CHOICE:
                    HandleCardReadingInput();
                    HandleCheckStatusKeys();
                    HandleShopChoice();
                    return;
                default:
                    return;
            }
        }

        private void HandleDuosPortalInput()
        {
            if (KeyBinding.BATTLEGROUNDS_DUOS_SWITCH_TO_TEAMMATES_BOARD.IsPressed() || NativeKeys.ControlTabPressed)
            {
                PushPortal();
            }
        }

        // Pushed, and looked at a moment later: if the view didn't change by then, that's said (and why goes to the
        // log)
        private static void PushPortal()
        {
            var board = TeammateBoardViewer.Get();
            if (board == null || board.DuosPortal == null)
            {
                return;
            }
            s_viewWhenPushed = board.IsViewingTeammate();
            s_checkPortalAt = Time.realtimeSinceStartup + 2f;
            board.DuosPortal.PortalPushed();
        }

        private static float s_checkPortalAt = -1f;
        private static bool s_viewWhenPushed;

        private void CheckPortal()
        {
            if (s_checkPortalAt < 0f || Time.realtimeSinceStartup < s_checkPortalAt)
            {
                return;
            }
            s_checkPortalAt = -1f;
            var board = TeammateBoardViewer.Get();
            if (board == null || board.IsViewingTeammate() != s_viewWhenPushed)
            {
                return;
            }
            var game = GameState.Get().GetGameEntity();
            ModLog.Debug($"the portal didn't change the view: clickable={board.DuosPortal.Field<bool>("m_clickable")}, blocked={board.Field<bool>("m_blockViewTeammate")}, on its way={board.Field<bool>("m_transitioningToTeammateView")}, "
                + $"viewing={board.IsViewingTeammate()}, shop={game.IsInBattlegroundsShopPhase()}, combat={game.IsInBattlegroundsCombatPhase()}");
            Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_CANT_SWITCH_BOARDS", "Couldn't switch boards right now"));
        }

        // Which board you're on is said when it changes, unless that's skipped in the mod options (zone names)
        private void UpdateViewingTeammate()
        {
            if (m_viewingTeammatesBoard == TeammateBoard.IsShown)
            {
                return;
            }
            m_viewingTeammatesBoard = !m_viewingTeammatesBoard;
            ClearQuestions(); // Never carry a Tavern action to the other board.
            s_checkPortalAt = -1f;
            StopReadingCard(); // it was on the other board
            CloseBoard(); // so was what's in its list
            ModLog.Detail("Duos: now on " + (m_viewingTeammatesBoard ? "the teammate's board" : "your board"));
            if (!ModOptionsPopup.SkipBoardNames)
            {
                Ui.Output(this, Words.Get(m_viewingTeammatesBoard
                    ? WordKey.BATTLEGROUNDS_DUOS_GAMEPLAY_SWITCH_TO_TEAMMATES_BOARD
                    : WordKey.BATTLEGROUNDS_DUOS_GAMEPLAY_SWITCH_TO_PLAYERS_BOARD));
            }
        }

        internal override void HandleCheckStatusKeys()
        {
            base.HandleCheckStatusKeys();

            if (KeyBinding.BATTLEGROUNDS_READ_NEXT_OPPONENT_STATS.IsPressed())
            {
                BattlegroundsLeaderboard.ReadNextOpponent(all: false);
            }
            else if (KeyBinding.BATTLEGROUNDS_READ_MY_STATS.IsPressed())
            {
                BattlegroundsLeaderboard.ReadMe(all: false);
            }
            else if (KeyBinding.BATTLEGROUNDS_READ_NEXT_OPPONENT_STATS_TO_END.IsPressed())
            {
                BattlegroundsLeaderboard.ReadNextOpponent(all: true);
            }
            else if (KeyBinding.BATTLEGROUNDS_READ_MY_STATS_TO_END.IsPressed())
            {
                if (m_viewingTeammatesBoard || m_heldCard != null || BattlegroundsLeaderboard.IsOpen || !MarkMinion())
                    BattlegroundsLeaderboard.ReadMe(all: true);
            }
            else if (KeyBinding.BATTLEGROUNDS_READ_LEADERBOARD.IsPressed())
            {
                BattlegroundsLeaderboard.Open();
            }
            else if (KeyBinding.BATTLEGROUNDS_READ_RACES_IN_GAME.IsPressed())
            {
                ReadRacesAndAnomaly();
            }
            else if (KeyBinding.BATTLEGROUNDS_READ_HERO_BUDDY.IsPressed())
            {
                ReadHeroBuddy();
            }
            else if (KeyBinding.BATTLEGROUNDS_READ_TRINKETS.IsPressed())
            {
                ReadTrinkets(Player.Side.FRIENDLY);
            }
            else if (KeyBinding.BATTLEGROUNDS_READ_OPPONENT_TRINKETS.IsPressed())
            {
                ReadOpponentTrinkets();
            }
        }

        internal MatchState GetStateAtStartOfCombat()
        {
            return m_lastDescribedState;
        }

        private void ReadHeroBuddy()
        {
            if (!GameState.Get().BattlegroundAllowBuddies())
            {
                return;
            }
            var heroBuddyCard = GetHeroBuddyCard();

            // (your teammate's hero comes a moment after their board)
            if (heroBuddyCard == null || GetPlayerHero() == null)
            {
                return;
            }

            m_cardBeingRead = new HeroBuddyCard(this, heroBuddyCard, GetPlayerHero());
            m_curZone = heroBuddyCard.GetRow();
            m_cardBeingRead.ReadLine();
        }

        private void ReadOpponentTrinkets()
        {
            if (BattlegroundsGame.IsShopPhase() || !ReadTrinkets(Player.Side.OPPOSING))
            {
                ReadOpponents(PlayerPowers.TrinketCards, GameState.Get().BattlegroundsAllowTrinkets() ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_OPPONENT_NO_TRINKETS", "Your opponent has no trinkets.") : null);
            }
        }

        private bool ReadTrinkets(Player.Side side)
        {
            // A power can give a trinket in a game without regular trinket offers.
            VirtualZone zone = GetTrinketsZone(side);
            if (zone == null || zone.GetCardCount() == 0)
            {
                return false;
            }
            SeeZone(zone);
            return true;
        }

        private VirtualZone GetTrinketsZone(Player.Side side)
        {
            if (m_viewingTeammatesBoard && side == Player.Side.FRIENDLY)
            {
                return TeammateBoard.Trinkets;
            }

            // The game has a zone for each trinket: one row, by their slots
            return VirtualZone.For(ZoneMgr.Get(), "trinkets " + side, ZoneMgr.Get().FindZonesOfType<ZoneBattlegroundTrinket>(side)
                .OrderBy(z => z.slot).Select(z => z.GetFirstCard()).Where(c => c != null && PlayerPowers.IsOwnedTrinket(c.GetEntity())));
        }

        // What's in this game: the types of minion, the anomaly and the Deity. When it starts it's said by itself, only
        // without the Deity's text and the card the anomaly gives.
        private void ReadRacesAndAnomaly(bool atStart = false)
        {
            ReadTypes();
            var anomalyText = GetAnomalyText();
            if (anomalyText != null)
            {
                Ui.Output(this, anomalyText);
                if (!atStart)
                {
                    foreach (var related in RelatedCards.InOneLine(DefLoader.Get().GetEntityDef(BattlegroundsGame.AnomalyId, false)))
                    {
                        Ui.Output(this, related);
                    }
                }
            }
            ReadDeity(nameOnly: atStart);
            if (!atStart && BattlegroundsGame.TimewarpInfo() is string timewarp)
                Ui.Output(this, timewarp);
            m_typesStillToCome |= atStart && BattlegroundsGame.Types().Count == 0;
        }

        private void ReadTypes()
        {
            var types = BattlegroundsGame.Types();
            if (types.Count > 0)
            {
                m_typesStillToCome = false;
                Ui.Output(this, string.Join(", ", types.Select(GameStrings.GetRaceNameBattlegrounds)));
            }
        }

        // With its attack and health as they are by now, for you or for your teammate on their board
        private void ReadDeity(bool nameOnly)
        {
            var deity = BattlegroundsGame.Deity();
            if (deity == null)
            {
                return;
            }
            Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_DEITY", "Deity: {0}", deity.GetName()));
            if (nameOnly)
            {
                return;
            }
            var tags = m_viewingTeammatesBoard ? TeammateBoard.Tags : GameState.Get().GetFriendlySidePlayer().GetTags();
            int attack = tags?.GetTag(GAME_TAG.BACON_OLD_GOD_ATTACK) ?? 0, health = tags?.GetTag(GAME_TAG.BACON_OLD_GOD_HEALTH) ?? 0;
            Ui.Output(this, Words.Format(WordKey.READ_CARD_ATK_HEALTH, attack > 0 ? attack : deity.GetATK(), health > 0 ? health : deity.GetHealth()));
            Ui.Output(this, deity.GetCardTextInHand());
        }

        // The server sends the types on their own, now and then only after the heroes are there
        private bool m_typesStillToCome;

        private void ReadLateTypes()
        {
            if (m_typesStillToCome && BattlegroundsGame.Types().Count > 0)
            {
                ReadTypes();
                ReadDeity(nameOnly: true);
            }
        }

        private string GetAnomalyText()
        {
            var anomalyId = BattlegroundsGame.AnomalyId;
            if (anomalyId == 0)
            {
                return null;
            }

            if (GameState.Get().IsMulliganManagerActive())
            {
                return CardWords.GetAnomalyText(anomalyId);
            }

            var anomalyCard = ZoneMgr.Get().FindZoneOfType<ZoneBattlegroundAnomaly>(Player.Side.NEUTRAL)?.GetFirstCard();
            if (anomalyCard == null)
            {
                return null;
            }

            return Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_ANOMALY, anomalyCard.GetEntity().GetName(), anomalyCard.GetEntity().GetCardTextInHand());
        }

        private void HandleBuyingCard()
        {
            Pointer.MoveTo(GameState.Get().GetFriendlySidePlayer().GetHeroCard());

            HandleForcedConfirmOrCancel(() => ConfirmDrop(DropHooks.Intent.Buy), CancelActionWithHeldCard);
        }

        private void HandleSellingMinion()
        {
            Pointer.MoveTo(GameState.Get().GetOpposingSidePlayer().GetHeroCard());

            HandleForcedConfirmOrCancel(() => ConfirmDrop(DropHooks.Intent.Sell), CancelActionWithHeldCard);
        }

        private bool HandleFreezingTavern()
        {
            return HandleSmoothConfirmOrCancel(ForceFreezeOrUnfreezeTavern, ResetState, KeyBinding.FREEZE_TAVERN);
        }

        private bool HandleUnfreezingTavern()
        {
            return HandleSmoothConfirmOrCancel(ForceFreezeOrUnfreezeTavern, ResetState, KeyBinding.FREEZE_TAVERN);
        }

        private bool HandleUpgradingTavern()
        {
            return HandleSmoothConfirmOrCancel(ForceUpgradeTavern, ResetState, KeyBinding.UPGRADE_TAVERN);
        }

        internal bool IsInShopPhase()
        {
            return m_isShopPhase;
        }

        internal bool IsInCombatPhase()
        {
            return m_isCombatPhase;
        }

        private bool HandleRefreshTavern()
        {
            return HandleSmoothConfirmOrCancel(ForceRefreshTavern, ResetState, KeyBinding.REFRESH_TAVERN);
        }

        private bool HandleBuyingDarkGift()
        {
            return HandleSmoothConfirmOrCancel(ForceBuyDarkGift, ResetState, KeyBinding.BATTLEGROUNDS_BUY_DARK_GIFT);
        }

        private void ConfirmActionByClicking()
        {
            ResetState();
            Pointer.Click();
        }

        // The drop is noted first (ResetState lets go of the card), so the game takes where it goes from the mod
        // (DropHooks)
        private void ConfirmDrop(DropHooks.Intent intent)
        {
            NoteDrop(intent);
            ConfirmActionByClicking();
        }

        private void CancelActionWithHeldCard()
        {
            ResetState();
            Pointer.RightClick();
        }

        private void HandleForcedConfirmOrCancel(Action confirmAction, Action cancelAction)
        {
            if (KeyBinding.CONFIRM.IsPressed())
            {
                confirmAction();
            }
            else if (KeyBinding.BACK.IsPressed())
            {
                cancelAction();
            }
        }

        private bool HandleSmoothConfirmOrCancel(Action confirmAction, Action cancelAction, KeyBinding originalKey)
        {
            // The key itself confirms too (U twice upgrades the tavern, as E twice ends a turn)
            if (KeyBinding.CONFIRM.IsPressed() || originalKey.IsPressed())
            {
                confirmAction();
                return true;
            }
            // Pinging the button keeps the question. Moving on to another
            // command, even one with Shift, cancels it.
            else if (KeyContext.Down.Count != 0
                && !KeyBinding.BATTLEGROUNDS_DUOS_PING_CHECK.IsPressed() && !KeyBinding.BATTLEGROUNDS_DUOS_PING_CROSS.IsPressed()
                && !KeyBinding.BATTLEGROUNDS_DUOS_PING_QUESTION.IsPressed() && !KeyBinding.BATTLEGROUNDS_DUOS_PING_WARP.IsPressed())
            {
                cancelAction();
            }

            return false;
        }

        private void HandleCombatPhaseInput()
        {
            if (BattlegroundsLeaderboard.HasKeyInFight)
            {
                BattlegroundsLeaderboard.HandleInput();
                if (!BattlegroundsLeaderboard.IsOpen)
                {
                    ReadCardAgain();
                }
                return;
            }
            var card = m_cardBeingRead;
            HandleCardReadingInput();
            HandleCheckStatusKeys();
            HandleZoneInput();
            HandleValidOptionsSelectionInput();
            HandleZoneSelection();
            if (m_cardBeingRead != card)
            {
                BattlegroundsLeaderboard.Close(); // a key went to a card: the arrows are the card's now
            }
        }

        private void UpdateState()
        {
            try
            {
                UpdateCardBeingReadState();
            }
            catch (Exception e)
            {
                ModLog.Error(e);
                StopReadingCard();
            }

            m_heldCard = InputManager.Get().GetHeldCard();
            m_playerTurn = GameState.Get().IsFriendlySidePlayerTurn();

            ResetChoiceCardsIfNecessary();
            ReadStateAfterClosingLeaderboardIfNecessary();

            if (m_heldCard == null)
            {
                m_movingMinion = false;
            }
            else if (m_movingMinionWaitingForHold)
            {
                m_movingMinionWaitingForHold = false;
                m_movingMinion = true;
            }

            m_prevState = m_curState;
            m_prevResponseMode = m_curResponseMode;
            m_curResponseMode = GameState.Get().GetResponseMode();
            UpdateViewingTeammate();
            CheckPortal();

            // Proper states
            if (!m_playerTurn)
            {
                m_curState = MatchMode.WAITING;
            }
            else if (BattlegroundsLeaderboard.IsOpen && !BattlegroundsGame.IsCombatPhase()) // (in a fight it shares the keys: HandleCombatPhaseInput)
            {
                m_curState = MatchMode.READING_LEADERBOARD;
            }
            else if (m_heldCard != null)
            {
                if (m_heldCard.GetEntity().GetCardType() == TAG_CARDTYPE.BATTLEGROUND_SPELL && m_heldCard.GetEntity().GetZone() == TAG_ZONE.PLAY && m_heldCard.GetEntity().IsControlledByOpposingSidePlayer())
                {
                    m_curState = MatchMode.BUYING_CARD;
                    if (m_curState != m_prevState)
                    {
                        var spellName = EntityNames.GetEntityName(m_heldCard.GetEntity());
                        Ui.Output(this, Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_QUERY_BUY_MINION, spellName));
                    }
                }
                else if (m_heldCard.GetEntity().IsMinion())
                {
                    var entity = m_heldCard.GetEntity();
                    var zone = entity.GetZone();

                    if (zone == TAG_ZONE.PLAY)
                    {
                        if (entity.IsControlledByFriendlySidePlayer() && m_movingMinion)
                        {
                            m_curState = MatchMode.MOVING_MINION;
                        }
                        else if (entity.IsControlledByFriendlySidePlayer() && m_sellingMinion)
                        {
                            m_curState = MatchMode.SELLING_MINION;

                            if (m_curState != m_prevState)
                            {
                                var minionName = EntityNames.GetEntityName(entity);
                                Ui.Output(this, Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_QUERY_SELL_MINION, minionName));
                            }
                        }
                        else if (m_buyingCard)
                        {
                            m_curState = MatchMode.BUYING_CARD;

                            if (m_curState != m_prevState)
                            {
                                var minionName = EntityNames.GetEntityName(entity);
                                Ui.Output(this, Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_QUERY_BUY_MINION, minionName));
                            }
                        }
                    }
                    else
                    {
                        m_curState = MatchMode.SUMMONING_MINION;
                    }
                }
                else if (GameState.Get().IsInMainOptionMode())
                {
                    m_curState = MatchMode.PLAYING_CARD;
                }
            }
            else if (m_viewingTeammatesBoard)
            {
                m_curState = MatchMode.VIEWING_TEAMMATES_BOARD;

                if (TeammateBoard.IsTimewarpOpen)
                {
                    m_curState = MatchMode.VIEWING_TEAMMATES_TIMEWARP;

                    if (m_curState != m_prevState)
                    {
                        Ui.Output(this, CommonWords.GLOBAL_TIMEWARP);
                    }
                }
                else if (TeammateBoard.Choices.Count > 0)
                {
                    m_curState = TeammateBoard.AreChoicesShown ? MatchMode.VIEWING_TEAMMATES_CHOICES : MatchMode.TEAMMATES_CHOICES_HIDDEN;

                    // A second Discover can replace the first between frames without changing modes.
                    if (m_curState != m_prevState ||
                        (m_curState == MatchMode.VIEWING_TEAMMATES_CHOICES && m_teammatesChoiceCards?.IsReading() == false))
                    {
                        if (m_curState == MatchMode.VIEWING_TEAMMATES_CHOICES)
                        {
                            // The portal can reopen on an existing choice without another discover event.
                            if (m_teammatesChoiceCards == null ||
                                !m_teammatesChoiceCards.Items.Select(item => item.GetCard()).SequenceEqual(TeammateBoard.Choices))
                            {
                                OnTeammateChoices();
                            }
                            Ui.Output(this, GameStrings.Get("GAMEPLAY_CHOOSE_ONE"));
                            m_teammatesChoiceCards.StartReading();
                        }
                        else if (m_curState == MatchMode.TEAMMATES_CHOICES_HIDDEN)
                        {
                            Ui.Output(this, Words.Get(WordKey.GAMEPLAY_CHOICES_HIDDEN));
                        }
                    }
                }
            }
            else if (GameState.Get().IsInMainOptionMode())
            {
                m_curState = MatchMode.MAIN_OPTION_MODE;
            }
            else if (GameState.Get().IsInSubOptionMode())
            {
                m_curState = MatchMode.SUB_OPTION_MODE;
            }
            else if (GameState.Get().IsInChoiceMode())
            {
                if (ChoiceCardMgr.Get().IsFriendlyShopChoice())
                {
                    m_curState = MatchMode.SHOP_CHOICE;

                    if (m_prevState != m_curState)
                    {
                        Ui.Output(this, CommonWords.GLOBAL_TIMEWARP);
                    }
                }
                else if (IsTargetChoice() || ChoiceCardMgr.Get().IsShowingFriendlyCards())
                {
                    m_curState = MatchMode.CHOICE_MODE;
                }
                else
                {
                    m_curState = MatchMode.CHOICE_MODE_CHOICES_HIDDEN;
                }
            }
            else if (GameState.Get().IsInTargetMode())
            {
                m_curState = MatchMode.TARGET_MODE;
            }
            else
            {
                // Normally happens in between turns (i.e. after button press but before response) due to network time
                m_curState = MatchMode.UNKNOWN;
            }
        }

        // While you shop, a key for the match closes the leaderboard and does what it always does. (In a fight the two share
        // the keys: HandleCombatPhaseInput.)
        private void CloseLeaderboardForMatchKey()
        {
            if ((m_curState != MatchMode.READING_LEADERBOARD && !BattlegroundsLeaderboard.IsReadingCards)
                || !BattlegroundsLeaderboard.IsOpen || !MatchKeys.AnyDown)
            {
                return;
            }
            BattlegroundsLeaderboard.Close();
            if (!GameState.Get().IsInChoiceMode() && !GameState.Get().IsInSubOptionMode()) // (a choice is read again)
            {
                m_curState = m_prevState = MatchMode.UNKNOWN; // the card you were on isn't: the key has something to say itself
            }
        }

        private void ReadStateAfterClosingLeaderboardIfNecessary()
        {
            if (m_prevState == m_curState || m_prevState != MatchMode.READING_LEADERBOARD || BattlegroundsLeaderboard.IsOpen)
            {
                return;
            }

            if (m_curState == MatchMode.CHOICE_MODE || m_curState == MatchMode.SUB_OPTION_MODE)
            {
                m_choices.StartReading();
            }
            else
            {
                ReadCardAgain();
            }
        }

        // The card you were on before the leaderboard, if there is one, and where it is
        private void ReadCardAgain()
        {
            var card = m_cardBeingRead?.GetCard();
            if (card == null)
            {
                return;
            }
            ReadZoneChangeIfNecessary(card, null, card.GetRow(), true);
            m_cardBeingRead.Reset();
            var speech = m_cardBeingRead.GetLine(0);

            if (ShouldReadCardAsList(card))
            {
                var zonePos = card.GetRow().FindCardPos(card);
                Ui.Output(this, Sayings.MENU_OPTION(speech, zonePos, card.GetRow().GetCardCount()));
            }
            else
            {
                Ui.Output(this, speech);
            }
        }

        private void OnCombatPhaseCombatEnded()
        {
            if (CombatResolved)
            {
                // Heroes gain atk twice (one for tavern tier and one for all minions)
                return;
            }

            CombatResolved = true;
            AnnounceWaitingCombatOpponent(true);

            var numPlayerMinions = GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone().GetCardCount();
            var numOpponentMinions = GameState.Get().GetOpposingSidePlayer().GetBattlefieldZone().GetCardCount();

            if (numPlayerMinions > numOpponentMinions)
            {
                SayNews(Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_ENDED_PLAYER_WON, numPlayerMinions));
            }
            else if (numOpponentMinions > numPlayerMinions)
            {
                SayNews(Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_ENDED_OPPONENT_WON, numOpponentMinions));
            }

            // A tie is said in OnMainStepEnd: no hero attacks then, so this isn't called
        }

        protected override void ReadOpponentZoneName()
        {
            if (BattlegroundsGame.IsShopPhase())
            {
                Ui.Output(this, Words.Get(WordKey.BATTLEGROUNDS_GAMEPLAY_ZONE_MINIONS_FOR_SALE));
            }
            else
            {
                base.ReadOpponentZoneName();
            }
        }

        protected override void ReadOpponentMinionsEmpty()
        {
            if (BattlegroundsGame.IsShopPhase())
            {
                Ui.Output(this, Words.Get(WordKey.BATTLEGROUNDS_GAMEPLAY_SEE_ZONE_MINIONS_FOR_SALE_EMPTY));
            }
            else
            {
                base.ReadOpponentMinionsEmpty();
            }
        }

        protected override void SeePlayerWeapon() => ReadBoardRewards(false);

        protected override void SeeOpponentWeapon()
        {
            if (BattlegroundsGame.IsShopPhase())
            {
                ReadOpponents(PlayerPowers.QuestRewardCards, OpponentNoReward);
            }
            else
            {
                ReadBoardRewards(true);
            }
        }

        private static string OpponentNoReward => GameState.Get().BattlegroundsAllowQuests()
            ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_OPPONENT_NO_QUEST_REWARD", "Your opponent has no quest reward.") : null;

        private Entity BoardHero(Player player, bool opposing, bool power = true) =>
            m_viewingTeammatesBoard ? TeammateBoard.HeroInfo(opposing, power) : player.GetHero();

        private void ReadBoardRewards(bool opposing)
        {
            var state = GameState.Get();
            var player = opposing ? state.GetOpposingSidePlayer() : state.GetFriendlySidePlayer();
            var row = m_viewingTeammatesBoard ? TeammateBoard.QuestRewards(opposing)
                : PlayerPowers.RewardRow(player, player.GetQuestRewardCards());
            // The quest can name a reward before it has a card. Announce only
            // missing roles here so an earned card is still browsable exactly once.
            bool power = false, normal = false;
            int count = row?.GetCardCount() ?? 0;
            if (opposing && count == 0 && !m_viewingTeammatesBoard)
            {
                ReadOpponents(PlayerPowers.QuestRewardCards, OpponentNoReward);
                return;
            }
            for (int i = 1; i <= count; i++)
            {
                if (PlayerPowers.IsPowerReward(row.GetCardAtSlot(i).GetEntity())) power = true;
                else normal = true;
            }
            string fromPower = power ? null : PlayerPowers.RewardText(BoardHero(player, opposing), true);
            string ordinary = normal ? null : PlayerPowers.RewardText(BoardHero(player, opposing, false), false);
            // A spoken opponent summary leaves the current board selection alone.
            // A pending reward on our side must not leave a previous action armed.
            if (!opposing && count == 0 && (fromPower != null || ordinary != null)) StopReadingCard();
            if (fromPower != null) Ui.Output(this, fromPower);
            if (ordinary != null) Ui.Output(this, ordinary);
            if (count > 0) SeeZone(row);
            else if (opposing && fromPower == null && ordinary == null && OpponentNoReward is string none) Ui.Output(this, none);
        }

        private void HandleMainOptionMode()
        {
            HandleZoneInput();
            HandleValidOptionsSelectionInput();
            HandleZoneSelection();

            if (KeyBinding.FREEZE_TAVERN.IsPressed())
            {
                QueryFreezeOrUnfreezeTavern();
            }
            else if (KeyBinding.FORCE_FREEZE_TAVERN.IsPressed())
            {
                ForceFreezeOrUnfreezeTavern();
            }
            else if (KeyBinding.UPGRADE_TAVERN.IsPressed())
            {
                QueryUpgradeTavern();
            }
            else if (KeyBinding.FORCE_UPGRADE_TAVERN.IsPressed())
            {
                ForceUpgradeTavern();
            }
            else if (KeyBinding.REFRESH_TAVERN.IsPressed())
            {
                QueryRefreshTavern();
            }
            else if (KeyBinding.FORCE_REFRESH_TAVERN.IsPressed())
            {
                ForceRefreshTavern();
            }
            else if (KeyBinding.BATTLEGROUNDS_BUY_DARK_GIFT.IsPressed())
            {
                QueryDarkGift();
            }
            else if (KeyBinding.BATTLEGROUNDS_FORCE_BUY_DARK_GIFT.IsPressed())
            {
                ForceBuyDarkGift();
            }
            else if (KeyBinding.CONFIRM.IsPressed())
            {
                ClickCard();
            }
            else if (KeyBinding.BATTLEGROUNDS_ACTIVATE_MINION.IsPressed() || KeyBinding.BATTLEGROUNDS_ACTIVATE_MINION_ALT.IsPressed())
            {
                TriggerActivateAbility();
            }
            else if (KeyBinding.SPACE.IsPressed())
            {
                ClickCardForMovingOrPassing();
            }
        }

        private void HandleShopChoice()
        {
            HandleZoneInput();
            HandleValidOptionsSelectionInput();
            HandleZoneSelection();

            if (KeyBinding.CONFIRM.IsPressed() && m_cardBeingRead != null && InputManager.Get().PermitDecisionMakingInput()) // not who only watches
            {
                InputManager.Get().DoNetworkResponse(m_cardBeingRead.GetCard().GetEntity());
            }
        }

        // ... and the rewards and trinkets, for one that can be used
        protected override IEnumerable<Card> PowersBeside(Player player) => base.PowersBeside(player)
            .Concat(player.GetQuestRewardCards())
            .Concat(ZoneMgr.Get().FindZonesOfType<ZoneBattlegroundTrinket>(player.GetSide()).OrderBy(z => z.slot).Select(z => z.GetFirstCard()).Where(c => c != null));

        // Tab goes through what you can buy, as in the tavern
        protected override void AddTimewarpCandidates(List<Card> cards)
        {
            if (m_curState == MatchMode.SHOP_CHOICE)
            {
                cards.AddRange(BattlegroundsGame.ShopChoices.GetCards());
            }
        }

        private void HandleViewingTeammatesBoard()
        {
            HandleZoneInput();
            HandleZoneSelection();

            if (m_curState == MatchMode.VIEWING_TEAMMATES_TIMEWARP)
            {
                // The tavern's buttons are away, as in a Timewarp of your own. Tab goes to what's for sale, like G: it
                // used to show it.
                if (KeyBinding.READ_NEXT_VALID_ITEM.IsPressed())
                {
                    SeeOpponentMinions();
                }
                return;
            }

            if (KeyBinding.FREEZE_TAVERN.IsPressed())
            {
                QueryFreezeOrUnfreezeTavern();
            }
            else if (KeyBinding.UPGRADE_TAVERN.IsPressed())
            {
                QueryUpgradeTavern();
            }
            else if (KeyBinding.REFRESH_TAVERN.IsPressed())
            {
                QueryRefreshTavern();
            }
            else if (KeyBinding.BATTLEGROUNDS_BUY_DARK_GIFT.IsPressed())
            {
                QueryDarkGift();
            }
            else if (KeyBinding.FORCE_FREEZE_TAVERN.IsPressed() || KeyBinding.FORCE_UPGRADE_TAVERN.IsPressed()
                || KeyBinding.FORCE_REFRESH_TAVERN.IsPressed() || KeyBinding.BATTLEGROUNDS_FORCE_BUY_DARK_GIFT.IsPressed())
            {
                Ui.Output(this, GameStrings.Get("GAMEPLAY_BACON_CLICKING_ON_TEAMMATES_MINIONS"));
            }

            if (m_curState == MatchMode.TEAMMATES_CHOICES_HIDDEN && KeyBinding.READ_NEXT_VALID_ITEM.IsPressed())
            {
                TeammateBoard.ShowOrHideChoices();
            }
        }

        private void HandleViewingTeammatesChoices()
        {
            if (m_teammatesChoiceCards == null)
            {
                return;
            }

            m_cardBeingRead = m_teammatesChoiceCards.GetItemBeingRead();
            if (KeyBinding.READ_NEXT_VALID_ITEM.IsPressed())
            {
                TeammateBoard.ShowOrHideChoices();
            }
            else
            {
                m_teammatesChoiceCards.HandlePopupInput();
            }
        }

        private void ClickCard()
        {
            if (m_cardBeingRead == null)
            {
                return;
            }

            ResetState();

            var entity = m_cardBeingRead.GetCard().GetEntity();
            if (BoardMarks.IsMarked(entity))
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_MARKED_NOT_SOLD", "{0} is marked, so you can't sell it. Press {1} to unmark it.", EntityNames.GetEntityName(entity), KeyBinding.BATTLEGROUNDS_MARK_MINION));
                return;
            }

            if (entity.GetZone() == TAG_ZONE.PLAY)
            {
                if (entity.IsControlledByFriendlySidePlayer())
                {
                    m_sellingMinion = true;
                }
                else
                {
                    m_buyingCard = true;
                }
            }

            Pointer.Click();
        }

        // Only the focused friendly minion in the Tavern can be marked.
        private bool MarkMinion()
        {
            bool onCards = m_curState == MatchMode.MAIN_OPTION_MODE && m_prevState != MatchMode.UNKNOWN;
            var minion = onCards ? m_cardBeingRead?.GetCard()?.GetEntity() : null;
            if (!BoardMarks.CanMark(minion))
            {
                return false;
            }
            Ui.Output(this, BoardMarks.Toggle(minion) ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_NOW_MARKED", "Marked")
                : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_NOW_UNMARKED", "Unmarked"));
            return true;
        }

        private void TriggerActivateAbility()
        {
            if (m_cardBeingRead == null || m_heldCard != null || m_viewingTeammatesBoard || !Game.GameBinding.InputAllowed())
            {
                return;
            }

            var card = m_cardBeingRead.GetCard();

            // Filter out cards that aren't eligible to begin with.
            if (card == null || card.GetZone() != GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone()
                || card.GetEntity()?.HasTag(GAME_TAG.INTERACTABLE_OBJECT) != true)
            {
                return;
            }

            // Asked for directly: the mod's click on it always picks it up, to move or sell it (the
            // bgm-interactable-click hook)
            InputManager.Get().DoNetworkResponse(card.GetEntity(), checkValidInput: true, GAME_TAG.INTERACTABLE_OBJECT);
        }

        // One of your tavern's buttons. On your teammate's board the question was about theirs (to ping it), and nothing
        // there can be clicked: the game's own answer to a click there (InputManager.HandleLeftMouseDown). The mod's click
        // goes straight to a card, wherever you look, so it would have been your own tavern's button.
        private void ClickButtonCard(Card card)
        {
            StopReadingCard();
            if (m_viewingTeammatesBoard)
            {
                Ui.Output(this, GameStrings.Get("GAMEPLAY_BACON_CLICKING_ON_TEAMMATES_MINIONS"));
                return;
            }
            Pointer.Click(card);
        }

        // As the game's drop on the portal (InputManager.DropHeldPassable): the card's option with the pass keyword. If
        // the game won't take it, the game's own error says why (not enough gold, or the card can't be passed), and the
        // mod reads it as it reads every gameplay error.
        private void PassToTeammate(Entity entity)
        {
            var input = InputManager.Get();
            bool inHand = entity.GetZone() == TAG_ZONE.HAND && entity.IsControlledByFriendlySidePlayer();
            bool passed = inHand && !m_viewingTeammatesBoard && input != null && input.PermitDecisionMakingInput()
                && GameState.Get().IsInMainOptionMode() && input.DoNetworkResponse(entity, true, GAME_TAG.BACON_DUO_PASSABLE);
            var name = EntityNames.GetEntityName(entity);
            ModLog.Detail($"Duos: passing {name}: {(passed ? "sent" : "not taken")} (in hand={inHand}, response mode={GameState.Get().GetResponseMode()})");
            if (passed)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_DUOS_PASSED_CARD", "You passed {0} to your teammate.", name));
                return;
            }
            var card = entity.GetCard();
            if (card != null && !card.HasEnoughManaToDeckAction())
            {
                PlayErrors.DisplayPlayError(PlayErrors.ErrorType.REQ_ENOUGH_MANA, null, entity, null, "GAMEPLAY_BACON_DUO_NO_GOLD_FOR_PASS");
            }
            else
            {
                PlayErrors.DisplayPlayError(PlayErrors.ErrorType.REQ_BACON_DUO_PASSABLE, null, entity);
            }
        }

        #region Emotes

        // Battlegrounds' own emotes (BattlegroundsEmoteHandler): the six slots of your loadout, each a picture the
        // collection names. Space on your hero opens them as a click on it does (InputManager: not while you look at
        // your teammate's board); Enter sends one as a click on it does, and Backspace closes them.
        private UiMenu m_emotes;

        private bool HandleEmotes()
        {
            if (BattlegroundsEmoteHandler.TryGetActiveInstance(out var handler))
            {
                if (m_emotes == null)
                {
                    ReadEmotes(handler);
                }
                else
                {
                    m_emotes.HandlePopupInput();
                }
                return true;
            }
            m_emotes = null;
            if (HandleEnemyEmoteKeys())
            {
                return true;
            }
            if (!KeyBinding.SPACE.IsPressed() || m_cardBeingRead == null || m_viewingTeammatesBoard || GameMgr.Get().IsSpectator())
            {
                return false;
            }
            var entity = m_cardBeingRead.GetCard()?.GetEntity();
            if (entity == null || !entity.IsHero() || entity.GetZone() != TAG_ZONE.PLAY)
            {
                return false;
            }
            if (!entity.IsControlledByFriendlySidePlayer())
            {
                // Bob, or your opponent in a fight: the game's mute buttons, as its right click on a hero that isn't
                // yours shows them (InputManager.HandleRightClickOnCard). The match's hook reads them: Mute All, or
                // in Duos Mute Opponents and Mute Teammate.
                var mute = EnemyEmoteHandler.Get();
                if (mute == null)
                {
                    return false;
                }
                mute.ShowEmotes();
                return true;
            }
            handler = BattlegroundsEmoteHandler.Get();
            if (handler == null)
            {
                return false;
            }
            handler.ShowEmotes();
            // The game doesn't open them while it's busy, nor before your loadout has loaded
            if (!handler.AreEmotesActive())
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return true;
            }
            ReadEmotes(handler);
            return true;
        }

        private void ReadEmotes(BattlegroundsEmoteHandler handler)
        {
            m_emotes = new UiMenu(this, "", () => handler.HideEmotes(), false, true);
            foreach (var option in handler.Field<BattlegroundsEmoteOption[]>("m_battlegroundsEmoteOptions") ?? new BattlegroundsEmoteOption[0])
            {
                if (option == null || option.Field<bool>("m_isSlotEmpty"))
                {
                    continue;
                }
                var name = EmoteName(option.Field<int>("m_emoteId"));
                if (!string.IsNullOrEmpty(name))
                {
                    var chosen = option;
                    m_emotes.AddOption(name, () => SendEmote(handler, chosen));
                }
            }
            m_emotes.StartReading();
        }

        internal static string EmoteName(int emoteId) => GameDbf.BattlegroundsEmote.GetRecord(emoteId)?.CollectionShortName?.GetString();

        // Keep the player's emotes independent from the optional automatic leaderboard bubbles.
        internal void OnEmote(int playerId, EmoteType type, int emoteId)
        {
            bool emote = type == EmoteType.COLLECTIBLE_BATTLEGROUNDS_EMOTE && emoteId > 0;
            if (!emote && (!ModOptionsPopup.AnnounceLeaderboard || playerId == GameState.Get().GetFriendlyPlayerId())) return;
            var name = emote ? EmoteName(emoteId) : LeaderboardBubble(type);
            if (!string.IsNullOrEmpty(name) && BattlegroundsGame.Tile(playerId) is PlayerLeaderboardCard tile)
            {
                SayNews(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_EMOTE", "{0}: {1}", tile.GetHeroName(), name));
            }
        }

        private static string LeaderboardBubble(EmoteType type)
        {
            // Tier 7 was added later and is outside the 1 to 6 range.
            if (type == EmoteType.BATTLEGROUNDS_VISUAL_TECH_UP_07)
                return Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_TIER, 7);
            if (type >= EmoteType.BATTLEGROUNDS_VISUAL_TECH_UP_02 && type <= EmoteType.BATTLEGROUNDS_VISUAL_TECH_UP_06)
                return Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_TIER, 2 + (type - EmoteType.BATTLEGROUNDS_VISUAL_TECH_UP_02));
            return type switch
            {
                EmoteType.BATTLEGROUNDS_VISUAL_TRIPLE => Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TRIPLE_CREATED", "Made a triple"),
                EmoteType.BATTLEGROUNDS_VISUAL_HOT_STREAK => GameStrings.Get("GAMEPLAY_BACON_WIN_STREAK_ICON"),
                EmoteType.BATTLEGROUNDS_VISUAL_QUEST_COMPLETE => Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_QUEST_FINISHED", "Quest completed"),
                EmoteType.BATTLEGROUNDS_VISUAL_HERO_BUDDY or EmoteType.BATTLEGROUNDS_VISUAL_DOUBLE_HERO_BUDDY =>
                    Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_BUDDY_RECEIVED", "Received a Hero Buddy"),
                _ => null
            };
        }

        // What the game's click on one does: it's under the mouse, then clicked. Sent only when the last one's wait is
        // over (EmoteSpamBlocked); then the game closes them.
        private void SendEmote(BattlegroundsEmoteHandler handler, BattlegroundsEmoteOption option)
        {
            handler.HandleMouseOver(option);
            handler.HandleEmoteClicked();
            if (handler.AreEmotesActive())
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
            }
        }

        #endregion

        private void ClickCardForMovingOrPassing()
        {
            if (m_cardBeingRead == null)
            {
                return;
            }

            var card = m_cardBeingRead.GetCard();

            var playerBattlefield = GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone();
            var playerHand = GameState.Get().GetFriendlySidePlayer().GetHandZone();

            if (card.GetRow() == GameZone.Of(playerBattlefield) && playerBattlefield.GetCardCount() > 1)
            {
                ResetState();

                m_movingMinionWaitingForHold = true;

                Pointer.Click();
            }
            else if (card.GetRow() == GameZone.Of(playerHand) && GameMgr.Get().IsBattlegroundDuoGame())
            {
                ResetState();

                m_cardToPass = card.GetEntity();
                Ui.Output(this, Words.Format(WordKey.BATTLEGROUNDS_DUOS_GAMEPLAY_QUERY_PASS_CARD, EntityNames.GetEntityName(m_cardToPass)));
            }
        }

        private void QueryRefreshTavern()
        {
            ResetState();
            StopReadingCard();

            var refreshButtonCard = GetRefreshButtonCard();

            if (refreshButtonCard == null || (!m_viewingTeammatesBoard && !refreshButtonCard.IsInputEnabled()))
            {
                return;
            }

            m_refreshingTavern = true;
            var refreshCost = refreshButtonCard.GetEntity().GetCost();
            var refreshText = m_viewingTeammatesBoard
                ? Text.Get("ACCESSIBILITY_REWRITE_DUOS_REFRESH_COST", "Your teammate can refresh for {0} gold", refreshCost)
                : Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_QUERY_REFRESH_TAVERN_FOR_N_GOLD, refreshCost);

            if (refreshCost == 0)
            {
                var freeRefreshCountText = GetFreeRefreshCountText(refreshButtonCard);
                if (!string.IsNullOrEmpty(freeRefreshCountText))
                {
                    refreshText = SpokenText.CombineSentences(freeRefreshCountText, refreshText);
                }
            }

            Ui.Output(this, refreshText);

            var pingedText = CardWords.GetCardPingedText(refreshButtonCard.GetActor());
            if (pingedText != null)
            {
                Ui.Output(this, pingedText);
            }
        }

        private string GetFreeRefreshCountText(Card refreshButtonCard)
        {
            var freeRefreshCount = refreshButtonCard.GetEntity().GetTag(GAME_TAG.BACON_FREE_REFRESH_COUNT);
            if (freeRefreshCount <= 0)
            {
                return null;
            }

            return TextUtils.TryFormat(GameStrings.Get(GameStrings.GetKeywordTextKey(GAME_TAG.BACON_FREE_REFRESH_COUNT)), freeRefreshCount);
        }

        private void ForceRefreshTavern()
        {
            ResetState();
            StopReadingCard();

            ClickButtonCard(BattlegroundsGame.RefreshButton);
        }

        private void QueryFreezeOrUnfreezeTavern()
        {
            ResetState();
            StopReadingCard();

            if (IsTavernFrozen())
            {
                QueryUnfreezeTavern();
            }
            else
            {
                QueryFreezeTavern();
            }
        }

        // The tavern being looked at (your teammate's, on their board): its cards stay for the next turn
        private bool IsTavernFrozen()
        {
            var tavern = GetOpponentMinions();
            return Enumerable.Range(1, tavern.GetCardCount()).Any(slot => tavern.GetCardAtSlot(slot)?.GetEntity()?.IsFrozen() ?? false);
        }

        private void ForceFreezeOrUnfreezeTavern()
        {
            ResetState();
            StopReadingCard();

            ClickButtonCard(BattlegroundsGame.FreezeButton);
        }

        private void QueryUnfreezeTavern()
        {
            ResetState();
            StopReadingCard();

            var freezeButtonCard = GetFreezeButtonCard();

            if (freezeButtonCard == null || (!m_viewingTeammatesBoard && !freezeButtonCard.IsInputEnabled()))
            {
                return;
            }

            m_unfreezingTavern = true;

            Ui.Output(this, m_viewingTeammatesBoard
                ? Text.Get("ACCESSIBILITY_REWRITE_DUOS_TAVERN_FROZEN", "Your teammate's Tavern is frozen")
                : Words.Get(WordKey.BATTLEGROUNDS_GAMEPLAY_QUERY_UNFREEZE_TAVERN));

            var pingedText = CardWords.GetCardPingedText(freezeButtonCard.GetActor());
            if (pingedText != null)
            {
                Ui.Output(this, pingedText);
            }
        }

        private void QueryFreezeTavern()
        {
            ResetState();
            StopReadingCard();

            var freezeButtonCard = GetFreezeButtonCard();

            if (freezeButtonCard == null || (!m_viewingTeammatesBoard && !freezeButtonCard.IsInputEnabled()))
            {
                return;
            }

            m_freezingTavern = true;
            var freezeCost = freezeButtonCard.GetEntity().GetCost();

            if (m_viewingTeammatesBoard)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_DUOS_TAVERN_THAWED", "Your teammate's Tavern is not frozen"));
            }
            else if (freezeCost == 0)
            {
                Ui.Output(this, Words.Get(WordKey.BATTLEGROUNDS_GAMEPLAY_QUERY_FREEZE_TAVERN));
            }
            else
            {
                Ui.Output(this, Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_QUERY_FREEZE_TAVERN_FOR_N_GOLD, freezeCost));
            }

            var pingedText = CardWords.GetCardPingedText(freezeButtonCard.GetActor());
            if (pingedText != null)
            {
                Ui.Output(this, pingedText);
            }
        }

        private void QueryUpgradeTavern()
        {
            ResetState();
            StopReadingCard();

            var upgradeButtonCard = GetTavernUpgradeButtonCard();

            // None at the top tier, or before it's there
            if (upgradeButtonCard == null || upgradeButtonCard.GetEntity() == null)
            {
                Ui.Output(this, m_viewingTeammatesBoard
                    ? Text.Get("ACCESSIBILITY_REWRITE_DUOS_UPGRADE_UNAVAILABLE", "Your teammate can't upgrade the Tavern")
                    : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_CANT_UPGRADE_TAVERN", "Your tavern can't be upgraded"));
                return;
            }

            if (!m_viewingTeammatesBoard && !upgradeButtonCard.IsInputEnabled())
            {
                return;
            }

            m_upgradingTavern = true;
            var upgradeCost = upgradeButtonCard.GetEntity().GetCost();

            Ui.Output(this, m_viewingTeammatesBoard
                ? Text.Get("ACCESSIBILITY_REWRITE_DUOS_UPGRADE_COST", "Your teammate can upgrade for {0} gold", upgradeCost)
                : Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_QUERY_UPGRADE_TAVERN_FOR_N_GOLD, upgradeCost));

            var pingedText = CardWords.GetCardPingedText(upgradeButtonCard.GetActor());
            if (pingedText != null)
            {
                Ui.Output(this, pingedText);
            }
        }

        private void ForceUpgradeTavern()
        {
            ResetState();
            StopReadingCard();

            ClickButtonCard(BattlegroundsGame.UpgradeButton);
        }

        private void QueryDarkGift()
        {
            ResetState();
            StopReadingCard();

            var darkGiftCard = GetDarkGiftButtonCard();

            // Most games have none
            if (darkGiftCard == null || (!m_viewingTeammatesBoard && !darkGiftCard.IsInputEnabled()))
            {
                return;
            }

            m_buyingDarkGift = true;

            var darkGiftCost = darkGiftCard.GetEntity().GetCost();
            var darkGiftText = m_viewingTeammatesBoard
                ? Text.Get("ACCESSIBILITY_REWRITE_DUOS_DARK_GIFT_COST", "Your teammate can buy a Dark Gift for {0} gold", darkGiftCost)
                : Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_QUERY_BUY_DARK_GIFT, darkGiftCost);
            string extraText = darkGiftCard.GetEntity().GetCardTextInHand();

            Ui.Output(this, SpokenText.CombineLines(new() { extraText, darkGiftText }));

            var pingedText = CardWords.GetCardPingedText(darkGiftCard.GetActor());
            if (pingedText != null)
            {
                Ui.Output(this, pingedText);
            }
        }

        private void ForceBuyDarkGift()
        {
            ResetState();
            StopReadingCard();

            ClickButtonCard(BattlegroundsGame.DarkGiftButton);
        }

        private Card GetFreezeButtonCard() => m_viewingTeammatesBoard ? TeammateBoard.FreezeButton : BattlegroundsGame.FreezeButton;

        private Card GetRefreshButtonCard() => m_viewingTeammatesBoard ? TeammateBoard.RefreshButton : BattlegroundsGame.RefreshButton;

        private Card GetTavernUpgradeButtonCard() => m_viewingTeammatesBoard ? TeammateBoard.UpgradeButton : BattlegroundsGame.UpgradeButton;

        private Card GetDarkGiftButtonCard() => m_viewingTeammatesBoard ? TeammateBoard.DarkGiftButton : BattlegroundsGame.DarkGiftButton;

        protected override void Reset()
        {
            TimewarpAudio.Reset();
            base.Reset();
            m_minionPool?.Drop();
            m_minionPool = null;

            ResetState();
        }

        protected override bool IsSeeOpponentHeroPressed()
        {
            if (BattlegroundsGame.IsCombatPhase())
            {
                return KeyBinding.SEE_OPPONENT_HERO.IsPressed();
            }
            else
            {
                return KeyBinding.SEE_TAVERN.IsPressed();
            }
        }

        protected override bool IsSeePlayerHeroPowerPressed()
        {
            return KeyBinding.BATTLEGROUNDS_SEE_PLAYER_HERO_POWER.IsPressed();
        }

        protected override bool IsSeeOpponentHeroPowerPressed()
        {
            return KeyBinding.BATTLEGROUNDS_SEE_OPPONENT_HERO_POWER.IsPressed();
        }

        protected override void SeePlayerHeroPower() => ReadBoardPowers(false);

        // The opponent's keys: Shift+P, Shift+W and Shift+Q. During a fight they go to the cards on the board. While you
        // shop the other side is Bob's, so they say what your next opponent has, from the leaderboard; so do they in a
        // fight when there's no card for it (a quest reward that isn't earned yet).
        protected override void SeeOpponentHeroPower()
        {
            if (BattlegroundsGame.IsShopPhase())
            {
                ReadOpponents(PlayerPowers.HeroPowers, Words.Get(WordKey.GAMEPLAY_SEE_ZONE_OPPONENT_HERO_POWER_EMPTY));
            }
            else
            {
                ReadBoardPowers(true);
            }
        }

        private void ReadBoardPowers(bool opposing)
        {
            var state = GameState.Get();
            var player = opposing ? state.GetOpposingSidePlayer() : state.GetFriendlySidePlayer();
            var powers = m_viewingTeammatesBoard ? TeammateBoard.HeroPowers(opposing) : PlayerPowers.Live(player);
            var first = powers?.GetCardAtSlot(1)?.GetEntity();
            if (first != null)
            {
                // The game can still show a real power while the quest is pending.
                // Keep it available, including when only the second power has a card.
                if (first.IsHeroPower())
                {
                    var owner = BoardHero(player, opposing);
                    if (first.GetTag(GAME_TAG.ADDITIONAL_HERO_POWER_INDEX) > 0 ||
                        (owner != null && owner.HasTag(GAME_TAG.BACON_HERO_HEROPOWER_QUEST_REWARD_DATABASE_ID)
                            && !owner.HasTag(GAME_TAG.BACON_HERO_HEROPOWER_QUEST_REWARD_COMPLETED)))
                    {
                        var primary = PlayerPowers.ReplacementText(owner);
                        if (primary != null) Ui.Output(this, primary);
                    }
                }
                SeeZone(powers);
                return;
            }

            // No card to focus. Read the current hero's metadata without creating a target.
            var hero = BoardHero(player, opposing);
            if (opposing && !m_viewingTeammatesBoard)
            {
                ReadOpponents(PlayerPowers.HeroPowers, Words.Get(WordKey.GAMEPLAY_SEE_ZONE_OPPONENT_HERO_POWER_EMPTY));
                return;
            }
            var line = opposing ? SpokenText.CombineLines(PlayerPowers.HeroPowers(hero).Select(item => item.Line).ToList())
                : PlayerPowers.ReplacementText(hero);
            if (!opposing && (!string.IsNullOrEmpty(line) || m_curZone is VirtualZone { IsHeroPowerRow: true })) StopReadingCard();
            Ui.Output(this, !string.IsNullOrEmpty(line) ? line : Words.Get(opposing
                ? WordKey.GAMEPLAY_SEE_ZONE_OPPONENT_HERO_POWER_EMPTY : WordKey.GAMEPLAY_SEE_ZONE_PLAYER_HERO_POWER_EMPTY));
        }

        private List<Entity> GetOpponentHeroes()
        {
            if (BattlegroundsGame.IsShopPhase())
            {
                var next = BattlegroundsGame.NextOpponent;
                return next == null || next.m_parent == null ? new List<Entity>() : new LeaderboardItem(this, next.m_parent).GetHeroes();
            }
            var hero = GameState.Get().GetOpposingSidePlayer().GetHero();
            return hero == null ? new List<Entity>() : new List<Entity> { hero };
        }

        // none: what's said when they have nothing; null (silence) in a game without any
        private void ReadOpponents(Func<Entity, IEnumerable<PlayerPowers.Entry>> powers, string none)
        {
            var heroes = GetOpponentHeroes();
            if (heroes.Count == 0)
            {
                Ui.Output(this, CommonWords.MENU_NO_ITEMS);
                return;
            }
            var lines = new List<string>();
            var cards = new List<BattlegroundsLeaderboard.OpponentCard>();
            foreach (var hero in heroes)
            {
                var entries = powers(hero).ToList();
                var theirs = SpokenText.CombineLines(entries.Select(item => item.Line).ToList());
                if (theirs.Length > 0)
                {
                    // (In Duos your next opponents are two)
                    lines.Add(heroes.Count == 1 ? theirs : SpokenText.CombineWordsWithColon(hero.GetName(), theirs));
                    foreach (var item in entries) cards.Add(new BattlegroundsLeaderboard.OpponentCard(heroes.Count == 1 ? null : hero.GetName(), item));
                }
            }
            if (cards.Count > 0) BattlegroundsLeaderboard.Browse(cards);
            var said = lines.Count > 0 ? SpokenText.CombineLines(lines) : none;
            if (said != null)
            {
                Ui.Output(this, said);
            }
        }

        protected override void OnCardHovered(Card card)
        {
            var entity = card.GetEntity();
            if (entity.HasTag(GAME_TAG.BACON_PAIR_CANDIDATE))
            {
                Sounds.Play(SoundCue.BATTLEGROUNDS_HOVER_PAIR_CANDIDATE);
            }
            else if (entity.HasTag(GAME_TAG.BACON_TRIPLE_CANDIDATE))
            {
                Sounds.Play(SoundCue.BATTLEGROUNDS_HOVER_TRIPLE_CANDIDATE);
            }
            else if (entity.HasTag(GAME_TAG.BACON_DUO_PAIR_CANDIDATE_TEAMMATE))
            {
                Sounds.Play(SoundCue.BATTLEGROUNDS_HOVER_TEAMMATES_PAIR_CANDIDATE);
            }
            else if (entity.HasTag(GAME_TAG.BACON_DUO_TRIPLE_CANDIDATE_TEAMMATE))
            {
                Sounds.Play(SoundCue.BATTLEGROUNDS_HOVER_TEAMMATES_TRIPLE_CANDIDATE);
            }
        }

        #region Moving Minions

        private BoardSelection m_move;

        private void HandleMovingMinion()
        {
            if (KeyBinding.BACK.IsPressed())
            {
                CancelActionWithHeldCard();
                return;
            }
            // Confirm clears the move before the game processes the click. While the
            // original card is still held, don't start another move at its old slot.
            if (!m_movingMinion) return;
            var board = GameState.Get()?.GetFriendlySidePlayer()?.GetBattlefieldZone();
            bool confirm = KeyBinding.CONFIRM.IsPressed() || KeyBinding.SPACE.IsPressed();
            bool repeat = KeyBinding.READ_CUR_LINE.IsPressed();
            if (board == null || m_heldCard == null)
            {
                m_move = default;
                if (confirm || repeat) Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            if (m_prevState != MatchMode.MOVING_MINION) m_move = default;

            var slots = new BoardSlots<Card>(board.GetCards(), m_heldCard);
            bool announce = m_move.Update(slots, m_heldCard.GetZonePosition());
            if (!m_move.Ready)
            {
                if (announce || confirm || repeat) Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            bool aimed = Pointer.MoveToSlot(board, m_move.Slot, slots);
            if (repeat) RepeatPlacement(m_move, slots.Last, Player.Side.FRIENDLY);
            else if (announce) ReadMovePosition(slots);
            else if (confirm && PreparePlacement(DropHooks.Intent.Move, Player.Side.FRIENDLY, board, m_move.Slot, aimed))
                ConfirmActionByClicking();
        }

        private void ReadMovePosition(BoardSlots<Card> slots)
        {
            string question;
            if (m_move.Slot == slots.Last)
            {
                question = Words.Get(WordKey.BATTLEGROUNDS_GAMEPLAY_QUERY_MOVE_MINION_TO_LAST_POSITION);
            }
            else if (m_move.Slot == 1)
            {
                question = Words.Get(WordKey.BATTLEGROUNDS_GAMEPLAY_QUERY_MOVE_MINION_TO_FIRST_POSITION);
            }
            else
            {
                question = Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_QUERY_MOVE_MINION_BETWEEN,
                    GetPreferredCardName(m_move.Left), GetPreferredCardName(m_move.Right));
            }
            string count = Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_MOVE_COUNT", "{0} of {1}", m_move.Slot, slots.Last);
            Ui.Output(this, SpokenText.CombineSentences(count, question));
        }
        #endregion

        protected override string GetPreferredCardName(Card card)
        {
            return CardWords.GetInGameCardNameWithPremium(card);
        }

        // The card under the game's mouse, whether it takes clicks or not (the bgm-moused-over hook): while Bob is
        // speaking, or the tutorial highlights a button, the cards themselves say they aren't
        internal static Card MousedOver;

        protected override bool IsUnderMouse(Card card) => card == MousedOver;

        // The effects listed beside a card on the board can grow large enough to cover the hand
        protected override void UncoverHand()
        {
            if (MousedOver != null && typeof(ZonePlay).IsAssignableFrom(GameZone.TypeOf(MousedOver.GetRow()) ?? typeof(object)))
            {
                MousedOver.HideTooltip();
            }
        }

        private int GetTavernTier(Player player)
        {
            return player.GetTag(GAME_TAG.PLAYER_TECH_LEVEL);
        }

        internal override void OnOpponentHeroChanged()
        {
            if (BattlegroundsGame.IsCombatPhase())
            {
                OnBattlegroundsCombatPhaseStart();
            }
        }

        internal override void OnAnyHeroGainedAtk()
        {
            if (BattlegroundsGame.IsCombatPhase())
            {
                OnCombatPhaseCombatEnded();
            }
        }

        internal override void OnPlayerAvailableResourcesChanged(int before, int after)
        {
            if (m_isShopPhase)
            {
                if (after > before)
                {
                    ReadAvailablePlayerResources();
                }
                else
                {
                    ReadRemainingPlayerResources();
                }
            }
        }

        private void ResetStateBetweenPhases()
        {
            ResetState(); // (a question the turn's end left unanswered would have the next turn's first Enter)
            m_wasShopPhasePopupShown = false;
            m_isShopPhase = false;
            m_isCombatPhase = false;
            BattlegroundsLeaderboard.Close();
        }

        internal override void OnFirstTaskListStart()
        {
            OnBattlegroundsShopPhasePopupShown(); // Not really shown for reconnects, but..
        }

        internal override void OnMainActionStep()
        {
            // We're guaranteed to have gold etc. refreshed when MAIN_ACTION starts
            if (!m_isShopPhase && m_wasShopPhasePopupShown)
            {
                OnBattlegroundsShopPhaseStart();
            }
        }

        internal override void OnMainStepEnd()
        {
            if (m_isCombatPhase)
            {
                AnnounceWaitingCombatOpponent(true);
                if (!CombatResolved)
                {
                    CombatResolved = true;
                    SayNews(Words.Get(WordKey.GAMEPLAY_GAME_OVER_TIED));
                }
            }

            m_isCombatPhase = false;
        }

        #region Mulligan i.e. Choose Hero

        private bool m_confirmingHero;

        private bool m_rerollingHero;

        private bool m_waitingForRerollResponse;

        // The game isn't told when the server refuses a reroll: the hero choice's keys come back after this many seconds
        private const float RerollAnswerTime = 5f;
        private float m_rerollAskedAt;

        private Entity m_heroBeingRerolled;

        private string m_originalHeroId;
        private bool m_unlockRequested;
        private int m_teammateHighlight;
        private bool m_teammateConfirming;

        private bool m_waitingForOpponentsToChooseHero;

        private string m_prevWaitingText; // Used for reading x players ready whenever a new player becomes ready

        private UiList<CardItem> m_teammatesMulliganCards;

        private bool HandleGuide()
        {
            if (m_minionPool != null) return m_minionPool.HandleInput();
            if (m_typeFilterMenu != null || !KeyBinding.BATTLEGROUNDS_GUIDE.IsPressed()) return false;
            if (m_waitingForRerollResponse || m_movingMinionWaitingForHold || InputManager.Get()?.GetHeldCard() != null) return true;
            ClearQuestions();
            m_confirmingHero = false;
            CloseBoard();
            m_minionPool = MinionPoolBrowser.Open(this, () => m_minionPool = null);
            return true;
        }

        private void HandleChooseHeroInput()
        {
            if (m_mulliganCards == null)
            {
                return; // yield
            }

            if (m_justReconnected)
            {
                m_justReconnected = false;
            }

            ReadLateTypes();

            var wasViewingTeammatesBoard = m_viewingTeammatesBoard;
            UpdateViewingTeammate();
            CheckPortal();

            if (m_viewingTeammatesBoard || (!m_waitingForRerollResponse && m_teammatesMulliganCards?.Count > 0))
            {
                HandleDuosPortalInput();
            }

            var mulliganCards = GetCurrentMulliganCards();

            if (wasViewingTeammatesBoard != m_viewingTeammatesBoard ||
                (m_viewingTeammatesBoard && mulliganCards?.Count > 0 && !mulliganCards.IsReading()))
            {
                // ClearQuestions already drops the reroll prompt on a switch, leaving submitted requests intact.
                m_confirmingHero = false;
                mulliganCards?.StartReading();
            }

            if (HandleGuide())
            {
                if (m_waitingForOpponentsToChooseHero) ReadNumberOfReadyPlayers();
                return;
            }
            HandlePingCardInput();

            if (!m_viewingTeammatesBoard)
            {
                if (m_waitingForRerollResponse)
                {
                    HandleWaitingForRerollResponse();
                    return;
                }

                if (m_rerollingHero && HandleRerollingHero())
                {
                    return;
                }

                if (KeyBinding.CONFIRM.IsPressed())
                {
                    if (m_waitingForOpponentsToChooseHero)
                    {
                        ReadNumberOfReadyPlayers(true);
                    }
                    else if (mulliganCards?.GetItemBeingRead()?.GetCard()?.GetEntity() is Entity current && current.HasTag(GAME_TAG.BACON_LOCKED_MULLIGAN_HERO))
                    {
                        m_confirmingHero = false;
                        Ui.Output(this, HeroChoiceCard.Title(current));
                    }
                    else if (m_confirmingHero)
                    {
                        Reflect.Call(MulliganManager.Get(), "OnMulliganButtonReleased", new object[] { null });
                    }
                    else
                    {
                        Pointer.Click(m_mulliganCards.GetItemBeingRead().GetCard());
                        m_confirmingHero = true;
                        Ui.Output(this, CommonWords.GLOBAL_PRESS_ENTER_TO_CONFIRM_OR_BACKSPACE_TO_CANCEL);
                    }
                }
                else if (KeyBinding.BACK.IsPressed() && m_confirmingHero)
                {
                    m_confirmingHero = false;
                    m_mulliganCards.StartReading();
                }
                else if (KeyBinding.REFRESH_TAVERN.IsPressed() && !m_confirmingHero && !m_waitingForOpponentsToChooseHero)
                {
                    QueryRerollCurrentHero();
                }
                else if (KeyBinding.FORCE_REFRESH_TAVERN.IsPressed() && !m_confirmingHero && !m_waitingForOpponentsToChooseHero)
                {
                    TryRerollCurrentHero();
                }
            }

            if (KeyBinding.BATTLEGROUNDS_READ_RACES_IN_GAME.IsPressed())
            {
                ReadRacesAndAnomaly();
            }
            else if (KeyBinding.SEE_PLAYER_MANA.IsPressed())
            {
                ReadPlayerRerollTokens(forceRead: true);
            }
            else if (mulliganCards?.Count > 0 && !m_confirmingHero && (m_viewingTeammatesBoard || !m_waitingForOpponentsToChooseHero))
            {
                mulliganCards.HandlePopupInput();
                Pointer.MoveTo(mulliganCards.GetItemBeingRead().GetCard());
            }

            // How many are ready is said each time it changes
            if (m_waitingForOpponentsToChooseHero)
            {
                ReadNumberOfReadyPlayers();
            }
        }

        private UiList<CardItem> GetCurrentMulliganCards()
        {
            return m_viewingTeammatesBoard ? m_teammatesMulliganCards : m_mulliganCards;
        }

        private bool HandleRerollingHero()
        {
            return HandleSmoothConfirmOrCancel(TryRerollCurrentHero, ResetState, KeyBinding.REFRESH_TAVERN);
        }

        private void QueryRerollCurrentHero()
        {
            if (!HeroRerollEnabled())
            {
                return;
            }

            var hero = m_mulliganCards.GetItemBeingRead().GetCard().GetEntity();
            if (!hero.ShouldShowHeroRerollButton())
            {
                Ui.Output(this, HeroChoiceCard.Title(hero));
                return;
            }
            int cost = hero.BaconFreeRerollLeft() > 0 ? 0 : 1;
            Ui.Output(this, hero.HasTag(GAME_TAG.BACON_LOCKED_MULLIGAN_HERO)
                ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_UNLOCK_COST", "Unlock this hero for {0} |4(token,tokens)?", cost)
                : Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_QUERY_REROLL_HERO, cost));
            m_rerollingHero = true;
        }

        private void HandleWaitingForRerollResponse()
        {
            if (m_heroBeingRerolled.GetCardId() == m_originalHeroId &&
                (!m_unlockRequested || m_heroBeingRerolled.HasTag(GAME_TAG.BACON_LOCKED_MULLIGAN_HERO)) &&
                Time.realtimeSinceStartup - m_rerollAskedAt < RerollAnswerTime)
            {
                return;
            }
            m_mulliganCards.StartReadingFromIndex(m_mulliganCards.GetItemBeingReadIndex());
            ForgetReroll();
        }

        private void ForgetReroll()
        {
            m_rerollingHero = false;
            m_waitingForRerollResponse = false;
            m_heroBeingRerolled = null;
            m_unlockRequested = false;
            m_originalHeroId = null;
        }

        public void OnBattlegroundsHeroRerollRequested(Entity hero)
        {
            m_waitingForRerollResponse = true;
            m_rerollAskedAt = Time.realtimeSinceStartup;
            m_heroBeingRerolled = hero;
            m_originalHeroId = hero.GetCardId();
            m_unlockRequested = hero.HasTag(GAME_TAG.BACON_LOCKED_MULLIGAN_HERO);
        }

        private void TryRerollCurrentHero()
        {
            m_rerollingHero = false; // answered: the next Enter chooses the new hero
            if (!HeroRerollEnabled())
            {
                return;
            }

            var currentHero = m_mulliganCards.GetItemBeingRead().GetCard();
            if (!currentHero.GetEntity().ShouldShowHeroRerollButton())
            {
                Ui.Output(this, HeroChoiceCard.Title(currentHero.GetEntity()));
                return;
            }
            var canReroll = currentHero.GetEntity().ShouldEnableRerollButton();
            if (canReroll <= Entity.RerollButtonEnableResult.UNLOCK)
            {
                GameUi.Part<PlayerLeaderboardMainCardActor>(currentHero.GetActor())?.GetHeroRerollButton()?.TriggerRelease();
                return;
            }

            string key = null;
            switch (canReroll)
            {
                case Entity.RerollButtonEnableResult.OUT_OF_CURRENCY:
                    key = "GLUE_BACON_TOOLTIP_REROLL_BUTTON_NOT_ENOUGH_CURRENCY_DESC";
                    break;
                case Entity.RerollButtonEnableResult.HERO_REROLL_LIMITATION_REACHED:
                    key = "GLUE_BACON_TOOLTIP_REROLL_BUTTON_LIMIT_REACHED_DESC";
                    break;
                case Entity.RerollButtonEnableResult.INSUFFICIENT_MULLIGAN_TIME_LEFT:
                    key = "GLUE_BACON_TOOLTIP_REROLL_BUTTON_INSUFFICIENT_MULLIGAN_TIME_DESC";
                    break;
                default:
                    break;
            }
            if (!string.IsNullOrEmpty(key))
            {
                Ui.Output(this, GameStrings.Get(key));
            }
        }

        internal static bool HeroRerollEnabled()
        {
            return GameState.Get().GetGameEntity().HasTag(GAME_TAG.BACON_MULLIGAN_HERO_REROLL_ACTIVE);
        }

        internal override void OnEnterMultiplayerWaitingArea(List<Card> startingCards, string mulliganBannerText, string mulliganBannerSubtitleText, NormalButton confirmButton)
        {
            ReadRacesAndAnomaly(atStart: true);

            ReadPlayerRerollTokens();

            if (mulliganBannerText != null) Ui.Output(this, mulliganBannerText);
            if (mulliganBannerSubtitleText != null) Ui.Output(this, mulliganBannerSubtitleText);

            try
            {
                m_mulliganConfirmButton = confirmButton;
                m_mulliganCards = HeroList(startingCards);
                m_mulliganCards.StartReading();
                m_prevWaitingText = null;
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
        }

        public override void EndMulligan()
        {
            ForgetReroll();
            m_waitingForOpponentsToChooseHero = false;
            m_confirmingHero = false;
            m_mulliganCards = null;
            m_mulliganConfirmButton = null;

            TransitionFromMulliganToGame();
        }

        public override void WaitingForOpponentToFinishMulligan()
        {
            ReadNumberOfReadyPlayers();

            m_confirmingHero = false;
            m_waitingForOpponentsToChooseHero = true;
        }

        private void ReadNumberOfReadyPlayers(bool forceRead = false)
        {
            var waitingText = Words.Format(WordKey.UI_BATTLEGROUNDS_MULLIGAN_PLAYERS_READY, BattlegroundsGame.PlayersReady, BattlegroundsGame.PlayersInGame);

            if (m_prevWaitingText != waitingText || forceRead)
            {
                Ui.Output(this, waitingText);
            }

            m_prevWaitingText = waitingText;
        }

        internal void OnTeammateMulliganEntitiesReceived(List<Card> cards)
        {
            m_teammatesMulliganCards = HeroList(cards);
            m_teammateHighlight = 0;
        }

        // The viewer can send the same highlight repeatedly. Only read a change on
        // their board. Choosing the hero for good is a separate event on both boards.
        internal void OnTeammateHeroHighlight(int id, bool confirming)
        {
            if (id == m_teammateHighlight && confirming == m_teammateConfirming) return;
            m_teammateHighlight = id;
            m_teammateConfirming = confirming;
            if (id <= 0 || !TeammateBoard.IsShown || m_teammatesMulliganCards == null) return;
            var hero = m_teammatesMulliganCards.Items.Select(item => item.GetCard()?.GetEntity()).FirstOrDefault(e => e?.GetEntityId() == id);
            if (hero == null) return;
            Ui.Output(this, confirming
                ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PARTNER_CONFIRMING", "Your teammate is confirming {0}", hero.GetName())
                : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PARTNER_SELECTED", "Your teammate selected {0}", hero.GetName()));
        }

        private UiList<CardItem> HeroList(IEnumerable<Card> heroes) => new UiList<CardItem>(this, heroes.Select(hero => (CardItem)new HeroChoiceCard(this, hero)).ToList());

        internal void OnTeammateChoseHero(Card chosenHero)
        {
            if (chosenHero?.GetEntity() == null) return;
            // The viewer discards the other heroes immediately, even before the portal switches back.
            m_teammatesMulliganCards = HeroList(new[] { chosenHero });
            m_teammatesMulliganCards.ContinueSilentlyFrom(0);
            SayNews(Words.Format(WordKey.BATTLEGROUNDS_DUOS_GAMEPLAY_TEAMMATE_CHOSE_HERO, chosenHero.GetEntity().GetName()));

            if (m_viewingTeammatesBoard)
            {
                PushPortal();
            }
        }

        private void ReadPlayerRerollTokens(bool forceRead = false)
        {
            if (!HeroRerollEnabled())
            {
                return;
            }

            long tokens = NetCache.Get().GetBattlegroundsTokenBalance();
            if (forceRead || tokens > 0)
            {
                Ui.Output(this, Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_TOKENS, tokens));
            }
        }

        #endregion

        #region Duos: the rows and cards of the board you're looking at

        protected override IZone GetPlayerHand() => m_viewingTeammatesBoard ? TeammateBoard.Hand : base.GetPlayerHand();

        protected override IZone GetPlayerMinions() => m_viewingTeammatesBoard ? TeammateBoard.Minions : base.GetPlayerMinions();

        protected override IZone GetOpponentMinions()
        {
            if (m_viewingTeammatesBoard)
            {
                return TeammateBoard.OpposingMinions;
            }
            return m_curState == MatchMode.SHOP_CHOICE ? GameZone.Of(BattlegroundsGame.ShopChoices) : base.GetOpponentMinions();
        }

        protected override IZone GetPlayerSecrets() => m_viewingTeammatesBoard ? TeammateBoard.Secrets : base.GetPlayerSecrets();

        protected override Card GetPlayerHero() => m_viewingTeammatesBoard ? TeammateBoard.Hero : base.GetPlayerHero();

        protected override Card GetOpponentHero() => m_viewingTeammatesBoard ? TeammateBoard.OpposingHero : base.GetOpponentHero();

        private Card GetHeroBuddyCard() => m_viewingTeammatesBoard ? TeammateBoard.HeroBuddy : TB_BaconShop.GetHeroBuddyCard(Player.Side.FRIENDLY);

        #endregion

        #region Duos pings
        internal void OnEntityPinged(Actor actor, TEAMMATE_PING_TYPE pingType)
        {
            string fullName = GetPingedActorName(actor);
            var pingName = GetPingName(pingType);

            var msg = Words.Format(WordKey.BATTLEGROUNDS_DUOS_GAMEPLAY_ENTITY_PINGED, fullName, pingName);
            Ui.Output(this, msg);
            PlayHistory.Get().AddEntry(msg);
            PlayPingSound(pingType);
        }

        internal static string GetPingName(TEAMMATE_PING_TYPE pingType)
        {
            WordKey key = null;
            switch (pingType)
            {
                case TEAMMATE_PING_TYPE.EXCLAMATION:
                    key = WordKey.BATTLEGROUNDS_DUOS_GAMEPLAY_PING_EXCLAMATION;
                    break;
                case TEAMMATE_PING_TYPE.CHECK:
                    key = WordKey.BATTLEGROUNDS_DUOS_GAMEPLAY_PING_CHECK;
                    break;
                case TEAMMATE_PING_TYPE.CROSS:
                    key = WordKey.BATTLEGROUNDS_DUOS_GAMEPLAY_PING_CROSS;
                    break;
                case TEAMMATE_PING_TYPE.WARP:
                    key = WordKey.BATTLEGROUNDS_DUOS_GAMEPLAY_PING_WARP;
                    break;
                case TEAMMATE_PING_TYPE.QUESTION:
                    key = WordKey.BATTLEGROUNDS_DUOS_GAMEPLAY_PING_QUESTION;
                    break;
            }

            if (key != null)
            {
                return Words.Get(key);
            }
            return "";
        }

        private static void PlayPingSound(TEAMMATE_PING_TYPE pingType)
        {
            SoundCue sound = null;
            switch (pingType)
            {
                case TEAMMATE_PING_TYPE.CHECK:
                    sound = SoundCue.BATTLEGROUNDS_DUOS_PING_CHECK;
                    break;
                case TEAMMATE_PING_TYPE.CROSS:
                    sound = SoundCue.BATTLEGROUNDS_DUOS_PING_CROSS;
                    break;
                case TEAMMATE_PING_TYPE.WARP:
                    sound = SoundCue.BATTLEGROUNDS_DUOS_PING_WARP;
                    break;
                case TEAMMATE_PING_TYPE.QUESTION:
                    sound = SoundCue.BATTLEGROUNDS_DUOS_PING_QUESTION;
                    break;
            }

            if (sound != null)
            {
                Sounds.Play(sound);
            }
        }

        private static string GetPingedActorName(Actor actor)
        {
            var actorName = EntityNames.GetName(actor.GetEntity());
            var fullName = Words.Format(TeammateBoard.IsOnIt(actor) ? WordKey.BATTLEGROUNDS_DUOS_GAMEPLAY_TEAMMATES_ENTITY_FULL_NAME : WordKey.GAMEPLAY_DIFF_PLAYER_ENTITY_FULL_NAME, actorName);
            return fullName;
        }

        private IEnumerator FastApplyPingToActor(Actor actor, TEAMMATE_PING_TYPE pingType)
        {
            if (actor.ArePingsBlocked())
            {
                yield break;
            }

            if (actor.GetActivePingType() == pingType)
            {
                actor.RemovePingAndNotifyTeammate();
                yield break;
            }
            else if (actor.GetActivePingType() != TEAMMATE_PING_TYPE.INVALID)
            {
                actor.RemovePingAndNotifyTeammate();
                yield return new WaitForSeconds(0.25f);
            }

            Network.Get().SendPingTeammateEntity(actor.GetEntity().GetEntityId(), (int)pingType, TeammateBoard.IsOnIt(actor));
            actor.ActivatePing(pingType);
        }

        private Actor GetActorToPing()
        {
            if (m_curPhase == MatchPhase.MULLIGAN)
            {
                var mulliganCards = GetCurrentMulliganCards();
                return mulliganCards?.GetItemBeingRead()?.GetCard()?.GetActor();
            }
            else if (m_freezingTavern || m_unfreezingTavern)
            {
                return GetFreezeButtonCard()?.GetActor();
            }
            else if (m_refreshingTavern)
            {
                return GetRefreshButtonCard()?.GetActor();
            }
            else if (m_upgradingTavern)
            {
                return GetTavernUpgradeButtonCard()?.GetActor();
            }
            else if (m_buyingDarkGift)
            {
                return GetDarkGiftButtonCard()?.GetActor();
            }

            return m_cardBeingRead?.GetCard()?.GetActor();
        }

        private void ReadLastPingedCard()
        {
            var actor = TeammateBoard.LastPinged?.GetActor();

            if (actor == null)
            {
                Ui.Output(this, Words.Get(WordKey.BATTLEGROUNDS_DUOS_GAMEPLAY_NO_PING));
            }
            else
            {
                var actorName = GetPingedActorName(actor);
                Ui.Output(this, SpokenText.CombineWordsWithColon(actorName, GetPingName(actor.GetActivePingType())));
            }
        }

        private IEnumerator JumpToLastPingedCard()
        {
            var card = TeammateBoard.LastPinged;
            if (card == null)
            {
                yield break;
            }
            if (TeammateBoard.IsOnIt(card.GetActor()) && !m_viewingTeammatesBoard)
            {
                PushPortal();
                // Until the mod is on their board too (that lets go of the card you were on), or the game didn't switch
                // (CheckPortal says so)
                float giveUpAt = Time.realtimeSinceStartup + 3f;
                while (!m_viewingTeammatesBoard)
                {
                    if (Time.realtimeSinceStartup > giveUpAt)
                    {
                        yield break;
                    }
                    yield return null;
                }
            }
            if (m_curPhase == MatchPhase.MULLIGAN)
            {
                var mulliganCards = GetCurrentMulliganCards();
                int index = mulliganCards?.Items.FindIndex(hero => hero.GetCard() == card) ?? -1;
                if (index >= 0)
                {
                    mulliganCards.StartReadingFromIndex(index);
                }
            }
            else
            {
                FocusOnCard(card, true);
            }
        }

        private void HandlePingCardInput()
        {
            if (!GameMgr.Get().IsBattlegroundDuoGame() || m_heldCard != null)
            {
                return;
            }

            if (KeyBinding.BATTLEGROUNDS_DUOS_READ_LAST_PINGED_CARD.IsPressed())
            {
                ReadLastPingedCard();
            }
            else if (KeyBinding.BATTLEGROUNDS_DUOS_JUMP_TO_LAST_PINGED_CARD.IsPressed())
            {
                Gameplay.Get().StartCoroutine(JumpToLastPingedCard());
            }

            if (!InputManager.Get().PermitDecisionMakingInput() || GetActorToPing() == null)
            {
                return;
            }
            if (KeyBinding.BATTLEGROUNDS_DUOS_PING_CHECK.IsPressed())
            {
                PingCurrentCard(TEAMMATE_PING_TYPE.CHECK);
            }
            else if (KeyBinding.BATTLEGROUNDS_DUOS_PING_CROSS.IsPressed())
            {
                PingCurrentCard(TEAMMATE_PING_TYPE.CROSS);
            }
            else if (KeyBinding.BATTLEGROUNDS_DUOS_PING_QUESTION.IsPressed())
            {
                PingCurrentCard(TEAMMATE_PING_TYPE.QUESTION);
            }
            else if (KeyBinding.BATTLEGROUNDS_DUOS_PING_WARP.IsPressed())
            {
                PingCurrentCard(TEAMMATE_PING_TYPE.WARP);
            }
        }

        private void PingCurrentCard(TEAMMATE_PING_TYPE pingType)
        {
            Gameplay.Get().StartCoroutine(FastApplyPingToActor(GetActorToPing(), pingType));
        }
        #endregion

        internal void OnTeammateChoices()
        {
            m_teammatesChoiceCards = new UiList<BattlegroundsCard>(this, TeammateBoard.Choices.Select(card => new BattlegroundsCard(this, card)).ToList());
        }

        #region Help

        protected override string GetMulliganHelp()
        {
            var ret = new List<string>();
            ret.Add(m_mulliganCards?.GetHelp(false));
            ret.Add(GuideHelp);
            if (HeroRerollEnabled())
            {
                ret.Add(Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_HERO_REROLL_HELP, KeyBinding.REFRESH_TAVERN));
            }
            return WithTimerHelp(SpokenText.CombineLines(ret));
        }

        protected override string GetPlayingHelp()
        {
            if (IsBoardOpen)
            {
                return base.GetPlayingHelp();
            }
            if (BattlegroundsLeaderboard.IsOpen)
            {
                return BattlegroundsLeaderboard.GetHelp();
            }
            if (BattlegroundsGame.IsCombatPhase())
            {
                return GetCombatHelp();
            }
            if (!m_viewingTeammatesBoard)
            {
                return base.GetPlayingHelp();
            }

            var lines = new List<string>();
            switch (m_curState)
            {
                case MatchMode.VIEWING_TEAMMATES_TIMEWARP:
                    lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_HELP_TEAMMATES_TIMEWARP", "Your teammate is in a Timewarp. Use {0} and the arrow keys to browse what they can buy. Press {1} to read how much chronum they have", KeyBinding.SEE_OPPONENT_MINIONS, KeyBinding.SEE_PLAYER_MANA));
                    break;
                case MatchMode.VIEWING_TEAMMATES_CHOICES:
                    lines.Add(m_teammatesChoiceCards?.GetHelp(false));
                    break;
                case MatchMode.TEAMMATES_CHOICES_HIDDEN:
                    lines.Add(GetHiddenChoiceHelp());
                    break;
                case MatchMode.VIEWING_TEAMMATES_BOARD:
                    lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_HELP_TEAMMATES_BOARD", "You're on your teammate's board. Press {0} for their hand, {1} for their minions, {2} for their tavern and {3} for their gold", KeyBinding.SEE_PLAYER_HAND, KeyBinding.SEE_PLAYER_MINIONS, KeyBinding.SEE_OPPONENT_MINIONS, KeyBinding.SEE_PLAYER_MANA));
                    lines.Add(Text.Get("ACCESSIBILITY_REWRITE_DUOS_HELP_TAVERN", "Press {0} for the upgrade price, {1} for the refresh price, {2} for the freeze status and {3} for the Dark Gift price",
                        KeyBinding.UPGRADE_TAVERN, KeyBinding.REFRESH_TAVERN, KeyBinding.FREEZE_TAVERN, KeyBinding.BATTLEGROUNDS_BUY_DARK_GIFT));
                    lines.Add(QuestKeysHelp());
                    break;
                default:
                    return base.GetPlayingHelp();
            }
            lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_HELP_BACK_TO_YOUR_BOARD", "Press {0} to go back to your board", KeyBinding.BATTLEGROUNDS_DUOS_SWITCH_TO_TEAMMATES_BOARD));
            return SpokenText.CombineLines(lines);
        }

        // Also available when quests come only from a hero power. Reading help
        // must not rebuild a virtual row and change the player's focus.
        private string QuestKeysHelp()
        {
            var state = GameState.Get();
            bool Quest(Entity hero) => hero != null && hero.HasTag(GAME_TAG.BACON_HERO_HEROPOWER_QUEST_REWARD_DATABASE_ID);
            if (!state.BattlegroundsAllowQuests() && !Quest(BoardHero(state.GetFriendlySidePlayer(), false))
                && !(BattlegroundsGame.IsShopPhase() ? GetOpponentHeroes().Any(Quest) : Quest(BoardHero(state.GetOpposingSidePlayer(), true))))
                return null;
            return Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_HELP_QUEST_KEYS",
                "Press {0} for quest rewards or {1} for your opponent's. A reward in a hero power slot is also on {2} or {3}.",
                KeyBinding.SEE_PLAYER_WEAPON, KeyBinding.SEE_OPPONENT_WEAPON,
                KeyBinding.BATTLEGROUNDS_SEE_PLAYER_HERO_POWER, KeyBinding.BATTLEGROUNDS_SEE_OPPONENT_HERO_POWER);
        }

        // What there is to read during a fight
        private static string GuideHelp => Text.Get("ACCESSIBILITY_REWRITE_GUIDE_OPEN", "Press {0} for the guide to minions and Tavern spells in this game", KeyBinding.BATTLEGROUNDS_GUIDE);
        private static string TurnHelp => Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TURN_HELP", "Press {0} to hear the turn or combat number", KeyBinding.SEE_HISTORY);
        private static string BuddyHelp => GameState.Get().BattlegroundAllowBuddies()
            ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_HELP_THEIR_BUDDY", "Press {0} to read your opponent's buddy", KeyBinding.SEE_OPPONENT_DECK) : null;

        private string GetCombatHelp() => SpokenText.CombineLines(new List<string>
        {
            TurnHelp,
            GuideHelp,
            BuddyHelp,
            Sayings.GAMEPLAY_SEE_PLAYER_MINIONS_HELP.GetLocalizedText(),
            Sayings.GAMEPLAY_SEE_OPPONENT_MINIONS_HELP.GetLocalizedText(),
            QuestKeysHelp(),
            Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_NEXT_OPPONENT_STATS_HELP, KeyBinding.BATTLEGROUNDS_READ_NEXT_OPPONENT_STATS),
            Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_MY_STATS_HELP, KeyBinding.BATTLEGROUNDS_READ_MY_STATS),
            Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_LEADERBOARD_HELP, KeyBinding.BATTLEGROUNDS_READ_LEADERBOARD),
        });

        protected override string GetMainOptionModeHelp()
        {
            if (!m_isShopPhase)
            {
                return "";
            }

            // The same keys whatever is going on: many, so help here doesn't follow what you're doing
            var lines = new List<string>();

            lines.Add(Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_GOLD_HELP, KeyBinding.SEE_PLAYER_MANA));
            lines.Add(TurnHelp);
            lines.Add(Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_TAVERN_INFORMATION_HELP, KeyBinding.SEE_TAVERN));
            if (GameState.Get().BattlegroundAllowBuddies())
            {
                lines.Add(Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_HERO_BUDDY_HELP, KeyBinding.BATTLEGROUNDS_READ_HERO_BUDDY));
            }
            if (GameState.Get().BattlegroundsAllowTrinkets())
            {
                lines.Add(Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_TRINKETS_HELP, KeyBinding.BATTLEGROUNDS_READ_TRINKETS));
            }
            lines.Add(Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_NEXT_OPPONENT_STATS_HELP, KeyBinding.BATTLEGROUNDS_READ_NEXT_OPPONENT_STATS));
            lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_HELP_OPPONENT_HERO_POWER", "Press {0} to read your next opponent's hero power", KeyBinding.BATTLEGROUNDS_SEE_OPPONENT_HERO_POWER));
            lines.Add(BuddyHelp);
            lines.Add(QuestKeysHelp());
            if (GameState.Get().BattlegroundsAllowTrinkets())
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_HELP_OPPONENT_TRINKETS", "Press {0} to read your next opponent's trinkets", KeyBinding.BATTLEGROUNDS_READ_OPPONENT_TRINKETS));
            }
            lines.Add(Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_MY_STATS_HELP, KeyBinding.BATTLEGROUNDS_READ_MY_STATS));
            lines.Add(Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_LEADERBOARD_HELP, KeyBinding.BATTLEGROUNDS_READ_LEADERBOARD));
            lines.Add(Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_RACES_IN_GAME_HELP, KeyBinding.BATTLEGROUNDS_READ_RACES_IN_GAME));
            lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_HELP_TYPE_FILTER", "Press {0} to choose which minion types Bob's Tavern shows. In that list, Space checks or unchecks a type, Enter applies your choices and Backspace leaves the filter as it was. In Duos you and your teammate each have a filter for your own tavern: Tab and Shift+Tab in that list switch between them.", KeyBinding.BATTLEGROUNDS_TYPE_FILTER));
            lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_HELP_PAUSE_FILTER", "Press {0} to turn the type filter off for a while, and again to turn it back on.", KeyBinding.BATTLEGROUNDS_TYPE_FILTER_PAUSE));
            lines.Add(GuideHelp);
            lines.Add(GameBoardHelp);
            lines.Add(Words.Format(WordKey.GAMEPLAY_READ_PLAYER_HERO_POWER_HELP, KeyBinding.BATTLEGROUNDS_SEE_PLAYER_HERO_POWER));
            lines.Add(Words.Format(WordKey.BATTLEGROUNDS_TUTORIAL_READ_TIME_REMAINING, KeyBinding.READ_TURN_TIME));
            lines.Add(Words.Format(WordKey.BATTLEGROUNDS_TUTORIAL_MINION_UPGRADE_TAVERN_TUTORIAL_OVERRIDE, KeyBinding.UPGRADE_TAVERN, KeyBinding.CONFIRM));
            lines.Add(Words.Format(WordKey.BATTLEGROUNDS_TUTORIAL_REFRESH_TUTORIAL_OVERRIDE, KeyBinding.REFRESH_TAVERN, KeyBinding.CONFIRM));
            lines.Add(Words.Format(WordKey.BATTLEGROUNDS_TUTORIAL_FREEZE_TUTORIAL_OVERRIDE, KeyBinding.FREEZE_TAVERN, KeyBinding.CONFIRM));
            lines.Add(Words.Format(WordKey.BATTLEGROUNDS_TUTORIAL_MINION_MOVE_TUTORIAL_OVERRIDE, KeyBinding.SEE_PLAYER_MINIONS, KeyBinding.SPACE));
            lines.Add(Words.Format(WordKey.BATTLEGROUNDS_TUTORIAL_DRAGBUY_TUTORIAL_OVERRIDE, KeyBinding.SEE_OPPONENT_MINIONS, KeyBinding.CONFIRM));
            lines.Add(Words.Format(WordKey.BATTLEGROUNDS_TUTORIAL_DRAGSELL_TUTORIAL_OVERRIDE, KeyBinding.SEE_PLAYER_MINIONS, KeyBinding.CONFIRM));
            // Mac apps can reserve Option+Space globally. Give the Return shortcut first.
            var space = KeyBinding.BATTLEGROUNDS_ACTIVATE_MINION;
            var enter = KeyBinding.BATTLEGROUNDS_ACTIVATE_MINION_ALT;
            bool mac = ModOptionsPopup.MacKeys;
            lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_HELP_ACTIVATE", "Press {0} or {1} on one of your minions to activate its ability.", mac ? enter : space, mac ? space : enter));
            lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_HELP_MARK", "Press {0} on one of your minions to mark it, and again to unmark it. A marked minion can't be sold.", KeyBinding.BATTLEGROUNDS_MARK_MINION));

            return SpokenText.CombineLines(lines);
        }

        protected override string GetOpponentTurnHelp()
        {
            // No-op
            return "";
        }

        public override string GetHelp()
        {
            var gameEntity = GameState.Get().GetGameEntity();
            if (gameEntity is TB_BaconShop_Tutorial)
            {
                return ((TB_BaconShop_Tutorial)gameEntity).GetHelp();
            }
            if (m_minionPool != null)
            {
                return m_minionPool.GetHelp();
            }
            if (m_emotes != null && BattlegroundsEmoteHandler.TryGetActiveInstance(out _))
            {
                return m_emotes.GetHelp();
            }

            return base.GetHelp();
        }

        #endregion

        #region Not used in BGs

        internal override void ReadOpponentResources()
        {
            // No-op
        }

        internal override void ReadOpponentHand()
        {
            // No-op
        }

        internal override void ReadPlayerDeck()
        {
            // No-op
        }

        internal override void ReadOpponentDeck()
        {
            if (GameState.Get().BattlegroundAllowBuddies())
                ReadOpponents(PlayerPowers.BuddyCards, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_OPPONENT_NO_BUDDY", "Your opponent has no buddy."));
        }

        #endregion

        #region Type filter

        // What Bob's Tavern shows while the filter is on: types (and neutral minions and Tavern spells) can be
        // unchecked in a checklist (Control+F). Only navigation in the tavern during the shop phase is filtered;
        // nothing in the game changes. Cleared each match, so an old filter never hides minions unnoticed.
        // In Duos there are two, yours and your teammate's: each filters the tavern on its own board, and Tab and
        // Shift+Tab in the checklist switch between them.
        private class TavernFilter
        {
            internal readonly HashSet<TAG_RACE> HiddenRaces = new HashSet<TAG_RACE>();
            internal bool HideNeutral;
            internal bool HideSpells;
            // Minions of every type at once (amalgams)
            internal bool HideAll;

            internal bool On => HiddenRaces.Count > 0 || HideNeutral || HideSpells || HideAll;

            internal void CopyFrom(TavernFilter other)
            {
                HiddenRaces.Clear();
                HiddenRaces.UnionWith(other.HiddenRaces);
                HideNeutral = other.HideNeutral;
                HideSpells = other.HideSpells;
                HideAll = other.HideAll;
            }

            internal void Clear()
            {
                HiddenRaces.Clear();
                HideNeutral = HideSpells = HideAll = false;
            }

            public override string ToString() => $"hidden: {string.Join(", ", HiddenRaces)}{(HideAll ? ", all types" : "")}{(HideNeutral ? ", neutral" : "")}{(HideSpells ? ", spells" : "")}";
        }

        private const int YOURS = 0, TEAMMATES = 1;
        private readonly TavernFilter[] m_filters = { new TavernFilter(), new TavernFilter() };
        // Ctrl+Shift+F: everything is shown for a while, and the checklist's settings are kept for when it's back on
        private bool m_filterPaused;
        private UiMenu m_typeFilterMenu;
        private MinionPoolBrowser m_minionPool;

        private static bool IsDuos => GameMgr.Get()?.IsBattlegroundDuoGame() ?? false;

        // The filter for the board you're looking at
        private int ViewedFilter => IsDuos && m_viewingTeammatesBoard ? TEAMMATES : YOURS;

        // Cleared once per match: the match is known by the game's game entity, which is new each match
        private object m_filterGameEntity;

        private void ResetFilterIfNewGame()
        {
            var gameEntity = GameState.Get()?.GetGameEntity();
            if (gameEntity != null && !ReferenceEquals(gameEntity, m_filterGameEntity))
            {
                m_filterGameEntity = gameEntity;
                m_filters[YOURS].Clear();
                m_filters[TEAMMATES].Clear();
                m_filterPaused = false;
                ModLog.Info("type filter: new match, filter cleared");
            }
        }

        private string m_lastFilterDecision;

        private void LogFilterDecision(string decision)
        {
            if (decision != m_lastFilterDecision)
            {
                m_lastFilterDecision = decision;
                ModLog.Info("type filter: " + decision);
            }
        }

        private bool AnyFilterOn => m_filters[YOURS].On || (IsDuos && m_filters[TEAMMATES].On);

        protected override bool IsZoneFiltered(IZone zone)
        {
            if (zone == null || !BattlegroundsGame.IsShopPhase())
            {
                return false;
            }
            ResetFilterIfNewGame();
            int which = TavernOf(zone);
            bool tavern = which >= 0;
            which = Math.Max(which, YOURS);
            var filter = m_filters[which];
            if (tavern)
            {
                LogFilterDecision($"{(which == TEAMMATES ? "teammate's " : "")}tavern {(filter.On && !m_filterPaused ? "filtered" : "not filtered")}{(m_filterPaused ? " (paused)" : "")} ({filter})");
            }
            return filter.On && !m_filterPaused && tavern;
        }

        // Whose tavern a zone is: yours, your teammate's (Duos), or -1 for any other zone
        private int TavernOf(IZone zone)
        {
            if (zone == null)
            {
                return -1;
            }
            if (zone == GameZone.Of(GameState.Get()?.GetOpposingSidePlayer()?.GetBattlefieldZone()))
            {
                return YOURS;
            }
            if (IsDuos && !TeammateBoard.IsTimewarpOpen && zone == TeammateBoard.OpposingMinions) // (a Timewarp isn't filtered on your board either)
            {
                return TEAMMATES;
            }
            return -1;
        }

        protected override bool IsCardShownInFilter(Card card)
        {
            var filter = m_filters[TavernOf(card?.GetRow()) == TEAMMATES ? TEAMMATES : YOURS];
            var entity = card?.GetEntity();
            if (entity == null)
            {
                return true;
            }
            // Tavern spells have their own card type (BATTLEGROUND_SPELL), which IsSpell doesn't cover
            if (entity.IsBaconSpell() || entity.IsSpell())
            {
                return !filter.HideSpells;
            }
            if (!entity.IsMinion())
            {
                return true;
            }
            var races = entity.GetRaces().FindAll(r => r != TAG_RACE.INVALID);
            if (races.Contains(TAG_RACE.ALL))
            {
                // Every type at once (amalgams): their own checkbox
                return !filter.HideAll;
            }
            // The types this minion counts as in this game, as the game's minion pool groups them: its own types that
            // are in the game, plus the types it's added to the pool for (Treasure Parrot is a Beast that counts as a
            // Pirate). A minion with none of the game's types counts as neutral.
            var inGame = BattlegroundsGame.Types();
            var types = races.FindAll(r => inGame.Contains(r));
            foreach (var subset in MinionPoolBrowser.s_subsetTags)
            {
                if (inGame.Contains(subset.Value) && !types.Contains(subset.Value) && entity.HasTag(subset.Key))
                {
                    types.Add(subset.Value);
                }
            }
            if (types.Count == 0)
            {
                return !filter.HideNeutral;
            }
            return types.Exists(r => !filter.HiddenRaces.Contains(r));
        }

        protected override void ReadFilteredZoneEmpty()
        {
            // Not just "Nothing", which sounds like an empty tavern
            Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_NOTHING_MATCHES", "Nothing in Bob's Tavern matches your filter"));
        }

        // The checklist's choices until Enter applies them (Space checks or unchecks, Backspace leaves the filters as
        // they were). In Duos both filters are edited at once; m_editingFilter is the one shown.
        private readonly TavernFilter[] m_pendingFilters = { new TavernFilter(), new TavernFilter() };
        private int m_editingFilter;
        private TavernFilter Pending => m_pendingFilters[m_editingFilter];
        // Space's action for each checklist option, by index (the last ones have none and act like Enter)
        private readonly List<Action> m_typeFilterToggles = new List<Action>();

        private static string CheckedText(bool hidden) => hidden ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_NOT_CHECKED", "not checked") : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_CHECKED", "checked");

        private static string FilterName(int which) => which == TEAMMATES ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_TEAMMATES", "Your teammate's filter") : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_YOURS", "Your filter");

        private void OpenTypeFilter()
        {
            ResetFilterIfNewGame();
            ModLog.Info($"type filter: opened (types: {string.Join(", ", BattlegroundsGame.Types())}; yours {m_filters[YOURS]}; teammate's {m_filters[TEAMMATES]}; duos {IsDuos})");
            m_pendingFilters[YOURS].CopyFrom(m_filters[YOURS]);
            m_pendingFilters[TEAMMATES].CopyFrom(m_filters[TEAMMATES]);
            m_editingFilter = ViewedFilter;
            m_typeFilterToggles.Clear();

            m_typeFilterMenu = new UiMenu(this, IsDuos ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_TITLE_DUOS", "{0}. Show in Bob's Tavern", FilterName(m_editingFilter)) : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_TITLE", "Show in Bob's Tavern"), CancelTypeFilter);
            foreach (var race in BattlegroundsGame.Types())
            {
                var r = race;
                m_typeFilterMenu.AddOption(() => $"{GameStrings.GetRaceNameBattlegrounds(r)}, {CheckedText(Pending.HiddenRaces.Contains(r))}", ApplyTypeFilter);
                m_typeFilterToggles.Add(() =>
                {
                    if (!Pending.HiddenRaces.Remove(r))
                    {
                        Pending.HiddenRaces.Add(r);
                    }
                });
            }
            m_typeFilterMenu.AddOption(() => Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_AMALGAMS", "Amalgams, {0}", CheckedText(Pending.HideAll)), ApplyTypeFilter);
            m_typeFilterToggles.Add(() => Pending.HideAll = !Pending.HideAll);
            m_typeFilterMenu.AddOption(() => Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_NEUTRAL", "Neutral minions, {0}", CheckedText(Pending.HideNeutral)), ApplyTypeFilter);
            m_typeFilterToggles.Add(() => Pending.HideNeutral = !Pending.HideNeutral);
            m_typeFilterMenu.AddOption(() => Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_SPELLS", "Tavern spells, {0}", CheckedText(Pending.HideSpells)), ApplyTypeFilter);
            m_typeFilterToggles.Add(() => Pending.HideSpells = !Pending.HideSpells);
            m_typeFilterMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_SHOW_EVERYTHING", "Show everything"), () =>
            {
                Pending.Clear();
                ApplyTypeFilter();
            });
            m_typeFilterMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_DONE", "Done"), ApplyTypeFilter);
            m_typeFilterMenu.StartReading();
        }

        // Space in the checklist: checks or unchecks the current type (Enter applies). Tab and Shift+Tab in Duos: the
        // other filter (yours or your teammate's), at the same place in the list.
        private bool HandleTypeFilterSpace()
        {
            if (IsDuos && (KeyBinding.READ_NEXT_VALID_MENU_OPTION.IsPressed() || KeyBinding.READ_PREV_VALID_MENU_OPTION.IsPressed()))
            {
                m_editingFilter = m_editingFilter == YOURS ? TEAMMATES : YOURS;
                ModLog.Info("type filter: editing " + (m_editingFilter == TEAMMATES ? "teammate's" : "yours"));
                Ui.Output(this, FilterName(m_editingFilter));
                m_typeFilterMenu.ReadCurrentOption();
                return true;
            }
            if (!KeyBinding.SPACE.IsPressed())
            {
                return false;
            }
            int index = m_typeFilterMenu.GetIndex();
            if (index >= 0 && index < m_typeFilterToggles.Count)
            {
                m_typeFilterToggles[index]();
                m_typeFilterMenu.ReadCurrentOption();
            }
            return true;
        }

        private void ApplyTypeFilter()
        {
            m_filters[YOURS].CopyFrom(m_pendingFilters[YOURS]);
            m_filters[TEAMMATES].CopyFrom(m_pendingFilters[TEAMMATES]);
            ModLog.Info($"type filter: applied (yours {m_filters[YOURS]}; teammate's {m_filters[TEAMMATES]})");
            CloseTypeFilter();
        }

        private void CancelTypeFilter()
        {
            m_typeFilterMenu = null;
            ModLog.Info("type filter: closed without changes");
            Ui.Output(this, IsDuos ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTERS_UNCHANGED", "Type filters unchanged.") : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_UNCHANGED", "Type filter unchanged."));
        }

        private void ToggleTypeFilterPause()
        {
            ResetFilterIfNewGame();
            if (!AnyFilterOn)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_NONE_SET", "No type filter set. {0} to choose types.", KeyBinding.BATTLEGROUNDS_TYPE_FILTER));
                return;
            }
            m_filterPaused = !m_filterPaused;
            ModLog.Info("type filter: " + (m_filterPaused ? "paused" : "resumed"));
            if (m_filterPaused)
            {
                Ui.Output(this, IsDuos ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTERS_OFF", "Type filters off. Bob's Tavern shows everything.") : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_OFF", "Type filter off. Bob's Tavern shows everything."));
            }
            else
            {
                Ui.Output(this, FilterSummary());
            }
        }

        private void CloseTypeFilter()
        {
            m_typeFilterMenu = null;
            // Setting the filter turns it back on
            m_filterPaused = false;
            Ui.Output(this, FilterSummary());
        }

        // In Duos, each filter in turn
        private string FilterSummary()
        {
            if (!IsDuos)
            {
                return m_filters[YOURS].On ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_ON", "Type filter on. Hiding {0}.", HiddenTypesText(m_filters[YOURS])) : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_OFF", "Type filter off. Bob's Tavern shows everything.");
            }
            string Part(int which) => m_filters[which].On ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_PART_ON", "{0}: hiding {1}.", FilterName(which), HiddenTypesText(m_filters[which])) : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_PART_OFF", "{0}: off.", FilterName(which));
            return Part(YOURS) + " " + Part(TEAMMATES);
        }

        private string HiddenTypesText(TavernFilter filter)
        {
            var hidden = new List<string>();
            foreach (var race in BattlegroundsGame.Types())
            {
                if (filter.HiddenRaces.Contains(race))
                {
                    hidden.Add(GameStrings.GetRaceNameBattlegrounds(race));
                }
            }
            if (filter.HideAll)
            {
                hidden.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_HIDDEN_AMALGAMS", "amalgams"));
            }
            if (filter.HideNeutral)
            {
                hidden.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_HIDDEN_NEUTRAL", "neutral minions"));
            }
            if (filter.HideSpells)
            {
                hidden.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_HIDDEN_SPELLS", "Tavern spells"));
            }
            return string.Join(", ", hidden);
        }

        #endregion
    }
}
