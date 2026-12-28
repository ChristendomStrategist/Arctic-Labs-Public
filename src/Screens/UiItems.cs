using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AccessibleOperatorII
{
    /// <summary>
    /// Turns a live uGUI subtree into screen items: every visible Selectable
    /// (and optionally free-standing text) in reading order, with role-aware
    /// labels and actions. Handles legacy and TextMeshPro controls.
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
                if (DeadCityDelete(s) || SaveProgressBar(s)) continue;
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
                foreach (var t in Ui.TextComps(root))
                {
                    if (!t.enabled || !Ui.Visible(t.gameObject)) continue;
                    if (t.GetComponentInParent<Selectable>() != null) continue;
                    if (skip != null && skip(t.gameObject)) continue;
                    if (InControlRow(t)) continue;
                    string s = Ui.Text(t);
                    if (s.Length == 0) continue;
                    var rt = t.transform as RectTransform;
                    if (rt == null || !Ui.OnScreen(rt)) continue;
                    var tt = t;
                    entries.Add(new KeyValuePair<Rect, Item>(Ui.ScreenRect(rt), new Item(t, () => Ui.Text(tt)) { Go = t.gameObject }));
                }
            }
            return entries;
        }

        public static Item ForSelectable(Selectable s)
        {
            if (s is Toggle) return ForToggle((Toggle)s);
            if (s is Slider) return ForSlider((Slider)s);
            if (s is InputField) return ForInput((InputField)s);
            if (s is TMP_InputField) return ForInput((TMP_InputField)s);
            if (s is Dropdown) return ForDropdown((Dropdown)s);
            if (s is TMP_Dropdown) return ForDropdown((TMP_Dropdown)s);
            var go = s.gameObject;
            return new Item(s, () => Speech.Join(LabelOf(s), s.IsInteractable() ? "" : "unavailable"), () =>
            {
                if (!s.IsInteractable()) { Speech.Say("unavailable"); return; }
                Ui.Click(go);
            }) { Go = go };
        }

        /// <summary>
        /// A button without text of its own that is the only control in its row
        /// (a background image under a name and a description): the row it labels.
        /// </summary>
        public static Transform RowOf(Selectable s)
        {
            var t = s.transform.parent;
            for (int up = 0; up < 2 && t != null; up++, t = t.parent)
            {
                int n = 0;
                foreach (var o in t.GetComponentsInChildren<Selectable>(false))
                    if (o.enabled && !(o is Scrollbar)) n++;
                if (n != 1) return null;
                if (Ui.Texts(t.gameObject).Length > 0) return t;
            }
            return null;
        }

        /// <summary>The text t belongs to a textless control's row (and is read with it).</summary>
        private static bool InControlRow(Graphic t)
        {
            var p = t.transform.parent;
            for (int up = 0; up < 2 && p != null; up++, p = p.parent)
            {
                var sels = p.GetComponentsInChildren<Selectable>(false);
                if (sels.Length == 0) continue;
                if (sels.Length > 1) return false;
                return Ui.Texts(sels[0].gameObject).Length == 0 && RowOf(sels[0]) == p;
            }
            return false;
        }

        /// <summary>Texts under go in reading order.</summary>
        public static string TextsInOrder(GameObject go)
        {
            var entries = new List<KeyValuePair<Rect, string>>();
            var seen = new HashSet<string>();
            foreach (var t in Ui.TextComps(go))
            {
                if (!t.enabled || !Ui.Visible(t.gameObject)) continue;
                string s = Ui.Text(t);
                if (s.Length == 0 || !seen.Add(s)) continue;
                entries.Add(new KeyValuePair<Rect, string>(Ui.ScreenRect((RectTransform)t.transform), s));
            }
            return Speech.Join(Ui.InReadingOrder(entries).ToArray());
        }

        /// <summary>
        /// A free-game city result has a Delete button that only works (and only shows on
        /// hover) for a city already downloaded.
        /// </summary>
        private static bool DeadCityDelete(Selectable s)
        {
            var tag = s.GetComponentInParent<com.jutsugames.operator112.UI.menu.playMenu.CitySuggestionTag>();
            if (tag == null || tag.gameObject == s.gameObject) return false;
            return !Priv.Value(tag, "fromCache", false);
        }

        /// <summary>A saved game's campaign progress bar: its percentage is already in the save's own line.</summary>
        private static bool SaveProgressBar(Selectable s)
        {
            if (!(s is Slider)) return false;
            var tag = s.GetComponentInParent<com.jutsugames.operator112.UI.menu.playMenu.SavedGameTag>();
            return tag != null && s == Priv.Field<Slider>(tag, "progressBar");
        }

        public static string LabelOf(Selectable s)
        {
            var save = s.GetComponentInParent<com.jutsugames.operator112.UI.menu.playMenu.SavedGameTag>();
            if (save != null && s == Priv.Field<Button>(save, "deleteBtn"))
                return Speech.Join("Delete save", Ui.Text(Priv.Field<TMP_Text>(save, "cityName")), Ui.Text(Priv.Field<TMP_Text>(save, "saveDate")));
            var city = s.GetComponentInParent<com.jutsugames.operator112.UI.menu.playMenu.CitySuggestionTag>();
            if (city != null && city.gameObject != s.gameObject)
                return "Delete downloaded " + Ui.Text(city.transform, "InfoPanel/CityName");
            string own = Ui.Texts(s.gameObject);
            if (own.Length > 0) return own;
            var row = RowOf(s);
            if (row != null) return TextsInOrder(row.gameObject);
            // Icon buttons: the game's hover tooltip names them ("Random city").
            var tt = s.GetComponent<com.jutsugames.operator112.UI.common.TooltipTrigger>();
            if (tt != null)
            {
                string tip = Speech.Clean(!string.IsNullOrEmpty(tt.nameText) ? tt.nameText : tt.tooltip != null ? tt.tooltip.text : "");
                if (tip.Length > 0) return tip;
            }
            string near = NearbyLabel(s);
            if (near.Length > 0) return near;
            return Ui.Pretty(s.gameObject.name);
        }

        /// <summary>The closest free text among the selectable's siblings and its parent's siblings.</summary>
        public static string NearbyLabel(Component s)
        {
            var rt = s.transform as RectTransform;
            if (rt == null) return "";
            Rect me = Ui.ScreenRect(rt);
            Graphic best = null;
            float bestD = float.MaxValue;
            var scope = s.transform.parent;
            for (int up = 0; up < 2 && scope != null; up++, scope = scope.parent)
            {
                foreach (var t in Ui.TextComps(scope.gameObject))
                {
                    if (!t.enabled || t.transform.IsChildOf(s.transform)) continue;
                    if (t.GetComponentInParent<Selectable>() != null) continue;
                    if (Ui.Text(t).Length == 0) continue;
                    Rect r = Ui.ScreenRect((RectTransform)t.transform);
                    // Labels sit left of or above their control, or right of it on the same row (checkboxes).
                    bool sameRow = me.center.y >= r.yMin && me.center.y <= r.yMax;
                    if (r.xMin > me.xMax && !sameRow) continue;
                    float d = Vector2.Distance(r.center, me.center);
                    if (d >= bestD || BelongsToOther(r, d, s, scope)) continue;
                    bestD = d; best = t;
                }
                if (best != null) break;
            }
            return best != null && bestD < UnityEngine.Screen.width * 0.4f ? Ui.Text(best) : "";
        }

        /// <summary>
        /// A caption on the same row as another control, and nearer to it, is that control's
        /// ("Starting Month:" beside its drop-down is not the name field's label below).
        /// </summary>
        private static bool BelongsToOther(Rect label, float myDistance, Component me, Transform scope)
        {
            foreach (var o in scope.GetComponentsInChildren<Selectable>(false))
            {
                if (o.gameObject == me.gameObject || o is Scrollbar || !Ui.Visible(o.gameObject)) continue;
                var ort = o.transform as RectTransform;
                if (ort == null) continue;
                Rect r = Ui.ScreenRect(ort);
                bool sameRow = r.center.y >= label.yMin && r.center.y <= label.yMax || label.center.y >= r.yMin && label.center.y <= r.yMax;
                if (!sameRow) continue;
                // The caption just left of a control on its row is that control's.
                bool rightOfLabel = r.center.x > label.center.x && r.xMin - label.xMax < UnityEngine.Screen.width * 0.15f;
                if (rightOfLabel || Vector2.Distance(r.center, label.center) < myDistance) return true;
            }
            return false;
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
            // A caption that shows the value itself ("Incidents Multiplier: x1.00") says it better than a percentage.
            Func<bool> captioned = () => System.Text.RegularExpressions.Regex.IsMatch(LabelOf(s), @"\d");
            return new Item(s, () => Speech.Join(LabelOf(s), "slider", captioned() ? "" : SliderValue(s)))
            {
                Go = s.gameObject,
                Adjust = dir =>
                {
                    if (!s.IsInteractable()) return "unavailable";
                    float step = s.wholeNumbers ? 1f : (s.maxValue - s.minValue) / 20f;
                    if (Keys.Shift) step *= 5f;
                    s.value = Mathf.Clamp(s.value + dir * step, s.minValue, s.maxValue);
                    return captioned() ? LabelOf(s) : SliderValue(s);
                }
            };
        }

        private static string OptionsValue(IList<string> options, int value)
        {
            if (options == null || options.Count == 0) return "";
            int v = Mathf.Clamp(value, 0, options.Count - 1);
            return Speech.Clean(options[v]) + ", " + (v + 1) + " of " + options.Count;
        }

        private static Item ForDropdown(Dropdown d)
        {
            Func<int, string> adjust = dir =>
            {
                if (!d.IsInteractable()) return "unavailable";
                int n = d.options.Count;
                if (n == 0) return "empty";
                d.value = (d.value + dir + n) % n;
                return OptionsValue(d.options.Select(o => o.text).ToList(), d.value);
            };
            return new Item(d, () => Speech.Join(NearbyLabel(d), "combo box", OptionsValue(d.options.Select(o => o.text).ToList(), d.value)), () => Speech.Say(adjust(1)))
            {
                Go = d.gameObject,
                Adjust = adjust
            };
        }

        private static Item ForDropdown(TMP_Dropdown d)
        {
            Func<int, string> adjust = dir =>
            {
                if (!d.IsInteractable()) return "unavailable";
                int n = d.options.Count;
                if (n == 0) return "empty";
                d.value = (d.value + dir + n) % n;
                return OptionsValue(d.options.Select(o => o.text).ToList(), d.value);
            };
            return new Item(d, () => Speech.Join(NearbyLabel(d), "combo box", OptionsValue(d.options.Select(o => o.text).ToList(), d.value)), () => Speech.Say(adjust(1)))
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
                string label = f.placeholder != null ? Ui.Text(f.placeholder).TrimEnd('.', ' ') : "";
                if (label.Length == 0) label = NearbyLabel(f);
                return Speech.Join(label, "edit", f.text.Length > 0 ? f.text : "blank");
            }, () => TextEntry.Begin(f)) { Go = f.gameObject };
        }

        private static Item ForInput(TMP_InputField f)
        {
            return new Item(f, () =>
            {
                string label = f.placeholder != null ? Ui.Text(f.placeholder).TrimEnd('.', ' ') : "";
                if (label.Length == 0) label = NearbyLabel(f);
                return Speech.Join(label, "edit", f.text.Length > 0 ? f.text : "blank");
            }, () => TextEntry.Begin(f)) { Go = f.gameObject };
        }
    }
}
