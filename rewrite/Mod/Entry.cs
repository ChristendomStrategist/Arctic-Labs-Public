using System;
using System.Reflection;
using System.Runtime.InteropServices;
using HearthstoneAccess.Platform;
using UnityEngine;

namespace HearthstoneAccess
{
    // Called once by the bootstrap the patcher adds to the game (end of HearthstoneApplication.Awake).
    // Must never throw into the game: everything is caught and logged.
    public static class Entry
    {
        // The mod's name, for its log and the bug report (what's spoken has it in its own messages). Up to Rewrite 0.4.1
        // it was Hearthstone Access for Mac.
        public const string Name = "Hearthstone Maccess";

        // Hearthstone's version, followed by the mod's update number.
        // build.sh reads it from this line for the packages and the apps.
        public const string Version = "37.2";

        private static bool s_started;

        public static void Start()
        {
            if (s_started)
            {
                return;
            }
            s_started = true;
            try
            {
                ModLog.Open();
                ModLog.Important($"{Name} {Version} starting. Game {GameVersionSafe()}, {ProcessDescription()}, runtime {MonoVersion()}, folder {Paths.GameRoot}");
                // The log's lines have only the time, so the day is written once per session
                ModLog.Info("session date: " + DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
                // Whether the last update finished putting its game file into Hearthstone (said after the greeting)
                GameCheck.StartInstallCheck();
                Platform.Strings.Load();
                var go = new GameObject("HearthstoneAccess");
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.AddComponent<AccessBehaviour>();
                ModLog.Info("Driver object created");
            }
            catch (Exception e)
            {
                ModLog.Error("Start failed: " + e);
            }
        }

        private static string GameVersionSafe()
        {
            try
            {
                return Application.version;
            }
            catch (Exception)
            {
                return "unknown";
            }
        }

        internal static string MonoVersion()
        {
            try
            {
                var type = Type.GetType("Mono.Runtime");
                var method = type?.GetMethod("GetDisplayName", BindingFlags.NonPublic | BindingFlags.Static);
                return method?.Invoke(null, null) as string ?? Environment.Version.ToString();
            }
            catch (Exception)
            {
                return Environment.Version.ToString();
            }
        }

        [DllImport("/usr/lib/libSystem.B.dylib")]
        private static extern int sysctlbyname(string name, out int value, ref IntPtr size, IntPtr newValue, IntPtr newSize);

        private static int Sysctl(string name)
        {
            try
            {
                var size = (IntPtr)4;
                return sysctlbyname(name, out int value, ref size, IntPtr.Zero, IntPtr.Zero) == 0 ? value : -1;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        // "arm64 native", "x86_64 under Rosetta" or "x86_64 native"
        internal static string ProcessDescription()
        {
            if (OS.IsWindows)
            {
                return "Windows (" + (IntPtr.Size == 8 ? "64-bit" : "32-bit") + ")";
            }
            int translated = Sysctl("sysctl.proc_translated");
            int arm = Sysctl("hw.optional.arm64");
            string bits = IntPtr.Size == 8 ? "64-bit" : "32-bit";
            if (translated == 1)
            {
                return "x86_64 under Rosetta (" + bits + ")";
            }
            if (arm == 1)
            {
                return "arm64 native (" + bits + ")";
            }
            return "x86_64 native (" + bits + ")";
        }
    }
}
