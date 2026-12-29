using HearthstoneAccess.Core;
using UnityEngine;

namespace HearthstoneAccess
{
    // "Alert": every "Are you sure?" and error message. Its header, its message and its buttons, from the data it draws
    // them from (AlertPopup.PopupInfo). Some have no buttons, or none yet: "Match paused" while the opponent reconnects.
    internal sealed class AlertDialogReader : DialogPopup
    {
        // Most that open without buttons get them at once; one that still has none after this is read as it is
        private const float SecondsForButtons = 1f;

        private readonly AlertPopup m_alert;
        // The buttons it was last read with: the game sets them several times while it opens
        private AlertPopup.ResponseDisplay m_readWith;
        private float m_waitingForButtons; // since when, or 0
        private string m_message; // what was read

        internal AlertDialogReader(AlertPopup alert)
        {
            m_alert = alert;
        }

        // AlertPopup.Show
        internal override void Read()
        {
            m_message = null;
            SetButtons(AlertPopup.ResponseDisplay.NONE);
            Open(Words.Get(WordKey.UI_ALERT_POPUP_TITLE));
            ReadButtons();
        }

        // AlertPopup.UpdateButtons: other buttons than before mean another message
        internal void ReadButtons()
        {
            var info = m_alert.GetInfo();
            if (info == null || info.m_responseDisplay == m_readWith)
            {
                return;
            }
            var buttons = info.m_responseDisplay;
            SetButtons(buttons);
            if (buttons == AlertPopup.ResponseDisplay.NONE)
            {
                return;
            }
            Menu = new UiMenu(this, null, null);
            if (buttons == AlertPopup.ResponseDisplay.OK)
            {
                AddOption(info.m_okText, "GLOBAL_OKAY", m_alert.m_okayButton);
            }
            if (buttons == AlertPopup.ResponseDisplay.CONFIRM || buttons == AlertPopup.ResponseDisplay.CONFIRM_CANCEL)
            {
                AddOption(info.m_confirmText, "GLOBAL_CONFIRM", m_alert.m_confirmButton);
            }
            if (buttons == AlertPopup.ResponseDisplay.CANCEL || buttons == AlertPopup.ResponseDisplay.CONFIRM_CANCEL)
            {
                AddOption(info.m_cancelText, "GLOBAL_CANCEL", m_alert.m_cancelButton);
            }
            if (MessageOf(info) != m_message) // (else it only got its buttons)
            {
                ReadMessage(info);
            }
            Menu.StartReading(readMenuName: false);
        }

        private void SetButtons(AlertPopup.ResponseDisplay buttons)
        {
            m_readWith = buttons;
            Menu = null;
            m_waitingForButtons = buttons == AlertPopup.ResponseDisplay.NONE ? Time.realtimeSinceStartup : 0;
        }

        private static string MessageOf(AlertPopup.PopupInfo info) => info.m_headerText + "\n" + info.m_text;

        private void ReadMessage(AlertPopup.PopupInfo info)
        {
            m_message = MessageOf(info);
            Forget();
            Say(info.m_headerText);
            Say(info.m_text);
        }

        public override void HandlePopupInput()
        {
            if (m_waitingForButtons > 0 && Time.realtimeSinceStartup - m_waitingForButtons > SecondsForButtons && m_alert.GetInfo() is AlertPopup.PopupInfo info)
            {
                m_waitingForButtons = 0;
                if (MessageOf(info) != m_message)
                {
                    ReadMessage(info);
                }
            }
            base.HandlePopupInput();
        }

        // As it is now: the time the opponent has left to reconnect goes down
        internal override void SayAgain()
        {
            if (m_alert.GetInfo() is AlertPopup.PopupInfo info)
            {
                ReadMessage(info);
            }
            ReadPosition();
        }

        // A button with the caller's label, or the game's usual one
        private void AddOption(string label, string usual, UIBButton button)
        {
            var text = GameStrings.Get(label ?? usual);
            Menu.AddOption(text, () =>
            {
                ModLog.Info($"alert popup: chose '{text}' ({button.name})");
                button.TriggerRelease();
            });
        }
    }

    // A header, a body and one or two buttons (the game's news and event popups at login among them)
    internal sealed class BasicPopupReader : DialogPopup
    {
        private readonly BasicPopup m_popup;

        internal BasicPopupReader(BasicPopup popup)
        {
            m_popup = popup;
        }

        private string Message
        {
            get
            {
                // The popups at login keep their text in their own info
                if (m_popup is LoginPopupSequencePopup login)
                {
                    var loginInfo = login.Field<LoginPopupSequencePopup.Info>("m_info");
                    if (loginInfo != null && (!string.IsNullOrEmpty(loginInfo.m_headerText) || !string.IsNullOrEmpty(loginInfo.m_bodyText)))
                    {
                        return SpokenText.CombineSentences(loginInfo.m_headerText, loginInfo.m_bodyText);
                    }
                }
                var info = m_popup.Field<BasicPopup.PopupInfo>("m_popupInfo");
                return info != null ? SpokenText.CombineSentences(info.m_headerText, info.m_bodyText) : Words.Get(WordKey.UI_UNKNOWN_POPUP);
            }
        }

        internal override void Read()
        {
            Menu = new UiMenu(this, CommonWords.GLOBAL_OPTIONS, null, true);
            if (m_popup.m_customButton != null)
            {
                AddButton(Menu, m_popup.m_customButton);
            }
            if (m_popup.m_cancelButton != null)
            {
                AddButton(Menu, m_popup.m_cancelButton);
            }
            Open();
            Say(Message);
            Menu.StartReading();
        }
    }
}
