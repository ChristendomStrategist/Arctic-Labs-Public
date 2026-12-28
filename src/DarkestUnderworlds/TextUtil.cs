using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace DarkestUnderworlds
{
    /// <summary>Turns the game's display text (Godot BBCode, glyph images, markup) into speech.</summary>
    internal static class TextUtil
    {
        // Glyph images the game puts into text (StringExtensions.ReplaceGlyphs), by file name,
        // spoken with the names the game's own Help uses for them.
        private static readonly Dictionary<string, string> Glyphs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "speech_glyph", "Flashback" },
            { "connection_glyph", "Connections" },
            { "inventory_glyph", "Inventory" },
            { "card_big_corner_fire", "Crisis" },
            { "InsightGlyph", "Insight" },
            { "TimeGlyph", "Time" },
            { "card_big_corner_flag", "Must Win" },
            { "DrawTileIcon", "" }, // decorates "Draw a tile" notes; the words are there already
            { "HeroDeckGlyph", "Hero Bag" },
            { "TeamDeckGlyph", "Team Bag" },
            { "StoryDeckGlyph", "Story Bag" },
            { "SupplyGlyph", "Supplies" },
            { "GatewayGlyph", "Gateway" },
            { "SingleGlyph", "One Use" },
            { "BookmarkGlyph", "Bookmark" },
            { "A", "A button" },
            { "B", "B button" },
            { "LT", "left trigger" },
            { "RT", "right trigger" },
            { "X", "X button" },
            { "Y", "Y button" },
            { "Dpad", "D-pad" },
            { "Menu", "Menu button" },
            { "StickR", "right stick" },
            { "View", "View button" },
        };

        // The same symbols in raw (not yet replaced) text.
        private static readonly (string token, string word)[] RawGlyphs =
        {
            ("FLASHBACK", "Flashback"), ("CONNECTIONS", "Connections"), ("INVENTORY", "Inventory"),
            ("CRISIS", "Crisis"), ("INSIGHT", "Insight"), ("MUSTWIN", "Must Win"), ("DRAWCARD", "Draw a tile"),
            ("HERODECK", "Hero Bag"), ("TEAMDECK", "Team Bag"), ("STORYDECK", "Story Bag"), ("SUPPLY", "Supplies"),
            ("GATEWAY", "Gateway"), ("ONEUSE", "One Use"), ("BOOKMARK", "Bookmark"),
        };

        private static readonly Regex ImgTag = new Regex(@"\[img[^\]]*\]([^\[]*)\[/img\]", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex AnyTag = new Regex(@"\[/?[a-zA-Z_][a-zA-Z0-9_]*(?:[ =][^\[\]]*)?\]", RegexOptions.Compiled);
        private static readonly Regex Spaces = new Regex(@"[ \t ]+", RegexOptions.Compiled);
        private static readonly Regex SpaceBeforePunct = new Regex(@" ([.,;:!?)])", RegexOptions.Compiled);

        /// <summary>BBCode to plain text, keeping line breaks.</summary>
        public static string StripBBCode(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string s = text;
            s = ImgTag.Replace(s, m =>
            {
                string word = GlyphWord(m.Groups[1].Value);
                // Help text writes the name and then the symbol ("Connections CONNECTIONS"); say it once.
                string before = AnyTag.Replace(s.Substring(0, m.Index), "").TrimEnd();
                if (word.Length > 0 && SaysAlready(before, word)) return " ";
                // A symbol ending a line marks it ("…makes other plays easier" + Inventory); set it apart.
                string rest = AnyTag.Replace(s.Substring(m.Index + m.Length), "");
                int eol = rest.IndexOf('\n');
                bool endsLine = (eol >= 0 ? rest.Substring(0, eol) : rest).Trim().Length == 0;
                if (word.Length > 0 && endsLine && before.Length > 0 && !".!?:;,…(".Contains(before[before.Length - 1]))
                    return ", " + word + " ";
                return " " + word + " ";
            });
            s = s.Replace("[br]", "\n").Replace("[p]", "\n").Replace("[/p]", "\n");
            s = AnyTag.Replace(s, "");
            s = s.Replace("[lb]", "[").Replace("[rb]", "]");
            return s;
        }

        /// <summary>"…of Connections" before a Connections symbol, "Flashbacks" before Flashback.</summary>
        private static bool SaysAlready(string before, string word)
        {
            if (before.EndsWith(word, StringComparison.OrdinalIgnoreCase)) return true;
            int space = before.LastIndexOfAny(new[] { ' ', '\n', '(' });
            string last = (space >= 0 ? before.Substring(space + 1) : before).TrimEnd('.', ',', ':', ';', ')');
            return word.IndexOf(' ') < 0 && last.StartsWith(word, StringComparison.OrdinalIgnoreCase);
        }

        private static string GlyphWord(string path)
        {
            string file = path.Trim();
            int slash = file.LastIndexOf('/');
            if (slash >= 0) file = file.Substring(slash + 1);
            int dot = file.LastIndexOf('.');
            if (dot > 0) file = file.Substring(0, dot);
            if (Glyphs.TryGetValue(file, out string word)) return word;
            foreach (string suffix in new[] { "-Xbox", "-Deck" })
            {
                if (file.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) &&
                    Glyphs.TryGetValue(file.Substring(0, file.Length - suffix.Length), out word))
                    return word;
            }
            return "";
        }

        /// <summary>Game markup (BBCode, symbols) to one line of speech.</summary>
        public static string ForSpeech(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string s = StripBBCode(text);
            s = s.Replace("​", "").Replace("︎", "").Replace("️", "").Replace("­", "");
            s = s.Replace("•••", "Continue").Replace("ℹ", "info");
            s = JoinLines(s);
            s = Spaces.Replace(s, " ").Trim();
            // a symbol removed before punctuation leaves "insight ." behind
            s = SpaceBeforePunct.Replace(s, "$1");
            return s;
        }

        /// <summary>Line breaks become sentence breaks so lines do not run together.</summary>
        private static string JoinLines(string s)
        {
            if (s.IndexOf('\n') < 0 && s.IndexOf('\r') < 0) return s;
            var sb = new StringBuilder();
            foreach (string raw in s.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                if (sb.Length > 0)
                {
                    char last = sb[sb.Length - 1];
                    if (!".!?:;,…\"”’)".Contains(last)) sb.Append('.');
                    sb.Append(' ');
                }
                sb.Append(line);
            }
            return sb.ToString();
        }

        /// <summary>Splits BBCode text into its non-empty plain lines.</summary>
        public static List<string> Lines(string text)
        {
            var result = new List<string>();
            foreach (string raw in StripBBCode(text).Replace("\r", "").Split('\n'))
            {
                string line = Spaces.Replace(raw, " ").Trim();
                if (line.Length > 0) result.Add(line);
            }
            return result;
        }

        private static readonly Regex UrlTag = new Regex(@"\[url(?:=""?([^\]""]+)""?)?\]([^\[]*)\[/url\]", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>The first link in BBCode text ([url=...]...[/url] or [url]...[/url]), or null.</summary>
        public static string FirstLink(string bbcode)
        {
            if (string.IsNullOrEmpty(bbcode)) return null;
            Match m = UrlTag.Match(bbcode);
            if (!m.Success) return null;
            string url = m.Groups[1].Success && m.Groups[1].Value.Length > 0 ? m.Groups[1].Value : m.Groups[2].Value;
            url = url.Trim();
            if (url.Length == 0) return null;
            if (!url.Contains("://")) url = "https://" + url;
            return url;
        }

        /// <summary>Raw game strings may still hold symbol tokens (FLASHBACK, SUPPLY...).</summary>
        public static string ReplaceRawGlyphs(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            foreach (var (token, word) in RawGlyphs)
                text = Regex.Replace(text, @"\b" + token + @"\b", word);
            return text;
        }

        public static string Join(params string[] parts)
        {
            var sb = new StringBuilder();
            foreach (string p in parts)
            {
                if (string.IsNullOrWhiteSpace(p)) continue;
                string t = p.Trim();
                if (sb.Length > 0)
                {
                    char last = sb[sb.Length - 1];
                    sb.Append(".!?:;,…".Contains(last) ? " " : ", ");
                }
                sb.Append(t);
            }
            return sb.ToString();
        }

        public static bool EndsSentence(string t)
        {
            t = t?.TrimEnd() ?? "";
            return t.Length > 0 && ".?!…".IndexOf(t[t.Length - 1]) >= 0;
        }

        /// <summary>"1 win", "2 wins".</summary>
        public static string Count(int n, string singular, string plural = null) =>
            n + " " + (n == 1 ? singular : (plural ?? singular + "s"));
    }
}
