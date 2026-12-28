using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace VoiceOfTheFrontiers
{
    internal static class TextUtil
    {
        private static readonly Regex Whitespace = new Regex(@"\s+", RegexOptions.Compiled);

        /// <summary>Collapse whitespace and trim; the game's labels carry stray newlines.</summary>
        public static string ForSpeech(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return Whitespace.Replace(text, " ").Replace(" ,", ",").Trim();
        }

        /// <summary>Join non-empty parts with ". ", not doubling a sentence end.</summary>
        public static string Join(params string[] parts) => Join((IEnumerable<string>)parts);

        public static string Join(IEnumerable<string> parts)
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
