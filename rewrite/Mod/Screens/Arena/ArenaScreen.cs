using System;
using Assets;
using Hearthstone.DataModels;
using Hearthstone.UI;
using HearthstoneAccess.Core;
using PegasusShared;
using UnityEngine;

namespace HearthstoneAccess
{
    // The Arena's main menu: start a run or go on with yours, your deck, wins and losses, rating, the rewards of a
    // finished run, retiring, and switching between the normal and the Underground Arena. What it offers comes from the
    // game's record of the run (DraftManager), and each choice gives the page the event its own button sends.
    internal partial class ArenaScreen : IUiScreen
    {
        private static readonly ArenaScreen s_instance = new ArenaScreen();

        internal static ArenaScreen Get() => s_instance;

        private ArenaLandingPageManager m_page;
        private UiMenu m_menu; // null while a finished run's rewards are on their way
        private UiList<DeckCardItem> m_deck; // your deck while it's being read, or null

        // What the menu was last read for, and when something in it was pressed
        private ArenaSessionState m_state;
        private bool m_underground;
        private float m_pressedAt = -100f;

        internal ArenaScreen Attach(ArenaLandingPageManager page)
        {
            if (page != m_page)
            {
                GameUi.StartFresh(this);
                m_page = page;
            }
            return this;
        }

        public void OnGainedFocus()
        {
            if (m_results != null) m_results.StartReading();
            else if (m_deck != null)
            {
                m_deck.StartReading();
            }
            else
            {
                ReadMenu();
            }
        }

        // Every frame: the menu is read again once the run has moved on (it ended, its rewards arrived or were taken)
        // or the other Arena is shown
        internal void Watch()
        {
            if (m_deck != null || !Ui.IsCurrentlyFocused(this))
            {
                return;
            }
            var draft = DraftManager.Get();
            var state = draft.GetArenaState();
            bool hasItsOwnMenu = state == ArenaSessionState.NO_RUN || state == ArenaSessionState.MIDRUN || state == ArenaSessionState.REWARDS;
            if (draft.IsUnderground() != m_underground
                || (state != m_state && (hasItsOwnMenu || m_state == ArenaSessionState.INVALID))
                || (m_menu == null && ChestIsUp()))
            {
                ReadMenu();
            }
        }

        private void ReadMenu()
        {
            var draft = DraftManager.Get();
            m_state = draft.GetArenaState();
            m_underground = draft.IsUnderground();
            m_pressedAt = -100f;
            m_results = null;
            m_menu = null;
            ModLog.Detail($"arena menu: {m_state}, underground {m_underground}");
            switch (m_state)
            {
                case ArenaSessionState.REWARDS:
                    if (!ChestIsUp())
                    {
                        Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT); // Watch reads the menu when there's something to do
                        return;
                    }
                    m_menu = new UiMenu(this, Finish(draft), GoBack);
                    m_menu.AddOption(Words.Format(WordKey.ARENA_CLAIM_REWARDS, draft.GetRewards().Count), () => PressOnce(ClaimRewards));
                    break;
                case ArenaSessionState.NO_RUN:
                case ArenaSessionState.INVALID:
                    m_menu = new UiMenu(this, Words.Get(WordKey.ARENA_MENU_WELCOME), GoBack);
                    m_menu.AddOption(StartText(), () => PressOnce(() => m_page.HandleArenaLandingPageEvent("SPEND_TICKET")));
                    AddLine(() => Words.Format(WordKey.ARENA_TICKETS_COUNT, draft.GetNumTicketsOwned()));
                    AddLine(RatingText);
                    AddSwitchOption();
                    AddSeason(draft);
                    break;
                default:
                    m_menu = new UiMenu(this, Words.Get(WordKey.ARENA_MENU_WELCOME_BACK), GoBack);
                    AddRunOptions();
                    break;
            }
            AddResults(draft);
            m_menu.AddOption(Words.Get(WordKey.SCREEN_GO_BACK), GoBack);
            m_menu.StartReading();
        }

