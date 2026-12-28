using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading;

namespace VoiceOfTheFrontiers.Input
{
    /// <summary>One key press with its modifiers.</summary>
    internal readonly struct KeyPress
    {
        public readonly int Vk;
        public readonly bool Ctrl, Shift, Alt;

        public KeyPress(int vk, bool ctrl = false, bool shift = false, bool alt = false)
        { Vk = vk; Ctrl = ctrl; Shift = shift; Alt = alt; }

        public bool NoMods => !Ctrl && !Shift && !Alt;
        public bool Is(int vk) => Vk == vk && NoMods;

        public override string ToString()
        {
            string m = (Ctrl ? "Ctrl+" : "") + (Shift ? "Shift+" : "") + (Alt ? "Alt+" : "");
            return m + Vks.Name(Vk);
        }
    }

    /// <summary>Virtual-key constants and names the app cares about.</summary>
    internal static class Vks
    {
        public const int Back = 0x08, Tab = 0x09, Enter = 0x0D, Escape = 0x1B, Space = 0x20;
        public const int PageUp = 0x21, PageDown = 0x22, End = 0x23, Home = 0x24;
        public const int Left = 0x25, Up = 0x26, Right = 0x27, Down = 0x28;
        public const int F1 = 0x70, F2 = 0x71, F3 = 0x72, F4 = 0x73, F5 = 0x74, F6 = 0x75, F12 = 0x7B;
        public const int Multiply = 0x6A, Eight = 0x38;

        /// <summary>A to Z (first-letter navigation).</summary>
        public static bool IsLetter(int vk) => vk >= 0x41 && vk <= 0x5A;

        public static string Name(int vk)
        {
            switch (vk)
            {
                case Back: return "Backspace";
                case Tab: return "Tab";
                case Enter: return "Enter";
                case Escape: return "Escape";
                case Space: return "Space";
                case PageUp: return "PageUp";
                case PageDown: return "PageDown";
                case End: return "End";
                case Home: return "Home";
                case Left: return "Left";
                case Up: return "Up";
                case Right: return "Right";
                case Down: return "Down";
                case Multiply: return "Multiply";
            }
            if (vk >= 0x30 && vk <= 0x5A) return ((char)vk).ToString();
            if (vk >= F1 && vk <= 0x87) return "F" + (vk - 0x6F);
            return "VK" + vk.ToString("X2");
        }

        public static bool TryParse(string s, out KeyPress k)
        {
            k = default;
            bool ctrl = false, shift = false, alt = false;
            var parts = s.Trim().Split('+');
            for (int i = 0; i < parts.Length - 1; i++)
            {
                string m = parts[i].Trim().ToLowerInvariant();
                if (m == "ctrl") ctrl = true; else if (m == "shift") shift = true; else if (m == "alt") alt = true; else return false;
            }
            string key = parts[parts.Length - 1].Trim();
            for (int vk = 1; vk < 256; vk++)
                if (string.Equals(Name(vk), key, StringComparison.OrdinalIgnoreCase))
                { k = new KeyPress(vk, ctrl, shift, alt); return true; }
            return false;
        }
    }

    /// <summary>
    /// System-wide low-level keyboard hook. The companion is a separate process,
    /// so it cannot subclass the game window (the way the in-process mods do);
    /// instead it watches every key with WH_KEYBOARD_LL and, only while the game
    /// is the foreground window, claims the ones the mod navigates and passes the
    /// rest straight to the game. Keys are queued for the main loop.
    /// </summary>
    internal sealed class InputHook
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x100, WM_KEYUP = 0x101, WM_SYSKEYDOWN = 0x104, WM_SYSKEYUP = 0x105;
        private const int HC_ACTION = 0;

        private delegate IntPtr LowLevelProc(int code, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr extra; }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookExW(int id, LowLevelProc proc, IntPtr hmod, uint threadId);
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandleW(string name);
        [DllImport("user32.dll")]
        private static extern int GetMessageW(out MSG msg, IntPtr hwnd, uint min, uint max);
        [StructLayout(LayoutKind.Sequential)]
        private struct MSG { public IntPtr hwnd; public uint message; public IntPtr w, l; public uint time; public int x, y; }

