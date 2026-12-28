using System;
using System.Collections;
using System.Collections.Generic;

namespace VI_Millionaire
{
    /// <summary>
    /// The shop: the packs on sale, what they cost, what the player can afford, and the buy
    /// prompt that sits on top of it.
    /// </summary>
    /// <remarks>
    /// Four separate silences in the old version, and they are all the same shape — the mod
    /// described one label and nothing else about the situation.
    ///
    /// It kept a static <c>lastSelectedIndex</c> and refused to speak whenever the game
    /// highlighted the index it already held. Leaving the shop never cleared that static, and
    /// re-entering the shop re-highlights the item you left on, so coming back announced nothing
    /// at all. To a blind player an unresponsive screen and a crashed game sound identical. There
    /// is no static here: the model is rebuilt on entry and the screen announces itself, every
    /// time, because <see cref="AccessScreen.Open(int)"/> always announces.
    ///
    /// It never said the balance, so the price it did read had nothing to be measured against.
    /// The balance is this screen's <see cref="Name"/>, which means entering the shop, pressing
    /// F1 and reading the on-screen banner all state it.
    ///
    /// It said nothing whatsoever after a purchase — no confirmation, no new balance, and no
    /// message when the game refused the sale because the player could not afford it. The buy
    /// prompt below reports the outcome when it closes.
    ///
    /// And the price it read came from <c>mShopInfos</c>, one shared info panel that the game
    /// repopulates as its highlight moves, rather than from the item being described. See
    /// <see cref="PriceOf"/>.
    /// </remarks>
    public sealed class ShopScreen : AccessScreen
    {
        public static readonly ShopScreen Instance = new ShopScreen();

        /// <summary>The live MenuShop this screen is describing.</summary>
        private object host;

        /// <summary>
        /// True while <see cref="ApplySelection"/> is calling the game's own highlight method.
        /// The game calls back into our postfix from inside that call, and without this guard the
        /// screen would treat its own cursor move as a move the game made and re-announce it.
        /// </summary>
        private bool driving;

        private ShopScreen()
        {
        }

        /// <summary>
        /// The player's balance.
        /// </summary>
        /// <remarks>
        /// No <see cref="Str"/> member names the shop and <c>Loc.cs</c> is not this file's to
        /// extend, so the heading carries the one fact the player most needs on entry instead of
        /// a bare title. It is read live, so it is already correct after a purchase.
        /// </remarks>
        public override string Name
        {
            get { return Loc.Format(Str.Balance, MoneyText()).Trim(); }
        }

        /// <summary>
        /// Closes the screen when the shop object goes away — including when the player leaves by
        /// a route the mod never sees, which is what keeps the mod from eating keys afterwards.
        /// </summary>
        public override bool StillValid
        {
            get { return GameReflect.IsLive(host); }
        }

        /// <summary>
        /// Escape belongs to the game: it is how the shop is left. Closing our screen here instead
        /// would leave the mod's model and the game's visible screen pointing at different things.
        /// </summary>
        public override bool ClosesOnBack
        {
            get { return false; }
        }

        public override IEnumerable<string> ExtraKeyHelp
        {
            get
            {
                yield return "Up and down move through the packs. Enter opens the buy prompt. Escape leaves the shop";
            }
        }

        // ------------------------------------------------------------ lifecycle

        /// <summary>Opens at whatever the game is already highlighting, so the two agree.</summary>
        /// <remarks>
        /// The guard matters because two different game callbacks route here — the shop's start
        /// step and its enable — and both may fire on one entry. Without it the second call lands
        /// on the already-on-top branch of <see cref="ScreenStack.Push"/> and re-announces, so the
        /// player hears the balance, the item and the position twice in one breath.
        /// </remarks>
        public void Open(object menuShop)
        {
            if (ScreenStack.IsOpen(this) && ReferenceEquals(host, menuShop))
            {
                Refresh();
                return;
            }

            host = menuShop;

            // The shop's display order is its array order, so the game's index is our index.
            int gameIndex = GameReflect.Get(host, "mCurrentSelected", 0);
            ScreenStack.Push(this, gameIndex < 0 ? 0 : gameIndex);
        }

