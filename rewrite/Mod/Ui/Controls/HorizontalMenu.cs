using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Things to choose from: left and right move between them, and so do Tab and Shift+Tab, which go round past either
    // end; up and down read the one you're on line by line, Enter chooses it and Backspace goes back
    public class HorizontalMenu<T> : UiPart where T : UiItem
    {
        private class Option
        {
            internal T Item;
            internal Action OnClick;
            internal Action OnRead;
        }

        private readonly string m_name;
        private readonly Action m_goBack;
        private readonly List<Option> m_options = new List<Option>();
        private int m_index;
        private bool m_reading;

        // Opt in for named choices only, as in UiList. Screen shortcuts are handled before the menu.
        internal Func<T, string> NameOf;

        public HorizontalMenu(IUiComponent parent, string menuName, Action goBackAction) : base(parent)
        {
            m_name = menuName;
            m_goBack = goBackAction;
        }

        // onRead: also done each time it's read
        public void AddOption(T item, Action onClick, Action onRead = null)
        {
            m_options.Add(new Option { Item = item, OnClick = onClick, OnRead = onRead });
        }

        // True when the key was for the menu (not for the item being read)
        public bool HandlePopupInput()
        {
            try
            {
                if (KeyBinding.READ_NEXT_ITEM.IsPressed())
                {
                    return ReadOption(m_index + 1);
                }
                if (KeyBinding.READ_PREV_ITEM.IsPressed())
                {
                    return ReadOption(m_index - 1);
                }
                if (KeyBinding.READ_NEXT_VALID_ITEM.IsPressed())
                {
                    return ReadOption(m_index + 1 < m_options.Count ? m_index + 1 : 0);
                }
                if (KeyBinding.READ_PREV_VALID_ITEM.IsPressed())
                {
                    return ReadOption(m_index > 0 ? m_index - 1 : m_options.Count - 1);
                }
                if (KeyBinding.READ_FIRST_ITEM.IsPressed())
                {
                    return ReadOption(0);
                }
                if (KeyBinding.READ_LAST_ITEM.IsPressed())
                {
                    return ReadOption(m_options.Count - 1);
                }
                if (KeyBinding.CONFIRM.IsPressed())
                {
                    if (!m_reading || m_index < 0 || m_index >= m_options.Count)
                    {
                        return false;
                    }
                    m_options[m_index].OnClick();
                    return true;
                }
                if (KeyBinding.BACK.IsPressed())
                {
                    m_goBack?.Invoke();
                    return m_goBack != null;
                }
                if (m_reading && m_index >= 0 && m_index < m_options.Count)
                {
                    if (NameOf != null)
                    {
                        int index = Letters.Find(m_options.Count, m_index, i => NameOf(m_options[i].Item));
                        if (index >= 0) return ReadOption(index);
                    }
                    m_options[m_index].Item.HandlePopupInput();
                }
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
            return false;
        }

        private bool ReadOption(int index)
        {
            if (index < 0 || index >= m_options.Count)
            {
                SilentKeys.AtEdge();
                return false;
            }
            m_index = index;
            var option = m_options[index];
            option.Item.Reset();
            Output(Sayings.MENU_OPTION(option.Item.GetLine(0), index + 1, m_options.Count));
            try
            {
                option.OnRead?.Invoke();
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
            return true;
        }

        public void StartReading()
        {
            Output(m_name);
            ReadCurrentOption();
        }

        public void ReadCurrentOption()
        {
            ContinueSilently();
            if (!m_reading)
            {
                Output(CommonWords.MENU_NO_ITEMS);
                return;
            }
            ReadOption(m_index);
        }

        // As UiMenu's, for a menu made again in place while it's being used: arrows and Enter work on it without
        // reading it out
        public void ContinueSilently()
        {
            m_index = Math.Max(0, Math.Min(m_index, m_options.Count - 1));
            m_reading = m_options.Count > 0;
        }

        public void SetIndex(int index) => m_index = index;

        public int GetIndex() => m_index;

        public int GetNumItems() => m_options.Count;

        public string GetHelp()
        {
            if (m_options.Count == 0) return Sayings.MENU_NO_ITEMS_HELP;
            var help = Sayings.MENU_HORIZONTAL_HELP(m_goBack != null);
            return NameOf == null ? help : SpokenText.CombineSentences(help, UiOutput.LettersHelp());
        }
    }
}
