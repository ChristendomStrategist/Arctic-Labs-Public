using System;
using System.Collections.Generic;
using System.Text;

namespace VI_Millionaire
{
    /// <summary>
    /// The question in play and the answers still standing.
    /// </summary>
    /// <remarks>
    /// This is the screen the old version served worst, and the reason a blind player could not
    /// actually play a round.
    ///
    /// It read the question once, from a per-frame poll, with an interrupt — so the answer
    /// highlight settling a few milliseconds later cut the question off mid-sentence. It never
    /// read the answers together, so the only way to learn what the four options were was to
    /// arrow across all four and hold them in your head. After a fifty-fifty it went completely
    /// silent on the two removed answers, because its visibility check had no else-branch, and it
    /// recorded the silent index as "already announced" so moving away and back stayed silent
    /// too. It never confirmed a locked-in answer, and on a correct answer it said nothing at
    /// all — the player had to infer success from the music.
    ///
    /// The model fixes those as a class rather than one at a time. Removed answers leave the
    /// navigable list but are remembered, so the letters stay correct ("C" is still C when B is
    /// gone) and the fifty-fifty result can be replayed on demand. The whole board is one
    /// announcement, assembled and spoken once.
    /// </remarks>
    public sealed class QuestionScreen : AccessScreen
    {
        public static readonly QuestionScreen Instance = new QuestionScreen();

        /// <summary>
        /// How many consecutive frames a board must hold still before a disappearance is believed.
        /// </summary>
        /// <remarks>
        /// Roughly a fifth of a second at sixty frames. Long enough to sit out a fade, short
        /// enough that the fifty-fifty result still lands while the animation is playing.
        /// </remarks>
        private const int StableFramesRequired = 12;

        /// <summary>Which answer slots were visible last time we looked, to spot a fifty-fifty.</summary>
        private readonly List<bool> lastVisible = new List<bool>();

        /// <summary>The board we are waiting to see hold still, and for how long it has.</summary>
        private readonly List<bool> candidateVisible = new List<bool>();
        private int candidateStableFrames;

        private QuestionScreen()
        {
        }

        public override string Name
        {
            get
            {
                int number = GameState.QuestionNumber;
                return number > 0 ? Loc.Format(Str.QuestionNumber, number) : Loc.Get(Str.Question);
            }
        }

        public override bool StillValid
        {
            get { return Gameplay.InGame; }
        }

        /// <summary>Four answers; letters must stay free for the information keys.</summary>
        public override bool SupportsTypeahead
        {
            get { return false; }
        }

        /// <summary>
        /// A, B, C, D as a straight line, moved by the mod on the key press — until an answer is
        /// locked in, after which the board is the game's again.
        /// </summary>
        /// <remarks>
        /// The game lays the answers out in a two-by-two grid — each <c>Answer</c> stores its own
        /// up/down and left/right neighbour — so its down arrow moves A to C, not A to B. Reading
        /// four answers meant tracking a shape, which is exactly the work a screen reader exists
        /// to remove.
        ///
        /// Moving on the key press is what removes the lag: the game acts on a held key several
        /// frames late and then repeats about every sixty milliseconds, and a mod that waited for
        /// it inherited both. <see cref="GridNavigation"/> has the full account. This is safe to
        /// own outright only because the arrows are not how the lifeline strip is reached — that
        /// is its own key — so declining the game's mover costs the player no route anywhere.
        ///
        /// Going false once <c>mAnswerSelected</c> is set matters more than it looks. The mod
        /// writes <c>mCurrentAnswerHighlighted</c> as it moves, and that is the field the game
        /// locks in from; continuing to drive it after the player has committed would be writing
        /// to the record of what they chose while the answer is being revealed. Unmodded, the
        /// game simply stops moving at that point, and so does this.
        /// </remarks>
        public override bool OwnsCursor
        {
            get { return !Gameplay.AnswerLockedIn(); }
        }

