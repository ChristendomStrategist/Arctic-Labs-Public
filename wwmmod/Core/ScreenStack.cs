using System;
using System.Collections.Generic;

namespace VI_Millionaire
{
    /// <summary>
    /// Which windowless screen currently owns the keyboard.
    /// </summary>
    /// <remarks>
    /// RimWorld Access answers this question with a hand-maintained boolean expression over
    /// roughly sixty <c>IsActive</c> flags, and an ordered if-chain thousands of lines long. Both
    /// have to be edited by hand for every new screen, and getting the order wrong produces bugs
    /// that only show up as one screen silently eating another's keys.
    ///
    /// A stack expresses the same thing directly: the screen on top is the innermost one the
    /// player opened, so it gets first refusal on every key, and closing it hands control back to
    /// whatever was underneath — which is exactly the behaviour the if-chain was approximating.
    /// </remarks>
    public static class ScreenStack
    {
        private static readonly List<AccessScreen> stack = new List<AccessScreen>();
        private static readonly List<AccessScreen> registry = new List<AccessScreen>();

        /// <summary>Every screen the mod knows about, whether open or not.</summary>
        public static IList<AccessScreen> All
        {
            get { return registry.AsReadOnly(); }
        }

        /// <summary>The screen that owns the keyboard, or null when the game does.</summary>
        public static AccessScreen Top
        {
            get { return stack.Count == 0 ? null : stack[stack.Count - 1]; }
        }

        public static bool AnyActive
        {
            get { return stack.Count > 0; }
        }

        public static int Depth
        {
            get { return stack.Count; }
        }

        /// <summary>Registers a screen so it can be reset and dumped. Called once at startup.</summary>
        public static void Register(AccessScreen screen)
        {
            if (screen == null || registry.Contains(screen)) return;
            registry.Add(screen);
        }

        public static bool IsOpen(AccessScreen screen)
        {
            return screen != null && stack.Contains(screen);
        }

        /// <summary>
        /// Opens a screen on top of the current one. Re-opening the screen that is already on top
        /// re-announces it instead of stacking a duplicate, which is what happens when the game
        /// fires its "screen started" callback twice.
        /// </summary>
        public static void Push(AccessScreen screen, int startIndex = -1)
        {
            if (screen == null) return;

            if (Top == screen)
            {
                screen.Refresh();
                screen.AnnounceContext();
                return;
            }

            // A screen cannot be in the stack twice; opening it again raises it.
            if (stack.Contains(screen)) CloseDownTo(screen);

            stack.Add(screen);

            try
            {
                screen.Open(startIndex);
            }
            catch (Exception ex)
            {
                Log.Exception("ScreenStack.Push(" + screen.Name + ")", ex);
                stack.Remove(screen);

                // Open() sets isActive before it announces, so a throw from OnOpened or
                // AnnounceOpen would otherwise leave a screen that is off the stack but still
                // believes it is live — refreshing, following the game and appearing in dumps.
                SafeClose(screen);
            }
        }

        /// <summary>Replaces the top screen rather than nesting under it.</summary>
        public static void Replace(AccessScreen screen, int startIndex = -1)
        {
            PopAll(announce: false);
            Push(screen, startIndex);
        }

        /// <summary>Closes the top screen and re-announces whatever it uncovered.</summary>
        public static void Pop(bool announce = true)
        {
            AccessScreen top = Top;
            if (top == null) return;

            stack.RemoveAt(stack.Count - 1);
            SafeClose(top);

            if (!announce) return;

            AccessScreen uncovered = Top;
            if (uncovered != null)
            {
                uncovered.Refresh();
                uncovered.AnnounceContext();
            }
            else
            {
                Speech.Say(Loc.Get(Str.MenuClosed));
            }
        }

        /// <summary>Closes a specific screen wherever it sits, along with anything above it.</summary>
        public static void Close(AccessScreen screen, bool announce = true)
        {
            if (screen == null || !stack.Contains(screen)) return;

            while (stack.Count > 0)
            {
                AccessScreen top = Top;
                stack.RemoveAt(stack.Count - 1);
                SafeClose(top);
                if (top == screen) break;
            }

            if (!announce) return;

            AccessScreen uncovered = Top;
            if (uncovered != null)
            {
                uncovered.Refresh();
                uncovered.AnnounceContext();
            }
        }

