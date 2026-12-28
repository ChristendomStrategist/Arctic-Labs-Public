using System;
using System.IO;
using System.Text;
using System.Threading;

namespace VoiceOfTheFrontiers
{
    /// <summary>
    /// Line-per-write log at &lt;exe folder&gt;\VoiceOfTheFrontiers.log (previous run
    /// kept as VoiceOfTheFrontiers.prev.log). Every utterance is logged as SPEAK and
    /// is never de-duplicated: the order and timing of announcements is the
    /// evidence for how a screen reader experiences the game.
    /// </summary>
    internal static class Log
    {
        private static readonly object Gate = new object();
        private static StreamWriter _writer;
        private static DateTime _start;
        private static DateTime _lastError = DateTime.MinValue;

        public static string Path { get; private set; }

        // A long session is capped: past this size the log starts over (the full one kept as .prev).
        private const long MaxBytes = 32L * 1024 * 1024;

        /// <summary>
        /// Open the log next to the exe; if that folder cannot be written (unzipped
        /// under Program Files), in the per-user data folder instead. Never throws:
        /// the companion must run even with no log at all.
        /// </summary>
        public static void Init(string dir)
        {
            lock (Gate)
            {
                if (_writer != null) return;
                _start = DateTime.Now;
                foreach (string d in new[] { dir, DataDir })
                {
                    try
                    {
                        Directory.CreateDirectory(d);
                        Open(d);
                        return;
                    }
                    catch { _writer = null; }
                }
            }
        }

        /// <summary>The per-user folder for the log fallback, learned names and settings.</summary>
        public static string DataDir =>
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VoiceOfTheFrontiers");

        private static void Open(string dir)
        {
            Path = System.IO.Path.Combine(dir, "VoiceOfTheFrontiers.log");
            try
            {
                string prev = System.IO.Path.Combine(dir, "VoiceOfTheFrontiers.prev.log");
                if (File.Exists(Path))
                {
                    if (File.Exists(prev)) File.Delete(prev);
                    File.Move(Path, prev);
                }
            }
            catch { }
            var fs = new FileStream(Path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
            _writer = new StreamWriter(fs, new UTF8Encoding(false)) { AutoFlush = true };
        }

        private static void Write(string level, string msg)
        {
            lock (Gate)
            {
                if (_writer == null) return;
                try
                {
                    if (_writer.BaseStream.Length > MaxBytes)
                    {
                        _writer.Dispose();
                        _writer = null;
                        Open(System.IO.Path.GetDirectoryName(Path));
                    }
                    double t = (DateTime.Now - _start).TotalSeconds;
                    _writer.WriteLine($"{t,9:0.000} [{Thread.CurrentThread.ManagedThreadId,2}] {level} {msg}");
                }
                catch (Exception ex)
                {
                    // Never let logging stop the companion, but never fail silently either.
                    if ((DateTime.Now - _lastError).TotalSeconds >= 60)
                    {
                        _lastError = DateTime.Now;
                        try { File.AppendAllText(Path + ".err", DateTime.Now.ToString("HH:mm:ss") + " " + ex + Environment.NewLine); } catch { }
                    }
                }
            }
        }

        public static void Info(string msg) => Write("INFO ", msg);
        public static void Warn(string msg) => Write("WARN ", msg);
        public static void Error(string msg) => Write("ERROR", msg);
        public static void Speak(string msg, bool interrupt) => Write("SPEAK", (interrupt ? "! " : "+ ") + msg);
        public static void Key(string msg) => Write("KEY  ", msg);

        public static void Debug(string msg)
        {
            if (Settings.Verbose) Write("DEBUG", msg);
        }

        public static void Exception(string where, Exception ex) => Write("ERROR", where + ": " + ex);
    }

    internal static class Settings
    {
        /// <summary>Write DEBUG lines to the log. Toggled with F12.</summary>
        public static bool Verbose = true;

        /// <summary>Speak a control's tooltip description after its name when it is focused.</summary>
        public static bool Descriptions = true;

        /// <summary>Busy screens are grouped into a tree (F6 switches to one flat list and back).</summary>
        public static bool TreeView = true;

        private static string FilePath =>
            System.IO.Path.Combine(Log.DataDir, "settings.txt");

        /// <summary>Read the player's saved choices (one "name=value" per line); missing or bad lines keep the defaults.</summary>
        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string name = line.Substring(0, eq).Trim(), value = line.Substring(eq + 1).Trim();
                    if (name == "TreeView") TreeView = value != "0";
                }
                Log.Info("settings loaded: tree view " + (TreeView ? "on" : "off"));
            }
            catch (Exception ex) { Log.Warn("settings not read: " + ex.Message); }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, "TreeView=" + (TreeView ? "1" : "0") + Environment.NewLine);
            }
            catch (Exception ex) { Log.Warn("settings not saved: " + ex.Message); }
        }
    }
}
