using System;
using Godot;

namespace DarkestUnderworlds.Access
{
    internal enum ItemKind
    {
        Text,
        Button,
        Check,
        Radio,
        Slider,
        Menu,
        Edit,
        Tab,
        Card,
        Person,
    }

    /// <summary>
    /// One stop for Up/Down on a screen: a piece of text or a control. A control item points at
    /// the game's own Control, which gets the game's focus when the cursor lands on it, so
    /// Enter, Space and the arrow keys act on it exactly as the game intends.
    /// </summary>
    internal sealed class Item
    {
        public ItemKind Kind;

        /// <summary>Fixed label; ignored when Live is set.</summary>
        public string Text = "";

        /// <summary>Label computed when spoken (for things whose state changes).</summary>
        public Func<string> Live;

        /// <summary>The game control this stands for (focus and activation), or null for text.</summary>
        public Control Target;

        /// <summary>The node the item was made from; identifies the item across rebuilds.</summary>
        public Node Source;

        /// <summary>Enter on an item without a focusable Target (or one marked NoFocus).</summary>
        public Action Activate;

        /// <summary>
        /// Reaching or pressing this item must leave the game's focus where it is (the game
        /// closes some popups as soon as the control that opened them loses the focus);
        /// Enter runs Activate instead.
        /// </summary>
        public bool NoFocus;

        /// <summary>D: more about this item.</summary>
        public Func<string> Detail;

        /// <summary>Section name for Page Up / Page Down jumps.</summary>
        public string Group;

        /// <summary>Leave out of F5's whole-screen reading (e.g. long history).</summary>
        public bool SkipInReadAll;

        public string Label => Live != null ? Live() : Text;

        public bool Disabled => Target is BaseButton b && NodeUtil.Valid(b) && b.Disabled;

        /// <summary>What the player hears for this item: label, role, state.</summary>
        public string Speak()
        {
            string label = Label;
            string role = Role();
            return TextUtil.Join(label, role);
        }

        private string Role()
        {
            // Live labels carry their own state words (selected, chosen, unavailable...).
            if (Live != null && Kind != ItemKind.Slider && Kind != ItemKind.Check && Kind != ItemKind.Radio)
                return "";
            switch (Kind)
            {
                case ItemKind.Button:
                    return Disabled ? "button, unavailable" : "button";
                case ItemKind.Check:
                    return TextUtil.Join("check box", Target is BaseButton cb && cb.ButtonPressed ? "checked" : "not checked",
                        Disabled ? "unavailable" : "");
                case ItemKind.Radio:
                    return TextUtil.Join("radio button", Target is BaseButton rb && rb.ButtonPressed ? "selected" : "not selected",
                        Disabled ? "unavailable" : "");
                case ItemKind.Slider:
                    return Target is Godot.Range r ? "slider, " + FormatValue(r) : "slider";
                case ItemKind.Menu:
                    return TextUtil.Join("menu", Target is OptionButton ob && ob.Selected >= 0 ? ob.GetItemText(ob.Selected) : "",
                        Disabled ? "unavailable" : "");
                case ItemKind.Edit:
                    string text = Target is LineEdit le ? le.Text : Target is TextEdit te ? te.Text : "";
                    return TextUtil.Join(Target is TextEdit ? "multi-line edit" : "edit", string.IsNullOrEmpty(text) ? "blank" : text);
                case ItemKind.Tab:
                    return TextUtil.Join("tab", Target is BaseButton tb && tb.ButtonPressed ? "selected" : "");
                default:
                    return Disabled ? "unavailable" : "";
            }
        }

        public static string FormatValue(Godot.Range r)
        {
            double v = r.Value;
            if (r.MaxValue - r.MinValue == 100 && r.MinValue == 0) return ((int)Math.Round(v)) + " percent";
            return Math.Abs(v - Math.Round(v)) < 0.001 ? ((int)Math.Round(v)).ToString() : v.ToString("0.##");
        }
    }
}
