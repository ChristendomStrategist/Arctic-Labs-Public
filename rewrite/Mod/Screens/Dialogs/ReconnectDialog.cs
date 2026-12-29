using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The connection was lost: what happened (the mod's words for each state the dialog can be in) and what you can do
    internal sealed class ReconnectReader : DialogPopup
    {
        private readonly ReconnectHelperDialog m_dialog;

        internal ReconnectReader(ReconnectHelperDialog dialog)
        {
            m_dialog = dialog;
        }

        private object CurrentState => m_dialog.Field<object>("m_state");
        private bool InProgress => CurrentState?.ToString() == "IN_PROGRESS";

        private string Message
        {
            get
            {
                switch (CurrentState?.ToString())
                {
                    case "PROMPT": return SpokenText.CombineSentences(Words.Get(WordKey.UI_RECONNECT_HELPER_DIALOG_OFFLINE), Words.Get(WordKey.UI_RECONNECT_HELPER_DIALOG_RECONNECT_REQUIRED));
                    case "FAILURE": return Words.Get(WordKey.UI_RECONNECT_HELPER_DIALOG_RECONNECT_FAILED);
                    case "WIFI_DISABLED": return Words.Get(WordKey.UI_RECONNECT_HELPER_DIALOG_NO_INTERNET);
                    case "BAD_VERSION_CAN_RESET":
                    case "BAD_VERSION_USE_LAUNCHER":
                        return SpokenText.CombineSentences(Words.Get(WordKey.UI_RECONNECT_HELPER_DIALOG_BAD_VERSION_HEADER), Words.Get(WordKey.UI_RECONNECT_HELPER_DIALOG_BAD_VERSION_RESET_BODY));
                    case "INACTIVE_TIMEOUT": return Words.Get(WordKey.UI_RECONNECT_HELPER_DIALOG_INACTIVE_TIMEOUT);
                    case "RESTART_REQUIRED": return Words.Get(WordKey.UI_RECONNECT_HELPER_DIALOG_RESTART_REQUIRED);
                    default: return Text.Get("ACCESSIBILITY_REWRITE_DIALOG_CONNECTION_LOST", "Connection lost");
                }
            }
        }

        // Each time its state changes (ReconnectHelperDialog.LoadState)
        internal override void Read()
        {
            if (InProgress)
            {
                Open(Words.Get(WordKey.UI_RECONNECT_HELPER_DIALOG_TITLE));
                Say(Words.Get(WordKey.UI_RECONNECT_HELPER_DIALOG_RECONNECTING));
                Menu = new UiMenu(this, null, Cancel, true);
                Menu.AddOption(GameStrings.Get("GLUE_RECONNECT_HELPER_CANCEL"), Cancel);
                Menu.StartReading(false);
                return;
            }
            // The state's layout: two choices, or one button
            var layout = Reflect.Call(m_dialog.Field<object>("m_stateLayouts"), "get_Item", CurrentState);
            Menu = new UiMenu(this, CommonWords.GLOBAL_OPTIONS, null, true);
            if (layout.Field<bool>("m_twoButtons"))
            {
                Menu.AddOption(layout.Field<string>("m_choiceOneButtonText"), m_dialog.m_choiceOneButton.TriggerRelease);
                Menu.AddOption(layout.Field<string>("m_choiceTwoButtonText"), m_dialog.m_choiceTwoButton.TriggerRelease);
            }
            else
            {
                Menu.AddOption(layout.Field<string>("m_continueButtonText"), m_dialog.m_continueButton.TriggerRelease);
            }
            Open(Words.Get(WordKey.UI_RECONNECT_HELPER_DIALOG_TITLE));
            Say(Message);
            Menu.StartReading();
        }

        // Back online: said as the dialog closes
        internal void OnReconnected() => Say(CommonWords.GLOBAL_RECONNECTED);

        private void Cancel()
        {
            var button = m_dialog.m_continueButton;
            if (InProgress && GameUi.IsOn(button) && button.IsEnabled(UIEventType.RELEASE)) button.TriggerRelease();
        }
    }
}
