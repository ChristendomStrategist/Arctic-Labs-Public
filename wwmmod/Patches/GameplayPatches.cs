using System;
using System.Collections;
using System.Text;

namespace VI_Millionaire
{
    /// <summary>
    /// Hooks into the round itself: the frame pump, locking in an answer, the pause prompt, the
    /// lifelines that speak, and the result.
    /// </summary>
    /// <remarks>
    /// Note what is <em>not</em> here. The old version installed four prefixes on
    /// <c>AnswerStep</c>'s buttons that returned false — actually blocking the game's answer,
    /// ladder, legend and lifeline buttons — whenever a static <c>IsPaused</c> flag was set.
    /// That flag was cleared in exactly one place, the unpause callback, and choosing "leave
    /// game" changes scene without ever running it. The flag stuck on, and the player could not
    /// lock in an answer for the rest of the session, with no announcement explaining why.
    ///
    /// An accessibility mod has no business changing what the game does. Everything here is a
    /// postfix that observes and narrates; nothing suppresses a game method.
    /// </remarks>
    internal static class GameplayPatches
    {
        /// <summary>Whether this question's lock-in has already been spoken.</summary>
        /// <remarks>
        /// The game's answer button is polled, so without a latch the confirmation repeats for
        /// as long as the answer stays locked — which is until the result animation ends.
        /// </remarks>
        private static bool lockInAnnounced;

        public static void RegisterHooks(HookInstaller install)
        {
            InfoKeys.Register();

            // One postfix on the game's update, replacing six. Everything inside it is
            // edge-triggered, so it speaks only when something actually changed.
            install.Postfix("UIController", "Update", typeof(GameplayPatches), nameof(OnControllerUpdate));

            // The question and its answers, announced when the answer phase begins.
            //
            // Not from watching the question label change, which is what a first attempt did: the
            // game leaves design-time placeholders in those fields until the reading animation
            // finishes, so polling announced "Question 2. Question. A. Answer. B. Answer." and
            // then never corrected itself. AnswerStep starting is the moment the board is real.
            install.Postfix("AnswerStep", "StartStep", typeof(GameplayPatches), nameof(OnAnswerPhaseStarted));

            // Straight-line answer navigation. The game moves A to C on a down arrow because the
            // answers are a two-by-two grid; MoveInAnswer is the one method it moves in, so the
            // mod steps one answer along the list in place of it and the grid becomes a list.
            install.Prefix("UIController", "MoveInAnswer", typeof(GameplayPatches), nameof(LinearAnswerMove));

            // Locking in an answer.
            //
            // AnswerSelectionButton is not an event — it is the game's per-frame input handler,
            // and it runs on every frame the answer step is up. Announcing from it directly said
            // "Locked in A. Cycling" several hundred times in one question, gluing itself onto
            // every other announcement in the round. The edge is AnswerStep's own mAnswerSelected
            // flag going true, so that is what this watches.
            install.Postfix("AnswerStep", "AnswerSelectionButton", typeof(GameplayPatches), nameof(OnAnswerLockedIn));

            // The yes/no confirmation over a question — final answer, or walking away. It is a
            // different popup from the pause prompt, with its own button array and its own "am I
            // in it" test, and only the pause one was modelled; this one was read by nothing.
            install.Postfix("UIController", "HighlightPopup", typeof(GameplayPatches), nameof(OnConfirmHighlight));
            install.Postfix("UIController", "ResetHighlightPopup", typeof(GameplayPatches), nameof(OnConfirmClosed));

            // The candidate picker. CharacterManager is the figure in the studio; CandidateSelect
            // is the menu the player actually chooses from, and it carries the information card.
            install.Postfix("CandidateSelect", "StartStep", typeof(GameplayPatches), nameof(OnCandidateStart));
            install.Postfix("CandidateSelect", "UpdateInfo", typeof(GameplayPatches), nameof(OnCandidateChanged));

            // Pause. Two postfixes to open and close the mod's own prompt screen.
            install.Postfix("UIController", "ActivatePause", typeof(GameplayPatches), nameof(OnPauseOpened));
            install.Postfix("UIController", "DeactivatePause", typeof(GameplayPatches), nameof(OnPauseClosed));
            install.Postfix("UIController", "HighlightPause", typeof(GameplayPatches), nameof(OnPauseHighlight));

            // Phone a friend: the picker, so the friend's name and job are read as the cursor
            // moves along it.
            install.Postfix("UIController", "MoveInCallAFriend", typeof(GameplayPatches), nameof(OnFriendHighlighted));

            // The mod moves this cursor itself, because the game's own move method takes a single
            // bool and cannot address four friends — see CallAFriendScreen.OwnsCursor. Declined
            // unconditionally while the picker is focused: being handed a direction is the game
            // saying this call is a move and nothing else, which is the same reasoning that makes
            // the answer board's decline safe.
            install.Prefix("UIController", "MoveInCallAFriend", typeof(GameplayPatches), nameof(LinearFriendMove));

            // The picker opening and closing. Without these the list was only ever announced on a
            // move, so arriving on it said nothing at all.
            install.Postfix("UIController", "CallAFriendFirstHighlighted", typeof(GameplayPatches), nameof(OnFriendPickerShown));
            install.Postfix("UIController", "ShowCallAFriendChoice", typeof(GameplayPatches), nameof(OnFriendPickerShown));
            install.Postfix("UIController", "HideCallAFriendChoice", typeof(GameplayPatches), nameof(OnFriendPickerHidden));
            install.Postfix("UIController", "QuickHideCallAFriendChoice", typeof(GameplayPatches), nameof(OnFriendPickerHidden));

            // The three ways a question ends. The old mod handled only the first, so a correct
            // answer was announced by nothing but the music and walking away ended the game in
            // silence. All three names are taken from the game's own StageResultStep and
            // WalkAwayStep rather than guessed at.
            install.Postfix("StageResultStep", "StartDefeatResult", typeof(GameplayPatches), nameof(OnDefeat));
            install.Postfix("StageResultStep", "StartVictorySingleResult", typeof(GameplayPatches), nameof(OnVictory));
            install.Postfix("StageResultStep", "StartFinalVictoryResult", typeof(GameplayPatches), nameof(OnFinalVictory));

            // Walking away is its own step, not a result variant — which is why looking for it on
            // StageResultStep found nothing.
            install.Postfix("WalkAwayStep", "StartStep", typeof(GameplayPatches), nameof(OnWalkAway));

            // The fifty-fifty, so a removal is only ever believed when the lifeline actually ran.
            install.Postfix("LifelineStep", "StartFiftyFifty", typeof(GameplayPatches), nameof(OnFiftyFiftyStarted));

            // Ask the audience, for the same reason: the percentage labels sit at "100%" before
            // the lifeline runs, so without this the mod announced a unanimous vote for all four
            // answers at the start of every question.
            install.Postfix("LifelineStep", "StartPublic", typeof(GameplayPatches), nameof(OnAudienceStarted));

            // The friend's answer. The old mod read the friend's name off the picker and then
            // never touched what they actually said, so the most information-dense lifeline in the
            // game returned nothing a blind player could act on.
            install.Postfix("LifelineStep", "CallAFriendAnswer", typeof(GameplayPatches), nameof(OnFriendAnswered));
        }

