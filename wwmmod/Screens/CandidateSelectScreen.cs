using System;
using System.Collections;

namespace VI_Millionaire
{
    /// <summary>
    /// Choosing the candidate you play as.
    /// </summary>
    /// <remarks>
    /// Reported from a played run as inaccessible, and the reason is that the mod was reading the
    /// wrong object entirely. <c>CharacterManager</c> owns the figure sitting in the studio; the
    /// menu you choose from is <c>CandidateSelect</c>, a separate step the mod never touched. So
    /// moving along the carousel announced nothing, and the one thing that did speak — the studio
    /// character changing — arrived as "Candidate Ruben" followed by "Nothing here".
    ///
    /// The real screen carries a proper information panel: name, age, job and hobby, all already
    /// localised by the game. That is what a sighted player reads off the card, and it is now what
    /// the announcement says.
    ///
    /// The carousel shows one candidate at a time, so the model is a single item that changes
    /// rather than a list to walk — but the game does keep an index and a count, so the position
    /// is real and worth saying.
    /// </remarks>
    public sealed class CandidateSelectScreen : AccessScreen
    {
        public static readonly CandidateSelectScreen Instance = new CandidateSelectScreen();

        private object host;

        /// <summary>Whether the roster read has been proved right by the card that followed it.</summary>
        private bool rosterTrusted = true;

        /// <summary>The name announced ahead of the animation, awaiting confirmation.</summary>
        private string announcedFromRoster = "";

        private int lastAnnouncedIndex = -1;

        private CandidateSelectScreen()
        {
        }

        public override string Name
        {
            get { return "Candidate"; }
        }

        /// <summary>
        /// Live only while the gameplay menu is actually showing the carousel.
        /// </summary>
        /// <remarks>
        /// Without this the carousel stayed open underneath the pack picker — both are children of
        /// <c>MenuGameplay</c> and both exist at once — and went on announcing candidates from
        /// under a screen the player had moved past. See PackSelectionScreen.StillValid.
        /// </remarks>
        public override bool StillValid
        {
            get { return GameReflect.IsLive(host) && MenuFlow.IsShowingSubStep(host); }
        }

        public override bool ClosesOnBack
        {
            get { return false; }
        }

        public override bool SupportsTypeahead
        {
            get { return false; }
        }

        public override System.Collections.Generic.IEnumerable<string> ExtraKeyHelp
        {
            get
            {
                yield return "Left and right move along the candidates";
                yield return "Space or I reads the candidate's age, job and hobby again";
            }
        }

        public void OpenOrRefresh(object candidateSelect)
        {
            host = candidateSelect;

            if (ScreenStack.IsOpen(this)) { Refresh(); return; }
            ScreenStack.Push(this);
        }

        /// <summary>
        /// The shown candidate changed. This is the game's own "repopulate the info card" call.
        /// </summary>
        public void OnInfoUpdated(object candidateSelect)
        {
            host = candidateSelect;

            if (!ScreenStack.IsOpen(this)) { OpenOrRefresh(candidateSelect); return; }

            AnnounceIfChanged();
        }

        /// <summary>
        /// Watches the card for a change the game has not called us about yet.
        /// </summary>
        /// <remarks>
        /// A played run described this screen as laggy, and the log shows why: the announcements
        /// came almost exactly 1.07 seconds apart, over and over, which is not a person's typing
        /// rhythm — it is the carousel's turn. The mod was hanging off <c>UpdateInfo</c>, and the
        /// game does not call that until the turn has finished animating.
        ///
        /// Reading the card every frame instead means the name is spoken on the first frame it
        /// exists, whichever of the game's methods put it there. Whatever delay is left after this
        /// belongs to the game — it will not hand over a name it has not written yet — but none of
        /// it is the mod's any more.
        /// </remarks>
        public override void Tick()
        {
            if (host == null) return;

            AnnounceIndexChange();
            AnnounceIfChanged();
        }

        /// <summary>
        /// Announces the candidate the carousel is turning to, without waiting for it to arrive.
        /// </summary>
        /// <remarks>
        /// The carousel takes about 1.07 seconds a step, and the information card is not
        /// repopulated until it stops — a played log shows announcement after announcement exactly
        /// that far apart, which is a turn rate, not a typing rhythm. Watching the card, however
        /// promptly, can never beat that: the name is not written down anywhere until the
        /// animation ends.
        ///
        /// The index changes at the start of the turn, though, and the roster can be read straight
        /// from the game's own data — <c>MenuDatas.GetCandidateTranslation</c> gives the localised
        /// name for any candidate — so the destination is knowable a second before the game gets
        /// there. That is what is announced.
        ///
        /// The card is still read when it arrives, and <see cref="AnnounceIfChanged"/> compares
        /// the two. If the roster and the card ever disagree the roster is abandoned for the rest
        /// of the session and a warning is logged, so a wrong assumption about how the roster is
        /// ordered costs one wrong name rather than becoming a permanent lie.
        /// </remarks>
        private void AnnounceIndexChange()
        {
            if (!rosterTrusted) return;

            int index = CurrentIndex();
            if (index == lastAnnouncedIndex) return;

            string name = RosterName(index);
            if (string.IsNullOrEmpty(name)) return;

            lastAnnouncedIndex = index;
            announcedFromRoster = name;

            Speech.Say(MenuHelper.Join(name, MenuHelper.FormatPosition(index, RosterSize())),
                SpeechPriority.High);
        }

