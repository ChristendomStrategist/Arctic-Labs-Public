using System;
using System.Collections.Generic;

namespace HearthstoneAccess.Core
{
    // The mod's keys. A binding is a key with exact modifiers: Shift and Control must be held exactly as it says, and
    // both Option and Command must be up, unless it takes any modifiers. KeyPress.ForLayout translates the Mac's own keys
    // before matching. IsPressed is true when the key went down this
    // frame (KeyContext): every key that went down in the frame counts, so several bindings can be pressed in one frame.
    public sealed class KeyBinding
    {
        public static readonly KeyBinding CONFIRM = Key("Return");
        public static readonly KeyBinding GLOBAL_CONFIRM = Key("Return");
        public static readonly KeyBinding BACK = Key("Backspace");
        public static readonly KeyBinding GLOBAL_BACK = Key("Backspace");
        public static readonly KeyBinding OPEN_GAME_MENU = Key("Escape");
        public static readonly KeyBinding HELP = Key("F1");
        public static readonly KeyBinding OPEN_SOCIAL_MENU = Key("F4");
        public static readonly KeyBinding TOGGLE_ACCESSIBILITY = Key("F8");
        public static readonly KeyBinding SILENTLY_DISABLE_ACCESSIBILITY = Key("F14", anyModifiers: true);
        public static readonly KeyBinding SILENTLY_ENABLE_ACCESSIBILITY = Key("F15", anyModifiers: true);
        public static readonly KeyBinding READ_NEXT_LINE = Key("DownArrow");
        public static readonly KeyBinding READ_PREV_LINE = Key("UpArrow");
        public static readonly KeyBinding READ_CUR_LINE = Key("UpArrow", shift: true);
        public static readonly KeyBinding READ_TO_END = Key("DownArrow", shift: true);
        public static readonly KeyBinding READ_NEXT_ITEM = Key("RightArrow");
        public static readonly KeyBinding READ_PREV_ITEM = Key("LeftArrow");
        public static readonly KeyBinding READ_NEXT_VALID_ITEM = Key("Tab");
        public static readonly KeyBinding READ_PREV_VALID_ITEM = Key("Tab", shift: true);
        public static readonly KeyBinding READ_FIRST_ITEM = Key("Home");
        public static readonly KeyBinding READ_LAST_ITEM = Key("End");
        public static readonly KeyBinding READ_FIRST_ITEM_GLOBAL = Key("Home", shift: true);
        public static readonly KeyBinding READ_LAST_ITEM_GLOBAL = Key("End", shift: true);
        public static readonly KeyBinding READ_NEXT_PAGE = Key("PageDown");
        public static readonly KeyBinding READ_PREV_PAGE = Key("PageUp");
        public static readonly KeyBinding SKIP_NOTIFICATION = Key("Space");
        public static readonly KeyBinding SPACE = Key("Space");

        public static readonly KeyBinding GLOBAL_FIND = Key("F", ctrl: true);
        public static readonly KeyBinding COPY = Key("C", ctrl: true);
        public static readonly KeyBinding CHAT_HISTORY = Key("Y", shift: true);

        public static readonly KeyBinding DECREASE_GAME_SPEED = Key("F11");
        public static readonly KeyBinding INCREASE_GAME_SPEED = Key("F12");

        public static readonly KeyBinding GLOBAL_LEFT = Key("LeftArrow");
        public static readonly KeyBinding GLOBAL_RIGHT = Key("RightArrow");

        #region Menu Controls
        public static readonly KeyBinding READ_NEXT_MENU_OPTION = Key("DownArrow");
        public static readonly KeyBinding READ_PREV_MENU_OPTION = Key("UpArrow");
        public static readonly KeyBinding READ_CUR_MENU_OPTION = Key("UpArrow", shift: true);
        public static readonly KeyBinding READ_NEXT_VALID_MENU_OPTION = Key("Tab");
        public static readonly KeyBinding READ_PREV_VALID_MENU_OPTION = Key("Tab", shift: true);
        public static readonly KeyBinding READ_NEXT_GLOBAL_MENU_OPTION = Key("DownArrow");
        public static readonly KeyBinding READ_PREV_GLOBAL_MENU_OPTION = Key("UpArrow");
        public static readonly KeyBinding READ_CUR_GLOBAL_MENU_OPTION = Key("UpArrow", shift: true);
        public static readonly KeyBinding READ_NEXT_GLOBAL_VALID_MENU_OPTION = Key("Tab");
        public static readonly KeyBinding READ_PREV_GLOBAL_VALID_MENU_OPTION = Key("Tab", shift: true);
        #endregion

