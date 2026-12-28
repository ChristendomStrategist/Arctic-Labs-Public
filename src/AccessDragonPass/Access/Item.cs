using System;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access
{
    internal enum ItemKind
    {
        Text,       // read-only text
        Button,
        Toggle,     // checkbox or radio button
        Field,      // text entry
        Slider,
        Row,        // a row in a list
        Link,       // a link in a document
        Heading,    // a heading in a document
    }

    /// <summary>One stop in the keyboard focus order of a screen.</summary>
    internal sealed class Item
    {
        public UiNode Node;
        public ItemKind Kind;
        public string Label;
        public bool? Checked;
        public bool Radio;
        public string Value;            // slider value, field contents
        public string Detail;           // longer text read with D
        public Action Activate;         // default: click the element
        public Action<int> Adjust;      // Left/Right on sliders and filters
        public string Key;              // stable identity across snapshots (element address + label)
        public object Tag;              // handler-specific data (a grid row, a list index...)
        public int Right;               // right edge after row merging (RowMerger)

        public bool Actionable => Kind != ItemKind.Text && Kind != ItemKind.Heading;

        public string Spoken()
        {
            string role;
            switch (Kind)
            {
                case ItemKind.Button: role = Loc.Get("role_button"); break;
                case ItemKind.Toggle:
                    role = Radio
                        ? (Checked == true ? Loc.Get("role_radio_on") : Loc.Get("role_radio_off"))
                        : (Checked == true ? Loc.Get("role_checked") : Checked == false ? Loc.Get("role_unchecked") : Loc.Get("role_toggle"));
                    break;
                case ItemKind.Field: role = Loc.Get("role_edit"); break;
                case ItemKind.Slider: role = Loc.Get("role_slider"); break;
                case ItemKind.Link: role = Loc.Get("role_link"); break;
                case ItemKind.Heading: role = Loc.Get("role_heading"); break;
                case ItemKind.Row: role = Checked == true ? Loc.Get("role_radio_on") : null; break;
                default: role = null; break;
            }
            string s = Label ?? "";
            if (!string.IsNullOrEmpty(Value)) s = TextUtil.Join(s, Value);
            s = role == null ? s : TextUtil.Join(s, role);
            if (Node != null && !Node.Enabled && Actionable) s = TextUtil.Join(s, Loc.Get("unavailable"));
            return s;
        }
    }
}
