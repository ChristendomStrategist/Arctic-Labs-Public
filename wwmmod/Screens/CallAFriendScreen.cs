using System;
using System.Collections;
using System.Collections.Generic;

namespace VI_Millionaire
{
    /// <summary>
    /// Choosing which friend to phone.
    /// </summary>
    /// <remarks>
    /// Flagged for audit from a played run, and the audit found the gap: the mod announced a
    /// friend when the cursor <em>moved</em> onto them and said nothing when the picker opened. So
    /// the player spent a lifeline, landed in a list they had not been told existed, on an entry
    /// they had not been told the name of, with no idea how many others there were. The only way
    /// to learn any of it was to press an arrow — which moves off whoever was selected.
    ///
    /// Modelled as a screen rather than patched with another announcement, because the missing
    /// half is exactly what a screen gives for free: a heading on entry, the focused entry read
    /// with its position, and "where am I" and repeat working the way they do everywhere else.
    ///
    /// The game keeps the cursor, as on every other lifeline panel, and this screen reads it from
    /// <c>mCallAFriendHighlighted</c> — the game's own index. Highlight images were tried first,
    /// on the reasoning that indices on this game go stale; they found only two of the four
    /// friends, which left half the list unreachable on the one lifeline whose entire point is
    /// choosing who to ask. The staleness objection is answered by only reading the index while
    /// the picker's tween says it is on screen.
    /// </remarks>
    public sealed class CallAFriendScreen : AccessScreen
    {
        public static readonly CallAFriendScreen Instance = new CallAFriendScreen();

        private object controller;

        /// <summary>Last friend index written to the log, so a move is recorded once.</summary>
        private int lastLoggedIndex = -2;

        private CallAFriendScreen()
        {
        }

        public override string Name
        {
            get { return Loc.Get(Str.CallAFriend); }
        }

        public override bool StillValid
        {
            get { return GameReflect.Alive(controller) && IsShowing(controller); }
        }

        /// <summary>Escape belongs to the game; the picker is its own step.</summary>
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
            get
            {
                yield return "Left and right choose a friend. Enter calls them";
                yield return "Space reads the focused friend's name and job again";
            }
        }

        public void OpenOrRefresh(object uiController)
        {
            controller = uiController;

            if (!IsShowing(uiController))
            {
                if (ScreenStack.IsOpen(this)) ScreenStack.Close(this, announce: false);
                return;
            }

            if (ScreenStack.IsOpen(this))
            {
                Refresh();
                FollowGameIndex(HighlightedIndex());
                return;
            }

            ScreenStack.Push(this, IndexOfGameIndex(HighlightedIndex()));
        }

        public void CloseFromGame()
        {
            if (ScreenStack.IsOpen(this)) ScreenStack.Close(this, announce: false);
        }

        /// <summary>
        /// The friends the game is actually offering, which is not everything in the array.
        /// </summary>
        /// <remarks>
        /// All four are listed, because all four are real: a dump of the picker has every slot
        /// filled and every name drawn — Theo, Zelda, Clementine, Allison. An earlier guess that
        /// the spare two were leftovers in unused slots was wrong, and the dump is what disproved
        /// it.
        ///
        /// What is true is that the game's own keyboard navigation reaches only two of them. Its
        /// single move method, <c>MoveInCallAFriend(bool)</c>, carries one bit of direction, which
        /// cannot address four positions — and across a whole session its cursor returned only 1
        /// and 3. The mod drives the selection itself for exactly that reason; see
        /// <see cref="OwnsCursor"/>.
        ///
        /// The drawn test still filters, so a build that really does leave slots empty lists only
        /// the filled ones, and it falls back to the whole array if it ever matches nothing.
        /// </remarks>
        public override void Rebuild()
        {
            Items.Clear();
            if (controller == null) return;

            IList friends = GameReflect.GetList(controller, "mFriendsContainer");
            if (friends == null) return;

            AddFriends(friends, onlyDrawn: true);
            if (Items.Count == 0) AddFriends(friends, onlyDrawn: false);
        }

        private void AddFriends(IList friends, bool onlyDrawn)
        {
            for (int i = 0; i < friends.Count; i++)
            {
                object nameText = GameReflect.GetMember(friends[i], "mName");

                string name = GameReflect.TextOf(nameText);
                if (string.IsNullOrEmpty(name)) continue;

                if (onlyDrawn && !GameReflect.IsVisible(nameText)) continue;

                Items.Add(new AccessItem
                {
                    Label = name,
                    Status = GameReflect.TextField(friends[i], "mJob"),
                    Tag = name,
                    GameIndex = i
                });
            }
        }

