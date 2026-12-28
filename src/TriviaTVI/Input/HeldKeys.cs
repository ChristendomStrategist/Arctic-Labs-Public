using System;
using System.Diagnostics;
using System.IO;

namespace TriviaTVI.Input
{
    /// <summary>
    /// Tells the helper program TriviaTVIKeys.exe (source in src\HeldKeys) when the game is in
    /// front, and whether a map or a number line is up. The helper then keeps the repeats of a held
    /// key from the screen reader, which would stop talking at every one: this game is answered,
    /// confirmed and skipped by holding keys. Without the helper everything else works.
    /// </summary>
    internal static class HeldKeys
    {
        private const string Exe = "TriviaTVIKeys.exe";
        private static Process _helper;
        private static string _wanted = "off";
        private static bool _failed;

        /// <param name="arrows">The arrows are held too (map, number line); in the menus their repeats move on.</param>
        public static void Want(bool arrows)
        {
            if (_failed) return;
            string want = !GameInFront() || !Settings.GetBool("SpeechWhileHolding", true) ? "off" : arrows ? "arrows" : "keys";
            if (want == _wanted) return;
            _wanted = want;
            try
            {
                if (_helper == null)
                {
                    if (want == "off") return;
                    Start();
                }
                _helper.StandardInput.WriteLine(want);
                _helper.StandardInput.Flush();
            }
            catch (Exception ex)
            {
                // Missing, blocked by an antivirus or closed by someone: once in the log, and go on.
                _failed = true;
                _helper = null;
                Log.Warn($"held keys: {Exe} cannot be used ({ex.Message}); holding a key will silence the screen reader");
            }
        }

        private static void Start()
        {
            string path = Path.Combine(Entry.ModDir, Exe);
            var info = new ProcessStartInfo(path, Native.GetCurrentProcessId().ToString())
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true,
                WorkingDirectory = Entry.ModDir,
            };
            _helper = Process.Start(info);
            _helper.OutputDataReceived += (s, e) => { if (e.Data != null) Log.Info("held keys: " + e.Data); };
            _helper.BeginOutputReadLine();
        }

        private static bool GameInFront() => Native.GetForegroundWindow() == UE.GameThread.Hwnd;
    }
}
