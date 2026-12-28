using System;
using System.Collections.Generic;
using UnityEngine;

namespace VI_Millionaire
{
    /// <summary>
    /// A windowless screen: the mod's own model of one part of the game, navigated by keyboard
    /// and described by speech.
    /// </summary>
    /// <remarks>
    /// RimWorld Access expresses this as a convention — every screen is a static class that
    /// happens to have <c>IsActive</c>, <c>Open</c>, <c>HandleInput</c> and so on, and a
    /// three-thousand-line if-chain calls them by name. That works, but nothing stops a screen
    /// from quietly omitting a member, and the dispatcher has to be edited for every new screen.
    ///
    /// Here the contract is a real base class and screens register themselves, so the router
    /// needs no knowledge of any individual screen and a missing member is a compile error.
    ///
    /// The important design rule: a screen owns a model (<see cref="Items"/>) and a cursor
    /// (<see cref="SelectedIndex"/>), and it pushes the cursor down into the game through
    /// <see cref="ApplySelection"/> rather than following the game's own highlight. That is what
    /// makes navigation work identically on every screen, and what lets the mod describe items
    /// the player is not currently sitting on.
    /// </remarks>
    public abstract class AccessScreen
    {
        private readonly TypeaheadSearchHelper typeahead = new TypeaheadSearchHelper();

        protected List<AccessItem> Items = new List<AccessItem>();

        private int selectedIndex;
        private bool isActive;

        /// <summary>Short name spoken when the screen opens and by the "where am I" key.</summary>
        public abstract string Name { get; }

        /// <summary>
        /// Whether the game object this screen describes is on screen right now. The router uses
        /// this to close a screen the player left by a route the mod did not see.
        /// </summary>
        public virtual bool StillValid
        {
            get { return true; }
        }

        public bool IsActive
        {
            get { return isActive; }
        }

        public int Count
        {
            get { return Items == null ? 0 : Items.Count; }
        }

        public int SelectedIndex
        {
            get { return selectedIndex; }
            protected set { selectedIndex = value; }
        }

        public AccessItem Current
        {
            get
            {
                if (Items == null || selectedIndex < 0 || selectedIndex >= Items.Count) return null;
                return Items[selectedIndex];
            }
        }

        protected TypeaheadSearchHelper Typeahead
        {
            get { return typeahead; }
        }

        /// <summary>
        /// Whether plain letter keys search this screen. Off for short lists, so the letters stay
        /// free for the information hotkeys during a question.
        /// </summary>
        public virtual bool SupportsTypeahead
        {
            get { return AccessSettings.Typeahead && Count >= AccessSettings.TypeaheadMinItems; }
        }

        /// <summary>
        /// Whether the mod moves the cursor itself, or follows the game's.
        /// </summary>
        /// <remarks>
        /// This is the one place the port has to diverge from RimWorld Access. There, input
        /// arrives as an IMGUI event and <c>Event.Use()</c> genuinely takes it away from the
        /// game, so a windowless state can own the arrow keys outright. Unity's legacy
        /// <c>Input.GetKeyDown</c> has no such thing: the game polls the same key we did, in the
        /// same frame, whatever we do about it. A screen that also moved its own cursor would
        /// move twice per keypress.
        ///
        /// So incremental movement belongs to the game on any screen the game already navigates,
        /// and the mod follows it through <see cref="FollowGameIndex"/> and describes it from the
        /// model. Absolute jumps — Home, End, type-to-search — remain the mod's, because they set
        /// the index once rather than competing with the game frame by frame.
        ///
        /// Screens the game provides no cursor for at all — the prize ladder, a review list —
        /// set this true and own their arrows outright, since there is nothing to collide with.
        /// </remarks>
        public virtual bool OwnsCursor
        {
            get { return false; }
        }

        /// <summary>
        /// Whether left and right move the cursor. Only consulted when <see cref="OwnsCursor"/>
        /// is true; otherwise the game decides what its own arrows mean.
        /// </summary>
        public virtual bool HorizontalNavigation
        {
            get { return false; }
        }

        /// <summary>Whether Escape closes this screen or is passed through to the game.</summary>
        public virtual bool ClosesOnBack
        {
            get { return true; }
        }

        /// <summary>Screen-specific keys, listed by the help key while this screen is open.</summary>
        public virtual IEnumerable<string> ExtraKeyHelp
        {
            get { yield break; }
        }

        // ------------------------------------------------------------ lifecycle