        /// <summary>
        /// False, so up and down do the moving. Left and right walk the same line — see
        /// <see cref="AdjustCurrent"/> — because on a grid the player may reach for either.
        /// </summary>
        public override bool HorizontalNavigation
        {
            get { return false; }
        }

        /// <summary>Left and right walk the same straight line as up and down.</summary>
        protected override bool AdjustCurrent(int direction)
        {
            if (direction < 0) MovePrevious();
            else MoveNext();
            return true;
        }

        /// <summary>Escape belongs to the game here — it is how the pause menu opens.</summary>
        public override bool ClosesOnBack
        {
            get { return false; }
        }

        public override IEnumerable<string> ExtraKeyHelp
        {
            get
            {
                yield return "R repeats the question and every answer. Space reads the focused answer again";

                // Online is the same board with the lifelines taken away, so half of the offline
                // line would be promising keys that do nothing. What the mode has instead is
                // where you stand and how many are left.
                if (OnlineFlow.Active)
                {
                    yield return "L the prize ladder. S the standings. U your rank and how many are left";
                    yield break;
                }

                yield return "L the prize ladder. J the lifelines. P the audience vote";
            }
        }

        public void OpenOrRefresh()
        {
            if (ScreenStack.IsOpen(this)) { Refresh(); return; }
            ScreenStack.Push(this);
        }

        public override void Rebuild()
        {
            Items.Clear();

            List<Gameplay.AnswerSlot> slots = Gameplay.Answers();

            for (int i = 0; i < slots.Count; i++)
            {
                Gameplay.AnswerSlot slot = slots[i];

                // A removed answer is not something the player can move to — the game will not
                // let them lock it in either. It stays out of the navigable list but is recorded
                // in GameState, so "which two did the fifty-fifty take" remains answerable.
                if (!slot.Visible) continue;

                Items.Add(new AccessItem
                {
                    Label = Gameplay.DescribeAnswer(slot),
                    Tag = slot.Letter,
                    GameIndex = slot.Index
                });
            }
        }

