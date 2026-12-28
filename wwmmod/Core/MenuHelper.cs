using System;
using System.Collections.Generic;
using System.Text;

namespace VI_Millionaire
{
    /// <summary>Cursor movement and phrasing shared by every screen.</summary>
    public static class MenuHelper
    {
        /// <summary>
        /// "3 of 8", or an empty string when the player has turned positions off.
        /// </summary>
        /// <remarks>
        /// Callers must cope with the empty string rather than concatenating blindly, or a player
        /// who turned positions off hears a trailing ". " on every item.
        /// </remarks>
        public static string FormatPosition(int index, int total)
        {
            if (!AccessSettings.AnnouncePosition) return "";
            if (total <= 0) return "";
            return Loc.Format(Str.PositionOf, index + 1, total);
        }

        /// <summary>Joins announcement fragments, dropping empties and not stacking punctuation.</summary>
        public static string Join(params string[] parts)
        {
            if (parts == null) return "";
            StringBuilder sb = new StringBuilder();

            foreach (string part in parts)
            {
                if (string.IsNullOrEmpty(part)) continue;
                string trimmed = part.Trim();
                if (trimmed.Length == 0) continue;

                if (sb.Length > 0)
                {
                    char tail = sb[sb.Length - 1];
                    if (tail != '.' && tail != ',' && tail != ':' && tail != '!' && tail != '?') sb.Append('.');
                    sb.Append(' ');
                }
                sb.Append(trimmed);
            }

            return sb.ToString();
        }

        /// <summary>
        /// Next index, honouring the wrap preference. When wrap is off the index does not move,
        /// which the caller reports as "end of list" rather than silently re-reading the item.
        /// </summary>
        public static int SelectNext(int currentIndex, int count)
        {
            if (count <= 0) return 0;
            if (currentIndex < count - 1) return currentIndex + 1;
            return AccessSettings.WrapNavigation ? 0 : currentIndex;
        }

        public static int SelectPrevious(int currentIndex, int count)
        {
            if (count <= 0) return 0;
            if (currentIndex > 0) return currentIndex - 1;
            return AccessSettings.WrapNavigation ? count - 1 : currentIndex;
        }

        public static int JumpToFirst()
        {
            return 0;
        }

        public static int JumpToLast(int count)
        {
            return count <= 0 ? 0 : count - 1;
        }

        public static int Clamp(int index, int count)
        {
            if (count <= 0) return 0;
            if (index < 0) return 0;
            if (index >= count) return count - 1;
            return index;
        }

        /// <summary>
        /// The answer letter for a zero-based index. Falls back to a number past D so an unusual
        /// question with more than four answers still reads sensibly.
        /// </summary>
        public static string AnswerLetter(int index)
        {
            switch (index)
            {
                case 0: return "A";
                case 1: return "B";
                case 2: return "C";
                case 3: return "D";
                default: return index >= 0 ? (index + 1).ToString() : "";
            }
        }

        /// <summary>
        /// Turns an engine identifier into something a screen reader can pronounce.
        /// </summary>
        /// <remarks>
        /// The old code spoke enum names raw, so the options menu said "AUDIO" and the lifeline
        /// strip said "FIFTY_FIFTY". Most screen readers spell all-caps tokens out letter by
        /// letter, so a player heard "eff eye eff tee wye underscore...". This produces
        /// "Fifty fifty" and "Audio" instead.
        /// </remarks>
        public static string Humanize(object value)
        {
            if (value == null) return "";
            string raw = value.ToString();
            if (string.IsNullOrEmpty(raw)) return "";

            raw = raw.Replace('_', ' ').Replace('-', ' ');

            StringBuilder sb = new StringBuilder(raw.Length + 8);
            bool startOfWord = true;
            bool previousWasLower = false;

            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];

                if (c == ' ')
                {
                    if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
                    startOfWord = true;
                    previousWasLower = false;
                    continue;
                }

                // Split camelCase and PascalCase runs so "AskTheHost" reads as three words.
                if (char.IsUpper(c) && previousWasLower)
                {
                    sb.Append(' ');
                    startOfWord = true;
                }

                sb.Append(startOfWord ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c));

                previousWasLower = char.IsLower(c) || char.IsDigit(c);
                startOfWord = false;
            }

            return sb.ToString().Trim();
        }

        /// <summary>
        /// Makes game-authored text safe to speak.
        /// </summary>
        /// <remarks>
        /// Two things go wrong with raw Unity UI text. Rich-text markup is read aloud verbatim,
        /// so a highlighted answer becomes "less than color equals red greater than Zeus".
        /// And embedded newlines make some readers pause oddly mid-phrase.
        ///
        /// This deliberately does not strip leading punctuation. The old code trimmed everything
        /// up to the first letter or digit, which silently ate the currency symbol off answers
        /// like "€500" — in a money quiz that is the part that matters.
        /// </remarks>
        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";

            StringBuilder sb = new StringBuilder(text.Length);

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];

                if (c == '<')
                {
                    // Only treat this as markup if a matching '>' follows on the same line;
                    // a stray '<' in real content should survive.
                    int close = text.IndexOf('>', i + 1);
                    int newline = text.IndexOf('\n', i + 1);
                    if (close > i && (newline < 0 || close < newline))
                    {
                        i = close;
                        continue;
                    }
                }

                if (c == '\r') continue;
                if (c == '\n' || c == '\t')
                {
                    if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
                    continue;
                }

                if (c == ' ' && sb.Length > 0 && sb[sb.Length - 1] == ' ') continue;

                sb.Append(c);
            }

            return sb.ToString().Trim();
        }

        /// <summary>
        /// Reads a slider as a percentage regardless of whether the game stores it as 0-1 or
        /// 0-100. The old code assumed 0-100, so a normalised slider announced every volume
        /// as "0 percent".
        /// </summary>
        public static int SliderPercent(float value, float min, float max)
        {
            if (max <= min)
            {
                // No usable range: treat 0-1 as a fraction and anything larger as already a percent.
                return value <= 1f ? (int)Math.Round(value * 100f) : (int)Math.Round(value);
            }

            float fraction = (value - min) / (max - min);
            if (fraction < 0f) fraction = 0f;
            if (fraction > 1f) fraction = 1f;
            return (int)Math.Round(fraction * 100f);
        }

        /// <summary>Pulls the labels out of a list of items, for the typeahead index.</summary>
        public static List<string> LabelsOf(IList<AccessItem> items)
        {
            List<string> labels = new List<string>();
            if (items == null) return labels;
            for (int i = 0; i < items.Count; i++)
            {
                labels.Add(items[i] != null ? items[i].Label : "");
            }
            return labels;
        }
    }
}
