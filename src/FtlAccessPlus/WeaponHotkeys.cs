using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security;

namespace FtlAccessPlus
{
    /// <summary>
    /// FTL's weapon hotkeys (weapon1 to weapon4, 1 to 4 by default) open
    /// FtlAccess's target selector for that weapon while an enemy ship is
    /// present, the same selector as Tab, Weapons, Enter. Without an enemy they
    /// do what they always did.
    ///
    /// Pressed during ordinary play, the hotkey opens Ship Review the way
    /// FtlAccess's own teleporter and hacking hotkeys do (pausing the game), goes
    /// straight to targeting, and closes Ship Review again once a target is
    /// chosen or targeting is cancelled, saying whether the game resumed.
    /// Pressed inside Ship Review, it switches to that weapon's targeting and
    /// leaves Ship Review open, as Enter on the weapon would.
    /// </summary>
    internal static class WeaponHotkeys
    {
        private const int WeaponCount = 4;

        private static Ftl.HandleKeyFn _original;
        private static readonly Ftl.HandleKeyFn Detour = OnKey;
        private static NativeString[] _names;
        private static bool _busy;

        /// <summary>Ship Review was opened by a weapon hotkey and closes when targeting ends.</summary>
        private static bool _session;

        public static void Install()
        {
            _names = new NativeString[WeaponCount];
            for (int i = 0; i < WeaponCount; i++) _names[i] = new NativeString("weapon" + (i + 1));
            _original = Targets.HudHandleKey.Prepare(Detour);
            Targets.HudHandleKey.Activate();
        }

        [HandleProcessCorruptedStateExceptions, SecurityCritical]
        private static byte OnKey(IntPtr self, IntPtr app, int key)
        {
            if (_busy) return _original(self, app, key);
            _busy = true;
            try
            {
                int slot = SlotFor(key);
                if (slot >= 0 && TryOpen(self, app, slot)) return 1;
                if (LetterNav.ShipReviewKey(_original, self, app, key)) return 1;
                if (_session) return SessionKey(self, app, key);
            }
            catch (Exception ex)
            {
                Log.Error("weapon hotkey", ex);
                _session = false;
            }
            finally
            {
                _busy = false;
            }
            return _original(self, app, key);
        }

        private static int SlotFor(int key)
        {
            if (key <= 0) return -1;
            for (int i = 0; i < WeaponCount; i++)
                if (Ftl.Hotkey(_names[i]) == key) return i;
            return -1;
        }

