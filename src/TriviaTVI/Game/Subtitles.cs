using System;
using System.Collections.Generic;
using System.Linq;
using TriviaTVI.UE;
using TriviaTVI.Ui;

namespace TriviaTVI.Game
{
    /// <summary>
    /// The host's and classmates' lines are voiced and subtitled in WBP_Subtitle_C.
    /// Every new subtitle is kept (for the history keys) and, if the player wants
    /// it, spoken.
    /// </summary>
    internal static class Subtitles
    {
        private static UObj _widget;
        private static string _last = "";
        private static readonly List<string> History = new List<string>();
        private static int _review = -1;
        private static DateTime _searchAt = DateTime.MinValue;

        /// <summary>
        /// Off by default: the hosts and the classmates are voiced, and the question
        /// and its answers are read out by the host. F6 turns it on (braille, or a
        /// player who wants the text as well).
        /// </summary>
        public static bool Speak;

        private static readonly System.Text.RegularExpressions.Regex Speaker =
            new System.Text.RegularExpressions.Regex(@"^[^:]{1,40}: ");

        private static bool EndsLine(string s)
        {
            s = s.TrimEnd();
            if (s.Length == 0) return true;
            char c = s[s.Length - 1];
            return c == '.' || c == '?' || c == '!' || c == '"' || c == '”' || c == ')';
        }

        public static void Init()
        {
            Speak = Settings.GetBool("ReadSubtitles", false);
        }

        public static void Tick()
        {
            if (_widget.IsNull || !_widget.IsLive)
            {
                _widget = UObj.Null;
                if ((DateTime.Now - _searchAt).TotalMilliseconds < 1000) return;
                _searchAt = DateTime.Now;
                foreach (var w in Objects.InstancesOf(Objects.FindClass("WBP_Subtitle_C")))
                    if (!Objects.IsTemplate(w)) { _widget = w; break; }
                if (_widget.IsNull) return;
            }
            var block = _widget.Obj("SubtitleTextBlock");
            if (block.IsNull) return;
            string text = Widgets.IsShown(_widget) && Widgets.IsShown(block) ? TextUtil.ForSpeech(block.Str("Text")) : "";
            if (text == _last) return;
            _last = text;
            if (string.IsNullOrEmpty(text)) return;
            // A long line is shown in pages ("... Are You Smarter than a 5th" / "Grader?"!"):
            // the review keeps it as one line.
            if (History.Count > 0 && !Speaker.IsMatch(text) && !EndsLine(History[History.Count - 1]))
                History[History.Count - 1] += " " + text;
            else History.Add(text);
            if (History.Count > 100) History.RemoveAt(0);
            _review = -1;
            Log.Info("subtitle: " + text);
            if (Speak) Speech.Add(text);
        }

        public static void Toggle()
        {
            Speak = !Speak;
            Settings.Set("ReadSubtitles", Speak ? "1" : "0");
            Speech.Say(Speak ? "Subtitles read aloud." : "Subtitles not read.");
        }

        /// <summary>Steps back (-1) or forward (+1) through the subtitles heard so far.</summary>
        public static void Review(int dir)
        {
            if (History.Count == 0) { Speech.Say("No subtitles yet."); return; }
            if (_review < 0) _review = History.Count;
            _review = Math.Max(0, Math.Min(History.Count - 1, _review + dir));
            Speech.Say(History[_review]);
        }

        public static string LastLine => History.Count > 0 ? History[History.Count - 1] : null;
    }
}
