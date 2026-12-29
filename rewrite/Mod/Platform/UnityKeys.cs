using System.Collections.Generic;
using HearthstoneAccess.Core;
using UnityEngine;

namespace HearthstoneAccess.Platform
{
    // Physical keys (Unity's legacy Input) to platform-neutral KeyPress values
    internal static class UnityKeys
    {
        private static readonly KeyValuePair<KeyCode, string>[] s_keys = Build();

        private static KeyValuePair<KeyCode, string>[] Build()
        {
            var list = new List<KeyValuePair<KeyCode, string>>
            {
                new KeyValuePair<KeyCode, string>(KeyCode.UpArrow, "Up"),
                new KeyValuePair<KeyCode, string>(KeyCode.DownArrow, "Down"),
                new KeyValuePair<KeyCode, string>(KeyCode.LeftArrow, "Left"),
                new KeyValuePair<KeyCode, string>(KeyCode.RightArrow, "Right"),
                new KeyValuePair<KeyCode, string>(KeyCode.Home, "Home"),
                new KeyValuePair<KeyCode, string>(KeyCode.End, "End"),
                new KeyValuePair<KeyCode, string>(KeyCode.PageUp, "PageUp"),
                new KeyValuePair<KeyCode, string>(KeyCode.PageDown, "PageDown"),
                new KeyValuePair<KeyCode, string>(KeyCode.Return, "Enter"),
                new KeyValuePair<KeyCode, string>(KeyCode.KeypadEnter, "Enter"),
                new KeyValuePair<KeyCode, string>(KeyCode.Space, "Space"),
                new KeyValuePair<KeyCode, string>(KeyCode.Backspace, "Backspace"),
                new KeyValuePair<KeyCode, string>(KeyCode.Tab, "Tab"),
                new KeyValuePair<KeyCode, string>(KeyCode.Escape, "Escape"),
                new KeyValuePair<KeyCode, string>(KeyCode.Delete, "Delete"),
                new KeyValuePair<KeyCode, string>(KeyCode.Semicolon, "Semicolon"),
                new KeyValuePair<KeyCode, string>(KeyCode.LeftBracket, "LeftBracket"),
                new KeyValuePair<KeyCode, string>(KeyCode.RightBracket, "RightBracket"),
                // Duos pings: Shift+= and Shift+/
                new KeyValuePair<KeyCode, string>(KeyCode.Equals, "Equals"),
                new KeyValuePair<KeyCode, string>(KeyCode.Slash, "Slash"),
            };
            for (int i = 0; i < 15; i++)
            {
                var code = KeyCode.F1 + i;
                if (code == KeyCode.F2 || code == KeyCode.F5) continue;
                list.Add(new KeyValuePair<KeyCode, string>(code, "F" + (i + 1)));
            }
            for (int i = 0; i < 26; i++)
            {
                list.Add(new KeyValuePair<KeyCode, string>(KeyCode.A + i, ((char)('A' + i)).ToString()));
            }
            for (int i = 0; i < 10; i++)
            {
                list.Add(new KeyValuePair<KeyCode, string>(KeyCode.Alpha0 + i, i.ToString()));
            }
            for (int i = 0; i < 10; i++)
            {
                list.Add(new KeyValuePair<KeyCode, string>(KeyCode.Keypad0 + i, i.ToString()));
            }
            return list.ToArray();
        }

        // Some menus also react to any key, including a modifier on its own.
        // Do not dismiss a confirmation or interrupt speech with these chords.
        internal static bool SystemModifier => Input.GetKey(KeyCode.AltGr) || KeyPress.Reserved(ModOptionsPopup.MacKeys,
            Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl),
            Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt));
        // Control alone stops speech in either layout. Keep it out of "press any
        // key" prompts. A simultaneous Windows shortcut must keep its own reply,
        // even when the game's keyboard hook runs before the speech pump.
        internal static bool SpeechInterruptPressed
        {
            get
            {
                if (!Input.GetKeyDown(KeyCode.LeftControl) && !Input.GetKeyDown(KeyCode.RightControl)) return false;
                if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || Input.GetKey(KeyCode.AltGr)
                    || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand)
                    || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) return false;
                foreach (var pair in s_keys)
                {
                    if (Input.GetKey(pair.Key) || Input.GetKeyDown(pair.Key)) return false;
                }
                return true;
            }
        }

        // Retired shortcuts must not close a prompt or cut off the current reading.
        internal static bool AnyKeyDown => Input.anyKeyDown && !SystemModifier
            && !Input.GetKeyDown(KeyCode.F2) && !Input.GetKeyDown(KeyCode.F5) && !SpeechInterruptPressed;

        // Keys pressed this frame. VoiceOver's own commands (Control+Option) never reach the game window as plain
        // keys, but if both are held we leave the key alone anyway.
        internal static void Collect(List<KeyPress> into)
        {
            into.Clear();
            if (!Input.anyKeyDown || Input.GetKey(KeyCode.AltGr))
            {
                return;
            }
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool control = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool option = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            bool command = Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
            bool mac = ModOptionsPopup.MacKeys;
            if (KeyPress.Reserved(mac, control, option)) return;
            foreach (var pair in s_keys)
            {
                if (Input.GetKeyDown(pair.Key))
                {
                    var key = new KeyPress(pair.Value, shift, control, option, command);
                    key = key.ForLayout(mac);
                    if (key.Code != null) into.Add(key);
                }
            }
        }
    }
}
