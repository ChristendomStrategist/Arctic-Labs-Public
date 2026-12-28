using System;
using System.Collections.Generic;
using System.Text;
using Skyless.Assets.Code.Skyless.UI.Presenters.Generic.Forms;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DarkestSkies
{
    /// <summary>
    /// Turns a piece of the game's UI into screen items: a depth-first walk in
    /// hierarchy order (the game lays its panels out with layout groups, so this
    /// is reading order), recognising whole widgets (choice cyclers, sliders,
    /// toggles, buttons) so their parts are not read as separate lines, and
    /// keeping every other visible text as a line of its own.
    /// </summary>
    internal static class Scan
    {
        /// <summary>Subtrees that are never content: gamepad glyph bars, decoration.</summary>
        private static readonly HashSet<string> SkipNames = new HashSet<string>
        {
            "ControllerPrompts", "RightHandHeaderPrompts", "Tooltip-container", "HighlightIndicator",
            "TMP SubMeshUI",
        };

        public static List<Item> Build(Transform root, bool includeDisabled = true)
        {
            var items = new List<Item>();
            if (root == null) return items;
            Walk(root, items, includeDisabled);
            AbsorbCaptions(items);
            return items;
        }

        public static void Walk(Transform t, List<Item> items, bool includeDisabled)
        {
            var go = t.gameObject;
            if (!go.activeInHierarchy) return;
            if (SkipNames.Contains(go.name)) return;
            var cg = U.Get<CanvasGroup>(go);
            if (cg != null && cg.enabled && cg.alpha <= 0.01f && !GameLabels.ShownOnHover(t)) return;

            if (Widget(t, items, includeDisabled)) return;

            var raw = Ui.Raw(go);
            if (raw != null)
            {
                var g = U.Get<Graphic>(go);
                if (g == null || g.enabled)
                {
                    string s = Speech.Clean(raw);
                    s = GameLabels.ForText(go, s) ?? s;
                    if (s.Length > 0 && !Decoration(s))
                        items.Add(new Item { Label = s, Role = Role.Text, Root = t, Go = go, Id = "t:" + Ui.IdPath(t, 3) + ":" + Short(s) });
                }
            }
            for (int i = 0; i < t.childCount; i++)
                Walk(t.GetChild(i), items, includeDisabled);
        }

        private static string Short(string s) { return s.Length > 40 ? s.Substring(0, 40) : s; }

        /// <summary>Ornaments the game writes as text ("- OR -").</summary>
        private static bool Decoration(string s)
        {
            if (System.Text.RegularExpressions.Regex.IsMatch(s, @"^\W*or\W*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) return true;
            foreach (char c in s) if (char.IsLetterOrDigit(c)) return false;
            return true;
        }

        /// <summary>Adds the widget rooted at t, if any. True when t was a widget (its subtree is used up).</summary>
        private static bool Widget(Transform t, List<Item> items, bool includeDisabled)
        {
            var go = t.gameObject;

            var row = U.Get<Skyless.Assets.Code.Skyless.UI.Presenters.Shops.AvailabilityPresenter>(go);
            if (row != null) { items.Add(ShopRow(row, t)); return true; }

            var cyc = U.Get<TMPCyclerField>(go);
            if (cyc != null)
            {
                var c = cyc;
                items.Add(new Item
                {
                    Label = c.Title != null ? Speech.Clean(c.Title.text) : "",
                    Role = Role.Choice,
                    State = () => c.Label != null ? Speech.Clean(c.Label.text) : "",
                    OnAdjust = d => { var b = d < 0 ? c.LeftArrow : c.RightArrow; if (b != null) Ui.Click(b.gameObject); },
                    OnActivate = () => { if (c.RightArrow != null) Ui.Click(c.RightArrow.gameObject); },
                    Go = go, Root = t, Id = "cyc:" + Ui.IdPath(t) + ":" + (c.Title != null ? c.Title.text : ""),
                });
                return true;
            }

            var cyc2 = U.Get<CyclerField>(go);
            if (cyc2 != null)
            {
                var c = cyc2;
                items.Add(new Item
                {
                    Label = "",
                    Role = Role.Choice,
                    State = () => c.Label != null ? Speech.Clean(c.Label.text) : "",
                    OnAdjust = d => { var b = d < 0 ? c.LeftArrow : c.RightArrow; if (b != null) Ui.Click(b.gameObject); },
                    OnActivate = () => { if (c.RightArrow != null) Ui.Click(c.RightArrow.gameObject); },
                    Go = go, Root = t, Id = "cyc2:" + Ui.IdPath(t),
                });
                return true;
            }

            var sf = U.Get<SliderFieldPresenter>(go);
            if (sf != null && sf.Slider != null)
            {
                items.Add(SliderItem(sf.Slider, sf.Label != null ? Speech.Clean(sf.Label.text) : "", t));
                return true;
            }

            var tf = U.Get<ToggleField>(go);
            if (tf != null && tf.Toggle != null)
            {
                items.Add(ToggleItem(tf.Toggle, tf.Label != null ? Speech.Clean(tf.Label.text) : "", t));
                return true;
            }

            var df = U.Get<DropdownField>(go);
            if (df != null && df.Dropdown != null)
            {
                items.Add(DropdownItem(df.Dropdown, df.Label != null ? Speech.Clean(df.Label.text) : "", t));
                return true;
            }

            var sel = U.Get<Selectable>(go);
            if (sel == null || !sel.enabled) return false;
            if (sel.TryCast<Scrollbar>() != null) return true;   // mouse-only; scrolling follows the cursor
            bool usable = sel.IsInteractable();
            if (!usable && !includeDisabled) return true;

            var slider = sel.TryCast<Slider>();
            if (slider != null) { items.Add(SliderItem(slider, Ui.JoinedTexts(t), t)); return true; }
            var toggle = sel.TryCast<Toggle>();
            if (toggle != null) { items.Add(ToggleItem(toggle, Ui.JoinedTexts(t), t)); return true; }
            var dd = sel.TryCast<Dropdown>();
            if (dd != null) { items.Add(DropdownItem(dd, "", t)); return true; }
            var tdd = sel.TryCast<TMP_Dropdown>();
            if (tdd != null)
            {
                var d = tdd;
                items.Add(new Item
                {
                    Label = "", Role = Role.Dropdown, Go = go, Root = t, Id = "tdd:" + Ui.IdPath(t),
                    State = () => d.value >= 0 && d.value < d.options.Count ? Speech.Clean(d.options[d.value].text) : "",
                    OnAdjust = k => { int n = d.options.Count; if (n > 0) d.value = Math.Max(0, Math.Min(n - 1, d.value + k)); },
                    OnActivate = () => { int n = d.options.Count; if (n > 0) d.value = (d.value + 1) % n; },
                });
                return true;
            }
            var tin = sel.TryCast<TMP_InputField>();
            if (tin != null)
            {
                var f = tin;
                items.Add(new Item
                {
                    Label = Speech.Clean(f.placeholder != null ? Ui.Raw(f.placeholder.gameObject) : ""),
                    Role = Role.Edit, Go = go, Root = t, Id = "tin:" + Ui.IdPath(t),
                    State = () => f.text,
                    OnActivate = () => TextEntry.Begin(f),
                });
                return true;
            }
            var inp = sel.TryCast<InputField>();
            if (inp != null)
            {
                var f = inp;
                items.Add(new Item
                {
                    Label = Speech.Clean(f.placeholder != null ? Ui.Raw(f.placeholder.gameObject) : ""),
                    Role = Role.Edit, Go = go, Root = t, Id = "inp:" + Ui.IdPath(t),
                    State = () => f.text,
                    OnActivate = () => { f.ActivateInputField(); f.Select(); },
                });
                return true;
            }

            // A button, or any other selectable: one control named by the text inside it,
            // unless the game draws its meaning as a picture (see GameLabels).
            string label = GameLabels.For(go) ?? Ui.JoinedTexts(t);
            if (label == GameLabels.Skip) return false;
            // Tabs mark the picked one with a picture ("BuySelected", "SelectedIcon").
            if (label.Length > 0 && Picked(t)) label += ", selected";
            if (label.Length == 0)
            {
                // A text-less control the player cannot use and cannot see the purpose of is noise.
                if (!usable) return true;
                label = Ui.Humanize(go.name);
                // An "Icon" inside an object named for what it shows ("Iron", "Hearts"): use that name.
                var up = t.parent;
                for (int i = 0; i < 2 && up != null && GenericNames.Contains(label); i++, up = up.parent)
                {
                    string pn = Ui.Humanize(up.name);
                    if (pn.Length > 0 && !GenericNames.Contains(pn)) label = pn;
                }
            }
            var button = new Item
            {
                Label = label, Role = Role.Button, Go = go, Root = t, Disabled = !usable,
                // A tab's state is not part of its identity: the cursor stays on it when it is picked.
                Id = "b:" + Ui.IdPath(t, 3) + ":" + Short(label.EndsWith(", selected") ? label.Substring(0, label.Length - 10) : label),
            };
            try { Story.Choice(button); } catch (Exception e) { Log.Error("story choice", e); }
            items.Add(button);
            return true;
        }

        /// <summary>
        /// One line of a shop: the good, how many to buy or sell (Left/Right, Enter adds one),
        /// then its price and how many the locomotive holds. Space reads the good's tooltip.
        /// </summary>
        private static Item ShopRow(Skyless.Assets.Code.Skyless.UI.Presenters.Shops.AvailabilityPresenter r, Transform t)
        {
            Func<bool> selling = () =>
            {
                var b = r.MoreSellButton;
                return b != null && b.gameObject.activeInHierarchy;
            };
            Func<Text, string> num = x =>
            {
                string v = x != null ? x.text.Trim().TrimStart('/') : "";
                int n; return int.TryParse(v, out n) ? n.ToString() : v;
            };
            Func<TMP_Text, string> tnum = x =>
            {
                string v = x != null ? Speech.Clean(x.text) : "";
                int n; return int.TryParse(v, out n) ? n.ToString() : v;
            };
            string name = r.Title != null ? Speech.Clean(r.Title.text) : "";
            bool contraband = r.ContrabandIcon != null && r.ContrabandIcon.gameObject.activeInHierarchy;
            bool sell = selling();
            string price = tnum(sell ? r.SovereignSellPrice : r.SovereignBuyCost);
            string owned = tnum(r.QuantityPlayerOwnsText);
            if (sell && r.QuantityPlayerOwnsWhenSellingText != null) owned = num(r.QuantityPlayerOwnsWhenSellingText);
            var desc = new List<string>();
            if (price.Length > 0) desc.Add((sell ? "Sells for " : "Costs ") + price + " sovereigns each");
            if (owned.Length > 0) desc.Add("you have " + owned);
            if (contraband) desc.Add("contraband");
            var icon = r.Icon != null ? r.Icon.gameObject : go(t);
            return new Item
            {
                Label = name,
                Role = Role.Spin,
                State = () => (selling() ? "sell " + num(r.QuantityOfItemsWhenSelling) : "buy " + num(r.QuantityOfItemsWhenBuying)),
                Description = Speech.Sentences(desc),
                OnAdjust = d =>
                {
                    bool s2 = selling();
                    var b = d < 0 ? (s2 ? r.LessSellButton : r.LessButton) : (s2 ? r.MoreSellButton : r.MoreButton);
                    if (b != null) Ui.Click(b.gameObject);
                },
                OnActivate = () =>
                {
                    var b = selling() ? r.MoreSellButton : r.MoreButton;
                    if (b != null) Ui.Click(b.gameObject);
                    Later.Run(() => Speech.Say(selling() ? "sell " + num(r.QuantityOfItemsWhenSelling) : "buy " + num(r.QuantityOfItemsWhenBuying)), 2, "shop add");
                },
                Go = icon, Root = t, Id = "shop:" + Ui.IdPath(t, 2) + ":" + Short(name),
            };
        }

        private static GameObject go(Transform t) { return t.gameObject; }

        private static bool Picked(Transform t)
        {
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                string n = c.name;
                if (n.Contains("Selected") && n != "SelectedObjGlow" && c.gameObject.activeSelf) return true;
            }
            return false;
        }

        private static readonly HashSet<string> GenericNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Icon", "Image", "Button", "Background", "Bg", "Frame", "Holder", "Container", "Content", "Item", "Slot", "Panel",
        };

        public static Item SliderItem(Slider s, string label, Transform t)
        {
            return new Item
            {
                // The game writes the value into the caption ("Music Volume (50%)"); the state says it already.
                Label = System.Text.RegularExpressions.Regex.Replace(label, @"\s*\(\d+%\)", ""),
                Role = Role.Slider, Go = s.gameObject, Root = t, Id = "sl:" + Ui.IdPath(t),
                Disabled = !s.IsInteractable(),
                State = () => { string st; Ui.Role(s, out st); return st; },
                OnAdjust = d =>
                {
                    float step = s.wholeNumbers ? 1f : (s.maxValue - s.minValue) / 20f;
                    if (Keys.Shift) step *= 5;
                    s.value = Mathf.Clamp(s.value + d * step, s.minValue, s.maxValue);
                },
                OnActivate = () => { },
            };
        }

        public static Item ToggleItem(Toggle tg, string label, Transform t)
        {
            return new Item
            {
                Label = label, Role = Role.Toggle, Go = tg.gameObject, Root = t, Id = "tg:" + Ui.IdPath(t),
                Disabled = !tg.IsInteractable(),
                State = () => tg.isOn ? "checked" : "not checked",
            };
        }

        public static Item DropdownItem(Dropdown d, string label, Transform t)
        {
            return new Item
            {
                Label = label, Role = Role.Dropdown, Go = d.gameObject, Root = t, Id = "dd:" + Ui.IdPath(t),
                Disabled = !d.IsInteractable(),
                State = () => d.value >= 0 && d.value < d.options.Count ? Speech.Clean(d.options[d.value].text) : "",
                OnAdjust = k => { int n = d.options.Count; if (n > 0) d.value = Math.Max(0, Math.Min(n - 1, d.value + k)); },
                OnActivate = () => { int n = d.options.Count; if (n > 0) d.value = (d.value + 1) % n; },
            };
        }

        /// <summary>
        /// A control alone in its parent with short texts beside it (a cycler and its
        /// explanation, a campaign button and the line under it): those texts become
        /// the control's description instead of separate lines.
        /// </summary>
        private static void AbsorbCaptions(List<Item> items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                var c = items[i];
                if (!c.IsControl || c.Root == null) continue;
                // A panel's close button sits beside the panel's title; the title is not its caption.
                if (c.Label == "Close") continue;
                var parent = c.Root.parent;
                if (parent == null) continue;
                var mates = new List<Item>();
                bool alone = true;
                int len = 0;
                foreach (var o in items)
                {
                    if (o == c || o.Root == null) continue;
                    if (!o.Root.IsChildOf(parent)) continue;
                    if (o.IsControl) { alone = false; break; }
                    mates.Add(o);
                    len += o.Label.Length;
                }
                if (!alone || mates.Count == 0 || len > 400) continue;
                var sb = new StringBuilder();
                foreach (var m in mates)
                {
                    if (m.Label == c.Label) continue;
                    if (sb.Length > 0) sb.Append(' ');
                    sb.Append(Speech.EndSentence(m.Label));
                }
                // A cycler without a title of its own takes its first caption as the label.
                if (c.Label.Length == 0 && mates.Count > 0)
                {
                    c.Label = mates[0].Label;
                    sb.Clear();
                    for (int k = 1; k < mates.Count; k++) { if (sb.Length > 0) sb.Append(' '); sb.Append(Speech.EndSentence(mates[k].Label)); }
                }
                c.Description = Speech.Join(c.Description, sb.ToString());
                foreach (var m in mates) items.Remove(m);
                i = items.IndexOf(c);
            }
        }
    }
}
