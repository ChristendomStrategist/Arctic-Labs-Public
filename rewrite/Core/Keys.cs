using System.Collections.Generic;

namespace HearthstoneAccess.Core
{
    // A key press in platform-neutral form. The platform maps physical keys (Unity KeyCode on the Mac) to these
    // names: "Up", "Down", "Left", "Right", "Home", "End", "PageUp", "PageDown", "Enter", "Space", "Backspace",
    // "Tab", "Escape", "Delete", "F1".."F15", "A".."Z", "0".."9", "Semicolon", "LeftBracket", "RightBracket".
    public struct KeyPress
    {
        public string Code;
        public bool Shift;
        public bool Control;
        public bool Option;
        public bool Command;
        // What was really pressed, when it stands for something else (ForLayout)
        public string Pressed;

        public KeyPress(string code, bool shift = false, bool control = false, bool option = false, bool command = false)
        {
            Code = code;
            Shift = shift;
            Control = control;
            Option = option;
            Command = command;
            Pressed = null;
        }

        public bool Is(string code) => Code == code && !Shift && !Control && !Option && !Command;
        public bool IsShift(string code) => Code == code && Shift && !Control && !Option && !Command;

        public bool NoModifiers => !Shift && !Control && !Option && !Command;

        // Option with an arrow key on a Mac is what fn with it is: many Mac keyboards don't have these keys
        private static readonly Dictionary<string, string> s_optionArrows = new Dictionary<string, string>
        {
            { "Left", "Home" }, { "Right", "End" }, { "Up", "PageUp" }, { "Down", "PageDown" },
        };

        // The arrow key that is this key with Option, or null
        public static string OptionArrowFor(string code)
        {
            foreach (var pair in s_optionArrows)
            {
                if (pair.Value == code)
                {
                    return pair.Key;
                }
            }
            return null;
        }

        // This concerns shortcuts only. Text input and clipboard access use the host's keys.
        // Discard the whole chord. Dropping only the modifier could turn a
        // system shortcut into an unmodified play or purchase.
        public static bool Reserved(bool mac, bool control, bool option) => mac ? control : option;

        public KeyPress ForLayout(bool mac)
        {
            if (Reserved(mac, Control, Option)) return default;
            if (!mac) return this;
            bool copy = Command && !Option && !Shift && Code == "C";
            if (!copy && (!Option || Command)) return this;
            var key = this;
            key.Pressed = ToString();
            key.Option = key.Command = false;
            if (s_optionArrows.TryGetValue(Code, out var arrow))
            {
                key.Code = arrow;
            }
            else
            {
                key.Control = Code != "F11" && Code != "F12";
            }
            return key;
        }

        // For the log: "Shift+Tab", or "Option+Left (Home)" for a key that stands for another
        public override string ToString()
        {
            var name = Name();
            return Pressed == null ? name : $"{Pressed} ({name})";
        }

        private string Name()
        {
            return (Control ? "Control+" : "") + (Option ? "Option+" : "") + (Shift ? "Shift+" : "") + (Command ? "Command+" : "") + Code;
        }

        public static KeyPress Parse(string text)
        {
            var key = new KeyPress();
            foreach (var part in text.Split('+'))
            {
                switch (part)
                {
                    case "Shift": key.Shift = true; break;
                    case "Control": case "Ctrl": key.Control = true; break;
                    case "Option": case "Alt": key.Option = true; break;
                    case "Command": case "Cmd": key.Command = true; break;
                    default: key.Code = part; break;
                }
            }
            return key;
        }
    }
}