        #region Hub
        public static readonly KeyBinding HUB_RANKED = Key("R");
        public static readonly KeyBinding HUB_CASUAL = Key("A");
        public static readonly KeyBinding HUB_SHOP = Key("S");
        public static readonly KeyBinding HUB_MY_COLLECTION = Key("C");
        public static readonly KeyBinding HUB_JOURNAL = Key("J");
        public static readonly KeyBinding HUB_BATTLEGROUNDS = Key("B");
        public static readonly KeyBinding HUB_MODES = Key("M");
        public static readonly KeyBinding HUB_OPEN_PACKS = Key("O");
        public static readonly KeyBinding HUB_DARKMOON_FAIRE = Key("D");
        // In the modes menu
        public static readonly KeyBinding MODES_SOLO_ADVENTURES = Key("S");
        public static readonly KeyBinding MODES_TAVERN_BRAWL = Key("T");
        public static readonly KeyBinding MODES_MERCENARIES = Key("M");
        #endregion

        #region My Collection
        public static readonly KeyBinding EDIT_DECK_ENTER_CRAFTING_MODE = Key("Return", shift: true);
        #endregion

        #region Quest Log
        public static readonly KeyBinding REROLL_QUEST = Key("R");
        public static readonly KeyBinding ABANDON_QUEST = Key("A");
        #endregion

        #region Pack Opening
        public static readonly KeyBinding PACK_OPENING_MASS_OPEN_PACK = Key("Space");
        #endregion

        #region Game Keys
        public static readonly KeyBinding MULLIGAN_MARK_CARD = Key("Space");
        public static readonly KeyBinding SEE_PLAYER_HAND = Key("C");
        public static readonly KeyBinding SEE_OPPONENT_HAND = Key("C", shift: true);
        public static readonly KeyBinding SEE_PLAYER_DECK = Key("D");
        public static readonly KeyBinding SEE_OPPONENT_DECK = Key("D", shift: true);
        public static readonly KeyBinding SEE_PLAYER_MANA = Key("A");
        public static readonly KeyBinding SEE_OPPONENT_MANA = Key("A", shift: true);
        public static readonly KeyBinding SEE_PLAYER_SECRETS = Key("S");
        public static readonly KeyBinding SEE_OPPONENT_SECRETS = Key("S", shift: true);
        public static readonly KeyBinding SEE_PLAYER_MINIONS = Key("B");
        // The board itself: the pets, and what can be clicked in its corners
        public static readonly KeyBinding GAME_BOARD = Key("B", shift: true);
        public static readonly KeyBinding SEE_OPPONENT_MINIONS = Key("G");
        public static readonly KeyBinding SEE_OPPONENT_HERO = Key("F");
        public static readonly KeyBinding SEND_ALL_MINIONS_TO_FACE = Key("F", shift: true);
        public static readonly KeyBinding SEND_MINION_TO_FACE = Key("F", ctrl: true);
        public static readonly KeyBinding SEE_PLAYER_HERO = Key("V");
        public static readonly KeyBinding SEE_PLAYER_HERO_POWER = Key("R");
        public static readonly KeyBinding SEE_OPPONENT_HERO_POWER = Key("R", shift: true);
        public static readonly KeyBinding SEE_PLAYER_WEAPON = Key("W");
        public static readonly KeyBinding SEE_OPPONENT_WEAPON = Key("W", shift: true);
        public static readonly KeyBinding SEE_HISTORY = Key("Y");
        public static readonly KeyBinding READ_TURN_TIME = Key("H");
        public static readonly KeyBinding END_TURN = Key("E");
        public static readonly KeyBinding FORCE_END_TURN = Key("E", shift: true);
        public static readonly KeyBinding READ_TOOLTIP = Key("I");
        public static readonly KeyBinding READ_ORIGINAL_CARD_STATS = Key("K");
        public static readonly KeyBinding PERFORM_DECK_ACTION = Key("T");
        public static readonly KeyBinding READ_ANOMALIES = Key("O");
        public static readonly KeyBinding REWIND = Key("U");
        public static readonly KeyBinding REWIND_KEEP = Key("J");
        public static readonly KeyBinding REROLL_CHOICE = Key("R");
        public static readonly KeyBinding SWITCH_TO_OPPOSING_SUMMONING_SIDE = Key("UpArrow", ctrl: true);
        public static readonly KeyBinding SWITCH_TO_FRIENDLY_SUMMONING_SIDE = Key("DownArrow", ctrl: true);
        // Page Up and Page Down as well
        public static readonly KeyBinding SWITCH_TO_OPPOSING_SUMMONING_SIDE_PAGE = Key("PageUp");
        public static readonly KeyBinding SWITCH_TO_FRIENDLY_SUMMONING_SIDE_PAGE = Key("PageDown");

