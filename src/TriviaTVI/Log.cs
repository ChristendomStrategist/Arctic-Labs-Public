using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace TriviaTVI
{
    /// <summary>
    /// Line-per-write log at &lt;mod dir&gt;\TriviaTVI.log (previous run kept as
    /// TriviaTVI.prev.log). Every utterance is logged as SPEAK and is never
    /// de-duplicated: the order and timing of announcements is the evidence.
    /// Warnings go through <see cref="WarnOnce"/> when they can repeat every tick.
    /// </summary>
    internal static class Log
    {
        private static readonly object Gate = new object();
        private static readonly HashSet<string> Once = new HashSet<string>();
        private static StreamWriter _writer;
        private static DateTime _start;

        public static string Path { get; private set; }

        public static void Init(string dir)
        {
            lock (Gate)
            {
                if (_writer != null) return;
                _start = DateTime.Now;
                Directory.CreateDirectory(dir);
                Path = System.IO.Path.Combine(dir, "TriviaTVI.log");
                try
                {
                    string prev = System.IO.Path.Combine(dir, "TriviaTVI.prev.log");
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
        }

        private static void Write(string level, string msg)
        {
            lock (Gate)
            {
                if (_writer == null) return;
                double t = (DateTime.Now - _start).TotalSeconds;
                _writer.WriteLine($"{t,9:0.000} [{Thread.CurrentThread.ManagedThreadId,2}] {level} {msg}");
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
            if (Settings.Verbose) Write("DEBUG", msg);
        }

        /// <summary>A warning that would otherwise repeat every tick: logged once per key.</summary>
        public static void WarnOnce(string key, string msg)
        {
            lock (Gate)
            {
                if (!Once.Add(key)) return;
            }
            Write("WARN ", msg);
        }

        public static void Exception(string where, Exception ex) => Write("ERROR", where + ": " + ex);
    }
}
