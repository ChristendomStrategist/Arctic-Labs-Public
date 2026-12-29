using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace HearthstoneAccess.Core
{
    // The text side of keeping other people's names out of the log, which can be sent to the project's GitHub page.
    // Mod/LogPrivacy.cs gathers the names from the game and cleans each line as it's written; Mod/LogReport.cs reads
    // the log back for a bug report. No game or Unity here, so the tests check it.
    public static class LogText
    {
        // A name to replace and what it becomes ("[friend]")
        public struct Name
        {
            public string Full;
            public string Label;
        }

        // Names by first character, longest first in each list (a full name before a shorter name it starts with)
        public static Dictionary<char, Name[]> Index(IEnumerable<KeyValuePair<string, string>> names)
        {
            var lists = new Dictionary<char, List<Name>>();
            foreach (var pair in names)
            {
                if (string.IsNullOrEmpty(pair.Key))
                {
                    continue;
                }
                if (!lists.TryGetValue(pair.Key[0], out var list))
                {
                    lists[pair.Key[0]] = list = new List<Name>();
                }
                list.Add(new Name { Full = pair.Key, Label = pair.Value });
            }
            var index = new Dictionary<char, Name[]>();
            foreach (var pair in lists)
            {
                pair.Value.Sort((a, b) => b.Full.Length.CompareTo(a.Full.Length));
                index[pair.Key] = pair.Value.ToArray();
            }
            return index;
        }

        // Each name where it stands as a whole word (not inside another word): "Gem" in "Gem 1 of 29.", not in
        // "Gemstone". In languages written without spaces between words, or with particles joined to names (Chinese,
        // Japanese, Korean, Thai), a name is followed or preceded by a letter: "Gem上线了", "테스트님이". Next to such a letter,
        // or when the name's own first or last letter is one, it still counts as a whole word.
        public static string ReplaceNames(string text, Dictionary<char, Name[]> index)
        {
            if (string.IsNullOrEmpty(text) || index == null || index.Count == 0)
            {
                return text;
            }
            StringBuilder result = null;
            int copied = 0;
            int i = 0;
            while (i < text.Length)
            {
                if ((i == 0 || WordBreak(text[i - 1], text[i])) && index.TryGetValue(text[i], out var names))
                {
                    bool replaced = false;
                    foreach (var name in names)
                    {
                        int end = i + name.Full.Length;
                        if (end <= text.Length && string.CompareOrdinal(text, i, name.Full, 0, name.Full.Length) == 0 &&
                            (end == text.Length || WordBreak(text[end], name.Full[name.Full.Length - 1])))
                        {
                            if (result == null)
                            {
                                result = new StringBuilder(text.Length);
                            }
                            result.Append(text, copied, i - copied).Append(name.Label);
                            copied = end;
                            i = end;
                            replaced = true;
                            break;
                        }
                    }
                    if (replaced)
                    {
                        continue;
                    }
                }
                i++;
            }
            if (result == null)
            {
                return text;
            }
            result.Append(text, copied, text.Length - copied);
            return result.ToString();
        }

        // A name or a chat message as the log has it once it's said, at the start of a sentence and inside one: tidied
        // (SpokenText.Tidy gives each sentence a capital, so "gem" becomes "Gem" at the start of one), without the full
        // stop it gets at the end, as more may follow it ("... 3 of 7")
        public static string[] AsSaid(string text)
        {
            return string.IsNullOrEmpty(text) ? new string[0] : new[] { WithoutPeriod(SpokenText.Tidy(text)), WithoutPeriod(InsideSentence(text)) };
        }

        private static string InsideSentence(string text)
        {
            var tidied = SpokenText.Tidy("X " + text);
            return tidied.Length > 2 ? tidied.Substring(2) : "";
        }

        private static string WithoutPeriod(string text)
        {
            var period = SpokenText.Period();
            return period.Length > 0 && text.EndsWith(period, StringComparison.Ordinal) ? text.Substring(0, text.Length - period.Length) : text;
        }

        // Whether a name's edge letter (its first or last) can end a word next to this neighbour
        private static bool WordBreak(char neighbour, char edge)
        {
            return !char.IsLetterOrDigit(neighbour) || !char.IsLetterOrDigit(edge) || WithoutSpaces(neighbour) || WithoutSpaces(edge);
        }

        // Letters of the scripts written without spaces between words, or with particles joined to a name: Chinese
        // characters, Japanese kana, Korean Hangul, Thai
        private static bool WithoutSpaces(char c)
        {
            if (c < '\u0E00')
            {
                return false; // below them all (most letters)
            }
            return (c >= '\u0E00' && c <= '\u0E7F')     // Thai
                || (c >= '\u1100' && c <= '\u11FF')     // Hangul jamo
                || (c >= '\u3040' && c <= '\u30FF')     // hiragana and katakana
                || (c >= '\u3130' && c <= '\u318F')     // Hangul compatibility jamo
                || (c >= '\u31F0' && c <= '\u31FF')     // katakana extensions
                || (c >= '\u3400' && c <= '\u4DBF')     // CJK ideographs, extension A
                || (c >= '\u4E00' && c <= '\u9FFF')     // CJK ideographs
                || (c >= '\uAC00' && c <= '\uD7AF')     // Hangul syllables
                || (c >= '\uF900' && c <= '\uFAFF')     // CJK compatibility ideographs
                || (c >= '\uFF66' && c <= '\uFF9F');    // halfwidth katakana
        }

        // A BattleTag, even one the game didn't list (a name, # and its number). Some lists show it with a
        // space before the #, and numbers can have 7 digits. Not a colour like <color=#123456>.
        private static readonly Regex s_battleTag = new Regex(@"[^\s<>=#""'(),.:;!?\[\]{}|/\\]+ ?#\d{3,9}(?!\d)");

        // The number left after a name that was already replaced ("[friend]#1234"): with the name, it's a whole BattleTag
        private static readonly Regex s_tagNumber = new Regex(@"(\[(?:you|friend|player)\]) ?#\d{3,9}(?!\d)");

        public static string ReplaceBattleTags(string text, string label)
        {
            return string.IsNullOrEmpty(text) || text.IndexOf('#') < 0 ? text : s_battleTag.Replace(s_tagNumber.Replace(text, "$1"), label);
        }

        // A folder's path (the home folder holds the computer's user name), in any letter case
        public static string ReplaceFolder(string text, string folder, string with)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(folder) || text.IndexOf(folder, StringComparison.OrdinalIgnoreCase) < 0)
            {
                return text;
            }
            return Regex.Replace(text, Regex.Escape(folder), with.Replace("$", "$$"), RegexOptions.IgnoreCase);
        }

        // ---- reading the log back (lines are "HH:mm:ss.fff LEVEL message")

        public static bool Stamped(string line) => line != null && line.Length >= 13 && char.IsDigit(line[0]) && line[2] == ':' && line[5] == ':' && line[8] == '.';

        // An error line's message without the time and the repeat count ("(seen 5 times...)"), or null
        public static string ErrorKey(string entry)
        {
            if (entry == null || entry.Length < 17 || string.CompareOrdinal(entry, 12, " ERR ", 0, 5) != 0)
            {
                return null;
            }
            var key = entry.Substring(17).Trim();
            int newline = key.IndexOf('\n');
            if (newline >= 0)
            {
                key = key.Substring(0, newline);
            }
            int seen = key.IndexOf(" (seen ", StringComparison.Ordinal);
            return seen > 0 ? key.Substring(0, seen) : key;
        }

        // One entry per log line, with the lines after it that have no time (an error's stack trace). The marker line
        // (written first in every file, and before each session's start line) begins lines written with names left
        // out. A session start line without the marker before it (an older version, run after this one) begins lines
        // that aren't taken, up to the next marker. The marker lines themselves aren't entries.
        public static List<string> Entries(string text, string marker)
        {
            var entries = new List<string>();
            var markerEnd = " INFO " + marker;
            bool clean = true;
            bool afterMarker = false;
            StringBuilder pending = null;
            bool pendingClean = false;
            foreach (var raw in (text ?? "").Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                if (line.Length == 0)
                {
                    continue;
                }
                if (!Stamped(line))
                {
                    pending?.Append('\n').Append(line);
                    continue;
                }
                if (pending != null && pendingClean)
                {
                    entries.Add(pending.ToString());
                }
                pending = null;
                if (line.EndsWith(markerEnd, StringComparison.Ordinal))
                {
                    clean = true;
                    afterMarker = true;
                    continue;
                }
                if (StartsSession(line))
                {
                    clean = afterMarker;
                }
                afterMarker = false;
                pending = new StringBuilder(line);
                pendingClean = clean;
            }
            if (pending != null && pendingClean)
            {
                entries.Add(pending.ToString());
            }
            return entries;
        }

        // A session's start line: "... INFO Hearthstone Maccess 37.2 starting. Game ...", or with the mod's name up to
        // Rewrite 0.4.1
        private static readonly string[] s_names = { " INFO Hearthstone Maccess ", " INFO Hearthstone Access " };

        private static bool StartsSession(string line)
        {
            foreach (var name in s_names)
            {
                if (string.CompareOrdinal(line, 12, name, 0, name.Length) == 0)
                {
                    return line.IndexOf(" starting", StringComparison.Ordinal) > 0;
                }
            }
            return false;
        }
    }
}