        public static readonly KeyBinding ASSEMBLE_VIEW_TARGET = Key("Semicolon");
        public static readonly KeyBinding ASSEMBLE_SELECT_TOP = Key("LeftBracket");
        public static readonly KeyBinding ASSEMBLE_SELECT_BOTTOM = Key("RightBracket");
        #endregion

        #region Battlegrounds-specific Keys
        public static readonly KeyBinding SEE_TAVERN = Key("T");
        public static readonly KeyBinding UPGRADE_TAVERN = Key("U");
        public static readonly KeyBinding FREEZE_TAVERN = Key("F");
        public static readonly KeyBinding REFRESH_TAVERN = Key("R");

        public static readonly KeyBinding FORCE_UPGRADE_TAVERN = Key("U", shift: true);
        public static readonly KeyBinding FORCE_FREEZE_TAVERN = Key("F", shift: true);
        public static readonly KeyBinding FORCE_REFRESH_TAVERN = Key("R", shift: true);

        public static readonly KeyBinding BATTLEGROUNDS_SEE_PLAYER_HERO_POWER = Key("P");
        public static readonly KeyBinding BATTLEGROUNDS_SEE_OPPONENT_HERO_POWER = Key("P", shift: true);

        public static readonly KeyBinding BATTLEGROUNDS_READ_NEXT_OPPONENT_STATS = Key("N");
        public static readonly KeyBinding BATTLEGROUNDS_READ_NEXT_OPPONENT_STATS_TO_END = Key("N", shift: true);
        public static readonly KeyBinding BATTLEGROUNDS_READ_MY_STATS = Key("M");
        public static readonly KeyBinding BATTLEGROUNDS_READ_MY_STATS_TO_END = Key("M", shift: true);
        public static readonly KeyBinding BATTLEGROUNDS_READ_LEADERBOARD = Key("L");
        public static readonly KeyBinding BATTLEGROUNDS_READ_RACES_IN_GAME = Key("O");
        // The minion pool
        public static readonly KeyBinding BATTLEGROUNDS_GUIDE = Key("O", shift: true);
        public static readonly KeyBinding STORY_AUTOPLAY = Key("A");
        // The Battlegrounds type filter for Bob's Tavern
        public static readonly KeyBinding BATTLEGROUNDS_TYPE_FILTER = Key("F", ctrl: true);
        public static readonly KeyBinding BATTLEGROUNDS_TYPE_FILTER_PAUSE = Key("F", shift: true, ctrl: true);
        public static readonly KeyBinding BATTLEGROUNDS_READ_HERO_BUDDY = Key("D");
        public static readonly KeyBinding BATTLEGROUNDS_READ_TRINKETS = Key("Q");
        public static readonly KeyBinding BATTLEGROUNDS_READ_OPPONENT_TRINKETS = Key("Q", shift: true);

