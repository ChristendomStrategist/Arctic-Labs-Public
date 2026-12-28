using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;

namespace VI_Millionaire
{
    /// <summary>
    /// The state of an online match: who is playing, who is out, and where you stand.
    /// </summary>
    /// <remarks>
    /// Online is a hundred-player elimination race, and almost none of it is visible from the
    /// surfaces the single-player screens read. It runs on its own step classes —
    /// <c>AnswerOnline</c>, <c>StageResultOnline</c>, <c>ScoreOnline</c> — so none of the
    /// gameplay hooks fire, and everything that tells a sighted player where they are is a label
    /// that appears and vanishes with no callback attached: the player counter, the eliminated
    /// ticker, the sudden-death banner, the scrolling scoreboard.
    ///
    /// A log of a real attempt shows what that costs. The player chose online, the lobby scene
    /// loaded, and the mod said nothing at all for the twenty-four seconds before they gave up
    /// and quit to the menu.
    ///
    /// This is the single place the match is read from. Every accessor is frame-cached and
    /// non-throwing, because <see cref="Tick"/> runs from the per-frame postfix on the game's
    /// own update.
    /// </remarks>
    public static class OnlineFlow
    {
        /// <summary>One row of the standings.</summary>
        public struct Standing
        {
            /// <summary>One-based, as the game numbers it.</summary>
            public int Rank;

            public string Name;

            /// <summary>The score as the game formatted it, so separators match the locale.</summary>
            public string Score;

            /// <summary>How far up the pyramid this player got, blank when the game does not say.</summary>
            public string Level;

            public bool IsLocal;
            public bool IsOut;
        }

        /// <summary>Shortest gap between two spoken elimination updates.</summary>
        private const float EliminationCooldownSeconds = 4f;

        private static object cachedGame;
        private static int cachedGameFrame = -1;

        private static string lastState = "";
        private static bool lastLost;
        private static bool lastWon;
        private static bool lastGameFinished;
        private static bool suddenDeathAnnounced;
        private static bool disconnectAnnounced;
        private static bool spectatingAnnounced;
        private static int lastEliminated = -1;
        private static float lastEliminatedAt = float.NegativeInfinity;
        private static int summaryFrame = -1;

        // ------------------------------------------------------------ the objects

        /// <summary>
        /// The live <c>OnlineGameplay</c>, or null outside an online match.
        /// </summary>
        /// <remarks>
        /// From its own static instance rather than a scene scan, and cached on having looked
        /// this frame rather than on having found something — in every menu the honest answer is
        /// null, and a cache keyed on the value would pay for a full scene scan on every call for
        /// the whole time the player is not online.
        /// </remarks>
        public static object Game
        {
            get
            {
                int frame;
                try { frame = UnityEngine.Time.frameCount; }
                catch { frame = -1; }

                if (frame == cachedGameFrame) return cachedGame;
                cachedGameFrame = frame;

                object instance = GameReflect.GetStatic<object>("OnlineGameplay", "sInstance");
                if (!GameReflect.Alive(instance)) instance = GameReflect.FindActive("OnlineGameplay");

                cachedGame = GameReflect.Alive(instance) ? instance : null;
                return cachedGame;
            }
        }

        /// <summary>The Photon lobby, which owns the player table.</summary>
        public static object Lobby
        {
            get { return GameReflect.GetMember(Game, "mOnlineLobby"); }
        }

        /// <summary>
        /// Whether an online match is what the player is currently in.
        /// </summary>
        /// <remarks>
        /// Two tests, because they answer at different times. <c>mIsOnlineMode</c> is set on the
        /// UI controller for the whole online scene including the lobby, where
        /// <c>OnlineGameplay</c> may not have woken yet; the object being alive covers the frames
        /// around a scene change where the controller has not been found.
        /// </remarks>
        public static bool Active
        {
            get
            {
                if (GameReflect.Get(Gameplay.Controller, "mIsOnlineMode", false)) return true;
                return Game != null;
            }
        }

        // ------------------------------------------------------------ the numbers

