using System;
using System.Collections.Generic;
using MelonLoader;

namespace VI_Millionaire
{
    /// <summary>
    /// Logging that survives being called from an Update loop.
    /// </summary>
    /// <remarks>
    /// The original mod logged an error from inside per-frame reflection, so a single renamed
    /// game field produced sixty identical lines a second and buried everything else. Every
    /// warning and error here is de-duplicated by message: the first occurrence is logged in
    /// full, later ones are counted and reported once at shutdown.
    /// </remarks>
    public static class Log
    {
        /// <summary>
        /// Empty on purpose: MelonLoader already stamps every line with the melon's name, so a
        /// prefix here produces "[VI Millionaire] [VI Millionaire] ..." in the log.
        /// </summary>
        private const string Prefix = "";

        private static readonly Dictionary<string, int> suppressed = new Dictionary<string, int>();

        /// <summary>Set from preferences; when false only warnings and errors are written.</summary>
        public static bool Verbose { get; set; }

        public static void Info(string message)
        {
            try { MelonLogger.Msg(Prefix + message); } catch { }
        }

        /// <summary>
        /// Records an utterance, verbatim and in order, when verbose logging is on.
        /// </summary>
        /// <remarks>
        /// Deliberately outside the de-duplication that everything else here goes through, and
        /// that exemption is the whole reason this exists rather than being another
        /// <see cref="Debug"/> call. Announcements repeat constantly and legitimately — a player
        /// moving up and down a list of four answers says "B. Moat" a dozen times — and collapsing
        /// them leaves the log with one line per distinct sentence and a tally at the bottom.
        ///
        /// What that throws away is the order, which is the only thing most of these bugs live in.
        /// A log that has lost it cannot show that the first country was announced before the one
        /// the player had moved to, or that two announcements arrived a tenth of a second apart
        /// because two cursors were moving. Both of those were real, and both were invisible until
        /// the collapsing stopped.
        /// </remarks>
        public static void Speech(string message)
        {
            if (!Verbose) return;
            try { MelonLogger.Msg(Prefix + "SPEAK: " + message); } catch { }
        }

        /// <summary>Chatter that is only useful when diagnosing a problem.</summary>
        public static void Debug(string message)
        {
            if (!Verbose) return;
            // Deduplicated like warnings: a miss inside a per-frame patch produced thousands of
            // identical lines and buried the announcements the log exists to show.
            if (!ShouldLog("dbg:" + message)) return;
            try { MelonLogger.Msg(Prefix + message); } catch { }
        }

        public static void Warn(string message)
        {
            if (!ShouldLog(message)) return;
            try { MelonLogger.Warning(Prefix + message); } catch { }
        }

        public static void Error(string message)
        {
            if (!ShouldLog(message)) return;
            try { MelonLogger.Error(Prefix + message); } catch { }
        }

        /// <summary>
        /// Reports a caught exception once per call site. <paramref name="where"/> is the key,
        /// so pass something stable like the method name rather than interpolated state.
        /// </summary>
        public static void Exception(string where, Exception ex)
        {
            if (ex == null) return;
            if (!ShouldLog("ex:" + where)) return;
            try { MelonLogger.Error($"{Prefix}{where}: {ex.GetType().Name}: {ex.Message}"); } catch { }
        }

        /// <summary>Writes the tally of everything that was silenced. Called once, at shutdown.</summary>
        public static void FlushSuppressed()
        {
            foreach (KeyValuePair<string, int> entry in suppressed)
            {
                if (entry.Value <= 1) continue;
                try { MelonLogger.Msg($"{Prefix}(repeated {entry.Value - 1} more times) {entry.Key}"); } catch { }
            }
            suppressed.Clear();
        }

        private static bool ShouldLog(string message)
        {
            if (message == null) return false;
            int count;
            if (suppressed.TryGetValue(message, out count))
            {
                suppressed[message] = count + 1;
                return false;
            }
            suppressed[message] = 1;
            return true;
        }
    }
}