        private LowLevelProc _proc;             // kept alive; the OS holds a pointer to it
        private IntPtr _hook;
        private readonly ConcurrentQueue<KeyPress> _queue = new ConcurrentQueue<KeyPress>();

        /// <summary>Signalled when a key is queued, so the main loop can wake immediately.</summary>
        public readonly AutoResetEvent Arrived = new AutoResetEvent(false);

        /// <summary>Decides (on the hook thread) whether a key belongs to the mod. Set by the controller.</summary>
        public volatile Func<KeyPress, bool> ShouldCapture = _ => false;

        /// <summary>True only while the game window is foreground; the hook is inert otherwise.</summary>
        public volatile Func<bool> GameForeground = () => false;

        public void Install()
        {
            var t = new Thread(Pump) { IsBackground = true, Name = "VotF-input" };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        private void Pump()
        {
            _proc = Callback;
            _hook = SetWindowsHookExW(WH_KEYBOARD_LL, _proc, GetModuleHandleW(null), 0);
            if (_hook == IntPtr.Zero) { Log.Error("SetWindowsHookEx failed; err " + Marshal.GetLastWin32Error()); return; }
            Log.Info("keyboard hook installed");
            while (GetMessageW(out _, IntPtr.Zero, 0, 0) > 0) { }
            UnhookWindowsHookEx(_hook);
        }

        // Keys whose press was claimed: their release is claimed too. The game acts
        // on some releases (Enter is its End Turn key in ship combat), so a release
        // let through after a claimed press did the game's thing as well as ours.
        private readonly bool[] _claimed = new bool[256];

        // Keys held that make a key press someone else's command: the screen reader's
        // own key (Insert or Caps Lock: NVDA+T, NVDA+S) and the Windows key (Win+D).
        // Followed from the key events themselves: the screen reader swallows its key,
        // so GetAsyncKeyState never sees it down.
        private readonly bool[] _held = new bool[256];

        private bool OthersKeyHeld => _held[0x2D] || _held[0x14] || _held[0x5B] || _held[0x5C];

        private IntPtr Callback(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code == HC_ACTION)
            {
                try
                {
                    bool down = wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN;
                    bool up = wParam == (IntPtr)WM_KEYUP || wParam == (IntPtr)WM_SYSKEYUP;
                    var s = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                    int vk = (int)(s.vkCode & 0xFF);
                    if (down || up) _held[vk] = down;
                    if (up && _claimed[vk])
                    {
                        _claimed[vk] = false;
                        return (IntPtr)1;   // the release of a key the game never saw pressed
                    }
                    if (down && !IsModifier(vk) && !OthersKeyHeld && GameForeground())
                    {
                        var k = new KeyPress(vk,
                            (Native.GetAsyncKeyState(0x11) & 0x8000) != 0,
                            (Native.GetAsyncKeyState(0x10) & 0x8000) != 0,
                            (Native.GetAsyncKeyState(0x12) & 0x8000) != 0);
                        if (ShouldCapture(k))
                        {
                            _claimed[vk] = true;
                            _queue.Enqueue(k);
                            Arrived.Set();
                            return (IntPtr)1; // swallow: the game never sees it
                        }
                        _claimed[vk] = false;
                    }
                }
                catch (Exception ex) { Log.Exception("hook", ex); }
            }
            return CallNextHookEx(_hook, code, wParam, lParam);
        }

        private static bool IsModifier(int vk)
        {
            switch (vk)
            {
                case 0x10: case 0x11: case 0x12:       // shift/ctrl/alt
                case 0xA0: case 0xA1: case 0xA2: case 0xA3: case 0xA4: case 0xA5:
                case 0x14: case 0x2D:                  // capslock, insert (screen-reader key)
                case 0x5B: case 0x5C:                  // windows keys
                    return true;
            }
            return false;
        }

        public bool TryDequeue(out KeyPress k) => _queue.TryDequeue(out k);

        /// <summary>Queue a key as if pressed (used by the diagnostic command channel).</summary>
        public void Inject(KeyPress k) { _queue.Enqueue(k); Arrived.Set(); }
    }
}