        /// <summary>
        /// Rebuilds <see cref="Items"/> from the game. Called on open, and again whenever the
        /// game tells us the underlying data changed.
        /// </summary>
        public abstract void Rebuild();

        /// <summary>
        /// Pushes the mod's cursor into the game so its visuals follow. A screen that only reads
        /// leaves this empty; one that drives the game overrides it.
        /// </summary>
        protected virtual void ApplySelection(int index)
        {
        }

        /// <summary>What activating the current item does. Return false when nothing happened.</summary>
        protected virtual bool ActivateCurrent()
        {
            AccessItem item = Current;
            if (item == null) return false;

            if (!item.Enabled)
            {
                Speech.Say(MenuHelper.Join(item.Label,
                    string.IsNullOrEmpty(item.DisabledReason) ? Loc.Get(Str.Unavailable) : item.DisabledReason),
                    SpeechPriority.High);
                return true;
            }

            if (item.Activate == null) return false;

            item.Activate();
            return true;
        }

        /// <summary>Left/right when the screen uses them for values rather than movement.</summary>
        protected virtual bool AdjustCurrent(int direction)
        {
            return false;
        }

        public void Open()
        {
            Open(-1);
        }

        /// <summary>
        /// Where the cursor should land when the caller has no opinion. Overridden by screens
        /// that follow the game's own highlight.
        /// </summary>
        /// <remarks>
        /// This runs after <see cref="Rebuild"/>, which is the whole point of it existing. A
        /// mirror-mode screen has to translate the game's index into a list position, and it
        /// cannot do that before the list is built — a closed screen has no items, so the
        /// translation returns 0 and the screen announces its first row no matter where the
        /// game's highlight actually is.
        /// </remarks>
        protected virtual int DefaultStartIndex()
        {
            return 0;
        }

        /// <summary>
        /// Opens at a given cursor position, or at <see cref="DefaultStartIndex"/> when passed a
        /// negative one. The order matters: build the model first so the announcement has
        /// something to describe, then place the cursor, then speak.
        /// </summary>
        public void Open(int startIndex)
        {
            try
            {
                Rebuild();
            }
            catch (Exception ex)
            {
                Log.Exception(Name + ".Rebuild", ex);
                Items = new List<AccessItem>();
            }

            if (startIndex < 0)
            {
                try { startIndex = DefaultStartIndex(); }
                catch (Exception ex) { Log.Exception(Name + ".DefaultStartIndex", ex); startIndex = 0; }
            }

            selectedIndex = MenuHelper.Clamp(startIndex, Count);
            isActive = true;
            typeahead.ClearSearch();

            OnOpened();

            // A screen taking over supersedes whatever was queued behind it. Without this, two
            // screens opening in the same frame — which happens when the game raises a popup as
            // it shows the screen underneath — are glued into one run-on utterance that describes
            // both at once, and reads as self-contradictory when their statuses differ.
            Speech.DiscardPending();

            AnnounceOpen();
        }

        public void Close()
        {
            if (!isActive) return;

            isActive = false;
            selectedIndex = 0;
            typeahead.ClearSearch();

            try
            {
                OnClosed();
            }
            catch (Exception ex)
            {
                Log.Exception(Name + ".OnClosed", ex);
            }

            Items = new List<AccessItem>();
        }

        /// <summary>
        /// Called once a frame while this screen is open, for state the game does not announce.
        /// </summary>
        /// <remarks>
        /// Empty by default and meant to stay that way for almost every screen — a game callback
        /// is always the better signal when one exists. Override it only where the callback the
        /// game offers arrives at the end of an animation rather than at the moment the player
        /// acted, and keep the body to a couple of reads: this runs every frame.
        /// </remarks>
        public virtual void Tick()
        {
        }

        protected virtual void OnOpened()
        {
        }

        protected virtual void OnClosed()
        {
        }

        /// <summary>Drops all cached state without announcing. Used on a scene change.</summary>
        public void Reset()
        {
            isActive = false;
            selectedIndex = 0;
            typeahead.ClearSearch();
            Items = new List<AccessItem>();
            OnReset();
        }

        protected virtual void OnReset()
        {
        }

        // ------------------------------------------------------------ announcing

        /// <summary>
        /// What the player hears on entering. A heading, then the focused item, so they know both
        /// where they are and what is under the cursor.
        /// </summary>
        protected virtual void AnnounceOpen()
        {
            if (Count == 0)
            {
                Speech.Say(MenuHelper.Join(Name, Loc.Get(Str.NoItems)));
                return;
            }

            string hint = SupportsTypeahead ? Loc.Get(Str.TypeToSearch) : "";
            Speech.Say(MenuHelper.Join(Name, DescribeCurrent(), hint));
        }

