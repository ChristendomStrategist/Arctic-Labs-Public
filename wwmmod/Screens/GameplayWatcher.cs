using System;
using System.Collections.Generic;
using System.Text;

namespace VI_Millionaire
{
    /// <summary>
    /// Watches the round and reacts to what the game does without being asked.
    /// </summary>
    /// <remarks>
    /// The old mod had six separate Harmony postfixes on <c>UIController.Update</c>, each doing
    /// its own uncached reflection every frame, running in an order Harmony does not define, and
    /// each logging an error at full volume when it found a normal game state it did not expect.
    /// One of them logged <c>MelonLogger.Error</c> every frame while the cursor rested on an
    /// answer a fifty-fifty had removed.
    ///
    /// This is the single replacement. Everything is edge-triggered: state is compared against
    /// the last frame and nothing is spoken unless something actually changed. That is what makes
    /// a per-frame hook safe to speak from at all.
    /// </remarks>
    public static class GameplayWatcher
    {
        /// <summary>Seconds at which the countdown is called out, longest first.</summary>
        private static readonly int[] TimerThresholds = { 30, 20, 15, 10, 5, 4, 3, 2, 1 };

        private static string lastQuestion = "";
        private static bool lastPyramidShowing;
        private static bool lastLifelineContext;
        private static bool lastConfirmShowing;
        private static int lastAnswerHighlight = -1;
        private static int lastLifelineHighlight = -1;
        private static string lastAudienceSnapshot = "";
        private static int audienceStableFrames;

        /// <summary>How long the audience figures must hold still before they are read out.</summary>
        private const int AudienceStableFrames = 12;

        public static void Reset()
        {
            lastQuestion = "";
            lastPyramidShowing = false;
            lastLifelineContext = false;
            lastConfirmShowing = false;
            lastAnswerHighlight = -1;
            lastLifelineHighlight = -1;
            lastAudienceSnapshot = "";
            audienceStableFrames = 0;
            OnlineFacts.Reset();
        }

        /// <summary>Called once per frame from the postfix on the game's own update.</summary>
        public static void Tick(object controller)
        {
            if (controller == null) return;

            WatchQuestion();
            WatchConfirmPopup(controller);
            WatchLifelineContext(controller);
            WatchLadderOverlay(controller);
            WatchGameHighlights();
            WatchAudience();
            WatchTimer();
            OnlineFacts.Tick();
        }

        // ------------------------------------------------------------ question

        /// <summary>
        /// Keeps the board model current, without announcing anything.
        /// </summary>
        /// <remarks>
        /// A new question is <em>not</em> detected here any more. The game leaves design-time
        /// placeholder strings in the question and answer labels until the reading animation
        /// finishes, so watching the text change announced "Question 2. Question. A. Answer. B.
        /// Answer. C. Answer. D. Answer." and, having recorded the placeholder as the current
        /// question, never corrected itself when the real one arrived. The answer phase starting
        /// is the honest signal, and that arrives as a patch.
        ///
        /// What stays here is the fifty-fifty check, which needs to run every frame because the
        /// removal is an animation rather than a callback.
        /// </remarks>
        private static void WatchQuestion()
        {
            string question = Gameplay.QuestionText();

            if (!string.IsNullOrEmpty(question)) lastQuestion = question;

            if (ScreenStack.IsOpen(QuestionScreen.Instance)) QuestionScreen.Instance.CheckRemovals();
        }

