using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace VI_Millionaire
{
    /// <summary>
    /// The pre-match lobby: how many have joined, how long is left, and who you are.
    /// </summary>
    /// <remarks>
    /// This is the first thing an online player meets and, until now, the longest silence in the
    /// game. The lobby fills over about half a minute, the countdown runs down, and every part of
    /// that is a label with no announcement attached: a logged attempt shows the scene load, then
    /// twenty-four seconds of nothing, then the player quitting to the menu.
    ///
    /// The screen is a list rather than a running commentary. A countdown that reads itself out
    /// every second is unusable, so the numbers sit in a model the player can check whenever they
    /// want, and only the last few seconds are called out.
    /// </remarks>
    public sealed class OnlineLobbyScreen : AccessScreen
    {
        public static readonly OnlineLobbyScreen Instance = new OnlineLobbyScreen();

        /// <summary>Shortest gap between two spoken player-count updates.</summary>
        private const float AnnounceCooldownSeconds = 3f;

        /// <summary>Seconds at which the wait is called out, longest first.</summary>
        private static readonly int[] CountdownThresholds = { 10, 5, 4, 3, 2, 1 };

        private object controller;
        private int lastAnnouncedCount = -1;
        private float lastAnnouncedAt = float.NegativeInfinity;
        private int lastAnnouncedSecond = -1;
        private string lastCountText = "";
        private string lastTimerText = "";

        private OnlineLobbyScreen()
        {
        }

        public override string Name
        {
            get { return Loc.Get(Str.LobbyStatus); }
        }

        /// <summary>
        /// Open only while the match has not started.
        /// </summary>
        /// <remarks>
        /// <c>OnlineHideLobby</c> is not reliably called — a played match shows this screen still
        /// ticking through the first question, announcing "1 seconds left" from the lobby clock
        /// over the top of it. The match state is the fact: once the game leaves LOBBY there is
        /// no lobby, whatever the game did or did not tell the mod.
        /// </remarks>
        public override bool StillValid
        {
            get
            {
                if (!GameReflect.Alive(controller) || !OnlineFlow.Active) return false;

                string state = OnlineFlow.State;
                return state.Length == 0 || state == "IDLE" || state == "LOBBY";
            }
        }

        /// <summary>
        /// The lobby has no cursor of its own — there is nothing in it to select — so the arrows
        /// are free and the mod walks its own list with them.
        /// </summary>
        public override bool OwnsCursor
        {
            get { return true; }
        }

        /// <summary>Escape belongs to the game; it is how the lobby is left.</summary>
        public override bool ClosesOnBack
        {
            get { return false; }
        }

        public override IEnumerable<string> ExtraKeyHelp
        {
            get
            {
                yield return "Up and down read how many players have joined and how long is left";
                yield return "O repeats the lobby status at any time. Escape leaves the lobby";
            }
        }

        public void OpenOrRefresh(object uiController)
        {
            controller = uiController;

            if (ScreenStack.IsOpen(this)) { Refresh(); return; }

            OnlineFlow.LogSnapshot("lobby");
            ScreenStack.Push(this);
        }

        public void CloseFromGame()
        {
            if (!ScreenStack.IsOpen(this)) return;
            ScreenStack.Close(this, announce: false);
        }

        /// <summary>
        /// The player count changed.
        /// </summary>
        /// <remarks>
        /// Both a change guard and a cooldown. The old code had neither and announced on every
        /// call, so a counter the game refreshes per frame said "Players joined: 4" continuously
        /// and nothing else in the lobby could be heard. A lobby genuinely does fill several
        /// times a second, so the guard alone would not have been enough either.
        /// </remarks>
        public void OnPlayerCountChanged(object uiController, int count)
        {
            controller = uiController;
            if (ScreenStack.IsOpen(this)) Refresh();

            if (count == lastAnnouncedCount) return;

            float now;
            try { now = Time.realtimeSinceStartup; }
            catch { now = 0f; }

            if (now - lastAnnouncedAt < AnnounceCooldownSeconds) return;

            lastAnnouncedCount = count;
            lastAnnouncedAt = now;

            Speech.Say(Loc.Format(Str.PlayersJoined, count), SpeechPriority.Low);
        }

        /// <summary>
        /// The countdown to kick-off.
        /// </summary>
        /// <remarks>
        /// Only the last ten seconds, and only on the second they land on. The label updates every
        /// frame; reading it as it changes would mean a number spoken over the top of the previous
        /// number for the whole wait.
        /// </remarks>
        private void OnTimerChanged(object uiController, int seconds)
        {
            controller = uiController;

            if (seconds < 0) { lastAnnouncedSecond = -1; return; }

            // The clock going back up means a new wait started.
            if (seconds > lastAnnouncedSecond && lastAnnouncedSecond >= 0) lastAnnouncedSecond = -1;

            for (int i = 0; i < CountdownThresholds.Length; i++)
            {
                if (seconds != CountdownThresholds[i]) continue;
                if (lastAnnouncedSecond == seconds) return;

                lastAnnouncedSecond = seconds;
                Speech.Say(Loc.Format(Str.TimeRemaining, seconds), SpeechPriority.Low);
                return;
            }
        }

        /// <summary>
        /// Keeps the lobby's two numbers current while it is open.
        /// </summary>
        /// <remarks>
        /// Polled rather than hooked, which is the exception in this mod and worth the sentence.
        /// The game updates the countdown through two overloads of one method — one taking the
        /// seconds, one taking the formatted string — and the patch installer picks between
        /// overloads by argument count alone. Both take one argument, so it would refuse the pair
        /// as ambiguous and the countdown would go unhooked entirely. Two label reads per frame,
        /// only while the lobby is on screen, costs less than the machinery to resolve that.
        /// </remarks>
        public override void Tick()
        {
            if (controller == null) return;

            string count = GameReflect.TextField(controller, "mOnlineLobbyPlayerCountText");
            string timer = GameReflect.TextField(controller, "mOnlineLobbyTimerText");

            if (count == lastCountText && timer == lastTimerText) return;

            lastCountText = count;
            lastTimerText = timer;

            Refresh();
            OnTimerChanged(controller, ParseSeconds(timer));
        }

        /// <summary>
        /// Seconds out of a countdown label, or -1.
        /// </summary>
        /// <remarks>
        /// Handles "28" and "0:28" alike, because which one the game writes depends on which of
        /// the two overloads it called and neither is documented anywhere but the label itself.
        /// </remarks>
        private static int ParseSeconds(string text)
        {
            if (string.IsNullOrEmpty(text)) return -1;

            int minutes = 0;
            int seconds = 0;
            bool sawColon = false;
            bool any = false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];

                if (char.IsDigit(c)) { seconds = seconds * 10 + (c - '0'); any = true; continue; }

                // A colon after the first run of digits means that run was the minutes.
                if (c == ':' && any && !sawColon)
                {
                    minutes = seconds;
                    seconds = 0;
                    sawColon = true;
                    continue;
                }

                if (any) break;
            }

            return any ? minutes * 60 + seconds : -1;
        }

        public override void Rebuild()
        {
            Items.Clear();
            if (controller == null) return;

            string players = GameReflect.TextField(controller, "mOnlineLobbyPlayerCountText");
            if (!string.IsNullOrEmpty(players))
            {
                Items.Add(new AccessItem
                {
                    Label = Loc.Format(Str.Players, players),
                    Tag = "players",
                    GameIndex = 0
                });
            }

            // The game's own sentence, read back untouched. Wrapping it in "{0} seconds left"
            // produced "The game will start in 41 seconds seconds left" and "Connecting to the
            // server seconds left" — this label is not a number, it is a whole status line, and
            // game-authored text is never rephrased by the mod.
            string timer = GameReflect.TextField(controller, "mOnlineLobbyTimerText");
            if (!string.IsNullOrEmpty(timer))
            {
                Items.Add(new AccessItem
                {
                    Label = MenuHelper.Clean(timer),
                    Tag = "timer",
                    GameIndex = 1
                });
            }

            // Your own name in the room, which the game shows nowhere a screen reader can reach
            // and which is the only way to find yourself in the standings later.
            string nickname = LocalName();
            if (!string.IsNullOrEmpty(nickname))
            {
                Items.Add(new AccessItem
                {
                    Label = Loc.Format(Str.YourName, nickname),
                    Tag = "name",
                    GameIndex = 2
                });
            }
        }

        /// <summary>
        /// The name this client is playing under, or blank.
        /// </summary>
        /// <remarks>
        /// The nickname field first, then the player table. Not <c>GetLocalPlayer</c>, which was
        /// the obvious call and throws: in a played lobby it raised a
        /// <c>TargetInvocationException</c> before the local player had been registered, and the
        /// line went missing for the whole wait. Walking the table for the one entry that says it
        /// is local cannot throw and answers from the same moment the table exists.
        /// </remarks>
        private static string LocalName()
        {
            string nickname = GameReflect.Get(OnlineFlow.Lobby, "mNickName", "");
            if (!string.IsNullOrEmpty(nickname)) return nickname;

            List<object> players = OnlineFlow.PlayerObjects();
            for (int i = 0; i < players.Count; i++)
            {
                if (!GameReflect.Get(players[i], "mLocalPlayer", false)) continue;
                return GameReflect.Get(players[i], "mDisplayedName", "");
            }

            return "";
        }

        /// <summary>
        /// "Lobby. Waiting for players. Players 4. 28 seconds left."
        /// </summary>
        /// <remarks>
        /// Everything at once on arrival, because the lobby is a waiting room: the player wants
        /// the whole picture the moment they land in it, not one line at a time.
        /// </remarks>
        protected override void AnnounceOpen()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(MenuHelper.Join(Name, Loc.Get(Str.WaitingForPlayers)));

            for (int i = 0; i < Items.Count; i++)
            {
                sb.Append(". ").Append(Items[i].Label);
            }

            Speech.Say(sb.ToString(), SpeechPriority.High);
        }

        public override void AnnounceContext()
        {
            Refresh();
            AnnounceOpen();
        }

        /// <summary>Nothing to push down: the game has no cursor here to move.</summary>
        protected override void ApplySelection(int index)
        {
        }

        protected override void OnReset()
        {
            controller = null;
            lastAnnouncedCount = -1;
            lastAnnouncedAt = float.NegativeInfinity;
            lastAnnouncedSecond = -1;
            lastCountText = "";
            lastTimerText = "";
        }
    }

    /// <summary>
    /// The standings, as a list the player can actually walk.
    /// </summary>
    /// <remarks>
    /// The old version could only echo whichever player the game had highlighted, so there was no
    /// way to survey the field — you learned about one opponent at a time, in whatever order the
    /// game's cursor happened to visit them, and only while it was moving. Worse, it built its
    /// list out of the raw player dictionary, which has no order at all, so the rank it announced
    /// beside a name was the position of that name in a hash table.
    ///
    /// It also spoke German to everyone. "Rang 5 von 99", "Eliminiert: 12" and "Online Status
    /// Fehler" were hard-coded in one file while every other screen in the mod was English.
    ///
    /// Now it is built from <see cref="OnlineFlow.Standings"/> — the game's own rendered table
    /// where there is one — and it can be opened on demand with S rather than only when the game
    /// decides to move something.
    /// </remarks>
    public sealed class OnlineStandingsScreen : AccessScreen
    {
        public static readonly OnlineStandingsScreen Instance = new OnlineStandingsScreen();

        /// <summary>Shortest gap between two rebuilds driven by the game.</summary>
        private const float RefreshCooldownSeconds = 0.5f;

        private object controller;
        private float lastRefreshAt = float.NegativeInfinity;

        /// <summary>Where the player's own row landed in the last rebuild, or -1.</summary>
        private int localIndex = -1;

        private OnlineStandingsScreen()
        {
        }

        public override string Name
        {
            get { return Loc.Get(Str.OnlineStandings); }
        }

        public override bool StillValid
        {
            get { return OnlineFlow.Active; }
        }

        /// <summary>
        /// Owned only while the game is not drawing the table itself.
        /// </summary>
        /// <remarks>
        /// This screen is reached two ways and they need opposite answers. When the game puts its
        /// scoreboard up it navigates it with the arrows, and a mod cursor that also stepped would
        /// move twice per keypress — so there, mirror. When the player opens the standings with S
        /// in the middle of a question, the table is not on screen, nothing is reading the arrows,
        /// and the mod walks its own snapshot.
        /// </remarks>
        public override bool OwnsCursor
        {
            get { return !GameTableShowing(); }
        }

        /// <summary>Backspace closes the mod's own view; while the game owns the table, Escape is its own.</summary>
        public override bool ClosesOnBack
        {
            get { return !GameTableShowing(); }
        }

        public override IEnumerable<string> ExtraKeyHelp
        {
            get
            {
                yield return "Up and down walk the standings. Home and End jump to first and last";
                yield return "S opens and closes the standings. U your own rank and how many are left";
            }
        }

        private static bool GameTableShowing()
        {
            return GameReflect.InvokeResult(Gameplay.Controller, "OnlineScoreActive", false);
        }

        public void OpenOrRefresh(object uiController)
        {
            if (uiController != null) controller = uiController;

            if (ScreenStack.IsOpen(this)) { Refresh(); return; }

            OnlineFlow.LogSnapshot("standings");
            ScreenStack.Push(this);
        }

        /// <summary>Opened by the player rather than by the game. Says so when there is nothing to show.</summary>
        public void Toggle()
        {
            if (ScreenStack.IsOpen(this))
            {
                ScreenStack.Close(this);
                return;
            }

            if (!OnlineFlow.Active)
            {
                Speech.Say(Loc.Get(Str.NoLobbyInfo), SpeechPriority.High);
                return;
            }

            OpenOrRefresh(Gameplay.Controller);
        }

        public void CloseFromGame()
        {
            if (!ScreenStack.IsOpen(this)) return;
            ScreenStack.Close(this, announce: false);
        }

        /// <summary>
        /// Rebuilds from the game's data, but not more than twice a second.
        /// </summary>
        /// <remarks>
        /// The game re-publishes the whole score table as each client's result arrives, which in
        /// a hundred-player room is a burst of calls in a single frame. A rebuild reads five
        /// fields off every row, so answering every call would mean five hundred reflection
        /// lookups a frame for a list nobody can read that fast.
        /// </remarks>
        public void RefreshFromGame(object uiController)
        {
            if (uiController != null) controller = uiController;
            if (!ScreenStack.IsOpen(this)) return;

            float now;
            try { now = Time.realtimeSinceStartup; }
            catch { now = 0f; }

            if (now - lastRefreshAt < RefreshCooldownSeconds) return;
            lastRefreshAt = now;

            Refresh();
        }

        /// <summary>
        /// Follows the game's own highlight.
        /// </summary>
        /// <remarks>
        /// By index where the game exposes one — <c>mOnlineScoreHighlightPosition</c> is the row
        /// it has lit, and matching on that is exact. The name match behind it is for the case
        /// where that field is not where the highlight lives: the game hands back the highlighted
        /// player object, and a displayed name is enough to find the row again.
        /// </remarks>
        public void OnGameMoved(object uiController)
        {
            if (uiController != null) controller = uiController;
            if (!ScreenStack.IsOpen(this)) return;

            RefreshFromGame(uiController);

            int highlighted = GameReflect.Get(controller, "mOnlineScoreHighlightPosition", -1);
            if (highlighted >= 0 && highlighted < Items.Count)
            {
                FollowGameIndex(highlighted);
                return;
            }

            object player = GameReflect.InvokeResult<object>(controller, "GetCurrentHilightedPlayer", null);
            string name = GameReflect.Get(player, "mDisplayedName", "");
            if (string.IsNullOrEmpty(name)) return;

            for (int i = 0; i < Items.Count; i++)
            {
                if (!string.Equals(Items[i].Tag as string, name, StringComparison.Ordinal)) continue;
                FollowGameIndex(Items[i].GameIndex);
                return;
            }
        }

        public override void Rebuild()
        {
            Items.Clear();
            localIndex = -1;

            List<OnlineFlow.Standing> rows = OnlineFlow.Standings();

            for (int i = 0; i < rows.Count; i++)
            {
                OnlineFlow.Standing row = rows[i];
                if (row.IsLocal) localIndex = i;

                Items.Add(new AccessItem
                {
                    Label = OnlineFlow.Describe(row),

                    // Tagged by name so the cursor stays on the same player across a refresh.
                    // Ranks change every question; that is the whole point of the screen, and a
                    // cursor tagged by rank would slide up the table as people are knocked out.
                    Tag = row.Name,
                    GameIndex = i
                });
            }
        }

        /// <summary>
        /// Opens on the player themselves, which is the row they came to read.
        /// </summary>
        /// <remarks>
        /// Their own row ahead of the game's highlight index, which is the opposite of the first
        /// attempt and for a reason a played match made plain: the game had highlighted position
        /// 10 in a table the mod had built with twelve rows, and the row that landed under the
        /// cursor belonged to somebody else. Two numbering schemes that agree most of the time are
        /// worse than one that is always the mod's own. The game's index is still the fallback,
        /// because in mirror mode it is the only thing there is.
        /// </remarks>
        protected override int DefaultStartIndex()
        {
            if (localIndex >= 0 && localIndex < Items.Count) return localIndex;

            int highlighted = GameReflect.Get(controller, "mOnlineScoreHighlightPosition", -1);
            if (highlighted >= 0 && highlighted < Items.Count) return highlighted;

            return 0;
        }

        protected override void AnnounceOpen()
        {
            if (Count == 0)
            {
                Speech.Say(MenuHelper.Join(Name, Loc.Get(Str.NoLobbyInfo)), SpeechPriority.High);
                return;
            }

            // Once per frame, shared with the elimination announcement. Being knocked out opens
            // the game's own score table in the same frame, and a played match glued the two
            // together into one utterance carrying the same rank, score and counts twice over.
            // Opened by the player in any other frame, this still answers in full.
            Speech.Say(MenuHelper.Join(Name, OnlineFlow.RankSummaryOnce(), DescribeCurrent()),
                SpeechPriority.High);
        }

        public override void AnnounceContext()
        {
            Refresh();
            AnnounceOpen();
        }

        /// <summary>
        /// Nothing is written back.
        /// </summary>
        /// <remarks>
        /// The game moves its scoreboard highlight with a scroll animation, and its row index is
        /// only half of that state — writing the index without driving the scroll would leave the
        /// highlight on a row nobody can see. In mirror mode the game is doing the moving anyway;
        /// in owned mode its table is not on screen. Either way there is nothing here worth
        /// desynchronising.
        /// </remarks>
        protected override void ApplySelection(int index)
        {
        }

        protected override void OnReset()
        {
            controller = null;
            lastRefreshAt = float.NegativeInfinity;
            localIndex = -1;
        }
    }

    /// <summary>
    /// The online hotkeys, and the answers behind them.
    /// </summary>
    public static class OnlineFacts
    {
        /// <summary>Registers the O, U and S keys with the router.</summary>
        public static void Register()
        {
            AccessRouter.ContextHandlers.Add(Handle);
        }

        public static void Tick()
        {
            OnlineFlow.Tick();
        }

        public static void Reset()
        {
            OnlineFlow.Reset();
        }

        private static bool Handle(AccessKey key)
        {
            if (!key.Plain) return false;

            AccessScreen top = ScreenStack.Top;

            // S closes the standings from inside them, ahead of the type-to-search guard below.
            // A room of a hundred players is easily long enough for the search to claim every
            // letter, and a key that opens a screen and then stops working inside it is worse
            // than one letter lost from the search.
            if (key.Code == KeyCode.S && top == OnlineStandingsScreen.Instance)
            {
                OnlineStandingsScreen.Instance.Toggle();
                return true;
            }

            if (key.IsLetterOrDigit && top != null && top.SupportsTypeahead) return false;

            if (key.Code == KeyCode.O) { AnnounceLobby(); return true; }
            if (key.Code == KeyCode.U) { AnnounceRank(); return true; }
            if (key.Code == KeyCode.S) { OnlineStandingsScreen.Instance.Toggle(); return true; }

            return false;
        }

        /// <summary>Players in the lobby and time left. Says so plainly when there is no lobby.</summary>
        public static void AnnounceLobby()
        {
            try
            {
                object controller = Gameplay.Controller;

                if (controller == null || !OnlineFlow.Active)
                {
                    Speech.Say(Loc.Get(Str.NoLobbyInfo), SpeechPriority.High);
                    return;
                }

                string players = GameReflect.TextField(controller, "mOnlineLobbyPlayerCountText");
                string timer = GameReflect.TextField(controller, "mOnlineLobbyTimerText");

                // The timer label is the game's own status sentence, not a number — see Rebuild.
                string message = MenuHelper.Join(
                    string.IsNullOrEmpty(players) ? "" : Loc.Format(Str.Players, players),
                    MenuHelper.Clean(timer));

                // Out of the lobby and into the match, the counter is what is left to report.
                if (string.IsNullOrEmpty(message)) message = OnlineFlow.RankSummary();

                Speech.Say(string.IsNullOrEmpty(message) ? Loc.Get(Str.NoLobbyInfo) : message,
                    SpeechPriority.High);
            }
            catch (Exception ex)
            {
                Log.Exception("OnlineFacts.AnnounceLobby", ex);
                Speech.Say(Loc.Get(Str.NoLobbyInfo), SpeechPriority.High);
            }
        }

        /// <summary>Your rank and score, and how many are out and still in.</summary>
        public static void AnnounceRank()
        {
            try
            {
                string summary = OnlineFlow.RankSummary();
                Speech.Say(string.IsNullOrEmpty(summary) ? Loc.Get(Str.NoLobbyInfo) : summary,
                    SpeechPriority.High);
            }
            catch (Exception ex)
            {
                Log.Exception("OnlineFacts.AnnounceRank", ex);
                Speech.Say(Loc.Get(Str.NoLobbyInfo), SpeechPriority.High);
            }
        }
    }
}
