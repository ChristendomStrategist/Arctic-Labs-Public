using HearthstoneAccess.Core;

namespace HearthstoneAccess.Tests
{
    // Text boxes, written with the cursor as | and the other end of the selection as ^
    internal static class TextEditingTests
    {
        private static TextState Box(string text)
        {
            int anchor = text.IndexOf('^'), caret = text.IndexOf('|');
            if (anchor > caret)
            {
                anchor--;
            }
            else if (anchor >= 0)
            {
                caret--;
            }
            return new TextState { Typed = text.Replace("^", "").Replace("|", ""), Anchor = anchor < 0 ? caret : anchor, Caret = caret };
        }

        private static void Eq(object expected, object actual, string what)
        {
            if (!Equals(expected, actual))
            {
                throw new System.Exception($"{what}: expected \"{expected}\", got \"{actual}\"");
            }
        }

        internal static void Words()
        {
            const string text = "Good game,  well played :)";
            Eq(24, TextEditing.PreviousWord(text, 26), "from the end");
            Eq(17, TextEditing.PreviousWord(text, 24), "over the spaces");
            Eq(5, TextEditing.PreviousWord(text, 12), "two spaces");
            Eq(12, TextEditing.PreviousWord(text, 14), "inside a word");
            Eq(0, TextEditing.PreviousWord(text, 0), "at the start");
            Eq(5, TextEditing.NextWord(text, 0, toItsEnd: false), "Windows: the next word's start");
            Eq(12, TextEditing.NextWord(text, 5, toItsEnd: false), "Windows: over two spaces");
            Eq(26, TextEditing.NextWord(text, 24, toItsEnd: false), "Windows: the last word");
            Eq(4, TextEditing.NextWord(text, 0, toItsEnd: true), "Mac: the word's end");
            Eq(10, TextEditing.NextWord(text, 4, toItsEnd: true), "Mac: the next one's end");
            Eq(26, TextEditing.NextWord(text, 26, toItsEnd: true), "Mac: at the end");
            Eq("game,", TextEditing.WordAt(text, 5, endsThere: false), "the word that starts here");
            Eq("game,", TextEditing.WordAt(text, 10, endsThere: true), "the word that ends here");
            Eq("", TextEditing.WordAt(text, 11, endsThere: false), "between two spaces");
            Eq(0, TextEditing.NextWord("", 0, toItsEnd: true), "an empty box");
        }

        private static void Change(string before, string now, string added, string removed)
        {
            TextEditing.ChangedByKey(Box(before), Box(now), out var put, out var taken);
            Eq(added, put, before + " to " + now + ": added");
            Eq(removed, taken, before + " to " + now + ": removed");
        }

        internal static void Changes()
        {
            Change("|", "a|", "a", "");
            Change("hel|lo", "hell|lo", "l", "");
            Change("hello|", "hell|", "", "o");
            Change("h|ello", "h|llo", "", "e");
            Change("|word^ wonder", "| wonder", "", "word");
            Change("^word |wonder", "|wonder", "", "word ");
            Change("^all of it|", "x|", "x", "all of it");
            Change("a|b", "aba|b", "ba", "");
            Change("^abc|", "abc|", "abc", "abc");
            TextEditing.Changed("hello", "help", out var added, out var removed);
            Eq("p", added, "two texts: added");
            Eq("lo", removed, "two texts: removed");
            TextEditing.Changed("aa", "aaa", out added, out removed);
            Eq("a", added, "two texts: a letter repeated");
            Eq("", removed, "two texts: nothing removed");
        }

        private static void Selection(string before, string now, string selected, string unselected)
        {
            TextEditing.SelectionChanged(Box(before), Box(now), out var more, out var less);
            Eq(selected, more, before + " to " + now + ": selected");
            Eq(unselected, less, before + " to " + now + ": not any more");
        }

        internal static void Selections()
        {
            Selection("one two|", "one |two^", "two", "");
            Selection("one |two^", "|one two^", "one ", "");
            Selection("|one two^", "one |two^", "", "one ");
            Selection("one |two^", "one two|", "", "two");
            Selection("one |two^", "one| two", "", "two");
            Selection("|one^ two", "one^ two|", " two", "one");
            Selection("one |two", "|one two^", "one two", "");
            Selection("one two|", "|one two^", "one two", "");
        }
    }
}
