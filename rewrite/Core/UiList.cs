using System;
using System.Collections.Generic;

namespace HearthstoneAccess.Core
{
    // A horizontal list of things read line by line: Right and Left move, Home and End go to the first and last, the
    // item itself handles Up/Down (its lines) and the rest, and Tab and Shift+Tab do what the screen asks, or move and
    // go round. A letter goes to the next one with a name that starts with it (NameOf). Backspace goes back when the
    // screen can. Nothing is said past either end. When the list is empty and the screen gave its own text for that, any
    // of these keys says it.
    public class UiList<T> : UiPart where T : UiItem
    {
        private List<T> m_items;
        private int m_curItemIdx;
        private T m_curItem;
        private readonly string m_noItemsTextOverride; // e.g. no results when searching the collection
        private Action m_goBackAction;

        internal int Count => m_items.Count;
        internal List<T> Items => m_items;

        public Action TabAction;
        public Action ShiftTabAction;
        public Action HomeAction;
        public Action EndAction;

        // For a long list of names: a letter goes to the next one that starts with it, and round to the top
        public Func<T, string> NameOf;

        public delegate void OnReadItemDelegate(T item);
        public OnReadItemDelegate onReadItem;

        internal UiList(IUiComponent parent, List<T> items, string noItemsTextOverride = null) : base(parent)
        {
            m_items = items;
            m_noItemsTextOverride = noItemsTextOverride;
        }

        internal void SetGoBackAction(Action a)
        {
            m_goBackAction = a;
        }

        internal bool HandlePopupInput()
        {
            if (KeyBinding.BACK.IsPressed() && m_goBackAction != null)
            {
                m_goBackAction();
                return true;
            }
            if (TabAction != null && KeyBinding.READ_NEXT_VALID_ITEM.IsPressed())
            {
                TabAction();
                return true;
            }
            if (ShiftTabAction != null && KeyBinding.READ_PREV_VALID_ITEM.IsPressed())
            {
                ShiftTabAction();
                return true;
            }

            if (m_items.Count == 0 && m_noItemsTextOverride != null)
            {
                return HandleEmptyList();
            }
            if (!IsReading())
            {
                return false;
            }
            if (KeyBinding.READ_NEXT_ITEM.IsPressed())
            {
                return ReadNextItem(1);
            }
            if (KeyBinding.READ_PREV_ITEM.IsPressed())
            {
                return ReadNextItem(-1);
            }
            if (KeyBinding.READ_FIRST_ITEM.IsPressed())
            {
                if (HomeAction != null)
                {
                    HomeAction();
                }
                else
                {
                    ReadFromTop();
                }
                return true;
            }
            if (KeyBinding.READ_LAST_ITEM.IsPressed())
            {
                if (EndAction != null)
                {
                    EndAction();
                }
                else
                {
                    ReadFromBottom();
                }
                return true;
            }
            if (m_curItem != null && m_curItem.HandlePopupInput())
            {
                return true;
            }
            if (KeyBinding.READ_NEXT_VALID_ITEM.IsPressed())
            {
                return ReadNextItem(1, true);
            }
            else if (KeyBinding.READ_PREV_VALID_ITEM.IsPressed())
            {
                return ReadNextItem(-1, true);
            }
            return NameOf != null && ReadNextNamed();
        }

        private bool ReadNextNamed()
        {
            int index = Letters.Find(m_items.Count, m_curItemIdx, i => NameOf(m_items[i]));
            if (index < 0)
            {
                return false;
            }
            m_curItemIdx = index;
            return ReadNextItem(0);
        }

