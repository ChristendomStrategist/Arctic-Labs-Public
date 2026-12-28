using System;
using System.Collections.Generic;
using System.Linq;
using TriviaTVI.UE;
using TriviaTVI.Ui;

namespace TriviaTVI.Game
{
    /// <summary>
    /// The game has its own keyboard and gamepad navigation: every screen is a
    /// NavRootWidget, and each player's position in it is a NavFocusPath whose
    /// NavElements run from the screen's outer container down to the focused
    /// NavButton, e.g.
    ///   NavVerticalBox_76 > WBP_OptionsGeneral > ... > LanguageSwitcher > NavButton.
    /// The mod leaves moving around to the game (arrows, Enter, Escape) and only
    /// reads that path: which screen has input, and what is focused in it.
    /// </summary>
    internal static class Focus
    {
        private static List<UObj> _paths = new List<UObj>();
        private static DateTime _pathsAt = DateTime.MinValue;

        /// <summary>The focus path of the keyboard player in the screen that has input, or Null.</summary>
        public static UObj ActivePath()
        {
            if ((DateTime.Now - _pathsAt).TotalMilliseconds > 400)
            {
                _paths = Objects.InstancesOf(Objects.FindClass("NavFocusPath")).Where(p => !Objects.IsTemplate(p)).ToList();
                _pathsAt = DateTime.Now;
            }
            else _paths.RemoveAll(p => !p.IsLive);

            UObj best = UObj.Null;
            int bestScore = int.MinValue;
            foreach (var path in _paths)
            {
                var root = path.Outer;
                if (root.IsNull || !root.IsLive || !Widgets.IsShown(root)) continue;
                bool hasInput;
                try { hasInput = root.Call("HasInput") is bool b && b; }
                catch { continue; }
                if (!hasInput) continue;
                var elems = Elements(path);
                if (elems.Count == 0) continue;
                // The keyboard is player 0; a second local player on a pad has a path of its own.
                int score = root.Int("InputPriority") * 10;
                var player = path.Obj("Player");
                if (!player.IsNull)
                {
                    try { if (Convert.ToInt32(player.Call("GetPlayerControllerID")) == 0) score += 5; } catch { }
                }
                if (score > bestScore) { best = path; bestScore = score; }
            }
            return best;
        }

        public static List<UObj> Elements(UObj path)
        {
            var list = path.ObjArray("NavElements");
            list.RemoveAll(e => e.IsNull || !e.IsLive);
            // An element can be listed twice in a row (a widget and its own interface).
            for (int i = list.Count - 1; i > 0; i--) if (list[i] == list[i - 1]) list.RemoveAt(i);
            return list;
        }

        /// <summary>The user widget the focused button belongs to (an option row, a menu button).</summary>
        public static UObj ItemOf(List<UObj> elems)
        {
            for (int i = elems.Count - 1; i >= 0; i--)
                if (elems[i].IsA(Widgets.UserWidgetClass)) return elems[i];
            return elems.Count > 0 ? elems[elems.Count - 1] : UObj.Null;
        }

        // ---- labels -------------------------------------------------------------------

        /// <summary>The parts spoken for a focused item: its card's texts, its name, its value, its place in a carousel.</summary>
        public static List<string> LabelParts(UObj item, UObj leaf, List<UObj> elems = null)
        {
            var parts = new List<string>();
            // The pages whose texts alone do not say what they mean have their own labels.
            var own = Boards.Label(item, leaf);
            if (own != null)
            {
                parts.AddRange(own.Where(s => !string.IsNullOrEmpty(s)));
                parts.AddRange(Boards.States(item, leaf).Where(s => !parts.Contains(s)));
                if (elems != null)
                {
                    string at = Boards.Position(item, leaf) ?? CarouselPosition(elems) ?? ListPosition(item);
                    if (at != null && !parts.Contains(at)) parts.Add(at);
                }
                return parts;
            }
            string special = Labels.Special(item, leaf);
            if (special != null) parts.Add(special);

            // A button alone on a card (a game mode, an avatar slide) is named by the card.
            var inItem = new HashSet<IntPtr>(TextsIn(item, true).Select(t => t.P));
            foreach (var card in CardsAround(item))
                foreach (var s in StringsOf(TextsIn(card, true).Where(t => !inItem.Contains(t.P))))
                    if (!parts.Contains(s)) parts.Add(s);

            var texts = TextsIn(item, true);
            // Name-like texts first: "Text Language" before its value "English".
            var ordered = texts.OrderBy(t => IsNameText(t) ? 0 : 1).ToList();
            foreach (var s in StringsOf(ordered))
                if (!parts.Contains(s)) parts.Add(s);
            if (parts.Count == 0)
            {
                string fallback = TextUtil.ForSpeech(item.Str("TextContent"));
                if (string.IsNullOrEmpty(fallback)) fallback = TextUtil.ForSpeech(leaf.Str("ToolTipText"));
                if (string.IsNullOrEmpty(fallback)) fallback = MenuName(item);
                parts.Add(fallback);
            }
            var bar = FirstOf(item, "ProgressBar");
            if (!bar.IsNull) parts.Add(Math.Round(bar.Float("Percent") * 100) + " percent");
            parts.AddRange(Boards.States(item, leaf).Where(s => !parts.Contains(s)));
            if (elems != null)
            {
                string pos = Boards.Position(item, leaf) ?? CarouselPosition(elems) ?? ListPosition(item);
                // The desk picker's card shows "1 of 8" itself.
                if (pos != null && !parts.Contains(pos)) parts.Add(pos);
            }
            return parts;
        }

