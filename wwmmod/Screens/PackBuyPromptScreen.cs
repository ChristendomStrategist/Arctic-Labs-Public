using System;
using System.Collections;
using System.Collections.Generic;

namespace VI_Millionaire
{
    /// <summary>
    /// The confirm-purchase prompt on the question-pack screen.
    /// </summary>
    /// <remarks>
    /// The pack screen is where a player most often spends money — the screen dump from a real
    /// session showed eight packs sitting at "not purchased, press Enter to buy" — and until now
    /// pressing Enter on one of them opened a prompt the mod said nothing about. The player was
    /// left in a two-button dialog with no idea which button they were on.
    ///
    /// It is deliberately the same shape as the shop's prompt, including the index convention:
    /// element 0 of the game's popup array is the negative answer and element 1 is the positive
    /// one, and each button is labelled from the slot it actually activates. The shop had those
    /// two crossed, so the button that announced itself as "NO" was the one that spent the money;
    /// writing this one from the same rule is what stops that happening twice.
    /// </remarks>
    public sealed class PackBuyPromptScreen : AccessScreen
    {
        public static readonly PackBuyPromptScreen Instance = new PackBuyPromptScreen();

        private const int CancelItem = 0;
        private const int BuyItem = 1;

        private object host;
        private string packLabel = "";
        private bool driving;

        private PackBuyPromptScreen()
        {
        }

        /// <summary>
        /// What is being bought and what it costs, so the prompt is self-explaining.
        /// </summary>
        /// <remarks>
        /// Everything after the pack's name is detail, and it belongs in the opening announcement
        /// rather than in the name. A name is also what the "where am I" key reads, what the
        /// on-screen banner shows and what the log calls the screen when it closes it — and a log
        /// line reading "Closing price 9999. Balance 993 540" names nothing at all.
        /// </remarks>
        public override string Name
        {
            get { return string.IsNullOrEmpty(packLabel) ? Loc.Get(Str.PressEnterToBuy) : packLabel; }
        }

        /// <summary>The price and the player's balance, spoken when the prompt comes up.</summary>
        private string Terms
        {
            get
            {
                string price = GameReflect.TextField(GameReflect.GetMember(host, "mPriceInfo"), "mPriceAmount");
                string balance = Gameplay.Balance(host);

                return MenuHelper.Join(
                    string.IsNullOrEmpty(price) ? "" : Loc.Format(Str.Price, price),
                    string.IsNullOrEmpty(balance) ? "" : Loc.Format(Str.Balance, balance));
            }
        }

        /// <summary>
        /// Name, price, balance, then the button under the cursor.
        /// </summary>
        /// <remarks>
        /// Spelled out rather than left to the base class, which would open with the name alone.
        /// This is the moment money is about to be spent, so the price and what is left afterwards
        /// are the two things that have to be said before the player presses anything.
        /// </remarks>
        protected override void AnnounceOpen()
        {
            Speech.Say(MenuHelper.Join(Name, Terms, DescribeCurrent()), SpeechPriority.High);
        }

        /// <summary>
        /// Valid only while the pack under the cursor is one the player could actually buy.
        /// </summary>
        /// <remarks>
        /// Not <c>IsShowing</c>. That reads the popup's highlight images, which this screen's
        /// prefab leaves switched on permanently — so the prompt could never tell that it had been
        /// dismissed and sat on top of the pack list until the scene changed. Tying it to the
        /// focused row instead means moving the cursor closes it, which is what dismissing it
        /// actually looks like.
        /// </remarks>
        public override bool StillValid
        {
            get
            {
                return GameReflect.IsLive(host) &&
                       PackSelectionScreen.Instance.CurrentIsUnpurchasedPack;
            }
        }

        /// <summary>Two buttons side by side, and the game moves between them.</summary>
        public override bool HorizontalNavigation
        {
            get { return true; }
        }

        /// <summary>Escape belongs to the game; it is how the prompt is dismissed.</summary>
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
            get { yield return "Left and right choose. Enter confirms"; }
        }

