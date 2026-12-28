using System;
using System.Reflection;

namespace VI_Millionaire
{
    /// <summary>
    /// Which of the gameplay menu's sub-screens the player is actually on.
    /// </summary>
    /// <remarks>
    /// The pack picker, the candidate carousel, the mode and difficulty lists and the gameplay
    /// options are not separate screens the game shows one at a time — they are all children of
    /// <c>MenuGameplay</c>, all built and all switched on while the menu scene loads. Every test
    /// the mod could make of one of them individually says the same thing during that build as it
    /// does in play: the object is alive, its components are enabled, its text is populated and
    /// its highlight images are drawn, because all of that is baked into the prefab.
    ///
    /// Five gates were tried against the pack picker on that basis and all five failed, which is
    /// what a fresh launch announcing "French-Belgian cartoons, price 9999, NO" over the language
    /// picker was telling us: the question is not answerable by looking at the screen. It is only
    /// answerable by asking the thing that owns it, and <c>MenuGameplay.mCurrent</c> is exactly
    /// that — the sub-step it is currently showing.
    /// </remarks>
    internal static class MenuFlow
    {
        private static object cachedOwner;
        private static int cachedOwnerFrame = -1;

        /// <summary>Forgets the cached owner. Called on a scene change.</summary>
        public static void Reset()
        {
            cachedOwner = null;
            cachedOwnerFrame = -1;
        }

        /// <summary>
        /// Whether the game is still loading, and so cannot be showing a menu the player is on.
        /// </summary>
        /// <remarks>
        /// This is what finally separated the pack picker being built from the pack picker being
        /// reached, after five narrower attempts failed. All five asked about the screen itself,
        /// and the screen looks identical in both cases: alive, enabled, populated, highlighted,
        /// all straight from the prefab. Even asking its owner failed, because the build happens
        /// in the environment scene a second <em>before</em> <c>MenuGameplay</c> exists to ask.
        ///
        /// The loading screen is the one thing that is unambiguously true across that whole
        /// window, and it is a fact the mod already has rather than another guess about the game:
        /// it is reading that screen aloud at the time. Nothing the player can act on is behind a
        /// loading screen, so nothing behind one should announce itself.
        /// </remarks>
        public static bool IsLoading
        {
            get
            {
                try
                {
                    // Read from the game's own load screen, not from whether the mod currently has
                    // it open. The mod wipes every screen on a scene change, and the build that
                    // caused all this happens between two scene loads — so by the time the pack
                    // picker announced itself, the mod had just forgotten a loading screen that
                    // was still very much on the player's monitor.
                    return IsShowing(GameReflect.GetStatic<object>("LoadScreen", "sInstance"));
                }
                catch (Exception ex)
                {
                    // Never let this be the reason a menu goes unannounced.
                    Log.Exception("MenuFlow.IsLoading", ex);
                    return false;
                }
            }
        }

        /// <summary>Whether a <c>LoadScreen</c> is drawn, judged by its own panels.</summary>
        /// <remarks>
        /// The component stays enabled between loads, so the panels are what answer this. Shared
        /// with <see cref="LoadScreenReader"/> so the two can never disagree about whether the
        /// game is loading.
        /// </remarks>
        public static bool IsShowing(object loadScreen)
        {
            if (!GameReflect.Alive(loadScreen)) return false;

            if (GameReflect.IsVisible(GameReflect.GetMember(loadScreen, "panelTips"))) return true;
            if (GameReflect.IsVisible(GameReflect.GetMember(loadScreen, "panelContinue"))) return true;

            return GameReflect.IsVisible(GameReflect.GetMember(loadScreen, "mLoadAnim"));
        }

        /// <summary>
        /// Whether the gameplay menu is currently showing this particular sub-step.
        /// </summary>
        /// <remarks>
        /// Answers true whenever it cannot tell, which is the important half of the contract. A
        /// game build that renames <c>MenuGameplay</c> or drops <c>mCurrent</c> must lose this
        /// check and nothing else — silently deciding that no screen is ever showing would take
        /// the whole gameplay menu away from the player rather than costing them one spurious
        /// announcement.
        /// </remarks>
        public static bool IsShowingSubStep(object step)
        {
            if (step == null) return false;

            try
            {
                object owner = Owner();
                if (owner == null) return true;

                // A missing field and a null value mean different things. If the game does not
                // have mCurrent at all we cannot judge and must allow; if it has it and it is
                // null, nothing is being shown and that is a real answer.
                FieldInfo field = GameReflect.Field(owner.GetType(), "mCurrent");
                if (field == null) return true;

                object current = GameReflect.GetMember(owner, "mCurrent");
                return ReferenceEquals(current, step);
            }
            catch (Exception ex)
            {
                Log.Exception("MenuFlow.IsShowingSubStep", ex);
                return true;
            }
        }

        /// <summary>The live MenuGameplay, cached for the frame.</summary>
        /// <remarks>
        /// Keyed on having looked this frame rather than on having found something: outside the
        /// menu there is nothing to find, and re-searching the scene on every call would make the
        /// cache worse than useless.
        /// </remarks>
        private static object Owner()
        {
            int frame;
            try { frame = UnityEngine.Time.frameCount; }
            catch { frame = -1; }

            if (frame == cachedOwnerFrame) return cachedOwner;
            cachedOwnerFrame = frame;

            object found = GameReflect.FindActive("MenuGameplay");
            cachedOwner = GameReflect.Alive(found) ? found : null;
            return cachedOwner;
        }
    }
}
