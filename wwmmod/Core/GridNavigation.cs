using System;

namespace VI_Millionaire
{
    /// <summary>
    /// Turns one of the game's two-dimensional menus into a straight line.
    /// </summary>
    /// <remarks>
    /// Two of the game's menus are laid out as grids — the four answers and the question packs —
    /// and both navigate as grids: down from A lands on C, because C is the one physically below
    /// it. A sighted player reads the shape off the screen and the jump is obvious. A blind
    /// player has to hold the shape in their head and translate every keypress through it, which
    /// is exactly the work a screen reader exists to remove.
    ///
    /// Getting here took three attempts, and the two failures are worth keeping because they are
    /// the same mistake in different clothes: both tried to let the game keep some share of the
    /// movement.
    ///
    /// The first had the mod move on the key press and a prefix decline the game's move on that
    /// same frame. The game rate-limits its own movement — <c>PackSelection</c> carries
    /// <c>mMoveTimer</c> and <c>mMoveBuffer</c>, <c>AnswerStep</c> carries <c>mWaitTimer</c> and
    /// <c>mDelay</c> — so it acts several frames after the press, by which time the suppression
    /// window has closed and both cursors step.
    ///
    /// The second gave up on the press entirely and had the mod step the list from inside the
    /// game's own move method, on the game's timing. That removed the disagreement but inherited
    /// the game's repeat rate, which is about sixty milliseconds: a played log shows every single
    /// press producing two moves 60 to 72 ms apart. That doubling was always there and had always
    /// been invisible, because on a two-by-two grid a doubled vertical move goes A to C and back
    /// to A. Only a straight line makes it show.
    ///
    /// So the game gets no share of it at all. The mod moves on the key press, which is the one
    /// event Unity guarantees fires exactly once per press, and the game's move method is
    /// declined for as long as the mod is driving that screen — not on matching frames, not
    /// conditionally: always. One mover, no rate to inherit, and the response lands on the frame
    /// the key went down instead of four frames later.
    /// </remarks>
    internal static class GridNavigation
    {
        /// <summary>
        /// Whether the game's own move method should be declined right now.
        /// </summary>
        /// <remarks>
        /// The whole condition rides on <see cref="AccessScreen.OwnsCursor"/>, so a screen that
        /// stops driving — the question board does exactly that once an answer is locked in —
        /// hands its arrows back in one place rather than in two that can disagree.
        ///
        /// Everything here is a reason to leave the game alone, and the default is to leave the
        /// game alone. A prompt or the lifeline strip sitting over the grid is not the mod's
        /// cursor to drive, and neither is a list too short to have a second entry.
        /// </remarks>
        /// <summary>
        /// As <see cref="ShouldSuppress"/>, but only while an arrow key is actually involved.
        /// </summary>
        /// <remarks>
        /// For a move method that takes no arguments and is polled every frame, which on this game
        /// means it is almost certainly doing more than moving. <c>PackSelection.MoveInMenuPack</c>
        /// is the case in point: declining it outright made the pack list impossible to leave —
        /// the player could walk the packs and then never commit the selection, so choosing a
        /// difficulty looped straight back to the same menu and no game could be started.
        ///
        /// A method with a direction parameter cannot have that problem, which is why the answer
        /// board still declines <c>MoveInAnswer</c> unconditionally: being handed a direction is
        /// the game saying this call is a move and nothing else.
        ///
        /// Requiring an arrow to be down keeps Enter, Escape and everything else flowing to the
        /// game untouched, and still covers the whole window in which the game's own delayed move
        /// would fire, because <c>GetKey</c> stays true for as long as the key is held.
        /// </remarks>
        public static bool ShouldSuppressWhileArrowHeld(AccessScreen screen)
        {
            if (!ShouldSuppress(screen)) return false;

            try
            {
                if (UnityEngine.Input.GetKey(UnityEngine.KeyCode.UpArrow)) return true;
                if (UnityEngine.Input.GetKey(UnityEngine.KeyCode.DownArrow)) return true;
                if (UnityEngine.Input.GetKey(UnityEngine.KeyCode.LeftArrow)) return true;
                if (UnityEngine.Input.GetKey(UnityEngine.KeyCode.RightArrow)) return true;

                return UnityEngine.Time.realtimeSinceStartup - lastVerticalMove < VerticalTailSeconds;
            }
            catch (Exception ex)
            {
                Log.Exception("GridNavigation.ShouldSuppressWhileArrowHeld", ex);
                return false;
            }
        }

        /// <summary>
        /// As <see cref="ShouldSuppress"/>, but only for a move along the list.
        /// </summary>
        /// <remarks>
        /// For screens where the game uses one method for two jobs. The options pages move between
        /// settings and change the focused setting's value through the same call, so declining it
        /// outright would take the arrows that alter a volume or a resolution away with the ones
        /// that move the cursor.
        ///
        /// The vertical arrows are therefore checked with <c>GetKey</c>, which stays true for as
        /// long as the key is held — the whole window in which the game's delayed move will fire —
        /// and the short tail covers a key released before the game got round to acting on it.
        /// Horizontal moves are never suppressed, so values keep working.
        /// </remarks>
        public static bool ShouldSuppressVertical(AccessScreen screen)
        {
            if (!ShouldSuppress(screen)) return false;

            try
            {
                if (UnityEngine.Input.GetKey(UnityEngine.KeyCode.UpArrow)) return true;
                if (UnityEngine.Input.GetKey(UnityEngine.KeyCode.DownArrow)) return true;

                return UnityEngine.Time.realtimeSinceStartup - lastVerticalMove < VerticalTailSeconds;
            }
            catch (Exception ex)
            {
                Log.Exception("GridNavigation.ShouldSuppressVertical", ex);
                return false;
            }
        }

        /// <summary>Notes a mod-driven vertical move, so the game's late one can be declined.</summary>
        public static void NoteVerticalMove()
        {
            try { lastVerticalMove = UnityEngine.Time.realtimeSinceStartup; }
            catch { }
        }

        /// <summary>How long after a move the game's delayed one is still refused.</summary>
        /// <remarks>
        /// Long enough to cover the game's own input buffer, which a played log put at about
        /// sixty milliseconds, and short enough not to swallow a genuine second press.
        /// </remarks>
        private const float VerticalTailSeconds = 0.25f;

        private static float lastVerticalMove = float.NegativeInfinity;

        public static bool ShouldSuppress(AccessScreen screen)
        {
            try
            {
                if (!AccessSettings.LinearGrids) return false;
                if (!AccessRouter.Enabled) return false;

                if (screen == null || !screen.IsActive) return false;
                if (ScreenStack.Top != screen) return false;
                if (!screen.OwnsCursor) return false;

                return screen.Count >= 2;
            }
            catch (Exception ex)
            {
                // Any doubt resolves in favour of letting the game move: a throw here would take
                // the game's own navigation down with it.
                Log.Exception("GridNavigation.ShouldSuppress", ex);
                return false;
            }
        }
    }
}
