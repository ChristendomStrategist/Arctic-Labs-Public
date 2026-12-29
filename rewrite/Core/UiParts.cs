using System;

namespace HearthstoneAccess.Core
{
    // The parts a screen is made of: one screen, the popups above it (the top one has the keys), and the menus, lists
    // and texts inside them, which speak for the screen or popup they belong to. The mod's Ui keeps the stack and
    // decides who is heard: only the part that has the keys.
    public interface IUiComponent
    {
    }

    // A popup above the screen: it has the keys while it's on top
    public interface IUiPopup : IUiComponent
    {
        void HandlePopupInput();
        string GetPopupHelp();
    }

    // A popup that reads itself again when the popup on top of it closes (a reward scroll under a "Cleared!" banner)
    public interface IUiRefocusable : IUiPopup
    {
        void OnGainedFocus();
    }

    public interface IUiScreen : IUiComponent
    {
        void HandleInput();
        string GetHelp();
        void OnGainedFocus();
    }

    // What the mod supplies to the parts below: where their speech goes, what a key past an end does, the words of
    // menus and lists (from the mod's messages, so the player's own wording and the language rules apply) and where
    // an error is logged. The defaults are for the tests.
    public static class UiOutput
    {
        public static Action<IUiComponent, string, bool> Say = (speaker, text, interrupt) => { };
        // A key past either end: nothing is said, and the mod notes the key was answered (SilentKeys)
        public static Action AtEdge = () => { };
        public static Action<Exception> Error = e => { };

        public static Func<string, int, int, string> MenuOption = (label, n, count) =>
            Text.Get("ACCESSIBILITY_MENU_OPTION_FORMAT", "{0} {1} of {2}", label, n, count);
        public static Func<string> NoItems = () => Text.Get("ACCESSIBILITY_LIST_NO_ITEMS", "No items");
        public static Func<string> NoItemsHelp = () => Text.Get("ACCESSIBILITY_LIST_NO_ITEMS", "No items") + ". "
            + Text.Get("ACCESSIBILITY_PRESS_KEY_TO_GO_BACK", "Press {0} to go back", KeyBinding.BACK);
        public static Func<bool, string> MenuHelp = back => back
            ? Text.Get("ACCESSIBILITY_MENU_HELP_WITH_BACK_BUTTON", "Use the up and down arrow keys to navigate the menu. Press {0} to select an option. Press {1} to go back", KeyBinding.CONFIRM, KeyBinding.BACK)
            : Text.Get("ACCESSIBILITY_MENU_HELP_NO_BACK_BUTTON", "Use the up and down arrow keys to navigate the menu. Press {0} to select an option", KeyBinding.CONFIRM);
        public static Func<string> LettersHelp = () => Text.Get("ACCESSIBILITY_REWRITE_MENU_LETTERS_HELP", "Press a letter to go to the next one that starts with it");
        public static Func<string> AgainHelp = () => Text.Get("ACCESSIBILITY_REWRITE_MENU_AGAIN_HELP", "Press the up arrow at the top to hear the message again");
        public static Func<bool, string> ListHelp = back => back
            ? Text.Get("ACCESSIBILITY_MENU_HORIZONTAL_HELP_WITH_BACK_BUTTON", "Use the left and right arrow keys to navigate the menu. Use the up and down arrow keys to read the options. Press {0} to select an option. Press {1} to go back", KeyBinding.CONFIRM, KeyBinding.BACK)
            : Text.Get("ACCESSIBILITY_MENU_HORIZONTAL_HELP_NO_BACK_BUTTON", "Use the left and right arrow keys to navigate the menu. Use the up and down arrow keys to read the options. Press {0} to select an option", KeyBinding.CONFIRM);
    }

    // A part that speaks for a screen or popup. Heard only while that one has the keys.
    public class UiPart
    {
        protected IUiComponent m_parent;

        public UiPart(IUiComponent parent)
        {
            m_parent = parent;
        }

        protected void Output(string text)
        {
            UiOutput.Say(m_parent, text, false);
        }
    }
}