        /// <summary>The match state as the game names it — LOBBY, QUESTION, SCORE — or blank.</summary>
        public static string State
        {
            get
            {
                object value = GameReflect.GetMember(Game, "mGameState");
                return value == null ? "" : value.ToString();
            }
        }

        public static bool SuddenDeath
        {
            get { return GameReflect.Get(Game, "mSuddenDeath", false); }
        }

        public static bool Lost
        {
            get { return GameReflect.Get(Game, "mLost", false); }
        }

        public static bool Won
        {
            get { return GameReflect.Get(Game, "mWon", false); }
        }

        public static bool Finished
        {
            get { return GameReflect.Get(Game, "mGameFinished", false); }
        }

        /// <summary>
        /// Everyone who joined the room, which is what a rank is out of.
        /// </summary>
        /// <remarks>
        /// Not <c>mPlayerCount</c>, which a played match proves is the number still in: it ran
        /// 24, 23, 21, 21, 18 across five questions while the room never grew. Pairing it with
        /// <c>mCurrentPos</c> produced "Rank 19 of 18" at the moment the player was knocked out —
        /// a rank outside its own field, which tells the player nothing except that the mod is
        /// wrong. The player table is the room, and 19 of 24 with 18 still playing is a set of
        /// numbers that agree with each other.
        /// </remarks>
        public static int Total
        {
            get
            {
                int room = PlayerTableCount();
                if (room > 0) return room;

                // Before the table is readable, the count of players still in is the closest
                // honest answer — at that point in a match nobody is out yet anyway.
                int still = StillPlaying;
                return still > 0 ? still : 0;
            }
        }

        /// <summary>Your position, one-based, or -1 when the game has not placed you yet.</summary>
        public static int Rank
        {
            get { return GameReflect.Get(Game, "mCurrentPos", -1); }
        }

        /// <summary>Your score, or -1.</summary>
        public static int Score
        {
            get { return GameReflect.Get(Game, "mCurrentPlayerScore", -1); }
        }

        /// <summary>Players still in the match, or -1. This is what <c>mPlayerCount</c> tracks.</summary>
        public static int StillPlaying
        {
            get { return GameReflect.Get(Game, "mPlayerCount", -1); }
        }

        /// <summary>
        /// How many players are out, or -1 when that cannot be determined.
        /// </summary>
        /// <remarks>
        /// Derived from the room minus the survivors rather than asked of the game.
        /// <c>OnlineGetPlayersLost</c> looks like the right question and is not: a played match
        /// has it returning 1 in an empty lobby where nobody had lost, and 24 out of 24 on the
        /// first question, which would have told the player everyone was already eliminated. The
        /// subtraction only uses numbers that were consistent across every sample.
        /// </remarks>
        public static int Eliminated
        {
            get
            {
                int room = Total;
                int still = StillPlaying;
                if (room > 0 && still >= 0 && room >= still) return room - still;

                return CountEliminated();
            }
        }

        /// <summary>
        /// "Rank 5 of 99. Score 4200. 12 out, 87 still playing." Anything unknown is left out.
        /// </summary>
        public static string RankSummary()
        {
            if (Game == null) return "";

            StringBuilder sb = new StringBuilder();

            int total = Total;
            int rank = Rank;

            if (rank > 0 && total > 0) sb.Append(Loc.Format(Str.Rank, rank, total));
            else if (total > 0) sb.Append(Loc.Format(Str.Players, total));

            int score = Score;
            if (score >= 0)
            {
                if (sb.Length > 0) sb.Append(". ");
                sb.Append(Loc.Format(Str.OnlineScore, score));
            }

            int eliminated = Eliminated;
            int still = StillPlaying;
            if (eliminated >= 0 && still >= 0)
            {
                if (sb.Length > 0) sb.Append(". ");
                sb.Append(EliminationSummary(eliminated, still));
            }

            if (SuddenDeath)
            {
                if (sb.Length > 0) sb.Append(". ");
                sb.Append(Loc.Get(Str.SuddenDeathShort));
            }

            return sb.ToString();
        }

