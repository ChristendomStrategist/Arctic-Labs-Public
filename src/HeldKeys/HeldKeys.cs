using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

[assembly: AssemblyTitle("Trivia TVI: held keys")]
[assembly: AssemblyDescription("Keeps the repeats of a held key from silencing the screen reader while the game is in front. Closes with the game.")]
[assembly: AssemblyProduct("Trivia TVI")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace TriviaTVI.Helper
{
    /// <summary>
    /// Lets speech be heard while a key is held down. The game is played by holding keys: an
    /// answer, Enter to skip or confirm, an arrow to move the pin or the slider. Windows repeats a
    /// held key about thirty times a second, and NVDA stops talking at every key-down it sees.
    /// This keyboard hook is asked before the screen reader's and drops only the repeats of a key
    /// that is already down, only while the game is the window in front. The first press and the
    /// release always go through, and the game needs nothing more. It stores and sends nothing.
    ///
    /// It has to be a program of its own: Windows does not call a low-level hook that belongs to
    /// the program in front when that program reads raw input, and no other hook is called either,
    /// so from inside the game it could take every key away from the screen reader.
    ///
    /// Started by the mod with the game's process id; reads "keys" (all but the arrows, which move
    /// through the menus), "arrows" (the arrows too, on a map or number line) and "off" from
    /// standard input, and ends when that closes, which happens however the game ends.
    /// </summary>
    internal static class HeldKeys
    {
        private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct Msg { public IntPtr Hwnd; public uint Message; public IntPtr W, L; public uint Time; public int X, Y; public uint Private; }

        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern int GetMessage(out Msg msg, IntPtr hwnd, uint min, uint max);
        [DllImport("user32.dll")] private static extern bool PeekMessage(out Msg msg, IntPtr hwnd, uint min, uint max, uint remove);
        [DllImport("user32.dll")] private static extern bool PostThreadMessage(uint thread, uint message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string name);

        private const int KeyboardLowLevel = 13;
        private const int KeyDown = 0x100, KeyUp = 0x101, SysKeyDown = 0x104, SysKeyUp = 0x105;
        private const uint Quit = 0x12, Change = 0x8001;   // WM_QUIT, WM_APP + 1
        private const int Off = 0, KeysOnly = 1, KeysAndArrows = 2;

        private static readonly HookProc proc = Hook;   // held here so it is never collected while Windows has it
        private static readonly bool[] down = new bool[256];
        private static readonly bool[] dropping = new bool[256];
        private static uint game;
        private static IntPtr hook;
        private static int mode;
        private static int kept;

        private static int Main(string[] args)
        {
            if (args.Length != 1 || !uint.TryParse(args[0], out game)) return 1;
            try { Thread.CurrentThread.Priority = ThreadPriority.Highest; } catch { }
            Msg m;
            uint me = GetCurrentThreadId();
            PeekMessage(out m, IntPtr.Zero, 0, 0, 0);   // makes the message queue
            var reader = new Thread(delegate()
            {
                try
                {
                    string line;
                    while ((line = Console.In.ReadLine()) != null)
                        PostThreadMessage(me, Change, (IntPtr)(line == "arrows" ? KeysAndArrows : line == "keys" ? KeysOnly : Off), IntPtr.Zero);
                }
                catch { }
                PostThreadMessage(me, Quit, IntPtr.Zero, IntPtr.Zero);
            });
            reader.IsBackground = true;
            reader.Start();

            while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0)
            {
                if (m.Message == Change)
                {
                    int was = mode;
                    mode = (int)m.W;
                    if (mode != Off && was == Off)
                    {
                        // Set anew each time the game comes to the front: the newest hook is asked first.
                        Release();
                        Array.Clear(down, 0, down.Length);
                        Array.Clear(dropping, 0, dropping.Length);
                        hook = SetWindowsHookEx(KeyboardLowLevel, proc, GetModuleHandle(null), 0);
                        Say(hook != IntPtr.Zero ? "on" : "no hook, error " + Marshal.GetLastWin32Error());
                    }
                }
                if (mode == Off) Release();
            }
            Release();
            return 0;
        }

        private static void Release()
        {
            if (hook == IntPtr.Zero) return;
            UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
            Say("off, " + kept + " repeats kept from the screen reader");
            kept = 0;
        }

        private static void Say(string s)
        {
            try { Console.Out.WriteLine(s); Console.Out.Flush(); } catch { }
        }

        private static bool IsArrow(int vk) { return vk >= 0x25 && vk <= 0x28; }

        /// <summary>Enter, Escape, Space, letters, digits (both rows) and the arrows.</summary>
        private static bool Ours(int vk)
        {
            return vk == 0x0D || vk == 0x1B || vk == 0x20 || (vk >= '0' && vk <= '9') || (vk >= 'A' && vk <= 'Z') || (vk >= 0x60 && vk <= 0x69) || IsArrow(vk);
        }

        private static IntPtr Hook(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0)
            {
                int vk = Marshal.ReadInt32(lParam);
                if (vk > 0 && vk < 256 && Ours(vk))
                {
                    int msg = (int)wParam;
                    if (msg == KeyUp || msg == SysKeyUp) down[vk] = dropping[vk] = false;
                    else if (msg == KeyDown || msg == SysKeyDown)
                    {
                        // Inside the hook the key's state is still the one before this event.
                        if (down[vk] && (GetAsyncKeyState(vk) & 0x8000) != 0 && GameInFront()
                            // An arrow held as the map closes stays quiet until it is let go.
                            && (!IsArrow(vk) || mode == KeysAndArrows || dropping[vk]))
                        {
                            dropping[vk] = true;
                            kept++;
                            return (IntPtr)1;
                        }
                        down[vk] = true;
                    }
                }
            }
            return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        }

        private static bool GameInFront()
        {
            uint pid;
            GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            return pid == game;
        }
    }
}
