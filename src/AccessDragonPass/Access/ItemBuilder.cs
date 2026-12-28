using System.Collections.Generic;
using System.Text;
using AccessDragonPass.Game;
using AccessDragonPass.Input;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access
{
    /// <summary>Turns a UI subtree into the focus order the keyboard walks.</summary>
    internal static class ItemBuilder
    {
        private static readonly HashSet<string> ButtonClasses = new HashSet<string>
        {
            "CIwUIButton", "CUIButton", "CTextButton", "CButtonTap", "AdviceButton", "CTouchableImage",
        };

        private static readonly HashSet<string> ToggleClasses = new HashSet<string>
        {
            "CCheckBox", "CIwUICheckbox", "CIwUIRadioButton",
        };

        private static readonly HashSet<string> RowClasses = new HashSet<string>
        {
            "PickListItm", "LoreListItm", "RaidListItm", "DeityListItm", "FortificationListItm", "CIwUITableViewItem",
        };

        public static bool IsButton(UiNode n) => (ButtonClasses.Contains(n.Class) || n.IsButtonLike) && !IsRow(n) && !IsToggle(n);
        public static bool IsToggle(UiNode n) => n.IsCheckbox || ToggleClasses.Contains(n.Class);
        public static bool IsRow(UiNode n) => RowClasses.Contains(n.Class) || n.Class.EndsWith("ListItm") || n.Class == "CPersonModel";
        public static bool IsControl(UiNode n) =>
            IsButton(n) || IsToggle(n) || IsRow(n) || n.Class == "CIwUITextField" || n.Class == "CIwUISlider";

        public static List<Item> Build(UiNode root)
        {
            var items = new List<Item>();
            if (root != null) Walk(root, items);
            return HeaderAdopter.Adopt(RowMerger.Merge(items));
        }

        private static void Walk(UiNode n, List<Item> items)
        {
            if (!n.Shown || n.Class == "TutorialBox" || n.Class == "AdviceButton") return;
            if (n.Class == "ListFilter")
            {
                var f = ListFilterWidget.ToItem(n);
                if (f != null) items.Add(f);
                return;
            }
            if (n.Class == "RingSliderController" || n.Class == "CIwUISlider")
            {
                var sl = SliderWidget.ToItem(n);
                if (sl != null) items.Add(sl);
                return;
            }
            if (n.Class == "AdviceView")
            {
                // The ring's portraits are reached with F3; the advice on show is one line.
                string advice = Advice.Current(n);
                if (advice != null) items.Add(new Item { Node = n, Kind = ItemKind.Text, Label = advice, Key = "advice" });
                return;
            }
            if (n.NameIs("SacredGridLabels") || n.Class == "QuantityLabel")
            {
                // "Cows: 812" pairs, read as one line: "Cows 812, Food 484, ..."
                string line = Quantities(n);
                if (line.Length > 0) items.Add(new Item { Node = n, Kind = ItemKind.Text, Label = line, Key = Key(n) });
                return;
            }
            if (IsControl(n))
            {
                var it = ForControl(n);
                if (it != null) items.Add(it);
                return;
            }
            string text = n.Class == "CDeltaLabel" ? DeltaText(n.Text) : n.Text;
            if (text.Length > 0 && !Labels.IsNoise(n))
                items.Add(new Item { Node = n, Kind = ItemKind.Text, Label = text, Key = Key(n) });
            foreach (var c in n.Children) Walk(c, items);
        }

        /// <summary>
        /// A segmented control (caravan size, exploration speed, clan type):
        /// sibling buttons of which the selected one is drawn opaque and the
        /// rest fully transparent over a shared background.
        /// </summary>
        public static bool? SegmentSelected(UiNode n)
        {
            if (n.Parent == null || !IsButton(n)) return null;
            int opaque = 0, clear = 0, buttons = 0;
            foreach (var s in n.Parent.Children)
            {
                if (!s.Shown || !IsButton(s)) continue;
                buttons++;
                uint a = s.Colour >> 24;
                if (a == 0xFF) opaque++; else if (a == 0) clear++;
            }
            if (buttons >= 2 && opaque > 0 && clear > 0 && opaque + clear == buttons)
                return (n.Colour >> 24) == 0xFF;

            // Segment bars drawn with "Segleft" / "Segleft_" textures: the "_" one is selected.
            bool? state = TextureVariants.IsSelectedVariant(n.UpTexture);
            if (state == null) return null;
            foreach (var s in n.Parent.Children)
                if (s != n && s.Shown && IsButton(s) && TextureVariants.IsSelectedVariant(s.UpTexture) != null)
                    return state;
            return null;
        }

        public static Item ForControl(UiNode n)
        {
            var it = new Item { Node = n, Key = Key(n) };
            bool? segment = SegmentSelected(n);
            if (segment != null) { it.Kind = ItemKind.Toggle; it.Radio = true; it.Checked = segment; }
            else if (IsButton(n)) it.Kind = ItemKind.Button;
            else if (IsToggle(n)) { it.Kind = ItemKind.Toggle; it.Checked = Widgets.IsChecked(n); it.Radio = n.IsRadio; }
            else if (IsRow(n)) { it.Kind = ItemKind.Row; if (n.IsListItm) it.Checked = n.Checked; }
            else if (n.Class == "CIwUITextField") { it.Kind = ItemKind.Field; it.Value = Widgets.FieldText(n); }
            else if (n.Class == "CIwUISlider") { it.Kind = ItemKind.Slider; it.Value = Widgets.SliderValue(n); }
            it.Label = Labels.For(n);
            if (n.Class == "CPersonModel")
            {
                if (!string.IsNullOrEmpty(n.PersonName) && (it.Label ?? "").IndexOf(", age ", System.StringComparison.Ordinal) < 0)
                    it.Label = n.PersonName + " " + it.Label;
                SplitProfile(it);
            }
            if (string.IsNullOrEmpty(it.Label) && it.Kind == ItemKind.Button) return null; // decoration hot-spot
            it.Activate = it.Kind == ItemKind.Toggle ? (System.Action)(() => Actions.Toggle(n)) : () => Actions.Click(n);
            return it;
        }

        public static string Key(UiNode n) => n.Addr.ToString("X8");

        private static readonly System.Text.RegularExpressions.Regex BareSign =
            new System.Text.RegularExpressions.Regex(@"^(.*?)\s*([+]+|[-−]+)$");

        /// <summary>"Mood +" -> "Mood up", "Mood --" -> "Mood down a lot"; "Magic +10" stays as it is.</summary>
        public static string DeltaText(string text)
        {
            var m = BareSign.Match(text ?? "");
            if (!m.Success || m.Groups[1].Value.Length == 0) return text;
            bool up = m.Groups[2].Value[0] == '+';
            string dir = Loc.Get(up ? "delta_up" : "delta_down");
            if (m.Groups[2].Value.Length > 1) dir = Loc.Get("delta_a_lot", dir);
            return m.Groups[1].Value + " " + dir;
        }

        /// <summary>"Leikan, age 49 Animals: Good ..." -> label "Leikan, age 49", detail the whole profile.</summary>
        private static void SplitProfile(Item it)
        {
            string full = it.Label ?? "";
            var m = System.Text.RegularExpressions.Regex.Match(full, @"^(.+?, age \d+)\s*(.*)$");
            if (!m.Success) return;
            it.Detail = full;
            string rest = m.Groups[2].Value;
            // Keep the god in the short form: it says a lot about the person.
            var god = System.Text.RegularExpressions.Regex.Match(rest, @"Worships: (.+)$");
            it.Label = god.Success ? m.Groups[1].Value + ", " + god.Groups[1].Value : m.Groups[1].Value;
        }

        /// <summary>QuantityLabel pairs ("Cows:" "812") under <paramref name="n"/> as "Cows 812, Food 484".</summary>
        public static string Quantities(UiNode n)
        {
            var parts = new List<string>();
            void Add(UiNode q)
            {
                if (!q.Shown) return;
                string t = q.AllText().Replace(":.", "").Replace(": ", " ");
                if (t.Length > 0) parts.Add(t);
            }
            if (n.Class == "QuantityLabel") Add(n);
            else foreach (var c in n.Children) if (c.Class == "QuantityLabel") Add(c);
            return string.Join(", ", parts);
        }

        /// <summary>All text inside a control (a button's own caption plus any labels drawn on it).</summary>
        public static string InnerText(UiNode n)
        {
            var sb = new StringBuilder();
            Gather(n, sb);
            return TextUtil.ForSpeech(sb.ToString());
        }

        private static void Gather(UiNode n, StringBuilder sb)
        {
            if (!n.Shown) return;
            if (!string.IsNullOrWhiteSpace(n.Caption))
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(n.Caption);
            }
            foreach (var c in n.Children) Gather(c, sb);
        }
    }

    /// <summary>Doing things to elements.</summary>
    internal static class Actions
    {
        /// <summary>
        /// Press an element. Buttons (and every class derived from
        /// CIwUIButton: list rows, advice buttons...) are pressed from the game
        /// thread with CIwUIButton::SetPressed, the same path a real click
        /// takes; that works wherever the button is, including inside scroll
        /// views that swallow synthetic mouse clicks. Anything else gets a
        /// mouse click at its centre.
        /// </summary>
        public static void Click(UiNode n)
        {
            if (n == null) return;
            if (n.IsListItm && GameCalls.TapListItem(n.Addr)) return;
            if (n.Class == "CPersonModel" && GameCalls.TapPerson(n.Addr)) return;
            if (n.IsButtonLike && GameCalls.PressButton(n.Addr)) return;
            if (n.Class == "CIwUITextField" && GameCalls.PressTextField(n.Addr)) return;
            WindowHook.Click(n.CenterX, n.CenterY, ModThread.RootW, ModThread.RootH);
        }

        /// <summary>Tick or untick a checkbox; a radio button only ever gets selected.</summary>
        public static void Toggle(UiNode n)
        {
            if (n == null) return;
            if (!n.IsCheckbox) { Click(n); return; }
            bool want = n.IsRadio ? true : n.Checked != true;
            if (n.IsRadio && n.Checked == true) return;
            if (!GameCalls.SetChecked(n.Addr, want)) Click(n);
        }
    }
}
