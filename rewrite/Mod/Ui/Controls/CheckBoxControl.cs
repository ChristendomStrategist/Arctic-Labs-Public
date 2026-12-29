using System;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A check box in an options menu: one of the game's, or an option of the mod's own
    internal class CheckBoxControl : UiPart
    {
        private readonly string m_label;
        private readonly Action m_toggle;
        private readonly Func<bool> m_isChecked;

        internal CheckBoxControl(IUiComponent parent, string label, CheckBox checkBox) : this(parent, label, checkBox.TriggerRelease, checkBox.IsChecked) { }

        internal CheckBoxControl(IUiComponent parent, string label, Action toggle, Func<bool> isChecked) : base(parent)
        {
            m_label = label;
            m_toggle = toggle;
            m_isChecked = isChecked;
        }

        private string State => Words.Get(m_isChecked() ? WordKey.OPTIONS_MENU_CHECKBOX_CHECKED : WordKey.OPTIONS_MENU_CHECKBOX_NOT_CHECKED);

        internal string GetText() => $"{Words.Format(WordKey.OPTIONS_MENU_CHECKBOX_LABEL, m_label)} {State}";

        internal void Toggle()
        {
            m_toggle();
            Output(State);
        }
    }
}
