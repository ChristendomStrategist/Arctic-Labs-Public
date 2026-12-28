using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace TriviaTVI
{
    internal static class TextUtil
    {
        // UMG rich text: <Style>text</> and <img id="x"/>.
        private static readonly Regex RichTag = new Regex(@"</>|<[A-Za-z_][A-Za-z0-9_.]*(\s+[^<>]*)?/?>", RegexOptions.Compiled);
        private static readonly Regex Spaces = new Regex(@"\s+", RegexOptions.Compiled);

        /// <summary>Strips markup and collapses whitespace so the screen reader gets plain text.</summary>
        public static string ForSpeech(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            if (s.IndexOf('<') >= 0) s = RichTag.Replace(s, "");
            s = Spaces.Replace(s, " ").Trim();
            // A name and the comma after it are separate texts: "Standard Gamer ,".
            if (s.IndexOf(" ,", System.StringComparison.Ordinal) >= 0) s = s.Replace(" ,", ",");
            return s;
        }

        /// <summary>Joins non-empty parts with ", ", skipping a part that repeats the previous one.</summary>
        /// <summary>Parts read as sentences: "Which is a synonym of envious? 1, Zealous." (no "?." pairs).</summary>
        public static string Sentences(IEnumerable<string> parts)
        {
            var sb = new StringBuilder();
            foreach (var raw in parts)
            {
                var p = ForSpeech(raw);
                if (string.IsNullOrEmpty(p)) continue;
                // A part ending in a comma runs on into the next: "Standard Gamer, choose a subject."
                if (sb.Length > 0) sb.Append(EndsSentence(sb[sb.Length - 1]) || sb[sb.Length - 1] == ',' ? " " : ". ");
                sb.Append(p);
            }
            if (sb.Length > 0 && sb[sb.Length - 1] == ',') sb.Length--;
            if (sb.Length > 0 && !EndsSentence(sb[sb.Length - 1])) sb.Append('.');
            return sb.ToString();
        }

        /// <summary>The parts of one item: "EXAM MODE, Are You Smarter than a 5th Grader? (1 Player)" (no "?," pairs).</summary>
        public static string Item(IEnumerable<string> parts)
        {
            var sb = new StringBuilder();
            foreach (var p in parts)
            {
                if (string.IsNullOrEmpty(p)) continue;
                if (sb.Length > 0) sb.Append(EndsSentence(sb[sb.Length - 1]) ? " " : ", ");
                sb.Append(p);
            }
            return sb.ToString();
        }

        private static bool EndsSentence(char c) => c == '.' || c == '?' || c == '!' || c == '…' || c == ':';

        public static string Join(params string[] parts)
        {
            var sb = new StringBuilder();
            string prev = null;
            foreach (var raw in parts)
            {
                var p = ForSpeech(raw);
                if (string.IsNullOrEmpty(p) || p == prev) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(p);
                prev = p;
            }
            return sb.ToString();
        }

        /// <summary>"BP_Pump_C_3" -> "Pump 3"-style readable name from an asset/class name.</summary>
        public static string Humanize(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            string s = name;
            foreach (var prefix in new[] { "BP_", "WBP_", "W_", "WB_", "UI_", "B_" })
                if (s.StartsWith(prefix)) { s = s.Substring(prefix.Length); break; }
            if (s.EndsWith("_C")) s = s.Substring(0, s.Length - 2);
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '_') { sb.Append(' '); continue; }
                if (i > 0 && char.IsUpper(c) && (char.IsLower(s[i - 1]) || (i + 1 < s.Length && char.IsLower(s[i + 1]) && char.IsUpper(s[i - 1]))))
                    sb.Append(' ');
                sb.Append(c);
            }
            return Spaces.Replace(sb.ToString(), " ").Trim();
        }
    }
}