        private static bool TryOpen(IntPtr self, IntPtr app, int slot)
        {
            if (app == IntPtr.Zero || !Ftl.ServiceReady()) return false;
            if (Ftl.GetVisibility(app) != 2) return false;          // an event, menu or store is in front
            if (!EnemyPresent(app)) return false;                   // not in combat: FTL's own hotkey

            bool reviewOpen = Mem.U8(self + Hud.Open) != 0;
            int view = Mem.I32(self + Hud.View);
            int focus = Mem.I32(self + Hud.Focus);
            if (reviewOpen && view >= 12) return false;             // teleporter, mind control or hacking targeting

            Speech.Begin();
            bool capturing = true;
            try
            {
                if (reviewOpen && Hud.IsWeaponTargeting(view))
                    Ftl.HudCancelWeaponTargeting(self);

                bool openedHere = false;
                if (!reviewOpen)
                {
                    // What GameplayHudHandler::Enter does, without its opening speech.
                    IntPtr paused = Marshal.AllocHGlobal(4);
                    try
                    {
                        Mem.W32(paused, 0);
                        if (Ftl.PauseForReview(app, paused) == 0) return false;
                        Mem.W32(self + Hud.App, app.ToInt32());
                        Mem.W32(self + Hud.Focus, 0);
                        Mem.W32(self + Hud.View, 0);
                        Mem.W32(self + Hud.Open, 1);
                        Mem.W8(self + Hud.PausedByReview, Mem.U8(paused));
                    }
                    finally { Marshal.FreeHGlobal(paused); }
                    openedHere = true;
                    Ftl.HudRefresh(self);
                }

                // The Weapons list, as OpenWeapons leaves it, focused on this weapon.
                Mem.W32(self + Hud.View, Hud.ViewWeapons);
                Mem.W32(self + Hud.Focus, 0);
                Ftl.HudRefresh(self);
                int count = (Mem.I32(self + Hud.WeaponsEnd) - Mem.I32(self + Hud.WeaponsBegin)) / Hud.WeaponViewSize;
                if (slot >= count)
                {
                    // No such weapon: undo and let FTL have the key.
                    if (openedHere)
                    {
                        Ftl.HudExit(self, app);
                    }
                    else if (!Hud.IsWeaponTargeting(view))
                    {
                        Mem.W32(self + Hud.View, view);
                        Mem.W32(self + Hud.Focus, focus);
                        Ftl.HudRefresh(self);
                    }
                    Dev.Note("weapon hotkey " + (slot + 1) + ": only " + count + " weapons");
                    return false;
                }
                Mem.W32(self + Hud.Focus, slot);
                Speech.End();
                Speech.Begin();
                Ftl.HudOpenWeaponTargeting(self);
                List<Utterance> said = Speech.End();
                capturing = false;

                if (Hud.IsWeaponTargeting(Mem.I32(self + Hud.View)))
                {
                    if (openedHere) _session = true;
                    Speech.Replay(said);
                    Dev.Note("weapon hotkey " + (slot + 1) + ": targeting" + (openedHere ? " (opened Ship Review)" : ""));
                }
                else
                {
                    // Could not target (needs power, autofire row, ...): say why and put things back.
                    if (openedHere) Silently(() => Ftl.HudExit(self, app));
                    Speech.Replay(said);
                    Dev.Note("weapon hotkey " + (slot + 1) + ": targeting refused");
                }
                return true;
            }
            finally
            {
                if (capturing) Speech.End();
            }
        }

        /// <summary>A key while hotkey targeting is open: when targeting ends, close Ship Review.</summary>
        private static byte SessionKey(IntPtr self, IntPtr app, int key)
        {
            if (Mem.U8(self + Hud.Open) == 0)
            {
                _session = false;
                return _original(self, app, key);
            }
            Speech.Begin();
            byte r;
            List<Utterance> said;
            try { r = _original(self, app, key); }
            finally { said = Speech.End(); }

            if (Mem.U8(self + Hud.Open) == 0 || Hud.IsWeaponTargeting(Mem.I32(self + Hud.View)))
            {
                if (Mem.U8(self + Hud.Open) == 0) _session = false;
                Speech.Replay(said);
                return r;
            }

            // A target was chosen or targeting was cancelled.
            _session = false;
            List<Utterance> closing = Silently(() => Ftl.HudExit(self, app));
            Speech.Replay(said);
            string state = PauseState(Speech.Join(closing));
            if (state != null) Speech.Speak(state, false);
            Dev.Note("weapon hotkey targeting ended; Ship Review closed");
            return r;
        }

        private static List<Utterance> Silently(Action a)
        {
            Speech.Begin();
            List<Utterance> said;
            try { a(); }
            finally { said = Speech.End(); }
            return said;
        }

        /// <summary>"Game resumed." or "Game remains paused." out of Exit's announcement.</summary>
        private static string PauseState(string exitText)
        {
            foreach (var key in new[] { "gameplay_hud_remains_paused", "gameplay_hud_resumed" })
            {
                string t = Ftl.Loc(key).Trim();
                if (t.Length > 0 && exitText.IndexOf(t, StringComparison.CurrentCultureIgnoreCase) >= 0) return t;
            }
            return null;
        }

        /// <summary>FtlAccess's own test: GameplayHudAccess::Capture sees an enemy ship.</summary>
        internal static bool EnemyPresent(IntPtr app)
        {
            IntPtr snap = Marshal.AllocHGlobal(Hud.SnapshotSize + 0x40);
            try
            {
                Ftl.HudCapture(snap, app);
                bool enemy = Mem.I32(snap + Hud.SnapVisibility) == 2 && Mem.U8(snap + Hud.SnapEnemy) != 0;
                Ftl.SnapshotDtor(snap);
                return enemy;
            }
            finally
            {
                Marshal.FreeHGlobal(snap);
            }
        }
    }
}
