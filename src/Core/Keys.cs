using System;
using System.Collections.Generic;
using UnityEngine;

namespace AccessibleOperatorII
{
    [Flags]
    internal enum Mod { None = 0, Shift = 1, Ctrl = 2, Alt = 4, Any = 8 }

    /// <summary>
    /// The mod's keyboard layer. Polls once per mod frame; dev-channel keys are
    /// injected here so tests do not need the game window focused.
    /// </summary>
    internal static class Keys
    {
        private static readonly KeyCode[] Watched = BuildWatched();
        private static readonly List<KeyCode> down = new List<KeyCode>();
        private static readonly List<KeyValuePair<KeyCode, Mod>> injected = new List<KeyValuePair<KeyCode, Mod>>();
        private static readonly HashSet<KeyCode> consumed = new HashSet<KeyCode>();
        private static Mod mods;
        private static Mod injectedMods;
        private static int polledFrame = -1;
        private static KeyCode injectedNow = KeyCode.None;

        private static KeyCode[] BuildWatched()
        {
            var l = new List<KeyCode>();
            for (var k = KeyCode.A; k <= KeyCode.Z; k++) l.Add(k);
            for (var k = KeyCode.Alpha0; k <= KeyCode.Alpha9; k++) l.Add(k);
            for (var k = KeyCode.Keypad0; k <= KeyCode.KeypadEquals; k++) l.Add(k);
            for (var k = KeyCode.F1; k <= KeyCode.F12; k++) l.Add(k);
            l.AddRange(new[]
            {
                KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow,
                KeyCode.Home, KeyCode.End, KeyCode.PageUp, KeyCode.PageDown,
                KeyCode.Return, KeyCode.Escape, KeyCode.Space, KeyCode.Tab, KeyCode.Backspace,
                KeyCode.Delete, KeyCode.Insert, KeyCode.Comma, KeyCode.Period, KeyCode.Slash,
                KeyCode.Semicolon, KeyCode.Quote, KeyCode.Minus, KeyCode.Equals,
                KeyCode.LeftBracket, KeyCode.RightBracket, KeyCode.Backslash, KeyCode.BackQuote,
            });
            return l.ToArray();
        }

        public static void Poll()
        {
            if (polledFrame == Time.frameCount) return;
            polledFrame = Time.frameCount;
            down.Clear();
            consumed.Clear();
            injectedNow = KeyCode.None;
            mods = Mod.None;
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) mods |= Mod.Shift;
            if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) mods |= Mod.Ctrl;
            if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) mods |= Mod.Alt;
            foreach (var k in Watched)
                if (Input.GetKeyDown(k)) down.Add(k);
            // One injected key per frame keeps injected batches ordered like real typing.
            if (injected.Count > 0)
            {
                var kv = injected[0];
                injected.RemoveAt(0);
                down.Add(kv.Key);
                injectedNow = kv.Key;
                mods = kv.Value;
                injectedMods = kv.Value;
            }
            foreach (var k in down)
                Log.Write("KEY ", (mods != Mod.None ? mods.ToString().Replace(", ", "+") + "+" : "") + k);
        }

        public static void Inject(KeyCode k, Mod m) { injected.Add(new KeyValuePair<KeyCode, Mod>(k, m)); }
        public static bool HasInjected { get { return injected.Count > 0; } }

        /// <summary>A real or dev-injected press of k this frame, for the game's own gated hotkeys.</summary>
        public static bool GameKeyDown(KeyCode k)
        {
            Poll();
            // A key the mod already acted on this frame is not the game's too: Escape that
            // cancelled the quit prompt would otherwise reopen it.
            if (consumed.Contains(k)) return false;
            return Input.GetKeyDown(k) || injectedNow == k;
        }

        /// <summary>The mod acted on k this frame.</summary>
        public static bool WasTaken(KeyCode k) { return polledFrame == Time.frameCount && consumed.Contains(k); }

        /// <summary>k is this frame's dev-injected key.</summary>
        public static bool InjectedNow(KeyCode k) { return polledFrame == Time.frameCount && injectedNow == k; }

        public static Mod Mods { get { return mods; } }
        public static bool Shift { get { return (mods & Mod.Shift) != 0; } }
        public static bool Ctrl { get { return (mods & Mod.Ctrl) != 0; } }
        public static bool Alt { get { return (mods & Mod.Alt) != 0; } }

        /// <summary>True when k went down this frame with exactly modifiers m (Mod.Any ignores modifiers).</summary>
        public static bool Pressed(KeyCode k, Mod m = Mod.None)
        {
            if (consumed.Contains(k) || !down.Contains(k)) return false;
            if (m == Mod.Any) return true;
            return mods == m;
        }

        /// <summary>Pressed + consume, so later handlers in the same frame do not see it.</summary>
        public static bool Take(KeyCode k, Mod m = Mod.None)
        {
            if (!Pressed(k, m)) return false;
            consumed.Add(k);
            return true;
        }

        public static void Consume(KeyCode k) { consumed.Add(k); }

        public static IEnumerable<KeyCode> Down { get { return down; } }

        public static bool AnyDown { get { return down.Count > 0; } }

        /// <summary>A..Z typed with no Ctrl/Alt, as a lower-case char, or '\0'.</summary>
        public static char Letter()
        {
            if ((mods & (Mod.Ctrl | Mod.Alt)) != 0) return '\0';
            foreach (var k in down)
                if (k >= KeyCode.A && k <= KeyCode.Z && !consumed.Contains(k)) return (char)('a' + (k - KeyCode.A));
            return '\0';
        }

        /// <summary>Digit 1..9 (top row or keypad) pressed with modifiers m, or 0. Digit 0 returns 10.</summary>
        public static int Digit(Mod m = Mod.None)
        {
            if (m != Mod.Any && mods != m) return 0;
            foreach (var k in down)
            {
                if (consumed.Contains(k)) continue;
                if (k >= KeyCode.Alpha1 && k <= KeyCode.Alpha9) return k - KeyCode.Alpha0;
                if (k >= KeyCode.Keypad1 && k <= KeyCode.Keypad9) return k - KeyCode.Keypad0;
                if (k == KeyCode.Alpha0 || k == KeyCode.Keypad0) return 10;
            }
            return 0;
        }

        public static bool Enter(Mod m = Mod.None) { return Take(KeyCode.Return, m) || Take(KeyCode.KeypadEnter, m); }
    }
}
