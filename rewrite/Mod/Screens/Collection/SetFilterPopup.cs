using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Choosing which card sets the collection shows (SetFilterTray): Standard, Wild and so on first, then each group of
    // sets. CollectionHooks.cs drives it.
    internal class SetFilterPopup : IUiPopup
    {
        private static readonly SetFilterPopup s_instance = new SetFilterPopup();

        internal static SetFilterPopup Get() => s_instance;

        private SetFilterTray m_target;
        private UiMenu m_mainMenu;
        private UiMenu m_groupMenu; // the group that's open, if any

        internal SetFilterPopup Attach(SetFilterTray target)
        {
            if (target != null && target != m_target)
            {
                GameUi.StartFresh(this);
            }
            m_target = target;
            return this;
        }

        private UIBScrollable Scroller => m_target.Field<UIBScrollable>("m_scroller");

        // Shown, or hidden again
        internal void Read()
        {
            if (!m_target.IsShown())
            {
                Ui.HideUI(this);
                return;
            }
            Ui.ShowUI(this);

            m_mainMenu = new UiMenu(this, "", Close);
            string group = null;
            var sets = new List<SetFilterItem>();
            foreach (var item in OfferedItems())
            {
                if (item.IsHeader)
                {
                    AddGroup(group, sets);
                    group = MenuData.SetFilterName(item);
                    sets = new List<SetFilterItem>();
                }
                else if (group == null)
                {
                    AddItem(m_mainMenu, item);
                }
                else
                {
                    sets.Add(item);
                }
            }
            AddGroup(group, sets);
            ReadMainMenu();
        }

        // The ones the game has in its list now (SetFilterTray.Arrange leaves out the sets you can't use)
        private IEnumerable<SetFilterItem> OfferedItems()
        {
            var shown = new HashSet<GameObject>(Scroller.GetVisibleAffectedObjects().Select(o => o.Obj));
            return m_target.Field<List<SetFilterItem>>("m_items").Where(item => shown.Contains(item.gameObject));
        }

        private void AddGroup(string name, List<SetFilterItem> sets)
        {
            if (name != null && sets.Count > 0)
            {
                m_mainMenu.AddOption(name, () => ReadGroup(sets));
            }
        }

        private void AddItem(UiMenu menu, SetFilterItem item)
        {
            menu.AddOption(MenuData.SetFilterName(item), () => Select(item), () => GameUi.CenterInView(Scroller, item.gameObject));
        }

        private void Select(SetFilterItem item)
        {
            item.TriggerRelease();
            CollectionScreen.Get().OnSelectFilterItem();
            Close();
        }

        private void Close() => m_target.Field<PegUIElement>("m_hideArea").TriggerPress();

        private void ReadMainMenu()
        {
            m_groupMenu = null;
            m_mainMenu.StartReading();
        }

        private void ReadGroup(List<SetFilterItem> sets)
        {
            m_groupMenu = new UiMenu(this, "", ReadMainMenu);
            foreach (var item in sets)
            {
                AddItem(m_groupMenu, item);
            }
            m_groupMenu.StartReading();
        }

        public void HandlePopupInput() => (m_groupMenu ?? m_mainMenu)?.HandlePopupInput();

        public string GetPopupHelp() => (m_groupMenu ?? m_mainMenu)?.GetHelp();
    }
}
