using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The Witchwood's Final Challenge (AdventureBonusChallengeDisplay): one mission, with its name and whether it's
    // completed. Enter says what it's about and starts it, as the class challenges do. AdventureScreen opens it once
    // the game's screen is there.
    internal class BonusChallengeScreen : IUiScreen
    {
        private static readonly BonusChallengeScreen s_instance = new BonusChallengeScreen();

        internal static BonusChallengeScreen Get() => s_instance;

        private AdventureBonusChallengeDisplay m_target;
        private HorizontalMenu<UiTextLines> m_menu;

        internal void Open(AdventureBonusChallengeDisplay target)
        {
            m_target = target;
            if (m_target == null)
            {
                ModLog.Error("final challenge: the game's screen isn't there");
                return;
            }
            var config = AdventureConfig.Get();
            var menu = new HorizontalMenu<UiTextLines>(this, GameUtils.GetAdventureDataRecord((int)config.GetSelectedAdventure(), (int)config.GetSelectedMode())?.Name ?? "", GoBack);
            // The mission the game's screen has chosen (AdventureBonusChallengeDisplay.Awake): its header and footer
            var mission = GameDbf.Scenario.GetRecord((int)config.GetMission());
            if (mission != null)
            {
                string line = mission.Name;
                bool completed = AdventureProgressMgr.Get().HasDefeatedScenario(mission.ID);
                if (completed)
                {
                    line += ", " + Words.Get(WordKey.SCREEN_ADVENTURE_SCREEN_MISSION_COMPLETED);
                }
                var details = AdventureDetails.Mission(this, line, mission, true, !completed);
                menu.AddOption(new UiTextLines(this, details), () => Play(mission));
            }
            menu.AddOption(new UiTextLines(this, CommonWords.SCREEN_GO_BACK), GoBack);
            m_menu = menu;
            Ui.ReadScreen(this);
        }

        private void GoBack() => m_target.m_backButton.TriggerRelease();

        private void Play(ScenarioDbfRecord mission)
        {
            if (!GameUi.IsOn(m_target.m_playButton))
            {
                // Off while the game shows what the last game won
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            Ui.Output(this, mission.Description);
            m_target.m_playButton.TriggerRelease();
        }

        public void HandleInput()
        {
            if (m_target != null)
            {
                m_menu?.HandlePopupInput();
            }
        }

        public string GetHelp() => m_menu?.GetHelp() ?? "";

        public void OnGainedFocus() => m_menu?.StartReading();
    }
}
