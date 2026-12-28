using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Security;
using System.Text;

namespace FtlAccessPlus
{
    /// <summary>
    /// First-letter navigation in FtlAccess's menus. FtlAccess has no list model
    /// the add-on could read, so a letter key drives the menu's own handler: it
    /// presses Down (silently) until the spoken item starts with that letter,
    /// going back to the top at the end, and then speaks that item. With no
    /// match, focus goes back where it was and nothing is said.
    ///
    /// Ship Review, target selectors included, takes letters too (see
    /// ShipReviewKey). The star map, the message history, the tutorial and the
    /// credits are left alone. Text fields keep their letters.
    ///
    /// Ship Info and the Store take every letter, including those bound to
    /// FTL's screen hotkeys (Upgrades, Cargo, Jump, Options, ...). Version
    /// 1.0.0 passed those on, meaning to keep the hotkeys working, but
    /// FtlAccess's handlers for both screens report every key as handled, so
    /// FTL never got them: such a letter did nothing at all. In one player's
    /// settings that was u, i, j and o, so o never reached Oxygen.
    /// </summary>
    internal static class LetterNav
    {
        private const int KeyUp = 0x111, KeyDown = 0x112, KeyHome = 0x116;
        private const int MaxSteps = 400;

        private sealed class Menu
        {
            public string Name;
            public HookSite Site;
            public Ftl.HandleKeyFn Original;
            public Ftl.HandleKeyFn Detour;
            public Ftl.ThisBoolFn TextInput;
            /// <summary>The focused row's index, where the add-on can read it.</summary>
            public Func<IntPtr, int> FocusOf;
        }

        private struct Step
        {
            public bool Handled;
            public string Text;
            public int Focus;
            public bool Valid => Handled && Text.Length > 0;
        }

        private static readonly List<Menu> Menus = new List<Menu>();
        private static bool _busy;
        private static string[] _prefixes = new string[0];

        public static void Install()
        {
            Add("main menu", Targets.MainMenuKey);
            Add("options", Targets.OptionsKey);
            Add("ship builder", Targets.ShipBuilderKey, textInput: Ftl.ShipBuilderTextInput);
            Add("statistics", Targets.StatisticsKey);
            Add("language", Targets.LanguageKey);
            Add("game over", Targets.GameOverKey);
            Add("FtlAccess menu", Targets.AccessMenuKey);
            Add("pause menu", Targets.InGameMenuKey);
            Add("event", Targets.EventKey);
            Add("dialog", Targets.DialogKey);
            Add("ship info", Targets.ShipInfoKey, textInput: Ftl.ShipInfoTextInput);
            Add("store", Targets.StoreKey);
        }

        private static void Add(string name, HookSite site, Ftl.ThisBoolFn textInput = null)
        {
            var m = new Menu { Name = name, Site = site, TextInput = textInput };
            m.Detour = (self, ctx, key) => OnKey(m, self, ctx, key);
            try
            {
                m.Original = site.Prepare(m.Detour);
                site.Activate();
                Menus.Add(m);
            }
            catch (Exception ex)
            {
                Log.Error("letter navigation for " + name, ex);
            }
        }

        [HandleProcessCorruptedStateExceptions, SecurityCritical]
        private static byte OnKey(Menu m, IntPtr self, IntPtr ctx, int key)
        {
            if (_busy || key < 'a' || key > 'z') return m.Original(self, ctx, key);
            try
            {
                if (ModifierHeld()) return m.Original(self, ctx, key);
                if (m.TextInput != null && m.TextInput(self) != 0) return m.Original(self, ctx, key);
            }
            catch (Exception ex)
            {
                Log.Error("letter navigation check (" + m.Name + ")", ex);
                return m.Original(self, ctx, key);
            }
            return Run(m, self, ctx, (char)key) == true ? (byte)1 : m.Original(self, ctx, key);
        }

        private static Menu _review;

        /// <summary>
        /// A letter in Ship Review, in any of its lists including the target
        /// selectors. FtlAccess hands letters there to FTL's hotkeys; the user
        /// chose letter navigation instead, so a letter never reaches FTL while
        /// Ship Review is open (Left, Right and Enter still act on systems).
        /// Called from the Ship Review key hook; true when the letter was used.
        /// </summary>
        internal static bool ShipReviewKey(Ftl.HandleKeyFn original, IntPtr self, IntPtr app, int key)
        {
            if (_busy || key < 'a' || key > 'z' || app == IntPtr.Zero) return false;
            if (Mem.U8(self + Hud.Open) == 0 || !Ftl.ServiceReady() || Ftl.GetVisibility(app) != 2) return false;
            if (ModifierHeld()) return false;
            if (_review == null) _review = new Menu { Name = "Ship Review", FocusOf = h => Mem.I32(h + Hud.Focus) };
            _review.Original = original;
            // A list that said nothing still keeps the letter away from FTL's hotkeys.
            return Run(_review, self, app, (char)key) != null;
        }

        private static bool ModifierHeld()
        {
            return Native.KeyDown(Native.VK_CONTROL) || Native.KeyDown(Native.VK_MENU) ||
                   Native.KeyDown(Native.VK_LWIN) || Native.KeyDown(Native.VK_RWIN);
        }