        /// <summary>
        /// Opens the final-answer and walk-away prompt the moment its buttons are drawn.
        /// </summary>
        /// <remarks>
        /// Watched from here rather than left to <c>HighlightPopup</c>, because the prompt has
        /// been silent in every played round and the hook was the reason. Whether the game calls
        /// that method at the moment the popup appears is a question about its internals; whether
        /// the buttons are on screen is not, and that is the same test the lifeline strip uses.
        ///
        /// This is the most expensive silence in the game. The player is asked to commit, hears
        /// nothing, and presses Enter on whichever button the game happened to leave highlighted.
        /// </remarks>
        private static void WatchConfirmPopup(object controller)
        {
            bool showing = ConfirmScreen.Instance.IsShowingFor(controller);

            if (showing == lastConfirmShowing) return;
            lastConfirmShowing = showing;

            // Logged on every change because this prompt has now been reported silent three times
            // and each fix was aimed at a different cause. If it is still not announced, the next
            // log says whether the mod ever saw the popup at all — which separates "the detection
            // is wrong" from "the announcement is being lost", and those need opposite fixes.
            object group = GameReflect.GetMember(controller, "mPopupCanvasGroup");
            object tween = GameReflect.GetMember(controller, "mPopupTween");

            Log.Speech("[confirm] showing=" + showing +
                       " forward=" + GameReflect.Get(tween, "mForward", false) +
                       " running=" + GameReflect.InvokeResult(tween, "IsRunning", false) +
                       " alpha=" + GameReflect.Get(group, "alpha", -1f) +
                       " drawn=" + GameReflect.IsVisible(group) +
                       " inYes=" + GameReflect.Get(controller, "mInYes", false) +
                       " open=" + ScreenStack.IsOpen(ConfirmScreen.Instance));

            if (showing)
            {
                ConfirmScreen.Instance.OnHighlight(controller);
                return;
            }

            ConfirmScreen.Instance.CloseFromGame();
        }

        // ------------------------------------------------------------ context switches

        /// <summary>
        /// Lifeline selection is detected from the lifeline highlight index, not from whether the
        /// prize ladder happens to be on screen.
        /// </summary>
        /// <remarks>
        /// The old code passed <c>PyramidShowing()</c> as its "is this lifeline context" flag.
        /// Those are two different things: with the ladder open it read lifelines instead of the
        /// ladder, and answer navigation went silent. A lifeline index of zero or more is
        /// unambiguous.
        /// </remarks>
        private static void WatchLifelineContext(object controller)
        {
            bool inLifelines = Gameplay.InLifelineContext();

            if (inLifelines == lastLifelineContext) return;
            lastLifelineContext = inLifelines;

            if (inLifelines)
            {
                LifelineScreen.Instance.OpenOrRefresh();
                return;
            }

            if (ScreenStack.IsOpen(LifelineScreen.Instance)) ScreenStack.Close(LifelineScreen.Instance, announce: false);
        }

        private static void WatchLadderOverlay(object controller)
        {
            bool showing = GameReflect.InvokeResult(controller, "PyramidShowing", false);

            if (showing == lastPyramidShowing) return;
            lastPyramidShowing = showing;

            if (showing)
            {
                // Opened silently. The pyramid rising is not, on this game, the player asking to
                // read the prize ladder — a logged round shows it going up on the lifeline key
                // every single time, about a second before the lifeline strip appears, and never
                // once on its own. Announcing it immediately is what made pressing that key say
                // "Prize ladder, question 7 of 15, playing for 4,000" before getting to the
                // lifelines the player actually wanted.
                //
                // So the ladder takes focus straight away, which keeps the arrows working, and
                // says nothing until it has held the screen long enough to be somewhere the player
                // meant to go. If the lifelines arrive first they cancel it outright.
                //
                // The alternative was an earlier signal for "heading into the lifelines", and
                // there is not one. IsInLifeline() and IsInAnswer() were logged through a whole
                // played round and returned -1 every time, joining AnswerStep.IsLifeline() and
                // mLifelineSelected: four state-tests tried, four that report nothing happening
                // while it plainly is. The L key remains the immediate route to the ladder.
                LadderScreen.Instance.OpenAtCurrentRung(announce: false);
                return;
            }

            if (ScreenStack.IsOpen(LadderScreen.Instance)) ScreenStack.Close(LadderScreen.Instance, announce: false);
        }

        // ------------------------------------------------------------ following the game

