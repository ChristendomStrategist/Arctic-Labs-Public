using System;
using System.Collections;
using System.Collections.Generic;

namespace VI_Millionaire
{
    /// <summary>
    /// Choosing which question packs a round draws from, and buying the ones you do not own.
    /// </summary>
    /// <remarks>
    /// The old version got the hardest part right — it did say whether a pack was purchased — and
    /// then left out everything a player needs to act on it. It invited you to buy a pack without
    /// ever saying the price or your balance. It never said how many packs you had chosen against
    /// the minimum unless you happened to move the cursor onto the Continue button. And the
    /// Continue button itself was announced by a special case rather than being part of the list,
    /// so it had no position and there was no way to tell it was there.
    ///
    /// The game uses index -1 for Continue. Here it is an ordinary item at the end of the list
    /// with <see cref="AccessItem.Enabled"/> set from whether the minimum is met, so the reason it
    /// cannot be pressed is spoken when the player tries.
    /// </remarks>
    public sealed class PackSelectionScreen : AccessScreen
    {
        public static readonly PackSelectionScreen Instance = new PackSelectionScreen();

        /// <summary>The game's index for the Continue button.</summary>
        private const int ContinueGameIndex = -1;

        private object host;

        /// <summary>Frame on which a pack toggle already spoke, so the cursor read stays quiet.</summary>
        private int suppressFollowUntilFrame = -1;

        /// <summary>
        /// Whether the player has actually touched this screen, rather than the game having built
        /// it.
        /// </summary>
        /// <remarks>
        /// The distinction the buy prompt needs, and the only one found that holds. Six were tried
        /// against the screen's own appearance and state and every one of them failed, because
        /// during the loading scene the pack picker is indistinguishable from a pack picker in
        /// use: alive, enabled, populated, its popup's text and highlight images all switched on
        /// from the prefab, its own owner not yet in existence to be asked, and the loading screen
        /// already gone by the moment it fires. That is how a purchase confirmation came to be the
        /// first thing a new player heard, announced over the language picker.
        ///
        /// Input is the thing the game cannot fake. Reaching a buy prompt for real means pressing
        /// Enter on a pack, so a screen nobody has pressed anything on has no business raising
        /// one. Toggling and buying count too, so a mouse still works.
        /// </remarks>
        public bool HasBeenTouched { get; private set; }

        /// <summary>
        /// Whether the focused row is a pack the player does not own yet.
        /// </summary>
        /// <remarks>
        /// The only honest test of whether a buy prompt belongs on screen. The popup's own
        /// appearance cannot answer it — its highlight images are drawn from the prefab and never
        /// go out — so a prompt opened on the strength of them opened over the Continue button and
        /// then stayed there for three minutes, announcing itself as "NEXT, price 9999" and taking
        /// the pack list's cursor with it. Every arrow press after that went to the game's grid
        /// instead of the mod's list, which is what made the packs jump from 25 to 29 and back.
        ///
        /// A prompt to buy something can only be real when the cursor is on something buyable.
        /// </remarks>
        public bool CurrentIsUnpurchasedPack
        {
            get
            {
                AccessItem item = Current;
                if (item == null || host == null) return false;
                if (item.GameIndex == ContinueGameIndex) return false;

                object pack = GameReflect.GetListItem(host, "mAllPacks", item.GameIndex);
                if (pack == null) return false;

                return !GameReflect.Get(pack, "mBought", false);
            }
        }

        private PackSelectionScreen()
        {
        }

        public override string Name
        {
            get { return "Question packs"; }
        }

        /// <summary>
        /// Live only while the gameplay menu is actually showing this sub-step.
        /// </summary>
        /// <remarks>
        /// The mode list, the difficulty list, the pack picker and the candidate carousel are all
        /// children of <c>MenuGameplay</c> and all exist at once; they are alternatives, not
        /// layers. Judging this by <c>IsLive</c> alone left several of them open together, so the
        /// candidate carousel went on announcing itself from underneath the pack list and keys
        /// meant for one screen were answered by another.
        ///
        /// <c>MenuGameplay.mCurrent</c> is the game's own answer to which one is showing, so the
        /// stack now follows it and the others close themselves.
        /// </remarks>
        public override bool StillValid
        {
            get { return GameReflect.IsLive(host) && MenuFlow.IsShowingSubStep(host); }
        }

