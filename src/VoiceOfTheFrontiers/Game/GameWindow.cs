using System;
using System.Threading;

namespace VoiceOfTheFrontiers.Game
{
    /// <summary>
    /// The game's top-level window: found by process id, used to map cocos world
    /// points to client pixels and to post input. cocos2d-x routes ordinary
    /// WM_MOUSE*/WM_KEY* messages straight into its touch and keyboard
    /// dispatchers (confirmed in the disassembled WindowProc), so a posted click
    /// is handled exactly like a real one.
    /// </summary>
    internal sealed class GameWindow
    {
        private const uint WM_KEYDOWN = 0x100, WM_KEYUP = 0x101, WM_CHAR = 0x102;
        private const uint WM_MOUSEMOVE = 0x200, WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202;
        private const uint WM_RBUTTONDOWN = 0x204, WM_RBUTTONUP = 0x205;

        private readonly uint _pid;
        public IntPtr Hwnd { get; private set; }

        public GameWindow(uint pid) { _pid = pid; }

        public bool Find()
        {
            // Keep the window while it lives; if the game replaces it (a display
            // mode change), find the new one so clicks and keys follow it.
            if (Hwnd != IntPtr.Zero && Native.IsWindow(Hwnd) && Native.IsWindowVisible(Hwnd)) return true;
            if (Hwnd != IntPtr.Zero) Log.Info("game window gone; looking for it again");
            Hwnd = IntPtr.Zero;
            IntPtr found = IntPtr.Zero, firstVisible = IntPtr.Zero;
            Native.EnumWindows((h, lp) =>
            {
                Native.GetWindowThreadProcessId(h, out uint wpid);
                if (wpid != _pid || !Native.IsWindowVisible(h)) return true;
                if (firstVisible == IntPtr.Zero) firstVisible = h;
                if (Native.ClassName(h) == "Cocos2dxWin32") { found = h; return false; }
                return true;
            }, IntPtr.Zero);
            Hwnd = found != IntPtr.Zero ? found : firstVisible;
            if (Hwnd != IntPtr.Zero) Log.Info($"game window {Hwnd.ToInt64():X} '{Native.ClassName(Hwnd)}'");
            return Hwnd != IntPtr.Zero;
        }

        public bool IsForeground => Hwnd != IntPtr.Zero && Native.GetForegroundWindow() == Hwnd;

        public bool ClientSize(out int w, out int h)
        {
            w = h = 0;
            if (Hwnd == IntPtr.Zero || !Native.GetClientRect(Hwnd, out var r)) return false;
            w = r.Width; h = r.Height;
            return w > 0 && h > 0;
        }

        private static IntPtr LParam(int x, int y) => (IntPtr)((y << 16) | (x & 0xFFFF));

        /// <summary>Click at a client-pixel coordinate (press and release, a few frames apart).</summary>
        public void ClickClient(int x, int y)
        {
            if (Hwnd == IntPtr.Zero) return;
            IntPtr lp = LParam(x, y);
            Native.PostMessageW(Hwnd, WM_MOUSEMOVE, IntPtr.Zero, lp);
            Native.PostMessageW(Hwnd, WM_LBUTTONDOWN, (IntPtr)1, lp);
            Thread.Sleep(60);
            Native.PostMessageW(Hwnd, WM_LBUTTONUP, IntPtr.Zero, lp);
            Log.Debug($"click client ({x},{y})");
        }

        /// <summary>
        /// Click at a world point (cocos points, y-up) given the scene's design
        /// resolution: scale to client pixels and flip Y. Returns the client point.
        /// </summary>
        public bool ClickWorld(float worldX, float worldY, float designW, float designH, out int cx, out int cy)
        {
            cx = cy = 0;
            if (!ClientSize(out int cw, out int ch) || designW <= 0 || designH <= 0) return false;
            cx = (int)Math.Round(worldX * cw / designW);
            cy = (int)Math.Round(ch - worldY * ch / designH);
            ClickClient(cx, cy);
            return true;
        }

