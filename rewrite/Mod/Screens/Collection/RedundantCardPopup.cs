using Hearthstone.DataModels;
using Hearthstone.UI;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Extra copies of a card you can change for another (RedundantNDEPopup)
    internal class RedundantCardPopup : SpokenPopup
    {
        private static readonly RedundantCardPopup s_instance = new RedundantCardPopup();

        internal static RedundantCardPopup For(RedundantNDEPopup target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        private RedundantNDEPopup m_target;

        internal void ReadPopup()
        {
            Open();
            // The words the game made for it (RedundantNDERerollPopups.ShowRerollPopup)
            var words = PopupDisplayManager.Get()?.RedundantNDERerollPopups?.Field<Widget>("m_currentPopup")?.GetDataModel<NDERerollPopupDataModel>();
            if (words != null)
            {
                Say(words.HeaderText);
                Say(words.BodyText);
            }

            Menu = new UiMenu(this, CommonWords.GLOBAL_OPTIONS, null);
            Menu.AddOption(GameStrings.Get("GLOBAL_REDUNDANT_NDE_BUTTON_REROLL"), m_target.m_rerollButton.TriggerRelease);
            Menu.AddOption(GameStrings.Get("GLOBAL_REDUNDANT_NDE_BUTTON_DECLINE"), m_target.m_refuseButton.TriggerRelease);
            Menu.StartReading();
        }
    }
}