        /// <summary>The search, guarded: its result, or null if it failed.</summary>
        [HandleProcessCorruptedStateExceptions, SecurityCritical]
        private static bool? Run(Menu m, IntPtr self, IntPtr ctx, char letter)
        {
            _busy = true;
            Sound.Hold++;
            try
            {
                return Search(m, self, ctx, letter);
            }
            catch (Exception ex)
            {
                Log.Error("letter navigation (" + m.Name + ")", ex);
                return null;
            }
            finally
            {
                _busy = false;
                Sound.Hold--;
            }
        }

        /// <summary>
        /// Returns false when this handler did not take Down (its screen is not
        /// open), so the letter goes on as if the add-on were not there.
        /// </summary>
        private static bool Search(Menu m, IntPtr self, IntPtr ctx, char letter)
        {
            if (_prefixes.Length == 0) LoadPrefixes();
            string lastSpoken = Speech.Last();
            int startFocus = m.FocusOf != null ? m.FocusOf(self) : -1;

            Step first = Press(m, self, ctx, KeyDown);
            if (!first.Handled) return false;
            if (first.Text.Length == 0)
            {
                // Took Down but said nothing: no names to search. Undo and step aside.
                Press(m, self, ctx, KeyUp);
                Dev.Note("letter " + letter + " in " + m.Name + ": Down was silent");
                return false;
            }

            // Down repeating the focused item means it is the last one of a list
            // that does not wrap: search from the top instead of matching it.
            // Where the menu has a readable focus index that settles it; elsewhere
            // the last announcement is the focused item's.
            bool stayed = m.FocusOf != null
                ? first.Focus == startFocus
                : lastSpoken.Length > 0 && first.Text == lastSpoken;
            bool wrapped = false;
            Step cur = first;
            string found = null;
            if (stayed)
            {
                wrapped = true;
                cur = Top(m, self, ctx);
                if (!cur.Valid)
                {
                    Dev.Note("letter " + letter + " in " + m.Name + ": no match");
                    return true;
                }
            }
            int steps = 0;
            for (; steps < MaxSteps; steps++)
            {
                if (StartsWith(cur.Text, letter)) { found = cur.Text; break; }
                Step next = Press(m, self, ctx, KeyDown);
                if (!next.Valid) break;
                if (Same(m, next, cur))
                {
                    // Down did not move: the bottom of a list that does not wrap.
                    if (wrapped) break;
                    wrapped = true;
                    next = Top(m, self, ctx);
                    if (!next.Valid) break;
                }
                if (Same(m, next, first))
                {
                    // All the way round. When the search began on the last item,
                    // that item is the only one left to check.
                    if (stayed && StartsWith(next.Text, letter)) found = next.Text;
                    break;
                }
                cur = next;
            }

            if (found != null)
            {
                Dev.Note("letter " + letter + " in " + m.Name + ": found after " + (steps + 1) + " moves");
                Speech.Speak(found, true);
                return true;
            }

            // No item starts with the letter: back to where the user was, silently.
            // The search ends on the item below the start (or on the start itself
            // when that was the last item).
            if (steps >= MaxSteps) Log.Warn("letter navigation in " + m.Name + " gave up after " + MaxSteps + " moves");
            if (!stayed) Press(m, self, ctx, KeyUp);
            Dev.Note("letter " + letter + " in " + m.Name + ": no match");
            return true;
        }

        private static bool Same(Menu m, Step a, Step b)
        {
            return m.FocusOf != null ? a.Focus == b.Focus : a.Text == b.Text;
        }

        private static Step Top(Menu m, IntPtr self, IntPtr ctx)
        {
            Step home = Press(m, self, ctx, KeyHome);
            if (home.Valid) return home;
            // No Home here: Up until the focus stops moving.
            Step prev = default(Step);
            for (int i = 0; i < MaxSteps; i++)
            {
                Step up = Press(m, self, ctx, KeyUp);
                if (!up.Valid) return prev;
                if (prev.Valid && Same(m, up, prev)) return up;
                prev = up;
            }
            return prev;
        }

        private static Step Press(Menu m, IntPtr self, IntPtr ctx, int key)
        {
            Speech.Begin();
            byte handled;
            List<Utterance> said;
            try { handled = m.Original(self, ctx, key); }
            finally { said = Speech.End(); }
            return new Step
            {
                Handled = handled != 0,
                Text = Speech.Join(said),
                Focus = m.FocusOf != null ? m.FocusOf(self) : -1,
            };
        }

        private static void LoadPrefixes()
        {
            // Words FtlAccess puts in front of some item names ("Choice", "Store item").
            var list = new List<string>();
            foreach (var key in new[] { "event_choice", "store_item" })
            {
                string t = Ftl.Loc(key).Trim();
                if (t.Length > 0) list.Add(t);
            }
            list.Add("\u0001");   // loaded marker
            _prefixes = list.ToArray();
        }

        /// <summary>True when the first letter of the item's name is <paramref name="letter"/>.</summary>
        internal static bool StartsWith(string text, char letter)
        {
            string s = text.TrimStart();
            foreach (var p in _prefixes)
            {
                if (p.Length > 1 && s.StartsWith(p, StringComparison.CurrentCultureIgnoreCase))
                {
                    s = s.Substring(p.Length);
                    break;
                }
            }
            foreach (char c in s.Normalize(NormalizationForm.FormD))
            {
                if (char.IsLetter(c))
                    return char.ToLower(c, CultureInfo.InvariantCulture) == letter;
                // digits, numbering and punctuation in front of the name are skipped
            }
            return false;
        }
    }
}