        /// <summary>The focus announcement for the item under the cursor.</summary>
        public virtual string DescribeCurrent()
        {
            AccessItem item = Current;
            if (item == null) return Loc.Get(Str.NoItems);

            string body = item.Describe(selectedIndex, Count);
            if (!typeahead.HasActiveSearch) return body;

            // While searching, the match position replaces the list position: "3 of 40" is not
            // what the player wants to hear when they are two matches into a filter.
            string withoutPosition = MenuHelper.Join(
                string.IsNullOrEmpty(item.Value) ? item.Label : item.Label + ": " + item.Value,
                item.Status);
            return MenuHelper.Join(withoutPosition, typeahead.DescribeMatches());
        }

        public virtual void AnnounceCurrent(SpeechPriority priority = SpeechPriority.Normal)
        {
            Speech.Say(DescribeCurrent(), priority);
        }

        /// <summary>Everything on the screen at once, for the read-all key.</summary>
        public virtual void AnnounceAll()
        {
            if (Count == 0)
            {
                Speech.Say(MenuHelper.Join(Name, Loc.Get(Str.NoItems)));
                return;
            }

            Speech.Say(Name);
            for (int i = 0; i < Items.Count; i++)
            {
                AccessItem item = Items[i];
                if (item == null) continue;
                Speech.Say(MenuHelper.Join(
                    string.IsNullOrEmpty(item.Value) ? item.Label : item.Label + ": " + item.Value,
                    item.Status));
            }
        }

        /// <summary>Where the player is, without moving anything. Bound to F1.</summary>
        public virtual void AnnounceContext()
        {
            Speech.Say(MenuHelper.Join(Name, DescribeCurrent()));
        }

        // ------------------------------------------------------------ movement

        public void MoveTo(int index, bool announce = true)
        {
            if (Count == 0) return;

            int target = MenuHelper.Clamp(index, Count);
            selectedIndex = target;

            try
            {
                ApplySelection(target);
            }
            catch (Exception ex)
            {
                Log.Exception(Name + ".ApplySelection", ex);
            }

            if (announce) AnnounceCurrent();
        }

        public void MoveNext()
        {
            if (Count == 0) { Speech.Say(Loc.Get(Str.NoItems)); return; }

            if (typeahead.HasActiveSearch && !typeahead.HasNoMatches)
            {
                int match = typeahead.GetNextMatch(selectedIndex);
                if (match >= 0) { MoveTo(match); return; }
            }

            int next = MenuHelper.SelectNext(selectedIndex, Count);
            if (next == selectedIndex)
            {
                // Clamped at the end. Say so rather than re-reading the same line, which reads as
                // a dropped keypress.
                Speech.Say(MenuHelper.Join(Loc.Get(Str.EndOfList), DescribeCurrent()));
                return;
            }
            MoveTo(next);
        }

        public void MovePrevious()
        {
            if (Count == 0) { Speech.Say(Loc.Get(Str.NoItems)); return; }

            if (typeahead.HasActiveSearch && !typeahead.HasNoMatches)
            {
                int match = typeahead.GetPreviousMatch(selectedIndex);
                if (match >= 0) { MoveTo(match); return; }
            }

            int previous = MenuHelper.SelectPrevious(selectedIndex, Count);
            if (previous == selectedIndex)
            {
                Speech.Say(MenuHelper.Join(Loc.Get(Str.StartOfList), DescribeCurrent()));
                return;
            }
            MoveTo(previous);
        }

        // ------------------------------------------------------------ input