        // ------------------------------------------------------------ the standings

        /// <summary>
        /// The scoreboard, in the order the game ranks it.
        /// </summary>
        /// <remarks>
        /// Three sources, tried in order, because they answer at different moments and none of
        /// them covers the whole match.
        ///
        /// The rendered table first: <c>UIController.mOnlineLineScores</c> is the array of rows a
        /// sighted player is looking at, each carrying rank, name, tier and score already
        /// formatted in the player's own language. Reading that is the only way the mod can
        /// promise it is saying what is on the screen.
        ///
        /// <c>GetSortedPlayers</c> second, which is the same data before it is drawn — right
        /// during the lobby and between questions, when the table is hidden and its rows still
        /// hold whatever was in them last.
        ///
        /// The raw player dictionary last. That was the previous version's only source, and it is
        /// why the old scoreboard could not be trusted: a dictionary has no order, so "rank 3"
        /// meant the third thing the hash table happened to hand back. Sorted by score here, so
        /// the fallback is at least honest about what it is.
        /// </remarks>
        public static List<Standing> Standings()
        {
            List<Standing> rows = FromLineScores();
            if (rows.Count > 0) { LastSource = "lineScores"; return rows; }

            rows = FromSortedPlayers();
            if (rows.Count > 0) { LastSource = "sortedPlayers"; return rows; }

            rows = FromPlayerTable();
            LastSource = rows.Count > 0 ? "playerTable" : "none";
            return rows;
        }

        /// <summary>Which of the three sources answered last, for the diagnostic line.</summary>
        public static string LastSource = "none";

        /// <summary>
        /// Writes out what the mod can actually see of the match, once per screen visit.
        /// </summary>
        /// <remarks>
        /// Online cannot be tested from a development machine: it wants a live room of real
        /// players, so everything in this file is written against the game's metadata and
        /// confirmed by the next match somebody plays. This line is what confirms it. It names
        /// which of the three standings sources answered, how many rows came back and what the
        /// first of them look like, so a wrong table is one log line away from being diagnosed
        /// instead of another round of guessing — the same discipline that settled quick mode and
        /// the friend picker.
        /// </remarks>
        public static void LogSnapshot(string where)
        {
            if (!AccessSettings.VerboseLogging) return;

            try
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("[online] ").Append(where)
                  .Append(" active=").Append(Active)
                  .Append(" state='").Append(State).Append('\'')
                  .Append(" game=").Append(Game != null)
                  .Append(" lobby=").Append(Lobby != null)
                  .Append(" total=").Append(Total)
                  .Append(" rank=").Append(Rank)
                  .Append(" score=").Append(Score)
                  .Append(" out=").Append(Eliminated)
                  .Append(" sudden=").Append(SuddenDeath);

                List<Standing> rows = Standings();
                sb.Append(" source=").Append(LastSource).Append(" rows=").Append(rows.Count);

                for (int i = 0; i < rows.Count && i < 3; i++)
                {
                    sb.Append(" [").Append(i).Append("]'").Append(Describe(rows[i])).Append('\'');
                }

                Log.Speech(sb.ToString());
            }
            catch (Exception ex)
            {
                Log.Exception("OnlineFlow.LogSnapshot", ex);
            }
        }

        /// <summary>"3. Marie: 4,200. Question 7. You" — everything known about one row.</summary>
        public static string Describe(Standing row)
        {
            StringBuilder sb = new StringBuilder();

            if (row.Rank > 0) sb.Append(row.Rank).Append(". ");
            sb.Append(string.IsNullOrEmpty(row.Name) ? Loc.Get(Str.Unavailable) : row.Name);

            if (!string.IsNullOrEmpty(row.Score)) sb.Append(": ").Append(row.Score);
            if (!string.IsNullOrEmpty(row.Level)) sb.Append(". ").Append(row.Level);

            if (row.IsLocal) sb.Append(". ").Append(Loc.Get(Str.ThatsYou));
            if (row.IsOut) sb.Append(". ").Append(Loc.Get(Str.PlayerOut));

            return sb.ToString();
        }

