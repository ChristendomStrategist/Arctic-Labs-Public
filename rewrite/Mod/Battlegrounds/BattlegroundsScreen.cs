using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone.Progression;
using HearthstoneAccess.Core;
using static Assets.Global;

namespace HearthstoneAccess
{
    // The Battlegrounds lobby: play, your party, solo or Duos, your stats, the mod's own option, the Journal, the
    // collection and the tutorial. Each choice goes to the game's own handler for that button, and what can be chosen
    // comes from the party (it's made again when you join or leave one, or lead it).
    internal partial class BattlegroundsScreen : IUiScreen
    {
        private enum State { Loading, Menu, Stats, Options, Rules }

        private static readonly BattlegroundsScreen s_instance = new BattlegroundsScreen();

        private BaconScene m_target;
        private State m_state = State.Loading;
        private UiMenu m_menu;
        private List<string> m_menuOptions; // the menu's items, to keep the place when it's made again
        private bool m_madeInParty, m_madeAsLeader;
        private UiMenu m_options;
        private LobbyStats m_stats;
        private UiList<UiTextLines> m_rules;
        private bool m_duos;

        internal static BattlegroundsScreen Get() => s_instance;

        internal BattlegroundsScreen Attach(BaconScene target)
        {
            if (target != m_target)
            {
                GameUi.StartFresh(this);
                PartyNews.Reset();
                m_target = target;
                m_state = State.Loading;
            }
            return this;
        }

        private BaconDisplay Lobby => m_target.Field<AbsSceneDisplay>("m_sceneDisplay") as BaconDisplay;

        private static PartyManager Party => PartyManager.Get();
        private static bool InParty => Party.IsInBattlegroundsParty();
        private static bool IsLeader => Party.IsPartyLeader();

        internal void ReadScreen()
        {
            Ui.SetScreen(this);
            MakeMenu();
            ReadMenu();
        }

        // Solo or Duos was chosen, here or by the party's leader
        internal void OnGameModeChanged()
        {
            if (m_target != null && SceneMgr.Get()?.GetScene() == m_target)
            {
                bool duos = PartyTeams.InDuos;
                if (duos == m_duos || m_menu == null) return;
                KeepPlace();
                Ui.Output(null, RatingMode(duos));
                if (m_state == State.Rules) OpenRules();
                if (m_state == State.Stats) m_stats = new LobbyStats(this);
            }
        }

        private void MakeMenu()
        {
            m_duos = PartyTeams.InDuos;
            m_madeInParty = InParty;
            m_madeAsLeader = IsLeader;
            m_menu = new UiMenu(this, SpokenText.CombineSentences(Words.Get(WordKey.GLOBAL_BATTLEGROUNDS), RatingMode(m_duos)), () => GameUi.PressOnce(this, () => Lobby?.BackButtonRelease(null)));
            m_menuOptions = new List<string>();

            m_menuOptions.Add("play");
            m_menu.AddOption(PlayWords, Play);
            if (m_madeInParty)
            {
                Add(Words.Get(WordKey.SCREEN_BATTLEGROUNDS_SEE_PARTY), () => PartyPopup.Get().Attach(BaconParty.Get()).ReadParty());
            }
            if (!m_madeInParty || m_madeAsLeader)
            {
                m_menuOptions.Add("mode");
                m_menu.AddOption(Words.Get(m_duos ? WordKey.SCREEN_BATTLEGROUNDS_SWITCH_TO_SOLO : WordKey.SCREEN_BATTLEGROUNDS_SWITCH_TO_DUOS), () =>
                {
                    if (!InParty || IsLeader) Lobby?.ToggleDuosRelease(null);
                });
            }
            Add(Words.Get(WordKey.SCREEN_BATTLEGROUNDS_READ_STATS), ReadStats);
            Add(GameStrings.Get("GLOBAL_OPTIONS"), OpenOptions);
            if (!m_madeInParty)
            {
                Add(Words.Get(WordKey.GLOBAL_JOURNAL), OpenJournal);
            }
            Add(CommonWords.HUB_MY_COLLECTION_OPTION, () => GameUi.PressOnce(this, () => Reflect.Call(Lobby, "OpenBattlegroundsCollection")));
            Add(Words.Get(WordKey.GLOBAL_SHOP), OpenShop);
            m_menuOptions.Add("rules");
            m_menu.AddOption(RuleTitle, OpenRules);
            if (m_duos)
            {
                Add(GameStrings.Get("GLUE_BACON_INFO_POPUP_RESET_DUOS_TUTORIAL"), () =>
                {
                    if (!PartyTeams.InDuos) return;
                    BaconDisplay.ClearDuosTutorialFlags();
                    Ui.Output(this, GameStrings.Get("GLUE_BACON_INFO_POPUP_RESET_DUOS_TUTORIAL_CONFIRMATION"));
                });
            }
            else if (!InParty)
            {
                Add(GameStrings.Get("GLUE_BACON_INFO_POPUP_PLAY_TUTORIAL"), () =>
                {
                    if (!PartyTeams.InDuos && !InParty) Lobby?.PlayBaconTutorial();
                });
            }
        }

