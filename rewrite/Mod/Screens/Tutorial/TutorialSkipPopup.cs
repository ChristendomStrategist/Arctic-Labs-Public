using Game.Missions;
using Hearthstone.UI;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The traditional tutorial opens a separate widget after the game menu has closed.
    internal sealed class TutorialSkipPopup : IUiPopup
    {
        internal const string ConfirmEvent = "Button_Framed_Double_Left_Clicked";
        private const string CancelEvent = "Button_Framed_Double_Right_Clicked";
        private static TutorialSkipPopup s_current;
        private readonly SkipTutorialConfirmationPopup m_popup;
        private readonly UiMenu m_menu;

        private TutorialSkipPopup(SkipTutorialConfirmationPopup popup)
        {
            m_popup = popup;
            m_menu = new UiMenu(this, GameStrings.Get("GLUE_TUTORIAL_SKIP_TRADITIONAL"), Cancel) { IsQuestion = true };
            m_menu.AddOption(GameStrings.Get("GLOBAL_CANCEL"), Cancel);
            m_menu.AddOption(GameStrings.Get("GLOBAL_SKIP_TUTORIAL"), () => Answer(true));
        }

        internal static void Show(SkipTutorialConfirmationPopup popup)
        {
            s_current?.Close();
            var reader = new TutorialSkipPopup(popup);
            s_current = reader;
            Ui.ShowUI(reader);
            reader.m_menu.StartReading();
        }

        internal static void Answered(object popup)
        {
            if (s_current != null && ReferenceEquals(popup, s_current.m_popup))
            {
                s_current.Close();
            }
        }

        private void Close()
        {
            if (s_current != this) return;
            s_current = null;
            Ui.HideUI(this);
        }

        private bool CanAnswer()
        {
            // Only the current, uncovered confirmation may act on the tutorial.
            if (s_current != this || !Ui.IsCurrentlyFocused(this)) return false;
            var top = UIContext.GetRoot()?.GetLatestPopup()?.PopupInstance;
            var root = m_popup == null ? null : m_popup.transform.parent;
            if (root == null || !GameUi.IsOn(root.gameObject) || top == null)
            {
                Close();
                return false;
            }
            return top == root.gameObject;
        }

        private void Answer(bool skip)
        {
            if (!CanAnswer()) return;
            // Let the game's own buttons handle progress, dismissal and restoring Skip on cancel.
            var button = skip ? ConfirmEvent : CancelEvent;
            if (m_popup.EventReceived(button, TriggerEventParameters.Standard).Consumed)
            {
                Close();
            }
        }

        internal void Cancel() => Answer(false);
        public void HandlePopupInput()
        {
            if (KeyContext.AnyKeyDown && CanAnswer()) m_menu.HandlePopupInput();
        }
        public string GetPopupHelp() => m_menu.GetHelp();
    }
}
