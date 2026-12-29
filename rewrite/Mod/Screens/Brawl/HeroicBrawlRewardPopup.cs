using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The rewards at the end of a Heroic Brawl run (HeroicBrawlRewardDisplay), shown by the brawl screen once the run
    // is over or on the main menu from a notice: a chest to open, then its rewards with a Done button. Driven by the
    // brawl-heroic-* hooks (BrawlHooks.cs).
    internal class HeroicBrawlRewardPopup : SpokenPopup
    {
        private static readonly HeroicBrawlRewardPopup s_instance = new HeroicBrawlRewardPopup();

        private enum State { CHEST, OPENING, REWARDS }

        private HeroicBrawlRewardDisplay m_target;
        private State m_state;
        private UiTextLines m_rewards;

        internal static HeroicBrawlRewardPopup For(HeroicBrawlRewardDisplay target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        // The rewards inside the display are read here, all at once: each pack, bag of gold and bottle of dust its
        // opening shows on the way isn't a reward of its own (detail-reward-show leaves them alone)
        internal static bool Owns(Reward reward)
        {
            var display = HeroicBrawlRewardDisplay.Get();
            return reward != null && display != null && reward.transform.IsChildOf(display.transform);
        }

        internal static void Hide(HeroicBrawlRewardDisplay target)
        {
            if (target != null && target == s_instance.m_target)
            {
                Ui.HideUI(s_instance);
                s_instance.m_target = null;
            }
        }

        // The chest, waiting to be opened (ShowRewardChest)
        internal void ReadChest()
        {
            m_state = State.CHEST;
            Open(Words.Get(WordKey.UI_CHEST_REWARD_DISPLAY_TITLE));
            if (m_target.Field<bool>("m_fromNotice"))
            {
                Say(GameStrings.Get("GLUE_HEROIC_BRAWL_REWARDS_NOTICE_DESC"));
            }
            Say(GetPopupHelp());
        }

        // The rewards are out, and Done can be pressed (OnDoneButtonShown)
        internal void ReadRewards()
        {
            m_state = State.REWARDS;
            // As the game writes its banner (ShowFinalRewards)
            int wins = m_target.Field<int>("m_wins");
            var lines = new List<string> { wins != 0 ? GameStrings.Format("GLUE_HEROIC_BRAWL_REWARDS_WIN_BANNER_TEXT", wins, wins) : GameStrings.Get("GLUE_HEROIC_BRAWL_NO_WINS_REWARD_PACK_TEXT") };
            foreach (var reward in m_target.Field<List<RewardData>>("m_Rewards") ?? new List<RewardData>())
            {
                if (reward != null)
                {
                    lines.AddRange(new RewardDataItem(this, reward).GetLines());
                }
            }
            m_rewards = new UiTextLines(this, lines);
            Forget();
            Ui.ShowUI(this);
            m_rewards.ReadAllLines();
            Ui.Output(this, Sayings.PRESS_ENTER_TO_CONTINUE);
        }

        public override void HandlePopupInput()
        {
            if (m_target == null)
            {
                return;
            }
            if (!KeyBinding.CONFIRM.IsPressed())
            {
                if (m_state == State.REWARDS)
                {
                    m_rewards.HandlePopupInput();
                }
                return;
            }
            switch (m_state)
            {
                case State.CHEST:
                    m_state = State.OPENING;
                    m_target.m_HeroicRewardChest.TriggerRelease();
                    break;
                case State.OPENING:
                    Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                    break;
                case State.REWARDS:
                    m_target.m_DoneButton.TriggerRelease();
                    break;
            }
        }

        public override string GetPopupHelp()
        {
            switch (m_state)
            {
                case State.CHEST:
                    return Words.Format(WordKey.UI_CHEST_REWARD_DISPLAY_HELP, KeyBinding.CONFIRM);
                case State.OPENING:
                    return CommonWords.GLOBAL_PLEASE_WAIT;
                default:
                    return SpokenText.CombineSentences(Words.Get(WordKey.UI_REWARD_HELP), Sayings.PRESS_ENTER_TO_CONTINUE);
            }
        }
    }
}
