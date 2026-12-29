using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Rewards the game shows under a title and a text of their own (a quest's or a task's scroll, what a Mercenaries
    // run gave): read in that order, then the rewards as a list, or the only one whole. Enter closes them.
    internal abstract class RewardListPopup : IUiRefocusable
    {
        private UiList<UiItem> m_rewards;
        private UiItem m_onlyReward; // when there's just one: read whole, without the list around it

        // Reads it all (Read), from the start
        protected abstract void ReadContent();

        // Enter: closes it
        protected abstract void OnConfirm();

        public abstract string GetPopupHelp();

        // After an adventure the "Cleared!" banner comes up over the scroll and cuts its reading off: it's read again
        // once the banner closes
        public void OnGainedFocus() => ReadContent();

        protected void Read(string title, string text, string heading, List<UiItem> rewards)
        {
            m_onlyReward = rewards.Count == 1 ? rewards[0] : null;
            m_rewards = rewards.Count > 1 ? new UiList<UiItem>(this, rewards) : null;
            Ui.Output(this, CommonWords.UI_POPUP, true);
            Ui.Output(this, title);
            if (!IsAllOf(m_onlyReward, text))
            {
                Ui.Output(this, text);
            }
            Ui.Output(this, heading);
            m_onlyReward?.ReadAllLines();
            m_rewards?.StartReading();
        }

        // The game's text is sometimes the only reward itself ("50 Anduin Coins" for a Mercenaries task), which is said
        // right after it
        private static bool IsAllOf(UiItem reward, string text)
        {
            var lines = reward?.GetLines();
            return lines != null && lines.Count == 1 && string.Equals(Ui.Curate(lines[0]), Ui.Curate(text), StringComparison.OrdinalIgnoreCase);
        }

        public virtual void HandlePopupInput()
        {
            if (KeyBinding.CONFIRM.IsPressed())
            {
                OnConfirm();
            }
            else if (m_onlyReward != null)
            {
                m_onlyReward.HandlePopupInput();
            }
            else
            {
                m_rewards?.HandlePopupInput();
            }
        }
    }
}
