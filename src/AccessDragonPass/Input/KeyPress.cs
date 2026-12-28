using System.Text;

namespace AccessDragonPass.Input
{
    /// <summary>One key press with its modifiers, as seen by the game window.</summary>
    internal readonly struct KeyPress
    {
        public readonly int Vk;
        public readonly bool Ctrl, Shift, Alt, Repeat;

        public KeyPress(int vk, bool ctrl = false, bool shift = false, bool alt = false, bool repeat = false)
        {
            Vk = vk; Ctrl = ctrl; Shift = shift; Alt = alt; Repeat = repeat;
        }

        public bool NoMods => !Ctrl && !Shift && !Alt;
        public bool Is(int vk) => Vk == vk && NoMods;
        public bool IsShift(int vk) => Vk == vk && Shift && !Ctrl && !Alt;
        public bool IsCtrl(int vk) => Vk == vk && Ctrl && !Shift && !Alt;
        public bool IsCtrlShift(int vk) => Vk == vk && Ctrl && Shift && !Alt;

        /// <summary>1..9 from the top row or the numpad, else 0.</summary>
        public int Digit =>
            Vk >= 0x31 && Vk <= 0x39 ? Vk - 0x30 :
            Vk >= 0x61 && Vk <= 0x69 ? Vk - 0x60 : 0;

        public override string ToString()
        {
            var sb = new StringBuilder();
            if (Ctrl) sb.Append("Ctrl+");
            if (Shift) sb.Append("Shift+");
            if (Alt) sb.Append("Alt+");
            sb.Append(VkName(Vk));
            return sb.ToString();
        }

        public static string VkName(int vk)
        {
            switch (vk)
            {
                case 0x08: return "Backspace";
                case 0x09: return "Tab";
                case 0x0D: return "Enter";
                case 0x1B: return "Escape";
                case 0x20: return "Space";
                case 0x21: return "PageUp";
                case 0x22: return "PageDown";
                case 0x23: return "End";
                case 0x24: return "Home";
                case 0x25: return "Left";
                case 0x26: return "Up";
                case 0x27: return "Right";
                case 0x28: return "Down";
                case 0x2E: return "Delete";
            }
            if (vk >= 0x30 && vk <= 0x39 || vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
            if (vk >= 0x60 && vk <= 0x69) return "Num" + (vk - 0x60);
            if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);
            return "VK" + vk.ToString("X2");
        }

        /// <summary>Parse "Ctrl+Shift+F3", "Down", "Enter", "A" (debug command channel).</summary>
        public static bool TryParse(string s, out KeyPress k)
        {
            k = default;
            bool ctrl = false, shift = false, alt = false;
            string[] parts = s.Trim().Split('+');
            for (int i = 0; i < parts.Length - 1; i++)
            {
                string m = parts[i].Trim().ToLowerInvariant();
                if (m == "ctrl") ctrl = true; else if (m == "shift") shift = true; else if (m == "alt") alt = true; else return false;
            }
            string key = parts[parts.Length - 1].Trim();
            for (int vk = 1; vk < 256; vk++)
            {
                if (string.Equals(VkName(vk), key, System.StringComparison.OrdinalIgnoreCase))
                {
                    k = new KeyPress(vk, ctrl, shift, alt);
                    return true;
                }
            }
            return false;
        }
    }
}
