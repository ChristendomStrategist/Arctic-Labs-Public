using System;
using System.Collections;
using System.Collections.Generic;

namespace VI_Millionaire
{
    /// <summary>
    /// The global leaderboard, one of the three things behind the ONLINE MULTIPLAYER menu.
    /// </summary>
    /// <remarks>
    /// Found by auditing that menu against the screens the mod models. Its three entries are the
    /// national room, the international room and this — and this one had no coverage whatsoever,
    /// so choosing it dropped the player into a paged table of a hundred names with nothing said
    /// about any of them, no indication of where their own place was, and no way to tell a slow
    /// network fetch from a screen that had simply gone quiet.
    ///
    /// Three states matter and only one of them is a list: it can be loading, it can have failed
    /// to load, and it can have data. The previous version could not distinguish them because it
    /// did not model the screen at all; each is announced here, because "nothing is being said"
    /// has to mean something different from "the server did not answer".
    /// </remarks>
    public sealed class LeaderboardScreen : AccessScreen
    {
        public static readonly LeaderboardScreen Instance = new LeaderboardScreen();

        private object host;

        private LeaderboardScreen()
        {
        }

        public override string Name
        {
            get { return Loc.Get(Str.Leaderboard); }
        }

        public override bool StillValid
        {
            get { return GameReflect.IsLive(host); }
        }

        /// <summary>
        /// Mirror mode. The game walks this table itself through <c>MoveUp</c> and
        /// <c>MoveDown</c>, and it also owns the page arrows at the ends of the list, so a mod
        /// cursor that stepped as well would move twice per keypress.
        /// </summary>
        public override bool OwnsCursor
        {
            get { return false; }
        }

        /// <summary>Escape belongs to the game; it is how the leaderboard is left.</summary>
        public override bool ClosesOnBack
        {
            get { return false; }
        }

        public override IEnumerable<string> ExtraKeyHelp
        {
            get
            {
                yield return "Up and down walk the places on this page; the game turns the page at either end";
                yield return "Space reads the focused place in full. Escape leaves";
            }
        }

        public void OpenOrRefresh(object menuLeaderboard)
        {
            if (menuLeaderboard != null) host = menuLeaderboard;

            if (ScreenStack.IsOpen(this)) { Refresh(); return; }
            ScreenStack.Push(this);
        }

        public void CloseFromGame()
        {
            if (!ScreenStack.IsOpen(this)) return;
            ScreenStack.Close(this, announce: false);
        }

        /// <summary>
        /// The scores arrived, or the page turned.
        /// </summary>
        /// <remarks>
        /// Announced rather than refreshed in silence: a page turn replaces every row on the
        /// screen, and a player who heard nothing would have no way to know the names under their
        /// cursor were no longer the ones they had been reading.
        /// </remarks>
        public void OnPageChanged(object menuLeaderboard)
        {
            if (menuLeaderboard != null) host = menuLeaderboard;

            if (!ScreenStack.IsOpen(this)) { OpenOrRefresh(menuLeaderboard); return; }

            Refresh();
            AnnounceOpen();
        }

        /// <summary>The game moved its own highlight; keep up without saying anything extra.</summary>
        public void OnGameMoved(object menuLeaderboard)
        {
            if (menuLeaderboard != null) host = menuLeaderboard;
            if (!ScreenStack.IsOpen(this)) return;

            int highlighted = GameReflect.Get(host, "mCurrentHighlight", -1);
            if (highlighted < 0) return;

            FollowGameIndex(highlighted);
        }

        /// <summary>The fetch failed. Said at high priority, because the screen looks identical either way.</summary>
        public void OnLoadFailed(object menuLeaderboard)
        {
            if (menuLeaderboard != null) host = menuLeaderboard;

            Speech.Say(MenuHelper.Join(Name, Loc.Get(Str.LeaderboardFailed)), SpeechPriority.High);
        }