        public override void Rebuild()
        {
            Items.Clear();
            if (host == null) return;

            IList entries = GameReflect.GetList(host, "mShopChoices");
            if (entries == null) return;

            int highlighted = GameReflect.Get(host, "mCurrentSelected", -1);

            for (int i = 0; i < entries.Count; i++)
            {
                object entry = entries[i];
                if (entry == null) continue;

                bool bought = IsBought(entry);
                string price = bought ? "" : PriceOf(entry, i == highlighted);

                Items.Add(new AccessItem
                {
                    Label = GameReflect.TextField(entry, "mText"),
                    Status = MenuHelper.Join(
                        Loc.Get(bought ? Str.Purchased : Str.NotPurchased),
                        PurchaseText.Money(Str.Price, price)),

                    // A purchased pack stays enabled. The game decides what a second Enter on it
                    // does; the mod's job is to say that it is already owned, not to block a key
                    // on a guess about the game's rules.
                    Enabled = true,

                    // The shop list does not reorder, so the index is a stable identity for the
                    // cursor to be restored onto after a Refresh. The entries are structs in at
                    // least one build of the game, and comparing freshly boxed structs is a worse
                    // identity than the position they came from.
                    Tag = i,
                    GameIndex = i
                });
            }
        }

        /// <summary>Pushes our cursor into the game, then rereads the panel it repopulated.</summary>
        protected override void ApplySelection(int index)
        {
            AccessItem item = Current;
            if (host == null || item == null) return;

            driving = true;
            try
            {
                GameReflect.Set(host, "mCurrentSelected", item.GameIndex);
                GameReflect.Invoke(host, "HighlightSelected");
            }
            finally
            {
                driving = false;
            }

            // Rebuild after the move rather than before it. The game fills its shared info panel
            // from the highlight we have just set, so this is the moment at which that panel
            // describes the item we are about to announce.
            Refresh();
        }

        protected override void OnReset()
        {
            host = null;
            driving = false;
            HasBeenTouched = false;
        }

        protected override void OnClosed()
        {
            HasBeenTouched = false;
        }

        /// <summary>
        /// Whether anybody has actually pressed a key on the shop, as opposed to the game having
        /// built it.
        /// </summary>
        /// <remarks>
        /// The shop and everything in it is constructed and highlighted while the menu scene
        /// loads, and by every measure available at that moment it is indistinguishable from a
        /// shop in use — alive, enabled, populated, its confirmation popup's text and highlight
        /// images all switched on straight from the prefab, its owner not yet in existence to be
        /// asked, and the loading screen already gone. That is how a purchase confirmation came to
        /// be the very first thing a new player heard, announced over the language picker, and
        /// again on the way back from every match.
        ///
        /// A keypress is the one thing the scene build cannot produce. Note that a pack being
        /// toggled is <em>not</em> enough: the game calls that on every pack it restores from the
        /// save while loading.
        /// </remarks>
        public bool HasBeenTouched { get; private set; }

        /// <remarks>
        /// The flag is set for <em>any</em> key, not only the ones the mod acts on, and that
        /// distinction is the whole bug it was introduced with. The shop mirrors the game's
        /// cursor, so the arrows are deliberately left to the game and <c>HandleKey</c> returns
        /// false for them — which meant a player could walk the entire shop without this ever
        /// becoming true, and the purchase confirmation stayed suppressed for good.
        ///
        /// Reaching this method at all means the shop is the focused screen and a key went down
        /// on it, which is exactly the question being asked.
        /// </remarks>
        public override bool HandleKey(AccessKey key)
        {
            HasBeenTouched = true;
            return base.HandleKey(key);
        }

        // ------------------------------------------------------------ game callbacks

