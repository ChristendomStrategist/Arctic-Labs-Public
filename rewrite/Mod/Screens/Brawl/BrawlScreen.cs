using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The Tavern Brawl screen (TavernBrawlDisplay): the brawl's description, play, the brawl's deck and your wins. All
    // of it comes from the brawl itself (TavernBrawlManager and its scenario's record). BrawlHooks.cs drives it.
    internal class BrawlScreen : IUiScreen
    {
        private static readonly BrawlScreen s_instance = new BrawlScreen();

        internal static BrawlScreen Get() => s_instance;

        private TavernBrawlDisplay m_target;
        private UiMenu m_menu;
        private UiTextLines m_description; // null while the menu is being read

        // On its way to the sign-up screen, the rewards or the deck editor: not read until it's back
        internal bool m_isTransitioning;

        internal BrawlScreen Attach(TavernBrawlDisplay target)
        {
            if (target != m_target)
            {
                GameUi.StartFresh(this);
                m_target = target;
            }
            return this;
        }

        internal void OnActiveScreenShown()
        {
            m_isTransitioning = false;
            ReadScreen();
        }

        public void OnGainedFocus() => ReadScreen();

        private static TavernBrawlManager Brawls => TavernBrawlManager.Get();

        private static bool WithFriend => FriendChallengeMgr.Get().IsChallengeTavernBrawl();

        internal static ScenarioDbfRecord Scenario(TavernBrawlMission mission) => mission != null ? GameDbf.Scenario.GetRecord(mission.missionId) : null;

        private void ReadScreen()
        {
            if (m_isTransitioning)
            {
                return;
            }
            m_description = null;
            var brawl = Brawls.CurrentMission();
            m_menu = new UiMenu(this, Scenario(brawl)?.Name ?? GameStrings.Get("GLOBAL_TAVERN_BRAWL"), () => GameUi.PressOnce(this, () => Reflect.Call(m_target, "ExitScene")));
            m_menu.AddOption(Words.Get(WordKey.UI_SHOP_ITEM_READ_DESCRIPTION), ReadDescription);
            if (brawl != null)
            {
                AddActions(brawl);
                if (brawl.IsSessionBased)
                {
                    Ui.Output(this, Words.Format(WordKey.ARENA_WINS_LOSSES, Brawls.GamesWon, Brawls.GamesLost));
                }
            }
            m_menu.StartReading();
        }

        private void AddActions(TavernBrawlMission brawl)
        {
            bool isTeamBrawl = GameUtils.Is2v2Scenario(brawl.missionId);
            if (GameUi.IsOn(m_target.m_playButton))
            {
                m_menu.AddOption(() => PlayText(isTeamBrawl), m_target.m_playButton.TriggerRelease);
            }
            // As in the game, this opens the friends list, where "Invite to Tavern Brawl" on a friend makes the two of
            // you a team
            if (isTeamBrawl && !WithFriend)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_BRAWL_INVITE_FRIEND", "Invite a friend to be your ally"), () => BnetBar.Get()?.ToggleFriendListShowing());
            }
            // TavernBrawlDisplay.UpdateEditOrCreate, and SetUIForFriendlyChallenge for a deck brought to a challenge
            if (brawl.canCreateDeck && !Brawls.HasCreatedDeck())
            {
                m_menu.AddOption(GameStrings.Get("GLUE_CREATE_DECK"), m_target.m_createDeckButton.TriggerRelease);
            }
            else if (brawl.canCreateDeck && brawl.canEditDeck && !Brawls.IsDeckLocked && (isTeamBrawl || !WithFriend))
            {
                m_menu.AddOption(GameStrings.Get("GLUE_EDIT"), m_target.m_editDeckButton.TriggerRelease);
            }
        }

        // What the game writes on the play button (TavernBrawlDisplay.SetUIForFriendlyChallenge)
        private static string PlayText(bool isTeamBrawl)
        {
            if (isTeamBrawl)
            {
                return GameStrings.Get(WithFriend && FriendChallengeMgr.Get().GetMyOpponent() != null ? "GLUE_BRAWL_DUO_TEAMS" : "GLUE_BRAWL_DUO_RANDOM");
            }
            if (Brawls.SelectHeroBeforeMission())
            {
                return GameStrings.Get("GLUE_CHOOSE");
            }
            return GameStrings.Get(WithFriend ? "GLUE_BRAWL_FRIEND" : "GLUE_BRAWL");
        }

        private void ReadDescription()
        {
            var brawl = Brawls.CurrentMission();
            var scenario = Scenario(brawl);
            var lines = new List<string>();
            foreach (string line in new string[] { scenario?.Name, scenario?.Description, Brawls.EndingTimeText })
            {
                if (!string.IsNullOrEmpty(line))
                {
                    lines.Add(line);
                }
            }
            // Wins against a friend don't count, except as a team
            if (brawl != null && (!WithFriend || GameUtils.Is2v2Scenario(brawl.missionId)))
            {
                lines.Add($"{Words.Get(WordKey.GLUE_WINS)}: {Brawls.GamesWon}");
            }
            if (!WithFriend && brawl != null && m_target?.m_rewardChest != null && GameUi.IsOn(m_target.m_rewardChest.gameObject))
            {
                var reward = GameUi.FixedText(m_target.m_rewardsText);
                if (!string.IsNullOrWhiteSpace(reward))
                {
                    lines.Add(reward);
                    if (!brawl.IsSessionBased && brawl.RewardTriggerQuota > 0 && Brawls.RewardProgress >= brawl.RewardTriggerQuota)
                        lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BRAWL_ALREADY_EARNED", "Reward already earned."));
                }
            }
            m_description = new UiTextLines(this, lines);
            m_description.ReadAllLines();
        }

        public void HandleInput()
        {
            if (m_description == null)
            {
                m_menu?.HandlePopupInput();
            }
            else if (KeyBinding.BACK.IsPressed())
            {
                ReadScreen();
            }
            else
            {
                m_description.HandlePopupInput();
            }
        }

        public string GetHelp() => m_description == null ? m_menu?.GetHelp() : Sayings.PRESS_BACK_TO_GO_BACK;
    }
}