        /// <summary>
        /// Open on the answer the game is highlighting.
        /// </summary>
        /// <remarks>
        /// A lookup rather than a cast, because list position and the game's index diverge as soon
        /// as a lifeline removes an answer: removed slots are filtered out of the list but keep
        /// their letters, so "C" stays C when B is gone.
        /// </remarks>
        protected override int DefaultStartIndex()
        {
            int highlighted = Gameplay.HighlightedAnswer();

            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].GameIndex == highlighted) return i;
            }

            return 0;
        }

        /// <summary>
        /// The whole board, spoken as one utterance: number, question, every answer, and what a
        /// lifeline has already taken away.
        /// </summary>
        protected override void AnnounceOpen()
        {
            AnnounceBoard();
        }

        /// <summary>
        /// A heading that belongs to the same question as the text underneath it.
        /// </summary>
        /// <remarks>
        /// The number and the text arrive at different moments. <c>GameState.QuestionNumber</c> is
        /// captured when the answer phase starts; the question label is written earlier, while the
        /// host is still reading it out. In the window between, the two disagree — a played online
        /// match has a repeat announcing "Question 3. Where in Tombstone, Arizona..." when
        /// Tombstone was the fourth question and the third had been about the United States.
        ///
        /// When the text has moved on, the ladder's live position is the number that goes with it.
        /// If the ladder has not stepped either, this is no worse than what it replaces.
        /// </remarks>
        private string Heading(string question)
        {
            if (string.IsNullOrEmpty(GameState.QuestionText)) return Name;
            if (string.Equals(question, GameState.QuestionText, StringComparison.Ordinal)) return Name;

            int live = Gameplay.QuestionNumber();
            return live > 0 ? Loc.Format(Str.QuestionNumber, live) : Loc.Get(Str.Question);
        }

        public void AnnounceBoard()
        {
            string question = Gameplay.QuestionText();
            if (string.IsNullOrEmpty(question)) question = GameState.QuestionText;

            if (string.IsNullOrEmpty(question))
            {
                Speech.Say(Loc.Get(Str.NoQuestion), SpeechPriority.High);
                return;
            }

            StringBuilder sb = new StringBuilder();
            sb.Append(MenuHelper.Join(Heading(question), question));

            if (AccessSettings.AutoReadAnswers)
            {
                for (int i = 0; i < Items.Count; i++)
                {
                    sb.Append(". ").Append(Items[i].Label);
                }
            }

            string removed = GameState.DescribeRemoved();
            if (!string.IsNullOrEmpty(removed)) sb.Append(". ").Append(removed);

            Speech.Say(sb.ToString(), SpeechPriority.High);
        }

        protected override void ApplySelection(int index)
        {
            AccessItem item = Current;
            if (item == null) return;
            Gameplay.SetHighlightedAnswer(item.GameIndex);
        }

        /// <summary>
        /// Returning false lets Enter reach the game. The game locks in whatever
        /// <c>mCurrentAnswerHighlighted</c> holds, and that is the field we just wrote, so the
        /// mod never has to know how locking in actually works. The confirmation is spoken from
        /// the patch on the game's own commit method, so it is only said when the game agreed.
        /// </summary>
        protected override bool ActivateCurrent()
        {
            return false;
        }

        public override void DescribeInFull()
        {
            AccessItem item = Current;
            if (item == null) { Speech.Say(Loc.Get(Str.NoItems)); return; }

            Speech.Say(MenuHelper.Join(item.Label, MenuHelper.FormatPosition(SelectedIndex, Count)),
                SpeechPriority.High);
        }

        public override void AnnounceContext()
        {
            AnnounceBoard();
        }

        /// <summary>Called when the game moves the highlight without us, e.g. by mouse.</summary>
        /// <remarks>
        /// The else-branch is the point. Removed answers are not in <see cref="Items"/>, so if the
        /// game rests its highlight on one, a plain lookup finds nothing and the mod would fall
        /// silent — the exact failure this file was rewritten to remove. A removed answer is
        /// announced as removed instead.
        /// </remarks>
        /// <param name="announce">
        /// False while another screen is over the board. The cursor still has to keep up — the
        /// prize ladder and the lifeline strip hand the arrows back to the game, so the game's
        /// highlight can move underneath — but saying so would talk over the screen the player is
        /// actually on. Following silently is what stops the board being a step out of date when
        /// they come back to it.
        /// </param>
        public void FollowGameHighlight(bool announce = true)
        {
            int highlighted = Gameplay.HighlightedAnswer();
            if (highlighted < 0) return;

            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].GameIndex != highlighted) continue;
                if (i == SelectedIndex) return;

                SelectedIndex = i;
                if (announce) AnnounceCurrent();
                return;
            }

            if (announce) AnnounceUnavailableSlot(highlighted);
        }

        /// <summary>Says that the slot the game is sitting on is gone, rather than saying nothing.</summary>
        private void AnnounceUnavailableSlot(int gameIndex)
        {
            List<Gameplay.AnswerSlot> slots = Gameplay.Answers();
            if (gameIndex >= slots.Count) return;

            Speech.Say(MenuHelper.Join(slots[gameIndex].Letter, Loc.Get(Str.Unavailable)),
                SpeechPriority.High);
        }

        /// <summary>Forgets the board so the next question is announced as new.</summary>
        public void StartNewQuestion()
        {
            lastVisible.Clear();
            candidateVisible.Clear();
            candidateStableFrames = 0;
            GameState.NewQuestion();
        }

        protected override void OnReset()
        {
            lastVisible.Clear();
            candidateVisible.Clear();
            candidateStableFrames = 0;
        }

        /// <summary>
        /// Notices answers that have disappeared and records their letters.
        /// </summary>
        /// <remarks>
        /// This is how the fifty-fifty result is captured. The game does not announce which two it
        /// took and does not keep it anywhere readable afterwards — the slots are simply faded
        /// out — so the only chance to record it is while it happens.
        ///
        /// The debounce is essential and not obvious. Answers fade in one at a time when a
        /// question appears, and the wrong ones fade out at the reveal, so on any single frame
        /// during either animation some slots are above the alpha threshold and some are not. Read
        /// naively, every question in the game would announce a fifty-fifty that never happened,
        /// and the phantom letters would stick to the board read for the rest of the question. So
        /// a changed board is treated as a candidate and only believed once it has held still.
        ///
        /// Called from the watcher rather than from <see cref="Rebuild"/>: building the model must
        /// stay free of side effects, or the announcement fires again on every refresh, on every
        /// screen push, and on every pop that uncovers this screen.
        /// </remarks>
        public void CheckRemovals()
        {
            List<Gameplay.AnswerSlot> slots = Gameplay.Answers();
            if (slots.Count == 0) return;

            if (lastVisible.Count != slots.Count)
            {
                lastVisible.Clear();
                for (int i = 0; i < slots.Count; i++) lastVisible.Add(slots[i].Visible);
                candidateVisible.Clear();
                candidateStableFrames = 0;
                return;
            }

            if (!Matches(candidateVisible, slots))
            {
                candidateVisible.Clear();
                for (int i = 0; i < slots.Count; i++) candidateVisible.Add(slots[i].Visible);
                candidateStableFrames = 1;
                return;
            }

            candidateStableFrames++;
            if (candidateStableFrames < StableFramesRequired) return;
            if (Matches(lastVisible, slots)) return;

            // The board settled into a new shape. Only the fifty-fifty actually removes answers,
            // so unless the game has told us it ran, this is a fade — record the new shape and
            // say nothing. Without this anchor, every question's reveal animation announces a
            // removal that never happened.
            if (!GameState.FiftyFiftyPending)
            {
                for (int i = 0; i < slots.Count; i++) lastVisible[i] = slots[i].Visible;
                return;
            }

            List<string> justRemoved = new List<string>();

            for (int i = 0; i < slots.Count; i++)
            {
                if (lastVisible[i] && !slots[i].Visible) justRemoved.Add(slots[i].Letter);

                // An answer that came back was a fade, not a removal. Withdraw it, so a board read
                // a minute later does not still claim it is gone.
                if (!lastVisible[i] && slots[i].Visible) GameState.RemovedAnswers.Remove(slots[i].Letter);

                lastVisible[i] = slots[i].Visible;
            }

            if (justRemoved.Count == 0) return;

            GameState.FiftyFiftyPending = false;

            for (int i = 0; i < justRemoved.Count; i++)
            {
                if (!GameState.RemovedAnswers.Contains(justRemoved[i]))
                {
                    GameState.RemovedAnswers.Add(justRemoved[i]);
                }
            }

            Refresh();
            AnnounceRemoval(justRemoved, slots);
        }

        private static bool Matches(List<bool> snapshot, List<Gameplay.AnswerSlot> slots)
        {
            if (snapshot.Count != slots.Count) return false;

            for (int i = 0; i < slots.Count; i++)
            {
                if (snapshot[i] != slots[i].Visible) return false;
            }

            return true;
        }

        private void AnnounceRemoval(List<string> justRemoved, List<Gameplay.AnswerSlot> slots)
        {
            StringBuilder remaining = new StringBuilder();

            for (int i = 0; i < slots.Count; i++)
            {
                if (!slots[i].Visible) continue;
                if (remaining.Length > 0) remaining.Append(", ");
                remaining.Append(Gameplay.DescribeAnswer(slots[i]));
            }

            Speech.Say(MenuHelper.Join(
                Loc.Format(Str.AnswerRemoved, string.Join(", ", justRemoved.ToArray())),
                Loc.Format(Str.AnswersRemaining, remaining.ToString())),
                SpeechPriority.High);
        }
    }
}