        private bool HandleEmptyList()
        {
            if (KeyBinding.READ_PREV_ITEM.IsPressed() || KeyBinding.READ_NEXT_ITEM.IsPressed() ||
                KeyBinding.READ_PREV_VALID_ITEM.IsPressed() || KeyBinding.READ_NEXT_VALID_ITEM.IsPressed() ||
                KeyBinding.READ_FIRST_ITEM.IsPressed() || KeyBinding.READ_LAST_ITEM.IsPressed() ||
                KeyBinding.READ_PREV_LINE.IsPressed() || KeyBinding.READ_NEXT_LINE.IsPressed() ||
                KeyBinding.READ_CUR_LINE.IsPressed() || KeyBinding.READ_TO_END.IsPressed())
            {
                OutputNoItems();
            }
            return false;
        }

        private int GetDisplayIndex()
        {
            return m_curItemIdx + 1;
        }

        internal bool ReadNextItem(int inc, bool wrapAround = false)
        {
            int nextItemIdx = m_curItemIdx + inc;
            if (nextItemIdx < 0 || nextItemIdx >= m_items.Count)
            {
                if (wrapAround && m_items.Count > 0)
                {
                    nextItemIdx = inc < 0 ? m_items.Count - 1 : 0;
                }
                else
                {
                    UiOutput.AtEdge();
                    return false;
                }
            }
            m_curItemIdx = nextItemIdx;
            m_curItem = m_items[m_curItemIdx];
            m_curItem.Reset();
            var line = m_curItem.GetLine(0);
            if (line.Length > 0)
            {
                Output(UiOutput.MenuOption(line, GetDisplayIndex(), Count));
            }
            onReadItem?.Invoke(m_curItem);
            return true;
        }

        internal bool IsReading()
        {
            return m_curItem != null;
        }

        internal void StartReading()
        {
            if (m_items.Count == 0)
            {
                m_curItem = null;
                m_curItemIdx = 0;
                OutputNoItems();
            }
            else
            {
                ReadNextItem(0);
            }
        }

        private void OutputNoItems()
        {
            Output(m_noItemsTextOverride ?? UiOutput.NoItems());
        }

        private void ReadFromTop()
        {
            m_curItemIdx = 0;
            StartReading();
        }

        private void ReadFromBottom()
        {
            StartReadingFromIndex(m_items.Count - 1);
        }

        internal void StartReadingFromIndex(int startingIndex)
        {
            m_curItemIdx = Math.Max(0, Math.Min(startingIndex, m_items.Count - 1));
            StartReading();
        }

        internal void StartReadingReverse()
        {
            ReadFromBottom();
        }

        // For a list whose items were just changed: the keys go on from this one, without reading it out
        internal void ContinueSilentlyFrom(int index)
        {
            m_curItemIdx = Math.Max(0, Math.Min(index, m_items.Count - 1));
            m_curItem = m_items.Count == 0 ? null : m_items[m_curItemIdx];
        }

        internal T GetItemBeingRead()
        {
            return m_curItemIdx >= 0 && m_curItemIdx < m_items.Count ? m_items[m_curItemIdx] : null;
        }

        internal int GetItemBeingReadIndex()
        {
            return m_curItemIdx;
        }

        internal string GetHelp(bool hasBackButton)
        {
            if (m_items.Count == 0)
            {
                return UiOutput.NoItemsHelp();
            }
            var help = UiOutput.ListHelp(hasBackButton);
            return NameOf != null ? SpokenText.CombineSentences(help, UiOutput.LettersHelp()) : help;
        }

        internal void UpdateItems(List<T> items, bool preserveFocus = false)
        {
            var lastItemBeingRead = m_curItem;
            m_items = items;
            if (items.Count == 0)
            {
                m_curItemIdx = 0;
                m_curItem = null;
                return;
            }
            m_curItemIdx = Math.Max(0, Math.Min(m_curItemIdx, items.Count - 1));
            if (lastItemBeingRead != null)
            {
                if (preserveFocus)
                {
                    int newIdx = m_items.IndexOf(lastItemBeingRead);
                    m_curItemIdx = newIdx >= 0 ? newIdx : 0;
                }
                m_curItem = m_items[m_curItemIdx];
            }
        }
    }
}