        /// <summary>Rows built from the table the game has drawn.</summary>
        private static List<Standing> FromLineScores()
        {
            List<Standing> rows = new List<Standing>();

            try
            {
                IList lines = GameReflect.GetList(Gameplay.Controller, "mOnlineLineScores");
                if (lines == null) return rows;

                for (int i = 0; i < lines.Count; i++)
                {
                    object line = lines[i];
                    if (line == null) continue;

                    // The table is a pool of a hundred rows, and the ones past the end of the
                    // field are not blank — they hold the prefab's design-time placeholder, which
                    // a played match shows as "SUPER LONG NOM DE JOUEUR..." on 100 000 000
                    // points. Filtering on an empty label let all of them through: the lobby
                    // standings were a hundred identical fictional players, and in a match of
                    // twenty-four the player's own row announced itself as "19 of 100".
                    //
                    // A row backed by no player object is not a player. That is the test, and it
                    // costs nothing when it is wrong — an empty table simply falls through to the
                    // sorted player list below, which holds the same data.
                    object player = GameReflect.GetMember(line, "mPlayer");
                    bool local = GameReflect.Get(line, "mLocalPlayer", false)
                                 || GameReflect.Get(player, "mLocalPlayer", false);

                    // The player's own row does not carry a player object — a played match of
                    // thirteen produced twelve rows, and the one missing was always theirs: at
                    // rank 3 the table read 1, 2, 4; at rank 2 it read 1, 3, 4. Requiring the
                    // object alone therefore deleted the one row the screen exists to find, and
                    // opening the standings on elimination described a stranger's rank as where
                    // they had finished. The local flag stands in for it, and only one row can
                    // carry that, so the placeholders stay out.
                    if (!GameReflect.Alive(player) && !local) continue;

                    string name = GameReflect.TextField(line, "mPlayerName");
                    if (string.IsNullOrEmpty(name)) name = GameReflect.Get(player, "mDisplayedName", "");
                    if (string.IsNullOrEmpty(name)) continue;

                    rows.Add(new Standing
                    {
                        Rank = ParseRank(GameReflect.TextField(line, "mRank"), rows.Count + 1),
                        Name = name,
                        Score = GameReflect.TextField(line, "mScore"),
                        Level = DescribeLevel(GameReflect.TextField(line, "mPalier")),
                        IsLocal = local,

                        // With no player object on your own row, your own elimination has to come
                        // from the match rather than from the table.
                        IsOut = GameReflect.Get(player, "mLost", false) || (local && Lost)
                    });
                }
            }
            catch (Exception ex)
            {
                Log.Exception("OnlineFlow.FromLineScores", ex);
            }

            return rows;
        }

        /// <summary>Rows built from the game's own ranking of the player objects.</summary>
        private static List<Standing> FromSortedPlayers()
        {
            List<Standing> rows = new List<Standing>();

            try
            {
                IList sorted = GameReflect.InvokeResult<object>(Game, "GetSortedPlayers", null) as IList;
                if (sorted == null) return rows;

                for (int i = 0; i < sorted.Count; i++)
                {
                    Standing row;
                    if (!FromPlayer(sorted[i], i + 1, out row)) continue;
                    rows.Add(row);
                }
            }
            catch (Exception ex)
            {
                Log.Exception("OnlineFlow.FromSortedPlayers", ex);
            }

            return rows;
        }

        /// <summary>Rows from the raw player table, ordered by score for want of anything better.</summary>
        private static List<Standing> FromPlayerTable()
        {
            List<Standing> rows = new List<Standing>();

            try
            {
                List<object> players = PlayerObjects();
                players.Sort(delegate (object a, object b)
                {
                    return GameReflect.Get(b, "mScore", 0).CompareTo(GameReflect.Get(a, "mScore", 0));
                });

                for (int i = 0; i < players.Count; i++)
                {
                    Standing row;
                    if (!FromPlayer(players[i], i + 1, out row)) continue;
                    rows.Add(row);
                }
            }
            catch (Exception ex)
            {
                Log.Exception("OnlineFlow.FromPlayerTable", ex);
            }

            return rows;
        }

