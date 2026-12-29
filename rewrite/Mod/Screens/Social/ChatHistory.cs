using System;
using System.Collections.Generic;
using System.Linq;
using Blizzard.GameService.SDK.Client.Integration;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Shift+Y, in a menu or a match: the chat messages you've sent and received since you started Hearthstone, the oldest
    // first, opened at the newest. Up and Down go through them, Home and End to the first and the last, Shift+Up says one
    // again and Shift+Down reads on to the end. Enter answers that person, and Control+C copies the message (the game
    // copies a deck someone sent you with a click on it). They're the messages the game itself keeps, the last 100 with
    // each person; the mod keeps none.
    internal class ChatHistory : IUiRefocusable
    {
        private static readonly ChatHistory s_instance = new ChatHistory();

        private bool m_isOpen;
        private BnetWhisper m_message; // the one being read

        // In front of everything else, so Escape closes it
        internal static bool HasKeys => s_instance.m_isOpen && Ui.IsCurrentlyFocused(s_instance);

        // Pressed again, it goes back to the newest
        internal static void Open()
        {
            var messages = Messages();
            if (messages.Count == 0)
            {
                CloseSilently();
                Ui.OutputNotification(Text.Get("ACCESSIBILITY_REWRITE_CHAT_HISTORY_EMPTY", "No messages since you started Hearthstone"));
                return;
            }
            bool reading = HasKeys;
            s_instance.m_isOpen = true;
            Ui.ShowUI(s_instance);
            if (!reading)
            {
                Ui.Output(s_instance, Text.Get("ACCESSIBILITY_REWRITE_CHAT_HISTORY_NAME", "Chat history"));
            }
            s_instance.Read(messages, messages.Count - 1);
        }

        internal static void Close()
        {
            s_instance.m_isOpen = false;
            s_instance.m_message = null;
            Ui.HideUI(s_instance);
            // A menu reads itself again. A match doesn't, so this says you're back in it.
            if (MatchPlay.Get() != null && Ui.IsCurrentlyFocused(MatchPlay.Get()))
            {
                Ui.OutputNotification(Words.Get(WordKey.GAMEPLAY_HISTORY_LOG_CLOSE));
            }
        }

        // A chat box or a match needs the keys: nothing is said for what's under it
        internal static void CloseSilently()
        {
            if (s_instance.m_isOpen)
            {
                s_instance.m_isOpen = false;
                s_instance.m_message = null;
                Ui.DropUI(s_instance);
            }
        }

        // The game adds a message as soon as it's sent or arrives, so they're asked for each time. With chat turned off in
        // its privacy settings the game shows none.
        private static List<BnetWhisper> Messages()
        {
            if (ChatMgr.Get()?.Field<bool>("m_isChatFeatureEnabled") != true)
            {
                return new List<BnetWhisper>();
            }
            var whispers = BnetWhisperMgr.Get()?.Field<List<BnetWhisper>>("m_whispers");
            return whispers?.Where(w => w != null && WhisperUtil.IsDisplayable(w)).OrderBy(w => w.GetTimestampMicrosec()).ToList() ?? new List<BnetWhisper>();
        }

        // Who it's from or to, and what it says; a deck code is said as the game shows it, "Mage Deck: ...". Neither
        // gets into the log, which can be sent to GitHub.
        internal static string Sentence(BnetWhisper whisper)
        {
            string typed = ChatUtils.GetMessage(whisper);
            string message = ChatUtils.TryGetFormattedDeckcodeMessage(typed, false, out var deck) ? deck : typed;
            string sentence = whisper.GetSpeakerId() == BnetPresenceMgr.Get().GetMyAccountId()
                ? Words.Format(WordKey.UI_SOCIAL_CHAT_MESSAGE_SENT, WhisperUtil.GetReceiver(whisper).GetBestName(), message)
                : Words.Format(WordKey.UI_SOCIAL_CHAT_MESSAGE_RECEIVED, WhisperUtil.GetSpeaker(whisper).GetBestName(), message);
            LogPrivacy.HideChat(message, sentence);
            LogPrivacy.HideChat(typed, null);
            return sentence;
        }

        public void HandlePopupInput()
        {
            if (!KeyContext.AnyKeyDown)
            {
                return;
            }
            if (KeyBinding.BACK.IsPressed())
            {
                Close();
                return;
            }
            var messages = Messages();
            if (messages.Count == 0)
            {
                Close(); // the game empties its list for another account
            }
            else if (KeyBinding.READ_NEXT_LINE.IsPressed() || KeyBinding.READ_NEXT_VALID_ITEM.IsPressed())
            {
                Move(messages, 1);
            }
            else if (KeyBinding.READ_PREV_LINE.IsPressed() || KeyBinding.READ_PREV_VALID_ITEM.IsPressed())
            {
                Move(messages, -1);
            }
            else if (KeyBinding.READ_CUR_LINE.IsPressed())
            {
                Move(messages, 0);
            }
            else if (KeyBinding.READ_TO_END.IsPressed())
            {
                // The entire batch is queued in one frame. Keep reply and copy on the selected
                // message instead of silently targeting a different person before their line plays.
                int start = Math.Max(messages.IndexOf(m_message), 0);
                m_message = messages[start];
                for (int i = start; i < messages.Count; i++)
                {
                    Ui.Output(this, Sayings.MENU_OPTION(Sentence(messages[i]), i + 1, messages.Count));
                }
            }
            else if (KeyBinding.READ_FIRST_ITEM.IsPressed())
            {
                Read(messages, 0);
            }
            else if (KeyBinding.READ_LAST_ITEM.IsPressed())
            {
                Read(messages, messages.Count - 1);
            }
            else if ((KeyBinding.CONFIRM.IsPressed() || KeyBinding.COPY.IsPressed()) && !messages.Contains(m_message))
            {
                // The game may have dropped it since we spoke it. Read the replacement before acting.
                Read(messages, 0);
            }
            else if (KeyBinding.CONFIRM.IsPressed())
            {
                Reply();
            }
            else if (KeyBinding.COPY.IsPressed())
            {
                ClipboardUtils.CopyToClipboard(ChatUtils.GetMessage(m_message));
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_CHAT_HISTORY_COPIED", "Copied"));
            }
        }

        private void Move(List<BnetWhisper> messages, int by)
        {
            int at = messages.IndexOf(m_message);
            // (gone when the game has dropped it for newer ones: then the oldest there is)
            Read(messages, at < 0 ? 0 : at + by);
        }

        private void Read(List<BnetWhisper> messages, int index)
        {
            if (index < 0 || index >= messages.Count)
            {
                UiOutput.AtEdge();
                return;
            }
            m_message = messages[index];
            Ui.Output(this, Sayings.MENU_OPTION(Sentence(m_message), index + 1, messages.Count));
        }

        // The history closes, so once the answer is sent you're back where you were
        private void Reply()
        {
            var player = WhisperUtil.GetTheirPlayer(m_message);
            if (player != null)
            {
                CloseSilently();
                FriendActions.OpenChat(player);
            }
        }

        public void OnGainedFocus()
        {
            var messages = Messages();
            if (messages.Count == 0) Close();
            else Move(messages, 0);
        }

        public string GetPopupHelp()
        {
            return Text.Get("ACCESSIBILITY_REWRITE_CHAT_HISTORY_HELP",
                "Use Up or {4} for the previous message and Down or {5} for the next. Press {3} to read to the end without moving your selection. Press {0} to reply, {1} to copy a message, or {2} to close the chat history",
                KeyBinding.CONFIRM, KeyBinding.COPY, KeyBinding.BACK, KeyBinding.READ_TO_END, KeyBinding.READ_PREV_VALID_ITEM, KeyBinding.READ_NEXT_VALID_ITEM);
        }
    }
}
