using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // One of the quests from before the reward track (WelcomeQuestsPopup): its name, rewards, what to do, and progress
    class QuestTileItem : UiItem
    {
        private readonly Achievement m_quest;

        internal QuestTileItem(IUiComponent parent, Achievement quest) : base(parent)
        {
            m_quest = quest;
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string> { m_quest.Name, GetRewards(), m_quest.Description };

            var progress = GetProgress();
            if (progress.Length > 0)
            {
                ret.Add(progress);
            }

            return ret;
        }

        private string GetRewards()
        {
            var rewards = m_quest.Rewards;

            var rewardTexts = new List<string>();

            foreach (var reward in rewards)
            {
                rewardTexts.Add(StringifyRewardType(reward.RewardType));
            }

            return Words.Format(WordKey.UI_QUEST_REWARD_DESCRIPTION, SpokenText.HumanizeList(rewardTexts));
        }

        private string GetProgress()
        {
            if (m_quest.MaxProgress > 1)
            {
                return Words.Format(WordKey.TOAST_QUEST_PROGRESS_TOAST_PROGRESS, m_quest.Progress, m_quest.MaxProgress);
            }

            return "";
        }

        private string StringifyRewardType(Reward.Type rewardType)
        {
            switch (rewardType)
            {
                case Reward.Type.ARCANE_DUST:
                    return Words.Get(WordKey.UI_REWARD_TYPE_ARCANE_DUST);
                case Reward.Type.BOOSTER_PACK:
                    return Words.Get(WordKey.UI_REWARD_TYPE_ONE_CARD_PACK);
                case Reward.Type.CARD:
                    return Words.Get(WordKey.UI_REWARD_TYPE_ONE_CARD);
                case Reward.Type.CARD_BACK:
                    return Words.Get(WordKey.UI_REWARD_TYPE_ONE_CARD_BACK);
                case Reward.Type.GOLD:
                    return Words.Get(WordKey.UI_REWARD_TYPE_GOLD);
                case Reward.Type.MOUNT:
                    return Words.Get(WordKey.UI_REWARD_TYPE_ONE_MOUNT);
                case Reward.Type.ARCANE_ORBS:
                    return Words.Get(WordKey.UI_REWARD_TYPE_ARCANE_ORBS);
                case Reward.Type.MINI_SET:
                    return Words.Get(WordKey.UI_REWARD_TYPE_ONE_MINI_SET);
                default:
                    return Words.Get(WordKey.UI_REWARD_TYPE_UNKNOWN);
            }
        }
    }
}
