using UnityEngine;

namespace VI_Millionaire
{
    /// <summary>One keypress plus its modifiers, as the router hands it to a screen.</summary>
    public struct AccessKey
    {
        public KeyCode Code;
        public bool Shift;
        public bool Control;
        public bool Alt;

        /// <summary>The printable character for a letter or digit key, or '\0'.</summary>
        public char Character;

        public AccessKey(KeyCode code, bool shift, bool control, bool alt, char character)
        {
            Code = code;
            Shift = shift;
            Control = control;
            Alt = alt;
            Character = character;
        }

        /// <summary>True when no modifier is held, which is how plain navigation keys arrive.</summary>
        public bool Plain
        {
            get { return !Shift && !Control && !Alt; }
        }

        public bool Is(KeyCode code)
        {
            return Code == code;
        }

        /// <summary>Enter on either the main keyboard or the numeric keypad.</summary>
        public bool IsEnter
        {
            get { return Code == KeyCode.Return || Code == KeyCode.KeypadEnter; }
        }

        public bool IsBack
        {
            get { return Code == KeyCode.Escape || Code == KeyCode.Backspace; }
        }

        public bool IsLetterOrDigit
        {
            get { return Character != '\0' && char.IsLetterOrDigit(Character); }
        }

        public override string ToString()
        {
            string mods = "";
            if (Control) mods += "Ctrl+";
            if (Alt) mods += "Alt+";
            if (Shift) mods += "Shift+";
            return mods + Code;
        }
    }
}
