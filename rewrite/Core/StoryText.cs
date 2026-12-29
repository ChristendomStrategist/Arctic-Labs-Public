using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace HearthstoneAccess.Core
{
    // The Journal's story and its quests as they're said, made from the texts the game's pages draw. A goal there is
    // "Draw 40 cards.\n<i>(Black Empire +1, Ranked +1)</i>": what to do, and in brackets what counts for more.
    public static class StoryText
    {
        private static readonly Regex s_markup = new Regex("<[^>]*>");
        private static readonly Regex s_dotsBefore = new Regex("(^|[\\s\"“(])(?:\\.\\.\\.|…)(?=\\w)");

        // What to do, how far it is (steps: how many are needed, more than one when there's more to win after the first),
        // then what counts for more. "collected" is the thing that's collected, which the page draws beside the count.
        public static string Goal(string text, int progress, IReadOnlyList<int> steps, string collected = null)
        {
            var parts = Split(text);
            string goal = parts[0];
            if (steps != null && steps.Count > 0)
            {
                bool named = string.IsNullOrEmpty(collected) || Loosely(goal).Contains(Loosely(collected));
                goal = SpokenText.CombineSentences(goal, Progress(named ? null : collected, progress, steps));
            }
            return SpokenText.CombineSentences(goal, parts[1]);
        }

        // ... for a quest that hasn't started
        public static string Goal(string text) => Goal(text, 0, null);

        private static string Progress(string collected, int progress, IReadOnlyList<int> steps)
        {
            string count = Text.Get("ACCESSIBILITY_REWRITE_STORY_PROGRESS", "{0} of {1}", progress, steps[0]);
            if (steps.Count > 1)
            {
                var rest = new List<string>();
                foreach (int step in steps)
                {
                    rest.Add(step.ToString());
                }
                count = Text.Get("ACCESSIBILITY_REWRITE_STORY_PROGRESS_STEPS", "{0} so far, with a reward at {1}", progress, SpokenText.HumanizeList(rest));
            }
            return collected == null ? count : SpokenText.CombineWordsWithColon(collected, count);
        }

        // The first line, without the full stop it ends with, and what's in brackets on the second one
        private static string[] Split(string text)
        {
            text = Plain(text);
            int end = text.IndexOf('\n');
            string goal = (end < 0 ? text : text.Substring(0, end)).Trim();
            string more = end < 0 ? "" : text.Substring(end + 1).Replace('\n', ' ').Trim();
            if (more.StartsWith("(") && more.EndsWith(")"))
            {
                more = more.Substring(1, more.Length - 2).Trim();
            }
            return new[] { goal, more };
        }

        // "Collect 3 Scrolls of Y'Shaarj" already names a "Scroll of Y'Shaarj"
        private static string Loosely(string text) => Regex.Replace(text.ToLowerInvariant(), "s\\b", "");

        // (dots before a word would end a sentence that hasn't begun: "...you must help")
        private static string Plain(string text) => s_dotsBefore.Replace(s_markup.Replace(text ?? "", ""), "$1").Replace("\r", "");

        // A name that its page breaks in two ("2v2 Brawl\n(Pre-Built)")
        public static string Name(string text) => Regex.Replace(Plain(text), "\\s+", " ").Trim();

        // Whether these lines say it already, however either is punctuated
        public static bool IsSaid(IEnumerable<string> lines, string text) => Bare(string.Concat(lines)).Contains(Bare(text));

        private static string Bare(string text) => Regex.Replace(text, "[^\\p{L}\\p{N}]+", "").ToLowerInvariant();

        // A page's text, a line for each of its paragraphs. A list ("Format:\n• Wild\n• Deck Builder") is one line.
        public static List<string> Paragraphs(string text)
        {
            var paragraphs = new List<string>();
            foreach (var block in Plain(text).Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                string said = "";
                foreach (var part in block.Split('\n'))
                {
                    var line = part.Trim(' ', '\t', '•');
                    if (line.Length > 0)
                    {
                        said = said.EndsWith(":") ? said + " " + line : SpokenText.CombineSentences(said, line);
                    }
                }
                if (said.Length > 0)
                {
                    paragraphs.Add(said);
                }
            }
            return paragraphs;
        }

        // What there is now that wasn't there before, in its order
        public static List<string> New(IEnumerable<string> before, IEnumerable<string> now)
        {
            var known = new List<string>(before);
            var added = new List<string>();
            foreach (var line in now)
            {
                if (!known.Remove(line))
                {
                    added.Add(line);
                }
            }
            return added;
        }
    }
}