        /// <summary>
        /// Handles one keypress. Returns true when the mod consumed it, which stops the router
        /// and suppresses the game's own handling of that key for the frame.
        /// </summary>
        public virtual bool HandleKey(AccessKey key)
        {
            if (!isActive) return false;

            if (key.Code == KeyCode.Escape && typeahead.HasActiveSearch)
            {
                typeahead.ClearSearchAndAnnounce();
                return true;
            }

            if (key.Code == KeyCode.Backspace && typeahead.HasActiveSearch)
            {
                int index;
                if (typeahead.ProcessBackspace(MenuHelper.LabelsOf(Items), out index) && index >= 0) MoveTo(index);
                else AnnounceCurrent();
                return true;
            }

            if (key.Plain)
            {
                switch (key.Code)
                {
                    case KeyCode.UpArrow:
                        if (!OwnsCursor || HorizontalNavigation) break;
                        MovePrevious();
                        return true;

                    case KeyCode.DownArrow:
                        if (!OwnsCursor || HorizontalNavigation) break;
                        MoveNext();
                        return true;

                    case KeyCode.LeftArrow:
                        if (!OwnsCursor) break;
                        if (HorizontalNavigation) { MovePrevious(); return true; }
                        return AdjustCurrent(-1);

                    case KeyCode.RightArrow:
                        if (!OwnsCursor) break;
                        if (HorizontalNavigation) { MoveNext(); return true; }
                        return AdjustCurrent(1);

                    // Home, End and type-to-search stay ours even when the game owns the arrows:
                    // they set the index once rather than stepping it, so they cannot fight the
                    // game's own per-frame movement.
                    case KeyCode.Home:
                        MoveTo(MenuHelper.JumpToFirst());
                        return true;

                    case KeyCode.End:
                        MoveTo(MenuHelper.JumpToLast(Count));
                        return true;

                    case KeyCode.Space:
                        DescribeInFull();
                        return true;
                }

                if (key.IsEnter) return ActivateCurrent();
            }

            if (SupportsTypeahead && key.Plain && key.IsLetterOrDigit)
            {
                int index;
                if (typeahead.ProcessCharacterInput(key.Character, MenuHelper.LabelsOf(Items), out index))
                {
                    if (index >= 0) MoveTo(index);
                }
                else
                {
                    Speech.Say(Loc.Format(Str.NoMatchesFor, typeahead.LastFailedSearch));
                }
                return true;
            }

            return false;
        }

        /// <summary>
        /// Moves our cursor to wherever the game just put its own, and announces it if it moved.
        /// </summary>
        /// <remarks>
        /// This is how a mirror-mode screen stays in step. It is driven from a postfix on the
        /// game's own move or highlight method, so it fires for every route the game offers —
        /// keyboard, controller and mouse alike — rather than only the keys the mod watches.
        ///
        /// The "did it actually move" check is what keeps it quiet: several of these game methods
        /// are called every frame, and announcing unconditionally is what made the old lobby
        /// counter repeat itself until nothing else could be heard.
        /// </remarks>
        public void FollowGameIndex(int gameIndex, bool announce = true)
        {
            if (!isActive || Items == null) return;

            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i] == null || Items[i].GameIndex != gameIndex) continue;
                if (i == selectedIndex) return;

                selectedIndex = i;
                typeahead.ClearSearch();
                if (announce) AnnounceCurrent();
                return;
            }
        }

        /// <summary>Reads the focused item with its detail text. Bound to Space.</summary>
        public virtual void DescribeInFull()
        {
            AccessItem item = Current;
            if (item == null) { Speech.Say(Loc.Get(Str.NoItems)); return; }
            Speech.Say(item.DescribeInFull(selectedIndex, Count), SpeechPriority.High);
        }

        /// <summary>
        /// Rebuilds the model in place, keeping the cursor on the same item where possible.
        /// Used when the game changes the underlying data — a lifeline removing answers, a pack
        /// being bought — without the screen closing.
        /// </summary>
        public void Refresh(bool announce = false)
        {
            if (!isActive) return;

            object previousTag = Current != null ? Current.Tag : null;
            int previousIndex = selectedIndex;

            try
            {
                Rebuild();
            }
            catch (Exception ex)
            {
                Log.Exception(Name + ".Rebuild", ex);
                return;
            }

            int restored = -1;
            if (previousTag != null)
            {
                for (int i = 0; i < Items.Count; i++)
                {
                    if (Items[i] != null && Equals(Items[i].Tag, previousTag)) { restored = i; break; }
                }
            }

            selectedIndex = MenuHelper.Clamp(restored >= 0 ? restored : previousIndex, Count);
            if (announce) AnnounceCurrent();
        }

        /// <summary>Plain-text snapshot of the whole screen, for the diagnostic dump key.</summary>
        public virtual string Dump()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine("Screen: " + Name);
            sb.AppendLine("Items: " + Count + ", cursor at " + selectedIndex);
            for (int i = 0; i < Count; i++)
            {
                AccessItem item = Items[i];
                sb.Append(i == selectedIndex ? " > " : "   ");
                sb.AppendLine(item == null ? "(null)" : item.ToString() + (item.Enabled ? "" : "  [disabled]"));
            }
            return sb.ToString();
        }
    }
}
