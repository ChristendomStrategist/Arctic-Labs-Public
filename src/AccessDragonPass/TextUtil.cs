using System.Text;
using System.Text.RegularExpressions;

namespace AccessDragonPass
{
    internal static class TextUtil
    {
        private static readonly Regex Whitespace = new Regex(@"\s+", RegexOptions.Compiled);

        // Marker glyphs the game draws after names in lists (see KoDp/Help/*.txt).
        private static readonly (string Glyph, string Key)[] Markers =
        {
            ("ɴ", "mark_nearby"),        // ɴ  clan is nearby
            ("τ", "mark_tribe"),         // τ  clan is in our tribe
            ("★", "mark_performed"),     // ★  heroquest performed
            ("⊝", "mark_details"),       // ⊝  myth details known
            ("⊜", "mark_secrets"),       // ⊜  myth secrets known
        };

        /// <summary>Collapse whitespace, spell out the game's marker glyphs, trim.</summary>
        public static string ForSpeech(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            foreach (var (glyph, key) in Markers)
                if (text.IndexOf(glyph, System.StringComparison.Ordinal) >= 0)
                    text = text.Replace(glyph, ", " + Loc.Get(key) + " ");
            return Whitespace.Replace(text, " ").Replace(" ,", ",").Trim().TrimEnd(',', ' ');
        }

        /// <summary>Join non-empty parts with ". ", skipping parts that already end a sentence.</summary>
        public static string Join(params string[] parts)
        {
            var sb = new StringBuilder();
            foreach (string raw in parts)
            {
                string p = ForSpeech(raw);
                if (p.Length == 0) continue;
                if (sb.Length > 0)
                {
                    char last = sb[sb.Length - 1];
                    sb.Append(last == '.' || last == '!' || last == '?' || last == ':' ? " " : ". ");
                }
                sb.Append(p);
            }
            return sb.ToString();
        }
    }
}
