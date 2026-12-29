using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

[assembly: AssemblyTitle("Type To Continue Access: held keys")]
[assembly: AssemblyDescription("Keeps the repeats of a held key from silencing the screen reader while playing Type To Continue. Closes with the game.")]
[assembly: AssemblyProduct("Type To Continue Access")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace TypeToContinueAccess.Helper
{
    /// <summary>
    /// Lets speech be heard while a walking key is held down. Windows repeats a held key about
    /// thirty times a second, and NVDA stops talking at every key-down it sees, so holding W or
    /// S silenced everything the mod said. This keyboard hook is asked before the screen reader's.
    /// It drops only the repeats of a letter, arrow or Space that is already down, and only while the mod
    /// says the game is being played and the game is the window in front. The first press and the
    /// release always go through. It stores and sends nothing.
    ///
    /// It has to be a program of its own: Windows does not call a low-level hook that belongs to
    /// the program in front when that program reads raw input, as Unity does, and no other hook is
    /// called either, so from inside the game it took every key away from the screen reader.
    ///
    /// Started by the mod with the game's process id; reads "on" and "off" from standard input and
    /// ends when that closes, which happens however the game ends.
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
        private const uint Quit = 0x12, On = 0x8001, Off = 0x8002;   // WM_QUIT, WM_APP + 1 and + 2

        private static readonly HookProc proc = Hook;   // held here so it is never collected while Windows has it
        private static readonly bool[] down = new bool[256];
        private static uint game;
        private static IntPtr hook;
        private static bool leaving;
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
                        PostThreadMessage(me, line == "on" ? On : Off, IntPtr.Zero, IntPtr.Zero);
                }
                catch { }
                PostThreadMessage(me, Quit, IntPtr.Zero, IntPtr.Zero);
            });
            reader.IsBackground = true;
            reader.Start();

            while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0)
            {
                if (m.Message == On)
                {
                    // Set anew every time: the newest hook is the one asked first.
                    Release();
                    leaving = false;
                    Array.Clear(down, 0, down.Length);
                    hook = SetWindowsHookEx(KeyboardLowLevel, proc, GetModuleHandle(null), 0);
                    Say(hook != IntPtr.Zero ? "on" : "no hook, error " + Marshal.GetLastWin32Error());
                }
                else if (m.Message == Off)
                {
                    // A key still held when playing ends stays quiet until it
                    // is let go, so the new screen can be heard.
                    leaving = true;
                    if (!AnyDown()) Release();
                }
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

        private static bool AnyDown()
        {
            for (int i = 0; i < down.Length; i++)
            {
                if (!down[i]) continue;
                if (IsDown(i)) return true;
                down[i] = false;
            }
            return false;
        }

        // Inside the hook this is still the state before the key event being asked about.
        private static bool IsDown(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }

        private static IntPtr Hook(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0)
            {
                int vk = Marshal.ReadInt32(lParam);
                if ((vk >= 'A' && vk <= 'Z') || vk == ' ' || (vk >= 0x25 && vk <= 0x28))
                {
                    int msg = (int)wParam;
                    if (msg == KeyUp || msg == SysKeyUp)
                    {
                        down[vk] = false;
                        if (leaving) PostThreadMessage(GetCurrentThreadId(), Off, IntPtr.Zero, IntPtr.Zero);
                    }
                    else if (msg == KeyDown || msg == SysKeyDown)
                    {
                        if (down[vk] && IsDown(vk) && GameInFront()) { kept++; return (IntPtr)1; }
                        if (!leaving) down[vk] = true;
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
