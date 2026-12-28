using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Godot;

namespace DarkestUnderworlds.Access
{
    /// <summary>
    /// Walks a screen's part of the scene tree in order and turns what is visible into items:
    /// text, the game's own controls, and the game's composite widgets (response buttons, team
    /// portraits, tiles...) as single items.
    /// </summary>
    internal static class ItemCollector
    {
        /// <summary>Nodes (by name) never read: decoration, debug and animation layers.</summary>
        private static readonly HashSet<string> SkipNames = new HashSet<string>
        {
            "Logos", "DLCContainer", "FrameCounter", "Blurrer", "Hexer", "Kaleidoscoper",
            "Canceller", "BookmarkIcon",
        };

        public static List<Item> Collect(Node root, Func<Node, bool> skip = null)
        {
            var items = new List<Item>();
            if (root != null) Walk(root, items, skip, true);
            return items;
        }

        public static void Walk(Node n, List<Item> items, Func<Node, bool> skip, bool isRoot = false)
        {
            if (n == null || n is AccessNode) return;
            if (n is CanvasItem)
            {
                if (!NodeUtil.IsShown(n)) return;
            }
            else if (!isRoot)
            {
                return;
            }
            if (!isRoot && (SkipNames.Contains(n.Name) || (skip != null && skip(n)))) return;
            if (!isRoot && Widgets.TryDescribe(n, items)) return;

            switch (n)
            {
                case BaseButton b:
                    if (IsReachable(b)) items.Add(ControlItem(b));
                    return;
                case Godot.Range r when r is Slider || r is SpinBox:
                    if (IsReachable(r)) items.Add(ControlItem(r));
                    return;
                case LineEdit le:
                    if (IsReachable(le)) items.Add(ControlItem(le));
                    return;
                case TextEdit te:
                    if (IsReachable(te)) items.Add(ControlItem(te));
                    return;
                case RichTextLabel _:
                case Label _:
                    AddText(n, items);
                    return;
                case TextureRect pic when HelpPictures.Describe(pic) is string alt:
                    // Pictures in Help illustrate the rules; say what they show.
                    items.Add(new Item { Kind = ItemKind.Text, Text = alt, Source = pic });
                    return;
                case ScrollBar _:
                    return;
            }

            int count = n.GetChildCount();
            for (int i = 0; i < count; i++) Walk(n.GetChild(i), items, skip);
        }

        /// <summary>Focusable now: not switched off by the game's focus behavior settings.</summary>
        public static bool IsReachable(Control c)
        {
            if (!NodeUtil.Valid(c)) return false;
            if (c.FocusMode == Control.FocusModeEnum.None || c.FocusMode == Control.FocusModeEnum.Accessibility) return false;
            try { return c.GetFocusModeWithOverride() != Control.FocusModeEnum.None; }
            catch { return true; }
        }

        private static void AddText(Node n, List<Item> items)
        {
            if (IsCaption(n)) return;
            string raw = NodeUtil.RawText(n);
            // Plain labels break long names over lines by hand ("Eternal\nCity"); those are spaces.
            if (n is Label && raw != null) raw = raw.Replace("\n", " ");
            string text = TextUtil.ForSpeech(raw);
            if (string.IsNullOrWhiteSpace(text)) return;
            var item = new Item { Kind = ItemKind.Text, Text = text, Source = n };
            // Links (Help's Community topic, the credits) open with a click in the game; Enter here.
            string url = TextUtil.FirstLink(raw);
            if (url != null)
            {
                item.Text = text + ", link";
                item.Activate = () =>
                {
                    Speech.Say("Opening " + url);
                    OS.ShellOpen(url);
                };
            }
            items.Add(item);
        }

        /// <summary>A label whose next visible sibling is an unlabeled control names that control instead.</summary>
        public static bool IsCaption(Node label)
        {
            Control next = NextShownSibling(label);
            if (next == null) return false;
            if (next is Godot.Range || next is OptionButton || next is LineEdit) return true;
            if (next is BaseButton b && string.IsNullOrWhiteSpace(NodeUtil.RawText(b))) return true;
            return false;
        }