        /// <summary>The game highlighted a shop entry. Opens, follows or closes the buy prompt.</summary>
        public void OnHighlightSelected(object menuShop)
        {
            if (menuShop == null) return;

            // Our own ApplySelection triggered this; nothing to do but let it finish.
            if (driving) return;

            if (!ReferenceEquals(host, menuShop) || !ScreenStack.IsOpen(this))
            {
                Open(menuShop);
                return;
            }

            // The game has left the buy prompt and gone back to the list.
            if (ScreenStack.IsOpen(ShopBuyPromptScreen.Instance))
            {
                ClosePrompt();
                return;
            }

            // The game moved its own highlight — a mouse click or a controller stick, neither of
            // which passes through our router. Follow it so the model never lies about where the
            // cursor is.
            int gameIndex = GameReflect.Get(host, "mCurrentSelected", -1);
            AccessItem current = Current;
            if (current != null && current.GameIndex == gameIndex)
            {
                Refresh();
                return;
            }

            if (gameIndex >= 0 && gameIndex < Count) MoveTo(gameIndex);
            else Refresh();
        }

        /// <summary>The game is showing the buy confirmation. Opens our prompt over this screen.</summary>
        /// <remarks>
        /// The game calls <c>HighlightBuy</c> to initialise the popup's state, not only when the
        /// popup is on screen. Taking the call at face value opened the prompt as the shop itself
        /// opened, and the two announcements merged into one contradictory run-on that said an
        /// item was purchased and then not purchased. The popup's own buttons decide.
        /// </remarks>
        public void OnHighlightBuy(object menuShop)
        {
            if (menuShop == null) return;

            // Nobody has touched the shop, so nobody is buying anything — see HasBeenTouched.
            // This is the gate that finally silenced the purchase confirmation that announced
            // itself over the language picker on a fresh launch.
            if (!HasBeenTouched) { ClosePromptIfOpen(); return; }

            if (!IsBuyPopupShowing(menuShop)) { ClosePromptIfOpen(); return; }

            // The prompt cannot be up without the shop being up, so this also covers the case
            // where the shop opened straight into a confirmation we never saw begin.
            if (!ReferenceEquals(host, menuShop) || !ScreenStack.IsOpen(this)) Open(menuShop);

            AccessItem item = Current;
            if (item == null) return;

            object entry = GameReflect.GetListItem(host, "mShopChoices", item.GameIndex);
            ShopBuyPromptScreen.Instance.OpenOrFollow(host, entry, item.Label, PriceOf(entry, true));
        }

        // ------------------------------------------------------------ helpers

        /// <summary>
        /// Whether the buy confirmation is actually drawn.
        /// </summary>
        /// <remarks>
        /// The popup's two buttons are only rendered while it is up, so their visibility is the
        /// honest test. A build that hides them some other way falls back to assuming the popup is
        /// closed, which costs the prompt announcement rather than producing a false one.
        /// </remarks>
        private static bool IsBuyPopupShowing(object menuShop)
        {
            System.Collections.IList answers = GameReflect.GetList(menuShop, "mShopPopupAnswer");
            if (answers == null) return false;

            for (int i = 0; i < answers.Count; i++)
            {
                if (GameReflect.IsVisible(GameReflect.GetMember(answers[i], "mText"))) return true;
            }

            return false;
        }

        private void ClosePromptIfOpen()
        {
            if (ScreenStack.IsOpen(ShopBuyPromptScreen.Instance)) ClosePrompt();
        }

        /// <summary>The player's balance as the game renders it, currency symbol included.</summary>
        internal string MoneyText()
        {
            return Gameplay.Balance(host);
        }

        /// <summary>True when any of the entry's "bought" badges is enabled.</summary>
        internal static bool IsBought(object entry)
        {
            IList images = GameReflect.GetList(entry, "mBoughtImages");
            if (images == null) return false;

            for (int i = 0; i < images.Count; i++)
            {
                object enabled = GameReflect.GetMember(images[i], "enabled");
                if (enabled is bool && (bool)enabled) return true;
            }

            return false;
        }