        /// <summary>Right-click a world point (on the quadrant map: move the ship there).</summary>
        public bool RightClickWorld(float worldX, float worldY, float designW, float designH)
        {
            if (Hwnd == IntPtr.Zero || !ClientSize(out int cw, out int ch) || designW <= 0 || designH <= 0) return false;
            int cx = (int)Math.Round(worldX * cw / designW);
            int cy = (int)Math.Round(ch - worldY * ch / designH);
            IntPtr lp = LParam(cx, cy);
            Native.PostMessageW(Hwnd, WM_MOUSEMOVE, IntPtr.Zero, lp);
            Thread.Sleep(30);
            Native.PostMessageW(Hwnd, WM_RBUTTONDOWN, (IntPtr)2, lp);
            Thread.Sleep(60);
            Native.PostMessageW(Hwnd, WM_RBUTTONUP, IntPtr.Zero, lp);
            Log.Debug($"right-click client ({cx},{cy})");
            return true;
        }

        /// <summary>
        /// Drag with the left button from one world point to another, the way a
        /// player scrolls a list: press, move in small steps, hold still so the
        /// list does not coast, release. cocos2d scroll views ignore the first few
        /// pixels of a drag, so the content moves a little less than the drag.
        /// </summary>
        public void DragWorld(float wx0, float wy0, float wx1, float wy1, float designW, float designH, int steps = 10)
        {
            if (Hwnd == IntPtr.Zero || !ClientSize(out int cw, out int ch) || designW <= 0 || designH <= 0) return;
            int X(float wx) => (int)Math.Round(wx * cw / designW);
            int Y(float wy) => (int)Math.Round(ch - wy * ch / designH);
            int x0 = X(wx0), y0 = Y(wy0), x1 = X(wx1), y1 = Y(wy1);
            Native.PostMessageW(Hwnd, WM_MOUSEMOVE, IntPtr.Zero, LParam(x0, y0));
            Thread.Sleep(15);
            Native.PostMessageW(Hwnd, WM_LBUTTONDOWN, (IntPtr)1, LParam(x0, y0));
            Thread.Sleep(40);
            for (int i = 1; i <= steps; i++)
            {
                int x = x0 + (x1 - x0) * i / steps, y = y0 + (y1 - y0) * i / steps;
                Native.PostMessageW(Hwnd, WM_MOUSEMOVE, (IntPtr)1, LParam(x, y));
                Thread.Sleep(25);
            }
            for (int i = 0; i < 3; i++)
            {
                Native.PostMessageW(Hwnd, WM_MOUSEMOVE, (IntPtr)1, LParam(x1, y1));
                Thread.Sleep(40);
            }
            Native.PostMessageW(Hwnd, WM_LBUTTONUP, IntPtr.Zero, LParam(x1, y1));
            Log.Debug($"drag client ({x0},{y0}) -> ({x1},{y1})");
        }

        /// <summary>Tap a virtual key on the game window (for the game's own keybindings).</summary>
        public void PressKey(int vk)
        {
            if (Hwnd == IntPtr.Zero) return;
            Native.PostMessageW(Hwnd, WM_KEYDOWN, (IntPtr)vk, (IntPtr)1);
            Thread.Sleep(30);
            Native.PostMessageW(Hwnd, WM_KEYUP, (IntPtr)vk, unchecked((IntPtr)(int)0xC0000001));
        }

        /// <summary>
        /// Send characters to the game's text entry. cocos2d-x reads WM_CHAR: '\r'
        /// finishes the entry and '\b' deletes the last character.
        /// </summary>
        public void TypeChars(string text)
        {
            if (Hwnd == IntPtr.Zero || text == null) return;
            foreach (char ch in text)
            {
                Native.PostMessageW(Hwnd, WM_CHAR, (IntPtr)ch, (IntPtr)1);
                Thread.Sleep(20);
            }
        }
    }
}
