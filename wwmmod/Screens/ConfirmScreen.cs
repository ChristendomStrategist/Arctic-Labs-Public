using System;
using System.Collections;
using System.Collections.Generic;

namespace VI_Millionaire
{
    /// <summary>
    /// The yes/no confirmation the game raises over a question — final answer, or walking away.
    /// </summary>
    /// <remarks>
    /// Reported from a played run as simply not read at all, and it is the most expensive silence
    /// in the game: the player is asked to commit, hears nothing, and presses Enter on whichever
    /// button the game happened to have highlighted.
    ///
    /// It is a separate popup from the pause prompt — the game keeps two arrays,
    /// <c>mPausePopupAnswer</c> and <c>mWalkAwayPopupAnswer</c>, with their own highlight methods
    /// and their own "am I in it" tests. Only the pause one was modelled.
    ///
    /// Same rule as the shop's buy prompt: each button is labelled from the slot it activates, and
    /// the game keeps the negative answer first.
    /// </remarks>
    public sealed class ConfirmScreen : AccessScreen
    {
        public static readonly ConfirmScreen Instance = new ConfirmScreen();

        private const int NoItem = 0;
        private const int YesItem = 1;

        private object controller;

        private ConfirmScreen()
        {
        }

        public override string Name
        {
            get { return Loc.Get(Str.ConfirmPrompt); }
        }

        public override bool StillValid
        {
            get { return GameReflect.Alive(controller) && IsShowing(controller); }
        }

        /// <summary>Two buttons side by side; the game moves between them.</summary>
        public override bool HorizontalNavigation
        {
            get { return true; }
        }

        /// <summary>Escape belongs to the game — it is how the prompt is dismissed.</summary>
        public override bool ClosesOnBack
        {
            get { return false; }
        }

        public override bool SupportsTypeahead
        {
            get { return false; }
        }

        public override IEnumerable<string> ExtraKeyHelp
        {
            get { yield return "Left and right choose. Enter confirms"; }
        }

        /// <summary>
        /// Called from the game's own popup highlight, which also fires while the popup is closed.
        /// </summary>
        public void OnHighlight(object uiController)
        {
            if (!IsShowing(uiController))
            {
                if (ScreenStack.IsOpen(this)) ScreenStack.Close(this, announce: false);
                return;
            }

            controller = uiController;

            if (ScreenStack.IsOpen(this))
            {
                Refresh();
                FollowGameIndex(SelectedGameIndex());
                return;
            }

            ScreenStack.Push(this, SelectedGameIndex());
        }

        /// <summary>
        /// Closes the prompt, but only once it has genuinely gone.
        /// </summary>
        /// <remarks>
        /// The check is the point. This is called from <c>ResetHighlightPopup</c>, which the game
        /// runs while the popup is still up — it clears the old highlight before drawing the new
        /// one. Closing on every such call made the screen close and reopen continuously, and each
        /// reopen begins by discarding whatever speech is queued, so the prompt's own announcement
        /// was thrown away before it could be spoken. Moving between the buttons still read out,
        /// which is exactly the shape the bug was reported in: the Yes and No are heard and
        /// nothing ever says what is being confirmed.
        /// </remarks>
        public void CloseFromGame()
        {
            if (!ScreenStack.IsOpen(this)) return;
            if (IsShowing(controller)) return;

            ScreenStack.Close(this, announce: false);
        }

        public override void Rebuild()
        {
            Items.Clear();

            Items.Add(new AccessItem
            {
                Label = ButtonLabel(NoItem, "No"),
                Tag = "no",
                GameIndex = NoItem
            });

            Items.Add(new AccessItem
            {
                Label = ButtonLabel(YesItem, "Yes"),
                Tag = "yes",
                GameIndex = YesItem
            });
        }

        protected override void AnnounceOpen()
        {
            // The question is worth repeating here: the popup covers it, and "is that your final
            // answer" is only meaningful next to what the answer was.
            Speech.Say(MenuHelper.Join(
                Name,
                string.IsNullOrEmpty(GameState.LockedInAnswer) ? "" : GameState.LockedInAnswer,
                DescribeCurrent()), SpeechPriority.High);
        }

