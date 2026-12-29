using System.Runtime.CompilerServices;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A reward shown by itself: after a match, from a chest, for a quest. DetailHooks.cs drives it.
    internal class RewardPopup : IUiPopup
    {
        private static readonly ConditionalWeakTable<Reward, RewardPopup> s_popups = new ConditionalWeakTable<Reward, RewardPopup>();

        internal static void Read(Reward reward) => s_popups.Of(reward, shown => new RewardPopup(shown)).ReadReward();

        internal static void Hide(Reward reward)
        {
            if (s_popups.TryGetValue(reward, out var popup))
            {
                Ui.HideUI(popup);
            }
        }

        private readonly Reward m_reward;
        private RewardDataItem m_item;

        private RewardPopup(Reward reward)
        {
            m_reward = reward;
        }

        private void ReadReward()
        {
            Ui.ShowUI(this);
            m_item = new RewardDataItem(this, m_reward.Data, m_reward);
            Ui.Output(this, Words.Get(WordKey.UI_REWARD_TITLE));
            m_item.ReadAllLines();
        }

        public void HandlePopupInput()
        {
            if (KeyBinding.CONFIRM.IsPressed())
            {
                Continue();
            }
            else
            {
                m_item?.HandlePopupInput();
            }
        }

        // What closes it is whatever shows it: the end of a match, a quest's scroll, or the reward itself
        private void Continue()
        {
            var endScreen = EndGameScreen.Get();
            var scroll = QuestToast.IsQuestActive() ? QuestToast.GetCurrentToast() : null;
            if (endScreen != null && endScreen.Field<Reward>("m_currentlyShowingReward") == m_reward)
            {
                GameUi.Press(endScreen.m_hitbox);
            }
            else if (scroll != null && scroll.Field<RewardData>("m_toastReward") == m_reward.Data)
            {
                scroll.CloseQuestToast();
            }
            else
            {
                GameUi.Press(m_reward.m_clickCatcher);
            }
        }

        public string GetPopupHelp()
        {
            return SpokenText.CombineSentences(Words.Get(WordKey.UI_REWARD_HELP), Sayings.PRESS_ENTER_TO_CONTINUE);
        }
    }
}