        private void Add(string option, Action onClick)
        {
            m_menuOptions.Add(option);
            m_menu.AddOption(option, onClick);
        }

        private void ReadMenu()
        {
            m_state = State.Menu;
            m_menu.StartReading();
        }

        // Someone joined or left, or the leader changed: the same menu with the choices there are now, at the same
        // place
        private void FollowParty()
        {
            if (m_madeInParty == InParty && m_madeAsLeader == IsLeader)
            {
                return;
            }
            KeepPlace();
        }

        private void KeepPlace()
        {
            var reading = m_menuOptions.ElementAtOrDefault(m_menu.GetIndex());
            MakeMenu();
            m_menu.SetIndex(Math.Max(0, m_menuOptions.IndexOf(reading)));
            m_menu.ContinueSilently();
        }

        // ---- Play (BaconDisplay.UpdatePlayButtonBasedOnPartyInfo)

        private static string PlayWords()
        {
            if (InParty && !IsLeader)
            {
                return GameStrings.Get("GLOBAL_PLAY_WAITING");
            }
            if (!InParty) return GameStrings.Get("GLOBAL_PLAY");
            int count = Party.GetCurrentPartySize();
            string play = Party.IsPartySizeValidForCurrentGameMode()
                ? SpokenText.CombineSentences(GameStrings.Get("GLOBAL_PLAY"), GameStrings.Get(count > Party.GetBattlegroundsMaxRankedPartySize() ? "GLUE_BACON_PRIVATE_GAME" : "GLUE_BACON_RANKED_GAME"))
                : GameStrings.Get("GLUE_BACON_INCOMPLETE_TEAM");
            int ready = Party.GetReadyPartyMemberCount();
            return ready < count ? SpokenText.CombineSentences(play, ReadyCount(ready, count)) : play;
        }

        private static string ReadyCount(int ready, int size) =>
            Text.Get("ACCESSIBILITY_REWRITE_BG_LOBBY_READY_COUNT", "{0} of {1} ready", ready, size);

        private void Play()
        {
            if (InParty)
            {
                int ready = Party.GetReadyPartyMemberCount(), size = Party.GetCurrentPartySize();
                if (IsLeader && ready < size)
                {
                    Ui.Output(this, ReadyCount(ready, size));
                    return;
                }
                if (!IsLeader || !Party.IsPartySizeValidForCurrentGameMode())
                {
                    Ui.Output(this, PlayWords());
                    return;
                }
            }
            GameUi.PressOnce(this, () => Lobby?.PlayButtonRelease(null));
        }

        // The lobby's own journal button (the main menu has another): the journal with Battlegrounds' rewards track
        private static void OpenJournal()
        {
            Live.All<JournalButton>().LastOrDefault(b => b.Field<RewardTrackType>("m_rewardTrackType") == RewardTrackType.BATTLEGROUNDS)?.ShowJournal();
        }

        internal static string RatingMode(bool duos) => duos
            ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_RATING_DUOS", "Duos")
            : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_RATING_SOLOS", "Solos");

        private void ReadStats()
        {
            m_stats = new LobbyStats(this);
            m_stats.Summary();
            m_state = State.Stats;
        }

        private void OpenOptions()
        {
            m_options = new UiMenu(this, "", ReadMenu);
            m_options.AddOption(Words.Format(WordKey.OPTIONS_MENU_CHECKBOX_LABEL, Words.Get(WordKey.SCREEN_BATTLEGROUNDS_OPTIONS_NARRATE_ATTACKS)),
                () => Ui.Output(this, Words.Get(BattlegroundsGame.ToggleNarrateAttacks() ? WordKey.OPTIONS_MENU_CHECKBOX_CHECKED : WordKey.OPTIONS_MENU_CHECKBOX_NOT_CHECKED)));
            m_state = State.Options;
            m_options.StartReading();
        }

        public void HandleInput()
        {
            switch (m_state)
            {
                case State.Rules:
                    m_rules.HandlePopupInput();
                    break;
                case State.Menu:
                    FollowParty();
                    m_menu.HandlePopupInput();
                    break;
                case State.Options:
                    m_options.HandlePopupInput();
                    break;
                case State.Stats:
                    if (KeyBinding.BACK.IsPressed())
                    {
                        ReadMenu();
                    }
                    else
                    {
                        m_stats.HandlePopupInput();
                    }
                    break;
            }
        }

        public string GetHelp()
        {
            switch (m_state)
            {
                case State.Rules: return m_rules.GetHelp(true);
                case State.Menu: return m_menu.GetHelp();
                case State.Options: return m_options.GetHelp();
                case State.Stats: return Sayings.PRESS_BACK_TO_GO_BACK;
                default: return "";
            }
        }

        public void OnGainedFocus()
        {
            switch (m_state)
            {
                case State.Menu:
                    FollowParty();
                    m_menu.StartReading();
                    break;
                case State.Options:
                    m_options.StartReading();
                    break;
                case State.Stats:
                    m_stats.ReadLine();
                    break;
                case State.Rules:
                    m_rules.GetItemBeingRead()?.ReadLine();
                    break;
            }
        }
    }
}
