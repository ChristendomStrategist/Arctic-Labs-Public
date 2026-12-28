using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace TriviaTVI
{
    /// <summary>
    /// TriviaTVI.ini in the mod folder. Only written when the player changes
    /// something, so a missing file means defaults.
    /// </summary>
    internal static class Settings
    {
        private static string _path;
        private static readonly Dictionary<string, string> Values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static bool Verbose = true;

        public static void Load(string modDir)
        {
            _path = Path.Combine(modDir, "TriviaTVI.ini");
            try
            {
                if (!File.Exists(_path)) return;
                foreach (var raw in File.ReadAllLines(_path))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line[0] == ';' || line[0] == '#' || line[0] == '[') continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    Values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
                Verbose = GetBool("Verbose", Verbose);
            }
            catch (Exception ex) { Log.Exception("Settings.Load", ex); }
        }

        public static bool GetBool(string key, bool def)
        {
            if (!Values.TryGetValue(key, out var v)) return def;
            return v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase) || v.Equals("yes", StringComparison.OrdinalIgnoreCase);
        }

        public static float GetFloat(string key, float def)
        {
            if (!Values.TryGetValue(key, out var v)) return def;
            return float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : def;
        }

        public static void Set(string key, string value)
        {
            Values[key] = value;
            try
            {
                var lines = new List<string> { "[TriviaTVI]" };
                foreach (var kv in Values) lines.Add(kv.Key + "=" + kv.Value);
                File.WriteAllLines(_path, lines);
            }
            catch (Exception ex) { Log.Exception("Settings.Set", ex); }
        }
    }
}