        private static bool FromPlayer(object player, int rank, out Standing row)
        {
            row = new Standing();
            if (player == null) return false;

            string name = GameReflect.Get(player, "mDisplayedName", "");
            if (string.IsNullOrEmpty(name)) return false;

            int level = GameReflect.Get(player, "mReachedPyramidIndex", -1);

            row.Rank = rank;
            row.Name = name;
            row.Score = GameReflect.Get(player, "mScore", 0).ToString();
            row.Level = level >= 0 ? Loc.Format(Str.QuestionNumber, level + 1) : "";
            row.IsLocal = GameReflect.Get(player, "mLocalPlayer", false);
            row.IsOut = GameReflect.Get(player, "mLost", false);
            return true;
        }

        /// <summary>Every player object the lobby knows about, or an empty list.</summary>
        public static List<object> PlayerObjects()
        {
            List<object> players = new List<object>();

            try
            {
                IDictionary map = GameReflect.GetMember(Lobby, "mOnlinePlayers") as IDictionary;
                if (map == null) return players;

                foreach (object player in map.Values)
                {
                    if (player != null) players.Add(player);
                }
            }
            catch (Exception ex)
            {
                Log.Exception("OnlineFlow.PlayerObjects", ex);
            }

            return players;
        }

        /// <summary>
        /// The tier a player reached, said as a question number.
        /// </summary>
        /// <remarks>
        /// The game's own label is the bare digit, so a standings row read out as
        /// "1. mScarlett: 57 066. 4" ended on a number with nothing to attach it to. Anything
        /// that is not a plain number is passed through untouched — it is the game's text and the
        /// mod does not translate those.
        /// </remarks>
        private static string DescribeLevel(string palier)
        {
            if (string.IsNullOrEmpty(palier)) return "";

            string trimmed = palier.Trim();
            for (int i = 0; i < trimmed.Length; i++)
            {
                if (!char.IsDigit(trimmed[i])) return trimmed;
            }

            // The column counts questions answered, so it is zero for the whole first question and
            // every row read "Question 0". Nobody has reached a question nought.
            if (trimmed.TrimStart('0').Length == 0) return "";

            return Loc.Format(Str.QuestionNumber, trimmed);
        }

        /// <summary>How many players the room holds, or -1. Counted without building a list.</summary>
        private static int PlayerTableCount()
        {
            try
            {
                IDictionary map = GameReflect.GetMember(Lobby, "mOnlinePlayers") as IDictionary;
                return map == null ? -1 : map.Count;
            }
            catch (Exception ex)
            {
                Log.Exception("OnlineFlow.PlayerTableCount", ex);
                return -1;
            }
        }

        /// <returns>How many players are out, or -1 when the table cannot be read.</returns>
        private static int CountEliminated()
        {
            try
            {
                IDictionary map = GameReflect.GetMember(Lobby, "mOnlinePlayers") as IDictionary;
                if (map == null) return -1;

                int lost = 0;
                bool sawFlag = false;

                foreach (object player in map.Values)
                {
                    object flag = GameReflect.GetMember(player, "mLost");
                    if (!(flag is bool)) continue;

                    sawFlag = true;
                    if ((bool)flag) lost++;
                }

                return sawFlag ? lost : -1;
            }
            catch (Exception ex)
            {
                Log.Exception("OnlineFlow.CountEliminated", ex);
                return -1;
            }
        }

        /// <summary>"12 eliminated. 87 still playing."</summary>
        private static string EliminationSummary(int eliminated, int remaining)
        {
            return MenuHelper.Join(Loc.Format(Str.Eliminated, eliminated),
                                   Loc.Format(Str.Remaining, remaining));
        }