        /// <summary>
        /// The whole list on entry, then the one in focus.
        /// </summary>
        /// <remarks>
        /// Every friend is read out, which is not what most screens here do. There are only ever a
        /// handful, the choice between them is the entire decision the lifeline offers, and the
        /// player has just spent it — walking the list to find out who is on it costs time they
        /// are being charged for on a timed question.
        /// </remarks>
        protected override void AnnounceOpen()
        {
            if (Count == 0)
            {
                Speech.Say(MenuHelper.Join(Name, Loc.Get(Str.NoItems)), SpeechPriority.High);
                return;
            }

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append(Name);

            for (int i = 0; i < Items.Count; i++)
            {
                sb.Append(". ").Append(MenuHelper.Join(Items[i].Label, Items[i].Status));

                // The position is attached in passing rather than by repeating the focused entry
                // afterwards, which read as "Theo, Son, Zelda, Wife, ... Theo, Son, 1 of 4" — the
                // first name twice, and the number stranded at the end of a list of four.
                if (i == SelectedIndex) sb.Append(". ").Append(MenuHelper.FormatPosition(i, Count));
            }

            Speech.Say(sb.ToString(), SpeechPriority.High);
        }

        /// <summary>Follows the game's own highlight, which is what the arrows move.</summary>
        public void OnGameMoved(object uiController)
        {
            controller = uiController;

            if (!ScreenStack.IsOpen(this)) { OpenOrRefresh(uiController); return; }

            LogMove();
            Refresh();
            FollowGameIndex(HighlightedIndex());
        }

        /// <summary>
        /// Records the game's cursor next to what the highlight images say, when either changes.
        /// </summary>
        /// <remarks>
        /// Kept because reading the images had half the list unreachable and nothing in the
        /// announcements said why — they simply never mentioned two of the four friends. If the
        /// game's own index turns out to take only two values as well, that is a limit of the
        /// game rather than of the mod, and this line is what tells the two apart.
        /// </remarks>
        private void LogMove()
        {
            if (!AccessSettings.VerboseLogging) return;

            int index = GameReflect.Get(controller, "mCallAFriendHighlighted", -1);
            if (index == lastLoggedIndex) return;
            lastLoggedIndex = index;

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append("[friend] index=").Append(index)
              .Append(" selected=").Append(GameReflect.InvokeResult(controller, "GetFriendSelected", -1))
              .Append(" lit=").Append(ScanForLit(controller))
              .Append(" items=").Append(Count);

            // Which slots the game has actually filled, so the "only two of the four are real"
            // reading can be checked rather than taken on trust.
            IList friends = GameReflect.GetList(controller, "mFriendsContainer");
            if (friends != null)
            {
                for (int i = 0; i < friends.Count; i++)
                {
                    object nameText = GameReflect.GetMember(friends[i], "mName");
                    sb.Append(" [").Append(i).Append("]'").Append(GameReflect.TextOf(nameText))
                      .Append("' drawn=").Append(GameReflect.IsVisible(nameText));
                }
            }

            Log.Speech(sb.ToString());
        }

        /// <summary>The highlight-image scan on its own, for the diagnostic to compare against.</summary>
        private static int ScanForLit(object uiController)
        {
            IList friends = GameReflect.GetList(uiController, "mFriendsContainer");
            if (friends == null) return -1;

            for (int i = 0; i < friends.Count; i++)
            {
                if (GameReflect.IsVisible(GameReflect.GetMember(friends[i], "mHighlight"))) return i;
            }

            return -1;
        }

        /// <summary>
        /// The mod moves this cursor, because the game's own keyboard navigation cannot reach
        /// every friend.
        /// </summary>
        /// <remarks>
        /// Four friends are offered and drawn, and the game's single move method takes one bool —
        /// one bit of direction, which cannot address four positions. A logged session bears that
        /// out: its cursor returned 1 and 3 and nothing else, however many times the player
        /// pressed. Two of the four people on screen were simply not reachable from the keyboard.
        ///
        /// So the mod writes <c>mCallAFriendHighlighted</c> directly, which is the same field the
        /// game commits from — <c>GetFriendSelected()</c> returned the same value as that field on
        /// every sample, so the two are the same thing. This is the mod doing more than narrating,
        /// which it avoids where it can; here the alternative is a lifeline where half the choices
        /// cannot be picked.
        /// </remarks>
        public override bool OwnsCursor
        {
            get { return true; }
        }