        /// <summary>
        /// Opens the prompt, or follows it if it is already up.
        /// </summary>
        /// <remarks>
        /// The game calls <c>HighlightBuy</c> to set the popup's state as well as to move within
        /// it, so the popup being drawn is what decides whether there is anything to announce.
        /// Taking every call at face value is what made the shop announce a prompt over itself as
        /// it opened.
        /// </remarks>
        public void OpenOrFollow(object packSelection, string label)
        {
            // A prompt to buy a pack cannot be real unless somebody has touched the pack screen.
            // See PackSelectionScreen.HasBeenTouched for the six gates tried before this one and
            // why every one of them failed: during the loading scene this popup is, by every
            // measure available, identical to a popup in use. On a fresh launch it announced
            // "French-Belgian cartoons, price 9999, NO, 1 of 2" over the language picker — the
            // very first thing a new player heard — and again on the way back from every match.
            if (!PackSelectionScreen.Instance.HasBeenTouched ||
                !PackSelectionScreen.Instance.CurrentIsUnpurchasedPack ||
                !IsShowing(packSelection))
            {
                if (ScreenStack.IsOpen(this)) ScreenStack.Close(this, announce: false);
                return;
            }

            if (driving) return;

            host = packSelection;
            if (!string.IsNullOrEmpty(label)) packLabel = label;

            int wanted = GameReflect.Get(host, "mToBuy", false) ? BuyItem : CancelItem;

            if (ScreenStack.IsOpen(this))
            {
                Refresh();
                FollowGameIndex(wanted);
                return;
            }

            ScreenStack.Push(this, wanted);
        }

        public override void Rebuild()
        {
            Items.Clear();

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

        protected override void ApplySelection(int index)
        {
            AccessItem item = Current;
            if (host == null || item == null) return;

            driving = true;
            try
            {
                GameReflect.Set(host, "mToBuy", item.GameIndex == BuyItem);
                GameReflect.Invoke(host, "HighlightBuy");
            }
            finally
            {
                driving = false;
            }
        }

        /// <summary>
        /// Enter reaches the game, which commits from the flag we set. The purchase itself is
        /// announced by the pack screen's <c>Buy</c> hook, so there is nothing to say here.
        /// </summary>
        protected override bool ActivateCurrent()
        {
            return false;
        }

        /// <summary>
        /// Closes the prompt, but only once it has genuinely gone.
        /// </summary>
        /// <remarks>
        /// Called from <c>ResetHighlightBuy</c>, which the game also runs while the popup is still
        /// up. Closing on every call churned the screen open and shut, and a reopen discards
        /// queued speech — so the announcement naming the pack and its price was thrown away
        /// before it could be spoken. See ConfirmScreen.CloseFromGame, which had the same fault.
        /// </remarks>
        public void CloseFromGame()
        {
            if (!ScreenStack.IsOpen(this)) return;
            if (IsShowing(host)) return;

            ScreenStack.Close(this, announce: false);
        }

        protected override void OnReset()
        {
            host = null;
            packLabel = "";
            driving = false;
        }

        private string ButtonLabel(int index, string fallback)
        {
            IList answers = GameReflect.GetList(host, "mPopupAnswer");
            if (answers == null || index < 0 || index >= answers.Count) return fallback;

            string text = GameReflect.TextField(answers[index], "mText");
            return string.IsNullOrEmpty(text) ? fallback : text;
        }

        /// <summary>
        /// Whether the popup is actually up.
        /// </summary>
        /// <remarks>
        /// The buttons' highlight images, not their text. Text was the first attempt and it is
        /// switched on in the prefab, so it reads as visible from the moment the scene loads —
        /// which is how this prompt came to announce "French-Belgian cartoons, price 9999, NO" on
        /// the loading screen before the player had touched anything, and again on the way back to
        /// the menu after every match.
        ///
        /// A highlight is only drawn on a popup someone can actually answer, which is the same
        /// property that makes highlight images the reliable signal everywhere else in this mod.
        /// </remarks>
        private static bool IsShowing(object packSelection)
        {
            IList answers = GameReflect.GetList(packSelection, "mPopupAnswer");
            if (answers == null) return false;

            for (int i = 0; i < answers.Count; i++)
            {
                if (GameReflect.IsVisible(GameReflect.GetMember(answers[i], "mHighlight"))) return true;
            }

            return false;
        }
    }
}
