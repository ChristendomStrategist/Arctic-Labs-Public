using System;
using System.IO;
using System.Text;

namespace FtlAccessPlus
{
    /// <summary>FtlAccessPlus.log beside the add-on. Rewritten at every start.</summary>
    internal static class Log
    {
        private static readonly object Gate = new object();
        private static string _path;

        public static void Init(string dir)
        {
            _path = Path.Combine(dir, "FtlAccessPlus.log");
            try { File.WriteAllText(_path, "", Encoding.UTF8); } catch { }
        }

        public static void Info(string message) => Write("INFO", message);
        public static void Warn(string message) => Write("WARN", message);
        public static void Error(string where, Exception ex) => Write("ERROR", where + ": " + ex);

        public static void Write(string level, string message)
        {
            if (_path == null) return;
            string line = DateTime.Now.ToString("HH:mm:ss.fff") + " " + level + " " + message + Environment.NewLine;
            lock (Gate)
            {
                try { File.AppendAllText(_path, line, Encoding.UTF8); } catch { }
            }
        }
    }
}