        /// <summary>
        /// The price of one entry.
        /// </summary>
        /// <remarks>
        /// The old mod always read <c>mShopInfos.mPriceAmount</c>, a single info panel shared by
        /// the whole shop, and read it while describing an item — so whenever it described an item
        /// the game was not currently highlighting, or described one before the panel had caught
        /// up, it read the previous item's price. Announcing the wrong price in a screen whose
        /// entire purpose is spending money is worse than announcing none.
        ///
        /// So the entry's own price is preferred. Not every build of the game puts one on the
        /// entry, and when it does not there is nothing else to read, so the shared panel is used
        /// as a fallback — but only for the entry the game is highlighting at that moment
        /// (<paramref name="isHighlighted"/>), which is the only entry the panel is describing.
        /// </remarks>
        private string PriceOf(object entry, bool isHighlighted)
        {
            // A ShopPackContainer carries no price of its own — checked against the game, it holds
            // only mOrange, mText, mSelected, mBoughtImages, mBoundaries and mDataValue. The
            // shared info panel is therefore the only source, and it only ever describes the entry
            // the game is currently highlighting.
            if (!isHighlighted) return "";

            object infos = GameReflect.GetMember(host, "mShopInfos");
            return GameReflect.TextField(infos, "mPriceAmount");
        }

        /// <summary>
        /// Takes the buy prompt down. The prompt announces the purchase outcome from its own
        /// <c>OnClosed</c>, so the shop only speaks when there is no outcome to report — a
        /// cancelled prompt still has to say something, or the screen falls silent again.
        /// </summary>
        private void ClosePrompt()
        {
            bool outcomeReported = ShopBuyPromptScreen.Instance.OutcomePending;

            ScreenStack.Close(ShopBuyPromptScreen.Instance, announce: false);
            Refresh();

            if (!outcomeReported) AnnounceCurrent();
        }
    }

    /// <summary>
    /// The shop's buy confirmation, modelled as a two-item screen pushed on top of the shop.
    /// </summary>
    /// <remarks>
    /// Same pattern as <see cref="PauseScreen"/>: our cursor writes the game's own
    /// <c>mToBuy</c> flag and calls its highlight method, and Enter is deliberately not consumed,
    /// because the game commits from that same flag. The mod therefore never needs to know how
    /// buying actually works.
    ///
    /// What it adds over the old version is the announcement after the fact. The old mod read out
    /// "Buy (Yes)" or "Cancel (No)" and then went completely silent: a player who bought something
    /// heard no confirmation and no new balance, and a player who could not afford it heard
    /// nothing to tell them why nothing had happened.
    /// </remarks>
    public sealed class ShopBuyPromptScreen : AccessScreen
    {
        /// <summary>Index of the Buy item. Cancel is the other one.</summary>
        /// <summary>
        /// Where each button sits in the game's own <c>mShopPopupAnswer</c> array.
        /// </summary>
        /// <remarks>
        /// The game puts the negative answer first: element 0 is "NO", element 1 is "YES". The
        /// pause popup is laid out the same way, which is how the original mod described its own
        /// <c>mPausePopupAnswer</c> indices.
        ///
        /// This mattered more than it looks. The prompt used to label its first item from array
        /// element 0 while making that item mean *buy*, so the button that announced itself as
        /// "NO" was the one that spent the money. Label and intent now come from the same slot,
        /// which is the only arrangement that cannot be got backwards.
        /// </remarks>
        private const int CancelItem = 0;
        private const int BuyItem = 1;

        public static readonly ShopBuyPromptScreen Instance = new ShopBuyPromptScreen();

        private object host;
        private object entry;
        private string label = "";
        private string price = "";
        private bool driving;
        private bool outcomePending;

        private ShopBuyPromptScreen()
        {
        }

        /// <summary>True when the player pressed Buy and the result has not been announced yet.</summary>
        public bool OutcomePending
        {
            get { return outcomePending; }
        }

