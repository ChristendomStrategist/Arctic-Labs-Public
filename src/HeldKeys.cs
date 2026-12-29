using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;

namespace TypeToContinueAccess
{
    /// <summary>
    /// Runs the helper program TypeToContinueAccessKeys.exe (source in helper\) while the game is
    /// played in front. It keeps the repeats of a held key from the screen reader, which would stop
    /// talking at every one. It is a program of its own because a keyboard hook inside the game
    /// takes every key away from the screen reader: the game reads raw input, and Windows then
    /// calls no hook at all. An antivirus may take it for a keylogger and remove it (AVG did, on
    /// 2026-12-21); the log then says so, and Held says missed lines again.
    /// </summary>
    internal static class HeldKeys
    {
        [DllImport("user32")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowW(string cls, string title);
        [DllImport("kernel32")] private static extern uint GetCurrentProcessId();

        private const string Exe = "TypeToContinueAccessKeys.exe";
        /// <summary>Changed only by the dev channel, to test with a stand-in.</summary>
        public static string ExePath = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), Exe);
        private static Process helper;
        private static bool wanted, failed;
        private static volatile string last = "not started";
        private static float nextCheck, renewAt;
        private static IntPtr nvda;

        /// <summary>Dev mode only: act as if the game were in front.</summary>
        public static bool PretendFront;

        /// <summary>The helper is keeping repeats away at this moment.</summary>
        public static bool Working { get { return wanted && !failed && last == "on"; } }

        /// <summary>
        /// Called every frame. Windows is asked whether the game is in front: Unity believes so
        /// from the start, even when it is not. The helper sets its hook anew at every "on", which
        /// puts it ahead of a screen reader that was started or restarted in between.
        /// </summary>
        public static void Tick(bool playing)
        {
            if (failed) return;
            try
            {
                float now = Time.realtimeSinceStartup;
                if (helper != null && now >= nextCheck)
                {
                    nextCheck = now + 1f;
                    if (helper.HasExited) { Lost("was closed while the game was running, exit code " + helper.ExitCode + (File.Exists(ExePath) ? "; its file is still there" : "; its file was deleted too")); return; }
                    if (!File.Exists(ExePath)) { Lost("was deleted while the game was running"); return; }
                    // NVDA restarted: its hook is now the newest. Once it is up, ours goes in front again.
                    IntPtr w = FindWindowW("wxWindowClassNR", "NVDA");
                    if (w != nvda) { nvda = w; if (w != IntPtr.Zero) renewAt = now + 10f; }
                    if (renewAt > 0f && now >= renewAt && wanted && !Held.Down()) { renewAt = 0f; Tell("on"); }
                }
                bool on = playing && GameInFront();
                if (on == wanted) return;
                if (helper == null) { if (!on) return; if (!Start()) return; }
                wanted = on;
                Tell(on ? "on" : "off");
            }
            catch (Exception e) { Lost("cannot be used: " + e.Message); }
        }

        private static void Tell(string s) { helper.StandardInput.WriteLine(s); helper.StandardInput.Flush(); }

        /// <summary>Said once in the log, in words a tester can pass on.</summary>
        private static void Lost(string what)
        {
            failed = true; wanted = false; helper = null; last = "failed";
            Log.Error("KEY HELPER LOST: " + Exe + " " + what + ". If you did not do this yourself, it was probably your antivirus. The game goes on without it.");
        }

        private static bool Start()
        {
            if (!File.Exists(ExePath)) { Lost("is missing from the mod's folder at the start"); return false; }
            var info = new ProcessStartInfo(ExePath, GetCurrentProcessId().ToString())
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true,
                WorkingDirectory = Path.GetDirectoryName(ExePath),
            };
            helper = Process.Start(info);
            nvda = FindWindowW("wxWindowClassNR", "NVDA");
            Log.Info("key helper started, process " + helper.Id);
            helper.OutputDataReceived += (s, e) => { if (e.Data != null) { last = e.Data; Log.Info("key helper: " + e.Data); } };
            helper.BeginOutputReadLine();
            return true;
        }

        private static bool GameInFront()
        {
            if (PretendFront) return true;
            uint pid;
            GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            return pid == GetCurrentProcessId();
        }
    }
}