        /// <summary>
        /// User widgets around the item that hold no other control: its card. The
        /// climb stops at a list (a carousel holds several slides of the same class
        /// even when only the middle one shows a button).
        /// </summary>
        private static List<UObj> CardsAround(UObj item)
        {
            var cards = new List<UObj>();
            var child = item;
            for (var o = item.Outer; !o.IsNull; o = o.Outer)
            {
                if (!o.IsA(Widgets.UserWidgetClass)) continue;
                if (o.IsA("NavRootWidget") || CountNav(o, 2) != 1) break;
                if (CountOfClass(o, child.Class, 2) > 1) break;
                cards.Insert(0, o);
                child = o;
            }
            return cards;
        }

        private static int CountOfClass(UObj w, UObj cls, int max)
        {
            int n = 0;
            foreach (var d in Descendants(w, false))
                if (d.Class == cls && ++n >= max) break;
            return n;
        }

        /// <summary>"1" "/8" in a carousel: "1 of 8".</summary>
        private static string CarouselPosition(List<UObj> elems)
        {
            for (int i = elems.Count - 1; i >= 0; i--)
                if (elems[i].IsA("Carousel"))
                {
                    string p = Labels.CarouselPosition(elems[i]);
                    if (p != null) return p;
                }
            foreach (var e in elems)
            {
                UObj cur = UObj.Null, total = UObj.Null;
                foreach (var d in Descendants(e, false))
                {
                    if (d.Name == "CurrentInd") cur = d;
                    else if (d.Name == "TotalInd") total = d;
                }
                if (cur.IsNull || total.IsNull) continue;
                string c = TextUtil.ForSpeech(Widgets.OwnText(cur)), t = TextUtil.ForSpeech(Widgets.OwnText(total));
                if (string.IsNullOrEmpty(c) || string.IsNullOrEmpty(t)) continue;
                return c + " of " + t.TrimStart('/', ' ');
            }
            return null;
        }

        /// <summary>Visible NavButtons below w, counting up to max.</summary>
        public static int CountNav(UObj w, int max)
        {
            int n = 0;
            foreach (var d in Descendants(w, false))
                if (d.IsA("NavButton") && ++n >= max) break;
            return n;
        }

        /// <summary>
        /// Texts as spoken. Texts side by side in one row are one string: a first
        /// and a last name, "+" "100", "230" "/" "230".
        /// </summary>
        public static List<string> StringsOf(IEnumerable<UObj> texts)
        {
            var list = new List<string>();
            var arr = texts.ToList();
            for (int i = 0; i < arr.Count; i++)
            {
                var row = new List<UObj> { arr[i] };
                var box = RowOf(arr[i]);
                if (!box.IsNull)
                    while (i + 1 < arr.Count && RowOf(arr[i + 1]) == box) row.Add(arr[++i]);
                else if (arr[i].Name == "FirstName" && i + 1 < arr.Count && arr[i + 1].Name == "LastName")
                    row.Add(arr[++i]);
                string s = RowText(row);
                if (!string.IsNullOrEmpty(s) && !list.Contains(s)) list.Add(s);
            }
            return list;
        }

        /// <summary>The horizontal box a text sits in directly, or Null.</summary>
        private static UObj RowOf(UObj text)
        {
            var parent = text.Obj("Slot").Obj("Parent");
            return !parent.IsNull && parent.IsA("HorizontalBox") ? parent : UObj.Null;
        }

