using System;
using System.Text;

namespace VI_Millionaire
{
    /// <summary>
    /// Hooks for online multiplayer.
    /// </summary>
    /// <remarks>
    /// The previous version had two of these, and neither of them opened anything the player
    /// could not already have missed: a scoreboard that only spoke while the game was moving its
    /// own highlight, and a lobby counter. Everything else about an online match — the countdown,
    /// the question, the verdict, the eliminations, sudden death, being knocked out, the
    /// connection dropping — went unhooked, which is why a logged online attempt contains
    /// twenty-four seconds of silence and then a quit to the menu.
    ///
    /// Online runs on its own step classes, so almost none of the gameplay hooks fire during a
    /// match. The two that matter most are re-pointed at their online twins here rather than
    /// duplicated: <c>AnswerOnline</c> is the same board on the same controller, so the existing
    /// handlers work unchanged once they accept the type.
    /// </remarks>
    internal static class OnlinePatches
    {
        public static void RegisterHooks(HookInstaller install)
        {
            OnlineFacts.Register();

            // ---------------------------------------------------------------- the lobby

            // Anchored on the lobby being shown and hidden, not on its counter updating. The old
            // version opened on the counter, so a lobby that filled before the mod saw an update
            // — or that never updated at all, which is what an empty room does — never announced
            // itself at all.
            install.Postfix("UIController", "OnlineShowLobby", typeof(OnlinePatches), nameof(OnLobbyShown));
            install.Postfix("UIController", "OnlineHideLobby", typeof(OnlinePatches), nameof(OnLobbyHidden));
            install.Postfix("UIController", "OnlineUpdateLobbyPlayerCountText",
                typeof(OnlinePatches), nameof(OnLobbyCountChanged));

            // The three, two, one before the first question.
            install.Postfix("UIController", "OnlineUpdateIntroCountDownText",
                typeof(OnlinePatches), nameof(OnIntroCountdown));

            // ---------------------------------------------------------------- the match

            // The question and its answers. AnswerOnline is a sibling of AnswerStep under
            // BaseStep rather than a subclass of it, so the single-player hook never fired here
            // and an online question was never read out — the largest single gap in the mode.
            install.Postfix("AnswerOnline", "StartStep", typeof(GameplayPatches), nameof(GameplayPatches.OnAnswerPhaseStarted));
            install.Postfix("AnswerOnline", "AnswerSelectionButton", typeof(GameplayPatches), nameof(GameplayPatches.OnAnswerLockedIn));

            // Right, wrong, and what it was — the online results step, likewise a class of its own.
            install.Postfix("StageResultOnline", "SetRightAnswer", typeof(OnlinePatches), nameof(OnRightAnswer));
            install.Postfix("StageResultOnline", "SetWrongAnswer", typeof(OnlinePatches), nameof(OnWrongAnswer));
            install.Postfix("StageResultOnline", "SetSpectatorAnswer", typeof(OnlinePatches), nameof(OnSpectatorAnswer));

            // Sudden death shortens the clock on every remaining question. It is a banner and a
            // sound, so unmodded it is the one rule change in the mode a blind player cannot
            // learn about at all.
            install.Postfix("UIController", "OnlineShowSuddenDeathMessage",
                typeof(OnlinePatches), nameof(OnSuddenDeath));

            // The field thinning out. Low priority and cooled down inside OnlineFlow, because
            // this is context rather than news.
            install.Postfix("UIController", "OnlineUpdatePlayerLostText",
                typeof(OnlinePatches), nameof(OnPlayersLost));

            // Losing the connection. Everything else in a match can be waited out; this cannot,
            // and unmodded it looks exactly like waiting.
            install.Postfix("UIController", "OnlineShowDisconnectedMessage",
                typeof(OnlinePatches), nameof(OnDisconnected));

            // Being knocked out turns the match into something you watch. The legend changing is
            // the game saying so.
            install.Postfix("UIController", "OnlineShowSpectateLegend",
                typeof(OnlinePatches), nameof(OnSpectating));

            // ---------------------------------------------------------------- the standings

            install.Postfix("UIController", "OnlineShowScore", typeof(OnlinePatches), nameof(OnScoreShown));
            install.Postfix("UIController", "OnlineHideScore", typeof(OnlinePatches), nameof(OnScoreHidden));
            install.Postfix("UIController", "OnlineUpdatePlayerScoreTable",
                typeof(OnlinePatches), nameof(OnScoreTableUpdated));
            install.Postfix("UIController", "OnlineMoveSelectedPlayer",
                typeof(OnlinePatches), nameof(OnScoreboardMoved));

            // ---------------------------------------------------------------- around the mode

            // Why online could not be reached. The game draws one of four panels and says nothing.
            install.Postfix("MenuOnlineNotAvailable", "StartStep",
                typeof(OnlinePatches), nameof(OnOnlineUnavailable));

            // The global leaderboard, the third entry in the online menu and previously silent.
            install.Postfix("MenuLeaderboard", "StartStep", typeof(OnlinePatches), nameof(OnLeaderboardStart));
            install.Postfix("MenuLeaderboard", "Succeded", typeof(OnlinePatches), nameof(OnLeaderboardLoaded));
            install.Postfix("MenuLeaderboard", "SetNewPage", typeof(OnlinePatches), nameof(OnLeaderboardLoaded));
            install.Postfix("MenuLeaderboard", "FailToLoad", typeof(OnlinePatches), nameof(OnLeaderboardFailed));
            install.Postfix("MenuLeaderboard", "MoveUp", typeof(OnlinePatches), nameof(OnLeaderboardMoved));
            install.Postfix("MenuLeaderboard", "MoveDown", typeof(OnlinePatches), nameof(OnLeaderboardMoved));
            install.Postfix("MenuLeaderboard", "SetToPlayerPosition", typeof(OnlinePatches), nameof(OnLeaderboardMoved));
            install.Postfix("MenuLeaderboard", "FinishStep", typeof(OnlinePatches), nameof(OnLeaderboardFinished));
        }