        /// <summary>The localised name of a candidate, read from the game's own roster.</summary>
        private string RosterName(int index)
        {
            IList shown = GameReflect.GetList(host, "mCandidateShow");
            if (shown == null || index < 0 || index >= shown.Count) return "";

            object container = GameReflect.GetMember(shown[index], "mCandidate");
            if (container == null) return "";

            object which = GameReflect.GetMember(container, "mCandidateInfo");
            if (which == null) return "";

            object data = GameReflect.GetMember(host, "mMenuDatas");
            if (data == null) return "";

            return GameReflect.InvokeResult(data, "GetCandidateTranslation", "", which);
        }

        /// <summary>
        /// Re-reads the card and speaks only if a different candidate is on it.
        /// </summary>
        /// <remarks>
        /// The cheap check comes first and the rebuild only follows a real change, because this
        /// runs every frame. Reading the one name is a single reflected field access; rebuilding
        /// the model reads four and formats three sentences, and doing that sixty times a second
        /// to discover nothing had changed would spend the frame time this was written to save.
        ///
        /// The comparison is also what makes it safe to call at all. The card is repopulated on
        /// entry and on every refresh, not only on a move, so announcing unconditionally would
        /// repeat the same candidate for as long as the player stood still.
        /// </remarks>
        private void AnnounceIfChanged()
        {
            string shown = ShownName();
            if (string.IsNullOrEmpty(shown)) return;

            AccessItem current = Current;
            if (current != null && current.Label == shown) return;

            Refresh();

            AccessItem item = Current;
            if (item == null) return;

            // The card has caught up: say nothing if it agrees with what the roster says about the
            // index it is now on.
            //
            // Compared against the roster's reading of the *current* index rather than against the
            // last thing announced, which is the fix for a false alarm that disabled this outright
            // in testing. The player moved twice before the card had finished catching up with the
            // first move, so the pending prediction described an index the game had already left —
            // "roster said Pablo, card says Chun" was two correct answers to two different
            // questions, not a disagreement.
            if (!string.IsNullOrEmpty(announcedFromRoster))
            {
                announcedFromRoster = "";

                string expected = RosterName(CurrentIndex());
                if (string.IsNullOrEmpty(expected) || expected == shown) return;

                rosterTrusted = false;
                Log.Warn("Candidate roster disagrees with the information card (roster says '" +
                         expected + "' for the current index, card says '" + shown + "'). Falling " +
                         "back to reading the card, which is slower but cannot be wrong.");
            }

            AnnounceCurrent(SpeechPriority.High);
        }

        /// <summary>The name on the information card right now, without building anything.</summary>
        private string ShownName()
        {
            object info = GameReflect.GetMember(host, "mCandidateInfoContainer");
            return info == null ? "" : GameReflect.TextField(info, "mName");
        }

        public override void Rebuild()
        {
            Items.Clear();
            if (host == null) return;

            object info = GameReflect.GetMember(host, "mCandidateInfoContainer");
            if (info == null) return;

            string name = GameReflect.TextField(info, "mName");
            if (string.IsNullOrEmpty(name)) return;

            Items.Add(new AccessItem
            {
                Label = name,
                Detail = MenuHelper.Join(
                    Describe(info, "mAge", Str.CandidateAge),
                    Describe(info, "mJob", Str.Job),
                    Describe(info, "mHobby", Str.Hobby)),
                Tag = name,
                GameIndex = GameReflect.Get(host, "mCurrentSelected", 0)
            });
        }

        /// <summary>
        /// Name plus where this candidate sits in the roster.
        /// </summary>
        /// <remarks>
        /// The position cannot come from the item list, which only ever holds the one candidate
        /// on screen, so it is read from the game's own index and roster size instead.
        /// </remarks>
        public override string DescribeCurrent()
        {
            AccessItem item = Current;
            if (item == null) return Loc.Get(Str.NoItems);

            return MenuHelper.Join(item.Label, MenuHelper.FormatPosition(CurrentIndex(), RosterSize()));
        }

        protected override void AnnounceOpen()
        {
            AccessItem item = Current;
            if (item == null) { Speech.Say(MenuHelper.Join(Name, Loc.Get(Str.NoItems))); return; }

            // Everything on the card the first time, since the player has just arrived and has no
            // other way to know who is in front of them.
            Speech.Say(MenuHelper.Join(DescribeCurrent(), item.Detail), SpeechPriority.High);
        }

        public override void DescribeInFull()
        {
            AccessItem item = Current;
            if (item == null) { Speech.Say(Loc.Get(Str.NoItems)); return; }

            Speech.Say(MenuHelper.Join(DescribeCurrent(), item.Detail), SpeechPriority.High);
        }

        /// <remarks>
        /// Deliberately empty. The carousel is animated — the game spawns and dissolves models as
        /// it turns — so writing its index would leave the number and the figure on screen
        /// disagreeing. The arrows, which the game owns, do the moving.
        /// </remarks>
        protected override void ApplySelection(int index)
        {
        }

        protected override void OnReset()
        {
            host = null;
            announcedFromRoster = "";
            lastAnnouncedIndex = -1;

            // rosterTrusted is deliberately not reset. If the roster proved wrong once it will be
            // wrong again for the same reason, and re-enabling it every scene would mean the
            // player hears the wrong name once per visit rather than once per session.
        }

        private int CurrentIndex()
        {
            return GameReflect.Get(host, "mCurrentSelected", 0);
        }

        /// <summary>How many candidates are on offer, or 0 when the roster cannot be read.</summary>
        private int RosterSize()
        {
            IList shown = GameReflect.GetList(host, "mCandidateShow");
            if (shown != null && shown.Count > 0) return shown.Count;

            IList transforms = GameReflect.GetList(host, "mCDTransform");
            return transforms == null ? 0 : transforms.Count;
        }

        private static string Describe(object info, string field, Str key)
        {
            string value = GameReflect.TextField(info, field);
            return string.IsNullOrEmpty(value) ? "" : Loc.Format(key, value);
        }
    }
}