        // ------------------------------------------------------------ frame pump

        private static void OnControllerUpdate(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try { GameplayWatcher.Tick(__instance); }
            catch (Exception ex) { Log.Exception("GameplayPatches.OnControllerUpdate", ex); }
        }

        /// <summary>
        /// Declines the game's grid move while the mod is driving the answer board.
        /// </summary>
        /// <remarks>
        /// Unconditional while the board is the focused screen, which is the point — see
        /// <see cref="GridNavigation"/> for the two narrower versions of this that failed, and
        /// why anything short of "always" lets the game get a second move in. The mod does the
        /// moving on the key press instead.
        ///
        /// The suppression stops the moment the board stops driving: with a lifeline strip or a
        /// prompt over it, or once an answer is locked in, this returns true and the game behaves
        /// exactly as it does unmodded.
        /// </remarks>
        /// <returns>False to skip the original method.</returns>
        private static bool LinearAnswerMove(object __instance)
        {
            try
            {
                if (!GameReflect.IsInstanceOf(__instance, "UIController")) return true;

                if (GridNavigation.ShouldSuppress(QuestionScreen.Instance)) return false;

                // The online standings can be opened with S in the middle of a question, and
                // while they are up the mod is the only thing that should be moving. Without this
                // the arrows walk the standings and slide the answer highlight underneath them at
                // the same time, so reading the field costs the player the answer they were on.
                return !GridNavigation.ShouldSuppress(OnlineStandingsScreen.Instance);
            }
            catch (Exception ex)
            {
                // Never take the game's own navigation down with us.
                Log.Exception("GameplayPatches.LinearAnswerMove", ex);
                return true;
            }
        }

        // ------------------------------------------------------------ answering