        public static readonly KeyBinding BATTLEGROUNDS_DUOS_SWITCH_TO_TEAMMATES_BOARD = Key("Tab", ctrl: true);

        public static readonly KeyBinding BATTLEGROUNDS_DUOS_READ_LAST_PINGED_CARD = Key("Semicolon");
        public static readonly KeyBinding BATTLEGROUNDS_DUOS_JUMP_TO_LAST_PINGED_CARD = Key("Semicolon", shift: true);
        public static readonly KeyBinding BATTLEGROUNDS_DUOS_PING_CHECK = Key("Equals", shift: true);
        public static readonly KeyBinding BATTLEGROUNDS_DUOS_PING_CROSS = Key("X", shift: true);
        public static readonly KeyBinding BATTLEGROUNDS_DUOS_PING_WARP = Key("Space", shift: true);
        public static readonly KeyBinding BATTLEGROUNDS_DUOS_PING_QUESTION = Key("Slash", shift: true);

        public static readonly KeyBinding BATTLEGROUNDS_BUY_DARK_GIFT = Key("J");
        public static readonly KeyBinding BATTLEGROUNDS_FORCE_BUY_DARK_GIFT = Key("J", shift: true);
        public static readonly KeyBinding BATTLEGROUNDS_ACTIVATE_MINION = Key("Space", ctrl: true);
        public static readonly KeyBinding BATTLEGROUNDS_ACTIVATE_MINION_ALT = Key("Return", ctrl: true);
        public static readonly KeyBinding BATTLEGROUNDS_MARK_MINION = Key("M", shift: true); // on one of your minions: elsewhere it's BATTLEGROUNDS_READ_MY_STATS_TO_END

        #endregion

        #region Arena
        public static readonly KeyBinding ARENA_TOGGLE_DRAFTING_DECK = Key("D");
        public static readonly KeyBinding ARENA_REDRAFTING_VIEW_DECK = Key("D");
        public static readonly KeyBinding ARENA_REDRAFTING_VIEW_SLOTS = Key("C");
        public static readonly KeyBinding ARENA_REDRAFT_START_DRAG = Key("Space");
        public static readonly KeyBinding ARENA_REDRAFT_STOP_DRAG = Key("Backspace");
        public static readonly KeyBinding ARENA_REDRAFT_DECK_COUNT = Key("D", shift: true);
        public static readonly KeyBinding ARENA_EXIT_REDRAFT = Key("E");
        #endregion

        #region Solo Adventures - Dungeon Run
        public static readonly KeyBinding READ_DECK = Key("D");
        public static readonly KeyBinding READ_LOOT_FORWARDS = Key("Tab");
        public static readonly KeyBinding READ_LOOT_BACKWARDS = Key("Tab", shift: true);
        public static readonly KeyBinding TAKE_LOOT = Key("Return");
        #endregion

        // The Unity key name (KeyCode), which the spoken key names come from (ACCESSIBILITY_INPUT_KEY_OVERRIDE_<name>)
        public readonly string UnityName;
        // The key as KeyPress names it (KeyPress.Code)
        public readonly string Code;
        public readonly bool RequiresShift;
        public readonly bool RequiresCtrl;
        public readonly bool AnyModifiers;

        private KeyBinding(string unityName, bool shift, bool ctrl, bool anyModifiers)
        {
            UnityName = unityName;
            Code = CodeFor(unityName);
            AnyModifiers = anyModifiers;
            RequiresShift = shift && !anyModifiers;
            RequiresCtrl = ctrl && !anyModifiers;
        }

        private static KeyBinding Key(string unityName, bool shift = false, bool ctrl = false, bool anyModifiers = false)
        {
            return new KeyBinding(unityName, shift, ctrl, anyModifiers);
        }

