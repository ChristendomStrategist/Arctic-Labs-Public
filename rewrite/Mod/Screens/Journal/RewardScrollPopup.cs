using System.Linq;
using System.Runtime.CompilerServices;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // RewardScroll: what the game hands out for a quest, an achievement or a level of a rewards track, with its title,
    // its text and the rewards in it. Enter closes it. EndScreenHooks.cs drives it.
    internal class RewardScrollPopup : RewardListPopup
    {
        private static readonly ConditionalWeakTable<RewardScroll, RewardScrollPopup> s_popups = new ConditionalWeakTable<RewardScroll, RewardScrollPopup>();

        internal static void Read(RewardScroll scroll)
        {
            var popup = s_popups.Of(scroll, shown => new RewardScrollPopup(shown));
            Ui.ShowUI(popup);
            popup.ReadContent();
        }

        internal static void Hide(RewardScroll scroll)
        {
            if (s_popups.TryGetValue(scroll, out var popup))
            {
                Ui.HideUI(popup);
            }
        }

        private readonly Widget m_widget;

        private RewardScrollPopup(RewardScroll scroll)
        {
            m_widget = scroll.Field<Widget>("m_widget");
        }

        protected override void ReadContent()
        {
            var data = m_widget?.GetDataModel<RewardScrollDataModel>();
            if (data == null)
            {
                // Nothing to read, but Enter still closes it
                Ui.Output(this, SpokenText.CombineSentences(CommonWords.UI_POPUP, Sayings.PRESS_ENTER_TO_CONTINUE));
                return;
            }
            // (the Journal's story gives the key of its title, not the title)
            string title = !string.IsNullOrEmpty(data.DisplayName) && GameStrings.HasKey(data.DisplayName) ? GameStrings.Get(data.DisplayName) : data.DisplayName;
            Read(title, data.Description, CommonWords.UI_REWARDS_TITLE,
                data.RewardList.Items.Select(reward => (UiItem)new RewardModelItem(this, reward)).ToList());
            if (data.RewardList.Items.Count == 0)
            {
                Close();
            }
        }

        private void Close() => GameUi.Send(m_widget, "CODE_HIDE");

        protected override void OnConfirm()
        {
            Close();
            // The tutorial's last reward (the Mage, from the chest after the Lich King): on to the main menu
            TutorialScreen.Get().OnRewardClosed();
        }

        public override string GetPopupHelp() => SpokenText.CombineSentences(Words.Get(WordKey.UI_REWARD_SCROLL_HELP), Sayings.PRESS_ENTER_TO_CONTINUE);
    }
}
