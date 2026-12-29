using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The older adventures' Class Challenges (AdventureClassChallenge): the ones you've unlocked, each with its name,
    // its title and whether it's completed. Enter says what it's about and starts it. AdventureScreen opens it once the
    // game's screen is there.
    internal class ClassChallengeScreen : IUiScreen
    {
        private static readonly ClassChallengeScreen s_instance = new ClassChallengeScreen();

        internal static ClassChallengeScreen Get() => s_instance;

        private AdventureClassChallenge m_target;
        private HorizontalMenu<UiTextLines> m_menu;

        internal void Open(AdventureClassChallenge target)
        {
            m_target = target;
            if (m_target == null)
            {
                ModLog.Error("class challenges: the game's screen isn't there");
                return;
            }
            var config = AdventureConfig.Get();
            int adventure = (int)config.GetSelectedAdventure();
            int last = (int)config.GetLastSelectedMission();
            var menu = new HorizontalMenu<UiTextLines>(this, GameUtils.GetAdventureDataRecord(adventure, (int)config.GetSelectedMode())?.Name ?? "", m_target.m_BackButton.TriggerRelease);
            int selected = 0;
            // As AdventureClassChallenge.InitAdventureChallenges and CreateChallengeButtons list them
            var challenges = GameDbf.Scenario.GetRecords().Where(record => record.AdventureId == adventure && record.ModeId == (int)AdventureModeDbId.CLASS_CHALLENGE
                && AdventureProgressMgr.Get().CanPlayScenario(record.ID)).OrderBy(record => record.SortOrder);
            foreach (var challenge in challenges)
            {
                string title = challenge.Name;
                string name = challenge.ShortName;
                string line = string.IsNullOrEmpty(name) || name == title ? title : name + ": " + title;
                bool completed = AdventureProgressMgr.Get().HasDefeatedScenario(challenge.ID);
                if (completed)
                {
                    line += ", " + Words.Get(WordKey.SCREEN_ADVENTURE_SCREEN_MISSION_COMPLETED);
                }
                if (challenge.ID == last)
                {
                    selected = menu.GetNumItems();
                }
                var details = AdventureDetails.Mission(this, line, challenge, true, !completed);
                menu.AddOption(new UiTextLines(this, details), () => Play(challenge));
            }
            menu.SetIndex(selected);
            m_menu = menu;
            Ui.ReadScreen(this);
        }

        private void Play(ScenarioDbfRecord challenge)
        {
            if (!GameUi.IsOn(m_target.m_PlayButton))
            {
                // It's starting already
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            // What pressing the challenge's button does (AdventureClassChallenge.SetSelectedButton)
            AdventureConfig.Get().SetMission((ScenarioDbId)challenge.ID);
            Reflect.Call(m_target, "SetScenario", challenge.ID);
            Ui.Output(this, AdventureProgressMgr.Get().HasDefeatedScenario(challenge.ID) ? challenge.CompletedDescription : challenge.Description);
            m_target.m_PlayButton.TriggerRelease();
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
