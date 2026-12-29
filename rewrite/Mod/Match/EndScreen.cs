using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    class EndScreen : IUiScreen
    {
        private static EndScreen s_instance = new EndScreen();

        private PegUIElement m_continue;

        private UiTextLines s_curText;

        // What Enter closes first: a screen over the end screen (Mercenaries experience)
        private Action m_overlayContinue;

        internal void ShowOverlay(List<string> lines, Action onContinue)
        {
            m_overlayContinue = onContinue;
            Ui.SetScreen(this);
            foreach (var line in lines)
            {
                Ui.Output(this, line);
            }
            Ui.Output(this, Sayings.PRESS_ENTER_TO_CONTINUE);
            SetupLines(lines);
        }

        internal static EndScreen Get()
        {
            return s_instance;
        }

        internal void OnShow()
        {
            s_curText = null;
            m_overlayContinue = null; // the last match's, if it wasn't closed with Enter
            Ui.SetScreen(this);
        }

        internal void OnShown(PegUIElement hitbox)
        {
            m_continue = hitbox;

            Ui.SetScreen(this);
        }

        public string GetHelp() => Sayings.PRESS_ENTER_TO_CONTINUE;

        public void HandleInput()
        {
            if (KeyBinding.CONFIRM.IsPressed())
            {
                if (m_overlayContinue != null)
                {
                    var action = m_overlayContinue;
                    m_overlayContinue = null;
                    ClearLines();
                    action();
                    return;
                }
                m_continue?.TriggerRelease();
            }
            else
            {
                s_curText?.HandlePopupInput();
            }
        }

        public void OnGainedFocus()
        {
        }

        internal void OnDebugEndGameScreen(PegUIElement debugClickCatcher)
        {
            OnShown(debugClickCatcher);
        }

        internal void OnDebugEndGameScreenHide()
        {
            m_continue = null;

            Ui.SetScreen(HubScreen.Get());
        }

        public void SetupLines(List<string> lines)
        {
            // What was said last, to read again
            s_curText = new UiTextLines(this, lines, lines.Count - 1);
        }

        public void ClearLines()
        {
            s_curText = null;
        }
    }
}
