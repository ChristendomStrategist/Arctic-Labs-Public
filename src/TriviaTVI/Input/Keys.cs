using System;
using System.Collections.Generic;

namespace TriviaTVI.Input
{
    /// <summary>Virtual-key codes by name, for the command channel and the key log.</summary>
    internal static class Keys
    {
        public const int Back = 0x08, Tab = 0x09, Return = 0x0D, Shift = 0x10, Control = 0x11, Alt = 0x12,
            Escape = 0x1B, Space = 0x20, PageUp = 0x21, PageDown = 0x22, End = 0x23, Home = 0x24,
            Left = 0x25, Up = 0x26, Right = 0x27, Down = 0x28, Insert = 0x2D, Delete = 0x2E,
            F1 = 0x70, F2 = 0x71, F3 = 0x72, F4 = 0x73, F5 = 0x74, F6 = 0x75, F7 = 0x76, F8 = 0x77,
            F9 = 0x78, F10 = 0x79, F11 = 0x7A, F12 = 0x7B,
            OemSemicolon = 0xBA, OemPlus = 0xBB, OemComma = 0xBC, OemMinus = 0xBD, OemPeriod = 0xBE,
            OemQuestion = 0xBF, OemTilde = 0xC0, OemOpenBracket = 0xDB, OemPipe = 0xDC, OemCloseBracket = 0xDD,
            OemQuote = 0xDE, Apps = 0x5D,
            NumPad0 = 0x60, Multiply = 0x6A, Add = 0x6B, Subtract = 0x6D, Decimal = 0x6E, Divide = 0x6F;

        private static readonly Dictionary<string, int> ByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["Back"] = Back, ["Backspace"] = Back, ["Tab"] = Tab, ["Enter"] = Return, ["Return"] = Return,
            ["Shift"] = Shift, ["Ctrl"] = Control, ["Control"] = Control, ["Alt"] = Alt,
            ["Escape"] = Escape, ["Esc"] = Escape, ["Space"] = Space, ["PageUp"] = PageUp, ["PageDown"] = PageDown,
            ["End"] = End, ["Home"] = Home, ["Left"] = Left, ["Up"] = Up, ["Right"] = Right, ["Down"] = Down,
            ["Insert"] = Insert, ["Delete"] = Delete,
            ["Semicolon"] = OemSemicolon, ["Equals"] = OemPlus, ["Comma"] = OemComma, ["Minus"] = OemMinus,
            ["Period"] = OemPeriod, ["Slash"] = OemQuestion, ["Grave"] = OemTilde, ["LeftBracket"] = OemOpenBracket,
            ["Backslash"] = OemPipe, ["RightBracket"] = OemCloseBracket, ["Quote"] = OemQuote, ["Apps"] = Apps,
        };

        public static int Parse(string name)
        {
            if (ByName.TryGetValue(name, out int vk)) return vk;
            if (name.Length == 1 && char.IsLetterOrDigit(name[0])) return char.ToUpperInvariant(name[0]);
            if (name.Length >= 2 && (name[0] == 'F' || name[0] == 'f') && int.TryParse(name.Substring(1), out int f) && f >= 1 && f <= 24)
                return F1 + f - 1;
            if (name.StartsWith("Num", StringComparison.OrdinalIgnoreCase) && int.TryParse(name.Substring(3), out int n) && n >= 0 && n <= 9)
                return NumPad0 + n;
            if (name.StartsWith("0x") && int.TryParse(name.Substring(2), System.Globalization.NumberStyles.HexNumber, null, out int hex))
                return hex;
            return -1;
        }

        public static string Name(int vk)
        {
            foreach (var kv in ByName) if (kv.Value == vk) return kv.Key;
            if (vk >= F1 && vk <= F1 + 23) return "F" + (vk - F1 + 1);
            if ((vk >= '0' && vk <= '9') || (vk >= 'A' && vk <= 'Z')) return ((char)vk).ToString();
            if (vk >= NumPad0 && vk <= NumPad0 + 9) return "Num" + (vk - NumPad0);
            return "0x" + vk.ToString("X2");
        }

        public static bool IsDown(int vk) => (Native.GetKeyState(vk) & 0x8000) != 0;

        /// <summary>Modifiers pretended by the dev command channel ("key shift+Quote").</summary>
        public static bool FakeShift, FakeCtrl, FakeAlt;

        public static bool ShiftDown => FakeShift || ModifierDown(Shift);
        public static bool CtrlDown => FakeCtrl || ModifierDown(Control);
        public static bool AltDown => FakeAlt || ModifierDown(Alt);

        /// <summary>
        /// The physical key, and only while the game is in front. The game thread's
        /// own key state sticks "down" when focus moved away before the key was
        /// released (Shift held while switching windows), which made every later
        /// key a shifted one.
        /// </summary>
        private static bool ModifierDown(int vk) =>
            Native.GetForegroundWindow() == UE.GameThread.Hwnd && (Native.GetAsyncKeyState(vk) & 0x8000) != 0;
    }
}