        /// <summary>
        /// The mod walks this list one pack at a time, moving on the key press.
        /// </summary>
        /// <remarks>
        /// The packs are laid out as a grid, so the game's down arrow jumps a whole row. With
        /// twenty-nine packs that turns "read the list" into an exercise in mental cartography
        /// for no benefit: the order on screen is not information, it is layout.
        ///
        /// Owning the cursor is safe because <c>PackSelection.MoveInMenuPack</c> is declined for
        /// as long as this screen is the focused one, so the game cannot move as well.
        /// <see cref="GridNavigation"/> has the reasoning, including why anything short of an
        /// unconditional decline lets a second move through.
        /// </remarks>
        public override bool OwnsCursor
        {
            get { return true; }
        }

        /// <summary>Left and right walk the same straight line as up and down.</summary>
        protected override bool AdjustCurrent(int direction)
        {
            if (direction < 0) MovePrevious();
            else MoveNext();
            return true;
        }

        public override bool ClosesOnBack
        {
            get { return false; }
        }

        public override IEnumerable<string> ExtraKeyHelp
        {
            get
            {
                yield return "Space selects a pack you own, or buys one you do not";
                yield return "Enter continues with the packs you have chosen, from anywhere in the list";
            }
        }

        /// <summary>
        /// Space toggles a pack; Enter is reserved for continuing.
        /// </summary>
        /// <remarks>
        /// The game puts both on Enter, so the only way to start a round was to walk all the way
        /// down to the Continue button at the end of twenty-nine packs — every time, and with no
        /// way to shortcut it. Splitting them is the difference between choosing packs and
        /// enduring them.
        ///
        /// Space is the right half to move: it was reading the price and balance aloud, and those
        /// are already in the row's own announcement, so nothing is lost.
        /// </remarks>
        public override bool HandleKey(AccessKey key)
        {
            HasBeenTouched = true;

            if (key.Code == UnityEngine.KeyCode.Space && key.Plain && !Typeahead.HasActiveSearch)
            {
                ToggleCurrent();
                return true;
            }

            return base.HandleKey(key);
        }

        /// <summary>
        /// Selects, deselects or buys the focused pack, through the game's own handler.
        /// </summary>
        /// <remarks>
        /// <c>SelectUnselect</c> is an action rather than one of the game's polled
        /// <c>*Button</c> input handlers, so invoking it directly does what it says. It covers
        /// buying as well as toggling, because that is the same decision the game makes when the
        /// cursor is on a pack the player does not own.
        ///
        /// Nothing is announced here. The game answers with its own <c>Activate</c>,
        /// <c>DeActivate</c> or <c>Buy</c> callback, and those already speak — saying anything
        /// now would only talk over them.
        /// </remarks>
        private void ToggleCurrent()
        {
            AccessItem item = Current;
            if (item == null || host == null) return;

            if (item.GameIndex == ContinueGameIndex)
            {
                // Nothing to toggle on the Continue button; tell them what it is for instead.
                Speech.Say(MenuHelper.Join(item.Label, item.Enabled ? "" : item.DisabledReason),
                    SpeechPriority.High);
                return;
            }

            GameReflect.Set(host, "mCurrentIndex", item.GameIndex);

            if (!GameReflect.Invoke(host, "SelectUnselect"))
            {
                Log.Warn("PackSelection.SelectUnselect could not be called; Space cannot toggle packs.");
            }
        }

        /// <summary>
        /// Opens the pack list, and announces it again if the mod already had it open.
        /// </summary>
        /// <remarks>
        /// The re-announcement is the fix for the pack picker being reported as unreachable.
        /// The game builds and highlights this screen during the loading scene, long before the
        /// player can get to it, and the mod opened it then; so by the time they really arrived,
        /// the screen was already on the stack and this refreshed it in silence. The player was
        /// standing on a menu that had never been read to them.
        ///
        /// Answering an already-open screen with an announcement rather than a silent refresh is
        /// safe because this is only reached from <c>StartStep</c> — the game saying the screen is
        /// starting, which is not something it does every frame.
        /// </remarks>
        public void OpenOrRefresh(object packSelection)
        {
            host = packSelection;

            if (ScreenStack.IsOpen(this))
            {
                Refresh();
                AnnounceContext();
                return;
            }

            ScreenStack.Push(this);
        }

