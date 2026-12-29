using System.Linq;
using System.Runtime.CompilerServices;
using Hearthstone.UI;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // TutorialNotification: a dialog with a button, in the Battlegrounds and Mercenaries tutorials. Enter presses it.
    internal class TutorialDialogPopup : IUiPopup
    {
        private static readonly ConditionalWeakTable<TutorialNotification, TutorialDialogPopup> s_popups = new ConditionalWeakTable<TutorialNotification, TutorialDialogPopup>();

        internal static void Read(TutorialNotification dialog, params string[] texts)
        {
            var popup = s_popups.Of(dialog, shown => new TutorialDialogPopup(shown));
            popup.m_lines = new UiTextLines(popup, texts.Where(text => !string.IsNullOrWhiteSpace(text)).Concat(new[] { popup.GetPopupHelp() }).ToList());
            Ui.ShowUI(popup);
            Ui.Output(popup, CommonWords.UI_POPUP);
            popup.m_lines.ReadAllLines();
        }

        private readonly TutorialNotification m_dialog;
        private UiTextLines m_lines;

        private TutorialDialogPopup(TutorialNotification dialog)
        {
            m_dialog = dialog;
            // However it closes
            dialog.OnDestroyCallback += _ => Ui.HideUI(this);
            dialog.m_ButtonStart?.AddEventListener(UIEventType.RELEASE, _ => Ui.HideUI(this));
        }

        public void HandlePopupInput()
        {
            if (KeyBinding.CONFIRM.IsPressed())
            {
                // The ones made from a page layout need a moment before their button works
                if (GameUi.Part<WidgetTemplate>(m_dialog) is WidgetTemplate page && (!page.IsReady || page.IsChangingStates))
                {
                    Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                    return;
                }
                m_dialog.m_ButtonStart?.TriggerRelease();
                Ui.HideUI(this);
            }
            else
            {
                m_lines.HandlePopupInput();
            }
        }

        public string GetPopupHelp() => Words.Format(WordKey.PRESS_KEY_TO_CONTINUE, KeyBinding.CONFIRM);
    }
}
