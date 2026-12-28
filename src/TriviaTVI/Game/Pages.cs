using System;
using System.Collections.Generic;
using System.Linq;
using TriviaTVI.UE;
using TriviaTVI.Ui;

namespace TriviaTVI.Game
{
    /// <summary>
    /// Screens that have the input but nothing to focus: a desk's report card, the
    /// contents of a Permanent Record set, the credits, a notice that waits for a
    /// key. The game's navigation has no place in them, so their title and first
    /// lines are spoken when they come up, and the reading keys go through the rest.
    /// </summary>
    internal static class Pages
    {
        /// <summary>Known pages: they win over the list they were opened from, which can keep its focus.</summary>
        private static readonly HashSet<string> Known = new HashSet<string>
        {
            "WBP_LeaderboardDetail_C", "WBP_ProgressionSetDetailView_C", "WBP_CreditsView_C", "WBP_UserKeyDialog_C",
        };

        private static UObj _open;
        private static string _title;
        private static List<string> _lines = new List<string>();
        private static string _pending;
        private static DateTime _since;

        /// <summary>The page being read, or Null.</summary>
        public static UObj Open => !_open.IsNull && _open.IsLive ? _open : UObj.Null;

        public static void Reset()
        {
            _open = UObj.Null;
            _title = null;
            _lines.Clear();
            _pending = null;
        }

        /// <summary>The page without focus that has the input, or Null. 'focused' is the screen the focus is in.</summary>
        public static UObj Find(UObj focused)
        {
            UObj best = UObj.Null;
            foreach (var w in Focus.InstancesOf("NavRootWidget"))
            {
                bool known = Known.Contains(w.ClassName);
                if (!known && (!focused.IsNull || !Readable(w))) continue;
                if (!Widgets.IsShown(w)) continue;
                try { if (!(w.Call("HasInput") is bool b && b)) continue; } catch { continue; }
                if (!focused.IsNull && (focused.IsA("UserDialogWidget") || focused.Int("InputPriority") > w.Int("InputPriority"))) continue;
                if (!known && w == Question.KeyedScreen()) continue;
                if (best.IsNull || w.Int("InputPriority") > best.Int("InputPriority")) best = w;
            }
            return best;
        }

        /// <summary>The skip prompt, the questions and the developers' own screens have readers, or none.</summary>
        private static bool Readable(UObj w) =>
            w.ClassName != "WBP_SkipUI_C" && w.ClassName.IndexOf("Debug", StringComparison.Ordinal) < 0
            && !w.IsA("LinearRangeInputWidget") && !w.IsA("LocationPickerInputWidget") && !w.IsA("MinigameQuestionBaseUI")
            && !w.IsA("MultipleChoiceWidget") && !w.IsA("SystemMenu");

        public static void Tick(UObj page)
        {
            if (page.IsNull)
            {
                if (!_open.IsNull) Log.Screen("page closed");
                Reset();
                return;
            }
            string title = Screens.TitleOf(page);
            var lines = Lines(page, title);
            // The page fills in as it slides into view: read once it has held still.
            string key = page.P.ToString("X") + "|" + title + "|" + string.Join("|", lines);
            if (key != _pending) { _pending = key; _since = DateTime.Now; return; }
            double held = (DateTime.Now - _since).TotalMilliseconds;
            if (held < (page == _open ? 300 : 600) || held < 1500 && lines.Count == 0) return;
            if (page != _open || title != _title)
            {
                _open = page; _title = title; _lines = lines;
                Log.Screen($"page {page.ClassName} '{title}' {lines.Count} lines");
                Speech.Say(Summary(true));
                return;
            }
            if (lines.SequenceEqual(_lines)) return;
            var fresh = lines.Where(l => !_lines.Contains(l)).ToList();
            _lines = lines;
            if (fresh.Count > 0) Speech.Add(TextUtil.Sentences(Opening(fresh, out _)));
        }

        private static List<string> Lines(UObj page, string title) =>
            Boards.Lines(page, true) ?? Screens.GenericLines(page, title, 300, 20000);

        /// <summary>Title, the first lines, and how to read the rest.</summary>
        public static string Summary(bool firstTime = false)
        {
            var say = new List<string> { _title };
            say.AddRange(Opening(_lines, out bool more));
            if (more) say.Add("Page Down reads on, line by line");
            string hold = Question.HoldHints(_open);
            if (!string.IsNullOrEmpty(hold)) say.Add(hold);
            say.Add(Screens.Hints(_open, firstTime));
            return TextUtil.Sentences(say);
        }

        private static List<string> Opening(List<string> lines, out bool more)
        {
            var list = new List<string>();
            int chars = 0;
            foreach (var l in lines)
            {
                if (list.Count >= 14 || chars > 600) break;
                list.Add(l);
                chars += l.Length;
            }
            more = list.Count < lines.Count;
            return list;
        }

        public static List<string> AllLines()
        {
            var list = new List<string>(_lines);
            if (!string.IsNullOrEmpty(_title)) list.Insert(0, _title);
            string hints = Screens.Hints(_open, false);
            if (hints != null) list.Add(hints);
            return list;
        }
    }
}