        public void OnGameMoved(object packSelection)
        {
            host = packSelection;
            if (!ScreenStack.IsOpen(this)) return;

            // A pack's own state can change without the cursor moving — buying one, or toggling
            // it in and out of the round — so the model is rebuilt before following the index.
            Refresh();
            FollowGameIndex(CurrentGameIndex(), announce: CurrentFrame() != suppressFollowUntilFrame);
        }

        public override void Rebuild()
        {
            Items.Clear();
            if (host == null) return;

            IList packs = GameReflect.GetList(host, "mAllPacks");
            string balance = BalanceText();

            // One shared price panel serves the whole screen, so its contents belong to whichever
            // pack the game is highlighting — attaching it to every row would put the focused
            // pack's price on all of them.
            int focused = CurrentGameIndex();
            string focusedPrice = PriceText();

            if (packs != null)
            {
                for (int i = 0; i < packs.Count; i++)
                {
                    object pack = packs[i];

                    string label = GameReflect.TextField(pack, "mText");
                    if (string.IsNullOrEmpty(label)) continue;

                    bool bought = GameReflect.Get(pack, "mBought", false);
                    bool selected = GameReflect.Get(pack, "mSelected", false);
                    string price = i == focused ? focusedPrice : "";

                    Items.Add(new AccessItem
                    {
                        Label = label,
                        Status = StatusFor(bought, selected, price),
                        Detail = DetailFor(bought, price, balance),
                        Tag = label,
                        GameIndex = i
                    });
                }
            }

            AddContinueItem();
        }

        /// <summary>
        /// Continue as a real list entry rather than a special case, so it has a position and a
        /// spoken reason when it is not yet usable.
        /// </summary>
        private void AddContinueItem()
        {
            int selected = GameReflect.Get(host, "mSelected", 0);
            int minimum = GameReflect.Get(host, "mMinToSelect", 0);
            bool ready = selected >= minimum;

            Items.Add(new AccessItem
            {
                Label = ContinueLabel(),

                // No status when it is usable: the count belongs in the screen's opening
                // announcement, and repeating it on the button made every reading of Continue
                // carry a number that had nothing to do with the button.
                Status = "",
                Enabled = ready,
                DisabledReason = Loc.Format(Str.NeedMorePacks, minimum),
                Tag = "continue",
                GameIndex = ContinueGameIndex
            });
        }

        protected override void AnnounceOpen()
        {
            int selected = GameReflect.Get(host, "mSelected", 0);

            Speech.Say(MenuHelper.Join(Name, Loc.Format(Str.PacksChosen, selected), DescribeCurrent()),
                SpeechPriority.High);
        }

        protected override void ApplySelection(int index)
        {
            AccessItem item = Current;
            if (item == null || host == null) return;

            GridNavigation.NoteVerticalMove();
            GameReflect.Set(host, "mCurrentIndex", item.GameIndex);

            // Redraw, so the highlight a sighted onlooker sees keeps up with the cursor the mod
            // is driving. HighlightSelected only paints; unlike MoveInMenuPack it does not read
            // the arrow keys, so calling it cannot make the selection move a second time.
            GameReflect.Invoke(host, "HighlightSelected");
        }

        /// <summary>
        /// Blocks Continue while the minimum is unmet, and otherwise lets the key reach the game.
        /// </summary>
        /// <summary>
        /// Enter continues, from wherever the cursor happens to be.
        /// </summary>
        /// <remarks>
        /// The cursor is moved onto Continue and the key is then let through to the game, which
        /// commits from the index the mod just wrote. That works because the mod's own update runs
        /// before the game's scripts, so by the time the game reads Enter it is already looking at
        /// the Continue index.
        ///
        /// Toggling moved to Space, so this no longer has to guess which of the two the player
        /// meant — and reaching Continue no longer means walking to the end of twenty-nine packs.
        /// </remarks>
        protected override bool ActivateCurrent()
        {
            AccessItem continueItem = Count > 0 ? Items[Count - 1] : null;
            if (continueItem == null) return false;

            if (!continueItem.Enabled)
            {
                Speech.Say(MenuHelper.Join(continueItem.Label, continueItem.DisabledReason),
                    SpeechPriority.High);
                return true;
            }

            // Silently, because the game is about to leave this screen and announce the next one.
            if (SelectedIndex != Count - 1) MoveTo(Count - 1, announce: false);

            return false;
        }

        protected override void OnClosed()
        {
            HasBeenTouched = false;
        }

