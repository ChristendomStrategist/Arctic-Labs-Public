using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace AccessDragonPass.Ui
{
    /// <summary>
    /// Element names. The release build keeps only IwHashString(name), so the
    /// names are recovered by hashing every <c>name "..."</c> in the game's own
    /// .ui files at startup. Used for logs and dumps; code compares hashes.
    /// </summary>
    internal static class UiNames
    {
        private static readonly Dictionary<uint, string> Names = new Dictionary<uint, string>();

        public static void Load(string gameDir)
        {
            var rx = new Regex("name\\s+\"([^\"]+)\"");
            int files = 0;
            foreach (string dir in new[] { "KoDp\\uiFiles", "KoDp\\uiFiles1024", "KoDp\\uiFiles480", "iwui_style" })
            {
                string full = Path.Combine(gameDir, dir);
                if (!Directory.Exists(full)) continue;
                foreach (string f in Directory.GetFiles(full, "*.ui"))
                {
                    files++;
                    foreach (Match m in rx.Matches(File.ReadAllText(f)))
                        Names[IwUi.Hash(m.Groups[1].Value)] = m.Groups[1].Value;
                }
            }
            Log.Info($"UiNames: {Names.Count} element names from {files} .ui files");
        }

        public static string Get(uint hash) =>
            hash == 0 ? "" : Names.TryGetValue(hash, out string n) ? n : "#" + hash.ToString("x8");
    }
}