        /// <summary>The leading digits of a rank label, or the position we would have guessed.</summary>
        private static int ParseRank(string text, int fallback)
        {
            if (string.IsNullOrEmpty(text)) return fallback;

            int value = 0;
            bool any = false;

            for (int i = 0; i < text.Length; i++)
            {
                if (char.IsDigit(text[i])) { value = value * 10 + (text[i] - '0'); any = true; }
                else if (any) break;
            }

            return any ? value : fallback;
        }

        // ------------------------------------------------------------ the watcher

        /// <summary>
        /// Announces what the match does without being asked.
        /// </summary>
        /// <remarks>
        /// Called from the frame pump. Everything here is edge-triggered against the previous
        /// frame, and the one number that can change several times a second — how many players
        /// are left — carries a cooldown as well, because in a hundred-player room a change guard
        /// alone is not enough to keep it from talking over the question.
        /// </remarks>
        public static void Tick()
        {
            try
            {
                if (Game == null)
                {
                    if (lastState.Length > 0) Reset();
                    return;
                }

                WatchState();
                WatchSuddenDeath();
                WatchOutcome();
            }
            catch (Exception ex)
            {
                Log.Exception("OnlineFlow.Tick", ex);
            }
        }

        public static void Reset()
        {
            lastState = "";
            lastLost = false;
            lastWon = false;
            lastGameFinished = false;
            suddenDeathAnnounced = false;
            disconnectAnnounced = false;
            spectatingAnnounced = false;
            lastEliminated = -1;
            lastEliminatedAt = float.NegativeInfinity;
            summaryFrame = -1;
        }

        /// <summary>
        /// The match moving from one phase to the next.
        /// </summary>
        /// <remarks>
        /// Only the phases a player cannot infer from anything else are spoken. The question
        /// states are deliberately silent: the board announces itself when <c>AnswerOnline</c>
        /// starts, and saying "question" first would only delay it.
        /// </remarks>
        private static void WatchState()
        {
            string state = State;
            if (state == lastState) return;

            string previous = lastState;
            lastState = state;

            // Nothing on the first reading. Arriving in the lobby is announced by the lobby
            // screen opening, and a transition out of "" is not a transition the player made.
            if (previous.Length == 0) return;

            if (state == "INTRO")
            {
                Speech.Say(Loc.Get(Str.MatchStarting), SpeechPriority.High);
            }
            else if (state == "SCORE" || state == "GAME_OVER")
            {
                Speech.Say(Loc.Get(Str.FinalStandings), SpeechPriority.High);
            }
        }

        private static void WatchSuddenDeath()
        {
            if (!SuddenDeath) return;
            AnnounceSuddenDeath();
        }

        /// <summary>
        /// Your own elimination, your win, and the end of the match.
        /// </summary>
        /// <remarks>
        /// Being knocked out of a hundred-player room is where a blind player is most likely to be
        /// left guessing: the studio noise carries on, the questions carry on, and nothing says
        /// the answers have stopped being theirs. So the elimination is stated, and so is what it
        /// turned into — spectating the rest of the match.
        /// </remarks>
        private static void WatchOutcome()
        {
            // Losing, winning and the match ending land in the same frame, and a frame's
            // announcements are spoken as one utterance. Saying the summary with each of them
            // produced this, verbatim, from a played match: "You are out. Rank 19 of 18. Score
            // 24846 ... You are now watching the rest of the match. Match over. Rank 19 of 18.
            // Score 24846 ..." — the same three numbers three times over. RankSummaryOnce lets
            // whichever of them speaks first have it.
            bool lost = Lost;
            if (lost && !lastLost)
            {
                Speech.Say(MenuHelper.Join(Loc.Get(Str.YouAreOut), RankSummaryOnce()),
                    SpeechPriority.High);
                AnnounceSpectating();
            }
            lastLost = lost;

            bool won = Won;
            bool justWon = won && !lastWon;
            if (justWon)
            {
                Speech.Say(MenuHelper.Join(Loc.Get(Str.YouWon), RankSummaryOnce()),
                    SpeechPriority.High);
            }
            lastWon = won;

            bool finished = Finished;
            if (finished && !lastGameFinished)
            {
                // Winning and the match ending arrive together, so the win is not said twice.
                string headline = justWon ? "" : (won ? Loc.Get(Str.YouWon) : Loc.Get(Str.MatchOver));
                Speech.Say(MenuHelper.Join(headline, RankSummaryOnce()), SpeechPriority.High);
            }
            lastGameFinished = finished;
        }

