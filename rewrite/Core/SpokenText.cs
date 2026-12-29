using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace HearthstoneAccess.Core
{
    // Text made ready to be said, and sentences and lists put together from parts. The game's texts carry markup, line
    // breaks and layout tags meant for the eye; Curate takes them out and ends every text as a sentence, so the voice
    // pauses where a sighted player sees a new line. Punctuation comes from the player's language (the mod sets it from
    // its messages); Thai, say, has no full stop.
    public static class SpokenText
    {
        public static Func<string> Period = () => ".";
        public static Func<string> SentenceEnds = () => ".!?";
        public static Func<string> ListSeparator = () => ",";
        public static Func<string> ListFinalSeparator = () => "and";
        // Each text before it's cleaned up (the detailed log)
        public static Action<string> Before;

        private static readonly Regex s_spacesAtTheEnd = new Regex(" +(?=(</b>| )*$)");
        private static readonly Regex s_keywordsInARow = new Regex("(.)</b> <b>");
        private static readonly Regex s_tags = new Regex("<[^>]*>");
        // "(+1 Attack/+2 Health)" after a keyword's explanation
        private static readonly Regex s_statsInBrackets = new Regex(@"(.*)(\(\+\d Attack\/\+\d Health\))(.*)");

        public static string Curate(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }
            Before?.Invoke(text);
            return Tidy(text);
        }

        // The same, without telling Before
        public static string Tidy(string text)
        {
            // The mark some card texts begin with, and the game's internal "do not translate" names (Battlegrounds' Secret
            // Deity [DNT])
            text = text.Replace("[X]", "").Replace("[x]", "").Replace(" [DNT]", "").Replace("[DNT]", "").Trim();
            text = JoinLines(text);
            // Words in capitals that voices spell out (Injured Blademaster, various cards, "you're missing a LOT of cards")
            text = text.Replace("HIMSELF", "himself").Replace("ALL", "all").Replace("LOT", "lot");
            // Two keywords in a row
            text = s_keywordsInARow.Replace(text, m => IsPunctuation(m.Groups[1].Value[0]) ? m.Value : $"{m.Groups[1].Value}</b>{Period()} <b>");
            text = s_tags.Replace(text, "");
            text = text.Replace("*", "");
            var stats = s_statsInBrackets.Match(text);
            if (stats.Success)
            {
                text = text.Replace(stats.Groups[2].Value, "");
            }
            text = text.Replace("/", " ");
            text = CapitalizeSentences(text);
            text = text.Replace("_", " ");
            text = CollapsePeriods(text);
            text = CollapseSpaces(text);
            text = text.Replace(" ,", ",").Trim(); // a minion with no keywords left "227 284 , Golden..."
            return EndSentence(text);
        }

        // A line of its own in bold is a heading or a keyword (Battlecry, Passive): it ends as a sentence, unless the
        // game's own punctuation is there already ("Passive:", or "Taunt," in a list of keywords) or the next line goes
        // on with it ("Battlecry: Discover" and then "a spell"). Other line breaks are only layout.
        private static string JoinLines(string text)
        {
            var lines = text.Split('\n');
            var sb = new StringBuilder();
            for (int i = 0; i < lines.Length - 1; i++)
            {
                var line = s_tags.Replace(lines[i], "");
                bool ends = EndsInBold(lines[i]) && !EndsWithPunctuation(line) && !GoesOn(line, s_tags.Replace(lines[i + 1], "").TrimStart());
                sb.Append(ends ? s_spacesAtTheEnd.Replace(lines[i], "") + Period() : lines[i]);
                sb.Append(' ');
            }
            sb.Append(lines[lines.Length - 1]);
            return sb.ToString();
        }

        // Whether all of the line is bold, or all of it after its last sentence ("Hero Power. Steelskin. <b>Passive</b>").
        // The commas between keywords needn't be.
        private static bool EndsInBold(string line)
        {
            int bold = 0;
            bool words = false, sentence = true;
            for (int i = 0; i < line.Length; i++)
            {
                if (line[i] == '<' && line.IndexOf('>', i) is int end && end > 0)
                {
                    bold += line.Substring(i, end - i + 1) switch { "<b>" => 1, "</b>" => -1, _ => 0 };
                    i = end;
                }
                else if (bold > 0)
                {
                    words |= line[i] != ' ';
                }
                else if (line[i] != ' ' && line[i] != ',')
                {
                    words = false;
                    sentence = SentenceEnds().IndexOf(line[i]) >= 0;
                }
            }
            return words && sentence && bold <= 0; // (bold that goes on in the next line ends there)
        }

        // A sentence doesn't begin with a small letter, or with what ends one. A number goes on with "Battlecry: Discover".
        private static bool GoesOn(string line, string nextLine)
        {
            return nextLine.Length > 0 && (char.IsLower(nextLine[0]) || IsPunctuation(nextLine[0]) || (char.IsDigit(nextLine[0]) && line.Contains(":")));
        }

        private static bool EndsWithPunctuation(string line)
        {
            line = line.TrimEnd();
            return line.Length > 0 && IsPunctuation(line[line.Length - 1]);
        }

        private static bool IsPunctuation(char c) => ",:;，、：；-".IndexOf(c) >= 0 || SentenceEnds().IndexOf(c) >= 0; // ("Choose One -")

        private static string CapitalizeSentences(string text)
        {
            var ends = SentenceEnds();
            var sb = new StringBuilder(text.Length);
            bool newSentence = true;
            foreach (char c in text)
            {
                if (newSentence && char.IsLetterOrDigit(c))
                {
                    sb.Append(char.ToUpper(c));
                    newSentence = false;
                }
                else
                {
                    sb.Append(c);
                }
                if (ends.IndexOf(c) >= 0)
                {
                    newSentence = true;
                }
            }
            return sb.ToString();
        }

        // "..." is read as "dot dot dot" by some voices
        private static string CollapsePeriods(string text)
        {
            var period = Period();
            if (period.Length == 0)
            {
                return text;
            }
            return text.Replace(period + period + period, period).Replace(period + period, period);
        }

        private static string CollapseSpaces(string text)
        {
            var sb = new StringBuilder(text.Length);
            bool space = false;
            foreach (char c in text)
            {
                if (c != ' ' || !space)
                {
                    sb.Append(c);
                }
                space = c == ' ';
            }
            return sb.ToString();
        }

        // With the language's period, unless it already ends as a sentence
        public static string EndSentence(string text)
        {
            if (string.IsNullOrEmpty(text) || SentenceEnds().IndexOf(text[text.Length - 1]) >= 0 || text.EndsWith(".\"", StringComparison.Ordinal) || text.EndsWith(":", StringComparison.Ordinal))
            {
                return text;
            }
            return text + Period();
        }

        // Lines as one text, each ending as a sentence (empty ones left out)
        public static string CombineLines(List<string> lines)
        {
            var ends = SentenceEnds();
            var sb = new StringBuilder();
            foreach (var line in lines)
            {
                if (string.IsNullOrEmpty(line))
                {
                    continue;
                }
                if (sb.Length > 0)
                {
                    if (ends.IndexOf(sb[sb.Length - 1]) < 0)
                    {
                        sb.Append(Period());
                    }
                    sb.Append(' ');
                }
                sb.Append(line);
            }
            return sb.ToString();
        }

        public static string CombineSentences(string a, string b)
        {
            if (a.Length == 0)
            {
                return b;
            }
            if (b.Length == 0)
            {
                return a;
            }
            return SentenceEnds().IndexOf(a[a.Length - 1]) >= 0 ? $"{a} {b}" : $"{a}{Period()} {b}";
        }

        public static string CombineWordsWithColon(string a, string b) => $"{a}: {b}";

        public static string CombineWordsWithComma(string a, string b) => $"{a} ; {b}";

        // "a, b and c"
        public static string HumanizeList(IReadOnlyList<string> list)
        {
            if (list.Count == 0)
            {
                return "";
            }
            if (list.Count == 1)
            {
                return list[0];
            }
            var separator = ListSeparator();
            var sb = new StringBuilder();
            for (int i = 0; i < list.Count - 1; i++)
            {
                if (i != 0)
                {
                    sb.Append(separator).Append(' ');
                }
                sb.Append(list[i]);
            }
            return sb.Append(' ').Append(ListFinalSeparator()).Append(' ').Append(list[list.Count - 1]).ToString();
        }
    }
}