        // Unity's key names to KeyPress's (UnityKeys gives Return and the keypad's Enter both as Enter)
        public static string CodeFor(string unityName)
        {
            switch (unityName)
            {
                case "Return":
                case "KeypadEnter":
                    return "Enter";
                case "UpArrow": return "Up";
                case "DownArrow": return "Down";
                case "LeftArrow": return "Left";
                case "RightArrow": return "Right";
            }
            if (unityName.Length == 6 && unityName.StartsWith("Alpha", StringComparison.Ordinal))
            {
                return unityName.Substring(5);
            }
            return unityName;
        }

        public bool Matches(KeyPress key)
        {
            if (key.Code != Code)
            {
                return false;
            }
            return AnyModifiers || (key.Shift == RequiresShift && key.Control == RequiresCtrl && !key.Option && !key.Command);
        }

        // Went down this frame
        public bool IsPressed()
        {
            bool down = IsDownThisFrame();
            if (down)
            {
                KeyContext.Log?.Invoke($"Pressed key: {UnityName}");
            }
            return down;
        }

        private bool IsDownThisFrame()
        {
            foreach (var key in KeyContext.Down)
            {
                if (Matches(key))
                {
                    return true;
                }
            }
            return false;
        }

        // The spoken name, in the player's language (the mod sets these from its messages): "Ctrl + X", "Shift + X" or X.
        // With the Mac's own keys, it's the one of those that does it (KeyPress.OnMac).
        public static Func<string, string> NameOf = unityName => unityName;
        public static Func<string, string> WithCtrl = name => "Ctrl + " + name;
        public static Func<string, string> WithShift = name => "Shift + " + name;
        public static Func<string, string> WithOption = name => "Option + " + name;
        public static Func<string, string> WithCommand = name => "Command + " + name;
        public static Func<bool> MacKeys = () => false;

        public override string ToString()
        {
            bool mac = MacKeys();
            var arrow = mac ? KeyPress.OptionArrowFor(Code) : null;
            var name = NameOf(arrow == null ? UnityName : arrow + " Arrow");
            if (RequiresShift)
            {
                name = WithShift(name);
            }
            if (!RequiresCtrl && arrow == null)
            {
                return name;
            }
            return !mac ? WithCtrl(name) : Code == "C" ? WithCommand(name) : WithOption(name);
        }
    }

    // The keys that went down this frame, for KeyBinding.IsPressed and anything else that asks during the frame: the
    // answer is the same all frame long, whoever asks and however often. The mod supplies the frame count and the
    // platform's key collection; they're read once per frame, the first time anything asks.
    public static class KeyContext
    {
        public static Func<int> Frame;
        public static Action<List<KeyPress>> Collect;
        // Any key at all went down, a modifier alone included (Unity's Input.anyKeyDown)
        public static Func<bool> AnyKey;
        public static Action<string> Log;

        private static readonly List<KeyPress> s_down = new List<KeyPress>();
        private static int s_frame = int.MinValue;
        private static bool s_any;

        public static List<KeyPress> Down
        {
            get
            {
                Refresh();
                return s_down;
            }
        }

        public static bool AnyKeyDown
        {
            get
            {
                Refresh();
                return s_any;
            }
        }

        // The place a digit chooses when it's pressed this frame, the keypad's too: 1 to 9, and 0 for the tenth
        public static int? NumberDown()
        {
            foreach (var key in Down)
            {
                if (!key.Command && key.Code != null && key.Code.Length == 1 && key.Code[0] >= '0' && key.Code[0] <= '9')
                {
                    return key.Code == "0" ? 10 : key.Code[0] - '0';
                }
            }
            return null;
        }

        private static void Refresh()
        {
            int frame = Frame?.Invoke() ?? 0;
            if (frame == s_frame)
            {
                return;
            }
            s_frame = frame;
            s_down.Clear();
            Collect?.Invoke(s_down);
            s_any = s_down.Count > 0 || (AnyKey?.Invoke() ?? false);
        }

        // Tests: the next frame has these keys down
        public static void SetFrame(int frame, params KeyPress[] keys)
        {
            Frame = () => frame;
            Collect = into =>
            {
                into.Clear();
                into.AddRange(keys);
            };
            AnyKey = () => keys.Length > 0;
        }
    }
}
