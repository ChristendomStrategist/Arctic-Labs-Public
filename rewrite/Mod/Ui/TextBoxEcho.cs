using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using HearthstoneAccess.Core;
using HearthstoneAccess.Platform;
using HSInputField = UnityEngine.UI.HSInputField;

// Hearthstone's text boxes are drawn by the game, so a screen reader can't see them. This says what the keys do in one,
// as the screen reader does in the system's own: the character typed or deleted, what the cursor moves over (VoiceOver)
// or to (NVDA and JAWS), what's selected, and the whole box with Up/Down. Password boxes say "star" instead of the
// characters. The keys come from TextBoxKeys, with what was in the box before and after each. What nothing was pressed
// for (the box opening with text in it, say) is seen here, once a frame.
namespace HearthstoneAccess
{
    internal static class TextBoxEcho
    {
        private static HSInputField s_box; // the one with the keys
        private static TextState s_state;  // what's in it, as far as it's been said

        // Looked up when said, so the player's own wording (or a translation) is used
        private static readonly Dictionary<char, Func<string>> s_names = new Dictionary<char, Func<string>>
        {
            { ' ', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_SPACE", "space") },
            { '.', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_PERIOD", "period") },
            { ',', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_COMMA", "comma") },
            { '!', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_EXCLAMATION_MARK", "exclamation mark") },
            { '?', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_QUESTION_MARK", "question mark") },
            { ':', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_COLON", "colon") },
            { ';', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_SEMICOLON", "semicolon") },
            { '\'', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_APOSTROPHE", "apostrophe") },
            { '"', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_QUOTE", "quote") },
            { '-', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_DASH", "dash") },
            { '_', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_UNDERSCORE", "underscore") },
            { '#', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_NUMBER_SIGN", "number sign") },
            { '@', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_AT", "at") },
            { '/', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_SLASH", "slash") },
            { '\\', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_BACKSLASH", "backslash") },
            { '(', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_LEFT_PAREN", "left paren") },
            { ')', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_RIGHT_PAREN", "right paren") },
            { '&', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_AND", "and") },
            { '+', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_PLUS", "plus") },
            { '=', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_EQUALS", "equals") },
            { '*', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_STAR", "star") },
            { '%', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_PERCENT", "percent") },
            { '$', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_DOLLAR", "dollar") },
            { '\n', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_NEW_LINE", "new line") },
            { '\t', () => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_TAB", "tab") },
        };

        internal static void Frame()
        {
            try
            {
                Watch();
            }
            catch (Exception e)
            {
                s_box = null;
                ModLog.Info("text box echo: " + e.Message);
            }
        }

        internal static HSInputField InputFieldOf(UniversalInputManager input) =>
            input.Field<InputFieldUI>("m_inputFieldUI")?.Field<HSInputField>("m_inputField");

        private static HSInputField GetBox()
        {
            var input = UniversalInputManager.Get();
            var box = input != null && input.IsTextInputActive() ? InputFieldOf(input) : null;
            return box != null && box.isFocused ? box : null;
        }

        internal static bool IsPassword => UniversalInputManager.Get().IsTextInputPassword();

        internal static bool IsWatching(HSInputField box) => box == s_box;

        private static void Watch()
        {
            var box = GetBox();
            bool opened = box != s_box;
            s_box = box;
            if (opened)
            {
                TextBoxKeys.Forget();
            }
            if (box == null)
            {
                return;
            }
            TextBoxKeys.Watch(opened);
            var before = s_state;
            s_state = TextBoxKeys.StateOf(box);
            if (opened || (TextBoxKeys.Installed && s_state.Typed == before.Typed && !s_state.Same(before)))
            {
                // Text that's there when a box gets the keys (a message you'd begun, say) is all selected: the first
                // letter typed replaces it
                if (s_state.HasSelection && s_state.Selected == s_state.Typed)
                {
                    Ui.Output(null, Selected(s_state.Typed));
                }
            }
            else if (!TextBoxKeys.Installed)
            {
                WatchKeys(before);
            }
            else if (s_state.Typed != before.Typed)
            {
                // The game changed it. (It empties the box when a message is sent, which is already said, and takes new
                // lines out of what's pasted.)
                TextBoxKeys.Forget();
                if (s_state.Typed.Length > 0 && s_state.Typed != before.Typed.Replace("\r", "").Replace("\n", ""))
                {
                    Say(Whole(s_state.Typed));
                }
            }
        }

        private static readonly KeyCode[] s_keysToStart = { KeyCode.LeftArrow, KeyCode.UpArrow, KeyCode.Home, KeyCode.Backspace };
        private static readonly KeyCode[] s_keysToEnd = { KeyCode.RightArrow, KeyCode.DownArrow, KeyCode.End, KeyCode.Delete };

        // When the hook on the box's keys is missing (after a game update, say): what changed since the last frame, told
        // by the key that's held
        private static void WatchKeys(TextState before)
        {
            if (s_state.Typed != before.Typed)
            {
                TextEditing.Changed(before.Typed, s_state.Typed, out var added, out var removed);
                if (s_state.Typed.Length > 0 || removed.Length == 1)
                {
                    Say(Describe(added.Length > 0 ? added : removed));
                }
                return;
            }
            // (nothing moved: only at an end, where a key can't move it)
            bool same = s_state.Same(before);
            Predicate<KeyCode> pressed = same ? (Predicate<KeyCode>)Input.GetKeyDown : Input.GetKey;
            var key = !same || s_state.Caret == 0 ? Array.Find(s_keysToStart, pressed) : KeyCode.None;
            if (key == KeyCode.None && (!same || s_state.Caret == s_state.Typed.Length))
            {
                key = Array.Find(s_keysToEnd, pressed);
            }
            if (key != KeyCode.None)
            {
                Tell(before, s_state, key, new[] { KeyCode.LeftControl, KeyCode.RightControl, KeyCode.LeftCommand, KeyCode.RightCommand }.Any(Input.GetKey));
            }
        }

        // What a key did to the text: hadSelection when it was about text you'd selected
        internal static void TellChange(TextState before, TextState now, bool hadSelection)
        {
            s_state = now;
            TextEditing.ChangedByKey(before, now, out var added, out var removed);
            Say(added.Length > 0 ? Describe(added) : hadSelection ? Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_DELETED", "{0} deleted", Short(removed)) : Describe(removed));
        }

        // What a key that didn't change the text did, given the cursor and selection before and after it
        internal static void Tell(TextState before, TextState now, KeyCode key, bool byWord)
        {
            s_state = now;
            if (!now.Same(before) && (now.HasSelection || before.HasSelection))
            {
                TextEditing.SelectionChanged(before, now, out var selected, out var unselected);
                var said = unselected.Length > 0 ? Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_UNSELECTED", "{0} unselected", Short(unselected)) : "";
                Say(selected.Length == 0 ? said : said.Length == 0 ? Selected(selected) : said + ", " + Selected(selected));
                return;
            }
            switch (key)
            {
                case KeyCode.LeftArrow:
                case KeyCode.RightArrow:
                case KeyCode.UpArrow:
                case KeyCode.DownArrow:
                case KeyCode.Home:
                case KeyCode.End:
                    Say(Place(before, now, key, byWord));
                    break;
                case KeyCode.Backspace:
                case KeyCode.Delete:
                    if (now.Typed.Length == 0)
                    {
                        Say(Whole(""));
                    }
                    break;
            }
        }

        // Where the cursor is now. VoiceOver says what Right moves it past; NVDA and JAWS what it's in front of.
        private static string Place(TextState before, TextState now, KeyCode key, bool byWord)
        {
            bool left = key == KeyCode.LeftArrow, right = key == KeyCode.RightArrow, past = right && ModOptionsPopup.MacKeys;
            if (now.Typed.Length == 0 || !(left || right || (OS.IsWindows && (key == KeyCode.Home || key == KeyCode.End))))
            {
                return Whole(now.Typed);
            }
            bool same = now.Same(before);
            if (left && same)
            {
                return Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_START", "start of text");
            }
            if (now.Caret == now.Typed.Length && (same || !past))
            {
                return Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_END", "end of text");
            }
            return Describe(byWord ? TextEditing.WordAt(now.Typed, now.Caret, endsThere: past) : now.Typed.Substring(past ? now.Caret - 1 : now.Caret, 1));
        }

        // Select all, when everything was selected already
        internal static void TellSelected(TextState now)
        {
            s_state = now;
            Say(now.HasSelection ? Selected(now.Selected) : Whole(now.Typed));
        }

        internal static void TellCopied(TextState now, bool cut)
        {
            s_state = now;
            Say(cut ? Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_CUT", "cut") : Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_COPIED", "copied"));
        }

        internal static void TellAll(TextState now)
        {
            s_state = now;
            Say(Whole(now.Typed));
        }

        private static string Whole(string text) => text.Length == 0 ? Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_BLANK", "blank") : IsPassword ? Stars(text.Length) : text;

        private static string Stars(int count) => count == 1 ? Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_PASSWORD_STAR", "star") : Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_PASSWORD_STARS", "{0} |4(star,stars)", count);

        private static string Selected(string text) => Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_SELECTED", "{0} selected", Short(text));

        // A long text (a whole message selected) would keep you from hearing what was done with it
        private static string Short(string text) => text.Length > 100 && !IsPassword ? Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_CHARACTERS", "{0} characters", text.Length) : Describe(text);

        private static string Describe(string chars)
        {
            if (IsPassword)
            {
                return Stars(chars.Length);
            }
            if (chars.Length != 1 && chars.Trim().Length == 0)
            {
                chars = " "; // (several spaces, or none: the cursor is between two)
            }
            if (chars.Length > 1)
            {
                // A word, or what was pasted. Signs alone, as in ":)", a voice would leave out.
                chars = chars.Trim();
                return chars.Length > 5 || chars.Any(char.IsLetterOrDigit) ? chars : string.Join(" ", chars.Select(Name));
            }
            return Name(chars[0]);
        }

        private static string Name(char c) => s_names.TryGetValue(c, out var name) ? name() : char.IsUpper(c) ? Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_CAPITAL", "cap {0}", c) : c.ToString();

        private static void Say(string text)
        {
            Ui.Output(null, text, true);
        }
    }
}