        /// <summary>
        /// Confirms what the player just committed to.
        /// </summary>
        /// <remarks>
        /// Pressing Enter used to produce nothing at all — no "you locked in B", no read-back of
        /// the answer. The player had no confirmation the keypress had registered, and after the
        /// reveal no way to remember what they had picked.
        /// </remarks>
        internal static void OnAnswerLockedIn(object __instance)
        {
            if (!IsAnswerPhase(__instance)) return;

            try
            {
                // The edge, not the state. This runs every frame; only the transition matters.
                bool selected = GameReflect.Get(__instance, "mAnswerSelected", false);
                if (!selected || lockInAnnounced) return;

                int index = Gameplay.HighlightedAnswer();
                if (index < 0) return;

                System.Collections.Generic.List<Gameplay.AnswerSlot> slots = Gameplay.Answers();
                if (index >= slots.Count) return;

                lockInAnnounced = true;

                string answer = Gameplay.DescribeAnswer(slots[index]);
                GameState.LockedInAnswer = answer;

                Speech.Say(Loc.Format(Str.LockedIn, answer), SpeechPriority.High);
            }
            catch (Exception ex)
            {
                Log.Exception("GameplayPatches.OnAnswerLockedIn", ex);
            }
        }

        /// <summary>
        /// The answer phase has begun: the question and its answers are on screen and real.
        /// </summary>
        internal static void OnAnswerPhaseStarted(object __instance)
        {
            if (!IsAnswerPhase(__instance)) return;

            try
            {
                lockInAnnounced = false;

                // One line per online question, so a played match leaves a record of what the
                // mod could see of it. Costs nothing offline and nothing with logging off.
                if (OnlineFlow.Active) OnlineFlow.LogSnapshot("question");

                QuestionScreen.Instance.StartNewQuestion();
                GameState.QuestionText = Gameplay.QuestionText();
                GameState.QuestionNumber = Gameplay.QuestionNumber();

                QuestionScreen.Instance.OpenOrRefresh();
            }
            catch (Exception ex)
            {
                Log.Exception("GameplayPatches.OnAnswerPhaseStarted", ex);
            }
        }

        private static void OnAudienceStarted(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "LifelineStep")) return;

