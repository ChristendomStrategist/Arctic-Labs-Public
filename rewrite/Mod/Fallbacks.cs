using System.Collections.Generic;
using System.Linq;

namespace HearthstoneAccess
{
    // One log line each time something stands in for a part of the mod ("fallback: <what>: <where> (<why>)"), and how
    // many times each did when the game quits: the general popup reader (Screens/DialogScreen) for a popup nobody has
    // written a reader for, the simple match and play screens when hooks are missing, and a
    // card drop left to the pointer because a drop hook is missing. Players' logs say from it what's worth writing
    // next.
    internal static class Fallbacks
    {
        private static readonly Dictionary<string, int> s_counts = new Dictionary<string, int>();
        private static readonly object s_lock = new object();

        internal static void Used(string reader, string what, string why = null)
        {
            var key = reader + ": " + what;
            lock (s_lock)
            {
                s_counts.TryGetValue(key, out var n);
                s_counts[key] = n + 1;
            }
            ModLog.Info("fallback: " + key + (string.IsNullOrEmpty(why) ? "" : " (" + why + ")"));
        }

        internal static void LogSummary()
        {
            string text;
            lock (s_lock)
            {
                text = s_counts.Count == 0 ? "none"
                    : string.Join("; ", s_counts.OrderByDescending(p => p.Value)
                        .Select(p => p.Key + ", " + (p.Value == 1 ? "once" : p.Value + " times")).ToArray());
            }
            ModLog.Info("fallbacks this session: " + text);
        }
    }
}
