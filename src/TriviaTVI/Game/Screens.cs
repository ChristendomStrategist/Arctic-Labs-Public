using System;
using System.Collections.Generic;
using System.Linq;
using TriviaTVI.UE;
using TriviaTVI.Ui;

namespace TriviaTVI.Game
{
    /// <summary>
    /// Speaks what the game's own navigation does: a new screen (its title and
    /// the text above its first control), the item focused in it, and a change
    /// of the focused item's value (Left/Right on an option).
    /// </summary>
    internal static class Screens
    {
        private static UObj _root, _leaf, _item;
        private static string _title, _group, _tab;
        private static List<string> _parts = new List<string>();

        // A change is announced once it has held for a moment: screens animate
        // in, and their title and focus settle a frame or two apart.
        private static string _pendingKey;
        private static DateTime _pendingSince;

        public static UObj Root => _root;
        public static UObj Item => _item;

        /// <summary>
        /// A menu (Pause) is up over a map or a number line, which keeps its input: nothing
        /// under it is news. Sets covered, for the line that says where the player is after it.
        /// </summary>
        public static bool Covers(ref bool covered)
        {
            if (_item.IsNull) return false;
            return covered = true;
        }

        public static void Reset()
        {
            _root = _leaf = _item = UObj.Null;
            _title = _group = _tab = null;
            _parts.Clear();
            _pendingKey = null;
        }

