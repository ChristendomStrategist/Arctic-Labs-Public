using System;
using System.Collections.Generic;
using System.Text;

namespace VI_Millionaire
{
    /// <summary>
    /// The one place anything in the mod speaks.
    /// </summary>
    /// <remarks>
    /// Two problems this solves that the old code had.
    ///
    /// First, clobbering. Every announcement used to call Tolk with interrupt=true the moment it
    /// was produced, so when a screen opened, the "Timer options. Use up and down..." banner and
    /// the first item's announcement were emitted microseconds apart and the banner was cut off
    /// mid-word. Announcements are now collected for the frame and flushed as one utterance, so
    /// related lines are spoken in order instead of racing.
    ///
    /// Second, there was no way to hear something again. A quiz question read once and gone is
    /// the single most common complaint about game screen-reader support, so everything spoken
    /// goes into a history ring the player can walk with comma and period, plus F2 to repeat.
    /// </remarks>
    public static class Speech
    {
        private const int HistoryCapacity = 64;

        /// <summary>Identical text inside this window is treated as an accidental repeat.</summary>
        private const float DuplicateWindowSeconds = 0.35f;

        private struct Pending
        {
            public string Text;
            public SpeechPriority Priority;
        }

        private static readonly List<Pending> pending = new List<Pending>();
        private static readonly List<string> history = new List<string>();

        private static int historyCursor = -1;
        private static string lastSpoken = "";
        private static float lastSpokenAt = float.NegativeInfinity;

        /// <summary>Whether the mod is allowed to speak. Toggled by the player with F3.</summary>
        public static bool Enabled { get; private set; } = true;

        /// <summary>The most recent utterance, or an empty string before anything has been said.</summary>
        public static string Last
        {
            get { return history.Count > 0 ? history[history.Count - 1] : ""; }
        }

        public static IList<string> History
        {
            get { return history.AsReadOnly(); }
        }

        /// <summary>
        /// Queues one line for this frame. Several calls in the same frame are joined in call
        /// order and spoken as a single utterance.
        /// </summary>
        /// <remarks>
        /// Locked because a network callback can reach this from a thread that is not Unity's
        /// main one — the online lobby's player-count update is exactly that shape — and an
        /// <c>Add</c> racing the <c>Clear</c> in <see cref="Flush"/> throws inside a Harmony
        /// patch. The patch catches it, so the game survives, but the announcement is lost.
        /// </remarks>
        public static void Say(string text, SpeechPriority priority = SpeechPriority.Normal)
        {
            if (string.IsNullOrEmpty(text)) return;
            lock (pending) { pending.Add(new Pending { Text = text.Trim(), Priority = priority }); }
        }

        /// <summary>
        /// Queues a line and flushes immediately. Use only when the announcement must beat
        /// something else in the same frame; ordinary announcements should use <see cref="Say"/>.
        /// </summary>
        public static void SayNow(string text, SpeechPriority priority = SpeechPriority.High)
        {
            Say(text, priority);
            Flush();
        }

        /// <summary>
        /// Speaks regardless of the duplicate filter and of the mute toggle. Used for the mute
        /// toggle itself (which would otherwise be unable to announce that it is back on) and for
        /// history playback, where saying the same line twice is the whole point.
        /// </summary>
        public static void Force(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            TolkHelper.Output(text, true);
            lastSpoken = text;
            lastSpokenAt = Now();
        }

