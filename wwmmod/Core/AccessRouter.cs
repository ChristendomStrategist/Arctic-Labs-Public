using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace VI_Millionaire
{
    /// <summary>
    /// The single place the mod reads the keyboard.
    /// </summary>
    /// <remarks>
    /// The old mod read input from six separate Harmony postfixes on <c>UIController.Update</c>,
    /// which produced three distinct problems. Alt+M fired two handlers that cut each other off,
    /// because one checked for the Alt modifier and the other did not. Every information key
    /// stopped working the moment <c>UIController</c> was not running, so they were dead on the
    /// main menu and during loading. And the order the six postfixes ran in was undefined, so
    /// which announcement survived was luck.
    ///
    /// Everything now runs once per frame from MelonLoader's own update, before the game's
    /// scripts. <see cref="EnsureTick"/> is idempotent, so a suppression patch that runs before
    /// the pump can force the frame's input to be resolved and still get the right answer.
    /// </remarks>
    public static class AccessRouter
    {
        /// <summary>
        /// Keys the mod is interested in. Polling a fixed list is cheaper and far more
        /// predictable than walking every KeyCode in the enum.
        /// </summary>
        private static readonly KeyCode[] WatchedKeys =
        {
            KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow,
            KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Escape, KeyCode.Backspace,
            KeyCode.Space, KeyCode.Home, KeyCode.End, KeyCode.PageUp, KeyCode.PageDown,
            KeyCode.Tab, KeyCode.Comma, KeyCode.Period,
            KeyCode.F1, KeyCode.F2, KeyCode.F3, KeyCode.F4, KeyCode.F5, KeyCode.F6, KeyCode.F7,
            KeyCode.A, KeyCode.B, KeyCode.C, KeyCode.D, KeyCode.E, KeyCode.F, KeyCode.G,
            KeyCode.H, KeyCode.I, KeyCode.J, KeyCode.K, KeyCode.L, KeyCode.M, KeyCode.N,
            KeyCode.O, KeyCode.P, KeyCode.Q, KeyCode.R, KeyCode.S, KeyCode.T, KeyCode.U,
            KeyCode.V, KeyCode.W, KeyCode.X, KeyCode.Y, KeyCode.Z,
            KeyCode.Alpha0, KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4,
            KeyCode.Alpha5, KeyCode.Alpha6, KeyCode.Alpha7, KeyCode.Alpha8, KeyCode.Alpha9
        };

        /// <summary>
        /// Handlers for keys that work anywhere, consulted after the global mod keys and before
        /// the focused screen. Gameplay information keys register here.
        /// </summary>
        public static readonly List<Func<AccessKey, bool>> ContextHandlers = new List<Func<AccessKey, bool>>();

        /// <summary>How long an arrow must be held before it starts repeating.</summary>
        private const float RepeatDelay = 0.4f;

        /// <summary>The gap between repeats once one has started.</summary>
        private const float RepeatInterval = 0.13f;

        private static readonly HashSet<KeyCode> consumed = new HashSet<KeyCode>();
        private static int lastTickFrame = -1;
        private static bool enabled;

        private static KeyCode repeatKey = KeyCode.None;
        private static float repeatNextAt;

        private static long tickTicks;
        private static int tickFrames;

        /// <summary>
        /// False when there is no speech channel. The mod then narrates nothing and, critically,
        /// suppresses nothing — a player with a broken Tolk install gets an ordinary unmodded
        /// game rather than one whose keyboard is being eaten by a silent mod.
        /// </summary>
        public static bool Enabled
        {
            get { return enabled; }
            set { enabled = value; }
        }

        /// <summary>
        /// Whether the mod handled this key this frame.
        /// </summary>
        /// <remarks>
        /// Informational only: Unity's polled input cannot be taken away from the game, so this
        /// records what the mod acted on rather than preventing the game from acting on it too.
        /// That is why screens the game already navigates leave the arrow keys alone — see
        /// <see cref="AccessScreen.OwnsCursor"/>.
        /// </remarks>
        public static bool WasConsumed(KeyCode code)
        {
            // Resolves this frame's input if the caller got here first, so a patch that runs
            // before the pump gets the same answer either way.
            EnsureTick();
            return consumed.Contains(code);
        }

        /// <summary>
        /// Resolves this frame's input exactly once, whoever asks first.
        /// </summary>
        public static void EnsureTick()
        {
            int frame;
            try { frame = Time.frameCount; }
            catch { return; }

            if (frame == lastTickFrame) return;
            lastTickFrame = frame;
            consumed.Clear();

            if (!enabled) return;

            long started = System.Diagnostics.Stopwatch.GetTimestamp();

            try
            {
                ScreenStack.PruneInvalid();
                ScreenStack.TickOpen();
                ReadKeys();
            }
            catch (Exception ex)
            {
                Log.Exception("AccessRouter.EnsureTick", ex);
            }

            tickTicks += System.Diagnostics.Stopwatch.GetTimestamp() - started;
            tickFrames++;
        }

        /// <summary>
        /// How much wall time the mod's own per-frame work has taken, and over how many frames.
        /// </summary>
        /// <remarks>
        /// Added to answer "is the mod making the game load slower" with a number rather than an
        /// argument. Load times measured across ten launches climbed from about twenty seconds to
        /// as much as fifty-seven, but not in step with the builds — two consecutive ones came in
        /// at 57.5 and 25.7 seconds — so correlation alone could not separate the mod from
        /// everything else happening on the machine.
        ///
        /// This measures the only work the mod does during a load: one pass per frame over the
        /// open screens and the watched keys.
        /// </remarks>
        public static string ConsumeTimingReport()
        {
            double ms = tickTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            string report = tickFrames + " frames, " + ms.ToString("F1") + " ms in the mod";

            tickTicks = 0;
            tickFrames = 0;
            return report;
        }

        /// <summary>Forgets a held key. Called on a scene change.</summary>
        public static void ResetRepeat()
        {
            repeatKey = KeyCode.None;
            repeatNextAt = 0f;
        }

        /// <summary>Emits everything queued this frame. Called from late update.</summary>
        public static void FlushSpeech()
        {
            try { Speech.Flush(); }
            catch (Exception ex) { Log.Exception("AccessRouter.FlushSpeech", ex); }
        }

        private static void ReadKeys()
        {
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool control = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);

            bool pressed = false;

            for (int i = 0; i < WatchedKeys.Length; i++)
            {
                KeyCode code = WatchedKeys[i];
                if (!Input.GetKeyDown(code)) continue;

                pressed = true;
                AccessKey key = new AccessKey(code, shift, control, alt, CharacterFor(code));

                if (!Dispatch(key)) continue;

                consumed.Add(code);
                BeginRepeat(code);
            }

            if (!pressed) ReadHeldArrow(shift, control, alt);
        }

        /// <summary>
        /// Re-fires a held arrow key at a steady rate, the way a text cursor repeats.
        /// </summary>
        /// <remarks>
        /// Needed because the mod moves on <c>GetKeyDown</c>, which by design fires exactly once
        /// per press — that single-fire guarantee is the whole reason movement was moved onto the
        /// press, since the game's own repeat runs at about sixty milliseconds and produced two
        /// steps for every tap. Holding a key still has to walk the list, though, and twenty-nine
        /// question packs is not a list anyone should have to tap through.
        ///
        /// So the repeat is the mod's own, at a rate meant for listening to rather than looking
        /// at: a long enough first gap that a deliberate single press is never doubled, and a
        /// steady rate afterwards that a screen reader can keep up with.
        /// </remarks>
        private static void ReadHeldArrow(bool shift, bool control, bool alt)
        {
            if (repeatKey == KeyCode.None) return;

            // Any modifier going down mid-hold changes what the key means, so the repeat stops
            // rather than carrying on issuing a keystroke the player is no longer making.
            if (shift || control || alt) { repeatKey = KeyCode.None; return; }

            if (!Input.GetKey(repeatKey)) { repeatKey = KeyCode.None; return; }

            float now;
            try { now = Time.realtimeSinceStartup; }
            catch { return; }

            if (now < repeatNextAt) return;
            repeatNextAt = now + RepeatInterval;

            AccessKey key = new AccessKey(repeatKey, false, false, false, '\0');
            if (Dispatch(key)) consumed.Add(repeatKey);
            else repeatKey = KeyCode.None;
        }

        /// <summary>Starts the repeat clock, for arrow keys only.</summary>
        /// <remarks>
        /// Deliberately not every key. A repeating Enter would lock in an answer the player only
        /// meant to choose once, and a repeating letter would re-trigger an information key for
        /// as long as it was held.
        /// </remarks>
        private static void BeginRepeat(KeyCode code)
        {
            if (code != KeyCode.UpArrow && code != KeyCode.DownArrow &&
                code != KeyCode.LeftArrow && code != KeyCode.RightArrow)
            {
                repeatKey = KeyCode.None;
                return;
            }

            repeatKey = code;
            try { repeatNextAt = Time.realtimeSinceStartup + RepeatDelay; }
            catch { repeatKey = KeyCode.None; }
        }

        private static bool Dispatch(AccessKey key)
        {
            // 1. Mod-wide keys. These work on every screen, including screens the mod does not
            //    model, so the player is never without a way to repeat or to ask where they are.
            if (HandleGlobalKey(key)) return true;

            // 2. Gameplay information keys: ladder, lifelines, timer and so on.
            for (int i = 0; i < ContextHandlers.Count; i++)
            {
                try
                {
                    if (ContextHandlers[i](key)) return true;
                }
                catch (Exception ex)
                {
                    Log.Exception("AccessRouter.ContextHandler", ex);
                }
            }

            // 3. The focused screen. Only the top of the stack is offered the key, which is what
            //    makes a sub-menu opened over another menu behave the way the player expects.
            AccessScreen top = ScreenStack.Top;
            if (top == null) return false;

            try
            {
                if (top.HandleKey(key)) return true;
            }
            catch (Exception ex)
            {
                Log.Exception("AccessRouter.HandleKey(" + top.Name + ")", ex);
            }

            // Escape falls through to here so a screen can decline to close, matching how the
            // game's own back button behaves on screens that have nowhere to go back to.
            if (key.IsBack && key.Plain && top.ClosesOnBack)
            {
                ScreenStack.Pop();
                return true;
            }

            return false;
        }

        private static bool HandleGlobalKey(AccessKey key)
        {
            if (!key.Plain && !(key.Shift && (key.Code == KeyCode.Comma || key.Code == KeyCode.Period)))
            {
                return false;
            }

            switch (key.Code)
            {
                case KeyCode.F1:
                    AnnounceContext();
                    return true;

                case KeyCode.F2:
                    Speech.RepeatLast();
                    return true;

                case KeyCode.F3:
                    Speech.ToggleEnabled();
                    return true;

                case KeyCode.F6:
                    HelpText.Speak();
                    return true;

                case KeyCode.F7:
                    WriteDump();
                    return true;

                case KeyCode.Comma:
                    if (key.Shift) Speech.HistoryJumpOldest(); else Speech.HistoryBack();
                    return true;

                case KeyCode.Period:
                    if (key.Shift) Speech.HistoryJumpNewest(); else Speech.HistoryForward();
                    return true;
            }

            return false;
        }

        private static void AnnounceContext()
        {
            AccessScreen top = ScreenStack.Top;
            if (top == null)
            {
                Speech.Say(Loc.Get(Str.NoItems), SpeechPriority.High);
                return;
            }
            top.AnnounceContext();
        }

        /// <summary>
        /// Writes what the mod can currently see to a file next to the log, so a bug report can
        /// carry the model rather than a description of it.
        /// </summary>
        private static void WriteDump()
        {
            try
            {
                string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VI_Millionaire");
                Directory.CreateDirectory(directory);

                string path = Path.Combine(directory, "screen_dump.txt");

                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.AppendLine("VI Millionaire screen dump — " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                sb.AppendLine("Screen reader: " + (TolkHelper.DetectedScreenReader ?? "none detected"));
                sb.AppendLine("Open screens: " + ScreenStack.Depth);
                sb.AppendLine();

                IList<AccessScreen> all = ScreenStack.All;
                for (int i = 0; i < all.Count; i++)
                {
                    if (!all[i].IsActive) continue;
                    sb.AppendLine(all[i].Dump());
                    sb.AppendLine();
                }

                sb.AppendLine("--- announcement history ---");
                sb.Append(Speech.DumpHistory());

                File.WriteAllText(path, sb.ToString());
                Speech.Say(Loc.Format(Str.ScreenDumpWritten, path), SpeechPriority.High);
                Log.Info("Screen dump written to " + path);
            }
            catch (Exception ex)
            {
                Log.Exception("AccessRouter.WriteDump", ex);
                Speech.Say(Loc.Get(Str.ScreenDumpFailed), SpeechPriority.High);
            }
        }

        private static char CharacterFor(KeyCode code)
        {
            if (code >= KeyCode.A && code <= KeyCode.Z) return (char)('a' + (code - KeyCode.A));
            if (code >= KeyCode.Alpha0 && code <= KeyCode.Alpha9) return (char)('0' + (code - KeyCode.Alpha0));
            return '\0';
        }
    }
}