        /// <summary>False, so up and down move too; left and right walk the same line.</summary>
        public override bool HorizontalNavigation
        {
            get { return false; }
        }

        protected override bool AdjustCurrent(int direction)
        {
            if (direction < 0) MovePrevious();
            else MoveNext();
            return true;
        }

        /// <summary>
        /// Writes the friend the player has moved to, which is what the game calls.
        /// </summary>
        protected override void ApplySelection(int index)
        {
            AccessItem item = Current;
            if (controller == null || item == null) return;

            GameReflect.Set(controller, "mCallAFriendHighlighted", item.GameIndex);
        }

        protected override bool ActivateCurrent()
        {
            return false;
        }

        protected override void OnReset()
        {
            controller = null;
            lastLoggedIndex = -2;
        }

        /// <summary>Which friend is lit, read from the highlight images.</summary>
        private int HighlightedIndex()
        {
            return HighlightedIndexOn(controller);
        }

        /// <remarks>
        /// <c>mHighlight</c> only. Falling back to <c>mOrange</c> when no friend was highlighted
        /// looked harmless and was not: the two images mean different things, so the fallback
        /// answered a different question from the one being asked and the cursor alternated
        /// between two entries — a logged round has it reading "Zelda, 2 of 4" and "Allison, 4 of
        /// 4" back and forth for ten seconds while the player pressed on, never reaching 1 or 3.
        ///
        /// Returning -1 when nothing is highlighted is now safe, because whether the picker is on
        /// screen is a separate question with its own answer. See <see cref="IsShowing"/>.
        /// </remarks>
        private static int HighlightedIndexOn(object uiController)
        {
            // The game's own cursor for this picker, which the mod had simply never read. Scanning
            // the highlight images instead found only two of the four friends — a played round
            // reports "Zelda, 2 of 4" and "Allison, 4 of 4" and nothing else, so half the list was
            // unreachable on the one lifeline whose whole point is choosing who to ask.
            //
            // Reading an index was avoided here because mCurrentLifelineHighlighted turned out to
            // be a stale one that never cleared. That objection no longer applies: this is only
            // consulted while the picker's own tween says it is on screen, so a value left over
            // from last time cannot be mistaken for a live one.
            int index = GameReflect.Get(uiController, "mCallAFriendHighlighted", -1);
            if (index >= 0) return index;

            IList friends = GameReflect.GetList(uiController, "mFriendsContainer");
            if (friends == null) return -1;

            for (int i = 0; i < friends.Count; i++)
            {
                if (GameReflect.IsVisible(GameReflect.GetMember(friends[i], "mHighlight"))) return i;
            }

            return -1;
        }

        protected override int DefaultStartIndex()
        {
            return IndexOfGameIndex(HighlightedIndex());
        }

        private int IndexOfGameIndex(int gameIndex)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].GameIndex == gameIndex) return i;
            }
            return 0;
        }

        /// <summary>
        /// Whether the picker is on screen, from the tween that brings it in.
        /// </summary>
        /// <remarks>
        /// A friend being lit was the previous test and it closed the screen during the game's own
        /// entrance animation, before any friend had been highlighted. For the eight seconds that
        /// took, the arrows fell through to the question board underneath — a logged round shows
        /// the player moving through the answers when they meant to be choosing who to call, then
        /// the whole picker announcing itself a second time when it finally settled.
        ///
        /// <c>mTweenCallAFriendChoice</c> is what <c>ShowCallAFriendChoice</c> plays forward and
        /// <c>HideCallAFriendChoice</c> plays back, so its direction covers the animation as well
        /// as the resting state. Same reasoning as the confirmation popup, which had the same
        /// fault for the same reason.
        ///
        /// <c>IsInFriends()</c> may still say yes but can no longer veto: its three siblings were
        /// all read across played rounds and all reported nothing was happening while it plainly
        /// was.
        /// </remarks>
        private bool IsShowing(object uiController)
        {
            if (uiController == null) return false;

            object tween = GameReflect.GetMember(uiController, "mTweenCallAFriendChoice");
            if (tween != null && GameReflect.GetMember(tween, "mForward") != null)
            {
                return GameReflect.Get(tween, "mForward", false);
            }

            if (HighlightedIndexOn(uiController) >= 0) return true;

            return GameReflect.InvokeResult(uiController, "IsInFriends", false);
        }
    }
}
