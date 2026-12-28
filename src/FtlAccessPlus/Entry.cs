using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;

namespace FtlAccessPlus
{
    /// <summary>
    /// Called once by FtlAccessPlus.Boot.dll on the WINMM.dll proxy's own thread,
    /// right as FTL starts. Returns at once; a background thread waits for
    /// FtlAccess.dll, checks it is exactly FtlAccess 1.2.0, and installs the
    /// hooks. With any other FtlAccess build it changes nothing.
    /// </summary>
    public static class Entry
    {
        public const string Version = "1.0.1";

        private static int _started;

        public static string Dir { get; private set; }
        public static string GameDir { get; private set; }

        public static void Start(string bootPath)
        {
            if (Interlocked.Exchange(ref _started, 1) != 0) return;
            try
            {
                Dir = Path.GetDirectoryName(bootPath);
                GameDir = Path.GetDirectoryName(Dir);
                Log.Init(Dir);
                Log.Info("FtlAccess Plus " + Version + " starting (CLR " + Environment.Version + ", " + Assembly.GetExecutingAssembly().Location + ")");
                Dev.Init(Dir);
                new Thread(Run) { IsBackground = true, Name = "FtlAccess Plus start" }.Start();
            }
            catch (Exception ex)
            {
                Log.Error("Entry.Start", ex);
            }
        }

        private static void Run()
        {
            try
            {
                IntPtr module = IntPtr.Zero;
                for (int i = 0; i < 6000 && module == IntPtr.Zero; i++)   // up to 5 minutes
                {
                    module = Native.GetModuleHandleW("FtlAccess.dll");
                    if (module == IntPtr.Zero) Thread.Sleep(50);
                }
                if (module == IntPtr.Zero)
                {
                    Log.Warn("FtlAccess.dll never loaded; nothing to do.");
                    return;
                }
                string path = Native.ModulePath(module);
                string hash = Sha256(path);
                Log.Info("FtlAccess.dll at " + Mem.Hex(module) + " (" + path + "), sha256 " + hash);
                if (!string.Equals(hash, Targets.FtlAccessSha256, StringComparison.OrdinalIgnoreCase))
                {
                    Log.Warn("This is not FtlAccess 1.2.0 as FtlAccess Plus knows it; leaving it alone.");
                    return;
                }
                Mem.Base = module;
                Ftl.Bind();

                if (!Try("speech", Speech.Install))
                {
                    Log.Warn("Without the speech hook, letter navigation and weapon hotkeys stay off.");
                    return;
                }
                Try("letter navigation", LetterNav.Install);
                Try("weapon hotkeys", WeaponHotkeys.Install);
                Try("upgrade descriptions", UpgradeDetails.Install);
                Try("test mode", () => Dev.Install(GameDir));
                Log.Info("ready");
            }
            catch (Exception ex)
            {
                Log.Error("start", ex);
            }
        }

        private static bool Try(string what, Action a)
        {
            try { a(); return true; }
            catch (Exception ex) { Log.Error(what, ex); return false; }
        }

        private static string Sha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
        }
    }
}