        /// <summary>
        /// Keeps the mod's cursor on whatever the game highlighted when the move did not come
        /// from us — a mouse click, or a controller the mod does not read.
        /// </summary>
        private static void WatchGameHighlights()
        {
            int answer = Gameplay.HighlightedAnswer();
            if (answer != lastAnswerHighlight)
            {
                lastAnswerHighlight = answer;

                // Announced only when the question board is the screen in focus. The prize ladder
                // is drawn over a still-running answer step and owns its own arrows, so speaking
                // here would merge rungs and answers into one announcement.
                //
                // The cursor follows either way. While another screen is over the board the mod
                // is not driving the answers, so the game's highlight is the only one there is,
                // and a board that had ignored those moves would be describing the wrong answer
                // the moment the player came back to it.
                if (ScreenStack.IsOpen(QuestionScreen.Instance))
                {
                    QuestionScreen.Instance.FollowGameHighlight(ScreenStack.Top == QuestionScreen.Instance);
                }
            }

            int lifeline = Gameplay.HighlightedLifeline();
            if (lifeline != lastLifelineHighlight)
            {
                lastLifelineHighlight = lifeline;
                if (ScreenStack.IsOpen(LifelineScreen.Instance)) LifelineScreen.Instance.FollowGameHighlight();
            }
        }

        // ------------------------------------------------------------ audience

        /// <summary>
        /// Announces the audience vote by itself, once the bars have finished filling.
        /// </summary>
        /// <remarks>
        /// The old mod only read the vote when the player pressed P, and the containers are empty
        /// until the animation completes — so a player who pressed too early got "No audience
        /// results visible" and had no way to tell whether the lifeline had failed or was still
        /// running. Watching the container count means the result arrives when it exists.
        /// </remarks>
        private static void WatchAudience()
        {
            // Only after the lifeline has actually been used. The percentage labels are populated
            // from the start of the question — at "100%" each — so a count-based check announced
            // a unanimous vote for all four answers before the player had done anything.
            if (!GameState.AudiencePending) return;

            List<string> results = Gameplay.AudienceResult();
            if (results.Count == 0) return;

            // The bars fill over time; wait until the figures stop moving.
            string joined = string.Join("|", results.ToArray());
            if (joined != lastAudienceSnapshot)
            {
                lastAudienceSnapshot = joined;
                audienceStableFrames = 0;
                return;
            }

            if (++audienceStableFrames < AudienceStableFrames) return;

            GameState.AudiencePending = false;
            GameState.AudienceResult.Clear();
            GameState.AudienceResult.AddRange(results);

            if (!AccessSettings.AutoReadAudience) return;

            Speech.Say(DescribeAudience(results), SpeechPriority.High);
        }

        /// <summary>"Audience vote. A 12 percent, B 61 percent... Highest B."</summary>
        public static string DescribeAudience(List<string> results)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(Loc.Get(Str.AudienceVote));

            for (int i = 0; i < results.Count; i++)
            {
                sb.Append(". ").Append(results[i]);
            }

            return sb.ToString();
        }

        // ------------------------------------------------------------ clock

        /// <summary>
        /// Calls out the countdown at the thresholds a player needs, and only there.
        /// </summary>
        /// <remarks>
        /// Timed mode was unplayable before: nothing read the clock, so the player was timed out
        /// mid-thought with no warning. Speaking every second would be worse than useless — it
        /// would talk over the question — so this fires at thirty, twenty, fifteen, ten and then
        /// each of the last five seconds, at low priority so it never cuts off an answer.
        /// </remarks>
        private static void WatchTimer()
        {
            if (!AccessSettings.AnnounceTimer) return;

            // Only while a question is actually being answered. The timer label holds a stale
            // value through the intro, which announced "15 seconds" before the clock had started.
            if (!GameState.QuestionInProgress) { GameState.LastAnnouncedSecond = -1; return; }

            int seconds = Gameplay.SecondsRemaining();
            if (seconds < 0)
            {
                GameState.LastAnnouncedSecond = -1;
                return;
            }

            // The clock going back up means a new question started.
            if (seconds > GameState.LastAnnouncedSecond && GameState.LastAnnouncedSecond >= 0)
            {
                GameState.LastAnnouncedSecond = -1;
            }

            for (int i = 0; i < TimerThresholds.Length; i++)
            {
                int threshold = TimerThresholds[i];
                if (seconds != threshold) continue;
                if (GameState.LastAnnouncedSecond == threshold) return;

                GameState.LastAnnouncedSecond = threshold;
                Speech.Say(Loc.Format(Str.TimeAlmostUp, threshold), SpeechPriority.Low);
                return;
            }
        }
    }
}