        /// <summary>
        /// What is being bought, what it costs and what the player has — the three facts the
        /// decision needs, spoken as the prompt's heading before either button is described.
        /// </summary>
        public override string Name
        {
            get
            {
                string heading = MenuHelper.Join(
                    label,
                    PurchaseText.Money(Str.Price, price),
                    PurchaseText.Money(Str.Balance, Gameplay.Balance(host)));

                return string.IsNullOrEmpty(heading) ? Loc.Get(Str.PressEnterToBuy) : heading;
            }
        }

        public override bool StillValid
        {
            get { return GameReflect.IsLive(host); }
        }

        /// <summary>Buy and Cancel sit side by side, so left and right move between them.</summary>
        public override bool HorizontalNavigation
        {
            get { return true; }
        }

        /// <summary>Escape dismisses the game's prompt; ours closes when the game returns to the list.</summary>
        public override bool ClosesOnBack
        {
            get { return false; }
        }

        /// <summary>Two items, and the letters must stay free for the information keys.</summary>
        public override bool SupportsTypeahead
        {
            get { return false; }
        }

        public override IEnumerable<string> ExtraKeyHelp
        {
            get
            {
                yield return "Left and right choose. Enter confirms. Escape cancels";
            }
        }

        /// <summary>
        /// Opens the prompt, or follows the game when it moves the prompt's highlight itself.
        /// </summary>
        /// <remarks>
        /// The game calls HighlightBuy for every move inside the prompt, our own moves included.
        /// Re-pushing on each of those would re-read the whole prompt on every keypress, so an
        /// already-open prompt only moves when the game put the highlight somewhere we did not.
        /// </remarks>
        public void OpenOrFollow(object menuShop, object shopEntry, string itemLabel, string itemPrice)
        {
            if (driving) return;

            host = menuShop;
            entry = shopEntry;

            // Sticky: the game re-raises the popup with no focused entry to name it from, and
            // overwriting with an empty string dropped the pack name out of the prompt heading.
            if (!string.IsNullOrEmpty(itemLabel)) label = itemLabel;
            if (!string.IsNullOrEmpty(itemPrice)) price = itemPrice;

            int wanted = GameReflect.Get(host, "mToBuy", false) ? BuyItem : CancelItem;

            if (ScreenStack.IsOpen(this))
            {
                if (SelectedIndex != wanted) MoveTo(wanted);
                return;
            }

            outcomePending = false;
            ScreenStack.Push(this, wanted);
        }

        public override void Rebuild()
        {
            Items.Clear();

            // The game's own button labels, which are already in the player's language. These
            // used to be composed from unrelated Str members, so the cancel button announced
            // itself as "not purchased" — a status, not a control, and easy to mistake for a
            // description of the item.
            // Listed in the game's own order, each labelled from the slot it actually activates.
            Items.Add(new AccessItem
            {
                Label = ButtonLabel(CancelItem, Loc.Get(Str.MenuClosed)),
                Tag = "cancel",
                GameIndex = CancelItem
            });

            Items.Add(new AccessItem
            {
                Label = ButtonLabel(BuyItem, Loc.Get(Str.PressEnterToBuy)),
                Tag = "buy",
                GameIndex = BuyItem
            });
        }

        /// <summary>One popup button's own text, or a fallback when the game has not set it.</summary>
        private string ButtonLabel(int index, string fallback)
        {
            System.Collections.IList answers = GameReflect.GetList(host, "mShopPopupAnswer");
            if (answers == null || index < 0 || index >= answers.Count) return fallback;

            string text = GameReflect.TextField(answers[index], "mText");
            return string.IsNullOrEmpty(text) ? fallback : text;
        }

        protected override void ApplySelection(int index)
        {
            if (host == null) return;

            driving = true;
            try
            {
                GameReflect.Set(host, "mToBuy", index == BuyItem);
                GameReflect.Invoke(host, "HighlightBuy");
            }
            finally
            {
                driving = false;
            }
        }

