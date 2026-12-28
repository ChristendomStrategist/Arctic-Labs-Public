using System;
using System.Collections.Generic;
using TriviaTVI.UE;

namespace TriviaTVI.Game
{
    /// <summary>
    /// Reads whatever is on screen line by line: Page Down and Page Up for the next
    /// and the previous line, Home and End for the first and the last. On a question
    /// the lines are the question, its answers and the keys; on a screen, all its
    /// texts. The game uses none of these keys.
    /// </summary>
    internal static class Reader
    {
        private static List<string> _lines = new List<string>();
        private static int _at = -1;
        private static IntPtr _screen;

        public static void Next() => Move(1);
        public static void Previous() => Move(-1);
        public static void First() { if (Refresh()) Say(0); }
        public static void Last() { if (Refresh()) Say(_lines.Count - 1); }

        private static void Move(int by)
        {
            string was = _at >= 0 && _at < _lines.Count ? _lines[_at] : null;
            if (!Refresh()) return;
            // The lines can have changed since (a value, a filter): go on from the line last
            // read. On another screen Refresh has put the cursor before the first line.
            if (was != null && _at >= 0 && !(_at < _lines.Count && _lines[_at] == was))
            {
                int again = _lines.IndexOf(was);
                if (again >= 0) _at = again;
            }
            Say(_at < 0 ? (by > 0 ? 0 : _lines.Count - 1) : _at + by);
        }

        private static void Say(int at)
        {
            _at = Math.Max(0, Math.Min(_lines.Count - 1, at));
            Speech.Say(_lines[_at]);
        }

        private static bool Refresh()
        {
            var root = Screens.ActiveRoot;
            // A menu over a question (Pause) is what is on screen; the skip prompt under one is not.
            bool menu = !Screens.Item.IsNull && root.ClassName != "WBP_SkipUI_C";
            var lines = menu ? Screens.AllLines() : Question.Lines();
            if (lines.Count == 0) lines = menu ? Question.Lines() : Screens.AllLines();
            if (lines.Count == 0) lines = Displays.Lines();
            lines.RemoveAll(string.IsNullOrWhiteSpace);
            if (root.P != _screen) { _screen = root.P; _at = -1; }
            _lines = lines;
            if (lines.Count > 0) return true;
            _at = -1;
            Speech.Say("Nothing to read.");
            return false;
        }
    }
}
