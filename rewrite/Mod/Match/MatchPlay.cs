using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using HearthstoneAccess.Core;
using HearthstoneAccess.Game;
using HearthstoneAccess.Platform;

namespace HearthstoneAccess
{
    partial class MatchPlay : IUiScreen
    {
        protected enum MatchPhase
        {
            WAITING_FOR_GAME_TO_START,
            MULLIGAN,
            WAITING_FOR_OPPONENT_MULLIGAN,
            PLAYING,
            GAME_OVER
        }

        protected enum MatchMode
        {
            UNKNOWN,
            WAITING,
            OPPONENT_TURN,
            MAIN_OPTION_MODE,
            SUB_OPTION_MODE,
            TARGET_MODE,
            REVERSE_TARGET_DRAGGING_CARD,
            CHOICE_MODE,
            RewindMode,
            CHOICE_MODE_CHOICES_HIDDEN,
            SUMMONING_MINION,
            POSITIONING_LOCATION,
            PLAYING_CARD,
            PERFORMING_DECK_ACTION,
            CONFIRMING_END_TURN,
            BROWSING_HISTORY,
            ALL_MINIONS_TO_FACE,
            MINION_TO_FACE,

            // Battlegrounds-only
            BUYING_CARD,
            SELLING_MINION,
            MOVING_MINION,
            VIEWING_TEAMMATES_BOARD,
            VIEWING_TEAMMATES_CHOICES,
            TEAMMATES_CHOICES_HIDDEN,
            VIEWING_TEAMMATES_TIMEWARP,
            READING_LEADERBOARD,
            SHOP_CHOICE,
        }

        private static MatchPlay s_instance;

        protected MatchPhase m_curPhase;

        protected MatchMode m_curState;
        private bool m_choosingOneAtStart; // a choice right after the mulligan, before the first turn

        protected MatchMode m_prevState;

        protected GameState.ResponseMode m_curResponseMode;
        protected GameState.ResponseMode m_prevResponseMode;

        protected IZone m_curZone;

        protected CardItem m_cardBeingRead;

        protected Card m_heldCard;

        protected bool m_playerTurn;

        private bool m_confirmingEndTurn;

        // Hearthstone Duos (the 2v2 Tavern Brawl), see Track2v2EndTurn: the confirmation asks before taking an end
        // back; what the game said last about you and your ally having ended this turn; when the mod last took an end
        // back
        private bool m_confirmingEndTurnCancel;
        private bool m_2v2LocalEnded;
        private bool m_2v2AllyEnded;
        private float m_2v2CancelSentAt = -100f;
        private static readonly HashSet<string> s_2v2FollowFailed = new HashSet<string>();

        // Hearthstone Duos, see Track2v2Board: whether the game shows your ally's board; when to say that a press of
        // the portal didn't change the board (-1: not waiting)
        private bool m_2v2OnAllysBoard;

        // Spectating a 2v2 game: the game entity of the board shown (it changes when the board does)
        private Entity m_2v2SpectatedGame;
        private float m_2v2SwitchCheckAt = -1f;

        // Hearthstone Duos, see AskToPassToAlly: the card Space asked about passing (null: none)
        private Entity m_2v2PassQuery;

        private bool m_sendingAllMinionsToFace;
        private Card m_faceAiming;
        private int m_faceAttackerId;
        private int? m_faceOptionsId;
        private float m_faceDeadline;
        private bool m_sendingMinionToFace;
        private int m_minionAttackState;

        private float m_nextAction = 0; // Needed to circumvent a lot of frame-related issues that would arise otherwise

        // Choice mode
        protected UiList<CardItem> m_choices;

        protected bool m_waitingForChoiceConfirmation; // Multi-step choices (currently just BG trinkets)

        // Mulligan
        protected UiList<CardItem> m_mulliganCards;
        private Dictionary<CardItem, bool> m_mulliganMarkedForReplacement;
        protected NormalButton m_mulliganConfirmButton;
        private bool m_waitingForMulliganReplacementCards;
        private bool m_reviewingOpeningHand;
        private Entity m_cancelledSubOption;

        protected bool m_justReconnected;

        private bool m_performingDeckAction;
        private bool m_performingDeckActionWaitingForHold; // Used to prevent "Summon?" or "Play?" when a card is traded straight from hand but we still need to wait for it to be held

        protected bool m_forceAnnounceChooseTarget; // Needed so that cards with multiple targets can correctly inform the player.
        private Network.Options.Option.SubOption m_targetOption;
        private bool m_reverseTargetWaitingForDrag;

        // New tutorial stuff
        private bool m_disableManaCounters;
        private bool m_disableCorpseCounters;

