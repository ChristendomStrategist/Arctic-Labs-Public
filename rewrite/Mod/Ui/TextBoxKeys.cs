using System.Collections.Generic;
using UnityEngine;
using HearthstoneAccess.Core;
using HearthstoneAccess.Platform;
using HSInputField = UnityEngine.UI.HSInputField;

// The editing keys of the game's text boxes (the text-box-key hook: every key that reaches one). The game itself has
// the arrows, Home and End, Shift to select, and select all, copy, cut and paste. Added here, the way each system has
// them everywhere else:
// - moving by word: Option in the Mac layout (the game does it with Command, which goes to the start or end of the text now);
//   Control in the Windows layout, even on a Mac
// - deleting a word: Option or Control with Backspace or Delete; Command+Backspace deletes to the start
// - undo and redo: Command+Z and Shift+Command+Z, Control+Z and Control+Y
// What each key did is said by TextBoxEcho, from what's in the box before and after it.
namespace HearthstoneAccess
{
    internal static class TextBoxKeys
    {
        private const string Hook = "text-box-key";

        // While the game does what a key is for: what was in the box, and the same with the word it's about to delete
        // selected
        private static TextState? s_before;
        private static TextState s_beforeSelecting;

        private static readonly List<TextState> s_undo = new List<TextState>(), s_redo = new List<TextState>();

        // Letters typed one after the other are taken back together, a word at a time, and so are deleted ones
        private enum Run { None, Typing, TypingSpaces, Deleting }
        private static Run s_run;

        // Option+F opens a search box on a Mac, and Option and a letter type a sign (ƒ): held a little too long, they'd
        // type it there. Until Option is let go once, what it types doesn't count.
        private static bool s_optionOpenedIt;

        internal static bool Installed => Hooks.IsInstalled(Hook);