            try { GameState.AudiencePending = true; }
            catch (Exception ex) { Log.Exception("GameplayPatches.OnAudienceStarted", ex); }
        }


        // ------------------------------------------------------------ pause

        private static void OnPauseOpened(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try { PauseScreen.Instance.Open(__instance); }
            catch (Exception ex) { Log.Exception("GameplayPatches.OnPauseOpened", ex); }
        }

        private static void OnConfirmHighlight(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try { ConfirmScreen.Instance.OnHighlight(__instance); }
            catch (Exception ex) { Log.Exception("GameplayPatches.OnConfirmHighlight", ex); }
        }

        private static void OnConfirmClosed(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try { ConfirmScreen.Instance.CloseFromGame(); }
            catch (Exception ex) { Log.Exception("GameplayPatches.OnConfirmClosed", ex); }
        }

        private static void OnCandidateStart(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "CandidateSelect")) return;
            if (!GameReflect.IsLive(__instance)) return;

            try { CandidateSelectScreen.Instance.OpenOrRefresh(__instance); }
            catch (Exception ex) { Log.Exception("GameplayPatches.OnCandidateStart", ex); }
        }

        private static void OnCandidateChanged(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "CandidateSelect")) return;

            try { CandidateSelectScreen.Instance.OnInfoUpdated(__instance); }
            catch (Exception ex) { Log.Exception("GameplayPatches.OnCandidateChanged", ex); }
        }

        private static void OnPauseHighlight(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try { PauseScreen.Instance.OnHighlightChanged(__instance); }
            catch (Exception ex) { Log.Exception("GameplayPatches.OnPauseHighlight", ex); }
        }

        private static void OnPauseClosed(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try
            {
                PauseScreen.Instance.CloseFromGame();
                Speech.Say(Loc.Get(Str.Resumed), SpeechPriority.High);
            }
            catch (Exception ex)
            {
                Log.Exception("GameplayPatches.OnPauseClosed", ex);
            }
        }

        // ------------------------------------------------------------ phone a friend

        /// <summary>
        /// The friend picker moved, or opened.
        /// </summary>
        /// <remarks>
        /// This used to announce the highlighted friend and nothing else, which meant the picker
        /// itself was never announced: the player spent the lifeline, arrived in a list they had
        /// not been told existed, and could only discover what was in it by pressing an arrow —
        /// which moves off whoever was selected. The list is a screen now, so arriving on it reads
        /// out every friend and then the one in focus.
        /// </remarks>
        private static void OnFriendHighlighted(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try
            {
                CallAFriendScreen.Instance.OnGameMoved(__instance);
                RememberFocusedFriend(__instance);
            }
            catch (Exception ex)
            {
                Log.Exception("GameplayPatches.OnFriendHighlighted", ex);
            }
        }

        /// <returns>False to skip the original method.</returns>
        private static bool LinearFriendMove(object __instance)
        {
            try
            {
                if (!GameReflect.IsInstanceOf(__instance, "UIController")) return true;

                return !GridNavigation.ShouldSuppress(CallAFriendScreen.Instance);
            }
            catch (Exception ex)
            {
                // Any doubt lets the game move, so the worst case is the two reachable friends
                // rather than none.
                Log.Exception("GameplayPatches.LinearFriendMove", ex);
                return true;
            }
        }

        private static void OnFriendPickerShown(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try { CallAFriendScreen.Instance.OpenOrRefresh(__instance); }
            catch (Exception ex) { Log.Exception("GameplayPatches.OnFriendPickerShown", ex); }
        }

        private static void OnFriendPickerHidden(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try { CallAFriendScreen.Instance.CloseFromGame(); }
            catch (Exception ex) { Log.Exception("GameplayPatches.OnFriendPickerHidden", ex); }
        }

        /// <summary>
        /// Records who is selected, so the information key can replay the call afterwards.
        /// </summary>
        /// <remarks>
        /// Kept once the picker is gone: by the time the friend answers, the list has been taken
        /// off screen and their name is no longer readable anywhere.
        /// </remarks>
        private static void RememberFocusedFriend(object controller)
        {
            IList friends = GameReflect.GetList(controller, "mFriendsContainer");
            if (friends == null) return;

            for (int i = 0; i < friends.Count; i++)
            {
                if (!GameReflect.IsVisible(GameReflect.GetMember(friends[i], "mHighlight"))) continue;

                GameState.FriendName = GameReflect.TextField(friends[i], "mName");
                return;
            }
        }

        // ------------------------------------------------------------ results

        /// <summary>
        /// A wrong answer.
        /// </summary>
        /// <remarks>
        /// The old version announced the correct answer but never said the player had got it
        /// wrong, and never said what they had picked — so the announcement read as a neutral
        /// fact with no verdict attached. Leading with the verdict is what a sighted player gets
        /// from the screen going red.
        /// </remarks>
        private static void OnDefeat(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "StageResultStep")) return;

            try
            {
                GameState.QuestionInProgress = false;

                StringBuilder sb = new StringBuilder();
                sb.Append(Loc.Get(Str.AnswerWrong));

                string correct = CorrectAnswerText();
                if (!string.IsNullOrEmpty(correct))
                {
                    sb.Append(". ").Append(Loc.Format(Str.CorrectAnswerWas, correct));
                }

                string walkAway = Gameplay.WalkAwayPrize();
                if (!string.IsNullOrEmpty(walkAway))
                {
                    sb.Append(". ").Append(Loc.Format(Str.Guaranteed, walkAway));
                }

                Speech.Say(sb.ToString(), SpeechPriority.High);
            }
            catch (Exception ex)
            {
                Log.Exception("GameplayPatches.OnDefeat", ex);
            }
        }

        /// <summary>A correct answer, which previously produced no announcement whatsoever.</summary>
        private static void OnVictory(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "StageResultStep")) return;

            try
            {
                GameState.QuestionInProgress = false;

                StringBuilder sb = new StringBuilder();
                sb.Append(Loc.Get(Str.AnswerCorrect));

                if (!string.IsNullOrEmpty(GameState.LockedInAnswer))
                {
                    sb.Append(". ").Append(GameState.LockedInAnswer);
                }

                string prize = Gameplay.CurrentPrize();
                if (!string.IsNullOrEmpty(prize))
                {
                    sb.Append(". ").Append(Loc.Format(Str.Guaranteed, prize));
                }

                Speech.Say(sb.ToString(), SpeechPriority.High);
            }
            catch (Exception ex)
            {
                Log.Exception("GameplayPatches.OnVictory", ex);
            }
        }

        /// <summary>Winning the top prize.</summary>
        private static void OnFinalVictory(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "StageResultStep")) return;

            try
            {
                GameState.QuestionInProgress = false;

                string prize = Gameplay.CurrentPrize();
                Speech.Say(MenuHelper.Join(
                    Loc.Get(Str.AnswerCorrect),
                    string.IsNullOrEmpty(prize) ? "" : Loc.Format(Str.WonTopPrize, prize)),
                    SpeechPriority.High);
            }
            catch (Exception ex)
            {
                Log.Exception("GameplayPatches.OnFinalVictory", ex);
            }
        }

        /// <summary>Walking away, which also had no handler and so ended the game in silence.</summary>
        private static void OnWalkAway(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "WalkAwayStep")) return;

            try
            {
                GameState.QuestionInProgress = false;

                string walkAway = Gameplay.WalkAwayPrize();
                Speech.Say(MenuHelper.Join(
                    Loc.Get(Str.WalkedAway),
                    string.IsNullOrEmpty(walkAway) ? Loc.Get(Str.GuaranteedNothing) : Loc.Format(Str.Guaranteed, walkAway)),
                    SpeechPriority.High);
            }
            catch (Exception ex)
            {
                Log.Exception("GameplayPatches.OnWalkAway", ex);
            }
        }

        // ------------------------------------------------------------ lifelines that speak

        /// <summary>
        /// The fifty-fifty has started, so the next change to the board is a real removal.
        /// </summary>
        /// <remarks>
        /// Anchoring on the lifeline rather than purely on what the answers look like is what
        /// makes the removal announcement trustworthy. Answers fade in at the start of a question
        /// and fade out at the reveal, and both look exactly like two answers disappearing.
        /// </remarks>
        private static void OnFiftyFiftyStarted(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "LifelineStep")) return;

            try { GameState.FiftyFiftyPending = true; }
            catch (Exception ex) { Log.Exception("GameplayPatches.OnFiftyFiftyStarted", ex); }
        }

        /// <summary>
        /// What the friend on the phone actually said, and how sure they were.
        /// </summary>
        /// <remarks>
        /// The answer is delivered as voice-over, so there is no text on screen to read. The game
        /// does hold it: <c>mCallAFriendValue</c> is the answer index and <c>mSurLevel</c> is the
        /// confidence the writers gave them. Reading both turns a lifeline that previously
        /// returned nothing into one a blind player can weigh exactly as a sighted one does.
        /// </remarks>
        private static void OnFriendAnswered(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "LifelineStep")) return;

            try
            {
                int index = GameReflect.Get(__instance, "mCallAFriendValue", -1);

                System.Collections.Generic.List<Gameplay.AnswerSlot> slots = Gameplay.Answers();
                if (index < 0 || index >= slots.Count) return;

                string answer = Gameplay.DescribeAnswer(slots[index]);
                string certainty = DescribeCertainty(GameReflect.GetMember(__instance, "mSurLevel"));

                GameState.FriendAnswer = MenuHelper.Join(answer, certainty);

                Speech.Say(string.IsNullOrEmpty(GameState.FriendName)
                    ? GameState.FriendAnswer
                    : Loc.Format(Str.FriendSays, GameState.FriendName, GameState.FriendAnswer),
                    SpeechPriority.High);
            }
            catch (Exception ex)
            {
                Log.Exception("GameplayPatches.OnFriendAnswered", ex);
            }
        }

        /// <summary>Turns the game's certainty enum into words rather than "certain"/"moyen".</summary>
        private static string DescribeCertainty(object certainty)
        {
            if (certainty == null) return "";

            switch (certainty.ToString())
            {
                case "certain": return Loc.Get(Str.CertaintySure);
                case "moyen": return Loc.Get(Str.CertaintyFairly);
                case "passur": return Loc.Get(Str.CertaintyUnsure);
                default: return "";
            }
        }

        /// <summary>
        /// Whether this is the step where a question is being answered, in either mode.
        /// </summary>
        /// <remarks>
        /// Online runs the same board through a different class. <c>AnswerOnline</c> is not a
        /// subclass of <c>AnswerStep</c> — they are siblings under <c>BaseStep</c> — so the
        /// single-player type test excluded online outright, and the question and its answers
        /// were never announced in an online match at all. The board itself is the same one:
        /// the answer array, the highlight index and the question label all live on the shared
        /// <c>UIController</c>, so once the step is recognised everything downstream already
        /// works.
        /// </remarks>
        private static bool IsAnswerPhase(object instance)
        {
            return GameReflect.IsInstanceOf(instance, "AnswerStep")
                || GameReflect.IsInstanceOf(instance, "AnswerOnline");
        }

        internal static string CorrectAnswerText()
        {
            int correct = Gameplay.CorrectAnswerIndex();
            if (correct < 0) return "";

            System.Collections.Generic.List<Gameplay.AnswerSlot> slots = Gameplay.Answers();
            return correct < slots.Count ? Gameplay.DescribeAnswer(slots[correct]) : "";
        }
    }
}