        /// <summary>
        /// One row per drawn place.
        /// </summary>
        /// <remarks>
        /// The rendered labels first, because they are what is on the screen and are already
        /// formatted for the player's locale. <c>mLeaderBoardScore</c> behind them is the raw
        /// record the row was built from, and it covers the frames after a page turn where the
        /// data has arrived but the labels have not yet been written.
        ///
        /// <c>PlayerHolder</c> is a struct in an array, so reading an element hands back a copy.
        /// That is harmless because nothing is written back: its <c>Text</c> fields are references
        /// to the live components, and the copy points at the same ones the game does.
        /// </remarks>
        public override void Rebuild()
        {
            Items.Clear();
            if (host == null) return;

            IList holders = GameReflect.GetList(host, "mAllPlayer");
            if (holders == null) return;

            for (int i = 0; i < holders.Count; i++)
            {
                object holder = holders[i];
                if (holder == null) continue;

                object score = GameReflect.GetMember(holder, "mLeaderBoardScore");

                string name = GameReflect.TextField(holder, "Name");
                if (string.IsNullOrEmpty(name)) name = GameReflect.Get(score, "Pseudo", "");

                // Past the end of the last page the rows are still live objects with empty
                // labels. Announcing them would pad the table with blanks.
                if (string.IsNullOrEmpty(name)) continue;

                string place = GameReflect.TextField(holder, "Rank");
                if (string.IsNullOrEmpty(place))
                {
                    int position = GameReflect.Get(score, "Position", -1);
                    place = position >= 0 ? position.ToString() : "";
                }

                string points = GameReflect.TextField(holder, "Score");
                if (string.IsNullOrEmpty(points))
                {
                    int value = GameReflect.Get(score, "Score", -1);
                    points = value >= 0 ? value.ToString() : "";
                }

                Items.Add(new AccessItem
                {
                    Label = string.IsNullOrEmpty(place) ? name : place + ". " + name,
                    Value = points,
                    Status = IsLocalPlace(place) ? Loc.Get(Str.ThatsYou) : "",
                    Tag = name,
                    GameIndex = i
                });
            }
        }

        /// <summary>Whether a drawn place is the player's own, so their row is called out as theirs.</summary>
        private bool IsLocalPlace(string place)
        {
            int rank = GameReflect.Get(host, "mCurrentRank", -1);
            if (rank <= 0 || string.IsNullOrEmpty(place)) return false;

            int drawn;
            return int.TryParse(new string(Array.FindAll(place.ToCharArray(), char.IsDigit)), out drawn)
                   && drawn == rank;
        }

        protected override int DefaultStartIndex()
        {
            int highlighted = GameReflect.Get(host, "mCurrentHighlight", -1);
            if (highlighted >= 0 && highlighted < Items.Count) return highlighted;
            return 0;
        }

        /// <summary>
        /// "Leaderboard. Places 1 to 20. Your place: 1,204. 1. Marie: 82,000."
        /// </summary>
        /// <remarks>
        /// The range comes first because it is the one thing a paged table cannot tell you from
        /// its contents, and a player who does not know which page they are on cannot tell a
        /// leaderboard from a list of strangers.
        /// </remarks>
        protected override void AnnounceOpen()
        {
            if (Loading())
            {
                Speech.Say(MenuHelper.Join(Name, Loc.Get(Str.LeaderboardLoading)), SpeechPriority.High);
                return;
            }

            if (GameReflect.Get(host, "mFailtoLoad", false))
            {
                Speech.Say(MenuHelper.Join(Name, Loc.Get(Str.LeaderboardFailed)), SpeechPriority.High);
                return;
            }

            if (Count == 0)
            {
                Speech.Say(MenuHelper.Join(Name, Loc.Get(Str.NoItems)), SpeechPriority.High);
                return;
            }

            Speech.Say(MenuHelper.Join(Name, PageRange(), YourPlace(), DescribeCurrent()),
                SpeechPriority.High);
        }

        public override void AnnounceContext()
        {
            Refresh();
            AnnounceOpen();
        }

        private bool Loading()
        {
            return GameReflect.Get(host, "mLoading", false);
        }

        private string PageRange()
        {
            int first = GameReflect.Get(host, "mFirstNumber", -1);
            int last = GameReflect.Get(host, "mLastNumber", -1);

            if (first < 0 || last < 0 || last < first) return "";
            return Loc.Format(Str.LeaderboardRange, first, last);
        }

        private string YourPlace()
        {
            int rank = GameReflect.Get(host, "mCurrentRank", -1);
            return rank > 0 ? Loc.Format(Str.YourPlace, rank) : "";
        }

        /// <summary>
        /// Nothing to push down.
        /// </summary>
        /// <remarks>
        /// The game's highlight index is only half of its state — the other half is which page is
        /// loaded, and that comes from the network. Writing the index alone would light a row on
        /// a page the game does not think it is on. Home, End and type-to-search therefore
        /// describe the table without moving the game's own highlight.
        /// </remarks>
        protected override void ApplySelection(int index)
        {
        }

        protected override void OnReset()
        {
            host = null;
        }
    }
}