        private void AddRunOptions()
        {
            var draft = DraftManager.Get();
            // The game has Play off while the deck has a card that's been banned since
            if (m_state == ArenaSessionState.DRAFTING || DraftDisplay.Get()?.IsDeckValid() == true)
            {
                m_menu.AddOption(PlayText(), () => PressOnce(Play));
            }
            m_menu.AddOption(Words.Get(WordKey.ARENA_VIEW_DECK), () => m_deck = ArenaDeckList.Read(this));
            if (draft.GetDraftDeck() != null)
            {
                AddLine(ArenaDeckList.Description);
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_DECK_READ_CURVE", "Mana curve and hero power"),
                    () => DeckReadings.ReadCurve(this, draft.GetDraftDeck()));
            }
            if (draft.HasActiveRun && draft.CanShowWinsLosses)
            {
                AddLine(() => Words.Format(WordKey.ARENA_WINS_LOSSES, draft.GetWins(), draft.GetLosses()));
            }
            AddLine(RatingText);
            m_menu.AddOption(Words.Get(WordKey.ARENA_RETIRE_BUTTON), () => PressOnce(Retire));
            if (HasUnderground())
            {
                AddSwitchOption();
            }
        }

        // Something to read that Enter says again
        private void AddLine(UiMenu.GetTextDelegate text) => m_menu.AddOption(text, () => Ui.Output(this, text()));

        private static bool HasUnderground() => GameModeUtils.HasUnlockedMode(Global.UnlockableGameMode.UNDERGROUND_ARENA);

        // The other Arena; while the Underground one is locked, how many wins it still takes, which the game writes on
        // that button
        private void AddSwitchOption()
        {
            if (HasUnderground())
            {
                m_menu.AddOption(Words.Get(m_underground ? WordKey.ARENA_SWITCH_TO_NORMAL_MODE : WordKey.ARENA_SWITCH_TO_UNDERGROUND_MODE),
                    () => m_page.ToggleUndergroundState());
            }
            else if (UndergroundProgressText() != null)
            {
                AddLine(UndergroundProgressText);
            }
        }

        // Starting a run, with what it costs as the game's button shows it (the game takes 1 ticket, or 2 for
        // Underground)
        private string StartText()
        {
            var model = m_page.Field<ArenaLandingPageModeDataModel>(m_underground ? "m_arenaUndergroundLandingPageDataModel" : "m_arenaNormalLandingPageDataModel");
            int cost = model != null && model.ticketCost > 0 ? model.ticketCost : m_underground ? 2 : 1;
            return SpokenText.CombineSentences(Words.Get(m_underground ? WordKey.ARENA_START_UNDERGROUND_RUN : WordKey.ARENA_START_NORMAL_RUN),
                GameStrings.Format("GLUE_ARENA_TICKET_COUNT", cost) + Words.GetPeriod());
        }

        // As the game labels its play button (DraftDisplay.DeterminePlayButtonText)
        private string PlayText()
        {
            switch (m_state)
            {
                case ArenaSessionState.DRAFTING:
                    return GameStrings.Get("GLUE_MASS_PACK_OPEN_CONTINUE");
                case ArenaSessionState.REDRAFTING:
                case ArenaSessionState.MIDRUN_REDRAFT_PENDING:
                    return GameStrings.Get("GLUE_ARENA_DRAFT_REDRAFT_HEADER");
                case ArenaSessionState.EDITING_DECK:
                    return GameStrings.Get("GLUE_EDIT_DECK");
                default:
                    return GameStrings.Get("GLOBAL_PLAY");
            }
        }

        private string RatingText()
        {
            var model = m_page.Field<ArenaLandingPageDataModel>("m_arenaLandingPageDataModel");
            return Words.Format(WordKey.ARENA_RATING, m_underground ? model.undergroundRating : model.rating);
        }

        // The wins towards unlocking the Underground Arena and the number needed (ArenaModeToggleButton.
        // UpdateGameProgressCount), or null until the game knows both. The game writes "3/10 Wins"; the mod leaves
        // slashes out of what it says, so it's said as other progress is ("3 out of 10").
        private static string UndergroundProgressText()
        {
            var saves = GameSaveDataManager.Get();
            int needed = DraftManager.Get().WinsNeededToUnlockUnderground();
            if (needed <= 0 || !saves.IsDataReady(GameSaveKeyId.PLAYER_FLAGS))
            {
                return null;
            }
            saves.GetSubkeyValue(GameSaveKeyId.PLAYER_FLAGS, GameSaveKeySubkeyId.PLAYER_FLAGS_WINS_TOWARDS_UNLOCKING_UNDERGROUND_ARENA, out long wins);
            return Text.Get("ACCESSIBILITY_REWRITE_ARENA_UNDERGROUND_LOCKED", "{0}: {1} out of {2} wins to unlock.", GameStrings.Get("GLUE_UNDERGROUNDARENA"), wins, needed);
        }

        // ---- What the choices do

        private void GoBack() => GameUi.PressOnce(this, () => m_page.HandleArenaLandingPageEvent("EXIT_ARENA"));

        // Starting, playing, retiring and claiming take the game a moment, and the menu stays until then: a second
        // Enter in that time must not do it twice
        private void PressOnce(Action press)
        {
            if (Time.realtimeSinceStartup - m_pressedAt < 3f || GameUtils.IsAnyTransitionActive())
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            m_pressedAt = Time.realtimeSinceStartup;
            GameUi.PressOnce(this, press);
        }

        private void Play()
        {
            var display = DraftDisplay.Get();
            if (display == null || display.IsRewardsFlowPending)
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            switch (DraftManager.Get().GetArenaState())
            {
                case ArenaSessionState.MIDRUN:
                    m_page.HandleArenaLandingPageEvent("CODE_FIND_GAME");
                    break;
                case ArenaSessionState.MIDRUN_REDRAFT_PENDING:
                    display.TriggerRedraft(); // what the draft page's own button does in this state
                    break;
                case ArenaSessionState.EDITING_DECK:
                    GoToDraft("EDITING");
                    break;
                default:
                    GoToDraft("DRAFTING");
                    break;
            }
        }

        private void GoToDraft(string part)
        {
            GameUi.Send(m_page.GetWidget(), "MOVETO_DRAFTING");
            GameUi.Send(m_page.GetWidget(), part);
        }

        // The game asks first
        private void Retire() => DraftDisplay.Get().HandleArenaDraftScreenEvent("RETIRE_PRESSED");

        // Whether the chest with a finished run's rewards is there to be opened: the game puts it up once it has them,
        // and keeps it a little after its boxes were taken
        private static bool ChestIsUp()
        {
            var boxes = DraftDisplay.Get()?.Field<RewardBoxesDisplay>("m_rewardBoxesDisplay");
            return boxes != null && DraftManager.Get().GetRewards().Count > 0 && !RewardBoxesPopup.Get().HasOpened(boxes);
        }

        // Opens the chest, as pressing it does: the reward boxes come out of it (RewardBoxesPopup)
        private void ClaimRewards()
        {
            if (!ChestIsUp())
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            var chest = DraftDisplay.Get().Field<Widget>("m_rewardsWidget");
            GameUi.SendDown(chest, "REWARDCHEST_CLAIMED");
            GameUi.SendDown(chest, "OPEN");
            GameUi.SendDown(chest, "HIDE_GLOW");
            DraftDisplay.Get().HandleArenaDraftScreenEvent("REWARDCHEST_CLAIMED");
        }

        // ---- Keys

        public void HandleInput()
        {
            if (m_results != null) m_results.HandlePopupInput();
            else if (m_deck == null)
            {
                m_menu?.HandlePopupInput();
            }
            else if (KeyBinding.BACK.IsPressed())
            {
                m_deck = null;
                ReadMenu();
            }
            else
            {
                m_deck.HandlePopupInput();
            }
        }

        public string GetHelp()
        {
            if (m_results != null) return m_results.GetHelp(true);
            if (m_deck != null)
            {
                return m_deck.GetHelp(true);
            }
            return m_menu?.GetHelp() ?? CommonWords.GLOBAL_PLEASE_WAIT;
        }
    }
}
