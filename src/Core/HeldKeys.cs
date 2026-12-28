using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace DarkestSkies
{
    /// <summary>
    /// Tells the helper program DarkestSkiesKeys.exe (source in helper\) when the locomotive is
    /// flying with the game in front. While it is, the helper keeps the repeats of a held key from
    /// the screen reader, which would stop talking at every one. It is a program of its own because
    /// a keyboard hook inside the game takes every key away from the screen reader: the game reads
    /// raw input, and Windows then calls no hook at all. Without the helper everything else works.
    /// </summary>
    internal static class HeldKeys
    {
        [DllImport("user32")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("kernel32")] private static extern uint GetCurrentProcessId();

        private const string Exe = "DarkestSkiesKeys.exe";
        private static Process helper;
        private static bool wanted, failed;
        private static string last = "not started";

        public static string State { get { return "wanted=" + wanted + " front=" + GameInFront() + " helper=" + last; } }

        /// <summary>
        /// Called every frame. Windows is asked whether the game is in front: Unity believes so
        /// from the start, even when it is not. The helper sets its hook anew at every "on", which
        /// puts it ahead of a screen reader that was started or restarted in between.
        /// </summary>
        public static void Want(bool flying)
        {
            bool on = flying && !failed && Settings.SpeechWhileHolding.Value && GameInFront();
            if (on == wanted) return;
            wanted = on;
            try
            {
                if (helper == null && on) Start();
                if (helper == null) return;
                helper.StandardInput.WriteLine(on ? "on" : "off");
                helper.StandardInput.Flush();
            }
            catch (Exception e)
            {
                // Missing, blocked by an antivirus or closed by someone: say so once in the log and go on.
                failed = true; wanted = false; helper = null; last = "failed";
                Log.Error("held keys: the helper " + Exe + " cannot be used; holding a key will silence the screen reader", e);
            }
        }

        private static void Start()
        {
            string path = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), Exe);
            var info = new ProcessStartInfo(path, GetCurrentProcessId().ToString())
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true,
                WorkingDirectory = Path.GetDirectoryName(path),
            };
            helper = Process.Start(info);
            helper.OutputDataReceived += (s, e) => { if (e.Data != null) { last = e.Data; Log.Info("held keys: " + e.Data); } };
            helper.BeginOutputReadLine();
        }

        private static bool GameInFront()
        {
            uint pid;
            GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            return pid == GetCurrentProcessId();
        }
    }
}
