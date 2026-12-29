using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TypeToContinueAccess
{
    /// <summary>
    /// Plain-text log next to the game exe (TypeToContinueAccess.log; the previous
    /// run is kept as TypeToContinueAccess.prev.log). Every utterance is a SPEAK
    /// line, so behaviour can be checked by reading the log in order.
    /// </summary>
    internal static class Log
    {
        private static StreamWriter writer;
        private static readonly object gate = new object();
        public static string GameRoot;

        public static void Init()
        {
            try
            {
                GameRoot = Paths();
                string path = Path.Combine(GameRoot, "TypeToContinueAccess.log");
                string prev = Path.Combine(GameRoot, "TypeToContinueAccess.prev.log");
                if (File.Exists(path))
                {
                    if (File.Exists(prev)) File.Delete(prev);
                    File.Move(path, prev);
                }
                var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                writer = new StreamWriter(fs, new UTF8Encoding(false));
                writer.AutoFlush = true;
            }
            catch (Exception e)
            {
                try { Plugin.Instance.Log.LogError("log init failed: " + e); } catch { }
            }
        }

        /// <summary>The folder holding the game exe (BepInEx's Paths.GameRootPath).</summary>
        private static string Paths()
        {
            try { return BepInEx.Paths.GameRootPath; }
            catch { return AppDomain.CurrentDomain.BaseDirectory; }
        }

        public static void Write(string tag, string text)
        {
            lock (gate)
            {
                try
                {
                    if (writer != null)
                        writer.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff") + " " + tag + " " + text);
                }
                catch { }
            }
        }

        public static void Info(string text) { Write("INFO", text); }

        private static readonly Dictionary<string, int> repeats = new Dictionary<string, int>();

        /// <summary>
        /// A failing per-frame check would otherwise log every frame. The same
        /// error is written the first time, then at 10, 100, 1000... repeats.
        /// </summary>
        public static void Error(string text)
        {
            int n;
            lock (gate)
            {
                repeats.TryGetValue(text, out n);
                repeats[text] = ++n;
            }
            if (n == 1)
            {
                Write("ERR ", text);
                try { Plugin.Instance.Log.LogError(text); } catch { }
            }
            else if (n == 10 || n == 100 || n == 1000 || n == 10000 || n % 100000 == 0)
            {
                int nl = text.IndexOf('\n');
                Write("ERR ", "(repeated " + n + " times) " + (nl > 0 ? text.Substring(0, nl) : text));
            }
        }

        public static void Error(string where, Exception e) { Error(where + ": " + e); }
    }
}
