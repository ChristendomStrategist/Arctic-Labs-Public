using System;
using Godot;

namespace DarkestUnderworlds
{
    /// <summary>
    /// Feeds key presses into Godot's own input pipeline (Input.ParseInputEvent), exactly as
    /// if they came from the keyboard: the mod's node, the game's GUI and shortcuts all see
    /// them. No OS-level keystroke synthesis.
    /// </summary>
    internal static class KeyInjector
    {
        /// <summary>Spec like "Down", "Enter", "1", "ctrl+shift+F1".</summary>
        public static void Press(string spec)
        {
            bool ctrl = false, shift = false, alt = false;
            string keyName = spec;
            foreach (string part in spec.Split('+'))
            {
                string p = part.Trim().ToLowerInvariant();
                if (p == "ctrl" || p == "control") ctrl = true;
                else if (p == "shift") shift = true;
                else if (p == "alt") alt = true;
                else keyName = part.Trim();
            }
            Key key = ParseKey(keyName);
            if (key == Key.None)
            {
                Log.Warn("unknown key " + spec);
                return;
            }
            Send(key, ctrl, shift, alt, UnicodeFor(key, shift));
        }

        public static void Type(string text)
        {
            foreach (char c in text)
            {
                Key key = c == ' ' ? Key.Space : ParseKey(c.ToString());
                Send(key, false, char.IsUpper(c), false, c);
            }
        }

        private static void Send(Key key, bool ctrl, bool shift, bool alt, long unicode)
        {
            var down = new InputEventKey
            {
                Keycode = key,
                PhysicalKeycode = key,
                KeyLabel = key,
                Pressed = true,
                CtrlPressed = ctrl,
                ShiftPressed = shift,
                AltPressed = alt,
                Unicode = (int)unicode,
            };
            Input.ParseInputEvent(down);
            var up = (InputEventKey)down.Duplicate();
            up.Pressed = false;
            up.Unicode = 0;
            Input.ParseInputEvent(up);
        }

        public static Key ParseKey(string name)
        {
            if (string.IsNullOrEmpty(name)) return Key.None;
            if (name.Length == 1)
            {
                char c = char.ToUpperInvariant(name[0]);
                if (c >= '0' && c <= '9') return Key.Key0 + (c - '0');
                if (c >= 'A' && c <= 'Z') return Key.A + (c - 'A');
                switch (c)
                {
                    case '\\': return Key.Backslash;
                    case '/': return Key.Slash;
                    case ',': return Key.Comma;
                    case '.': return Key.Period;
                    case '-': return Key.Minus;
                    case '=': return Key.Equal;
                    case '[': return Key.Bracketleft;
                    case ']': return Key.Bracketright;
                    case ';': return Key.Semicolon;
                    case '\'': return Key.Apostrophe;
                }
            }
            switch (name.ToLowerInvariant())
            {
                case "esc": return Key.Escape;
                case "return": return Key.Enter;
                case "pgup": return Key.Pageup;
                case "pgdn": return Key.Pagedown;
                case "del": return Key.Delete;
            }
            return Enum.TryParse(name, true, out Key k) ? k : Key.None;
        }

        private static long UnicodeFor(Key key, bool shift)
        {
            if (key >= Key.A && key <= Key.Z) return shift ? 'A' + (key - Key.A) : 'a' + (key - Key.A);
            if (key >= Key.Key0 && key <= Key.Key9) return '0' + (key - Key.Key0);
            if (key == Key.Space) return ' ';
            return 0;
        }
    }
}
