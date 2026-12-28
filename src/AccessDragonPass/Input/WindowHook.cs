using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading;

namespace AccessDragonPass.Input
{
    /// <summary>
    /// The game's windows: keyboard capture and synthetic mouse clicks.
    ///
    /// The Marmalade loader runs its window on a separate UI thread
    /// (MainWndClass with an s3eSurfaceWndClass child). We subclass both. Keys
    /// the mod handles are queued for the mod thread and never reach the game;
    /// everything else passes through. Clicks are posted as ordinary mouse
    /// messages, so the game handles them exactly like a real click.
    /// </summary>
    internal static class WindowHook
    {
        private const uint WM_KEYDOWN = 0x100, WM_KEYUP = 0x101, WM_CHAR = 0x102, WM_SYSKEYDOWN = 0x104, WM_SYSKEYUP = 0x105, WM_SYSCHAR = 0x106;
        private const uint WM_MOUSEMOVE = 0x200, WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202, WM_MOUSEWHEEL = 0x20A;
        private const uint WM_KILLFOCUS = 0x8, WM_SETFOCUS = 0x7, WM_ACTIVATEAPP = 0x1C;

        public static IntPtr MainWindow { get; private set; }
        public static IntPtr Surface { get; private set; }
        public static uint UiThreadId { get; private set; }

        /// <summary>Signalled whenever a key is queued, so the mod thread wakes at once.</summary>
        public static readonly AutoResetEvent KeyArrived = new AutoResetEvent(false);
        private static readonly ConcurrentQueue<KeyPress> Keys = new ConcurrentQueue<KeyPress>();

        /// <summary>Decides, on the UI thread, whether a key belongs to the mod. Set by the mod thread.</summary>
        public static volatile Func<KeyPress, bool> ShouldCapture = k => true;

        /// <summary>
        /// A game text field is being edited: every key goes to the game, and
        /// what is typed is queued so the mod can echo it.
        /// </summary>
        public static volatile bool TypingMode;
        private static readonly ConcurrentQueue<char> Typed = new ConcurrentQueue<char>();
        public static bool TryDequeueTyped(out char c) => Typed.TryDequeue(out c);

        private static WndProcA _proc;          // kept alive: the window holds a pointer to its thunk
        private static IntPtr _origMain, _origSurface;
        private static readonly bool[] Swallowed = new bool[256];

