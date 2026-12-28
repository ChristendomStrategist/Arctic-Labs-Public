using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace AccessibleOperator
{
    /// <summary>
    /// Turns a live uGUI subtree into screen items: every visible Selectable
    /// (and optionally free-standing Text) in reading order, with role-aware
    /// labels and actions.
    /// </summary>
    internal static class UiItems
    {
        public static void Collect(GameObject root, List<Item> items, bool texts = false, Func<GameObject, bool> skip = null)
        {
            items.AddRange(Ui.InReadingOrder(Entries(root, texts, skip)));
        }

        /// <summary>The items with their screen rectangles, unsorted, so a screen can add its own before ordering.</summary>
        public static List<KeyValuePair<Rect, Item>> Entries(GameObject root, bool texts = false, Func<GameObject, bool> skip = null)
        {
            var entries = new List<KeyValuePair<Rect, Item>>();
            if (!Ui.Visible(root)) return entries;
            var sels = root.GetComponentsInChildren<Selectable>(false);
            foreach (var s in sels)
            {
                if (!s.enabled || !Ui.Visible(s.gameObject)) continue;
                if (s is Scrollbar) continue;
                if (skip != null && skip(s.gameObject)) continue;
                // A Selectable inside another one (e.g. a toggle inside a button row) is part of it.
                var rt = s.transform as RectTransform;
                if (rt == null) continue;
                // Some toggles are a zero-width holder around their visible box; use the box.
                var r = Ui.ScreenRect(rt);
                if ((r.width <= 1f || r.height <= 1f) && s.targetGraphic != null) rt = s.targetGraphic.rectTransform;
                if (!Ui.OnScreen(rt)) continue;
                var it = ForSelectable(s);
                if (it != null) entries.Add(new KeyValuePair<Rect, Item>(Ui.ScreenRect(rt), it));
            }
            if (texts)
            {
                foreach (var t in root.GetComponentsInChildren<Text>(false))
                {
                    if (!t.enabled || !Ui.Visible(t.gameObject)) continue;
                    if (t.GetComponentInParent<Selectable>() != null) continue;
                    if (skip != null && skip(t.gameObject)) continue;
                    string s = Speech.Clean(t.text);
                    if (s.Length == 0) continue;
                    var rt = t.transform as RectTransform;
                    if (rt == null || !Ui.OnScreen(rt)) continue;
                    var tt = t;
                    entries.Add(new KeyValuePair<Rect, Item>(Ui.ScreenRect(rt), new Item(t, () => Speech.Clean(tt.text)) { Go = t.gameObject }));
                }
            }
            return entries;
        }

        public static Item ForSelectable(Selectable s)
        {
            if (s is Toggle) return ForToggle((Toggle)s);
            if (s is Slider) return ForSlider((Slider)s);
            if (s is InputField) return ForInput((InputField)s);
            if (s is Dropdown) return ForDropdown((Dropdown)s);
            var go = s.gameObject;
            return new Item(s, () => Speech.Join(LabelOf(s), s.IsInteractable() ? "" : "unavailable"), () =>
            {
                if (!s.IsInteractable()) { Speech.Say("unavailable"); return; }
                Ui.Click(go);
            }) { Go = go };
        }

        public static string LabelOf(Selectable s)
        {
            string own = Ui.Texts(s.gameObject);
            if (own.Length > 0) return own;
            string near = NearbyLabel(s);
            if (near.Length > 0) return near;
            return Ui.Pretty(s.gameObject.name);
        }

        /// <summary>The closest free Text among the selectable's siblings and its parent's siblings.</summary>
        public static string NearbyLabel(Component s)
        {
            var rt = s.transform as RectTransform;
            if (rt == null) return "";
            Rect me = Ui.ScreenRect(rt);
            Text best = null;
            float bestD = float.MaxValue;
            var scope = s.transform.parent;
            for (int up = 0; up < 2 && scope != null; up++, scope = scope.parent)
            {
                foreach (var t in scope.GetComponentsInChildren<Text>(false))
                {
                    if (!t.enabled || t.transform.IsChildOf(s.transform)) continue;
                    if (t.GetComponentInParent<Selectable>() != null) continue;
                    if (Speech.Clean(t.text).Length == 0) continue;
                    Rect r = Ui.ScreenRect((RectTransform)t.transform);
                    // Labels sit left of or above their control, or right of it on the same row (checkboxes).
                    bool sameRow = me.center.y >= r.yMin && me.center.y <= r.yMax;
                    if (r.xMin > me.xMax && !sameRow) continue;
                    float d = Vector2.Distance(r.center, me.center);
                    if (d < bestD) { bestD = d; best = t; }
                }
                if (best != null) break;
            }
            return best != null && bestD < UnityEngine.Screen.width * 0.4f ? Speech.Clean(best.text) : "";
        }

        private static Item ForToggle(Toggle t)
        {
            bool tab = t.group != null;
            return new Item(t, () =>
            {
                string state = tab ? (t.isOn ? "selected" : "") : (t.isOn ? "checked" : "not checked");
                return Speech.Join(LabelOf(t), tab ? "tab" : "checkbox", state, t.IsInteractable() ? "" : "unavailable");
            }, () =>
            {
                if (!t.IsInteractable()) { Speech.Say("unavailable"); return; }
                if (tab && t.isOn) { Speech.Say("selected"); return; }
                Ui.Click(t.gameObject);
                Speech.Say(tab ? "selected" : (t.isOn ? "checked" : "not checked"));
            }) { Go = t.gameObject };
        }

        public static string SliderValue(Slider s)
        {
            // Fractional sliders (volume in decibels, 0..1 amounts) read as a share of their range.
            if (s.wholeNumbers) return ((int)s.value).ToString();
            float range = s.maxValue - s.minValue;
            if (range <= 0f) return s.value.ToString("0.##");
            return Mathf.RoundToInt((s.value - s.minValue) / range * 100f) + " percent";
        }

        private static Item ForSlider(Slider s)
        {
            return new Item(s, () => Speech.Join(LabelOf(s), "slider", SliderValue(s)))
            {
                Go = s.gameObject,
                Adjust = dir =>
                {
                    if (!s.IsInteractable()) return "unavailable";
                    float step = s.wholeNumbers ? 1f : (s.maxValue - s.minValue) / 20f;
                    if (Keys.Shift) step *= 5f;
                    s.value = Mathf.Clamp(s.value + dir * step, s.minValue, s.maxValue);
                    return SliderValue(s);
                }
            };
        }

        private static string DropdownValue(Dropdown d)
        {
            if (d.options == null || d.options.Count == 0) return "";
            int v = Mathf.Clamp(d.value, 0, d.options.Count - 1);
            return d.options[v].text + ", " + (v + 1) + " of " + d.options.Count;
        }

        private static Item ForDropdown(Dropdown d)
        {
            Func<int, string> adjust = dir =>
            {
                if (!d.IsInteractable()) return "unavailable";
                int n = d.options.Count;
                if (n == 0) return "empty";
                d.value = (d.value + dir + n) % n;
                return DropdownValue(d);
            };
            return new Item(d, () => Speech.Join(NearbyLabel(d), "combo box", DropdownValue(d)), () => Speech.Say(adjust(1)))
            {
                Go = d.gameObject,
                Adjust = adjust
            };
        }

        private static Item ForInput(InputField f)
        {
            return new Item(f, () =>
            {
                // The placeholder ("Input city name...") names the field better than whatever text is nearest.
                string label = f.placeholder is Text ? Speech.Clean(((Text)f.placeholder).text).TrimEnd('.', ' ') : "";
                if (label.Length == 0) label = NearbyLabel(f);
                return Speech.Join(label, "edit", f.text.Length > 0 ? f.text : "blank");
            }, () => TextEntry.Begin(f)) { Go = f.gameObject };
        }
    }
}