        public static void PopAll(bool announce = true)
        {
            while (stack.Count > 0)
            {
                AccessScreen top = Top;
                stack.RemoveAt(stack.Count - 1);
                SafeClose(top);
            }

            if (announce) Speech.Say(Loc.Get(Str.MenuClosed));
        }

        /// <summary>Wipes all state without announcing. Used on a scene change.</summary>
        public static void ResetAll()
        {
            stack.Clear();
            for (int i = 0; i < registry.Count; i++)
            {
                try { registry[i].Reset(); }
                catch (Exception ex) { Log.Exception("ScreenStack.ResetAll(" + registry[i].Name + ")", ex); }
            }
            Speech.DiscardPending();
        }

        /// <summary>
        /// Drops any open screen whose underlying game object has gone away. The game can leave a
        /// screen by a route the mod never sees — a cutscene, a network event, a scene load — and
        /// without this the mod would keep swallowing keys for a menu that is no longer there.
        /// </summary>
        public static void PruneInvalid()
        {
            for (int i = stack.Count - 1; i >= 0; i--)
            {
                AccessScreen screen = stack[i];
                bool valid;

                try { valid = screen.StillValid; }
                catch (Exception ex) { Log.Exception("ScreenStack.PruneInvalid(" + screen.Name + ")", ex); valid = false; }

                if (valid) continue;

                Log.Debug("Closing " + screen.Name + "; its game object is gone.");
                stack.RemoveAt(i);
                SafeClose(screen);
            }
        }

        /// <summary>
        /// Gives every open screen a chance to notice a change the game did not announce.
        /// </summary>
        /// <remarks>
        /// Most of the mod hangs off the game's own callbacks, which is the right default — they
        /// fire exactly when something happened and cost nothing in between. But several of those
        /// callbacks are the game telling itself that an <em>animation</em> has finished, not that
        /// the player has moved: the candidate carousel repopulates its information card at the
        /// end of a turn that takes about a second, and the options menu announces a page after
        /// its transition. Waiting for those made both screens feel a second behind the keyboard,
        /// which is what a played run described as laggy.
        ///
        /// A screen that overrides <see cref="AccessScreen.Tick"/> can watch the state it cares
        /// about directly and speak on the first frame it changes, whichever of the game's methods
        /// changed it. Only open screens are ticked, and the default is empty, so this costs a
        /// single virtual call per open screen per frame for every screen that does not use it.
        /// </remarks>
        public static void TickOpen()
        {
            // Top down, and re-checking the bound, because a tick is allowed to change the stack:
            // noticing that the game has moved on is exactly the sort of thing that closes a
            // screen or opens one. Walking downwards means a screen removed by an earlier tick
            // cannot shuffle an untitled one into an index already passed.
            for (int i = stack.Count - 1; i >= 0; i--)
            {
                if (i >= stack.Count) continue;

                AccessScreen screen = stack[i];
                if (screen == null) continue;

                try { screen.Tick(); }
                catch (Exception ex) { Log.Exception("ScreenStack.Tick(" + screen.Name + ")", ex); }
            }
        }

        /// <summary>
        /// Pops everything above a screen, then the screen itself.
        /// </summary>
        /// <remarks>
        /// The final check is on <c>Top == screen</c> rather than on the stack merely being
        /// non-empty. Called with a screen that is not in the stack, the loop would drain the
        /// whole stack and the old unconditional pop would then remove and close an unrelated
        /// screen. The one caller pre-checks, so this is a guard against a future one that does
        /// not.
        /// </remarks>
        private static void CloseDownTo(AccessScreen screen)
        {
            while (stack.Count > 0 && Top != screen)
            {
                AccessScreen top = Top;
                stack.RemoveAt(stack.Count - 1);
                SafeClose(top);
            }

            if (Top == screen)
            {
                stack.RemoveAt(stack.Count - 1);
                SafeClose(screen);
            }
        }

        private static void SafeClose(AccessScreen screen)
        {
            if (screen == null) return;
            try { screen.Close(); }
            catch (Exception ex) { Log.Exception("ScreenStack.Close(" + screen.Name + ")", ex); }
        }
    }
}
