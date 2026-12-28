using System;
using System.Collections.Generic;
using System.IO;

namespace DarkestUnderworlds
{
    /// <summary>
    /// Player options, kept in DarkestUnderworlds.ini in the mod folder as key=value lines.
    /// Changed from inside the game with the mod's option keys; the file is rewritten on change.
    /// </summary>
    internal static class Settings
    {
        /// <summary>Read new story text aloud as it appears.</summary>
        public static bool AutoRead = true;

        /// <summary>Speak tutorial tips when they pop up.</summary>
        public static bool ReadTips = true;

        /// <summary>Extra lines in the log for troubleshooting (F12 toggles).</summary>
        public static bool Verbose;

        private static string FilePath => Path.Combine(Entry.ModDir ?? ".", "DarkestUnderworlds.ini");

        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0 || line.TrimStart().StartsWith(";")) continue;
                    values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
                AutoRead = GetBool(values, "AutoRead", AutoRead);
                ReadTips = GetBool(values, "ReadTips", ReadTips);
                Verbose = GetBool(values, "Verbose", Verbose);
                Log.Verbose = Verbose;
            }
            catch (Exception ex)
            {
                Log.Exception("Settings.Load", ex);
            }
        }

        public static void Save()
        {
            try
            {
                File.WriteAllLines(FilePath, new[]
                {
                    "; Darkest Underworlds options (true or false)",
                    "AutoRead=" + AutoRead,
                    "ReadTips=" + ReadTips,
                    "Verbose=" + Verbose,
                });
            }
            catch (Exception ex)
            {
                Log.Exception("Settings.Save", ex);
            }
        }

        private static bool GetBool(Dictionary<string, string> values, string key, bool fallback) =>
            values.TryGetValue(key, out string v) && bool.TryParse(v, out bool b) ? b : fallback;
    }
}