        internal static MatchPlay Get()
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
                s_instance = new BattlegroundsPlay();
            }
            else
            {
                s_instance = new MatchPlay();
            }
        }

        public void OnTurnStart()
        {
            try
            {
                TaskListNarration.Get().OnTurnStart(!m_disableManaCounters);
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
        }

        public void OnCoinResult(bool friendlyPlayerGoesFirst)
        {
            if (friendlyPlayerGoesFirst)
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_YOU_GO_FIRST));
            }
            else
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_OPPONENT_GOES_FIRST));
            }
        }

        public void OnStartingHand(List<Card> cards)
        {
            try
            {
                if (GameUi.IsInPvPGame())
                {
                    var opponent = GameState.Get().GetOpposingSidePlayer();
                    var opponentName = MatchGame.BannerName(opponent);
                    var opponentClass = opponent.GetHero().GetClass();
                    var opponentClassName = GameStrings.GetClassName(opponentClass);
                    Ui.Output(this, Words.Format(WordKey.GAMEPLAY_VS_PLAYER_ANNOUNCEMENT, opponentName, opponentClassName));
                    PlayHistory.Get().AddEntry(Words.Format(WordKey.GAMEPLAY_VS_PLAYER_ANNOUNCEMENT, opponentName, opponentClassName));
                }
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }

            Ui.Output(this, Words.Format(WordKey.GAMEPLAY_YOU_START_WITH_N_CARDS, cards.Count));
        }

        public virtual void EndMulligan()
        {
            if (!m_reviewingOpeningHand) AnnounceOpeningHand(false);
            TransitionFromMulliganToGame();
        }

        // The client finishes dealing replacements before the opponent finishes choosing.
        // Rebuild the review list once, without changing the player's place or marking cards.
        private void AnnounceOpeningHand(bool review)
        {
            try
            {
                if (m_mulliganCards != null)
                {
                    var originalCards = new HashSet<Card>(m_mulliganCards.Count);
                    m_mulliganCards.Items.ForEach(c => originalCards.Add(c.GetCard()));
                    var cardsAfterMulligan = GameState.Get().GetFriendlySidePlayer().GetHandZone().GetCards();
                    var newCards = new List<Card>();
                    var droppedCards = new List<Card>();

                    foreach (var card in originalCards)
                    {
                        if (!cardsAfterMulligan.Contains(card))
                        {
                            droppedCards.Add(card);
                        }
                    }

                    foreach (var card in cardsAfterMulligan)
                    {
                        if (!originalCards.Contains(card) && !IsCoinCard(card.GetEntity()))
                        {
                            newCards.Add(card);
                        }
                    }

                    // A waiting banner can precede the last hand update. Leave the old
                    // snapshot intact until the replacements actually arrive.
                    if (review && (newCards.Count < droppedCards.Count ||
                        m_mulliganMarkedForReplacement.Count(pair => pair.Value) > droppedCards.Count)) return;
                    if (droppedCards.Count > 0 && newCards.Count > 0)
                    {
                        var droppedNames = EntityNames.GetNames(droppedCards);
                        var newNames = EntityNames.GetNames(newCards);
                        PlayHistory.Get().AddEntry(Words.Format(WordKey.GAMEPLAY_PLAYER_DISCARDED_CARDS, droppedNames));
                        Ui.Output(this, Words.Format(WordKey.GAMEPLAY_PLAYER_DREW_CARDS, newNames));
                        PlayHistory.Get().AddEntry(Words.Format(WordKey.GAMEPLAY_PLAYER_DREW_CARDS, newNames));
                    }
                    if (review)
                    {
                        int index = m_mulliganCards.GetItemBeingReadIndex();
                        var cards = cardsAfterMulligan.Where(c => !IsCoinCard(c.GetEntity()))
                            .Select(c => CardItem.CreateCard(this, c)).ToList();
                        m_mulliganCards = new UiList<CardItem>(this, cards);
                        m_mulliganCards.ContinueSilentlyFrom(index);
                        m_reviewingOpeningHand = true;
                    }
                }
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }

        }

        protected void TransitionFromMulliganToGame()
        {
            m_mulliganCards = null;
            m_waitingForMulliganReplacementCards = false;
            m_reviewingOpeningHand = false;

            OnGameStart();
        }

        private bool IsCoinCard(Entity entity)
        {
            return CosmeticCoinManager.Get()?.IsCoinCard(entity.GetCardId()) ?? false;
        }

        public void OnGameplayScreenStart()
        {
            Reset();

            InitInstance();
            s_instance.Reset();

            Ui.SetScreen(s_instance);
        }

        protected virtual void Reset()
        {
            m_curPhase = MatchPhase.WAITING_FOR_GAME_TO_START;
            m_curState = MatchMode.UNKNOWN;
            m_prevState = MatchMode.UNKNOWN;
            m_curResponseMode = GameState.ResponseMode.NONE;
            m_targetOption = null;
            m_prevResponseMode = GameState.ResponseMode.NONE;
            m_curZone = null;
            m_cardBeingRead = null;
            m_heldCard = null;
            m_playerTurn = false;
            m_confirmingEndTurn = false;
            m_confirmingEndTurnCancel = false;
            m_2v2LocalEnded = false;
            m_2v2AllyEnded = false;
            m_2v2CancelSentAt = -100f;
            m_2v2OnAllysBoard = false;
            m_2v2SpectatedGame = null;
            m_2v2SwitchCheckAt = -1f;
            m_2v2PassQuery = null;
            StopFaceAttacks();
            m_nextAction = 0;
            m_choices = null;
            m_cardSelectedListeners.Clear();
            m_summoningMinionListeners.Clear();
            m_waitingForMulliganReplacementCards = false;
            m_mulliganCards = null;
            m_reviewingOpeningHand = false;
            m_cancelledSubOption = null;
            m_performingDeckAction = false;
            m_performingDeckActionWaitingForHold = false;
            m_forceAnnounceChooseTarget = false;
            m_reverseTargetWaitingForDrag = false;
            m_disableManaCounters = false;
            m_disableCorpseCounters = false;
            CloseBoard();
            PlayHistory.Get().Reset();
        }

        public void DisableManaCounters()
        {
            m_disableManaCounters = true;
        }

        public void DisableCorpseCounters()
        {
            m_disableCorpseCounters = true;
        }

        public void OnCoinCard()
        {
            Ui.Output(this, Words.Get(WordKey.GAMEPLAY_YOU_GET_THE_COIN));
        }

        public virtual void WaitingForOpponentToFinishMulligan()
        {
            if (!m_reviewingOpeningHand && !Is2v2Game() && !GameState.Get().GetBooleanGameOption(GameEntityOption.MULLIGAN_IS_CHOOSE_ONE))
            {
                m_waitingForMulliganReplacementCards = true;
                AnnounceOpeningHand(true);
            }
            Ui.Output(this, Words.Get(WordKey.GAMEPLAY_WAITING_FOR_OPPONENT));
            m_curPhase = MatchPhase.WAITING_FOR_OPPONENT_MULLIGAN;
        }

        private void SetCardBeingRead(Card card, bool forceZoneRead)
        {
            m_cardBeingRead = CardItem.CreateCard(this, card);
            var prevZone = m_curZone;
            m_curZone = card.GetRow();
            NoteMercenariesAbilityFocus(card); // Mercenaries: the ability to come back to
            ReadZoneChangeIfNecessary(card, prevZone, m_curZone, forceZoneRead);
        }

        protected void ReadZoneChangeIfNecessary(Card card, IZone fromZone, IZone toZone, bool forceZoneRead)
        {
            if (fromZone == toZone && !forceZoneRead)
            {
                return;
            }
            // The zone was just read with a zone key: saying it again on the move is optional (mod options)
            if (ModOptionsPopup.SkipZoneNames && ModOptionsPopup.ZoneKeyPressedThisFrame())
            {
                return;
            }
            if (TryReadMercenariesZoneName(toZone))
            {
                return;
            }

            var player = GameState.Get().GetFriendlySidePlayer();
            var opponent = GameState.Get().GetOpposingSidePlayer();

            bool power = card.GetEntity().IsHeroPower() || toZone is VirtualZone { IsHeroPowerRow: true };
            if (power && card.GetEntity().IsControlledByFriendlySidePlayer())
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_ZONE_PLAYER_HERO_POWER));
            }
            else if (power && card.GetEntity().IsControlledByOpposingSidePlayer())
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_ZONE_OPPONENT_HERO_POWER));
            }
            else if (card == player.GetWeaponCard())
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_ZONE_PLAYER_WEAPON));
            }
            else if (card == opponent.GetWeaponCard())
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_ZONE_OPPONENT_WEAPON));
            }
            else if (toZone == GetPlayerHand())
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_ZONE_PLAYER_HAND));
            }
            else if (toZone == GameZone.Of(opponent.GetHandZone()))
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_ZONE_OPPONENT_HAND)); // Not needed atm
            }
            else if (toZone == GetPlayerMinions())
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_ZONE_PLAYER_MINIONS));
            }
            else if (toZone == GetOpponentMinions())
            {
                ReadOpponentZoneName();
            }
            else if (toZone == GetPlayerSecrets())
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_ZONE_PLAYER_SECRETS));
            }
            else if (toZone == GetOpponentSecrets())
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_ZONE_OPPONENT_SECRETS)); // Not needed atm
            }
            else if (card.GetEntity().IsBattlegroundTrinket())
            {
                Ui.Output(this, Words.Get(card.GetEntity().IsControlledByFriendlySidePlayer() ? WordKey.BATTLEGROUNDS_GAMEPLAY_ZONE_PLAYER_TRINKETS : WordKey.BATTLEGROUNDS_GAMEPLAY_ZONE_OPPONENT_TRINKETS));
            }
        }

        protected virtual void ReadOpponentZoneName()
        {
            Ui.Output(this, Words.Get(WordKey.GAMEPLAY_ZONE_OPPONENT_MINIONS));
        }

        public virtual void HandleInput()
        {
            if (GameState.Get() == null || InputManager.Get() == null)
            {
                // Game hasn't even started yet
                return;
            }

            if (GameState.Get().IsMulliganPhase() && !m_choosingOneAtStart)
            {
                m_curPhase = MatchPhase.MULLIGAN;
            }
            else if (GameState.Get().IsGameOver())
            {
                m_curPhase = MatchPhase.GAME_OVER;
            }
            else if (GameState.Get().IsMulliganPhasePending())
            {
                m_curPhase = MatchPhase.WAITING_FOR_GAME_TO_START;
            }
            else if (GameState.Get().IsGameCreated())
            {
                m_curPhase = MatchPhase.PLAYING;
            }
            else
            {
                m_curPhase = MatchPhase.WAITING_FOR_GAME_TO_START;
            }

            if (KeyBinding.READ_TOOLTIP.IsPressed())
            {
                HandleTooltipReading();
            }
            // A time check must not dismiss a confirmation or count as browsing a mercenary.
            if (KeyBinding.READ_TURN_TIME.IsPressed())
            {
                ReadTimeRemaining();
                return;
            }
            if (m_curPhase != MatchPhase.PLAYING)
            {
                CloseBoard();
            }

            switch (m_curPhase)
            {
                case MatchPhase.PLAYING:
                    HandleInGameInput();
                    break;
                case MatchPhase.MULLIGAN:
                    HandleMulliganInput();
                    break;
                default:
                    break;
            }
        }

        protected void ReadTimeRemaining()
        {
            if (!(RemainingSeconds(out var kind) is int seconds)) return;
            if (kind == TurnClock.Reading.Elapsed)
            {
                Ui.OutputNotification(Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_TURN_ELAPSED", "{0} |4(second,seconds) elapsed this turn", seconds));
            }
            else if (kind == TurnClock.Reading.Estimate)
            {
                Ui.OutputNotification(Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_TURN_ESTIMATE", "About {0} |4(second,seconds) remaining", seconds));
            }
            else if (seconds > 0)
            {
                GameUi.OutputSecondsRemaining(seconds);
            }
        }

        private int? RemainingSeconds(out TurnClock.Reading kind)
        {
            kind = TurnClock.Reading.Exact;
            var state = GameState.Get();
            if (state == null || state.WasConcedeRequested() || state.IsGameOverNowOrPending()) return null;
            if (state.GetGameEntity() is LettuceMissionEntity && !HasMercenariesDecision(state))
            {
                return null;
            }
            if (m_curPhase == MatchPhase.MULLIGAN)
            {
                if (m_waitingForMulliganReplacementCards) return null;
                var left = MatchGame.SecondsLeft(MulliganManager.Get()?.Field<MulliganTimer>("m_mulliganTimer"));
                return left > 0 ? left : null;
            }
            var timer = TurnTimer.Get();
            if (m_curPhase != MatchPhase.PLAYING)
            {
                return null;
            }
            float seconds = timer == null ? 0f : timer.ComputeCountdownRemainingSec();
            if (!(state.GetGameEntity() is LettuceMissionEntity) && !MatchGame.IsPlayingBattlegrounds() && GameUi.IsInPvPGame())
            {
                var player = state.GetCurrentPlayer();
                int limit = player?.GetTag(GAME_TAG.TIMEOUT) ?? 0;
                int? result = TaskListNarration.Get().Clock.Read(state.GetTurn(), Time.realtimeSinceStartup, seconds, limit, out kind);
                ModLog.Detail($"turn clock: turn {state.GetTurn()}, countdown {seconds}, limit {limit}, {kind} {result}");
                return result;
            }
            return seconds > 0f && !float.IsInfinity(seconds) ? Mathf.CeilToInt(seconds) : (int?)null;
        }

        // ---- The game board: the pets, and what can be clicked in its corners

        private PetLevelUps m_petLevelUps = new PetLevelUps(); // null once it went wrong
        private BoardBrowser m_board;

        protected bool IsBoardOpen => m_board != null;

        // It's for when there's nothing else to do or to choose: any time in the opponent's turn, between cards in yours,
        // and on your teammate's board
        private bool CanUseBoard => m_heldCard == null && !PlayHistory.Get().IsReadingHistory() && (m_curState == MatchMode.MAIN_OPTION_MODE
            || m_curState == MatchMode.OPPONENT_TURN || m_curState == MatchMode.WAITING || m_curState == MatchMode.UNKNOWN || m_curState == MatchMode.VIEWING_TEAMMATES_BOARD);

        // True when the key was for it. What was being read stays as it was. If anything goes wrong in it, it closes: the
        // match's own keys have to go on working.
        protected bool HandleBoard()
        {
            if (m_board != null && !CanUseBoard)
            {
                CloseBoard();
            }
            try
            {
                m_petLevelUps?.Update(this, isBoardOpen: m_board != null);
            }
            catch (Exception e)
            {
                ModLog.Error("pets' level ups aren't said any more: " + e);
                m_petLevelUps = null;
            }
            try
            {
                return m_board != null && m_board.HandleInput();
            }
            catch (Exception e)
            {
                ModLog.Error("the game board closed: " + e);
                CloseBoard();
                return false;
            }
        }

        protected bool OpenBoard()
        {
            if (!CanUseBoard || !KeyBinding.GAME_BOARD.IsPressed())
            {
                return false;
            }
            try
            {
                m_board = BoardBrowser.Open(this, () => m_board = null);
            }
            catch (Exception e)
            {
                ModLog.Error("the game board can't be opened: " + e);
                Ui.Output(this, BoardClicker.NotReady);
            }
            return true;
        }

        protected void CloseBoard()
        {
            var board = m_board;
            m_board = null;
            board?.Drop();
        }

        protected static string GameBoardHelp => MercenariesWords.IsPlayingMercenaries() // there are no pets in it
            ? Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_HELP_BOARD_NO_PETS", "Press {0} for the game board, to click the things in its corners", KeyBinding.GAME_BOARD)
            : Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_HELP_BOARD", "Press {0} for the game board, to play with your pet and click the things in its corners", KeyBinding.GAME_BOARD);

        private void HandleMulliganInput()
        {
            if (m_mulliganCards == null)
            {
                return; // yield
            }

            if (m_justReconnected)
            {
                m_justReconnected = false;
            }

            AnnounceUnheard();
            HandleReadAnomaliesKey();

            if (m_reviewingOpeningHand || GameMgr.Get().IsSpectator())
            {
                // The game no longer accepts mulligan actions, even if its old buttons still exist.
                if (!KeyBinding.MULLIGAN_MARK_CARD.IsPressed() && !KeyBinding.CONFIRM.IsPressed())
                    m_mulliganCards.HandlePopupInput();
                return;
            }
            if (KeyBinding.MULLIGAN_MARK_CARD.IsPressed())
            {
                var focusedCard = m_mulliganCards.GetItemBeingRead();
                if (m_waitingForMulliganReplacementCards || focusedCard?.GetCard() == null) return;
                Pointer.Click(focusedCard.GetCard());
                m_mulliganMarkedForReplacement[focusedCard] = !m_mulliganMarkedForReplacement[focusedCard];

                if (m_mulliganMarkedForReplacement[focusedCard])
                {
                    Ui.Output(this, Words.Get(WordKey.GAMEPLAY_MULLIGAN_WILL_BE_REPLACED));
                }
                else
                {
                    Ui.Output(this, Words.Get(WordKey.GAMEPLAY_MULLIGAN_WILL_NOT_BE_REPLACED));
                }
            }
            else if (KeyBinding.CONFIRM.IsPressed())
            {
                if (m_mulliganConfirmButton == null || m_waitingForMulliganReplacementCards) return;
                m_mulliganConfirmButton.TriggerRelease();

                // Prevent flicker while the game starts and new cards are drawn
                m_waitingForMulliganReplacementCards = true;
                HideMouse();
            }
            else if (!m_waitingForMulliganReplacementCards)
            {
                m_mulliganCards.HandlePopupInput();
                var focused = m_mulliganCards.GetItemBeingRead()?.GetCard();
                if (focused != null) MoveMouseToCard(focused);
            }
        }

        private void HandleInGameInput()
        {
            if (m_justReconnected)
            {
                m_justReconnected = false;

                if (GameState.Get().IsFriendlySidePlayerTurn())
                {
                    Ui.Output(this, CommonWords.GAMEPLAY_YOUR_TURN);
                }
                else
                {
                    Ui.Output(this, CommonWords.GAMEPLAY_OPPONENT_TURN);
                }

                GameState.Get().RegisterGameOverListener(OnGameOver);
                TaskListNarration.Get().OnReconnected();
            }

            if (MatchKeys.AnyDown)
            {
                PlayHistory.Get().Close(); // (Y itself opens it again, at the newest entry)
            }
            UpdateState();

            if (m_cancelledSubOption != null && m_curState != MatchMode.SUB_OPTION_MODE)
            {
                if (m_curState == MatchMode.MAIN_OPTION_MODE)
                {
                    StopReadingCard();
                    Ui.Output(this, AbilityCancelled(m_cancelledSubOption));
                }
                m_cancelledSubOption = null;
            }

            Follow2v2("board", Track2v2Board);
            Follow2v2("end turn", Track2v2EndTurn);

            TrackMercenariesBrowsing();
            UpdateMercenariesAbilityZone();

            if (m_curState == MatchMode.ALL_MINIONS_TO_FACE)
            {
                HandleAllMinionsToFace();
                return;
            }
            else if (m_curState == MatchMode.MINION_TO_FACE)
            {
                HandleMinionToFace();
                return;
            }
            else if (m_curState == MatchMode.PERFORMING_DECK_ACTION)
            {
                HandlePerformingDeckAction();
                return;
            }
            else if (m_curState == MatchMode.REVERSE_TARGET_DRAGGING_CARD)
            {
                HandleReverseTargetDraggingCard();
                return;
            }

            // The game board (Shift+B) has the keys while it's open, and the mouse is its own then
            if (HandleBoard())
            {
                return;
            }

            try
            {
                UpdateMousePosition();
            }
            catch (Exception e)
            {
                ModLog.Error(e);
                StopReadingCard();
            }

            if (m_curState == MatchMode.CONFIRMING_END_TURN)
            {
                if (KeyBinding.CONFIRM.IsPressed() || KeyBinding.END_TURN.IsPressed())
                {
                    if (m_confirmingEndTurnCancel)
                    {
                        m_2v2CancelSentAt = Time.realtimeSinceStartup;
                    }
                    EndTurn();
                    if (Is2v2Game())
                    {
                        // The turn doesn't end here until the ally has ended too, so the question isn't left open:
                        // another E would send the end again, and each one switches between ended and taken back
                        m_confirmingEndTurn = false;
                        m_confirmingEndTurnCancel = false;
                    }
                    return;
                }
                else if (KeyContext.AnyKeyDown)
                {
                    m_confirmingEndTurn = false;
                    m_confirmingEndTurnCancel = false;
                    UpdateState();
                }
            }

            // Mercenaries: your mercenary's open abilities are a choice, as a Discover's cards are
            if (HandleMercenariesAbilityChoice() || HandleMercenariesEnterWhileBusy())
            {
                return;
            }

            if (Is2v2Game() && m_heldCard == null && Handle2v2BoardInput())
            {
                return;
            }

            if ((m_curState == MatchMode.OPPONENT_TURN || m_curState == MatchMode.MAIN_OPTION_MODE) && HandleEmotes())
            {
                return;
            }

            if (OpenBoard())
            {
                HideMouse();
                return;
            }

            switch (m_curState)
            {
                case MatchMode.WAITING:
                case MatchMode.UNKNOWN:
                case MatchMode.OPPONENT_TURN:
                    if (PlayHistory.Get().HandlePopupInput())
                    {
                        return;
                    }
                    HandleCardReadingInput();
                    HandleCheckStatusKeys();
                    HandleZoneInput();
                    HandleValidOptionsSelectionInput();
                    HandleZoneSelection();
                    return;
                case MatchMode.MAIN_OPTION_MODE:
                    HandleCardReadingInput();
                    HandleCheckStatusKeys();
                    HandleMainOptionMode();
                    HandleEndTurnInput();
                    PlayHistory.Get().HandlePopupInput();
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
                case MatchMode.RewindMode:
                    HandleCheckStatusKeys();
                    HandleZoneSelection();
                    HandleZoneInput();
                    HandleCardReadingInput();
                    HandleRewindMode();
                    return;
                case MatchMode.CHOICE_MODE_CHOICES_HIDDEN:
                    HandleCheckStatusKeys();
                    HandleZoneSelection();
                    HandleZoneInput();
                    HandleCardReadingInput();
                    if (KeyBinding.READ_NEXT_VALID_ITEM.IsPressed())
                    {
                        if (AssemblePopup.InspectingBoard) AssemblePopup.ReturnFromBoard();
                        else ChoiceCardMgr.Get().GetToggleButton()?.TriggerRelease();
                    }
                    return;
                case MatchMode.TARGET_MODE:
                    HandleCheckStatusKeys();
                    HandleTargetMode();
                    return;
                case MatchMode.SUMMONING_MINION:
                    HandleCardPlacement();
                    HandleDeckActionWhenHoldingCardInput();
                    return;
                case MatchMode.POSITIONING_LOCATION:
                    HandleCardPlacement();
                    return;
                case MatchMode.PLAYING_CARD:
                    HandleCheckStatusKeys();
                    HandlePlayingCard();
                    HandleDeckActionWhenHoldingCardInput();
                    return;
                case MatchMode.BROWSING_HISTORY:
                    PlayHistory.Get().HandlePopupInput();
                    return;
                default:
                    return;
            }
        }

        protected void HandleTooltipReading()
        {
            Tooltips.Read(this);
        }

        // A menu must not resume a queued target click when it closes.
        internal void StopFaceAttacks()
        {
            m_sendingAllMinionsToFace = false;
            m_faceAiming = null;
            m_faceAttackerId = 0;
            m_faceOptionsId = null;
            m_sendingMinionToFace = false;
            m_minionAttackState = 0;
        }

        // The game's pointer moves in LateUpdate. In particular, leave an enlarged
        // hand card before clicking a minion. Aiming never changes the reader's focus.
        private void AimFaceAttacker(Card attacker)
        {
            m_faceAiming = attacker;
            m_faceOptionsId = GameState.Get().GetOptionsPacket().ID;
            m_faceDeadline = Time.realtimeSinceStartup + 2f;
            MoveMouseToCard(attacker);
        }

        private void FaceAttackStopped(string reason)
        {
            ModLog.Detail($"automatic attacks stopped: {reason}, response {GameState.Get().GetResponseMode()}");
            StopFaceAttacks();
            Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_AUTO_ATTACK_STOPPED", "Automatic attacks stopped."));
        }

        private void HandleAllMinionsToFace()
        {
            var state = GameState.Get();
            var options = state.GetOptionsPacket();
            if (KeyBinding.BACK.IsPressed())
            {
                if (m_faceAttackerId != 0 && state.IsInTargetMode()) CancelOption();
                StopFaceAttacks();
                return;
            }

            // At the fastest speed, the next click can be due before the game
            // answers. Never select another attacker from the same set of options.
            if (m_faceOptionsId.HasValue && m_faceAttackerId == 0 && ReferenceEquals(m_faceAiming, null))
            {
                if (Time.realtimeSinceStartup >= m_faceDeadline)
                {
                    FaceAttackStopped("no reply");
                    return;
                }
                if (state.IsInChoiceMode() || state.IsInSubOptionMode() || state.IsInTargetMode())
                {
                    StopFaceAttacks();
                    return;
                }
                if (options == null || options.ID == m_faceOptionsId || !state.IsInMainOptionMode()) return;
            }
            if (Time.time < m_nextAction) return;

            if (!ReferenceEquals(m_faceAiming, null))
            {
                if (m_faceAiming == null || options?.ID != m_faceOptionsId || !state.IsInMainOptionMode() ||
                    m_heldCard != null)
                {
                    StopFaceAttacks();
                    return;
                }
                var entity = m_faceAiming.GetEntity();
                if (Time.realtimeSinceStartup >= m_faceDeadline)
                {
                    FaceAttackStopped("attacker unavailable");
                    return;
                }
                if (!state.IsEntityInputEnabled(entity)) return;
                if (!IsValidFaceAttacker(m_faceAiming))
                {
                    StopFaceAttacks();
                    return;
                }
                m_faceAttackerId = entity.GetEntityId();
                m_faceAiming = null;
                m_faceDeadline = Time.realtimeSinceStartup + 5f;
                ClickCard(entity.GetCard());
            }
            else if (m_faceAttackerId != 0)
            {
                // A cancelled selection or a different target prompt must not receive our click.
                var hero = state.GetOpposingSidePlayer()?.GetHeroCard();
                int selected = state.GetSelectedOption();
                if (options?.List == null || options.ID != m_faceOptionsId || !state.IsInTargetMode() ||
                    selected < 0 || selected >= options.List.Count || options.List[selected]?.Main?.ID != m_faceAttackerId ||
                    hero == null || hero.GetEntity() == null || !options.List[selected].Main.IsValidTarget(hero.GetEntity().GetEntityId()))
                {
                    if (options?.ID == m_faceOptionsId && state.IsInMainOptionMode())
                        FaceAttackStopped("selection was not accepted");
                    else StopFaceAttacks();
                    return;
                }
                if (Time.realtimeSinceStartup >= m_faceDeadline)
                {
                    CancelOption();
                    FaceAttackStopped("target unavailable");
                    return;
                }
                if (!state.IsEntityInputEnabled(hero.GetEntity())) return;
                m_faceAttackerId = 0;
                m_faceDeadline = Time.realtimeSinceStartup + 5f;
                ClickCard(hero);
            }
            else
            {
                var remaining = GetValidFaceAttackers();
                if (remaining.Count == 0 || !state.IsInMainOptionMode())
                {
                    StopFaceAttacks();
                    return;
                }
                AimFaceAttacker(remaining[0]);
                return;
            }
            SetNextAction();
        }

        private void HandleMinionToFace()
        {
            if (Time.time < m_nextAction)
            {
                return;
            }

            if (m_minionAttackState == 0)
            {
                if (m_cardBeingRead == null)
                {
                    StopFaceAttacks(); // the minion left its row since the key
                    return;
                }
                ClickCard(m_cardBeingRead.GetCard());
                m_minionAttackState = 1;
                SetNextAction(0.1f);
            }
            else if (m_minionAttackState == 1)
            {
                ClickCard(GameState.Get().GetOpposingSidePlayer().GetHeroCard());
                m_minionAttackState = 2;
            }
            else
            {
                m_minionAttackState = 0;
                m_sendingMinionToFace = false;
            }
        }

        private void SetNextAction(float delay = 0f)
        {
            if (delay == 0f) delay = StoredOptions.GetFloat("ACCESSIBILITY_AUTO_ATTACK_SPEED", 1.0f);
            if (!(delay > 0f) || float.IsInfinity(delay)) delay = 1.0f;
            m_nextAction = Time.time + delay;
        }

        private void ClickCard(Card card)
        {
            MoveMouseToCard(card);
            Pointer.Click();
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
            else
            {
                HideMouse();
            }
        }

        private void HideMouse()
        {
            Pointer.Hide();
        }

        private void HandleDeckActionWhenHoldingCardInput()
        {
            if (KeyBinding.PERFORM_DECK_ACTION.IsPressed() && CanPerformDeckAction(m_heldCard))
            {
                QueryDeckAction(m_heldCard);
            }
        }

        private void QueryDeckAction(Card card)
        {
            m_performingDeckAction = true;
            var key = GetDeckActionKey(card);
            Ui.Output(this, Words.Get(key));
        }

        private static WordKey GetDeckActionKey(Card card)
        {
            var entity = card.GetEntity();
            if (entity.IsForgeable())
            {
                return WordKey.GAMEPLAY_QUERY_FORGE_CARD;
            }
            if (entity.IsPrepareable())
            {
                return WordKey.GAMEPLAY_QUERY_PREPARE_CARD;
            }
            return WordKey.GAMEPLAY_QUERY_TRADE_CARD;
        }

        private bool CanPerformDeckAction(Card card)
        {
            if (card == null || card.GetRow() != GameZone.Of(GameState.Get().GetFriendlySidePlayer().GetHandZone()))
            {
                return false;
            }

            return card.GetEntity().HasDeckAction() && !card.GetEntity().IsPassable();
        }

        private BoardSelection m_summon;
        private Player.Side m_summoningSide;

        protected void HandleCardPlacement()
        {
            // Shift+Up repeats the current card line and the gap together, after updating the board.
            bool repeat = KeyBinding.READ_CUR_LINE.IsPressed();
            if (!repeat) HandleCardReadingInput();
            HandleCheckStatusKeys();
            if (KeyBinding.BACK.IsPressed())
            {
                CancelOption();
                return;
            }
            if (m_prevState != MatchMode.SUMMONING_MINION && m_prevState != MatchMode.POSITIONING_LOCATION)
            {
                m_summoningSide = Player.Side.FRIENDLY;
                m_summon = default;
            }
            // Choose the side before computing a slot or aiming the fallback pointer.
            if (CanChangeSummoningSide())
            {
                if (m_summoningSide == Player.Side.FRIENDLY && (KeyBinding.SWITCH_TO_OPPOSING_SUMMONING_SIDE.IsPressed() || KeyBinding.SWITCH_TO_OPPOSING_SUMMONING_SIDE_PAGE.IsPressed()))
                {
                    m_summoningSide = Player.Side.OPPOSING;
                    m_summon = default;
                }
                else if (m_summoningSide == Player.Side.OPPOSING && (KeyBinding.SWITCH_TO_FRIENDLY_SUMMONING_SIDE.IsPressed() || KeyBinding.SWITCH_TO_FRIENDLY_SUMMONING_SIDE_PAGE.IsPressed()))
                {
                    m_summoningSide = Player.Side.FRIENDLY;
                    m_summon = default;
                }
            }

            var board = GetSummoningZone();
            bool confirm = KeyBinding.CONFIRM.IsPressed();
            if (board == null || m_heldCard == null)
            {
                m_summon = default;
                if (confirm || repeat) Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            var slots = new BoardSlots<Card>(board.GetCards(), m_heldCard);
            bool announce = m_summon.Update(slots, slots.Last);
            if (!m_summon.Ready)
            {
                if (announce || confirm || repeat) Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            bool aimed = Pointer.MoveToSlot(board, m_summon.Slot, slots);
            if (repeat) RepeatPlacement(m_summon, slots.Last, m_summoningSide);
            else if (announce) ReadSummonPosition(slots.Last);
            else if (confirm && PreparePlacement(DropHooks.Intent.Board, m_summoningSide, board, m_summon.Slot, aimed))
                Pointer.Click();
            if (announce) OnSummoningMinion(m_heldCard);
        }

        protected void RepeatPlacement(BoardSelection gap, int last, Player.Side side)
        {
            string line = m_cardBeingRead?.GetCard() == m_heldCard ? m_cardBeingRead.CurrentLine : null;
            if (string.IsNullOrEmpty(line)) line = GetPreferredCardName(m_heldCard);
            string position = side == Player.Side.OPPOSING
                ? Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_OPPOSING_POSITION", "Opponent's side, position {0} of {1}", gap.Slot, last)
                : Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_FRIENDLY_POSITION", "Your side, position {0} of {1}", gap.Slot, last);
            string neighbours = null;
            if (gap.Left != null && gap.Right != null)
                neighbours = Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_POSITION_BETWEEN", "Between {0} and {1}",
                    GetPreferredCardName(gap.Left), GetPreferredCardName(gap.Right));
            else if (gap.Left != null)
                neighbours = Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_POSITION_AFTER", "After {0}", GetPreferredCardName(gap.Left));
            else if (gap.Right != null)
                neighbours = Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_POSITION_BEFORE", "Before {0}", GetPreferredCardName(gap.Right));
            Ui.Output(this, SpokenText.CombineLines(new List<string> { line, position, neighbours }));
        }

        // The drop Enter is about to make, for DropHooks. True when the game takes the mod's answers for it (where the
        // card lands), so the pointer's place doesn't matter.
        internal bool NoteDrop(DropHooks.Intent intent, Player.Side side = Player.Side.FRIENDLY, string detail = null, int slot = 0)
        {
            try
            {
                return DropHooks.Expect(m_heldCard, intent, side, detail ?? m_curState.ToString(), slot);
            }
            catch (Exception e)
            {
                ModLog.Error("drop: " + e.Message);
                return false;
            }
        }

        // The keyboard supplies the destination. If an update removed a hook, only click
        // when the game can still use this frame's aim. Never click the previous target.
        protected bool PreparePlacement(DropHooks.Intent intent, Player.Side side, Zone board, int slot, bool aimed)
        {
            if (NoteDrop(intent, side, $"{m_curState}, slot {slot}", slot)) return true;
            if (aimed && CheckDropAim(board, slot)) return true;
            DropHooks.CancelPending();
            Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
            return false;
        }

        private static bool CheckDropAim(Zone board, int slot)
        {
            var aim = Pointer.AimedPosition;
            if (HitTest.OverBattlefield(aim) != false) return true;
            // Only use the middle of the board when that cannot change the requested slot.
            if (board.GetCardCount() == 0 || !Hooks.IsInstalled("match-drop-slot") ||
                !Hooks.IsInstalled("drop-card") || !Hooks.CanSupplyResults)
                return false;
            var middle = Pointer.ScreenPosition(Pointer.MiddleOf(board));
            if (HitTest.OverBattlefield(middle) != true) return false;
            ModLog.Info($"drop aim: slot {slot} at {aim} missed, using the middle {middle}");
            Pointer.MoveToScreenPosition(middle);
            return true;
        }

        // The preview while a card is still in hand. DropHooks handles the confirmed drop.
        internal int? ChosenSummonSlot(ZonePlay zone, Card card)
        {
            if ((m_curState != MatchMode.SUMMONING_MINION && m_curState != MatchMode.POSITIONING_LOCATION) ||
                !m_summon.Ready || card == null || card != m_heldCard || zone == null || zone != GetSummoningZone())
                return null;
            return new BoardSlots<Card>(zone.GetCards(), card).Clamp(m_summon.Slot);
        }

        private Zone GetSummoningZone() => ZoneMgr.Get()?.FindZoneOfType<ZonePlay>(m_summoningSide);

        private bool CanChangeSummoningSide()
        {
            return m_heldCard?.GetEntity()?.HasDisguisedAction() ?? false;
        }

        private void ReadSummonPosition(int lastPos)
        {
            if (lastPos == 1)
            {
                Ui.Output(this, Words.Get(GetSideKey(WordKey.GAMEPLAY_QUERY_SUMMON_MINION, WordKey.GAMEPLAY_QUERY_SUMMON_MINION_OPPOSING_SIDE)));
            }
            else if (m_summon.Slot == lastPos)
            {
                Ui.Output(this, Words.Get(GetSideKey(WordKey.GAMEPLAY_QUERY_SUMMON_MINION_AT_THE_RIGHT, WordKey.GAMEPLAY_QUERY_SUMMON_MINION_AT_THE_RIGHT_OPPOSING_SIDE)));
            }
            else if (m_summon.Slot == 1)
            {
                Ui.Output(this, Words.Get(GetSideKey(WordKey.GAMEPLAY_QUERY_SUMMON_MINION_AT_THE_LEFT, WordKey.GAMEPLAY_QUERY_SUMMON_MINION_AT_THE_LEFT_OPPOSING_SIDE)));
            }
            else
            {
                var prevMinionName = GetPreferredCardName(m_summon.Left);
                var nextMinionName = GetPreferredCardName(m_summon.Right);
                Ui.Output(this, Words.Format(GetSideKey(WordKey.GAMEPLAY_QUERY_SUMMON_MINION_BETWEEN, WordKey.GAMEPLAY_QUERY_SUMMON_MINION_BETWEEN_OPPOSING_SIDE), prevMinionName, nextMinionName));
            }

            WordKey GetSideKey(WordKey friendlyKey, WordKey opposingKey)
            {
                return m_summoningSide == Player.Side.FRIENDLY ? friendlyKey : opposingKey;
            }
        }

        protected virtual string GetPreferredCardName(Card card)
        {
            return card.GetEntity().GetName();
        }

        protected void HandlePlayingCard()
        {
            // Out of the hand and over the board: only there does the game ask for a spell's target
            if (Pointer.Position.y < Pointer.ScreenPosition(GameState.Get().GetFriendlySidePlayer().GetHeroCard()).y)
            {
                Pointer.MoveToMiddle(GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone());
            }

            if (GameState.Get().IsInTargetMode())
            {
                HandleTargetMode();
            }
            else
            {
                if (m_prevState != MatchMode.PLAYING_CARD && !RequiresTarget(m_heldCard)) // If a target is required, "choose a target" will already indicate we're using it
                {
                    QueryPlayCard();
                }

                HandleConfirmOrCancel(beforeClick: () => NoteDrop(DropHooks.Intent.Board));
            }
        }

        private void HandlePerformingDeckAction()
        {
            Pointer.MoveToDeck(m_heldCard);

            HandleConfirmOrCancel(beforeClick: () =>
            {
                if (!NoteDrop(DropHooks.Intent.DeckAction) && !m_heldCard.IsInDeckActionArea())
                {
                    ModLog.Detail($"deck action: the card isn't over the deck when Enter is pressed (card at {m_heldCard.transform.position})");
                }
            });
        }

        private void HandleReverseTargetDraggingCard()
        {
            var interactableObject = GameState.Get().GetInteractableObject();
            if (interactableObject != null)
            {
                Pointer.MoveTo(interactableObject);

                HandleConfirmOrCancel(beforeClick: () => NoteDrop(DropHooks.Intent.ReverseTarget));

                if (m_prevState != MatchMode.REVERSE_TARGET_DRAGGING_CARD)
                {
                    Ui.Output(this, CommonWords.GLOBAL_PRESS_ENTER_TO_CONFIRM_OR_BACKSPACE_TO_CANCEL);
                }
            }
        }

        private bool RequiresTarget(Card heldCard)
        {
            return GameState.Get().EntityHasTargets(heldCard.GetEntity());
        }

        private void QueryPlayCard()
        {
            Ui.Output(this, Words.Get(WordKey.GAMEPLAY_QUERY_PLAY_CARD));
        }

        private void HandleConfirmOrCancel(bool targetRequired = false, Action beforeClick = null)
        {
            if (KeyBinding.CONFIRM.IsPressed())
            {
                if (!targetRequired || m_cardBeingRead != null)
                {
                    beforeClick?.Invoke();
                    Pointer.Click();
                }
                else
                {
                    Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_NO_TARGET_SELECTED", "No target selected"));
                }
            }
            else if (KeyBinding.BACK.IsPressed())
            {
                CancelOption();
            }
        }

        private void HandleEndTurnInput()
        {
            if (!GameState.Get().IsInMainOptionMode() || GameMgr.Get().IsSpectator()) // not a spectator's turn to end
            {
                return;
            }

            // Hearthstone Duos: once you've ended, the game's End Turn button takes the end back, so the key asks first
            if (Is2v2Game() && GameState.Get().GetLocalSidePlayerEndedTurnIn2v2())
            {
                if (KeyBinding.FORCE_END_TURN.IsPressed() || KeyBinding.END_TURN.IsPressed())
                {
                    Ui.Output(this, CancelEndTurnQuestion());
                    StopReadingCard();
                    m_confirmingEndTurn = true;
                    m_confirmingEndTurnCancel = true;
                }
                return;
            }

            if (KeyBinding.FORCE_END_TURN.IsPressed())
            {
                EndTurn();
            }

            if (KeyBinding.END_TURN.IsPressed())
            {
                if (EndTurnButton.Get().HasNoMorePlays())
                {
                    EndTurn();
                }
                else
                {
                    var mercenariesQuestion = GetMercenariesEndTurnQuestion();
                    if (mercenariesQuestion != null)
                    {
                        Ui.Output(this, mercenariesQuestion);
                    }
                    else if (PlayerHasReadyAttackers() || PlayerHeroCanStillAttack())
                    {
                        Ui.Output(this, Words.Get(WordKey.GAMEPLAY_QUERY_END_TURN_WHEN_CAN_ATK));
                    }
                    else if (PlayerHasReadyLocations())
                    {
                        Ui.Output(this, Words.Get(WordKey.GAMEPLAY_QUERY_END_TURN_WHEN_CAN_USE_LOCATION));
                    }
                    else if (PlayerCanStillUseHeroPower())
                    {
                        Ui.Output(this, Words.Get(WordKey.GAMEPLAY_QUERY_END_TURN_WHEN_CAN_USE_HERO_POWER));
                    }
                    else
                    {
                        Ui.Output(this, Words.Get(WordKey.GAMEPLAY_QUERY_END_TURN_WHEN_VALID_PLAYS));
                    }

                    StopReadingCard();
                    m_confirmingEndTurn = true;
                }
            }
        }

        private bool PlayerHasReadyAttackers()
        {
            List<Card> cards = GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone().GetCards();

            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i].GetEntity().IsMinion() && GameState.Get().HasResponse(cards[i].GetEntity()))
                {
                    return true;
                }
            }
            return false;
        }

        private bool PlayerHeroCanStillAttack()
        {
            var player = GameState.Get().GetFriendlySidePlayer();

            if (GameState.Get().HasResponse(player.GetHero()))
            {
                return true;
            }
            return false;
        }

        private bool PlayerHasReadyLocations()
        {
            List<Card> cards = GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone().GetCards();

            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i].GetEntity().IsLocation() && GameState.Get().HasResponse(cards[i].GetEntity()))
                {
                    return true;
                }
            }
            return false;
        }

        private bool PlayerCanStillUseHeroPower()
        {
            return GameState.Get().GetFriendlySidePlayer().HeroPowerCards().Any(power => GameState.Get().HasResponse(power.GetEntity()));
        }

        private void HandleMainOptionMode()
        {
            if (KeyBinding.SEND_ALL_MINIONS_TO_FACE.IsPressed())
            {
                SendAllMinionsToFace();
                return;
            }
            else if (KeyBinding.SEND_MINION_TO_FACE.IsPressed())
            {
                SendMinionToFace();
                return;
            }

            HandleZoneInput();
            HandleValidOptionsSelectionInput();
            HandleZoneSelection();

            if (KeyBinding.CONFIRM.IsPressed())
            {
                // An opponent's hand can be open for inspection. It isn't our hand to play from.
                if (m_curZone != GameZone.Of(GameState.Get().GetOpposingSidePlayer().GetHandZone())) ClickCard();
            }
            else if (KeyBinding.PERFORM_DECK_ACTION.IsPressed() && m_cardBeingRead != null && CanPerformDeckAction(m_cardBeingRead.GetCard()))
            {
                QueryDeckAction(m_cardBeingRead.GetCard());
                ClickCard(true);
            }
        }

        private void SendAllMinionsToFace()
        {
            if (MercenariesWords.IsPlayingMercenaries())
            {
                return; // no hero to attack, so the key says nothing
            }
            if (GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone().GetCardCount() == 0)
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_SEND_TO_FACE_NO_MINIONS));
                return;
            }

            var enemyHero = GameState.Get().GetOpposingSidePlayer()?.GetHero();
            if (enemyHero == null || !enemyHero.CanBeAttacked())
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_SEND_TO_FACE_HERO_CANT_BE_ATTACKED));
                return;
            }

            if (!enemyHero.CanBeTargetedByOpponents())
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_SEND_TO_FACE_HERO_CANT_BE_TARGETED));
                return;
            }

            List<Card> validAttackers = GetValidFaceAttackers();

            if (validAttackers.Count == 0)
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_SEND_TO_FACE_HERO_NO_VALID_ATTACKERS));
            }
            else
            {
                AimFaceAttacker(validAttackers[0]);
                m_sendingAllMinionsToFace = true;
            }
        }

        private void SendMinionToFace()
        {
            if (m_cardBeingRead == null || MercenariesWords.IsPlayingMercenaries())
            {
                return;
            }

            if (m_cardBeingRead.GetCard().GetRow() != GameZone.Of(GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone()))
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_SEND_TO_FACE_NOT_FRIENDLY_MINION));
                return;
            }

            if (!m_cardBeingRead.GetCard().GetEntity().IsMinion())
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_SEND_TO_FACE_NOT_MINION));
                return;
            }

            if (!IsValidFaceAttacker(m_cardBeingRead.GetCard()))
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_SEND_TO_FACE_NOT_VALID_ATTACKER));
                return;
            }

            var enemyHero = GameState.Get().GetOpposingSidePlayer()?.GetHero();
            if (enemyHero == null || !enemyHero.CanBeAttacked())
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_SEND_TO_FACE_HERO_CANT_BE_ATTACKED));
                return;
            }

            if (!enemyHero.CanBeTargetedByOpponents())
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_SEND_TO_FACE_HERO_CANT_BE_TARGETED));
                return;
            }

            m_sendingMinionToFace = true;
        }

        public void OnReconnected()
        {
            Ui.InterruptTexts();
            Ui.Output(this, CommonWords.GLOBAL_RECONNECTED);

            m_justReconnected = true;
        }

        private List<Card> GetValidFaceAttackers()
        {
            List<Card> ret = new List<Card>();
            List<Entity> faceTargetters = GetOptionsWithTarget(GameState.Get().GetOpposingSidePlayer()?.GetHero());

            foreach (var entity in faceTargetters)
            {
                if (entity != null && entity.IsMinion() && !entity.HasActivatableMinionAbilities() && entity.GetCard()?.GetRow() == GameZone.Of(GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone()))
                {
                    ret.Add(entity.GetCard());
                }
            }

            return ret;
        }

        private List<Entity> GetOptionsWithTarget(Entity target)
        {
            List<Entity> ret = new List<Entity>();
            Network.Options optionsPacket = GameState.Get().GetOptionsPacket();

            if (target == null || optionsPacket?.List == null)
            {
                return ret;
            }

            for (int i = 0; i < optionsPacket.List.Count; i++)
            {
                Network.Options.Option option = optionsPacket.List[i];
                if (option?.Type == Network.Options.Option.OptionType.POWER && option.Main != null)
                {
                    if (option.Main.PlayErrorInfo.IsValid() && option.Main.IsValidTarget(target.GetEntityId()))
                    {
                        ret.Add(GameState.Get().GetEntity(option.Main.ID));
                    }
                }
            }

            return ret;
        }

        private bool IsValidFaceAttacker(Card minion)
        {
            return GetValidFaceAttackers().Contains(minion);
        }

        private void EndTurn()
        {
            InputManager.Get().DoEndTurnButton();
            StopReadingCard();
        }

        private static bool Is2v2Game() => GameMgr.Get() != null && GameMgr.Get().Is2v2Game();

        private static string CancelEndTurnQuestion() =>
            Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_QUERY_CANCEL_END_TURN", "Waiting for your ally. Press {0} again to cancel ending your turn.", KeyBinding.END_TURN.ToString());

        // Hearthstone Duos (GameMgr.Is2v2Game, the 2v2 Tavern Brawl): the team's turn ends once both allies have ended
        // theirs, or when the timer runs out. Ending yours only marks you done (THO_LOCAL_ENDED_TURN), and the game's
        // End Turn button then reads "Cancel": pressing it again takes the end back. Said here, every frame: that
        // you're waiting for your ally, that an end the mod took back is taken back, and "Ally done"
        // (THO_ALLY_ENDED_TURN) while you're still playing.
        private void Track2v2EndTurn()
        {
            var state = GameState.Get();
            if (state != null && Is2v2Game() && state.GetFriendlySidePlayer() == null)
            {
                return; // the boards are being swapped (see Track2v2Board): kept as they were
            }
            bool active = state != null && Is2v2Game() && state.IsFriendlySidePlayerTurn();
            bool local = active && state.GetLocalSidePlayerEndedTurnIn2v2();
            bool ally = active && state.GetAllyPlayerEndedTurnIn2v2();
            if (active)
            {
                if (local && !m_2v2LocalEnded && !ally)
                {
                    Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_WAITING_FOR_ALLY", "Waiting for your ally."));
                }
                else if (!local && m_2v2LocalEnded && Time.realtimeSinceStartup - m_2v2CancelSentAt < 5f)
                {
                    m_2v2CancelSentAt = -100f;
                    Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_END_TURN_CANCELLED", "End turn cancelled."));
                }
                if (ally && !m_2v2AllyEnded && !local)
                {
                    Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_ALLY_DONE", "Your ally is done."));
                }
            }
            m_2v2LocalEnded = local;
            m_2v2AllyEnded = ally;
        }

        // Runs one of the 2v2 followers (every frame), logging it once if it fails
        private static void Follow2v2(string what, Action follow)
        {
            try
            {
                follow();
            }
            catch (Exception e)
            {
                if (s_2v2FollowFailed.Add(what)) // once: this runs every frame
                {
                    ModLog.Detail($"Following the 2v2 {what} failed: {e}");
                }
            }
        }

        // Hearthstone Duos: your ally's board. In the game you click the portal beside your deck (HSDuosViewer.
        // OnPortalClicked asks the server for your ally's game, or yours again), and the server then swaps the whole
        // game for your ally's (GameState.OnResetGame): their board in your seat, a game you aren't a player in
        // (GameState. GetLocalSidePlayer is null there), until the portal is clicked again. The Duos keys (Control+Tab;
        // Option+Tab on a Mac) press it as a click does. On your ally's board, E says how to go back, as nothing of
        // yours can be done there.
        private bool Handle2v2BoardInput()
        {
            // The card Space asked about: Enter or Space passes it, any other key lets it be (and does what it does)
            if (m_2v2PassQuery != null)
            {
                if (KeyBinding.CONFIRM.IsPressed() || KeyBinding.SPACE.IsPressed())
                {
                    var card = m_2v2PassQuery;
                    m_2v2PassQuery = null;
                    PassToAlly(card);
                    return true;
                }
                if (KeyContext.AnyKeyDown)
                {
                    m_2v2PassQuery = null;
                }
            }
            if (KeyBinding.BATTLEGROUNDS_DUOS_SWITCH_TO_TEAMMATES_BOARD.IsPressed() || NativeKeys.ControlTabPressed)
            {
                Press2v2Portal();
                return true;
            }
            if (m_2v2OnAllysBoard && (KeyBinding.END_TURN.IsPressed() || KeyBinding.FORCE_END_TURN.IsPressed()))
            {
                Ui.Output(this, OnAllysBoardText());
                return true;
            }
            // Space on a card in your hand (or a minion of yours): pass it, as Battlegrounds Duos' Space does. On a
            // hero, Space still shows the emotes (HandleEmotes).
            if (KeyBinding.SPACE.IsPressed() && IsFreeFor2v2Input() && !GameMgr.Get().IsSpectator())
            {
                var entity = m_cardBeingRead?.GetCard()?.GetEntity();
                if (entity != null && entity.IsControlledByFriendlySidePlayer()
                    && (entity.GetZone() == TAG_ZONE.HAND || (entity.GetZone() == TAG_ZONE.PLAY && entity.IsMinion())))
                {
                    if (m_2v2OnAllysBoard)
                    {
                        Ui.Output(this, OnAllysBoardText());
                    }
                    else
                    {
                        AskToPassToAlly(entity);
                    }
                    return true;
                }
            }
            return false;
        }

        // The moments a click on the portal would work: not with a card held or a target being chosen, nor during a
        // choice (the game's press puts a choice away)
        private bool IsFreeFor2v2Input()
        {
            return m_curState == MatchMode.MAIN_OPTION_MODE || m_curState == MatchMode.OPPONENT_TURN
                || m_curState == MatchMode.WAITING || m_curState == MatchMode.UNKNOWN;
        }

        // Hearthstone Duos: in the game you drag a card from your hand to the portal ("You must wait until the end of
        // your next turn to pass again", the brawl's rules). The portal is a game entity (THO_005, THO_PORTAL_ID on
        // your player, Player.GetPassingPortal) with an option of its own whose targets are the cards you can pass now,
        // so the game's IsValidPotentialOptionTarget(portal, card) says whether a card can go. Space asks "Pass
        // Fireball?" (the Battlegrounds Duos question); Enter or Space passes it.
        private void AskToPassToAlly(Entity entity)
        {
            var state = GameState.Get();
            var portal = state.GetFriendlySidePlayer()?.GetPassingPortal();
            if (portal == null || !state.IsValidPotentialOptionTarget(portal, entity))
            {
                ModLog.Detail($"2v2: can't pass {entity}: portal found={portal != null}, cooldown={portal?.GetTag(GAME_TAG.LOCATION_ACTION_COOLDOWN)}, main option mode={state.IsInMainOptionMode()}");
                Ui.Output(this, CantPassText(entity, portal));
                return;
            }
            m_2v2PassQuery = entity;
            Ui.Output(this, Words.Format(WordKey.BATTLEGROUNDS_DUOS_GAMEPLAY_QUERY_PASS_CARD, EntityNames.GetEntityName(entity)));
        }

        // As the game's drop on the portal (InputManager.DropHeldPassable): the portal's option, then the card as its
        // target. Only once the portal's option is chosen does the card go: on its own, the card's response would play
        // it.
        private void PassToAlly(Entity entity)
        {
            var state = GameState.Get();
            var input = InputManager.Get();
            var portal = state.GetFriendlySidePlayer()?.GetPassingPortal();
            if (input == null || portal == null || !state.IsValidPotentialOptionTarget(portal, entity))
            {
                Ui.Output(this, CantPassText(entity, portal)); // things changed since the question
                return;
            }
            var name = EntityNames.GetEntityName(entity);
            bool chosen = input.DoNetworkResponse(portal);
            var mode = state.GetResponseMode();
            if (!chosen || (mode != GameState.ResponseMode.OPTION_TARGET && mode != GameState.ResponseMode.OPTION_REVERSE_TARGET))
            {
                ModLog.Detail($"2v2: the portal's option wasn't chosen (chosen={chosen}, mode={mode})");
                if (chosen)
                {
                    Reflect.Call(input, "CancelOption", false);
                }
                Ui.Output(this, CantPassText(entity, portal));
                return;
            }
            if (!input.DoNetworkResponse(entity))
            {
                ModLog.Detail($"2v2: the portal didn't take {name} as its target");
                Reflect.Call(input, "CancelOption", false);
                Ui.Output(this, CantPassText(entity, portal));
                return;
            }
            ModLog.Detail($"2v2: passed {name}");
            StopReadingCard();
            Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_PASSED_CARD", "You passed {0} to your ally.", name));
        }

        // Why a card can't be passed: the portal's cooldown in the game's words ("Still on cooldown for 1 more turn",
        // what the game shows when a card is dropped on it then), or not now (an unpassable card, not your turn)
        private static string CantPassText(Entity entity, Entity portal)
        {
            int cooldown = portal != null ? portal.GetTag(GAME_TAG.LOCATION_ACTION_COOLDOWN) : 0;
            if (cooldown > 0)
            {
                return GameStrings.Format("GAMEPLAY_PlayErrors_REQ_NOT_IN_COOLDOWN", cooldown);
            }
            return Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_CANT_PASS", "You can't pass {0} now.", EntityNames.GetEntityName(entity));
        }

        private void Press2v2Portal()
        {
            var state = GameState.Get();
            var viewer = HSDuosViewer.Get();
            var portal = viewer != null ? viewer.DuosPortal : null;
            ModLog.Detail($"2v2: switch boards key pressed, {Portal2v2State()}");
            // As a click on the portal (IsFreeFor2v2Input), and not during the mulligan. From your ally's board,
            // always: you can't be held there.
            bool canPress = m_2v2OnAllysBoard || (IsFreeFor2v2Input() && !state.IsInTargetMode() && !state.IsMulliganManagerActive());
            if (GameMgr.Get().IsSpectator())
            {
                // A spectator sees the board the player they watch is looking at: the game only takes a switch from
                // players
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_SPECTATOR_SWITCH", "You're spectating: the board follows the player you're watching"));
                return;
            }
            if (portal == null || !canPress)
            {
                Ui.Output(this, CantSwitchBoardsText());
                return;
            }
            bool wasObservingAlly = viewer.IsObservingTeammate();
            portal.PortalPushed();
            if (wasObservingAlly && viewer.IsObservingTeammate())
            {
                // The portal can stay unclickable on the ally's board (the board swap's animation stalled). Going home
                // is always allowed, so your own board is asked for the way the portal's click does (HSDuosViewer.
                // OnPortalClicked).
                ModLog.Detail($"2v2: the portal took no press on the ally's board; asking for your own board directly, {Portal2v2State()}");
                viewer.OnPortalClicked();
            }
            if (viewer.IsObservingTeammate() == wasObservingAlly)
            {
                // The portal took no press (the game makes it unclickable at times)
                ModLog.Detail($"2v2: the portal took no press, {Portal2v2State()}");
                Ui.Output(this, CantSwitchBoardsText());
                return;
            }
            // The server's swap can wait behind what's being shown: Track2v2Board says it once it comes
            m_2v2SwitchCheckAt = Time.realtimeSinceStartup + 10f;
        }

        // Says which board you're on once the game has swapped (not at the key press: until the swap, every key still
        // reads the board you were on). Your ally's board is read as the game shows it: from your ally's seat, so "you"
        // there is your ally. Run every frame.
        private void Track2v2Board()
        {
            var state = GameState.Get();
            if (state != null && Is2v2Game() && GameMgr.Get().IsSpectator())
            {
                TrackSpectated2v2Board(state);
                return;
            }
            if (state == null || !Is2v2Game() || state.GetFriendlySidePlayer() == null)
            {
                return; // not a 2v2 game, or the boards are being swapped
            }
            bool onAllysBoard = state.GetLocalSidePlayer() == null;
            if (onAllysBoard != m_2v2OnAllysBoard)
            {
                m_2v2OnAllysBoard = onAllysBoard;
                m_2v2SwitchCheckAt = -1f;
                ModLog.Detail($"2v2: the game now shows {(onAllysBoard ? "the ally's" : "your own")} board");
                StopReadingCard(); // the card being read was on the other board
                // Unless it's skipped in the mod options, as Duos' boards
                if (!ModOptionsPopup.SkipBoardNames)
                {
                    Ui.Output(this, onAllysBoard
                        ? Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_ALLYS_BOARD", "Ally's board")
                        : Words.Get(WordKey.BATTLEGROUNDS_DUOS_GAMEPLAY_SWITCH_TO_PLAYERS_BOARD));
                }
                return;
            }
            if (m_2v2SwitchCheckAt > 0f && Time.realtimeSinceStartup > m_2v2SwitchCheckAt)
            {
                m_2v2SwitchCheckAt = -1f;
                ModLog.Detail($"2v2: no swap 10 seconds after the portal press, {Portal2v2State()}");
                Ui.Output(this, CantSwitchBoardsText());
            }
        }

        // Spectating a 2v2 game: the board shown follows the player being watched, who switches between their own board
        // and their ally's. Each switch is said by whose board it is now; the board itself is read fresh
        // (TaskListNarration. Follow2v2BoardSwap), not compared with the other one.
        private void TrackSpectated2v2Board(GameState state)
        {
            var game = state.GetGameEntity();
            var player = state.GetFriendlySidePlayer();
            if (game == null || player == null || game == m_2v2SpectatedGame)
            {
                return;
            }
            bool first = m_2v2SpectatedGame == null;
            m_2v2SpectatedGame = game;
            if (first)
            {
                return;
            }
            string name = MatchGame.BannerName(player);
            if (string.IsNullOrEmpty(name))
            {
                name = player.GetHero() != null ? EntityNames.GetEntityName(player.GetHero()) : null;
            }
            ModLog.Detail("2v2 spectating: the board shown changed");
            StopReadingCard();
            if (!string.IsNullOrEmpty(name))
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_SPECTATED_BOARD", "{0}'s board", name));
            }
        }

        private static string OnAllysBoardText() =>
            Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_ON_ALLYS_BOARD", "You're on your ally's board. Press {0} to go back to yours.", KeyBinding.BATTLEGROUNDS_DUOS_SWITCH_TO_TEAMMATES_BOARD.ToString());

        private static string CantSwitchBoardsText() =>
            Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_CANT_SWITCH_BOARDS", "Couldn't switch boards right now");

        // For the log: what could keep a press of the portal from switching boards
        private static string Portal2v2State()
        {
            try
            {
                var viewer = HSDuosViewer.Get();
                if (viewer == null)
                {
                    return "no 2v2 viewer";
                }
                var portal = viewer.DuosPortal;
                var state = GameState.Get();
                return $"portal found={portal != null}, clickable={portal?.Field<bool>("m_clickable")}, observing ally={viewer.IsObservingTeammate()}, "
                    + $"ally's game shown={state?.GetFriendlySidePlayer() != null && state.GetLocalSidePlayer() == null}, "
                    + $"target mode={state?.IsInTargetMode()}, mulligan={state?.IsMulliganManagerActive()}";
            }
            catch (Exception e)
            {
                return "state unknown: " + e.Message;
            }
        }

        protected void HandleSubOptionMode()
        {
            if (KeyBinding.BACK.IsPressed() && !m_waitingForChoiceConfirmation && !GameMgr.Get().IsSpectator())
            {
                m_cancelledSubOption = ChoiceCardMgr.Get()?.GetSubOptionParentCard()?.GetEntity();
                CancelOption();
                return;
            }
            HandleChoiceMode();
        }

        protected bool HandleChoiceMode()
        {
            if (IsTargetChoice() || m_choices == null || !m_choices.IsReading())
            {
                return false; // yield
            }
            AnnounceUnheard();
            try
            {
                m_cardBeingRead = m_choices.GetItemBeingRead();
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }

            if (HandleChoiceConfirmation())
            {
                return true;
            }

            if (GameMgr.Get().IsSpectator())
            {
                // Watching: the cards can be read, but only the player you're watching chooses
                if (KeyBinding.CONFIRM.IsPressed())
                {
                    Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_SPECTATOR_CANT_CHOOSE", "Only the player you're watching can choose"));
                }
                else
                {
                    m_choices.HandlePopupInput();
                }
                return true;
            }

            var several = GroupChoice();
            if (several != null && KeyBinding.SPACE.IsPressed())
            {
                ConfirmGroup(several);
            }
            else if (KeyBinding.CONFIRM.IsPressed())
            {
                var card = m_cardBeingRead.GetCard();
                Pointer.Click(card);
                if (several != null)
                {
                    Ui.Output(this, GameState.Get().IsChosenEntity(card.GetEntity())
                        ? Text.Get("ACCESSIBILITY_REWRITE_MATCH_SELECTED", "Selected")
                        : Text.Get("ACCESSIBILITY_REWRITE_MATCH_UNSELECTED", "Not selected"));
                }
            }
            else if (KeyBinding.REROLL_QUEST.IsPressed())
            {
                MatchGame.RerollTryGet()?.Field<NormalButton>("m_rerollButton")?.TriggerRelease();
            }
            else if (KeyBinding.READ_NEXT_VALID_ITEM.IsPressed() && m_curState == MatchMode.CHOICE_MODE)
            {
                ChoiceCardMgr.Get().GetToggleButton().TriggerRelease();
            }
            else
            {
                m_choices.HandlePopupInput();
            }
            return true;
        }

        private Network.EntityChoices GroupChoice()
        {
            if (m_curState != MatchMode.CHOICE_MODE || GameMgr.Get().IsSpectator()) return null;
            var group = GameState.Get().GetFriendlyEntityChoices();
            if (group == null || group.IsSingleChoice() || ChoiceCardMgr.Get().IsFriendlyMagicItemDiscover()) return null;
            return group;
        }

        private void ConfirmGroup(Network.EntityChoices group)
        {
            int count = GameState.Get().GetChosenEntities().Count;
            if (count < group.CountMin)
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MATCH_MINIMUM", "Choose at least {0} |4(card,cards)", group.CountMin));
            else if (count > group.CountMax)
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MATCH_MAXIMUM", "Choose at most {0} |4(card,cards)", group.CountMax));
            else
            {
                var button = ChoiceCardMgr.Get().GetConfirmButton();
                if (GameUi.IsOn(button)) button.TriggerRelease();
                else Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
            }
        }

        private bool HandleChoiceConfirmation()
        {
            if (!m_waitingForChoiceConfirmation)
            {
                return false;
            }
            if (KeyBinding.CONFIRM.IsPressed())
            {
                ChoiceCardMgr.Get().GetConfirmButton().TriggerRelease();
            }
            else if (KeyBinding.BACK.IsPressed())
            {
                m_waitingForChoiceConfirmation = false;
                m_choices.StartReading();
            }
            return true;
        }

        // Spectating, and the watched player's choice cards (Discover, Dredge, Choose One) are on screen and were read
        protected bool IsSpectatorWatchingChoice()
        {
            try
            {
                var mgr = ChoiceCardMgr.Get();
                return m_choices != null && GameMgr.Get() != null && GameMgr.Get().IsSpectator()
                    && mgr != null && mgr.IsFriendlyShown();
            }
            catch (Exception)
            {
                return false;
            }
        }

        protected bool IsTargetChoice()
        {
            return GameState.Get().GetFriendlyEntityChoices()?.ChoiceType == CHOICE_TYPE.TARGET;
        }

        public void OnChoicesHidden()
        {
            Ui.Output(this, Words.Get(WordKey.GAMEPLAY_CHOICES_HIDDEN));
            StopReadingCard();
            m_waitingForChoiceConfirmation = false;
        }

        public void OnWaitingForChoiceConfirmation()
        {
            m_waitingForChoiceConfirmation = true;
            Ui.Output(this, CommonWords.GLOBAL_PRESS_ENTER_TO_CONFIRM_OR_BACKSPACE_TO_CANCEL);
        }

        protected void HandleRewindMode()
        {
            if (m_prevState != MatchMode.RewindMode)
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_QUERY_REWIND));
            }

            if (KeyBinding.REWIND.IsPressed())
            {
                RewindUIManager.Get().Field<UIBButton>("m_rewindButton").TriggerRelease();
            }
            else if (KeyBinding.REWIND_KEEP.IsPressed())
            {
                RewindUIManager.Get().Field<UIBButton>("m_keepButton").TriggerRelease();
            }
        }

        protected void HandleTargetMode()
        {
            var state = GameState.Get();
            if (state.IsInTargetMode() || state.IsInReverseTargetMode())
            {
                var current = MatchGame.TargetOption(state);
                if (m_targetOption != null && m_targetOption != current) StopReadingCard();
                m_targetOption = current;
                if (current == null)
                {
                    if (KeyBinding.BACK.IsPressed()) CancelOption();
                    else if (KeyBinding.CONFIRM.IsPressed() || KeyBinding.READ_NEXT_VALID_ITEM.IsPressed() ||
                        KeyBinding.READ_PREV_VALID_ITEM.IsPressed()) Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                    return;
                }
            }
            if (m_forceAnnounceChooseTarget || (m_prevResponseMode != m_curResponseMode && m_curResponseMode != GameState.ResponseMode.CHOICE))
            {
                m_forceAnnounceChooseTarget = false;
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_CHOOSE_TARGET));

                if (m_cardBeingRead != null && m_cardBeingRead.GetCard().GetRow() == GameZone.Of(GameState.Get().GetFriendlySidePlayer().GetHandZone()))
                {
                    StopReadingCard(false);
                }
            }

            HandleZoneInput();
            HandleCardReadingInput();
            HandleValidOptionsSelectionInput();
            HandleZoneSelection(!GameState.Get().CanTargetCardsInHand());
            HandleConfirmOrCancel(true);
        }

        public void ForceAnnounceChooseTarget()
        {
            m_forceAnnounceChooseTarget = true;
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

            if (!GameState.Get().IsInMainOptionMode())
            {
                m_confirmingEndTurn = false;
                m_confirmingEndTurnCancel = false;
            }

            ResetChoiceCardsIfNecessary();

            if (m_heldCard == null)
            {
                m_performingDeckAction = false;
            }
            else if (m_performingDeckActionWaitingForHold && CanPerformDeckAction(m_heldCard))
            {
                // Additional check via CanPerformDeckAction to prevent potential race conditions around turns ending
                // in-between trades/selections
                m_performingDeckActionWaitingForHold = false;
                m_performingDeckAction = true;
            }
            else if (m_curResponseMode == GameState.ResponseMode.OPTION_REVERSE_TARGET)
            {
                m_reverseTargetWaitingForDrag = true;
            }

            m_prevState = m_curState;
            m_prevResponseMode = m_curResponseMode;
            m_curResponseMode = GameState.Get().GetResponseMode();
            if (m_curResponseMode != GameState.ResponseMode.OPTION_TARGET && m_curResponseMode != GameState.ResponseMode.OPTION_REVERSE_TARGET)
                m_targetOption = null;

            // A spectator never has the game's choice mode (it belongs to the player choosing). While the choice of the
            // player they watch is shown, they read it like a choice of their own, without choosing.
            if (IsSpectatorWatchingChoice())
            {
                m_curState = MatchMode.CHOICE_MODE;
            }
            else if (!m_playerTurn)
            {
                m_curState = MatchMode.OPPONENT_TURN;
                StopFaceAttacks();
            }
            else if (m_sendingAllMinionsToFace)
            {
                m_curState = MatchMode.ALL_MINIONS_TO_FACE;
            }
            else if (m_sendingMinionToFace)
            {
                m_curState = MatchMode.MINION_TO_FACE;
            }
            else if (m_performingDeckAction)
            {
                m_curState = MatchMode.PERFORMING_DECK_ACTION;
            }
            else if (m_reverseTargetWaitingForDrag)
            {
                m_curState = MatchMode.REVERSE_TARGET_DRAGGING_CARD;
                m_reverseTargetWaitingForDrag = false;
            }
            else if (m_confirmingEndTurn)
            {
                m_curState = MatchMode.CONFIRMING_END_TURN;
            }
            else if (PlayHistory.Get().IsReadingHistory())
            {
                m_curState = MatchMode.BROWSING_HISTORY;
            }
            else if (m_heldCard != null)
            {
                if (m_heldCard.GetEntity().IsMinion())
                {
                    m_curState = MatchMode.SUMMONING_MINION;
                }
                else if (m_heldCard.GetEntity().IsLocation())
                {
                    m_curState = MatchMode.POSITIONING_LOCATION;
                }
                else if (GameState.Get().IsInMainOptionMode())
                {
                    m_curState = MatchMode.PLAYING_CARD;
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
                if (RewindUIManager.IsShowingRewindUI)
                {
                    m_curState = MatchMode.RewindMode;
                }
                else if (AssemblePopup.InspectingBoard)
                {
                    m_curState = MatchMode.CHOICE_MODE_CHOICES_HIDDEN;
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
            else if (GameState.Get().IsInTargetMode() || m_curResponseMode == GameState.ResponseMode.OPTION_TARGET || m_curResponseMode == GameState.ResponseMode.OPTION_REVERSE_TARGET)
            {
                m_curState = MatchMode.TARGET_MODE;
            }
            else
            {
                // Normally happens in between turns (i.e. after button press but before response) due to network time
                m_curState = MatchMode.UNKNOWN;
            }
        }

        protected void ResetChoiceCardsIfNecessary()
        {
            if (m_prevState != m_curState && (m_prevState == MatchMode.CHOICE_MODE || m_prevState == MatchMode.SUB_OPTION_MODE))
            {
                if (!ChoiceCardMgr.Get()?.IsFriendlyShown() ?? false)
                {
                    // Potential race condition when multiple choices happen in a game
                    m_choices = null;
                    m_waitingForChoiceConfirmation = false;
                }
            }
        }

        protected void UpdateCardBeingReadState()
        {
            if (m_cardBeingRead == null || m_curZone == null)
            {
                return;
            }

            var card = m_cardBeingRead.GetCard();
            if (card == null || card.GetRow() != m_curZone ||
                (GameZone.TypeOf(m_curZone) == typeof(ZoneHand) && card.GetEntity()?.IsControlledByConcealedPlayer() == true))
            {
                StopReadingCard();
            }
        }

        protected void StopReadingCard(bool hideMouse = true)
        {
            m_cardBeingRead = null;
            m_curZone = null;

            if (hideMouse)
            {
                HideMouse();
            }
        }

        protected void HandleZoneSelection(bool minionsAndHeroesOnly = false)
        {
            if (HandleMercenariesZoneKeys(minionsAndHeroesOnly))
            {
                return;
            }
            if (KeyBinding.SEE_PLAYER_HAND.IsPressed() && !minionsAndHeroesOnly)
            {
                SeePlayerHand();
            }
            else if (IsSeePlayerSecretsPressed() && !minionsAndHeroesOnly)
            {
                SeePlayerSecrets();
            }
            else if (IsSeeOpponentSecretsPressed() && !minionsAndHeroesOnly)
            {
                SeeOpponentSecrets();
            }
            else if (KeyBinding.SEE_PLAYER_MINIONS.IsPressed())
            {
                SeePlayerMinions();
            }
            else if (KeyBinding.SEE_OPPONENT_MINIONS.IsPressed())
            {
                SeeOpponentMinions();
            }
            else if (IsSeeOpponentHeroPressed())
            {
                SeeOpponentHero();
            }
            else if (KeyBinding.SEE_PLAYER_HERO.IsPressed())
            {
                SeePlayerHero();
            }
            else if (IsSeePlayerHeroPowerPressed())
            {
                SeePlayerHeroPower();
            }
            else if (IsSeeOpponentHeroPowerPressed())
            {
                SeeOpponentHeroPower();
            }
            else if (KeyBinding.SEE_PLAYER_WEAPON.IsPressed())
            {
                SeePlayerWeapon();
            }
            else if (KeyBinding.SEE_OPPONENT_WEAPON.IsPressed())
            {
                SeeOpponentWeapon();
            }
        }

        private bool IsSeePlayerSecretsPressed()
        {
            return KeyBinding.SEE_PLAYER_SECRETS.IsPressed();
        }

        private bool IsSeeOpponentSecretsPressed()
        {
            return KeyBinding.SEE_OPPONENT_SECRETS.IsPressed();
        }

        protected virtual bool IsSeeOpponentHeroPressed()
        {
            return KeyBinding.SEE_OPPONENT_HERO.IsPressed();
        }

        protected virtual bool IsSeePlayerHeroPowerPressed()
        {
            return KeyBinding.SEE_PLAYER_HERO_POWER.IsPressed();
        }

        protected virtual bool IsSeeOpponentHeroPowerPressed()
        {
            return KeyBinding.SEE_OPPONENT_HERO_POWER.IsPressed();
        }

        internal void PopupStatusKeys()
        {
            if (KeyBinding.READ_TURN_TIME.IsPressed()) ReadTimeRemaining();
            else HandleCheckStatusKeys();
        }

        internal virtual void HandleCheckStatusKeys()
        {
            if (!MatchGame.IsPlayingBattlegrounds())
            {
                HandleReadAnomaliesKey();
            }
            if (HandleMercenariesStatusKeys())
            {
                return;
            }

            if (KeyBinding.SEE_PLAYER_MANA.IsPressed() && !m_disableManaCounters)
            {
                ReadPlayerResources();
            }
            else if (KeyBinding.SEE_OPPONENT_MANA.IsPressed() && !m_disableManaCounters)
            {
                ReadOpponentResources();
            }
            else if (KeyBinding.SEE_PLAYER_DECK.IsPressed())
            {
                ReadPlayerDeck();
            }
            else if (KeyBinding.SEE_OPPONENT_DECK.IsPressed())
            {
                ReadOpponentDeck();
            }
            else if (KeyBinding.SEE_OPPONENT_HAND.IsPressed())
            {
                ReadOpponentHand();
            }
        }

        protected void HandleReadAnomaliesKey()
        {
            if (KeyBinding.READ_ANOMALIES.IsPressed())
            {
                ReadAnomalies();
            }
        }

        protected void HandleCardReadingInput()
        {
            if (m_cardBeingRead == null)
            {
                return;
            }

            if (KeyBinding.READ_ORIGINAL_CARD_STATS.IsPressed())
            {
                ReadBigCard();
            }
            else if (!KeyBinding.READ_FIRST_ITEM.IsPressed() && !KeyBinding.READ_LAST_ITEM.IsPressed()) // they're the zone's
            {
                m_cardBeingRead.HandlePopupInput();
            }
        }

        private void ReadBigCard()
        {
            var entity = m_cardBeingRead.GetCard().GetEntity();
            if (entity.IsSecret() && !entity.IsControlledByFriendlySidePlayer()) return;
            if (entity.IsMinion() || entity.IsWeapon() || entity.IsLocation())
            {
                ReadBigCardStats();
            }
            else if (entity.IsHeroPower())
            {
                var definition = entity.GetEntityDef();
                if (definition != null && !CardWords.IsCostHidden(m_cardBeingRead.GetCard()))
                    Ui.Output(this, CardWords.GetEntityDefCost(definition));
            }
            else if (!entity.IsQuest() && !entity.IsQuestline() && !entity.IsSideQuest() && !entity.IsObjective()) return;
            if (entity.IsQuest() || entity.IsQuestline() || entity.IsSideQuest())
            {
                Ui.Output(this, CardWords.GetQuestProgressLine(entity));
            }
            Ui.Output(this, BannerText(entity));
            ReadCardEnchantments();
        }

        // What the game writes on the banner under the big card: "turns until this revives: 2", say, or a side quest's
        // or an objective's progress (EnchantmentBanner.UpdateEnchantmentBannerText)
        private static string BannerText(Entity entity)
        {
            if (entity.HasTag(GAME_TAG.ENCHANTMENT_BANNER_TEXT))
            {
                return entity.GetCustomEnchantmentBannerText();
            }
            if (entity.IsSideQuest())
            {
                return entity.GetCustomSideQuestBannerText();
            }
            return entity.IsObjective() ? entity.GetCustomObjectiveBannerText() : "";
        }

        private void ReadCardEnchantments()
        {
            Dictionary<Tuple<string, string>, uint> enchantmentCounts = new Dictionary<Tuple<string, string>, uint>();
            List<Tuple<string, string>> enchantmentInfos = new List<Tuple<string, string>>();
            var enchantments = m_cardBeingRead.GetCard().GetEntity().GetDisplayedEnchantments();
            foreach (var enchantment in enchantments)
            {
                var enchantmentInfo = new Tuple<string, string>(enchantment.GetName(), enchantment.GetCardTextInHand());
                if (!enchantmentInfos.Contains(enchantmentInfo))
                {
                    enchantmentInfos.Add(enchantmentInfo);
                }
                enchantmentCounts.TryGetValue(enchantmentInfo, out var count);
                enchantmentCounts[enchantmentInfo] = (uint)Mathf.Max(enchantment.GetTag(GAME_TAG.SPAWN_TIME_COUNT), 1) + count;
            }

            foreach (var enchantmentInfo in enchantmentInfos)
            {
                Ui.Output(this, CommonWords.GLOBAL_ENCHANTMENT);
                var enchantmentCount = enchantmentCounts[enchantmentInfo];
                var header = enchantmentCount > 1 ? GameStrings.Format("GAMEPLAY_ENCHANTMENT_MULTIPLIER_HEADER", enchantmentCount, enchantmentInfo.Item1) : enchantmentInfo.Item1;
                Ui.Output(this, header);
                Ui.Output(this, enchantmentInfo.Item2);
            }
        }

        private void ReadBigCardStats()
        {
            var entity = m_cardBeingRead.GetCard().GetEntity();

            if (CardWords.HasHiddenStats(entity) || entity.GetEntityDef() == null)
            {
                // e.g. BoH Valeera 06
                return;
            }

            var atk = entity.GetEntityDef().GetATK();
            var hp = entity.GetEntityDef().GetHealth();

            Ui.Output(this, entity.IsLocation() ? Words.Format(WordKey.READ_CARD_DURABILITY, hp)
                : Words.Format(entity.IsWeapon() ? WordKey.READ_CARD_ATK_DURABILITY : WordKey.READ_CARD_ATK_HEALTH, atk, hp));
        }

        protected void SeeOpponentMinions()
        {
            var opponentMinions = GetOpponentMinions();

            if (opponentMinions.GetCardCount() == 0)
            {
                ReadOpponentMinionsEmpty();
            }
            else
            {
                SeeZone(opponentMinions);
            }
        }

        protected virtual IZone GetOpponentMinions()
        {
            return GameZone.Of(GameState.Get().GetOpposingSidePlayer().GetBattlefieldZone());
        }

        protected virtual void ReadOpponentMinionsEmpty()
        {
            Ui.Output(this, Words.Get(WordKey.GAMEPLAY_SEE_ZONE_OPPONENT_MINIONS_EMPTY));
        }

        protected void SeePlayerMinions()
        {
            var playerMinions = GetPlayerMinions();

            if (playerMinions.GetCardCount() == 0)
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_SEE_ZONE_PLAYER_MINIONS_EMPTY));
            }
            else
            {
                SeeZone(playerMinions);
            }
        }

        protected virtual IZone GetPlayerMinions()
        {
            return GameZone.Of(GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone());
        }

        protected void SeePlayerSecrets()
        {
            var playerSecrets = GetPlayerSecrets();

            if (playerSecrets.GetCardCount() == 0)
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_SEE_ZONE_PLAYER_SECRETS_EMPTY));
            }
            else
            {
                SeeZone(playerSecrets);
            }
        }

        protected virtual IZone GetPlayerSecrets()
        {
            return GameZone.Of(GameState.Get().GetFriendlySidePlayer().GetSecretZone());
        }

        protected void SeeOpponentSecrets()
        {
            var opponentSecrets = GetOpponentSecrets();

            if (opponentSecrets.GetCardCount() == 0)
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_SEE_ZONE_OPPONENT_SECRETS_EMPTY));
            }
            else
            {
                SeeZone(opponentSecrets);
            }
        }

        protected virtual IZone GetOpponentSecrets()
        {
            return GameZone.Of(GameState.Get().GetOpposingSidePlayer().GetSecretZone());
        }

        protected void SeeOpponentHero()
        {
            var heroCard = GetOpponentHero();
            if (heroCard == null)
            {
                Ui.Output(this, CommonWords.MENU_NO_ITEMS);
                return;
            }
            FocusOnCard(heroCard, false);
        }

        protected void SeePlayerHero()
        {
            var heroCard = GetPlayerHero();
            if (heroCard == null)
            {
                Ui.Output(this, CommonWords.MENU_NO_ITEMS);
                return;
            }
            FocusOnCard(heroCard, false);
        }

        protected virtual Card GetPlayerHero()
        {
            return GameState.Get().GetFriendlySidePlayer().GetHeroCard();
        }

        protected virtual Card GetOpponentHero()
        {
            return GameState.Get().GetOpposingSidePlayer().GetHeroCard();
        }

        protected virtual void SeePlayerHeroPower()
        {
            if (TrySeeMercenariesAbilities())
            {
                return;
            }
            var heroPowers = GameState.Get().GetFriendlySidePlayer().GetHeroPowers();
            if (heroPowers.GetCardCount() != 0)
            {
                SeeZone(heroPowers);
            }
            else
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_SEE_ZONE_PLAYER_HERO_POWER_EMPTY));
            }
        }

        protected virtual void SeeOpponentHeroPower()
        {
            var heroPowers = GameState.Get().GetOpposingSidePlayer().GetHeroPowers();
            if (heroPowers.GetCardCount() != 0)
            {
                SeeZone(heroPowers);
            }
            else
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_SEE_ZONE_OPPONENT_HERO_POWER_EMPTY));
            }
        }

        protected virtual void SeePlayerWeapon()
        {
            var weapon = GameState.Get().GetFriendlySidePlayer().GetWeaponCard();
            if (weapon != null)
            {
                FocusOnCard(weapon, false);
            }
            else
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_SEE_ZONE_PLAYER_WEAPON_EMPTY));
            }
        }

        protected virtual void SeeOpponentWeapon()
        {
            var weapon = GameState.Get().GetOpposingSidePlayer().GetWeaponCard();
            if (weapon != null)
            {
                FocusOnCard(weapon, false);
            }
            else
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_SEE_ZONE_OPPONENT_WEAPON_EMPTY));
            }
        }

        private void ClickCard(bool performingDeckAction = false)
        {
            if (m_cardBeingRead == null)
            {
                return;
            }

            // (A card the game didn't pick up for T mustn't be traded once Enter picks it up)
            m_performingDeckActionWaitingForHold = performingDeckAction;

            bool asATarget = GameState.Get().IsInTargetMode();
            if (MercenariesWords.IsPlayingMercenaries() && MercenaryClicks.Click(InputManager.Get(), m_cardBeingRead.GetCard()))
            {
                if (!asATarget)
                {
                    OnMercenariesCardClicked(m_cardBeingRead.GetCard());
                }
                return;
            }

            // A click on a card goes straight to the game; only a simulated one needs the card to be under the mouse
            // first ("Try again")
            Pointer.SetTargetCard(m_cardBeingRead.GetCard());
            if (!Pointer.CanClickDirectly(m_cardBeingRead.GetCard()) && m_cardBeingRead.GetCard() != InputManager.Get().GetMousedOverCard())
            {
                Ui.Output(null, Words.Get(WordKey.GAMEPLAY_TRY_AGAIN));
                InputManager.Get().SetMousedOverCard(m_cardBeingRead.GetCard());
            }

            Pointer.Click();
        }

        internal virtual void ReadPlayerResources()
        {
            var player = GameState.Get().GetFriendlySidePlayer();
            int availableMana = player.GetNumAvailableResources();
            int totalMana = player.GetTag(GAME_TAG.RESOURCES);

            if (availableMana != totalMana)
            {
                Ui.Output(this, Words.Format(WordKey.GAMEPLAY_READ_PLAYER_MANA_CURRENT_AND_TOTAL, availableMana, totalMana));
            }
            else
            {
                Ui.Output(this, Words.Format(WordKey.GAMEPLAY_READ_PLAYER_MANA, availableMana));
            }

            // Overloaded crystals this turn
            var overloadedMana = player.GetTag(GAME_TAG.OVERLOAD_OWED);
            if (overloadedMana > 0)
            {
                Ui.Output(this, Words.Format(WordKey.GAMEPLAY_READ_PLAYER_OVERLOADED_MANA, overloadedMana));
            }

            // Locked crystals due to overload last turn
            var lockedMana = player.GetTag(GAME_TAG.OVERLOAD_LOCKED);
            if (lockedMana > 0)
            {
                Ui.Output(this, Words.Format(WordKey.GAMEPLAY_READ_PLAYER_LOCKED_MANA, lockedMana));
            }
            // Death knight corpses
            if (MatchGame.ShowsCorpses(player) && !m_disableCorpseCounters)
            {
                var corpses = player.GetNumAvailableCorpses();
                if (corpses == 0)
                {
                    Ui.Output(this, Words.Get(WordKey.GAMEPLAY_READ_CORPSES_EMPTY));
                }
                else
                {
                    Ui.Output(this, Words.Format(WordKey.GAMEPLAY_READ_CORPSES, corpses));
                }
            }
            ReadMarksOfEvil(player);

            ReadStarshipLaunchCostIfNecessary(player);
        }

        internal virtual void ReadOpponentResources()
        {
            var opponent = GameState.Get().GetOpposingSidePlayer();

            int availableMana = opponent.GetNumAvailableResources();
            int totalMana = opponent.GetTag(GAME_TAG.RESOURCES);
            if (availableMana != totalMana)
            {
                Ui.Output(this, Words.Format(WordKey.GAMEPLAY_READ_OPPONENT_MANA_CURRENT_AND_TOTAL, availableMana, totalMana));
            }
            else
            {
                Ui.Output(this, Words.Format(WordKey.GAMEPLAY_READ_OPPONENT_MANA, availableMana));
            }

            // Overloaded crystals this turn
            var overloadedMana = opponent.GetTag(GAME_TAG.OVERLOAD_OWED);
            if (overloadedMana > 0)
            {
                Ui.Output(this, Words.Format(WordKey.GAMEPLAY_READ_OPPONENT_OVERLOADED_MANA, overloadedMana));
            }
            // Death knight corpses
            if (MatchGame.ShowsCorpses(opponent) && !m_disableCorpseCounters)
            {
                var corpses = opponent.GetNumAvailableCorpses();
                if (corpses == 0)
                {
                    Ui.Output(this, Words.Get(WordKey.GAMEPLAY_READ_CORPSES_EMPTY));
                }
                else
                {
                    Ui.Output(this, Words.Format(WordKey.GAMEPLAY_READ_CORPSES, corpses));
                }
            }
            ReadMarksOfEvil(opponent);

            ReadStarshipLaunchCostIfNecessary(opponent);
        }

        // The marks the game draws beside a hero in the few games that have them (MarkOfEvilCounter, from the player's
        // MARK_OF_EVIL); the game has no words for them
        private void ReadMarksOfEvil(Player player)
        {
            var marks = player.GetTag(GAME_TAG.MARK_OF_EVIL);
            if (marks > 0)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_MARKS_OF_EVIL", "{0} |4(Mark,Marks) of Evil", marks));
            }
        }

        private void ReadStarshipLaunchCostIfNecessary(Player player)
        {
            foreach (var card in player.GetBattlefieldZone().GetCards())
            {
                if (card.GetEntity().IsLaunchpad())
                {
                    Ui.Output(this, Words.Format(WordKey.GAMEPLAY_READ_STARSHIP_LAUNCH_COST, GameUtils.StarshipLaunchCost(player)));
                    return;
                }
            }
        }

        internal void ReadAnomalies(bool addToHistory = false)
        {
            var anomalyIds = MatchGame.GetAnomalies();
            // Without any the key says nothing: most games don't have them
            foreach (var anomalyId in anomalyIds.Select((entityId) => GameUtils.TranslateCardIdToDbId(GameState.Get().GetEntity(entityId).GetCardId())))
            {
                string text = CardWords.GetAnomalyText(anomalyId);
                Ui.Output(this, text);
                if (addToHistory)
                {
                    PlayHistory.Get().AddEntry(text);
                }
            }
        }

        // Which cards of a zone are navigated can be narrowed (the Battlegrounds type filter). Positions and counts are
        // then within the shown cards.
        protected virtual bool IsZoneFiltered(IZone zone) => false;

        protected virtual bool IsCardShownInFilter(Card card) => true;

        // True when the Battlegrounds type filter hides this card in Bob's Tavern, so the "appeared in Bob's Tavern"
        // announcements leave it out too
        internal static bool IsHiddenByTavernFilter(Card card)
        {
            var zone = card?.GetRow();
            return s_instance != null && zone != null && s_instance.IsZoneFiltered(zone) && !s_instance.IsCardShownInFilter(card);
        }

        protected virtual void ReadFilteredZoneEmpty() { }

        protected List<Card> GetShownCards(IZone zone)
        {
            var ret = new List<Card>();
            for (int i = 1; i <= zone.GetCardCount(); i++)
            {
                var card = zone.GetCardAtSlot(i);
                if (card != null && IsCardShownInFilter(card))
                {
                    ret.Add(card);
                }
            }
            return ret;
        }

        private void HandleFilteredZoneInput()
        {
            var shown = GetShownCards(m_curZone);
            if (shown.Count == 0)
            {
                if (KeyContext.NumberDown().HasValue || KeyBinding.READ_NEXT_ITEM.IsPressed() || KeyBinding.READ_PREV_ITEM.IsPressed()
                    || KeyBinding.READ_FIRST_ITEM.IsPressed() || KeyBinding.READ_LAST_ITEM.IsPressed())
                {
                    ReadFilteredZoneEmpty();
                }
                return;
            }
            int cur = m_cardBeingRead != null ? shown.IndexOf(m_cardBeingRead.GetCard()) : -1;
            int? target = null;
            int? numKeyPressed = KeyContext.NumberDown();
            if (numKeyPressed.HasValue)
            {
                target = numKeyPressed.Value - 1;
            }
            else if (KeyBinding.READ_NEXT_ITEM.IsPressed())
            {
                target = cur + 1;
            }
            else if (KeyBinding.READ_PREV_ITEM.IsPressed())
            {
                target = cur < 0 ? 0 : cur - 1;
            }
            else if (KeyBinding.READ_FIRST_ITEM.IsPressed())
            {
                target = 0;
            }
            else if (KeyBinding.READ_LAST_ITEM.IsPressed())
            {
                target = shown.Count - 1;
            }
            if (target.HasValue && target.Value >= 0 && target.Value < shown.Count)
            {
                FocusOnCard(shown[target.Value], false);
            }
        }

        protected void HandleZoneInput()
        {
            if (m_curZone == null)
            {
                return;
            }

            if (IsZoneFiltered(m_curZone))
            {
                HandleFilteredZoneInput();
                return;
            }

            int? numKeyPressed = KeyContext.NumberDown();

            if (numKeyPressed.HasValue)
            {
                ReadCardInZone(numKeyPressed.Value);
            }
            else if (KeyBinding.READ_NEXT_ITEM.IsPressed())
            {
                int curPos = GetCardBeingReadPosition();
                ReadCardInZone(curPos + 1);
            }
            else if (KeyBinding.READ_PREV_ITEM.IsPressed())
            {
                int curPos = GetCardBeingReadPosition();
                ReadCardInZone(curPos - 1);
            }
            else if (KeyBinding.READ_FIRST_ITEM.IsPressed())
            {
                ReadCardInZone(1);
            }
            else if (KeyBinding.READ_LAST_ITEM.IsPressed())
            {
                ReadCardInZone(m_curZone.GetCardCount());
            }
        }

        protected void HandleValidOptionsSelectionInput()
        {
            if (KeyBinding.READ_NEXT_VALID_ITEM.IsPressed())
            {
                FindNextValidCard();
            }
            else if (KeyBinding.READ_PREV_VALID_ITEM.IsPressed())
            {
                FindNextValidCard(true);
            }
        }

        private void FindNextValidCard(bool reverseDirection = false)
        {
            List<Card> candidates = GetCandidateOptions();
            List<Card> validOptions = GetValidOptions(candidates);

            if (validOptions.Count == 0)
            {
                OnNoValidPlays();
                return;
            }
            else if (validOptions.Count == 1)
            {
                // The only one left is read again, even when it's the one you're on: "no more valid options" would sound too
                // much like "no valid plays"
                FocusOnCard(validOptions[0], true);
            }

            if (GameState.Get().IsInTargetMode() && m_cardBeingRead?.GetCard().GetEntity() is Entity source && source.IsHeroPower() && source.IsControlledByFriendlySidePlayer())
            {
                m_cardBeingRead = null;
            }

            if (m_cardBeingRead == null)
            {
                if (reverseDirection)
                {
                    FocusOnCard(validOptions[validOptions.Count - 1], false);
                    return;
                }
                else
                {
                    FocusOnCard(validOptions[0], false);
                    return;
                }
            }

            int curCardIndex = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i] == m_cardBeingRead.GetCard())
                {
                    curCardIndex = i;
                }
            }

            int inc = reverseDirection ? -1 : 1;

            for (int toRead = candidates.Count - 1, i = curCardIndex + inc; toRead > 0; toRead--, i += inc)
            {
                if (i < 0)
                {
                    i = candidates.Count - 1;
                }
                else if (i >= candidates.Count)
                {
                    i = 0;
                }

                var card = candidates[i];

                if (IsValidOption(card))
                {
                    FocusOnCard(card, false);
                    return;
                }
            }
        }

        private List<Card> GetValidOptions(List<Card> candidates)
        {
            var ret = new List<Card>();

            foreach (var card in candidates)
            {
                if (IsValidOption(card))
                {
                    ret.Add(card);
                }
            }

            return ret;
        }

        private List<Card> GetCandidateOptions()
        {
            var cycleFriendlyEntitiesFirst = true;

            var state = GameState.Get();
            bool aiming = state.IsInTargetMode() || state.IsInReverseTargetMode();
            if (state.IsInTargetMode())
            {
                if (MatchGame.TargetOption(state) == null) return new List<Card>();
                var sourceEntity = state.GetEntity(state.GetSelectedNetworkOption().Main.ID);
                if (sourceEntity != null && CardEffects.AimsAtEnemies(sourceEntity.GetCardId()))
                {
                    cycleFriendlyEntitiesFirst = false;
                }
            }

            var ret = new List<Card>();
            var player = GameState.Get().GetFriendlySidePlayer();
            var opponent = GameState.Get().GetOpposingSidePlayer();

            var playerWeapon = player.GetWeaponCard();
            var playerHero = player.GetHeroCard();
            var opponentWeapon = opponent.GetWeaponCard();
            var opponentHero = opponent.GetHeroCard();

            var playerEntities = new List<Card>();
            var opponentEntities = new List<Card>();

            playerEntities.AddRange(player.GetHandZone().GetCards());
            if (playerWeapon != null) playerEntities.Add(playerWeapon);
            if (playerHero != null) playerEntities.Add(playerHero);
            playerEntities.AddRange(PowersBeside(player));
            playerEntities.AddRange(player.GetBattlefieldZone().GetCards());

            // The type filter applies to shopping. Tab must still reach every
            // legal target of a spell or ability, including a hidden minion.
            opponentEntities.AddRange(opponent.GetBattlefieldZone().GetCards().Where(card => aiming || !IsHiddenByTavernFilter(card)));
            if (opponentHero != null) opponentEntities.Add(opponentHero);
            if (opponentWeapon != null) opponentEntities.Add(opponentWeapon);
            opponentEntities.AddRange(PowersBeside(opponent));

            AddMercenariesCandidates(playerEntities);
            AddTimewarpCandidates(opponentEntities);

            if (cycleFriendlyEntitiesFirst)
            {
                ret.AddRange(playerEntities);
                ret.AddRange(opponentEntities);
            }
            else
            {
                ret.AddRange(opponentEntities);
                ret.AddRange(playerEntities);
            }

            return ret;
        }

        // Beside a hero: every hero power (Mug'Zee has two; the game's own GetHeroPowerCard only knows the first)
        protected virtual IEnumerable<Card> PowersBeside(Player player) => player.HeroPowerCards()
            .OrderBy(c => c.GetEntity()?.GetTag(GAME_TAG.ADDITIONAL_HERO_POWER_INDEX) ?? 0);

        protected virtual void AddTimewarpCandidates(List<Card> cards)
        {
        }

        private bool IsValidOption(Card card)
        {
            if (card == null)
            {
                return false;
            }

            Entity entity = card.GetEntity();

            if (GameState.Get().IsInMainOptionMode())
            {
                if (IsMercenaryNeedingAbility(entity))
                {
                    return true;
                }
                return GameState.Get().IsValidOption(entity);
            }
            else if (GameState.Get().IsInSubOptionMode())
            {
                return GameState.Get().IsValidSubOption(entity);
            }
            else if (GameState.Get().IsInChoiceMode())
            {
                return GameState.Get().IsChoice(entity);
            }
            else if (GameState.Get().IsInTargetMode() || GameState.Get().IsInReverseTargetMode())
            {
                var state = GameState.Get();
                var option = MatchGame.TargetOption(state);
                return option != null && entity != null && state.IsEntityInputEnabled(entity) && option.IsValidTarget(entity.GetEntityId());
            }

            return false;
        }

        private int GetCardBeingReadPosition()
        {
            for (int i = 1; i <= m_curZone.GetCardCount(); i++)
            {
                if (m_curZone.GetCardAtSlot(i) == m_cardBeingRead.GetCard())
                {
                    return i;
                }
            }

            return 0;
        }

        private void ReadCardInZone(int pos)
        {
            Card card = m_curZone.GetCardAtSlot(pos);

            if (card != null)
            {
                FocusOnCard(card, false);
            }
        }

        protected void FocusOnCard(Card card, bool forceZoneRead)
        {
            SetCardBeingRead(card, forceZoneRead);

            var speech = m_cardBeingRead.GetLine(0);

            var zonePos = card.GetRow().FindCardPos(card); // (the card's own zone position is wrong for secrets)
            var zoneCount = card.GetRow().GetCardCount();
            if (IsZoneFiltered(card.GetRow()))
            {
                var shown = GetShownCards(card.GetRow());
                int index = shown.IndexOf(card);
                if (index >= 0)
                {
                    zonePos = index + 1;
                    zoneCount = shown.Count;
                }
            }

            if (ShouldReadCardAsList(card))
            {
                Ui.Output(this, Sayings.MENU_OPTION(speech, zonePos, zoneCount));
            }
            else
            {
                Ui.Output(this, speech);
            }
            MatchCues.Preview(this, card.GetEntity());
            MoveMouseToCard(card);
            OnCardSelected(card, m_cardBeingRead);
        }

        protected bool ShouldReadCardAsList(Card card)
        {
            var opponent = GameState.Get().GetOpposingSidePlayer();
            var zone = card.GetRow();
            if (zone is VirtualZone { IsHeroPowerRow: true }) return zone.GetCardCount() > 1;

            return zone == GetPlayerHand() ||
                zone == GameZone.Of(opponent.GetHandZone()) ||
                zone == GetPlayerMinions() ||
                zone == GetOpponentMinions() ||
                zone == GetPlayerSecrets() ||
                zone == GetOpponentSecrets() ||
                card.GetEntity().IsBattlegroundTrinket() ||
                (card.GetEntity().IsBattlegroundQuestReward() && zone.GetCardCount() > 1) ||
                IsMercenariesAbilityZone(zone) ||
                IsMercenariesBench(zone) ||
                card.GetEntity().IsHeroPower() && zone.GetCardCount() > 1;
        }

        // The card being read is the one the game shows: under its mouse
        protected void MoveMouseToCard(Card card)
        {
            if (GameZone.TypeOf(card.GetRow()) != typeof(ZoneHand))
            {
                Pointer.MoveTo(card);
            }
            else if (IsUnderMouse(card))
            {
                Pointer.SetTargetCard(card); // not moved: the game lifts it out of the hand, away from where it was pointed at
            }
            else
            {
                UncoverHand();
                Pointer.MoveToHandCard(card);
            }
        }

        protected virtual bool IsUnderMouse(Card card) => card.IsMousedOver();

        protected virtual void UncoverHand()
        {
        }

        // After repeated errors (Ui), what was going on is cancelled, as Escape does
        internal virtual void RecoverAfterErrors()
        {
            StopFaceAttacks(); // they have the keys until they're done
            CancelOption();
        }

        private void CancelOption()
        {
            Pointer.RightClick();
            HideMouse();
        }

        internal virtual void ReadOpponentHand()
        {
            var opponent = GameState.Get().GetOpposingSidePlayer();
            int numCards = opponent.GetHandZone().GetCardCount();

            if (numCards > 0 && opponent.IsRevealed() && !MatchGame.IsPlayingBattlegrounds() && !MercenariesWords.IsPlayingMercenaries() &&
                m_heldCard == null && Ui.IsCurrentlyFocused(this) &&
                (m_curState == MatchMode.MAIN_OPTION_MODE || m_curState == MatchMode.OPPONENT_TURN ||
                 m_curState == MatchMode.WAITING || m_curState == MatchMode.CHOICE_MODE_CHOICES_HIDDEN ||
                 m_curState == MatchMode.RewindMode || m_curState == MatchMode.UNKNOWN))
            {
                SeeZone(GameZone.Of(opponent.GetHandZone()));
                return;
            }
            Ui.Output(this, Words.Format(WordKey.GAMEPLAY_READ_OPPONENT_HAND, numCards));
        }

        internal virtual void ReadPlayerDeck()
        {
            ReadDeck(GameState.Get().GetFriendlySidePlayer());
        }

        internal virtual void ReadOpponentDeck()
        {
            ReadDeck(GameState.Get().GetOpposingSidePlayer());
        }

        // These are the two extra tooltips shown over a deck. Neither exposes its contents.
        private void ReadDeck(Player owner)
        {
            bool friendly = owner.IsFriendlySide();
            var effects = owner.GetEnchantments();
            int Value(string id) => effects?.Find(e => e.GetCardId() == id)?.GetTag(GAME_TAG.TAG_SCRIPT_DATA_NUM_2) ?? 0;
            if (owner.GetHero()?.HasTag(GAME_TAG.DEMON_PORTAL_DECK) == true)
            {
                int buff = Value("GDB_145e");
                var key = friendly ? "GAMEPLAY_TOOLTIP_DECK_DESCRIPTION_DEMON_PORTAL_FRIENDLY" : "GAMEPLAY_TOOLTIP_DECK_DESCRIPTION_DEMON_PORTAL_OPPOSING";
                Ui.Output(this, buff > 0 ? GameStrings.Format(key + "_BUFFED", buff, buff) : GameStrings.Get(key));
            }
            else
            {
                var count = owner.GetDeckZone().GetCardCount();
                Ui.Output(this, Words.Format(friendly ? WordKey.GAMEPLAY_READ_PLAYER_DECK : WordKey.GAMEPLAY_READ_OPPONENT_DECK, count));
            }
            int pending = Value("JAIL_509e");
            if (pending > 0)
            {
                Ui.Output(this, GameStrings.Format(friendly ? "GAMEPLAY_TOOLTIP_FRIENDLYDECK_OVERDRAWN_DESCRIPTION"
                    : "GAMEPLAY_TOOLTIP_ENEMYDECK_OVERDRAWN_DESCRIPTION", pending));
            }
        }

        protected void SeePlayerHand()
        {
            var playerHand = GetPlayerHand();
            if (playerHand.GetCardCount() == 0)
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_SEE_ZONE_PLAYER_HAND_EMPTY));
            }
            else
            {
                SeeZone(playerHand);
            }
        }

        protected virtual IZone GetPlayerHand()
        {
            return GameZone.Of(GameState.Get().GetFriendlySidePlayer().GetHandZone());
        }

        protected void SeeZone(IZone zone)
        {
            if (zone == null)
            {
                return;
            }

            Card card = zone.GetCardAtSlot(1);
            if (IsZoneFiltered(zone))
            {
                var shown = GetShownCards(zone);
                if (shown.Count == 0)
                {
                    ReadFilteredZoneEmpty();
                    return;
                }
                card = shown[0];
            }

            if (card != null) // Race conditions
            {
                FocusOnCard(card, true);
            }
        }

        private void OnGameStart()
        {
            try
            {
                m_curPhase = MatchPhase.PLAYING;
                m_choosingOneAtStart = false;
                m_curState = MatchMode.WAITING;

                GameState.Get().RegisterGameOverListener(OnGameOver);
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
        }

        protected void OnGameOver(TAG_PLAYSTATE playState, object userData)
        {
            m_curPhase = MatchPhase.GAME_OVER;

            Ui.Output(this, GetGameOverMessage(playState));
            SaveGameHistory();
        }

        private void SaveGameHistory()
        {
            if (MatchGame.IsPlayingBattlegrounds()) return;
            if (StoredOptions.GetBool("ACCESSIBILITY_SAVE_BATTLE_LOGS", false))
            {
                var state = GameState.Get();
                PlayHistory.Get().SaveToFile(DateTime.Now.ToString("yyyy-M-d H_mm") + " " + MatchGame.BannerName(state.GetFriendlySidePlayer()) + " v " + MatchGame.BannerName(state.GetOpposingSidePlayer()) + ".txt");
            }
        }

        private string GetGameOverMessage(TAG_PLAYSTATE playState)
        {
            switch (playState)
            {
                case TAG_PLAYSTATE.WON:
                    return Words.Get(WordKey.GAMEPLAY_GAME_OVER_WON);
                case TAG_PLAYSTATE.LOST:
                case TAG_PLAYSTATE.CONCEDED:
                    return Words.Get(WordKey.GAMEPLAY_GAME_OVER_LOST);
                case TAG_PLAYSTATE.TIED:
                    return Words.Get(WordKey.GAMEPLAY_GAME_OVER_TIED);
                default:
                    return Words.Get(WordKey.GAMEPLAY_GAME_OVER_GENERIC);
            }
        }

        public void OnShowBigCard(HistoryCard card)
        {
            try
            {
                ModLog.Detail($"Card played: {card.GetEntity().GetName()} / type = {card.Field<HistoryInfoType>("m_historyInfoType")}");

                if (card.Field<HistoryInfoType>("m_historyInfoType") == HistoryInfoType.CARD_PLAYED)
                {
                    PlayNarration.Get().OnBigCardPlayed(card.OriginTaskList(), card.GetEntity(), card.GetBigCardPostTransformedEntity());
                }
                else if (card.Field<HistoryInfoType>("m_historyInfoType") == HistoryInfoType.TRIGGER)
                {
                    OnCardTriggered(card.OriginTaskList(), card.GetEntity());
                }
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
        }

        private void OnCardTriggered(PowerTaskList taskList, Entity card)
        {
            PlayNarration.Get().OnBigCardTriggered(taskList, card);
        }

        public void OnChoice(List<Card> cards, string title)
        {
            // Clear up any previous choices
            m_choices = null;
            StopReadingCard();
            m_waitingForChoiceConfirmation = false;

            try
            {
                m_choices = new UiList<CardItem>(this, cards.ConvertAll(card => CardItem.CreateCard(this, card)));
                m_curPhase = MatchPhase.PLAYING;
                m_choosingOneAtStart = true;
                Announce(() =>
                {
                    Ui.Output(this, title);
                    m_choices.StartReading();
                    if (CanRerollChoice())
                    {
                        Ui.Output(this, Words.Format(WordKey.GAMEPLAY_REROLL_CHOICE_HELP, KeyBinding.REROLL_CHOICE));
                    }
                });

                PlayHistory.Get().AddEntry(title + ": " + EntityNames.GetNames(cards));
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
        }

        // Something to choose from that comes up under a popup (the chat history, the friends list), where nothing of the
        // match's is heard, is said again once the match has the keys and it's still there
        private Action m_unheard;

        private void Announce(Action say)
        {
            say();
            m_unheard = Ui.IsCurrentlyFocused(this) ? null : say;
        }

        private void AnnounceUnheard()
        {
            var say = m_unheard;
            m_unheard = null;
            say?.Invoke();
        }

        private static bool CanRerollChoice()
        {
            var reroll = MatchGame.RerollTryGet();
            return reroll != null && GameUi.IsOn(reroll.gameObject); // the game switches it on when there's a reroll to use
        }

        public void OnSubOption(List<Card> cards)
        {
            // Clear up any previous choices
            m_choices = null;
            m_waitingForChoiceConfirmation = false;
            StopReadingCard();

            try
            {
                m_choices = new UiList<CardItem>(this, cards.ConvertAll(card => CardItem.CreateCard(this, card)));

                Announce(() =>
                {
                    Ui.Output(this, Words.Get(WordKey.GAMEPLAY_CHOOSE_ONE));
                    m_choices.StartReading();
                });
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
        }

        public void OnMulliganChoiceStart(List<Card> startingCards, NormalButton mulliganConfirmButton)
        {
            try
            {
                m_mulliganConfirmButton = mulliganConfirmButton;
                m_waitingForMulliganReplacementCards = false;
                m_reviewingOpeningHand = false;

                var items = startingCards.ConvertAll(card => CardItem.CreateCard(this, card));
                m_mulliganCards = new UiList<CardItem>(this, items);
                m_mulliganMarkedForReplacement = items.ToDictionary(item => item, item => false);

                Announce(() =>
                {
                    Ui.Output(this, Words.Get(WordKey.GAMEPLAY_MULLIGAN));
                    Ui.Output(this, Words.Get(WordKey.GAMEPLAY_MULLIGAN_KEEP_OR_REPLACE_CARDS));
                    m_mulliganCards.StartReading();
                });
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
        }

        #region Help
        public virtual string GetHelp()
        {
            switch (m_curPhase)
            {
                case MatchPhase.WAITING_FOR_GAME_TO_START:
                    return GetWaitingForGameToStartHelp();
                case MatchPhase.MULLIGAN:
                    return GetMulliganHelp();
                case MatchPhase.WAITING_FOR_OPPONENT_MULLIGAN:
                    return GetWaitingForOpponentHelp();
                case MatchPhase.PLAYING:
                    return GetPlayingHelp();
                case MatchPhase.GAME_OVER:
                    return GetGameOverHelp();
                default:
                    return "";
            }
        }

        private string GetGameOverHelp()
        {
            return Words.Get(WordKey.GAMEPLAY_GAME_OVER_GENERIC);
        }

        protected virtual string GetPlayingHelp()
        {
            if (m_board != null)
            {
                return m_board.GetHelp();
            }

            if (EmoteHandler.Get()?.AreEmotesActive() ?? false)
            {
                return m_emotes?.GetHelp();
            }
            else if (EnemyEmoteHandler.Get()?.AreEmotesActive() ?? false)
            {
                return m_enemyEmotes?.GetHelp();
            }

            switch (m_curState)
            {
                case MatchMode.OPPONENT_TURN:
                    return GetOpponentTurnHelp();
                case MatchMode.MAIN_OPTION_MODE:
                    return GetMainOptionModeHelp();
                case MatchMode.SUB_OPTION_MODE:
                    return GetSubOptionModeHelp();
                case MatchMode.TARGET_MODE:
                    return GetTargetModeHelp();
                case MatchMode.RewindMode:
                    return GetRewindModeHelp();
                case MatchMode.CHOICE_MODE:
                    return GetChoiceModeHelp();
                case MatchMode.CHOICE_MODE_CHOICES_HIDDEN:
                    return GetHiddenChoiceHelp();
                case MatchMode.SUMMONING_MINION:
                    return WithPlacementHelp(GetSummoningMinionHelp());
                case MatchMode.POSITIONING_LOCATION:
                    return WithPlacementHelp(GetPositioningLocationHelp());
                case MatchMode.MOVING_MINION:
                    return WithPlacementHelp(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_MOVE_HELP",
                        "Use {0} and {1} to move. Press {2} or {3} to put the minion down, or {4} to cancel.",
                        KeyBinding.READ_PREV_ITEM, KeyBinding.READ_NEXT_ITEM, KeyBinding.CONFIRM, KeyBinding.SPACE, KeyBinding.BACK));
                case MatchMode.PLAYING_CARD:
                    return GetPlayingCardHelp();
                case MatchMode.CONFIRMING_END_TURN:
                    return GetConfirmingEndTurnHelp();
                case MatchMode.BROWSING_HISTORY:
                    return GetBrowsingHistoryHelp();
                case MatchMode.PERFORMING_DECK_ACTION:
                    return GetDeckActionHelp();
                case MatchMode.SHOP_CHOICE:
                    return GetShopChoiceHelp();
                case MatchMode.UNKNOWN:
                case MatchMode.WAITING:
                    // Between two of your moves, and the whole fight in Mercenaries
                    return MercenariesWords.IsPlayingMercenaries() ? WithGameBoardHelp(GetMercenariesMainOptionHelp(false)) : "";
                default:
                    return "";
            }
        }

        private string GetWaitingForOpponentHelp()
        {
            return Words.Get(WordKey.GAMEPLAY_WAITING_FOR_OPPONENT);
        }

        protected virtual string GetMulliganHelp()
        {
            if (m_reviewingOpeningHand) return m_mulliganCards.GetHelp(false);
            return WithTimerHelp(Words.Format(WordKey.GAMEPLAY_MULLIGAN_HELP, KeyBinding.MULLIGAN_MARK_CARD, KeyBinding.CONFIRM));
        }

        protected string WithTimerHelp(string help) => RemainingSeconds(out _).HasValue
            ? SpokenText.CombineSentences(help, Words.Format(WordKey.BATTLEGROUNDS_TUTORIAL_READ_TIME_REMAINING, KeyBinding.READ_TURN_TIME))
            : help;

        private string GetWaitingForGameToStartHelp()
        {
            return Words.Get(WordKey.GAMEPLAY_MULLIGAN_HELP_WAITING_FOR_GAME_TO_START);
        }

        private string GetBrowsingHistoryHelp()
        {
            return SpokenText.CombineSentences(GetOrNarrateHelpSpeech(Sayings.GAMEPLAY_READ_HISTORY_HELP), PlayHistory.NavigationHelp);
        }

        private string GetConfirmingEndTurnHelp()
        {
            if (m_confirmingEndTurnCancel)
            {
                return CancelEndTurnQuestion();
            }
            return GetOrNarrateHelpSpeech(Sayings.GAMEPLAY_CONFIRM_END_TURN_HELP);
        }

        private string GetPlayingCardHelp()
        {
            return GetOrNarrateHelpSpeech(Sayings.GAMEPLAY_PLAY_CARD_HELP);
        }

        private string GetDeckActionHelp()
        {
            return GetOrNarrateHelpSpeech(Sayings.TUTORIAL_HOGGER_2_5);
        }

        private string GetShopChoiceHelp()
        {
            return Words.Format(WordKey.BATTLEGROUNDS_TIMEWARPED_TAVERN_HELP, KeyBinding.SEE_OPPONENT_MINIONS, KeyBinding.CONFIRM, KeyBinding.SEE_PLAYER_MANA);
        }

        private static string WithPlacementHelp(string help) =>
            SpokenText.CombineSentences(help, Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_REPEAT_POSITION_HELP",
                "Press {0} to hear the position and nearby cards", KeyBinding.READ_CUR_LINE));

        private string GetSummoningMinionHelp()
        {
            if (MercenariesWords.IsPlayingMercenaries())
            {
                return GetMercenariesSummoningHelp();
            }
            return GetOrNarrateHelpSpeech(Sayings.GAMEPLAY_SUMMON_MINION_HELP);
        }

        private string GetPositioningLocationHelp()
        {
            return GetOrNarrateHelpSpeech(Sayings.GAMEPLAY_POSITION_LOCATION_HELP);
        }

        private string GetChoiceModeHelp()
        {
            if (m_waitingForChoiceConfirmation)
            {
                return CommonWords.GLOBAL_PRESS_ENTER_TO_CONFIRM_OR_BACKSPACE_TO_CANCEL;
            }
            if (GroupChoice() != null)
                return Text.Get("ACCESSIBILITY_REWRITE_MATCH_GROUP_HELP", "Use the arrows to read the choices. Press {0} to select a card or take it back, {1} to confirm, and {2} to inspect the board", KeyBinding.CONFIRM, KeyBinding.SPACE, KeyBinding.READ_NEXT_VALID_ITEM);
            return GetOrNarrateHelpSpeech(Sayings.GAMEPLAY_CHOICE_MODE_HELP);
        }

        protected static string GetHiddenChoiceHelp()
        {
            return Words.Format(WordKey.GAMEPLAY_HIDDEN_CHOICE_HELP, KeyBinding.READ_NEXT_VALID_ITEM);
        }

        private string GetTargetModeHelp()
        {
            return GetOrNarrateHelpSpeech(Sayings.GAMEPLAY_CHOOSE_TARGET_HELP);
        }

        private string GetRewindModeHelp()
        {
            return Words.Format(WordKey.GAMEPLAY_REWIND_MODE_HELP, KeyBinding.REWIND, KeyBinding.REWIND_KEEP);
        }

        private string GetSubOptionModeHelp()
        {
            string help = GetOrNarrateHelpSpeech(Sayings.GAMEPLAY_CHOICE_MODE_HELP);
            return GameMgr.Get().IsSpectator() ? help : SpokenText.CombineSentences(help, Words.Format(WordKey.GAMEPLAY_CANCEL_HELP, KeyBinding.BACK));
        }

        protected virtual string GetMainOptionModeHelp()
        {
            string help = MercenariesWords.IsPlayingMercenaries() ? GetMercenariesMainOptionHelp(!GameMgr.Get().IsSpectator())
                : m_cardBeingRead != null ? NarrateMainOptionWhenCardBeingRead() : NarrateMainOption();
            return WithTimerHelp(WithGameBoardHelp(help));
        }

        private string WithGameBoardHelp(string help) => IsPlayingTutorial() ? help : SpokenText.CombineLines(new List<string> { help, GameBoardHelp });

        private string NarrateMainOption()
        {
            var speeches = GetMainOptionSpeeches(false);

            return GetOrNarrateHelpSpeeches(speeches);
        }

        private List<Saying> GetMainOptionSpeeches(bool hasReadEndTurn, bool readManaFirst = false)
        {
            var playerHasValidOptions = PlayerHasValidOptions();

            var speeches = new List<Saying>();

            if (!hasReadEndTurn && !playerHasValidOptions && !GameMgr.Get().IsSpectator())
            {
                speeches.Add(Sayings.GAMEPLAY_END_TURN_HELP);
            }

            if (readManaFirst)
            {
                speeches.Add(Sayings.GAMEPLAY_READ_PLAYER_MANA_HELP);
            }

            if (PlayerHasValidOptions())
            {
                speeches.Add(Sayings.GAMEPLAY_SEE_VALID_OPTIONS);
            }

            if (GameState.Get().GetFriendlySidePlayer().GetHandZone().GetCardCount() > 0)
            {
                speeches.Add(Sayings.GAMEPLAY_SEE_PLAYER_HAND_HELP);
            }

            if (GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone().GetCardCount() > 0)
            {
                speeches.Add(Sayings.GAMEPLAY_SEE_PLAYER_MINIONS_HELP);
            }

            if (GameState.Get().GetFriendlySidePlayer().GetSecretZone().GetCardCount() > 0)
            {
                speeches.Add(Sayings.GAMEPLAY_SEE_PLAYER_SECRETS_HELP);
            }

            speeches.Add(Sayings.GAMEPLAY_SEE_PLAYER_HERO_HELP);

            if (GameState.Get().GetFriendlySidePlayer().GetHeroPower() != null)
            {
                speeches.Add(Sayings.GAMEPLAY_READ_PLAYER_HERO_POWER_HELP);
            }

            if (GameState.Get().GetOpposingSidePlayer().GetHeroPower() != null)
            {
                speeches.Add(Sayings.GAMEPLAY_READ_OPPONENT_HERO_POWER_HELP);
            }

            speeches.Add(Sayings.GAMEPLAY_SEE_OPPONENT_HERO_HELP);

            if (GameState.Get().GetOpposingSidePlayer().GetBattlefieldZone().GetCardCount() > 0)
            {
                speeches.Add(Sayings.GAMEPLAY_SEE_OPPONENT_MINIONS_HELP);
            }

            // Counts
            if (!IsPlayingTutorial())
            {
                speeches.Add(Sayings.GAMEPLAY_COUNT_PLAYER_DECK_HELP);
                speeches.Add(Sayings.GAMEPLAY_COUNT_OPPONENT_DECK_HELP);
                speeches.Add(Sayings.GAMEPLAY_COUNT_OPPONENT_HAND_HELP);
                speeches.Add(Sayings.GAMEPLAY_COUNT_OPPONENT_SECRETS_HELP);
            }

            if (!readManaFirst)
            {
                speeches.Add(Sayings.GAMEPLAY_READ_PLAYER_MANA_HELP);
            }

            if (!IsPlayingTutorial())
            {
                speeches.Add(Sayings.GAMEPLAY_READ_OPPONENT_MANA_HELP);
                speeches.Add(Sayings.GAMEPLAY_OPEN_HISTORY_LOG_HELP);
            }

            return speeches;
        }

        private bool IsPlayingTutorial()
        {
            var gameEntity = GameState.Get().GetGameEntity();

            return gameEntity.GetType().IsSubclassOf(typeof(TutorialEntity));
        }

        private bool PlayerHasValidOptions()
        {
            var candidates = GetCandidateOptions();
            return GetValidOptions(candidates).Count > 0;
        }

        private string NarrateMainOptionWhenCardBeingRead()
        {
            var card = m_cardBeingRead.GetCard();
            var playerHand = GameZone.Of(GameState.Get().GetFriendlySidePlayer().GetHandZone());
            var playerBattlefield = GameZone.Of(GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone());
            var playerHero = GameState.Get().GetFriendlySidePlayer().GetHeroCard();

            var speeches = new List<Saying>();

            var hasReadEndTurn = false;
            bool watching = GameMgr.Get().IsSpectator(); // who only watches can read, not play

            if (!PlayerHasValidOptions() && !watching)
            {
                speeches.Add(Sayings.GAMEPLAY_END_TURN_HELP);
                hasReadEndTurn = true;
            }

            speeches.Add(Sayings.GAMEPLAY_READ_CARD_HELP);

            if (Tooltips.Any)
            {
                speeches.Add(Sayings.GAMEPLAY_READ_CARD_TOOLTIP_HELP);
            }

            var readManaFirst = false;

            if (IsValidOption(card) && !watching)
            {
                if (card.GetRow() == playerHand)
                {
                    speeches.Add(Sayings.GAMEPLAY_PLAY_CARD_HELP);

                    if (card.GetEntity().IsTradeable())
                    {
                        speeches.Add(Sayings.GAMEPLAY_TRADE_CARD_HELP);
                    }
                    if (card.GetEntity().IsForgeable())
                    {
                        speeches.Add(Sayings.GAMEPLAY_FORGE_CARD_HELP);
                    }
                    if (card.GetEntity().IsPrepareable())
                    {
                        speeches.Add(Sayings.GAMEPLAY_PREPARE_CARD_HELP);
                    }
                }
                else if (card.GetRow() == playerBattlefield)
                {
                    speeches.Add(Sayings.GAMEPLAY_ATTACK_WITH_MINION_HELP);
                }
                else if (card == playerHero)
                {
                    speeches.Add(Sayings.GAMEPLAY_ATTACK_WITH_HERO_HELP);
                }
                else if (card.GetEntity().IsHeroPower())
                {
                    speeches.Add(Sayings.GAMEPLAY_USE_HERO_POWER_HELP);
                }
            }
            else
            {
                if (card.GetRow() == playerHand)
                {
                    readManaFirst = true;
                }
            }

            speeches.AddRange(GetMainOptionSpeeches(hasReadEndTurn, readManaFirst));

            return GetOrNarrateHelpSpeeches(speeches);
        }

        protected virtual string GetOpponentTurnHelp()
        {
            return WithGameBoardHelp(GetOrNarrateHelpSpeech(Sayings.GAMEPLAY_OPPONENT_TURN_VOICE));
        }

        private string GetOrNarrateHelpSpeech(Saying speech)
        {
            return speech.GetLocalizedText();
        }

        private string GetOrNarrateHelpSpeeches(List<Saying> speeches)
        {
            var lines = new List<string>(speeches.Count);
            speeches.ForEach(s => lines.Add(s.GetLocalizedText()));

            return SpokenText.CombineLines(lines);
        }

        #endregion Help

        public void OnGainedFocus()
        {
            // Nothing is said: a match reads itself as it goes on
        }

        #region Tutorial stuff
        private Dictionary<Card, Action<CardItem>> m_cardSelectedListeners = new Dictionary<Card, Action<CardItem>>();
        private Dictionary<Card, Action> m_summoningMinionListeners = new Dictionary<Card, Action>();

        private void OnCardSelected(Card card, CardItem item)
        {
            if (m_cardSelectedListeners.ContainsKey(card))
            {
                m_cardSelectedListeners[card](item);
                m_cardSelectedListeners.Remove(card);
            }

            OnCardHovered(card);
        }

        private void OnSummoningMinion(Card card)
        {
            if (m_summoningMinionListeners.ContainsKey(card))
            {
                m_summoningMinionListeners[card]();
                m_summoningMinionListeners.Remove(card);
            }
        }

        internal void RegisterCardSelectedListener(Card card, Action<CardItem> action)
        {
            m_cardSelectedListeners[card] = action;
        }

        internal void RegisterSummoningCardListener(Card card, Action action)
        {
            m_summoningMinionListeners[card] = action;
        }

        private void OnNoValidPlays()
        {
            Ui.Output(this, Words.Get(WordKey.GAMEPLAY_NO_VALID_PLAYS));
            StopReadingCard();
        }
        #endregion

        #region Emotes
        private UiMenu m_emotes;
        private UiMenu m_enemyEmotes;

        internal void OnEmotesShown(List<EmoteOption> availableEmotes)
        {
            m_emotes = new UiMenu(this, "", EmoteHandler.Get().HideEmotes, false, true);

            foreach (var emote in availableEmotes)
            {
                // (the Battlegrounds ones are only a picture)
                var label = emote.Field<string>("m_currentStringTag");
                if (!string.IsNullOrEmpty(label))
                {
                    m_emotes.AddOption(GameStrings.Get(label), emote.DoClick);
                }
            }

            m_emotes.StartReading();
        }

        internal void OnEnemyEmotesShown(EnemyEmoteHandler handler)
        {
            m_enemyEmotes = new UiMenu(this, "", handler.HideEmotes, false, true);

            foreach (var choice in handler.MuteChoices())
            {
                m_enemyEmotes.AddOption(choice.Key, choice.Value);
            }

            m_enemyEmotes.StartReading();
        }

        // The game's mute buttons (Squelch, or Mute All and the like in Battlegrounds) have the keys while they're open
        protected bool HandleEnemyEmoteKeys()
        {
            if (!(EnemyEmoteHandler.Get()?.AreEmotesActive() ?? false))
            {
                return false;
            }
            m_enemyEmotes?.HandlePopupInput();
            return true;
        }

        private bool HandleEmotes()
        {
            if (EmoteHandler.Get()?.AreEmotesActive() ?? false)
            {
                m_emotes?.HandlePopupInput();
                return true;
            }
            else if (HandleEnemyEmoteKeys())
            {
                return true;
            }
            else if (KeyBinding.SPACE.IsPressed())
            {
                if (m_cardBeingRead == null)
                {
                    return false;
                }

                if (GameMgr.Get().IsSpectator())
                {
                    return false;
                }

                var entity = m_cardBeingRead.GetCard().GetEntity();

                if (!entity.IsHero() || entity.GetZone() != TAG_ZONE.PLAY)
                {
                    return false;
                }

                if (entity.IsControlledByFriendlySidePlayer())
                {
                    EmoteHandler.Get()?.ShowEmotes();
                    return true;
                }
                else
                {
                    // The game has the Squelch button only where it lets you mute the opponent: not against the
                    // computer (practice, adventures), nor where the mode turns it off (GameEntity's
                    // CAN_SQUELCH_OPPONENT). Its right click then does nothing; this says so.
                    var mute = EnemyEmoteHandler.Get();
                    if (mute == null)
                    {
                        ModLog.Detail("no Squelch in this game");
                        Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_NO_SQUELCH", "You can't squelch this opponent."));
                    }
                    else
                    {
                        mute.ShowEmotes();
                    }
                    return true;
                }
            }

            return false;
        }
        #endregion

        #region Battlegrounds-only

        internal virtual void OnBattlegroundsCombatPhasePopupShown()
        {
            // No-op
        }

        internal virtual void OnBattlegroundsShopPhasePopupShown()
        {
            // No-op
        }

        internal virtual void OnOpponentHeroChanged()
        {
            // No-op
        }

        internal virtual void OnAnyHeroGainedAtk()
        {
            // No-op
        }

        internal virtual void OnPlayerAvailableResourcesChanged(int before, int after)
        {
            // No-op
        }

        internal virtual void OnTurnEnded()
        {
            // No-op
        }

        internal virtual void OnFirstTaskListStart()
        {
            // No-op
        }

        internal virtual void OnMainStepEnd()
        {
            // No-op
        }

        internal virtual void OnEnterMultiplayerWaitingArea(List<Card> startingCards, string mulliganBannerText, string mulliganBannerSubtitleText, NormalButton confirmButton)
        {
            // No-op
        }

        internal virtual void OnMainActionStep()
        {
            // No-op
        }

        protected virtual void OnCardHovered(Card card)
        {
            // No-op
        }

        #endregion
    }
}