        /// <summary>Texts of one row read as one: "230 / 230" becomes "230 of 230".</summary>
        public static string RowText(List<UObj> row)
        {
            var parts = new List<string>();
            var keys = new List<string>();
            foreach (var t in row)
            {
                string s = TextUtil.ForSpeech(Widgets.OwnText(t));
                // Key icons on both sides of a value ("Q" "Regular" "E"): the keys that change it.
                if (t.Name == "KeyText")
                {
                    if (Bindings.OnPad) s = Bindings.IconKey(IconOf(t)) ?? s;
                    if (!string.IsNullOrEmpty(s)) { keys.Add(s); continue; }
                }
                if (!string.IsNullOrEmpty(s) && (parts.Count == 0 || parts[parts.Count - 1] != s)) parts.Add(s);
            }
            for (int i = 1; i + 1 < parts.Count; i++)
                if (parts[i] == "/" && IsNumber(parts[i - 1]) && IsNumber(parts[i + 1])) parts[i] = "of";
            string joined = string.Join(" ", parts);
            // "2" "/8"
            joined = System.Text.RegularExpressions.Regex.Replace(joined, @"^(\d+) ?/ ?(\d+)$", "$1 of $2");
            // "+" "100" -> "+100"
            joined = System.Text.RegularExpressions.Regex.Replace(joined, @"(^|\s)([+-]) (\d)", "$1$2$3");
            if (keys.Count == 2 && joined.Length > 0) joined += $", {keys[0]} and {keys[1]} to change";
            else if (keys.Count > 0) joined = joined.Length > 0 ? joined + ", " + string.Join(" ", keys) : string.Join(" ", keys);
            return TextUtil.ForSpeech(joined);
        }

        /// <summary>The input icon a key's letter is drawn in.</summary>
        private static UObj IconOf(UObj keyText)
        {
            for (var o = keyText.Outer; !o.IsNull; o = o.Outer) if (o.IsA("InputIconWidget")) return o;
            return keyText;
        }

        private static bool IsNumber(string s) => s.Length > 0 && s.All(c => char.IsDigit(c) || c == '.' || c == ',');

        /// <summary>"3 of 4": the item's place among the controls like it in its list.</summary>
        private static string ListPosition(UObj item)
        {
            var panel = item.Obj("Slot").Obj("Parent");
            if (panel.IsNull) return null;
            // Controls only: an option list can have explanation rows between its options.
            var items = new List<UObj>();
            foreach (var c in Widgets.Children(panel))
            {
                if (!Widgets.IsShown(c) || !(c == item || ContainsNav(c))) continue;
                // A row of several controls beside the item: counting it as one would mislead.
                if (c != item && CountNav(c, 2) > 1) return null;
                items.Add(c);
            }
            // A grid is counted the way it is read: along each row.
            if (panel.IsA("UniformGridPanel"))
                items = items.OrderBy(c => c.Obj("Slot").Int("Row")).ThenBy(c => c.Obj("Slot").Int("Column")).ToList();
            int index = items.IndexOf(item);
            return index >= 0 && items.Count > 1 ? (index + 1) + " of " + items.Count : null;
        }

        /// <summary>A description shown next to the item (an option's explanation row).</summary>
        public static string DescriptionOf(UObj item)
        {
            var parent = ParentPanelChild(item, out var panel);
            if (panel.IsNull) return null;
            var kids = Widgets.Children(panel);
            int i = kids.IndexOf(parent);
            if (i < 0 || i + 1 >= kids.Count) return null;
            var next = kids[i + 1];
            if (!Widgets.IsShown(next) || ContainsNav(next)) return null;
            if (next.ClassName.IndexOf("Description", StringComparison.OrdinalIgnoreCase) < 0) return null;
            return TextUtil.Join(TextsIn(next, true).Select(t => Widgets.OwnText(t)).ToArray());
        }

