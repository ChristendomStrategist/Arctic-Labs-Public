using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace HearthstoneMaccessHelper
{
    // Runs "hsa-windows.ps1 watch" with no window, and again if it stops by accident. Windows starts this at sign-in (the
    // Run key); started from there, PowerShell itself would show a window for a moment, and a screen reader would say it.
    internal static class Program
    {
        private static int Main()
        {
            // <the player's copy>\kit\Hearthstone Maccess Helper.exe
            var kit = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            var copy = Path.GetDirectoryName(kit);
            var script = Path.Combine(kit, "hsa-windows.ps1");
            using (var one = new Mutex(false, @"Local\Hearthstone Maccess Helper " + kit.ToLowerInvariant().Replace('\\', '/')))
            {
                try
                {
                    if (!one.WaitOne(0)) return 0; // this one runs already
                }
                catch (AbandonedMutexException) { } // the one before was stopped: this one goes on
                while (File.Exists(script))
                {
                    if (Watch(copy, script)) return 0;
                    Thread.Sleep(60000);
                }
                return 0;
            }
        }

        // True when the script ended because its work is done: the mod was removed, or another installer looks after it
        private static bool Watch(string copy, string script)
        {
            try
            {
                var folder = File.ReadAllText(Path.Combine(copy, "game-folder.txt")).Trim();
                // Hearthstone isn't there now (uninstalled, or its drive isn't connected)
                if (!File.Exists(Path.Combine(folder, @"Hearthstone_Data\Managed\Assembly-CSharp.dll"))) return false;
                var start = new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
                    Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{script}\" watch -GameDir \"{folder}\"",
                    WorkingDirectory = copy,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                // Glacier's own words for the installer it started, which started this
                foreach (DictionaryEntry word in Environment.GetEnvironmentVariables())
                {
                    if (((string)word.Key).StartsWith("GLACIER", StringComparison.OrdinalIgnoreCase)) start.EnvironmentVariables.Remove((string)word.Key);
                }
                using (var me = Process.GetCurrentProcess()) start.EnvironmentVariables["HSA_HELPER_PROCESS"] = me.Id.ToString();
                using (var shell = Process.Start(start))
                {
                    shell.WaitForExit();
                    return shell.ExitCode == 0;
                }
            }
            catch (Exception)
            {
                return false; // tried again in a minute
            }
        }
    }
}
