using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A popup that says something first, then has its buttons or waits for Enter: the game's dialogs, banners and
    // messages. Any key cuts the system voice off, so what it said is easily missed: Up at the top, on its first button,
    // says it again (Ui.HandlePopupKeys).
    internal abstract class SpokenPopup : IUiPopup
    {
        private readonly List<string> m_words = new List<string>();

        // Its buttons as a menu. One without any handles Enter itself.
        protected UiMenu Menu;

        public virtual void HandlePopupInput() => Menu?.HandlePopupInput();

        public virtual string GetPopupHelp() => Menu?.GetHelp();

        // It has the keys from here, and "Popup" (or its own title) cuts in on whatever was being said
        protected void Open(string title = null, bool cutIn = true)
        {
            Forget();
            Ui.ShowUI(this);
            Ui.Output(this, title ?? CommonWords.UI_POPUP, cutIn);
        }

        protected void Say(string text)
        {
            if (!string.IsNullOrEmpty(text))
            {
                m_words.Add(text);
                Ui.Output(this, text);
            }
        }

        // What it says from here is another message: its next page, say
        protected void Forget() => m_words.Clear();

        internal bool HasWords => m_words.Count > 0;

        internal virtual void SayAgain()
        {
            foreach (var text in m_words)
            {
                Ui.Output(this, text);
            }
            ReadPosition();
        }

        // Where you are in it, after its words
        protected virtual void ReadPosition() => Menu?.ReadCurrentOption();
    }
}