        // ------------------------------------------------------------ the lobby

        private static void OnLobbyShown(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try { OnlineLobbyScreen.Instance.OpenOrRefresh(__instance); }
            catch (Exception ex) { Log.Exception("OnlinePatches.OnLobbyShown", ex); }
        }

        private static void OnLobbyHidden(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try { OnlineLobbyScreen.Instance.CloseFromGame(); }
            catch (Exception ex) { Log.Exception("OnlinePatches.OnLobbyHidden", ex); }
        }

        /// <summary>
        /// The lobby's player count changed.
        /// </summary>
        /// <remarks>
        /// The count arrives through <c>__args</c> rather than a named parameter. Harmony binds
        /// named parameters against the game's own signature, so a parameter the game renames
        /// throws at patch time and takes the patch with it; positional access does not care what
        /// the game calls it.
        /// </remarks>
        private static void OnLobbyCountChanged(object __instance, object[] __args)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try
            {
                int count;
                if (!TryReadCount(__args, out count)) return;

                OnlineLobbyScreen.Instance.OnPlayerCountChanged(__instance, count);
            }
            catch (Exception ex)
            {
                Log.Exception("OnlinePatches.OnLobbyCountChanged", ex);
            }
        }

        /// <summary>The countdown to the first question.</summary>
        private static void OnIntroCountdown(object __instance, object[] __args)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try
            {
                int seconds;
                if (!TryReadCount(__args, out seconds)) return;
                if (seconds <= 0) return;

                Speech.Say(Loc.Format(Str.StartingIn, seconds), SpeechPriority.High);
            }
            catch (Exception ex)
            {
                Log.Exception("OnlinePatches.OnIntroCountdown", ex);
            }
        }

        // ------------------------------------------------------------ the match

        /// <summary>Your answer was right.</summary>
        private static void OnRightAnswer(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "StageResultOnline")) return;

            try
            {
                GameState.QuestionInProgress = false;

                Speech.Say(MenuHelper.Join(Loc.Get(Str.AnswerCorrect), GameState.LockedInAnswer),
                    SpeechPriority.High);
            }
            catch (Exception ex)
            {
                Log.Exception("OnlinePatches.OnRightAnswer", ex);
            }
        }

        /// <summary>
        /// Your answer was wrong, which in this mode is also the end of your match.
        /// </summary>
        /// <remarks>
        /// The verdict leads, as it does offline: a sighted player gets it from the screen going
        /// red before they get the answer. Being knocked out is announced separately, from the
        /// flag, because it is the game's decision rather than this step's.
        /// </remarks>
        private static void OnWrongAnswer(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "StageResultOnline")) return;

            try
            {
                GameState.QuestionInProgress = false;

                StringBuilder sb = new StringBuilder();
                sb.Append(Loc.Get(Str.AnswerWrong));

                string correct = GameplayPatches.CorrectAnswerText();
                if (!string.IsNullOrEmpty(correct)) sb.Append(". ").Append(Loc.Format(Str.CorrectAnswerWas, correct));

                Speech.Say(sb.ToString(), SpeechPriority.High);
            }
            catch (Exception ex)
            {
                Log.Exception("OnlinePatches.OnWrongAnswer", ex);
            }
        }

        /// <summary>
        /// A question you watched rather than played, once you are out.
        /// </summary>
        /// <remarks>
        /// Still worth saying. Spectating a hundred-player room is most of the mode's second half,
        /// and without the answer the questions going past are unresolved noise.
        /// </remarks>
        private static void OnSpectatorAnswer(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "StageResultOnline")) return;

            try
            {
                GameState.QuestionInProgress = false;

                string correct = GameplayPatches.CorrectAnswerText();
                if (string.IsNullOrEmpty(correct)) return;

                Speech.Say(Loc.Format(Str.CorrectAnswerWas, correct));
            }
            catch (Exception ex)
            {
                Log.Exception("OnlinePatches.OnSpectatorAnswer", ex);
            }
        }

        private static void OnSuddenDeath(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try { OnlineFlow.AnnounceSuddenDeath(); }
            catch (Exception ex) { Log.Exception("OnlinePatches.OnSuddenDeath", ex); }
        }

        private static void OnPlayersLost(object __instance, object[] __args)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try
            {
                int lost;
                if (!TryReadCount(__args, out lost)) return;

                OnlineFlow.AnnounceEliminations(lost);
            }
            catch (Exception ex)
            {
                Log.Exception("OnlinePatches.OnPlayersLost", ex);
            }
        }

        private static void OnDisconnected(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try { OnlineFlow.AnnounceDisconnected(); }
            catch (Exception ex) { Log.Exception("OnlinePatches.OnDisconnected", ex); }
        }

        private static void OnSpectating(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try { OnlineFlow.AnnounceSpectating(); }
            catch (Exception ex) { Log.Exception("OnlinePatches.OnSpectating", ex); }
        }

        // ------------------------------------------------------------ the standings

        private static void OnScoreShown(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try { OnlineStandingsScreen.Instance.OpenOrRefresh(__instance); }
            catch (Exception ex) { Log.Exception("OnlinePatches.OnScoreShown", ex); }
        }

        private static void OnScoreHidden(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try { OnlineStandingsScreen.Instance.CloseFromGame(); }
            catch (Exception ex) { Log.Exception("OnlinePatches.OnScoreHidden", ex); }
        }

        private static void OnScoreTableUpdated(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try { OnlineStandingsScreen.Instance.RefreshFromGame(__instance); }
            catch (Exception ex) { Log.Exception("OnlinePatches.OnScoreTableUpdated", ex); }
        }

        private static void OnScoreboardMoved(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "UIController")) return;

            try
            {
                if (!ScreenStack.IsOpen(OnlineStandingsScreen.Instance))
                {
                    // Opened from a move only when the game's table is genuinely on screen. This
                    // method is also reached from the match's own navigation handler, and pushing
                    // the standings over a live question because the game nudged a hidden
                    // highlight would take the answer board out from under the player.
                    if (!GameReflect.InvokeResult(__instance, "OnlineScoreActive", false)) return;

                    OnlineStandingsScreen.Instance.OpenOrRefresh(__instance);
                    return;
                }

                OnlineStandingsScreen.Instance.OnGameMoved(__instance);
            }
            catch (Exception ex)
            {
                Log.Exception("OnlinePatches.OnScoreboardMoved", ex);
            }
        }

        // ------------------------------------------------------------ around the mode

        /// <summary>
        /// Online could not be reached, and why.
        /// </summary>
        /// <remarks>
        /// The reason comes from <c>OnlineChecker.mFailState</c> rather than from which of the
        /// four panels the screen enabled. The panels are prefab children that the scene builds
        /// switched on, so which one is visible is not a reliable answer — the same trap that cost
        /// six attempts on the shop's buy prompt. The check's own enum is a fact.
        /// </remarks>
        private static void OnOnlineUnavailable(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "MenuOnlineNotAvailable")) return;

            try
            {
                Speech.Say(MenuHelper.Join(Loc.Get(Str.OnlineUnavailable), UnavailableReason()),
                    SpeechPriority.High);
            }
            catch (Exception ex)
            {
                Log.Exception("OnlinePatches.OnOnlineUnavailable", ex);
            }
        }

        private static string UnavailableReason()
        {
            object checker = GameReflect.GetStatic<object>("OnlineChecker", "sInstance");
            object state = GameReflect.GetMember(checker, "mFailState");
            if (state == null) return "";

            switch (state.ToString())
            {
                case "NO_INTERNET": return Loc.Get(Str.OnlineNoInternet);
                case "TIMEOUT": return Loc.Get(Str.OnlineTimeout);
                case "NONE": return "";

                // The console memberships and OTHER_ERROR. Nothing useful to add on PC beyond
                // saying it was a service problem rather than the player's connection.
                default: return Loc.Get(Str.OnlineOtherError);
            }
        }

        private static void OnLeaderboardStart(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "MenuLeaderboard")) return;

            try { LeaderboardScreen.Instance.OpenOrRefresh(__instance); }
            catch (Exception ex) { Log.Exception("OnlinePatches.OnLeaderboardStart", ex); }
        }

        private static void OnLeaderboardLoaded(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "MenuLeaderboard")) return;

            try { LeaderboardScreen.Instance.OnPageChanged(__instance); }
            catch (Exception ex) { Log.Exception("OnlinePatches.OnLeaderboardLoaded", ex); }
        }

        private static void OnLeaderboardFailed(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "MenuLeaderboard")) return;

            try { LeaderboardScreen.Instance.OnLoadFailed(__instance); }
            catch (Exception ex) { Log.Exception("OnlinePatches.OnLeaderboardFailed", ex); }
        }

        private static void OnLeaderboardMoved(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "MenuLeaderboard")) return;

            try { LeaderboardScreen.Instance.OnGameMoved(__instance); }
            catch (Exception ex) { Log.Exception("OnlinePatches.OnLeaderboardMoved", ex); }
        }

        private static void OnLeaderboardFinished(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "MenuLeaderboard")) return;

            try { LeaderboardScreen.Instance.CloseFromGame(); }
            catch (Exception ex) { Log.Exception("OnlinePatches.OnLeaderboardFinished", ex); }
        }

        // ------------------------------------------------------------ helpers

        /// <summary>
        /// Reads a whole number out of whatever the game passed as its first argument.
        /// </summary>
        /// <remarks>
        /// Several of these methods are named for a *text* field, so the argument may well arrive
        /// pre-formatted as something like "12 / 100". A plain <c>int.TryParse</c> would fail,
        /// leave the count at zero, and a change-guard downstream would then latch on zero and
        /// suppress every later update — the feature would report a wrong number once and go
        /// silent for the rest of the match. Returning false instead means an unreadable argument
        /// is simply ignored.
        /// </remarks>
        private static bool TryReadCount(object[] args, out int count)
        {
            count = 0;
            if (args == null || args.Length == 0 || args[0] == null) return false;

            object value = args[0];

            if (value is int) { count = (int)value; return true; }
            if (value is float) { count = (int)Math.Round((float)value); return true; }

            string text = value.ToString();
            StringBuilder digits = new StringBuilder();

            for (int i = 0; i < text.Length; i++)
            {
                if (char.IsDigit(text[i])) digits.Append(text[i]);
                else if (digits.Length > 0) break;   // take the first run only, so "12 / 100" reads 12
            }

            return digits.Length > 0 && int.TryParse(digits.ToString(), out count);
        }
    }
}
