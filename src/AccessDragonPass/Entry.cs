using System;
using System.IO;
using System.Reflection;
using System.Threading;

namespace AccessDragonPass
{
    /// <summary>Called once by AccessDragonPassBoot.dll from the Marmalade loader's extension scan.</summary>
    public static class Entry
    {
        public const string Version = "0.2.0";

        private const string OldBootDll = "KoDPAccessBoot.dll";   // the boot DLL's name before the rename

        private static int _started;

        public static string ModDir { get; private set; }
        public static string GameDir { get; private set; }

        public static void Start()
        {
            if (Interlocked.Exchange(ref _started, 1) != 0) return;

            ModDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            GameDir = Path.GetDirectoryName(ModDir);
            Log.Init(GameDir);
            Log.Info($"=== Access Dragon Pass {Version} loading ===");
            Log.Info($"CLR {Environment.Version}, pid {Native.GetCurrentProcessId()}, loader thread {Native.GetCurrentThreadId()}, fiber={Native.IsThreadAFiber()}");

            // The loader FreeLibrary()s extensions without a RegisterExt export
            // right after _IwMain returns. Pin the boot DLL so it stays mapped.
            if (!Native.GetModuleHandleExW(Native.GET_MODULE_HANDLE_EX_FLAG_PIN, "AccessDragonPassBoot.dll", out IntPtr boot))
                Log.Warn("Could not pin AccessDragonPassBoot.dll");

            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Error("Unhandled: " + e.ExceptionObject);

            Speech.Init(ModDir);

            // Before 0.2.0 the mod was called KoDP Access. The loader loads every DLL in
            // extensions, so an old copy left there would run too and hook the game twice.
            if (File.Exists(Path.Combine(GameDir, "extensions", OldBootDll)))
            {
                Log.Warn($"Old copy found: extensions\\{OldBootDll}. Not starting.");
                Speech.Say(Loc.Get("old_copy_found"));
                return;
            }

            Speech.Say(Loc.Get("loaded", Version));

            // Nothing else runs on this (the loader's) thread: it is a Marmalade
            // fiber, and managed code must stay off fiber stacks.
            var t = new Thread(ModThread.Run) { IsBackground = true, Name = "AccessDragonPass" };
            t.Start();
        }
    }
}
