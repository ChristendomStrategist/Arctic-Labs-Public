using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace TypeToContinueAccess
{
    /// <summary>
    /// The text the game wants typed, as speech. The game draws it as one or two rows of letter
    /// tiles; the rows follow each other with no space to type between them. Capitals do not matter.
    /// </summary>
    internal static class Prompt
    {
        public static string CharName(char c)
        {
            switch (c)
            {
                case ' ': return "space";
                case '.': return "dot";
                case ',': return "comma";
                case '-': return "dash";
                case '\'': return "apostrophe";
            }
            return char.ToUpperInvariant(c).ToString();
        }

        /// <summary>Character by character, three or more of the same as a count: "V 11 times".</summary>
        public static string Spell(string s)
        {
            var parts = new List<string>();
            for (int i = 0; i < s.Length;)
            {
                int n = 1;
                while (i + n < s.Length && char.ToLowerInvariant(s[i + n]) == char.ToLowerInvariant(s[i])) n++;
                string name = CharName(s[i]);
                if (n >= 3) parts.Add(name + " " + n + " times");
                else for (int k = 0; k < n; k++) parts.Add(name);
                i += n;
            }
            return string.Join(", ", parts);
        }

        /// <summary>The words run together with capitals ("IAmInYourWalls") taken apart; null when it is not such a text.</summary>
        private static string Humps(string s)
        {
            if (s.Any(c => !char.IsLetter(c))) return null;
            var words = new List<string>();
            foreach (char c in s)
            {
                if (char.IsUpper(c) || words.Count == 0) words.Add(c.ToString());
                else words[words.Count - 1] += c;
            }
            if (words.Count < 3 || words.Count(w => w.Length == 1 && w != "I" && w != "A") > 0) return null;
            return string.Join(" ", words);
        }

        /// <summary>True when hearing the text is not enough to type it.</summary>
        private static bool NeedsSpelling(string s)
        {
            if (s != s.Trim() || s.Contains("  ")) return true;
            if (s.Any(c => !char.IsLetter(c) && c != ' ')) return true;
            foreach (var w in s.Split(' '))
            {
                string l = w.ToLowerInvariant();
                if (l.Length == 1 && l != "i" && l != "a") return true;
                if (l.Length > 1 && !l.Any(c => "aeiouy".IndexOf(c) >= 0)) return true;
                for (int i = 0; i + 2 < l.Length; i++) if (l[i] == l[i + 1] && l[i] == l[i + 2]) return true;
                // Stray capitals inside a word ("COME" is fine, "CoBwebs" is not).
                for (int i = 2; i < w.Length; i++) if (char.IsUpper(w[i]) && char.IsLower(w[i - 1]) && w.Any(char.IsLower) && w.Length < 4) return true;
            }
            return false;
        }

        /// <summary>Plain words with a comma, dot or dash among them: the words as they are, the marks by name. Null for anything else.</summary>
        private static string Marks(string s)
        {
            if (s != s.Trim() || s.Contains("  ") || s.Any(c => !char.IsLetter(c) && " ,.-".IndexOf(c) < 0)) return null;
            string words = new string(s.Select(c => char.IsLetter(c) ? c : ' ').ToArray()).Trim();
            while (words.Contains("  ")) words = words.Replace("  ", " ");
            if (words.Length < 2 || NeedsSpelling(words)) return null;
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsLetter(c) || c == ' ') { sb.Append(c); continue; }
                sb.Append(' ').Append(CharName(c));
                if (i + 1 < s.Length) sb.Append(s[i + 1] == ' ' ? "," : " ");
            }
            return sb.ToString();
        }

        /// <summary>One row, ready to say.</summary>
        public static string Describe(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s == "WASD") return Spell(s);
            if (s.Length > 2 && s.All(c => char.ToLowerInvariant(c) == char.ToLowerInvariant(s[0]))) return Spell(s);
            string humps = Humps(s);
            if (humps != null) return humps + ", all one word";
            if (!NeedsSpelling(s)) return s;
            string marks = Marks(s);
            if (marks != null) return marks;
            string spelled = Spell(s);
            return s.Any(char.IsLetterOrDigit) && s.Trim().Length > 2 && s.Any(char.IsLetter) ? s.Trim() + ", spelled " + spelled : spelled;
        }

        /// <summary>Both rows as a sighted player sees them.</summary>
        public static string Rows(string first, string second)
        {
            string a = Describe(first), b = Describe(second);
            if (a.Length == 0) return b;
            return b.Length == 0 ? a : a + ". Then: " + b;
        }

        /// <summary>The word that starts at i, up to the next space.</summary>
        public static string WordAt(string s, int i)
        {
            int e = i;
            while (e < s.Length && s[e] != ' ') e++;
            return s.Substring(i, e - i);
        }
    }
}
