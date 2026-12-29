using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // One reward box: "Reward package" until it's opened, then the reward that was in it
    internal class RewardBoxItem : UiItem
    {
        private readonly RewardPackage m_box;
        private readonly RewardDataItem m_reward;

        internal bool IsOpen { get; private set; }

        internal RewardBoxItem(IUiComponent parent, RewardPackage box, RewardData reward) : base(parent)
        {
            m_box = box;
            m_reward = new RewardDataItem(parent, reward);
        }

        internal void Open()
        {
            m_box.TriggerPress();
            IsOpen = true;
        }

        internal override List<string> GetLines()
        {
            return IsOpen ? m_reward.GetLines() : new List<string> { Words.Get(WordKey.UI_REWARD_TYPE_REWARD_PACKAGE) };
        }
    }
}
