using System.Collections;
using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The older adventures' boss list (AdventureMissionDisplay): every boss, wing by wing. Enter on one says its title
    // and description and goes on to choosing a deck, or straight into the fight; on one that can't be played yet it
    // says why. AdventureHooks drives it.
    internal class AdventureMissionScreen : IUiScreen
    {
        private static readonly AdventureMissionScreen s_instance = new AdventureMissionScreen();

        internal static AdventureMissionScreen Get() => s_instance;

        private enum State { OPENING, BOSSES, BOSS_CHOSEN, CHOOSING_DECK }

        private AdventureMissionDisplay m_target;
        private State m_state;
        private HorizontalMenu<UiTextLines> m_bosses;

        internal AdventureMissionScreen Attach(AdventureMissionDisplay target)
        {
            if (target != null && target != m_target)
            {
                GameUi.StartFresh(this);
            }
            m_target = target;
            return this;
        }

        // Before AdventureMissionDisplay.Awake: forget the boss chosen last time. The game would choose it again by
        // itself, and the list wouldn't be read.
        internal static void BeforeAwake() => AdventureConfig.Get().SetMission(ScenarioDbId.INVALID);

        // AdventureMissionDisplay.Awake has made the wings and their bosses
        internal void OnAwake()
        {
            var config = AdventureConfig.Get();
            var adventure = config == null ? null : GameUtils.GetAdventureDataRecord((int)config.GetSelectedAdventure(), (int)config.GetSelectedMode());
            string title = adventure?.Name ?? "";
            m_bosses = new HorizontalMenu<UiTextLines>(this, title, () => GameUi.PressOnce(this, m_target.m_BackButton.TriggerRelease));
            // The game's wings, from the last to the first
            var wings = m_target.Field<List<AdventureWing>>("m_BossWings") ?? new List<AdventureWing>();
            for (int i = wings.Count - 1; i >= 0; i--)
            {
                var wing = wings[i];
                if (wing != null && wing.Field<object>("m_BossCoins") is IList bosses)
                {
                    for (int index = 0; index < bosses.Count; index++)
                    {
                        var boss = bosses[index];
                        if (boss != null) AddBoss(wing, boss.Field<ScenarioDbId>("m_MissionId"), boss.Field<AdventureBossCoin>("m_Coin"), index == bosses.Count - 1);
                    }
                }
            }
            Ui.SetScreen(this);
            ReadBosses();
        }

        private void AddBoss(AdventureWing wing, ScenarioDbId mission, AdventureBossCoin coin, bool last)
        {
            var scenario = GameDbf.Scenario.GetRecord((int)mission);
            if (scenario == null)
            {
                return;
            }
            string name = wing.GetWingName() + ": " + scenario.Name.GetString();
            var progress = AdventureProgressMgr.Get();
            bool done = progress.HasDefeatedScenario((int)mission);
            if (done)
            {
                name += ", " + Words.Get(WordKey.SCREEN_ADVENTURE_SCREEN_MISSION_COMPLETED);
            }
            bool playable = progress.CanPlayScenario((int)mission);
            if (!playable) name += ", " + Words.Get(WordKey.SCREEN_ADVENTURE_SCREEN_MISSION_LOCKED);
            var lines = AdventureDetails.Mission(this, name, scenario, playable || wing.GetWingDef()?.CoinsStartFaceUp == true, !done);
            if (!playable) CardWords.AddLineIfExists(WhyLocked(wing), lines);
            if (last && !progress.IsWingComplete(wing.GetAdventureId(), AdventureConfig.Get().GetSelectedMode(), wing.GetWingId()))
            {
                string rewards = AdventureDetails.PrizeNames(this, wing.GetBigChestRewards());
                if (!string.IsNullOrEmpty(rewards))
                    lines.Add(Text.Get("ACCESSIBILITY_REWRITE_ADVENTURE_WING_CHEST", "Completing {0} rewards {1}", wing.GetWingName(), rewards));
            }
            m_bosses.AddOption(new UiTextLines(this, lines), () =>
            {
                if (progress.CanPlayScenario((int)mission)) Choose(coin);
                else SayLocked(wing);
            });
        }

        private void ReadBosses()
        {
            m_state = State.BOSSES;
            m_bosses.StartReading();
        }

        // Choosing a boss (OnBossShown says it) turns the play button on
        private void Choose(AdventureBossCoin coin)
        {
            if (m_target.IsDisabledSelection())
            {
                // Something is still going on in the wings (a chest opening, a reward), and the game takes no choice
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            coin.TriggerRelease();
            m_target.m_ChooseButton.TriggerRelease();
        }

        // AdventureMissionDisplay.ShowBossFrame: the boss chosen
        internal void OnBossShown(ScenarioDbId mission)
        {
            var boss = GameDbf.Scenario.GetRecord((int)mission);
            Ui.Output(this, boss?.ShortName);
            Ui.Output(this, boss?.Description);
            m_state = State.BOSS_CHOSEN;
        }

        // ChangeToDeckPicker, for a mission that needs a deck: AdventureScreen reads the decks once they're there
        internal void OnChoosingDeck() => m_state = State.CHOOSING_DECK;

        // A wing is never bought from here: that's done in the shop
        private void SayLocked(AdventureWing wing)
        {
            string locked = Text.Get("ACCESSIBILITY_SCREEN_MISSION_LOCKED", "Locked");
            string why = WhyLocked(wing);
            Ui.Output(this, string.IsNullOrWhiteSpace(why) ? locked + Words.GetPeriod() : SpokenText.CombineSentences(locked, why));
        }

        // What the game writes on the plate over a wing (AdventureWing.Initialize and UpdatePlateState), by the same
        // rules. Nothing when there's a boss in it you can fight: this one comes after it, whether or not the plate
        // has been opened ("Ready to Open!" is about the plate, which the bosses here don't wait for).
        private static string WhyLocked(AdventureWing wing)
        {
            if ((bool)(Reflect.Call(wing, "CanPlayAtLeastOneScenario") ?? false))
            {
                return null;
            }
            var def = wing.GetWingDef();
            var progress = AdventureProgressMgr.Get();
            bool owned = progress.OwnsWing((int)def.GetWingId());
            string why = null;
            if (!AdventureProgressMgr.IsWingEventActive((int)def.GetWingId()))
            {
                why = def.GetComingSoonLabel();
            }
            else if (progress.IsWingLocked(def))
            {
                why = GameStrings.Get(owned ? def.m_LockedLocString : def.m_LockedPurchaseLocString);
            }
            else if (owned)
            {
                why = (bool)(Reflect.Call(wing, "IsWingRecommendedToOpen") ?? true) ? null : def.GetOpeningNotRecommendedLabel();
            }
            else if (!progress.OwnershipPrereqWingIsOwned(def))
            {
                why = def.GetRequiresLabel();
            }
            return string.IsNullOrWhiteSpace(why) && !owned ? Text.Get("ACCESSIBILITY_REWRITE_ADVENTURE_WING_NOT_OWNED", "You don't own this wing") : why;
        }

        // One state a frame: Enter on a boss goes on to BOSS_CHOSEN at once, where the same Enter would start it again
        public void HandleInput()
        {
            if (m_state == State.BOSSES)
            {
                m_bosses.HandlePopupInput();
            }
            else if (m_state == State.BOSS_CHOSEN)
            {
                // The fight hasn't started (the game says so in a message of its own): once more, or back to the bosses
                if (KeyBinding.CONFIRM.IsPressed())
                {
                    GameUi.PressOnce(this, m_target.m_ChooseButton.TriggerRelease);
                }
                else if (KeyBinding.BACK.IsPressed() && !GameUi.FindingGame())
                {
                    ReadBosses();
                }
            }
        }

        public string GetHelp()
        {
            switch (m_state)
            {
                case State.BOSSES:
                    return m_bosses.GetHelp();
                case State.BOSS_CHOSEN:
                    return Words.Format(WordKey.PRESS_KEY_TO_CONTINUE, KeyBinding.CONFIRM);
                default:
                    return "";
            }
        }

        public void OnGainedFocus()
        {
            if (m_state == State.BOSSES)
            {
                m_bosses.StartReading();
            }
        }
    }
}
