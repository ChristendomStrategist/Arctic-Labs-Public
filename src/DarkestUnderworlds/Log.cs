using System;
using System.IO;
using System.Text;

namespace DarkestUnderworlds
{
    /// <summary>
    /// Line-per-write log at &lt;game&gt;\DarkestUnderworlds\DarkestUnderworlds.log (previous run
    /// kept as DarkestUnderworlds.prev.log). Every utterance is logged as SPEAK and is never
    /// de-duplicated: the order and timing of announcements is the evidence.
    /// </summary>
    internal static class Log
    {
        private static readonly object Gate = new object();
        private static StreamWriter _writer;
        private static DateTime _start;

        public static string Path { get; private set; }
        public static bool Verbose { get; set; }

        public static void Init(string modDir)
        {
            lock (Gate)
            {
                if (_writer != null) return;
                _start = DateTime.Now;
                Path = System.IO.Path.Combine(modDir, "DarkestUnderworlds.log");
                try
                {
                    string prev = System.IO.Path.Combine(modDir, "DarkestUnderworlds.prev.log");
                    if (File.Exists(Path))
                    {
                        if (File.Exists(prev)) File.Delete(prev);
                        File.Move(Path, prev);
                    }
                }
                catch { }
                try
                {
                    var fs = new FileStream(Path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
                    _writer = new StreamWriter(fs, new UTF8Encoding(false)) { AutoFlush = true };
                }
                catch
                {
                    // A read-only game folder must not stop the mod; it just runs without a log.
                }
            }
        }

        private static void Write(string level, string msg)
        {
            lock (Gate)
            {
                if (_writer == null) return;
                double t = (DateTime.Now - _start).TotalSeconds;
                _writer.WriteLine($"{t,9:0.000} {level} {msg}");
            }
        }

        public static void Info(string msg) => Write("INFO ", msg);
        public static void Warn(string msg) => Write("WARN ", msg);
        public static void Error(string msg) => Write("ERROR", msg);
        public static void Speak(string msg, bool interrupt) => Write("SPEAK", (interrupt ? "! " : "+ ") + msg);
        public static void Key(string msg) => Write("KEY  ", msg);
        public static void Screen(string msg) => Write("SCRN ", msg);

        public static void Debug(string msg)
        {
            if (Verbose) Write("DEBUG", msg);
        }

        public static void Exception(string where, Exception ex) => Write("ERROR", where + ": " + ex);
    }
}
