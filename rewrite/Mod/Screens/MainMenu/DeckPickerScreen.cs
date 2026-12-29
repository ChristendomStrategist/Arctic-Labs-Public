using System.Collections.Generic;
using Hearthstone.Progression;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The deck picker (DeckPickerTrayDisplay) for ranked, casual and friendly games, and for choosing the class of a
    // new deck. In practice and adventures AdventureScreen reads it. Driven by the menu-deck-* hooks (MenuHooks.cs).
    internal partial class DeckPickerScreen : IUiScreen
    {
        private static readonly DeckPickerScreen s_instance = new DeckPickerScreen();

        internal static DeckPickerScreen Get() => s_instance;

        private enum State
        {
            LOADING,
            NEW_DECK_MENU,
            NEW_DECK_SWITCHING_FORMAT,
            NEW_DECK_CLASSES,
            NEW_DECK_CLASS_CHOSEN,
            FRIENDLY_MENU,
            FRIENDLY_DECKS,
            RANKED_MENU,
            RANKED_DECKS,
            RANKED_RANK,
            RANKED_PRIZES,
        }

        private DeckPickerTrayDisplay m_tray;
        private State m_state;
        private UiMenu m_menu;
        private HorizontalMenu<DeckBoxItem> m_decks;
        private HorizontalMenu<HeroPickerItem> m_classes;
        private UiTextLines m_rank;

        // The player has chosen a deck. The game also chooses one by itself as the picker opens, and that mustn't start
        // a game.
        private bool m_deckChosen;

        internal void Attach(DeckPickerTrayDisplay tray)
        {
            if (m_tray != tray)
            {
                GameUi.StartFresh(this);
                m_tray = tray;
            }
        }

        private SwitchFormatButton FormatButton => m_tray.Field<SwitchFormatButton>("m_switchFormatButton");

        private string ModeName => MenuData.DeckPickerHeader(m_tray);

        private bool ChoosingClass => (bool)(Reflect.Call(m_tray, "IsChoosingHero") ?? false);

        // A dungeon run's hero (Kobolds and Catacombs, the Witchwood, Rastakhan's Rumble: the game's
        // IsChoosingHeroForDungeonCrawlAdventure): there's no format to choose, and Back goes back to the run, as the
        // picker's own Back button does
        private static bool ForDungeonRun => SceneMgr.Get().GetMode() == SceneMgr.Mode.ADVENTURE;

        private void LeaveClasses()
        {
            if (ForDungeonRun)
            {
                m_tray.m_backButton.TriggerRelease();
            }
            else if (SceneMgr.Get()?.GetMode() == SceneMgr.Mode.COLLECTIONMANAGER)
            {
                if (GameUi.IsOn(m_tray.m_backButton))
                {
                    m_tray.m_backButton.TriggerRelease();
                    CollectionScreen.Get().ReturnFromClassPicker();
                }
                else Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
            }
            else
            {
                GameUi.GoBackToHub();
            }
        }

        // DeckPickerTrayDisplay.SetupDeckPages has made the decks
        internal void OnSetupDeckPages()
        {
            switch (SceneMgr.Get().GetMode())
            {
                case SceneMgr.Mode.ADVENTURE:
                    AdventureScreen.Get().OnDecksReady(m_tray);
                    break;
                case SceneMgr.Mode.FRIENDLY:
                    OnFriendlyDecksReady();
                    break;
                case SceneMgr.Mode.TOURNAMENT:
                    OnRankedDecksReady();
                    break;
            }
        }

        // The game has chosen a deck: if that's the player's choice, play
        internal void OnSelectedDeck()
        {
            switch (SceneMgr.Get().GetMode())
            {
                case SceneMgr.Mode.ADVENTURE:
                    AdventureScreen.Get().OnSelectedDeck();
                    break;
                case SceneMgr.Mode.FRIENDLY:
                case SceneMgr.Mode.TOURNAMENT:
                    if (m_deckChosen && Ui.IsAccessibilityEnabled())
                    {
                        m_deckChosen = false;
                        m_tray.PlayButton().TriggerRelease();
                    }
                    break;
            }
        }

        // After cancelling, the game waits for Battle.net to confirm, and until it does (GameMgr.IsFindingGame) its
        // Back button does nothing: say why, or the game seems frozen
        private void GoBack()
        {
            if (GameUi.FindingGame())
            {
                ModLog.Info($"deck picker: Back while the game is still finding a game (state {GameMgr.Get().Field<object>("m_findGameState")})");
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_PLAY_STILL_CANCELLING", "Still cancelling the search for a game. Try again in a moment."));
                return;
            }
            m_tray.m_backButton.TriggerRelease();
        }

        // ---- A new deck: its format, then its class

        internal void OnOpened()
        {
            if (!ChoosingClass)
            {
                return;
            }
            Ui.SetScreen(this);
            if (ForDungeonRun || FormatButton.IsCovered())
            {
                // A dungeon run's heroes have no format, and before Wild is unlocked there's only Standard
                ReadClasses(afterFormat: false);
                return;
            }
            m_menu = new UiMenu(this, "", LeaveClasses);
            m_menu.AddOption(ModeName, () => ReadClasses(afterFormat: true));
            m_menu.AddOption(Words.Get(WordKey.GLOBAL_SWITCH_FORMAT), () =>
            {
                m_state = State.NEW_DECK_SWITCHING_FORMAT;
                FormatButton.TriggerRelease();
            });
            Read(m_menu, State.NEW_DECK_MENU);
        }

        private void ReadClasses(bool afterFormat)
        {
            m_classes = afterFormat
                ? new HorizontalMenu<HeroPickerItem>(this, "", () => Read(m_menu, State.NEW_DECK_MENU))
                : new HorizontalMenu<HeroPickerItem>(this, ModeName, LeaveClasses);
            foreach (var button in m_tray.Field<List<HeroPickerButton>>("m_heroButtons"))
            {
                if (!button.IsLocked())
                {
                    m_classes.AddOption(new HeroPickerItem(this, button, true), () => button.TriggerRelease());
                }
            }
            m_classes.StartReading();
            m_state = State.NEW_DECK_CLASSES;
        }

        internal void OnChosenHero()
        {
            if (ChoosingClass)
            {
                m_state = State.NEW_DECK_CLASS_CHOSEN;
                Ui.Output(this, Sayings.PRESS_ENTER_TO_START);
            }
        }

        // ---- A friendly challenge

        private void OnFriendlyDecksReady()
        {
            Ui.SetScreen(this);
            Ui.Output(this, ModeName);
            m_menu = new UiMenu(this, "", GoBack);
            m_menu.AddOption(Words.Get(WordKey.SCREEN_CHOOSE_DECK_TITLE), () => ReadDecks(State.FRIENDLY_DECKS, State.FRIENDLY_MENU));
            if ((bool)(Reflect.Call(m_tray, "IsDeckSharingActive") ?? false))
            {
                m_menu.AddOption(DeckSharingLabel, () => m_tray.m_DeckShareRequestButton.TriggerRelease());
            }
            m_menu.AddOption(GameStrings.Get("GLOBAL_BACK"), GoBack);
            Read(m_menu, State.FRIENDLY_MENU);
        }

        // DeckPickerTrayDisplay.UpdateDeckShareRequestButton
        private string DeckSharingLabel()
        {
            if (!FriendChallengeMgr.Get().HasOpponentSharedDecks())
            {
                return GameStrings.Get("GLUE_DECK_SHARE_BUTTON_BORROW_DECKS");
            }
            return GameStrings.Get(m_tray.Field<bool>("m_usingSharedDecks") ? "GLUE_DECK_SHARE_BUTTON_SHOW_MY_DECKS" : "GLUE_DECK_SHARE_BUTTON_SHOW_OPPONENT_DECKS");
        }

        // ---- Ranked and casual

        private void OnRankedDecksReady()
        {
            m_deckChosen = false;
            Ui.SetScreen(this);
            if (!GameUtils.HasCompletedApprentice() && RewardTrackManager.Get().HasAnyUnclaimedApprenticeRewards())
            {
                Ui.Output(this, Words.Get(WordKey.APPRENTICE_REWARD_REMINDER));
            }
            Ui.Output(this, ModeName);
            m_menu = new UiMenu(this, "", GoBack);
            m_menu.AddOption(Words.Get(WordKey.SCREEN_CHOOSE_DECK_TITLE), () => ReadDecks(State.RANKED_DECKS, State.RANKED_MENU));
            if (Options.GetInRankedPlayMode())
            {
                m_menu.AddOption(Words.Get(WordKey.SCREEN_HEARTHSTONE_RANKED_READ_RANK), ReadRank);
                m_menu.AddOption(GameStrings.Get("GLOBAL_PROGRESSION_RANKED_REWARDS_TOOLTIP_TITLE"), ReadChests);
            }
            if (Options.GetFormatType() == PegasusShared.FormatType.FT_STANDARD)
            {
                m_menu.AddOption(GameStrings.Get("GLUE_BACON_INFO_POPUP_PLAY_TUTORIAL"), GameUtils.ReplayTraditionalTutorial);
            }
            m_menu.AddOption(GameStrings.Get("GLOBAL_BACK"), GoBack);
            Read(m_menu, State.RANKED_MENU);
        }

        private void ReadRank()
        {
            var medal = RankMgr.Get().GetLocalPlayerMedalInfo().GetCurrentMedal(Options.GetFormatType());
            var lines = new List<string> { RankWords.GetRankText(medal) };
            CardWords.AddLineIfExists(RankWords.GetRankStarsText(medal), lines);
            CardWords.AddLineIfExists(RankWords.GetStarBonusText(medal), lines);
            m_rank = new UiTextLines(this, lines);
            m_rank.ReadAllLines();
            m_state = State.RANKED_RANK;
        }

        // ---- Reading

        private void Read(UiMenu menu, State state)
        {
            menu.StartReading();
            m_state = state;
        }

        private void ReadDecks(State state, State goBackTo)
        {
            m_deckChosen = false;
            m_state = state;
            m_decks = DeckMenu.Of(m_tray, this, deck =>
            {
                m_deckChosen = true;
                deck.TriggerRelease();
            }, () => Read(m_menu, goBackTo));
            m_decks.StartReading();
        }

        public void HandleInput()
        {
            switch (m_state)
            {
                case State.NEW_DECK_MENU:
                case State.FRIENDLY_MENU:
                case State.RANKED_MENU:
                    m_menu.HandlePopupInput();
                    break;
                case State.NEW_DECK_CLASSES:
                    m_classes.HandlePopupInput();
                    break;
                case State.NEW_DECK_CLASS_CHOSEN:
                    if (KeyBinding.CONFIRM.IsPressed())
                    {
                        m_tray.PlayButton().TriggerRelease();
                    }
                    else if (KeyBinding.BACK.IsPressed())
                    {
                        LeaveClasses();
                    }
                    break;
                case State.FRIENDLY_DECKS:
                case State.RANKED_DECKS:
                    if (KeyBinding.HUB_MY_COLLECTION.IsPressed())
                    {
                        m_tray.m_collectionButton.TriggerRelease();
                    }
                    else
                    {
                        m_decks.HandlePopupInput();
                    }
                    break;
                case State.RANKED_PRIZES:
                    m_prizes.HandlePopupInput();
                    break;
                case State.RANKED_RANK:
                    if (KeyBinding.BACK.IsPressed())
                    {
                        Read(m_menu, State.RANKED_MENU);
                    }
                    else
                    {
                        m_rank.HandlePopupInput();
                    }
                    break;
            }
        }

        public string GetHelp()
        {
            switch (m_state)
            {
                case State.NEW_DECK_MENU:
                case State.FRIENDLY_MENU:
                case State.RANKED_MENU:
                    return m_menu.GetHelp();
                case State.NEW_DECK_CLASSES:
                    return m_classes.GetHelp();
                case State.NEW_DECK_CLASS_CHOSEN:
                    return Words.Format(WordKey.SCREEN_CHOOSE_ADVENTURER_SCREEN_HERO_CHOSEN_HELP, KeyBinding.CONFIRM, KeyBinding.BACK);
                case State.FRIENDLY_DECKS:
                case State.RANKED_DECKS:
                    return m_decks.GetHelp();
                case State.RANKED_PRIZES:
                    return m_prizes.GetHelp(true);
                case State.RANKED_RANK:
                    return Sayings.PRESS_BACK_TO_GO_BACK;
                default:
                    return "";
            }
        }

        // A cancelled search and an ordinary popup return to the same deck.
        // A successful match also closes its popup, but is leaving the picker.
        public void OnGainedFocus()
        {
            if (m_state == State.RANKED_DECKS || m_state == State.RANKED_MENU || m_state == State.RANKED_PRIZES || m_state == State.RANKED_RANK)
            {
                var status = GameMgr.Get()?.Field<FindGameState>("m_findGameState");
                if (GameUi.Leaving(SceneMgr.Mode.TOURNAMENT) || status == FindGameState.SERVER_GAME_CONNECTING || status == FindGameState.SERVER_GAME_STARTED) return;
            }
            switch (m_state)
            {
                case State.RANKED_DECKS:
                    m_deckChosen = false;
                    m_decks.StartReading();
                    break;
                case State.RANKED_MENU:
                    m_menu.ReadCurrentOption();
                    break;
                case State.RANKED_PRIZES:
                    m_prizes.StartReading();
                    break;
                case State.RANKED_RANK:
                    m_rank.ReadAllLines();
                    break;
                case State.NEW_DECK_SWITCHING_FORMAT:
                    m_state = State.NEW_DECK_MENU;
                    break;
                case State.NEW_DECK_MENU:
                case State.FRIENDLY_MENU:
                    m_menu.StartReading();
                    break;
                case State.FRIENDLY_DECKS:
                    m_decks.StartReading();
                    break;
                case State.NEW_DECK_CLASSES:
                    if (CollectionScreen.Get().IsCreatingDeckFromClipboard())
                    {
                        Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                    }
                    else
                    {
                        m_classes.StartReading();
                    }
                    break;
            }
        }
    }
}