        /// <summary>
        /// Only reached by Home and End; the game owns the arrows. The flag it writes is the same
        /// one the game commits from, so the two cannot disagree.
        /// </summary>
        protected override void ApplySelection(int index)
        {
            AccessItem item = Current;
            if (controller == null || item == null) return;

            GameReflect.Set(controller, "mInYes", item.GameIndex == YesItem);
            GameReflect.Invoke(controller, "HighlightPopup");
        }

        protected override bool ActivateCurrent()
        {
            return false;
        }

        protected override void OnReset()
        {
            controller = null;
        }

        /// <summary>
        /// Which button the game has selected.
        /// </summary>
        /// <remarks>
        /// <c>mInYes</c>, not <c>mPauseInYes</c>. The game keeps two popups with near-identical
        /// shapes and one flag each, and this screen was reading the pause popup's flag while
        /// labelling its buttons from the walk-away popup's array. Whenever the two disagreed the
        /// mod named the button the player was not on — on the one prompt in the game where being
        /// wrong costs them the round.
        /// </remarks>
        private int SelectedGameIndex()
        {
            return GameReflect.Get(controller, "mInYes", false) ? YesItem : NoItem;
        }

        private string ButtonLabel(int index, string fallback)
        {
            IList answers = GameReflect.GetList(controller, "mWalkAwayPopupAnswer");
            if (answers == null || index < 0 || index >= answers.Count) return fallback;

            string text = GameReflect.TextField(answers[index], "mText");
            return string.IsNullOrEmpty(text) ? fallback : text;
        }

        /// <summary>Whether the popup is actually up. See <see cref="IsShowing"/>.</summary>
        public bool IsShowingFor(object uiController)
        {
            return IsShowing(uiController);
        }

        /// <summary>Below this the popup has faded far enough to count as gone.</summary>
        private const float VisibleAlpha = 0.05f;

        private static bool IsShowing(object uiController)
        {
            if (uiController == null) return false;

            // The alpha of the group the game fades the popup with. This is the fourth test tried
            // on this prompt and the first that describes it rather than something near it.
            //
            // IsInPopup() reports false while the popup is plainly on screen, like every other
            // Is... method on this game. The buttons' highlight images are drawn from the prefab
            // and never go out, so they claimed the popup was up permanently — which opened this
            // screen over the question board and left it there, and the arrows then moved between
            // Yes and No instead of between the answers for the whole question. Requiring a
            // question first only narrowed that to opening the instant the first question
            // appeared: a smaller wrong answer, not a fix.
            //
            // mPopupCanvasGroup is what AlphaPopup fades, so it is the thing that actually changes
            // when the popup opens and closes.
            // The tween that shows and hides the popup, and its own record of which way it last
            // played. ShowPopup drives it forward and HidePopup drives it back, so this is the one
            // piece of state that changes when the popup opens and closes — and it starts false,
            // so a popup nobody has opened reads as shut.
            //
            // Five tests came before it, and a dump of the live state is what finally ruled the
            // last two out: IsInPopup() reports false while the popup is on screen; the buttons'
            // highlight images are drawn from the prefab and never go out; requiring a question
            // first only moved the false positive to the moment the first question appeared; and
            // the canvas group logged alpha=1 drawn=True during the round's loading screen, so
            // neither its alpha nor its active state is what hides this popup either.
            object tween = GameReflect.GetMember(uiController, "mPopupTween");
            if (tween != null && GameReflect.GetMember(tween, "mForward") != null)
            {
                return GameReflect.Get(tween, "mForward", false);
            }

            object group = GameReflect.GetMember(uiController, "mPopupCanvasGroup");
            if (group != null)
            {
                return GameReflect.IsVisible(group) &&
                       GameReflect.Get(group, "alpha", 0f) > VisibleAlpha;
            }

            return GameReflect.InvokeResult(uiController, "IsInPopup", false);
        }
    }
}