        internal static void Register()
        {
            // The game also polls Tab, Enter and Escape separately after
            // dispatching the field event. Ignore only this reserved frame,
            // leaving composition and ordinary editing with the game.
            Hooks.Prefix("text-box-finish", (i, a) =>
                (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.Return)
                    || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Escape))
                && UnityKeys.SystemModifier && Ui.IsAccessibilityEnabled()
                && string.IsNullOrEmpty(Input.compositionString) && Hooks.SkipWith(false));
            Hooks.Prefix(Hook, (i, a) =>
            {
                bool done = false;
                Hooks.Guard(Hook, () => done = OnKey(i as HSInputField, a[0] as Event));
                return done;
            });
            Hooks.After(Hook, (i, a, r) => OnKeyDone(i as HSInputField, a[0] as Event));
        }

        internal static TextState StateOf(HSInputField box) => new TextState { Typed = box.text ?? "", Anchor = box.selectionAnchorPosition, Caret = box.selectionFocusPosition };

        // A box opened, or the game changed what's in it
        internal static void Forget()
        {
            s_undo.Clear();
            s_redo.Clear();
            s_run = Run.None;
        }

        // Once a frame, while a box has the keys
        internal static void Watch(bool opened)
        {
            s_optionOpenedIt = (opened || s_optionOpenedIt) && ModOptionsPopup.MacKeys && (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt));
        }

        // By word and to the start or end, by what's held. (Control and Alt together is AltGr, which types signs.)
        private static bool ByWord(Event e) => ModOptionsPopup.MacKeys
            ? e.alt && !e.control && !e.command
            : e.control && !e.alt && !e.command;
        private static bool ToTheEnd(Event e) => !OS.IsWindows && e.command && !e.alt && !e.control;
        private static bool Shortcut(Event e) => OS.IsWindows ? ByWord(e) : ToTheEnd(e);

        private static int Target(string text, int from, bool back, bool byWord)
        {
            if (byWord)
            {
                return back ? TextEditing.PreviousWord(text, from) : TextEditing.NextWord(text, from, toItsEnd: ModOptionsPopup.MacKeys);
            }
            return back ? 0 : text.Length;
        }

        // True when it's done: the game doesn't get the key
        private static bool OnKey(HSInputField box, Event e)
        {
            s_before = null;
            if (box == null || e == null || !Ui.IsAccessibilityEnabled())
            {
                return false;
            }
            // Unity can select the hidden field again after a reply. The game has already given the keys
            // back to the menu, but the field still holds the message. Don't edit, copy or read it.
            var input = UniversalInputManager.Get();
            if (input == null || box != TextBoxEcho.InputFieldOf(input))
            {
                return false;
            }
            if (!input.IsTextInputActive())
            {
                // Let Unity finish editing normally on Enter or Escape.
                return e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter && e.keyCode != KeyCode.Escape;
            }
            // (While a Chinese, Japanese or Korean word is being put together, the keys belong to that)
            if (!box.isFocused || !string.IsNullOrEmpty(Input.compositionString))
            {
                return false;
            }
            LogPrivacy.Typing();
            if (e.keyCode == KeyCode.None && e.control && char.IsControl(e.character))
            {
                return true; // (what Control and a letter type on Windows: no part of the text)
            }
            // A reserved chord must not fall back to an ordinary arrow,
            // deletion or submission. Leave printable text (including AltGr
            // characters and dead keys) and the input method to the host.
            if (KeyPress.Reserved(ModOptionsPopup.MacKeys, e.control, e.alt))
            {
                if (e.command) return true;
                switch (e.keyCode)
                {
                    case KeyCode.LeftArrow: case KeyCode.RightArrow: case KeyCode.UpArrow: case KeyCode.DownArrow:
                    case KeyCode.Home: case KeyCode.End: case KeyCode.PageUp: case KeyCode.PageDown:
                    case KeyCode.Backspace: case KeyCode.Delete: case KeyCode.Tab:
                    case KeyCode.Return: case KeyCode.KeypadEnter: case KeyCode.Escape:
                        return true;
                }
            }
            var before = StateOf(box);
            s_before = s_beforeSelecting = before;
            bool byWord = ByWord(e), move = byWord || ToTheEnd(e);
            switch (e.keyCode)
            {
                case KeyCode.LeftArrow:
                case KeyCode.RightArrow:
                    if (move)
                    {
                        bool back = e.keyCode == KeyCode.LeftArrow;
                        int from = e.shift || !before.HasSelection ? before.Caret : back ? before.Start : before.End;
                        int to = Target(before.Typed, from, back, byWord);
                        box.selectionFocusPosition = to;
                        if (!e.shift)
                        {
                            box.selectionAnchorPosition = to;
                        }
                        s_run = Run.None;
                        TextBoxEcho.Tell(before, StateOf(box), byWord ? e.keyCode : back ? KeyCode.Home : KeyCode.End, byWord);
                        return true;
                    }
                    break;
                case KeyCode.Backspace:
                case KeyCode.Delete:
                    if (move && !before.HasSelection)
                    {
                        // The game deletes what's selected
                        box.selectionFocusPosition = Target(before.Typed, before.Caret, e.keyCode == KeyCode.Backspace, byWord);
                        s_before = StateOf(box);
                    }
                    break;
                case KeyCode.C:
                case KeyCode.X:
                    // The game empties the clipboard when nothing is selected, and in a password box
                    if (Shortcut(e) && (TextBoxEcho.IsPassword || !before.HasSelection))
                    {
                        if (!before.HasSelection)
                        {
                            Ui.Output(null, Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_NOTHING_SELECTED", "nothing selected"), true);
                        }
                        return true;
                    }
                    break;
                case KeyCode.Z:
                case KeyCode.Y:
                    if (Shortcut(e) && (e.keyCode == KeyCode.Z || OS.IsWindows))
                    {
                        Undo(box, redo: e.keyCode == KeyCode.Y || e.shift);
                        return true;
                    }
                    break;
            }
            // (the box may have the keys a frame before it's watched)
            return ModOptionsPopup.MacKeys && e.alt && !char.IsControl(e.character) && (s_optionOpenedIt || !TextBoxEcho.IsWatching(box));
        }

        private static void OnKeyDone(HSInputField box, Event e)
        {
            if (s_before == null || box == null)
            {
                return;
            }
            var before = s_before.Value;
            var now = StateOf(box);
            s_before = null;
            bool changed = now.Typed != before.Typed;
            if (changed)
            {
                Remember(before, now);
            }
            else if (!now.Same(before))
            {
                s_run = Run.None; // (the cursor moved)
            }
            if (Shortcut(e) && !e.shift && (e.keyCode == KeyCode.C || e.keyCode == KeyCode.X))
            {
                TextBoxEcho.TellCopied(now, cut: e.keyCode == KeyCode.X);
            }
            else if (Shortcut(e) && !e.shift && e.keyCode == KeyCode.A)
            {
                TextBoxEcho.TellSelected(now);
            }
            else if (changed)
            {
                TextBoxEcho.TellChange(before, now, s_beforeSelecting.HasSelection);
            }
            else
            {
                TextBoxEcho.Tell(before, now, e.keyCode, ByWord(e));
            }
        }

        private static void Remember(TextState before, TextState now)
        {
            TextEditing.ChangedByKey(before, now, out var added, out var removed);
            var run = removed.Length == 0 && added.Length == 1 ? (added == " " ? Run.TypingSpaces : Run.Typing)
                : added.Length == 0 && removed.Length == 1 && !s_beforeSelecting.HasSelection ? Run.Deleting : Run.None;
            // (a space belongs to the word before it)
            if (run == Run.None || (run != s_run && !(run == Run.TypingSpaces && s_run == Run.Typing)))
            {
                s_undo.Add(s_beforeSelecting);
            }
            s_run = run;
            s_redo.Clear();
        }

        private static void Undo(HSInputField box, bool redo)
        {
            var from = redo ? s_redo : s_undo;
            if (from.Count == 0)
            {
                Ui.Output(null, redo ? Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_NOTHING_TO_REDO", "nothing to redo") : Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_NOTHING_TO_UNDO", "nothing to undo"), true);
                return;
            }
            (redo ? s_undo : s_redo).Add(StateOf(box));
            var state = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            box.text = state.Typed;
            box.selectionAnchorPosition = state.Anchor;
            box.selectionFocusPosition = state.Caret;
            s_run = Run.None;
            TextBoxEcho.TellAll(StateOf(box));
        }

        // F1 while typing
        internal static string GetHelp()
        {
            if (!OS.IsWindows && !ModOptionsPopup.MacKeys)
                return Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_HELP_MAC_WINDOWS", "Use the left and right arrow keys to move by character, or hold Control to move by word. Use the up and down arrow keys to read all of it. Hold Shift while you move to select. Press Control + Backspace to delete a word. Press Command + A to select everything, Command + C to copy, Command + X to cut, Command + V to paste and Command + Z to undo. Press Enter when you're done, or Escape to cancel");
            return OS.IsWindows
                ? Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_HELP_WINDOWS", "Use the left and right arrow keys to move by character, or hold Control to move by word. Use the up and down arrow keys to read all of it. Hold Shift while you move to select. Press Control + Backspace to delete a word. Press Control + A to select everything, Control + C to copy, Control + X to cut, Control + V to paste and Control + Z to undo. Press Enter when you're done, or Escape to cancel")
                : Text.Get("ACCESSIBILITY_REWRITE_TEXT_BOX_HELP_MAC", "Use the left and right arrow keys to move by character, or hold Option to move by word. Use the up and down arrow keys to read all of it. Hold Shift while you move to select. Press Option + Backspace to delete a word. Press Command + A to select everything, Command + C to copy, Command + X to cut, Command + V to paste and Command + Z to undo. Press Enter when you're done, or Escape to cancel");
        }
    }
}
