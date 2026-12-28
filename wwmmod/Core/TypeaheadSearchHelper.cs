using System;
using System.Collections.Generic;
using System.Text;

namespace VI_Millionaire
{
    /// <summary>
    /// Type-to-search inside a list, the way a screen-reader user expects it from a desktop
    /// list box: letters accumulate, matches are ranked, and the buffer forgets itself after a
    /// few seconds of silence.
    /// </summary>
    public class TypeaheadSearchHelper
    {
        private enum MatchType { None, FirstWord, OtherWord, Anywhere }

        /// <summary>How long a partial search survives without another keystroke.</summary>
        private const float AutoResetSeconds = 3f;

        private static readonly char[] WordSeparators =
        {
            ' ', '-', '_', '(', ')', '[', ']', '/', '\\', '.', ',', ':', '\''
        };

        private string searchBuffer = "";
        private string lastFailedSearch = "";
        private float lastInputTime;
        private readonly List<int> matchingIndices = new List<int>();
        private int currentMatchIndex;

        public bool HasActiveSearch
        {
            get { return !string.IsNullOrEmpty(searchBuffer); }
        }

        public bool HasNoMatches
        {
            get { return HasActiveSearch && matchingIndices.Count == 0; }
        }

        public string SearchBuffer
        {
            get { return searchBuffer; }
        }

        public string LastFailedSearch
        {
            get { return lastFailedSearch; }
        }

        public int MatchCount
        {
            get { return matchingIndices.Count; }
        }

        /// <summary>One-based position within the match set, or 0 when there are no matches.</summary>
        public int CurrentMatchPosition
        {
            get { return matchingIndices.Count <= 0 ? 0 : currentMatchIndex + 1; }
        }

        /// <summary>
        /// Adds a character to the search. Returns false when nothing matched, in which case the
        /// buffer is discarded so the next keystroke starts a fresh search rather than compounding
        /// a typo.
        /// </summary>
        public bool ProcessCharacterInput(char c, IList<string> labels, out int newIndex)
        {
            newIndex = -1;

            float now = Now();
            if (HasActiveSearch && now - lastInputTime > AutoResetSeconds) ClearSearch();
            lastInputTime = now;

            searchBuffer += char.ToLowerInvariant(c);
            FindMatches(labels);

            if (matchingIndices.Count > 0)
            {
                currentMatchIndex = 0;
                newIndex = matchingIndices[0];
                return true;
            }

            lastFailedSearch = searchBuffer;
            ClearSearch();
            return false;
        }

        public bool ProcessBackspace(IList<string> labels, out int newIndex)
        {
            newIndex = -1;
            if (!HasActiveSearch) return false;

            searchBuffer = searchBuffer.Substring(0, searchBuffer.Length - 1);
            lastInputTime = Now();

            if (searchBuffer.Length == 0)
            {
                ClearSearch();
                return true;
            }

            FindMatches(labels);
            if (matchingIndices.Count > 0)
            {
                currentMatchIndex = 0;
                newIndex = matchingIndices[0];
            }
            return true;
        }

        public void ClearSearch()
        {
            searchBuffer = "";
            matchingIndices.Clear();
            currentMatchIndex = 0;
        }

        /// <summary>Clears an active search and says so. Returns false when there was none.</summary>
        public bool ClearSearchAndAnnounce()
        {
            if (!HasActiveSearch) return false;
            ClearSearch();
            Speech.Say(Loc.Get(Str.SearchCleared));
            return true;
        }

        public int GetNextMatch(int currentIndex)
        {
            if (matchingIndices.Count == 0) return -1;

            int at = matchingIndices.IndexOf(currentIndex);
            if (at >= 0)
            {
                currentMatchIndex = (at + 1) % matchingIndices.Count;
            }
            else
            {
                currentMatchIndex = 0;
                for (int i = 0; i < matchingIndices.Count; i++)
                {
                    if (matchingIndices[i] > currentIndex) { currentMatchIndex = i; break; }
                }
            }
            return matchingIndices[currentMatchIndex];
        }

        public int GetPreviousMatch(int currentIndex)
        {
            if (matchingIndices.Count == 0) return -1;

            int at = matchingIndices.IndexOf(currentIndex);
            if (at >= 0)
            {
                currentMatchIndex = (at - 1 + matchingIndices.Count) % matchingIndices.Count;
            }
            else
            {
                currentMatchIndex = matchingIndices.Count - 1;
                for (int i = matchingIndices.Count - 1; i >= 0; i--)
                {
                    if (matchingIndices[i] < currentIndex) { currentMatchIndex = i; break; }
                }
            }
            return matchingIndices[currentMatchIndex];
        }

        /// <summary>The tail a caller appends when a search is running, e.g. "2 of 5 matches for si".</summary>
        public string DescribeMatches()
        {
            if (!HasActiveSearch) return "";
            if (HasNoMatches) return Loc.Format(Str.NoMatchesFor, searchBuffer);
            return Loc.Format(Str.MatchesFor, CurrentMatchPosition, MatchCount, searchBuffer);
        }

        private void FindMatches(IList<string> labels)
        {
            matchingIndices.Clear();
            if (labels == null) return;

            List<int> firstWord = new List<int>();
            List<int> otherWord = new List<int>();
            List<int> anywhere = new List<int>();

            for (int i = 0; i < labels.Count; i++)
            {
                switch (Classify(searchBuffer, labels[i]))
                {
                    case MatchType.FirstWord: firstWord.Add(i); break;
                    case MatchType.OtherWord: otherWord.Add(i); break;
                    case MatchType.Anywhere: anywhere.Add(i); break;
                }
            }

            // Ranked, not sorted by index: a label that starts with the search is what the player
            // meant far more often than one that merely contains it.
            matchingIndices.AddRange(firstWord);
            matchingIndices.AddRange(otherWord);
            matchingIndices.AddRange(anywhere);
        }

        private static MatchType Classify(string search, string label)
        {
            if (string.IsNullOrEmpty(search) || string.IsNullOrEmpty(label)) return MatchType.None;

            string needle = search.ToLowerInvariant();
            string haystack = StripParentheticals(label.ToLowerInvariant().Trim());

            if (haystack.StartsWith(needle, StringComparison.Ordinal)) return MatchType.FirstWord;

            string[] words = haystack.Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length > 0 && words[0].StartsWith(needle, StringComparison.Ordinal)) return MatchType.FirstWord;

            for (int i = 1; i < words.Length; i++)
            {
                if (words[i].StartsWith(needle, StringComparison.Ordinal)) return MatchType.OtherWord;
            }

            if (label.ToLowerInvariant().Contains(needle)) return MatchType.Anywhere;

            return MatchType.None;
        }

        /// <summary>
        /// Drops "(purchased)"-style suffixes so a search matches the name a player would type
        /// rather than the status the mod appended.
        /// </summary>
        private static string StripParentheticals(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('(') < 0) return text;

            StringBuilder sb = new StringBuilder(text.Length);
            int depth = 0;

            foreach (char c in text)
            {
                if (c == '(') { depth++; continue; }
                if (c == ')') { if (depth > 0) depth--; continue; }
                if (depth == 0) sb.Append(c);
            }

            return sb.ToString().Trim();
        }

        private static float Now()
        {
            try { return UnityEngine.Time.realtimeSinceStartup; }
            catch { return 0f; }
        }
    }
}
