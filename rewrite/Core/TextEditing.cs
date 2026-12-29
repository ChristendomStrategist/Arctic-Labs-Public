using System;

namespace HearthstoneAccess.Core
{
    // What's in a text box: its text, the cursor, and the other end of the selection (the same place without one)
    public struct TextState
    {
        public string Typed;
        public int Anchor;
        public int Caret;

        public int Start => Math.Min(Anchor, Caret);
        public int End => Math.Max(Anchor, Caret);
        public bool HasSelection => Anchor != Caret;
        public string Selected => Typed.Substring(Start, End - Start);
        public bool Same(TextState other) => Typed == other.Typed && Anchor == other.Anchor && Caret == other.Caret;
    }

    // Where the words are in a text box, and what a key changed in it. A word is everything between two spaces, as in a
    // plain Windows text box, so moving by word never passes a sign without saying it.
    public static class TextEditing
    {
        // The start of the word before the cursor
        public static int PreviousWord(string text, int at)
        {
            while (at > 0 && char.IsWhiteSpace(text[at - 1]))
            {
                at--;
            }
            return WordStart(text, at);
        }

        // The next word's start, where Windows goes, or this one's end, where a Mac goes
        public static int NextWord(string text, int at, bool toItsEnd)
        {
            if (!toItsEnd)
            {
                at = WordEnd(text, at);
            }
            while (at < text.Length && char.IsWhiteSpace(text[at]))
            {
                at++;
            }
            return toItsEnd ? WordEnd(text, at) : at;
        }

        // The word that starts at the cursor, or the one that ends there; empty between spaces
        public static string WordAt(string text, int at, bool endsThere)
        {
            int start = endsThere ? WordStart(text, at) : at, end = endsThere ? at : WordEnd(text, at);
            return text.Substring(start, end - start);
        }

        private static int WordStart(string text, int at)
        {
            while (at > 0 && !char.IsWhiteSpace(text[at - 1]))
            {
                at--;
            }
            return at;
        }

        private static int WordEnd(string text, int at)
        {
            while (at < text.Length && !char.IsWhiteSpace(text[at]))
            {
                at++;
            }
            return at;
        }

        // What a key put in and took out: the cursor is right after what was put in
        public static void ChangedByKey(TextState before, TextState now, out string added, out string removed)
        {
            added = now.Caret > before.Start ? now.Typed.Substring(before.Start, now.Caret - before.Start) : "";
            int from = Math.Min(before.Start, now.Caret);
            int gone = before.Typed.Length + added.Length - now.Typed.Length;
            removed = before.Typed.Substring(from, Math.Max(0, Math.Min(gone, before.Typed.Length - from)));
        }

        // The same for two texts, when it isn't known what changed it: everything between what's alike at both ends
        public static void Changed(string before, string now, out string added, out string removed)
        {
            int start = 0, end = 0, shorter = Math.Min(before.Length, now.Length);
            while (start < shorter && before[start] == now[start])
            {
                start++;
            }
            while (end < shorter - start && before[before.Length - 1 - end] == now[now.Length - 1 - end])
            {
                end++;
            }
            added = now.Substring(start, now.Length - start - end);
            removed = before.Substring(start, before.Length - start - end);
        }

        // What was added to the selection and what isn't selected any more, when the text stayed the same
        public static void SelectionChanged(TextState before, TextState now, out string selected, out string unselected)
        {
            selected = unselected = "";
            if (!now.HasSelection)
            {
                unselected = before.Selected;
            }
            else if (before.Anchor != now.Anchor)
            {
                selected = now.Selected; // (a new one: everything, say)
            }
            else if ((before.Caret - now.Anchor) * (now.Caret - now.Anchor) < 0)
            {
                // The cursor went past the place it began at
                unselected = before.Selected;
                selected = now.Selected;
            }
            else
            {
                var between = now.Typed.Substring(Math.Min(before.Caret, now.Caret), Math.Abs(now.Caret - before.Caret));
                if (Math.Abs(now.Caret - now.Anchor) > Math.Abs(before.Caret - now.Anchor))
                {
                    selected = between;
                }
                else
                {
                    unselected = between;
                }
            }
        }
    }
}