        protected override void OnReset()
        {
            host = null;
            HasBeenTouched = false;
        }

        // ------------------------------------------------------------ announcements from the game

        public void OnPackActivated(object pack)
        {
            Announce(pack, Loc.Get(Str.Selected));
        }

        public void OnPackDeactivated(object pack)
        {
            Announce(pack, Loc.Get(Str.NotSelected));
        }

        public void OnPackBought(object pack)
        {
            Announce(pack, MenuHelper.Join(Loc.Get(Str.Purchased), Loc.Format(Str.Balance, BalanceText())));
        }

        /// <summary>
        /// Reports a pack changing state, and claims the frame so nothing else describes it too.
        /// </summary>
        /// <remarks>
        /// Toggling a pack made the game fire both its highlight callback and its activate
        /// callback in one frame. The mod answered both, and since a frame's announcements are
        /// spoken as one utterance the player heard the row described from its pre-toggle state
        /// followed by the new state — "DC Comics, purchased, selected, 1 of 29. DC Comics, not
        /// selected". Two readings of one row, contradicting each other, on every press.
        ///
        /// The toggle is the more informative of the two, so it wins and suppresses the other for
        /// that frame.
        /// </remarks>
        private void Announce(object pack, string what)
        {
            try
            {
                // Deliberately does NOT count as the player having touched the screen. Toggling a
                // pack looks like a person's doing, but the game also calls Activate on every
                // pack it restores from the save while building the scene — so trusting it here
                // handed the buy prompt the very permission this flag exists to withhold, and put
                // the purchase confirmation back over the language picker.
                if (ScreenStack.IsOpen(this)) Refresh();

                string label = GameReflect.TextField(pack, "mText");
                suppressFollowUntilFrame = CurrentFrame();

                Speech.Say(MenuHelper.Join(label, what), SpeechPriority.High);
            }
            catch (Exception ex)
            {
                Log.Exception("PackSelectionScreen.Announce", ex);
            }
        }

        private static int CurrentFrame()
        {
            try { return UnityEngine.Time.frameCount; }
            catch { return -1; }
        }

        // ------------------------------------------------------------ helpers

        private int CurrentGameIndex()
        {
            return GameReflect.Get(host, "mCurrentIndex", 0);
        }

        /// <summary>Land on whatever the game already has highlighted, not on row one.</summary>
        protected override int DefaultStartIndex()
        {
            return IndexOfGameIndex(CurrentGameIndex());
        }

        private int IndexOfGameIndex(int gameIndex)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].GameIndex == gameIndex) return i;
            }
            return 0;
        }

        private static string StatusFor(bool bought, bool selected, string price)
        {
            if (!bought)
            {
                return MenuHelper.Join(Loc.Get(Str.NotPurchased),
                    string.IsNullOrEmpty(price) ? "" : Loc.Format(Str.Price, price),
                    Loc.Get(Str.PressSpaceToBuy));
            }

            return MenuHelper.Join(Loc.Get(Str.Purchased),
                selected ? Loc.Get(Str.Selected) : Loc.Get(Str.NotSelected));
        }

        private static string DetailFor(bool bought, string price, string balance)
        {
            if (bought || string.IsNullOrEmpty(balance)) return "";
            return MenuHelper.Join(
                string.IsNullOrEmpty(price) ? "" : Loc.Format(Str.Price, price),
                Loc.Format(Str.Balance, balance));
        }

        /// <summary>
        /// The price shown for the pack in focus.
        /// </summary>
        /// <remarks>
        /// A <c>SimplePackHandler</c> carries no price of its own — the screen has one shared
        /// <c>mPriceInfo</c> panel that it repopulates as its highlight moves. So this is read
        /// from the screen, and it is only meaningful for the item the game is currently
        /// highlighting, which is why it goes in the focused row's detail rather than being
        /// attached to every row.
        /// </remarks>
        private string PriceText()
        {
            object priceInfo = GameReflect.GetMember(host, "mPriceInfo");
            return priceInfo == null ? "" : GameReflect.TextField(priceInfo, "mPriceAmount");
        }

        /// <summary>The game's own label for the Continue button, rather than an English word.</summary>
        private string ContinueLabel()
        {
            string label = GameReflect.TextField(host, "mContinueText");
            return string.IsNullOrEmpty(label) ? "Continue" : label;
        }

        private string BalanceText()
        {
            return Gameplay.Balance(host);
        }
    }
}
