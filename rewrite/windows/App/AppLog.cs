using System;
using System.IO;

// The app's own log (player, 30 November 2026: "the updater just hangs"): every step, so a problem can be found.
// In <Hearthstone>\Accessibility\HearthstoneAccess\app.log once the Hearthstone folder is known, before that (and if
// that folder can't be written) in the temporary folder, as "Hearthstone Maccess app.log". Past 1 MB it starts again.
namespace HearthstoneAccessApp
{
    internal static class AppLog
    {
        private static string s_path = Path.Combine(Path.GetTempPath(), "Hearthstone Maccess app.log");
        internal static string FileName => s_path;
        private static readonly object s_lock = new object();
        private static bool s_stopped;

        internal static void Stop() { lock (s_lock) s_stopped = true; }

        internal static void UseGameFolder(string gameFolder)
        {
            if (string.IsNullOrEmpty(gameFolder)) return;
            var dir = Path.Combine(gameFolder, "Accessibility", "HearthstoneAccess");
            if (Directory.Exists(dir)) s_path = Path.Combine(dir, "app.log");
        }

        internal static void Write(string text)
        {
            lock (s_lock)
            {
                if (s_stopped) return;
                try
                {
                    // Opening the removal dialog must not append to a log redirected outside this installation.
                    for (var path = s_path; !string.IsNullOrEmpty(path); path = Path.GetDirectoryName(path))
                    {
                        try { if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return; }
                        catch (FileNotFoundException) { }
                        catch (DirectoryNotFoundException) { }
                    }
                    if (File.Exists(s_path) && new FileInfo(s_path).Length > 1024 * 1024) File.Delete(s_path);
                    File.AppendAllText(s_path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{System.Diagnostics.Process.GetCurrentProcess().Id}] {text}\r\n");
                }
                catch
                {
                    // A log that can't be written mustn't stop anything
                }
            }
        }
    }
}