        /// <summary>
        /// The rank summary, at most once per frame.
        /// </summary>
        /// <remarks>
        /// A frame's announcements are spoken as one utterance, and elimination lands in the same
        /// frame as the standings opening and the match ending — three callers, each with a fair
        /// claim to state where the player finished, and a played match duly said the same three
        /// numbers three times over. The guard lives here rather than inside any one of them, so
        /// a fourth caller cannot bring it back.
        ///
        /// The <c>U</c> key deliberately does not come through here: an explicit question always
        /// gets an answer, whatever else has just been said.
        /// </remarks>
        public static string RankSummaryOnce()
        {
            int frame;
            try { frame = UnityEngine.Time.frameCount; }
            catch { frame = -1; }

            if (frame >= 0 && frame == summaryFrame) return "";
            summaryFrame = frame;
            return RankSummary();
        }

        // ------------------------------------------------------------ announcements

        /// <summary>
        /// Sudden death, said once per match.
        /// </summary>
        /// <remarks>
        /// Idempotent because two things report it — the flag, watched every frame, and the
        /// banner's own method, hooked for immediacy. Either may arrive first and neither is
        /// guaranteed to arrive at all, so both call this and the guard decides.
        /// </remarks>
        public static void AnnounceSuddenDeath()
        {
            if (suddenDeathAnnounced) return;
            suddenDeathAnnounced = true;

            Speech.Say(Loc.Get(Str.SuddenDeath), SpeechPriority.High);
        }

        public static void AnnounceSpectating()
        {
            if (spectatingAnnounced) return;
            spectatingAnnounced = true;

            Speech.Say(Loc.Get(Str.Spectating));
        }

        /// <summary>
        /// The connection dropped.
        /// </summary>
        /// <remarks>
        /// High priority and said once. Everything else in an online match is something the
        /// player can wait out; this is the one where waiting is the wrong response.
        /// </remarks>
        public static void AnnounceDisconnected()
        {
            if (disconnectAnnounced) return;
            disconnectAnnounced = true;

            Speech.Say(Loc.Get(Str.OnlineDisconnected), SpeechPriority.High);
        }

        /// <summary>
        /// How many have gone out, on a change guard and a cooldown.
        /// </summary>
        /// <remarks>
        /// The count arrives from the game's own ticker, which updates in bursts as a round's
        /// results come in from every client. Without the cooldown a question that takes thirty
        /// players out at once would produce thirty announcements, each cutting off the one
        /// before it, over the top of the next question.
        /// </remarks>
        public static void AnnounceEliminations(int eliminated)
        {
            if (eliminated < 0 || eliminated == lastEliminated) return;

            float now;
            try { now = UnityEngine.Time.realtimeSinceStartup; }
            catch { now = 0f; }

            if (now - lastEliminatedAt < EliminationCooldownSeconds) return;

            lastEliminated = eliminated;
            lastEliminatedAt = now;

            // Nobody went out this round. Recorded, so the next real change still gets through,
            // but "0 eliminated" is not worth interrupting anyone for.
            if (eliminated == 0) return;

            // The count the game hands over is how many went out on this question, not a running
            // total — a played match has it going 1, 2, 0, 3. The survivors are not that
            // subtracted from anything: mPlayerCount has already been updated when this fires, so
            // subtracting again reported 22 still playing when 23 were.
            int still = StillPlaying;
            if (still < 0)
            {
                Speech.Say(Loc.Format(Str.Eliminated, eliminated), SpeechPriority.Low);
                return;
            }

            Speech.Say(EliminationSummary(eliminated, still), SpeechPriority.Low);
        }
    }
}