        /// <summary>
        /// Enter reaches the game, which commits from the flag we set. All that happens here is
        /// that a pressed Buy is remembered, so the result can be announced when the prompt goes.
        /// </summary>
        protected override bool ActivateCurrent()
        {
            AccessItem item = Current;
            if (item == null) return false;

            AccessItem chosen = Current;
            if (chosen != null && chosen.GameIndex == BuyItem) outcomePending = true;

            Speech.Say(item.Label, SpeechPriority.High);
            return false;
        }

        /// <summary>
        /// Says how the purchase went, whichever route closed the prompt.
        /// </summary>
        /// <remarks>
        /// "Not purchased" covers both halves of the old silence: the game refused the sale
        /// because the balance was too low, or the sale went through some path we cannot see. The
        /// new balance is announced either way, because a balance that did not move is itself the
        /// clearest possible statement that nothing was bought.
        /// </remarks>
        protected override void OnClosed()
        {
            if (!outcomePending) return;
            outcomePending = false;

            bool bought = ShopScreen.IsBought(entry);

            Speech.Say(MenuHelper.Join(
                label,
                Loc.Get(bought ? Str.Purchased : Str.NotPurchased),
                PurchaseText.Money(Str.Balance, Gameplay.Balance(host))),
                SpeechPriority.High);
        }

        protected override void OnReset()
        {
            host = null;
            entry = null;
            label = "";
            price = "";
            driving = false;
            outcomePending = false;
        }
    }

    /// <summary>
    /// The little bit of phrasing and field-probing the shop and the pack selection both need.
    /// </summary>
    /// <remarks>
    /// Shared rather than duplicated because both screens describe the same transaction — a price
    /// against a balance — and a difference between how the two announce it would be a difference
    /// the player has to learn twice.
    /// </remarks>
    internal static class PurchaseText
    {
        /// <summary>
        /// The first of several candidate text fields that actually exists and has content.
        /// </summary>
        /// <remarks>
        /// The price and balance labels are not part of the game API this mod was written
        /// against; they exist on some of these objects and not others. GameReflect caches its
        /// misses and logs each one once, so probing a handful of names costs one debug line per
        /// name for the life of the process and nothing thereafter.
        /// </remarks>
        internal static string FirstText(object instance, params string[] fieldNames)
        {
            if (instance == null || fieldNames == null) return "";

            for (int i = 0; i < fieldNames.Length; i++)
            {
                string text = GameReflect.TextField(instance, fieldNames[i]);
                if (!string.IsNullOrEmpty(text)) return text;
            }

            return "";
        }

        /// <summary>Formats an amount, or nothing at all when the game did not give us one.</summary>
        internal static string Money(Str key, string amount)
        {
            return string.IsNullOrEmpty(amount) ? "" : Loc.Format(key, amount);
        }

        /// <summary>
        /// Whether the player can afford something, when both numbers can be read.
        /// </summary>
        /// <remarks>
        /// Returns false — "we do not know" — rather than guessing, and the caller then says
        /// nothing about affordability instead of something wrong. Digits are taken and separators
        /// dropped, so "1.200 €", "$1,200" and "1200" all come out as 1200. A price written with
        /// decimal places would be read as its own value in cents; the packs in this game are
        /// priced in whole units, and the price and the balance are written in the same style, so
        /// the comparison survives even then.
        /// </remarks>
        internal static bool CanAfford(string price, string balance, out bool affordable)
        {
            affordable = false;

            long priceAmount, balanceAmount;
            if (!TryAmount(price, out priceAmount)) return false;
            if (!TryAmount(balance, out balanceAmount)) return false;

            affordable = balanceAmount >= priceAmount;
            return true;
        }

        private static bool TryAmount(string text, out long amount)
        {
            amount = 0;
            if (string.IsNullOrEmpty(text)) return false;

            bool sawDigit = false;
            long value = 0;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c < '0' || c > '9') continue;

                sawDigit = true;
                value = value * 10 + (c - '0');

                // Whatever this is, it is not a price. Bail rather than overflow.
                if (value > 1000000000L) return false;
            }

            amount = value;
            return sawDigit;
        }
    }
}