        public static void Tick()
        {
            var path = Focus.ActivePath();
            var page = Pages.Find(path.IsNull ? UObj.Null : path.Outer);
            Pages.Tick(page);
            if (path.IsNull || !page.IsNull)
            {
                if (!_root.IsNull) Log.Screen("no focus");
                Reset();
                return;
            }
            var elems = Focus.Elements(path);
            var root = path.Outer;
            // The number line and the map have readers of their own.
            if (root.IsA("LinearRangeQuestionUI") || root.IsA("LocationPickerQuestionUI")
                || root.IsA("LinearRangeInputWidget") || root.IsA("LocationPickerInputWidget"))
            {
                if (root != _root) { Reset(); _root = root; }
                return;
            }
            // The end screen has the focus on a button from the start, but its buttons come
            // up after the credits, and until then Enter only hurries those on.
            if (root.ClassName == "WBP_FinishedScreenWidget_C" && !root.Bool("bCreditsDone"))
            {
                if (root == _root) return;
                Reset();
                _root = root;
                _title = "Credits";
                Log.Screen("credits after the game");
                Speech.Add($"Credits. Hold {Bindings.Accept} to scroll faster.");
                return;
            }
            var leaf = elems[elems.Count - 1];
            var item = Focus.ItemOf(elems);
            string title = TitleOf(root);
            var parts = Focus.LabelParts(item, leaf, elems);
            // Nor is the hold button filling up there.
            if (Boards.RunsByItself(root)) parts.RemoveAll(p => p == "unavailable" || p.EndsWith(" percent", StringComparison.Ordinal));

            string key = root.P.ToString("X") + "|" + title + "|" + leaf.P.ToString("X");
            if (key != _pendingKey) { _pendingKey = key; _pendingSince = DateTime.Now; }
            double held = (DateTime.Now - _pendingSince).TotalMilliseconds;
            // A button whose caption has not faded in yet is named after its class
            // ("Subject"): give the text a moment to show.
            bool settled = held >= 120 && (Focus.TextsIn(item, true).Count > 0 || held >= 700);
            // Switching options tabs passes the focus through the tab bar for a moment.
            if (root.ClassName == "WBP_Options_C" && held < 600) settled = false;
            // The sign over the game setup pages changes a moment after the page
            // ("How would you like to play?" then "Select your school desk").
            if (root != _root && held < 450 && (InGameSetup(root) || Boards.TitledBySign(root))) settled = false;
            // The subjects come in one after the other: "1 of 3" was the fourth still missing.
            if (root != _root && held < 450 && root.ClassName == "WBP_PickSubjectWidget_C") settled = false;
            // The points screen after a game fills in its set name half a second after it opens.
            if (root != _root && held < 1200 && string.IsNullOrEmpty(title) && root.ClassName == "WBP_AddPointsUI_C") settled = false;
            // "New Classmate:" over what it is fades in late too.
            if (root != _root && held < 900 && root.ClassName == "WBP_UnlockedItemView_C") settled = false;

            bool newScreen = root != _root || title != _title;
            if (newScreen)
            {
                if (!settled) return;
                _root = root; _title = title; _leaf = leaf; _item = item; _parts = parts;
                Log.Screen($"screen {root.ClassName} '{title}' focus {item.Name} > {leaf.Name}");
                if (root.ClassName == "WBP_PickSubjectWidget_C") Score.InGame = true;
                // Out of a game: its last question and scores are still in memory, and no longer news.
                else if (root.ClassName == "WBP_MainMenuListVertical_C" && Score.InGame)
                {
                    Score.InGame = false;
                    Question.Reset();
                    Displays.Reset();
                }
                if (root.ClassName == "WBP_SkipUI_C")
                {
                    // Comes up over every scripted segment: said after the line being spoken.
                    var what = Focus.Strings(root, true)
                        .Select(x => System.Text.RegularExpressions.Regex.Replace(x, @"^Skip\b\s*", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                        .Where(x => x.Length > 0).ToList();
                    string skip = Bindings.Name("Skip") ?? Bindings.Accept;
                    Speech.Add((what.Count > 0 ? string.Join(", ", what.Where(x => x != skip)) + ". " : "") + $"Hold {skip} to skip.");
                    return;
                }
                _lines = StaticLines(root, title);
                _tab = Boards.Tab(root);
                _group = Boards.Group(root, item, leaf);
                var say = new List<string>();
                var lines = Without(_lines, parts).ToList();
                // A popup draws its "?" apart from its title ("Start Game", "?"): "Start Game?".
                if (!string.IsNullOrEmpty(title)) say.Add(lines.Remove("?") ? title + "?" : title);
                say.AddRange(lines);
                if (_group != null && (title == null || title.IndexOf(_group, StringComparison.OrdinalIgnoreCase) < 0)) say.Add(_group);
                say.Add(Describe(item, parts));
                if (leaf.IsA("NavHoldButton")) say.Add($"Hold {Bindings.Accept} to choose");
                say.Add(Hints(root, true));
                // The end screen opens on the first medal being said: after it, not over it.
                if (!MedalsUp()) Speech.Say(TextUtil.Sentences(say));
                else Speech.Add(TextUtil.Sentences(say));
                WatchDetails();
                return;
            }
            if (leaf != _leaf || item != _item)
            {
                if (!settled) return;
                // The focus going from a button to the button inside it is no move.
                bool sameItem = item == _item && Describe(item, parts) == Describe(_item, _parts);
                _leaf = leaf; _item = item; _parts = parts;
                Log.Screen($"focus {item.ClassName} {item.Name} > {leaf.Name}{(sameItem ? " (same item)" : "")}");
                // A panel that shows the focused thing in detail (a classmate's
                // report card) is read after the item when it changes with it.
                var lines = StaticLines(root, title);
                bool detail = lines.Count > 0 && !lines.SequenceEqual(_lines);
                if (detail) _lines = lines;
                string group = Boards.Group(root, item, leaf), tab = Boards.Tab(root);
                var say = new List<string>();
                // The list was sorted or filtered anew: that comes before where it left the focus.
                if (tab != null && detail) { say.AddRange(Without(lines, parts)); detail = false; }
                _tab = tab;
                if (group != _group && group != null) say.Add(group);
                _group = group;
                if (!sameItem) say.Add(Describe(item, parts));
                if (detail) say.AddRange(Without(lines, parts));
                if (say.Count > 0)
                {
                    string text = say.Count == 1 ? say[0] : TextUtil.Sentences(say);
                    // Under the end screen's medals: after the one being said.
                    if (sameItem && MedalsUp()) Speech.Add(text);
                    else Speech.Say(text);
                }
                WatchDetails();
                return;
            }
            // The skip prompt is said once; its fill-up while Enter is held is not news.
            if (_root.ClassName == "WBP_SkipUI_C") return;
            string tabNow = Boards.Tab(root);
            if (tabNow != _tab)
            {
                _tab = tabNow;
                _lines = StaticLines(root, title);
                if (tabNow != null) Speech.Say(tabNow + ".");
                return;
            }
            if ((DateTime.Now < _watchUntil || Bindings.OnPad || Boards.RunsByItself(_root)) && CheckDetails()) return;
            // Same item: its value changed (Left/Right on an option row, a carousel
            // that refills its slide). Spoken once it has stopped changing.
            if (!parts.SequenceEqual(_parts))
            {
                if (!settled) return;
                string valueKey = string.Join("|", parts);
                if (valueKey != _pendingValue) { _pendingValue = valueKey; _valueSince = DateTime.Now; return; }
                if ((DateTime.Now - _valueSince).TotalMilliseconds < 100) return;
                var changed = parts.Where(p => !_parts.Contains(p)).ToList();
                // Another item in the same place (the next slide): all of it, "locked" again too.
                // Two slides of one set share their first words: the count tells them apart.
                if (changed.Count > 0 && _parts.Count > 0
                    && (parts[0] != _parts[0] || changed.Any(p => Position.IsMatch(p)) && changed.Any(p => !Position.IsMatch(p))))
                    changed = parts.ToList();
                // Only the count changed ("1 of 2" to "1 of 4"): the list is still filling in.
                if (changed.All(p => Position.IsMatch(p)) && changed.Count > 0
                    && parts.Where(p => !Position.IsMatch(p)).SequenceEqual(_parts.Where(p => !Position.IsMatch(p))))
                    changed.Clear();
                _parts = parts;
                var lines = StaticLines(_root, _title);
                changed.AddRange(Without(lines.Where(l => !_lines.Contains(l)), parts));
                _lines = lines;
                if (changed.Count > 0) Speech.Say(TextUtil.Item(changed));
            }
        }

        private static string _pendingValue;
        private static DateTime _valueSince;
        private static readonly System.Text.RegularExpressions.Regex Position = new System.Text.RegularExpressions.Regex(@"^\d+ of \d+$");
        private static List<string> _lines = new List<string>();

        // A detail panel can fill in a moment after the focus moves (it fades the
        // old classmate out and the new one in): for a while after a move, a change
        // that has held still is read.
        private static DateTime _watchUntil;
        private static List<string> _watchPending;
        private static DateTime _watchSince;

        public static void WatchDetails()
        {
            _watchUntil = DateTime.Now.AddMilliseconds(2000);
            _watchPending = null;
        }

        private static bool CheckDetails()
        {
            var lines = StaticLines(_root, _title);
            if (lines.Count == 0 || lines.SequenceEqual(_lines)) { _watchPending = null; return false; }
            // "New Bobblehead:" is up a moment before what it is.
            if (lines.Any(l => l.EndsWith(":", StringComparison.Ordinal))) return true;
            if (_watchPending == null || !lines.SequenceEqual(_watchPending))
            {
                _watchPending = lines;
                _watchSince = DateTime.Now;
                return true;
            }
            if ((DateTime.Now - _watchSince).TotalMilliseconds < 150) return true;
            // Lines added to what was read (an outfit row fading in) are read alone.
            // One or two lines changing in place (Q/E on the outfit) are read alone.
            var said = _lines;
            IEnumerable<string> read = lines;
            if (said.All(lines.Contains)) read = lines.Where(l => !said.Contains(l));
            else if (said.Count == lines.Count)
            {
                var changed = lines.Where((l, i) => l != said[i]).ToList();
                if (changed.Count <= 2) read = changed;
            }
            _lines = lines;
            _watchPending = null;
            string text = TextUtil.Sentences(Without(read, _parts));
            if (text.Length > 0) Speech.Add(text);
            return true;
        }

        /// <summary>Lines that do not repeat the focused item's own label.</summary>
        private static IEnumerable<string> Without(IEnumerable<string> lines, List<string> parts) =>
            lines.Where(l => !parts.Any(p => string.Equals(p, l, StringComparison.OrdinalIgnoreCase)));

        private static string Describe(UObj item, List<string> parts)
        {
            string label = TextUtil.Item(parts);
            string desc = Focus.DescriptionOf(item);
            return string.IsNullOrEmpty(desc) ? label : label + ". " + desc;
        }

        /// <summary>Re-read the focused item (F2 repeats speech; this is "where am I").</summary>
        public static string Current()
        {
            if (!Pages.Open.IsNull) return Pages.Summary();
            if (_item.IsNull) return null;
            var lines = Without(StaticLines(_root, _title), _parts).ToList();
            var say = new List<string> { lines.Remove("?") ? _title + "?" : _title, _group, Describe(_item, _parts) };
            if (_leaf.IsA("NavHoldButton")) say.Add($"Hold {Bindings.Accept} to choose");
            say.AddRange(lines);
            say.Add(Hints(_root, false));
            return TextUtil.Sentences(say);
        }

        /// <summary>The keys of a screen beyond moving, choosing and going back, or null.</summary>
        public static string Hints(UObj root, bool firstTimeOnly)
        {
            if (root.IsNull) return null;
            string tabs = Boards.TabKeys(root), keys = firstTimeOnly ? Prompts.FirstTime(root) : Prompts.Extra(root);
            if (tabs != null && firstTimeOnly && !Prompts.First(root.ClassName + "|tabs")) tabs = null;
            return tabs == null ? keys : keys == null ? tabs : tabs + ". " + keys;
        }

        /// <summary>Enter on something behind a padlock does nothing in the game: say why.</summary>
        public static void OnEnter()
        {
            if (Pages.Open.IsNull && Boards.IsLocked(_item)) Speech.Say("Locked.");
        }

        /// <summary>The screen that has the focus, for the help key.</summary>
        public static UObj ActiveRoot => !Pages.Open.IsNull ? Pages.Open : _root;

        // ---- screen texts -------------------------------------------------------------

        public static string TitleOf(UObj root)
        {
            string own = OwnTitle(root);
            // An options page ("Display Settings", or none) is titled by its tab, the
            // first text of the options frame ("Graphics" before "Q").
            if (root.ClassName.StartsWith("WBP_Options", StringComparison.Ordinal) && root.ClassName != "WBP_Options_C")
            {
                var frame = Focus.Shown("WBP_Options_C");
                var first = frame.IsNull ? UObj.Null : Focus.TextsIn(frame, true).FirstOrDefault();
                string tab = first.IsNull ? null : TextUtil.ForSpeech(Widgets.OwnText(first));
                if (!string.IsNullOrEmpty(tab) && !string.Equals(tab, own, StringComparison.OrdinalIgnoreCase))
                    return string.IsNullOrEmpty(own) ? tab + " options" : tab + " options, " + own;
            }
            return own;
        }

        private static string OwnTitle(UObj root)
        {
            // Before its texts: a title picker's first text is "Mr.", a report card's "Overall Grade".
            if (Boards.TitledBySign(root) && Headline() is string sign) return sign;
            foreach (var t in Focus.TextsIn(root, true))
            {
                string n = t.Name;
                if (n.IndexOf("Title", StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("Headline", StringComparison.OrdinalIgnoreCase) < 0
                    && n.IndexOf("Header", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (InsideItem(t, root)) continue;
                string s = TextUtil.ForSpeech(Widgets.OwnText(t));
                if (!string.IsNullOrEmpty(s)) return Capitalize(s);
            }
            if (root.ClassName == "WBP_MainMenuListVertical_C") return "Main menu";
            if (root.ClassName == "WBP_CreditsView_C") return "Credits";
            // The sign over the studio display titles the game setup pages only;
            // it keeps its last text long after.
            if (InGameSetup(root)) return Headline();
            return null;
        }

        /// <summary>
        /// The end screen's medals are being read. Medal widgets outlive the end
        /// screen and still look shown, so the screen itself must be up too;
        /// otherwise every later screen would wait behind speech that never comes.
        /// </summary>
        private static bool MedalsUp()
        {
            if (Focus.Shown("WBP_MedalWidget_C").IsNull) return false;
            foreach (var w in Widgets.InViewport())
                if (w.ClassName == "WBP_FinishedScreenWidget_C" && Widgets.IsShown(w)) return true;
            return false;
        }

        private static bool InGameSetup(UObj root)
        {
            for (var o = root; !o.IsNull; o = o.Outer)
                if (o.ClassName == "WBP_GameSetup_C") return true;
            return false;
        }

        /// <summary>The sign over the studio display ("Select your game mode") titles the setup screens.</summary>
        public static string Headline()
        {
            var w = Focus.Shown("WBP_Headline_C");
            if (w.IsNull) return null;
            var t = w.Obj("TitleText");
            if (t.IsNull || !Widgets.IsShown(t)) return null;
            string s = TextUtil.ForSpeech(Widgets.TextOf(t));
            return string.IsNullOrEmpty(s) ? null : s;
        }

        /// <summary>"select language" is drawn in capitals; read it as a title.</summary>
        private static string Capitalize(string s)
        {
            if (s.Length == 0 || !char.IsLower(s[0])) return s;
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        /// <summary>
        /// Texts of the screen that are not part of a control: a dialog's message,
        /// a page's explanation, a detail panel. A small widget of its own (a grade
        /// entry "Life Sciences" "B+") or a row of texts is one line.
        /// </summary>
        public static List<string> StaticLines(UObj root, string title) =>
            Boards.Lines(root, false) ?? GenericLines(root, title, 12, 700);

        public static List<string> GenericLines(UObj root, string title, int maxLines, int maxChars)
        {
            var list = new List<string>();
            int chars = 0;
            WalkLines(root, list, title, true, ref chars, maxLines, maxChars, 0);
            return list;
        }

        private static void WalkLines(UObj w, List<string> list, string title, bool skipControls, ref int chars, int maxLines, int maxChars, int depth)
        {
            if (w.IsNull || depth > 40 || !Widgets.IsShown(w) || list.Count >= maxLines || chars > maxChars) return;
            if (skipControls && w.IsA("NavButton")) return;
            // A key drawn by itself ("Q" beside the first tab) is said with what it does.
            if (w.IsA("InputIconWidget")) return;
            bool user = depth > 0 && w.IsA(Widgets.UserWidgetClass);
            // The credits roll on the end screen while "Thank you for playing!" comes up.
            if (user && w.ClassName.IndexOf("Credits", StringComparison.OrdinalIgnoreCase) >= 0) return;
            if (skipControls && user && (Focus.ContainsNav(w) || w.ClassName.IndexOf("Description", StringComparison.OrdinalIgnoreCase) >= 0)) return;
            if (user && w.IsA("OptionControlBindingWidget"))
            {
                AddLine(list, string.Join(", ", Boards.ControlRow(w).Concat(Boards.States(w, w))), title, ref chars);
                return;
            }
            // The end screen's medals come up one by one; Score says each as it does.
            if (skipControls && user && w.ClassName == "WBP_MedalWidget_C") return;
            if ((user && Focus.CountNav(w, 2) <= 1) || (w.IsA("HorizontalBox") && !(skipControls && Focus.ContainsNav(w))))
            {
                var texts = Focus.TextsIn(w, true).Where(t => !IsTitleName(t.Name)).ToList();
                if (texts.Count == 0) return;
                if (texts.Count <= 4 && (user || texts.Count >= 2))
                {
                    // An option row: its name before its value, as when it is focused.
                    string line = w.IsA("HorizontalBox") ? Focus.RowText(texts)
                        : string.Join(", ", Focus.StringsOf(texts.OrderBy(t => Focus.IsNameText(t) ? 0 : 1)));
                    var bar = user ? Focus.FirstOf(w, "ProgressBar") : UObj.Null;
                    if (!bar.IsNull) line += ", " + Math.Round(bar.Float("Percent") * 100) + " percent";
                    AddLine(list, line, title, ref chars);
                    return;
                }
            }
            if (w.IsA("TextBlock") || w.IsA("RichTextBlock"))
            {
                if (!IsTitleName(w.Name)) AddLine(list, Widgets.OwnText(w), title, ref chars);
                return;
            }
            foreach (var c in Widgets.Children(w)) WalkLines(c, list, title, skipControls, ref chars, maxLines, maxChars, depth + 1);
        }

        private static void AddLine(List<string> list, string raw, string title, ref int chars)
        {
            string s = TextUtil.ForSpeech(raw);
            if (string.IsNullOrEmpty(s) || string.Equals(s, title, StringComparison.OrdinalIgnoreCase)) return;
            // Shadow copies of a text sit right next to it.
            if (list.Count > 0 && list[list.Count - 1] == s) return;
            list.Add(s);
            chars += s.Length;
        }

        private static bool IsTitleName(string n) =>
            n.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Headline", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>The text belongs to a focusable item (a button's caption is not the screen's title).</summary>
        private static bool InsideItem(UObj text, UObj root)
        {
            for (var o = text.Outer; !o.IsNull && o != root; o = o.Outer)
                if (o.IsA(Widgets.UserWidgetClass) && Focus.ContainsNav(o)) return true;
            return false;
        }

        /// <summary>Every visible text of the screen, line by line, its keys last; empty when no screen is up.</summary>
        public static List<string> AllLines()
        {
            if (!Pages.Open.IsNull) return Pages.AllLines();
            var list = new List<string>();
            if (_root.IsNull) return list;
            list = Boards.Lines(_root, true);
            if (list == null)
            {
                list = new List<string>();
                int chars = 0;
                WalkLines(_root, list, _title, false, ref chars, 300, 20000, 0);
            }
            bool asks = list.Remove("?");
            if (!string.IsNullOrEmpty(_title)) list.Insert(0, asks ? _title + "?" : _title);
            string hints = Hints(_root, false);
            if (hints != null) list.Add(hints);
            return list;
        }
    }
}