        public static bool IsNameText(UObj t)
        {
            string n = t.Name;
            return n.IndexOf("Name", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Label", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static string MenuName(UObj w)
        {
            string n = w.Name;
            if (n.Contains("_C_")) n = w.ClassName;
            string s = TextUtil.Humanize(n);
            foreach (var junk in new[] { " Button", " Widget" })
                if (s.EndsWith(junk)) s = s.Substring(0, s.Length - junk.Length);
            return s;
        }

        /// <summary>The ancestor of w that sits directly in a panel (w itself, or the user widget around it).</summary>
        private static UObj ParentPanelChild(UObj w, out UObj panel)
        {
            panel = UObj.Null;
            // A user widget's Outer is its owner's WidgetTree; its slot's Parent is the panel.
            var slot = w.Obj("Slot");
            if (slot.IsNull) return w;
            panel = slot.Obj("Parent");
            return w;
        }

        public static bool ContainsNav(UObj w)
        {
            if (w.IsA("NavButton")) return true;
            foreach (var d in Descendants(w, false)) if (d.IsA("NavButton")) return true;
            return false;
        }

        public static UObj FirstOf(UObj w, string cls)
        {
            foreach (var d in Descendants(w, false)) if (d.IsA(cls)) return d;
            return UObj.Null;
        }

        // ---- instances ----------------------------------------------------------------

        private static readonly Dictionary<string, (List<UObj> list, DateTime at)> ShownCache = new Dictionary<string, (List<UObj>, DateTime)>();

        /// <summary>
        /// Every live instance of a widget class (cached for a second). Widgets are
        /// created anew for each question or screen and the old ones linger until
        /// the next garbage collection, so "the first instance" is often a dead one.
        /// </summary>
        public static List<UObj> InstancesOf(string cls)
        {
            if (!ShownCache.TryGetValue(cls, out var c) || (DateTime.Now - c.at).TotalMilliseconds > 1000)
            {
                var type = Objects.FindClass(cls);
                c = (type.IsNull ? new List<UObj>() : Objects.InstancesOf(type).Where(o => !Objects.IsTemplate(o)).ToList(), DateTime.Now);
                ShownCache[cls] = c;
            }
            c.list.RemoveAll(o => !o.IsLive);
            return c.list;
        }

        /// <summary>
        /// The instance of a widget class that is on screen, or Null. A widget taken off
        /// the screen lives on for a while and still counts itself visible: one that is
        /// really in the viewport goes first (a widget on a studio screen never is).
        /// </summary>
        public static UObj Shown(string cls)
        {
            var first = UObj.Null;
            foreach (var o in InstancesOf(cls))
            {
                if (!Widgets.IsShown(o)) continue;
                if (InViewport(o)) return o;
                if (first.IsNull) first = o;
            }
            return first;
        }

        /// <summary>Whether the widget, or the one it is a part of, has been put on the screen.</summary>
        public static bool InViewport(UObj w)
        {
            for (int i = 0; i < 60 && !w.IsNull && w.IsLive; i++)
            {
                var parent = w.Obj("Slot").Obj("Parent");
                if (!parent.IsNull) { w = parent; continue; }
                if (w.Outer.ClassName == "WidgetTree") { w = w.Outer.Outer; continue; }
                try { return w.IsA(Widgets.UserWidgetClass) && w.Call("IsInViewport") is bool b && b; } catch { return false; }
            }
            return false;
        }

        public static void ForgetInstances() => ShownCache.Clear();

        // ---- trees --------------------------------------------------------------------

        /// <summary>Every widget below w (shown ones only, or all), depth first.</summary>
        public static IEnumerable<UObj> Descendants(UObj w, bool all, int depth = 0)
        {
            if (w.IsNull || depth > 40) yield break;
            foreach (var c in Widgets.Children(w, all))
            {
                if (!all && !Widgets.IsShown(c)) continue;
                yield return c;
                foreach (var d in Descendants(c, all, depth + 1)) yield return d;
            }
        }

        /// <summary>Texts in a subtree (visible only, or all), in tree order.</summary>
        /// <remarks>
        /// The key prompts of a screen ("Select", "Read Title 2") are no part of what it
        /// says: Prompts reads them. 'prompts' includes them.
        /// </remarks>
        public static List<UObj> TextsIn(UObj w, bool visibleOnly, bool prompts = false)
        {
            var list = new List<UObj>();
            Collect(w, visibleOnly, prompts, Bindings.OnPad, list, 0);
            return list;
        }

        private static void Collect(UObj w, bool visibleOnly, bool prompts, bool pad, List<UObj> list, int depth)
        {
            if (w.IsNull || depth > 40) return;
            if (visibleOnly && !Widgets.IsShown(w)) return;
            if (w.IsA("TextBlock") || w.IsA("RichTextBlock"))
            {
                if (!string.IsNullOrWhiteSpace(Widgets.OwnText(w))) list.Add(w);
                return;
            }
            if (!prompts && w.IsA("ButtonPromptItem")) return;
            // On a controller the buttons are pictures; the empty text stands for the picture.
            if (pad && w.IsA("InputIconWidget"))
            {
                var key = w.Obj("KeyText");
                if (!key.IsNull) list.Add(key);
                return;
            }
            foreach (var c in Widgets.Children(w, !visibleOnly))
                Collect(c, visibleOnly, prompts, pad, list, depth + 1);
        }

        /// <summary>Visible texts of a subtree, joined, duplicates (shadow copies of a title) dropped.</summary>
        public static List<string> Strings(UObj w, bool prompts = false) => StringsOf(TextsIn(w, true, prompts));
    }
}