        private static Control NextShownSibling(Node n)
        {
            Node parent = n.GetParent();
            if (parent == null) return null;
            for (int i = n.GetIndex() + 1; i < parent.GetChildCount(); i++)
            {
                Node s = parent.GetChild(i);
                if (s is Control c && NodeUtil.IsShown(c))
                {
                    // spacers do not break the pairing
                    if (c.GetType() == typeof(Control) && c.GetChildCount() == 0) continue;
                    return c;
                }
            }
            return null;
        }

        private static Control PreviousShownSibling(Node n)
        {
            Node parent = n.GetParent();
            if (parent == null) return null;
            for (int i = n.GetIndex() - 1; i >= 0; i--)
            {
                Node s = parent.GetChild(i);
                if (s is Control c && NodeUtil.IsShown(c))
                {
                    if (c.GetType() == typeof(Control) && c.GetChildCount() == 0) continue;
                    return c;
                }
            }
            return null;
        }

        public static Item ControlItem(Control c)
        {
            var item = new Item { Target = c, Source = c, Text = NameOf(c) };
            switch (c)
            {
                case CheckBox cb:
                    item.Kind = cb.ButtonGroup != null ? ItemKind.Radio : ItemKind.Check;
                    break;
                case CheckButton _:
                    item.Kind = ItemKind.Check;
                    break;
                case OptionButton _:
                    item.Kind = ItemKind.Menu;
                    break;
                case Godot.Range _:
                    item.Kind = ItemKind.Slider;
                    break;
                case LineEdit _:
                case TextEdit _:
                    item.Kind = ItemKind.Edit;
                    break;
                case BaseButton bb when bb.ToggleMode && bb.ButtonGroup != null:
                    item.Kind = ItemKind.Tab;
                    break;
                default:
                    item.Kind = ItemKind.Button;
                    break;
            }
            string tip = Tip(c);
            if (!string.IsNullOrEmpty(tip) && !string.Equals(tip, item.Text, StringComparison.OrdinalIgnoreCase))
                item.Detail = () => tip;
            return item;
        }

        /// <summary>The best name for a control: its text, its caption label, its tooltip, its node name.</summary>
        public static string NameOf(Control c)
        {
            // A menu's or a text field's own text is its value, not its name.
            bool field = c is LineEdit || c is TextEdit;
            string text = c is OptionButton || field ? "" : NodeUtil.Text(c);
            if (!string.IsNullOrWhiteSpace(text)) return text;
            // Dialog title bars hold the title and a Back or Close button; the title is not its name.
            if (c.GetParent()?.Name == "Title Bar") return Humanize(c.Name);
            Control prev = PreviousShownSibling(c);
            if ((prev is Label || prev is RichTextLabel) && !(c is Button b && !string.IsNullOrWhiteSpace(b.Text)))
            {
                string cap = NodeUtil.Text(prev);
                if (!string.IsNullOrWhiteSpace(cap)) return cap;
            }
            // An empty field's grey hint ("Describe the problem...") names it well.
            string hint = c is LineEdit hl ? hl.PlaceholderText : c is TextEdit ht ? ht.PlaceholderText : null;
            if (!string.IsNullOrWhiteSpace(hint) && hint.Length <= 80) return TextUtil.ForSpeech(GameInfo.Tr(hint));
            string tip = Tip(c);
            if (!string.IsNullOrWhiteSpace(tip) && tip.Length <= 60) return tip;
            return Humanize(c.Name);
        }

        /// <summary>Tooltip text, translated (the game stores many tooltips as translation keys).</summary>
        public static string Tip(Control c)
        {
            string tip = c.TooltipText;
            if (string.IsNullOrWhiteSpace(tip)) return "";
            string tr = GameInfo.Tr(tip);
            return TextUtil.ForSpeech(string.IsNullOrEmpty(tr) ? tip : tr);
        }

        private static readonly Regex CamelSplit = new Regex("(?<=[a-z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", RegexOptions.Compiled);

        public static string Humanize(string nodeName)
        {
            string n = nodeName ?? "";
            foreach (string suffix in new[] { "Button", "Check", "Slider", "Label" })
                if (n.Length > suffix.Length && n.EndsWith(suffix, StringComparison.Ordinal)) n = n.Substring(0, n.Length - suffix.Length);
            n = CamelSplit.Replace(n, " ");
            n = n.Replace('_', ' ').Trim();
            if (n.Length > 1) n = char.ToUpperInvariant(n[0]) + n.Substring(1).ToLowerInvariant();
            return n;
        }
    }
}

