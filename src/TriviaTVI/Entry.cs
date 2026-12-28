using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace TriviaTVI
{
    /// <summary>
    /// Called once by the XINPUT1_3.dll bootstrap, on the game thread, from inside
    /// UE4's first XInputGetState poll. Must return quickly: it only redirects the
    /// game's XInput imports to the system DLL and starts the mod thread.
    /// </summary>
    public static class Entry
    {
        public const string Version = "0.3.0";

        private static int _started;

        /// <summary>Folder holding FifthGrader-Win64-Shipping.exe (and the boot DLL).</summary>
        public static string ExeDir { get; private set; }

        /// <summary>&lt;exe dir&gt;\TriviaTVI: this assembly, Tolk, log, ini.</summary>
        public static string ModDir { get; private set; }

        public static void Start(string bootPath)
        {
            if (Interlocked.Exchange(ref _started, 1) != 0) return;
            try
            {
                ExeDir = Path.GetDirectoryName(bootPath);
                ModDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                Log.Init(ModDir);
                Settings.Load(ModDir);
                Log.Info($"Trivia TVI {Version} starting (CLR {Environment.Version}, boot {bootPath})");
                XInputRedirect.Install();
                var t = new Thread(ModThread.Run) { IsBackground = true, Name = "TVI main" };
                t.Start();
            }
            catch (Exception ex)
            {
                Log.Exception("Entry.Start", ex);
            }
        }
    }

    /// <summary>
    /// Points the exe's XINPUT1_3 import slots at the real system XInput, so after
    /// the first frame the game never calls into the managed bootstrap again.
    /// </summary>
    internal static unsafe class XInputRedirect
    {
        public static void Install()
        {
            string sys = Environment.GetFolderPath(Environment.SpecialFolder.System);
            IntPtr real = Native.LoadLibraryW(Path.Combine(sys, "xinput1_3.dll"));
            string which = "xinput1_3";
            if (real == IntPtr.Zero) { real = Native.LoadLibraryW(Path.Combine(sys, "xinput1_4.dll")); which = "xinput1_4"; }
            if (real == IntPtr.Zero) { Log.Warn("No system XInput DLL found; leaving the bootstrap forwarding"); return; }

            byte* exe = (byte*)Native.GetModuleHandleW(null);
            int peOff = *(int*)(exe + 0x3C);
            byte* opt = exe + peOff + 24;
            uint impRva = *(uint*)(opt + 112 + 8);   // DataDirectory[1] (PE32+)
            if (impRva == 0) return;
            int patched = 0;
            for (byte* desc = exe + impRva; *(uint*)(desc + 12) != 0; desc += 20)
            {
                string dll = Marshal.PtrToStringAnsi((IntPtr)(exe + *(uint*)(desc + 12)));
                if (!dll.Equals("XINPUT1_3.dll", StringComparison.OrdinalIgnoreCase)) continue;
                ulong* names = (ulong*)(exe + *(uint*)(desc + 0));   // OriginalFirstThunk
                ulong* iat = (ulong*)(exe + *(uint*)(desc + 16));    // FirstThunk
                for (int i = 0; names[i] != 0; i++)
                {
                    IntPtr fn;
                    string label;
                    if ((names[i] & 0x8000000000000000UL) != 0)
                    {
                        ushort ord = (ushort)(names[i] & 0xFFFF);
                        label = "#" + ord;
                        fn = Native.GetProcAddressOrdinal(real, (IntPtr)ord);
                        // xinput1_4 has no ordinal-only exports for these; map by name.
                        if (fn == IntPtr.Zero && ord == 2) fn = Native.GetProcAddress(real, "XInputGetState");
                        if (fn == IntPtr.Zero && ord == 3) fn = Native.GetProcAddress(real, "XInputSetState");
                    }
                    else
                    {
                        label = Marshal.PtrToStringAnsi((IntPtr)(exe + (uint)names[i] + 2));
                        fn = Native.GetProcAddress(real, label);
                    }
                    if (fn == IntPtr.Zero) { Log.Warn($"XInput {label}: not found in {which}"); continue; }
                    Native.VirtualProtect((IntPtr)(&iat[i]), (UIntPtr)8, Native.PAGE_READWRITE, out uint old);
                    iat[i] = (ulong)fn;
                    Native.VirtualProtect((IntPtr)(&iat[i]), (UIntPtr)8, old, out _);
                    patched++;
                }
            }
            Log.Info($"XInput imports redirected to system {which} ({patched} slots)");
        }
    }
}
