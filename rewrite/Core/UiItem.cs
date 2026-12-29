using System;
using System.Collections.Generic;
using System.Linq;

namespace HearthstoneAccess.Core
{
    // Something read line by line: a card, a message, a quest. Down and Up read the next and previous line, Shift+Up
    // the current one, and Shift+Down everything from there. The things that go with it (a card's related cards) are
    // pages of their own after its lines: Down goes on to them, and Page Down and Page Up jump to the next page and back.
    // On its own, Home and End read its first and last line; in a list they are the list's. Past either end nothing is
    // said.
    public abstract class UiItem : UiPart
    {
        private string[] m_lines;
        private int m_curLine;
        private readonly List<int> m_pages = new List<int>(); // the first line of each page after the first
        private Action m_finishReadAction;

        protected UiItem(IUiComponent parent) : this(parent, 0)
        {
        }

        protected UiItem(IUiComponent parent, int startReadingFromLine) : base(parent)
        {
            m_curLine = Math.Max(0, startReadingFromLine);
        }

        private void SetupLines(List<string> own = null)
        {
            var lines = own ?? GetLines();
            m_pages.Clear();
            foreach (var page in GetPages())
            {
                if (page == null || page.Count == 0)
                {
                    continue;
                }
                if (m_pages.Count == 0)
                {
                    lines = new List<string>(lines); // the item's own list must stay unchanged
                }
                m_pages.Add(lines.Count);
                lines.AddRange(page);
            }
            m_lines = lines.ToArray();
            m_curLine = Math.Max(0, Math.Min(m_curLine, m_lines.Length - 1));
        }

        // Its own lines, the name first
        internal abstract List<string> GetLines();

        // A player's presence can change while the reader stays on the same line.
        internal virtual bool RefreshOnRepeat => false;

        // What goes with it, a page each
        internal virtual IEnumerable<List<string>> GetPages() => Enumerable.Empty<List<string>>();

        internal void ReadLine()
        {
            SetupLines();
            ReadLineImpl();
        }

        internal void ReadLine(int line)
        {
            SetupLines();
            ReadLineImpl(line);
        }

        internal string GetLine(int line)
        {
            if (line < 0)
            {
                return "";
            }
            // Moving between cards only needs their names. Don't look up, format and copy every
            // related card in the collection or the tavern until the reader asks for those lines.
            m_lines = null;
            var own = GetLines();
            if (line < own.Count)
            {
                return own[line] ?? "";
            }
            SetupLines(own);
            return line < m_lines.Length ? m_lines[line] ?? "" : "";
        }

        // A reader can repeat the same line together with other context in one utterance.
        internal string CurrentLine
        {
            get
            {
                if (m_lines == null) SetupLines();
                return m_curLine < m_lines.Length ? m_lines[m_curLine] : null;
            }
        }

        // Which one that is, counted from its name
        internal int CurrentLineIndex => m_curLine;

        private void ReadLineImpl()
        {
            var text = CurrentLine;
            if (!string.IsNullOrEmpty(text)) Output(text);
        }

        private void ReadLineImpl(int line)
        {
            if (line < 0 || line >= m_lines.Length || string.IsNullOrEmpty(m_lines[line]))
            {
                return;
            }
            Output(m_lines[line]);
        }

        internal void ReadNextLine()
        {
            SetupLines();
            if (IncLine(1))
            {
                ReadLineImpl();
            }
        }

        internal void ReadPrevLine()
        {
            SetupLines();
            if (IncLine(-1))
            {
                ReadLineImpl();
            }
        }

        private void ReadLastLine()
        {
            SetupLines();
            if (m_lines.Length == 0)
            {
                return;
            }
            m_curLine = m_lines.Length - 1;
            OnFinishReading();
            ReadLineImpl();
        }

        internal void Reset()
        {
            m_curLine = 0;
        }

        private bool IncLine(int inc)
        {
            m_curLine += inc;
            if (m_curLine < 0)
            {
                m_curLine = 0;
                UiOutput.AtEdge();
                return false;
            }
            if (m_curLine >= m_lines.Length)
            {
                m_curLine = Math.Max(0, m_lines.Length - 1);
                UiOutput.AtEdge();
                return false;
            }
            if (m_curLine == m_lines.Length - 1)
            {
                OnFinishReading();
            }
            return true; // a new line
        }

        private void OnFinishReading()
        {
            var action = m_finishReadAction;
            if (action != null)
            {
                m_finishReadAction = null;
                action();
            }
        }

        // Once, when the last line is reached
        internal void RegisterFinishReadListener(Action action)
        {
            m_finishReadAction = action;
        }

        internal void ReadAllLines()
        {
            if (m_curLine == 0 || m_lines == null || RefreshOnRepeat)
            {
                SetupLines();
            }
            while (m_curLine < m_lines.Length - 1)
            {
                ReadLineImpl();
                IncLine(1); // stops at the last line, which is read after
            }
            ReadLineImpl();
        }

        // The first line of the next page or the one before. On the last page, Page Down reads its first line again.
        private bool ReadPage(int inc)
        {
            SetupLines();
            if (m_pages.Count == 0)
            {
                return false;
            }
            int page = m_pages.Count(start => start <= m_curLine) + inc; // 0: the first
            m_curLine = page <= 0 ? 0 : m_pages[Math.Min(page, m_pages.Count) - 1];
            ReadLineImpl();
            return true;
        }

        internal virtual bool HandlePopupInput()
        {
            if (KeyBinding.READ_NEXT_LINE.IsPressed())
            {
                ReadNextLine();
                return true;
            }
            if (KeyBinding.READ_PREV_LINE.IsPressed())
            {
                ReadPrevLine();
                return true;
            }
            if (KeyBinding.READ_CUR_LINE.IsPressed())
            {
                if (RefreshOnRepeat) SetupLines();
                ReadLineImpl();
                return true;
            }
            if (KeyBinding.READ_TO_END.IsPressed())
            {
                ReadAllLines();
                return true;
            }
            if (KeyBinding.READ_FIRST_ITEM.IsPressed())
            {
                m_curLine = 0;
                ReadLine();
                return true;
            }
            if (KeyBinding.READ_LAST_ITEM.IsPressed())
            {
                ReadLastLine();
                return true;
            }
            if (KeyBinding.READ_NEXT_PAGE.IsPressed())
            {
                return ReadPage(1);
            }
            if (KeyBinding.READ_PREV_PAGE.IsPressed())
            {
                return ReadPage(-1);
            }
            return false;
        }
    }

    // Plain lines of text
    public class UiTextLines : UiItem
    {
        private readonly List<string> m_lines;

        internal UiTextLines(IUiComponent parent, List<string> lines) : base(parent)
        {
            m_lines = lines;
        }

        internal UiTextLines(IUiComponent parent, List<string> lines, int startReadingFromLine) : base(parent, startReadingFromLine)
        {
            m_lines = lines;
        }

        internal UiTextLines(IUiComponent parent, params string[] lines) : base(parent)
        {
            m_lines = new List<string>(lines);
        }

        internal void AddLine(string line)
        {
            m_lines.Add(line);
        }

        internal override List<string> GetLines()
        {
            return m_lines;
        }
    }
}