        private delegate IntPtr WndProcA(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")] private static extern IntPtr SetWindowLongA(IntPtr hwnd, int index, IntPtr value);
        [DllImport("user32.dll")] private static extern IntPtr CallWindowProcA(IntPtr prev, IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool PostMessageA(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern IntPtr FindWindowExA(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hwnd, ref POINT p);
        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }

        /// <summary>Move the real mouse cursor to a UI coordinate (debug experiments).</summary>
        public static void MoveCursor(int uiX, int uiY, int rootW, int rootH)
        {
            if (!ToClient(uiX, uiY, rootW, rootH, out int x, out int y)) return;
            var p = new POINT { X = x, Y = y };
            ClientToScreen(Surface, ref p);
            SetCursorPos(p.X, p.Y);
        }

        /// <summary>Find the game windows (they appear shortly after startup) and subclass them.</summary>
        public static bool Install()
        {
            if (MainWindow != IntPtr.Zero) return true;
            uint pid = Native.GetCurrentProcessId();
            IntPtr found = IntPtr.Zero;
            Native.EnumWindows((h, lp) =>
            {
                Native.GetWindowThreadProcessId(h, out uint wpid);
                if (wpid == pid && Native.ClassName(h) == "MainWndClass") { found = h; return false; }
                return true;
            }, IntPtr.Zero);
            if (found == IntPtr.Zero) return false;
            IntPtr surface = FindWindowExA(found, IntPtr.Zero, "s3eSurfaceWndClass", null);
            if (surface == IntPtr.Zero) return false;

            MainWindow = found;
            Surface = surface;
            UiThreadId = Native.GetWindowThreadProcessId(found, out _);
            _proc = Proc;
            IntPtr thunk = Marshal.GetFunctionPointerForDelegate(_proc);
            _origMain = SetWindowLongA(found, Native.GWL_WNDPROC, thunk);
            _origSurface = SetWindowLongA(surface, Native.GWL_WNDPROC, thunk);
            Log.Info($"WindowHook: main {found.ToInt32():X} surface {surface.ToInt32():X} ui thread {UiThreadId}");
            return true;
        }

        private static IntPtr Proc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            IntPtr orig = hwnd == Surface ? _origSurface : _origMain;
            try
            {
                switch (msg)
                {
                    case WM_KEYDOWN:
                    case WM_SYSKEYDOWN:
                    {
                        int vk = wParam.ToInt32() & 0xFF;
                        var k = new KeyPress(vk,
                            (Native.GetKeyState(0x11) & 0x8000) != 0,
                            (Native.GetKeyState(0x10) & 0x8000) != 0,
                            (Native.GetKeyState(0x12) & 0x8000) != 0,
                            ((long)lParam & 0x40000000) != 0);
                        if (TypingMode)
                        {
                            if (vk == 0x08 || vk == 0x2E) { Typed.Enqueue(vk == 0x08 ? '\b' : '\u007f'); KeyArrived.Set(); }
                            Swallowed[vk] = false;
                            break;
                        }
                        if (!IsModifierOrSystem(k) && ShouldCapture(k))
                        {
                            Swallowed[vk] = true;
                            Keys.Enqueue(k);
                            KeyArrived.Set();
                            return IntPtr.Zero;
                        }
                        Swallowed[vk] = false;
                        break;
                    }
                    case WM_KEYUP:
                    case WM_SYSKEYUP:
                    {
                        int vk = wParam.ToInt32() & 0xFF;
                        if (Swallowed[vk]) { Swallowed[vk] = false; return IntPtr.Zero; }
                        break;
                    }
                    case WM_CHAR:
                    case WM_SYSCHAR:
                        // TranslateMessage already turned a swallowed keydown into a char.
                        if (AnySwallowedDown()) return IntPtr.Zero;
                        if (TypingMode && msg == WM_CHAR)
                        {
                            char c = (char)(wParam.ToInt32() & 0xFF);
                            if (c >= 0x20) { Typed.Enqueue(c); KeyArrived.Set(); }
                        }
                        break;
                }
            }
            catch (Exception ex)
            {
                Log.Exception("WndProc", ex);
            }
            return CallWindowProcA(orig, hwnd, msg, wParam, lParam);
        }

        private static bool AnySwallowedDown()
        {
            for (int i = 0; i < 256; i++) if (Swallowed[i]) return true;
            return false;
        }

        /// <summary>
        /// Keys that always pass through: modifiers on their own, the screen
        /// reader's Insert and Caps Lock, the Windows keys, and Alt+F4,
        /// Alt+Enter (fullscreen) and Alt+Tab.
        /// </summary>
        private static bool IsModifierOrSystem(KeyPress k)
        {
            switch (k.Vk)
            {
                case 0x00: case 0x10: case 0x11: case 0x12: case 0x14: case 0x2D: case 0x5B: case 0x5C: case 0x5D:
                case 0x90: case 0x91: case 0xA0: case 0xA1: case 0xA2: case 0xA3: case 0xA4: case 0xA5:
                    return true;
            }
            return k.Alt && (k.Vk == 0x73 || k.Vk == 0x0D || k.Vk == 0x09);
        }

        public static bool TryDequeue(out KeyPress k) => Keys.TryDequeue(out k);

        /// <summary>Post a key to the game window as if typed (debug channel: exercises the whole WndProc path).</summary>
        public static void PostKey(int vk, char ch)
        {
            IntPtr target = MainWindow;
            // The message loop's TranslateMessage makes the WM_CHAR, as for a real key.
            PostMessageA(target, WM_KEYDOWN, (IntPtr)vk, (IntPtr)1);
            PostMessageA(target, WM_KEYUP, (IntPtr)vk, unchecked((IntPtr)(int)0xC0000001));
        }

        [DllImport("user32.dll")] private static extern IntPtr SendMessageA(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

        /// <summary>Deliver a key straight to the window procedure, skipping the loop's TranslateMessage (debug channel).</summary>
        public static void SendKey(int vk)
        {
            SendMessageA(MainWindow, WM_KEYDOWN, (IntPtr)vk, (IntPtr)1);
            SendMessageA(MainWindow, WM_KEYUP, (IntPtr)vk, unchecked((IntPtr)(int)0xC0000001));
        }

        /// <summary>Post a character on its own (debug channel).</summary>
        public static void PostChar(char ch) => PostMessageA(MainWindow, WM_CHAR, (IntPtr)ch, (IntPtr)1);

        /// <summary>Queue a key as if typed (used by the debug command channel).</summary>
        public static void Inject(KeyPress k)
        {
            Keys.Enqueue(k);
            KeyArrived.Set();
        }

        // ---------------- clicks ----------------

        /// <summary>Client size of the game surface, and the UI root size it maps from.</summary>
        public static bool ToClient(int uiX, int uiY, int uiW, int uiH, out int cx, out int cy)
        {
            cx = cy = 0;
            if (Surface == IntPtr.Zero || uiW <= 0 || uiH <= 0) return false;
            if (!Native.GetClientRect(Surface, out var r)) return false;
            cx = (int)((long)uiX * (r.Right - r.Left) / uiW);
            cy = (int)((long)uiY * (r.Bottom - r.Top) / uiH);
            return true;
        }

        private static IntPtr MakeLParam(int x, int y) => (IntPtr)((y << 16) | (x & 0xFFFF));

        /// <summary>
        /// Click at a UI coordinate. Press and release are posted a few frames
        /// apart so the game's pointer polling sees both edges.
        /// </summary>
        public static void Click(int uiX, int uiY, int rootW, int rootH) => Click(uiX, uiY, rootW, rootH, ClickMode);

        /// <summary>Experimental click styles (debug command "clickmode").</summary>
        public static int ClickMode = 0;

        public static void Click(int uiX, int uiY, int rootW, int rootH, int mode)
        {
            if (!ToClient(uiX, uiY, rootW, rootH, out int x, out int y)) return;
            IntPtr lp = MakeLParam(x, y);
            if (mode == 6)
            {
                // Post to the top-level window instead of the surface child.
                PostMessageA(MainWindow, WM_MOUSEMOVE, IntPtr.Zero, lp);
                PostMessageA(MainWindow, WM_LBUTTONDOWN, (IntPtr)1, lp);
                Thread.Sleep(80);
                PostMessageA(MainWindow, WM_LBUTTONUP, IntPtr.Zero, lp);
                Log.Debug($"click(main) ui({uiX},{uiY}) -> client({x},{y})");
                return;
            }
            if (mode == 4)
            {
                PostMessageA(Surface, WM_MOUSEMOVE, IntPtr.Zero, lp);
                Thread.Sleep(40);
                PostMessageA(Surface, WM_LBUTTONDOWN, (IntPtr)1, lp);
                for (int i = 0; i < 5; i++) { Thread.Sleep(30); PostMessageA(Surface, WM_MOUSEMOVE, (IntPtr)1, lp); }
                PostMessageA(Surface, WM_LBUTTONUP, IntPtr.Zero, lp);
                Thread.Sleep(40);
                PostMessageA(Surface, WM_MOUSEMOVE, IntPtr.Zero, lp);
                Log.Debug($"click4 ui({uiX},{uiY}) -> client({x},{y})");
                return;
            }
            PostMessageA(Surface, WM_MOUSEMOVE, IntPtr.Zero, lp);
            if (mode >= 2) Thread.Sleep(60);
            PostMessageA(Surface, WM_LBUTTONDOWN, (IntPtr)1, lp);
            Thread.Sleep(mode == 3 ? 250 : mode == 5 ? 700 : 70);
            if (mode == 1) PostMessageA(Surface, WM_MOUSEMOVE, (IntPtr)1, lp);
            PostMessageA(Surface, WM_LBUTTONUP, IntPtr.Zero, lp);
            Log.Debug($"click ui({uiX},{uiY}) -> client({x},{y}) mode {mode}");
        }

        /// <summary>Press, move and release: drags a slider or scrolls a list.</summary>
        public static void Drag(int x0, int y0, int x1, int y1, int rootW, int rootH, int steps = 8)
        {
            if (!ToClient(x0, y0, rootW, rootH, out int ax, out int ay)) return;
            if (!ToClient(x1, y1, rootW, rootH, out int bx, out int by)) return;
            PostMessageA(Surface, WM_MOUSEMOVE, IntPtr.Zero, MakeLParam(ax, ay));
            PostMessageA(Surface, WM_LBUTTONDOWN, (IntPtr)1, MakeLParam(ax, ay));
            Thread.Sleep(50);
            for (int i = 1; i <= steps; i++)
            {
                int x = ax + (bx - ax) * i / steps, y = ay + (by - ay) * i / steps;
                PostMessageA(Surface, WM_MOUSEMOVE, (IntPtr)1, MakeLParam(x, y));
                Thread.Sleep(25);
            }
            PostMessageA(Surface, WM_LBUTTONUP, IntPtr.Zero, MakeLParam(bx, by));
        }

        /// <summary>Park the real cursor position far from anything, so a hover state never lingers.</summary>
        public static void MoveAway(int rootW, int rootH)
        {
            if (!ToClient(rootW - 1, rootH - 1, rootW, rootH, out int x, out int y)) return;
            PostMessageA(Surface, WM_MOUSEMOVE, IntPtr.Zero, MakeLParam(x, y));
        }
    }
}
