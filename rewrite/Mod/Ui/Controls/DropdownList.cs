using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // One of the game's dropdown lists (DropdownControl): its choices as a menu, Enter chooses, Backspace leaves it as
    // it was
    internal class DropdownList : UiPart
    {
        private readonly DropdownControl m_dropdown;
        private readonly Action m_onDone;
        private readonly string m_label;
        private readonly UiMenu m_menu;

        internal DropdownList(IUiComponent parent, string label, DropdownControl dropdown, Action onDone) : base(parent)
        {
            m_dropdown = dropdown;
            m_onDone = onDone;
            m_label = label;
            m_menu = new UiMenu(m_parent, "", OnBackPressed, true);
            foreach (var item in Items)
            {
                m_menu.AddOption(TextOf(item.GetValue()), () => SelectItem(item));
            }
        }

        private List<DropdownMenuItem> Items => m_dropdown.Field<List<DropdownMenuItem>>("m_items");

        // DropdownControl.addItem and setSelection: what the dropdown draws for a value
        private string TextOf(object value) => value == null ? m_dropdown.Field<string>("m_unselectedItemText") : m_dropdown.getItemTextCallback()(value);

        private void OnBackPressed()
        {
            m_dropdown.m_cancelCatcher.TriggerRelease();
            m_onDone();
        }

        private void SelectItem(DropdownMenuItem item)
        {
            item.TriggerRelease();
            m_onDone();
        }

        internal void HandleInput() => m_menu.HandlePopupInput();

        internal string GetHelp() => m_menu.GetHelp();

        internal void StartReading()
        {
            var selected = m_dropdown.getSelection();
            m_menu.SetIndex(Math.Max(0, Items.FindIndex(item => Equals(item.GetValue(), selected))));
            m_menu.StartReading();
            m_dropdown.m_button.TriggerRelease();
        }

        internal string GetText() => $"{m_label} {TextOf(m_dropdown.getSelection())}";
    }
}