        /// <summary>Emits everything queued this frame as one utterance. Called once per frame.</summary>
        public static void Flush()
        {
            Pending[] batch;

            lock (pending)
            {
                if (pending.Count == 0) return;
                batch = pending.ToArray();
                pending.Clear();
            }

            SpeechPriority highest = SpeechPriority.Low;
            StringBuilder sb = new StringBuilder();

            for (int i = 0; i < batch.Length; i++)
            {
                Pending p = batch[i];
                if (p.Priority > highest) highest = p.Priority;
                if (string.IsNullOrEmpty(p.Text)) continue;

                if (sb.Length > 0)
                {
                    char tail = sb[sb.Length - 1];
                    // Do not stack punctuation: a segment that already ends a sentence just gets a space.
                    if (tail != '.' && tail != '!' && tail != '?' && tail != ',' && tail != ':') sb.Append('.');
                    sb.Append(' ');
                }
                sb.Append(p.Text);
            }

            string composed = sb.ToString().Trim();
            if (composed.Length == 0) return;

            Record(composed);

            // Every utterance, in the log, when verbose logging is on. This is the only honest way
            // to check the mod from outside the game: that it loaded and applied its hooks says
            // nothing about whether the right words came out at the right moment, and a sighted
            // tester watching the menus cannot hear what a screen reader was given.
            Log.Speech(composed);

            if (!Enabled) return;

            float now = Now();
            if (composed == lastSpoken && now - lastSpokenAt < DuplicateWindowSeconds) return;

            lastSpoken = composed;
            lastSpokenAt = now;

            // Anything at Normal or above takes over the channel. Low-priority colour waits its turn.
            TolkHelper.Output(composed, highest != SpeechPriority.Low);
        }

        /// <summary>Throws away anything queued but not yet spoken, e.g. when a screen closes.</summary>
        public static void DiscardPending()
        {
            lock (pending) { pending.Clear(); }
        }

        public static void ToggleEnabled()
        {
            Enabled = !Enabled;
            DiscardPending();
            if (!Enabled) TolkHelper.Silence();
            // Force, because when speech has just been turned off the normal path would stay silent
            // and the player would have no confirmation that the key did anything.
            Force(Enabled ? Loc.Get(Str.SpeechOn) : Loc.Get(Str.SpeechOff));
        }

        public static void RepeatLast()
        {
            historyCursor = history.Count - 1;
            if (historyCursor < 0) { Force(Loc.Get(Str.NothingToRepeat)); return; }
            Force(history[historyCursor]);
        }

        /// <summary>Steps one entry back through the announcement history (comma).</summary>
        public static void HistoryBack()
        {
            if (history.Count == 0) { Force(Loc.Get(Str.HistoryEmpty)); return; }
            if (historyCursor < 0) historyCursor = history.Count - 1;
            if (historyCursor == 0) { Force(Loc.Get(Str.HistoryOldest) + ". " + history[0]); return; }
            historyCursor--;
            Force(history[historyCursor]);
        }

        /// <summary>Steps one entry forward through the announcement history (period).</summary>
        public static void HistoryForward()
        {
            if (history.Count == 0) { Force(Loc.Get(Str.HistoryEmpty)); return; }
            if (historyCursor < 0 || historyCursor >= history.Count - 1)
            {
                historyCursor = history.Count - 1;
                Force(Loc.Get(Str.HistoryNewest) + ". " + history[historyCursor]);
                return;
            }
            historyCursor++;
            Force(history[historyCursor]);
        }

        public static void HistoryJumpOldest()
        {
            if (history.Count == 0) { Force(Loc.Get(Str.HistoryEmpty)); return; }
            historyCursor = 0;
            Force(Loc.Get(Str.HistoryOldest) + ". " + history[0]);
        }

        public static void HistoryJumpNewest()
        {
            if (history.Count == 0) { Force(Loc.Get(Str.HistoryEmpty)); return; }
            historyCursor = history.Count - 1;
            Force(Loc.Get(Str.HistoryNewest) + ". " + history[historyCursor]);
        }

        /// <summary>Everything in the history, oldest first. Used by the F7 diagnostic dump.</summary>
        public static string DumpHistory()
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < history.Count; i++)
            {
                sb.Append(i + 1).Append(". ").AppendLine(history[i]);
            }
            return sb.ToString();
        }

        public static void Reset()
        {
            lock (pending) { pending.Clear(); }
            history.Clear();
            historyCursor = -1;
            lastSpoken = "";
            lastSpokenAt = float.NegativeInfinity;
        }

        private static void Record(string composed)
        {
            // Collapse an immediate exact repeat rather than filling the ring with one line.
            if (history.Count > 0 && history[history.Count - 1] == composed)
            {
                historyCursor = history.Count - 1;
                return;
            }

            history.Add(composed);
            if (history.Count > HistoryCapacity) history.RemoveAt(0);
            historyCursor = history.Count - 1;
        }

        private static float Now()
        {
            try { return UnityEngine.Time.realtimeSinceStartup; }
            catch { return 0f; }
        }
    }
}
