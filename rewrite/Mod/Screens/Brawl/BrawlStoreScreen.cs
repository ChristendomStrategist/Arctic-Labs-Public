using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using Hearthstone.Store;
using HearthstoneAccess.Core;
using PegasusShared;
using UnityEngine;

namespace HearthstoneAccess
{
    // The entry screen of a brawl you sign up for (TavernBrawlStore): Heroic Brawl, Brawliseum and other brawls played
    // in runs. A menu: the brawl's description, the card's button ("I understand!", then a free run or the tickets you
    // have), entry with gold or Runestones after a question, and Back. Runestones only when you already have enough
    // (StoreRunestones: the game's own Runestones button would otherwise ask to get more and open the page that sells
    // them); real money is never offered.
    // Gold and Runestones are on the back of the card until "I understand!" turns it over (ShowPaidRunIntro), so
    // they're offered only after that, as on screen. BrawlHooks.Frame runs this each frame: the menu is made again when
    // what the game offers changes.
    internal class BrawlStoreScreen : IUiScreen
    {
        private static readonly BrawlStoreScreen s_instance = new BrawlStoreScreen();

        // How long after a popup of the purchase closes the store waits before it's read again: the next popup comes
        // within a frame or two
        private const float PURCHASE_POPUP_GAP = 0.5f;

        private TavernBrawlStore m_target;
        private UiMenu m_menu;
        private UiTextLines m_description; // null while the menu is being read
        private string m_offers;
        // "I understand!" had been pressed when the menu was last made
        private bool m_wasUnderstood;
        // Entry with gold or Runestones has been asked for: the purchase's own popups say how it goes ("Are you sure",
        // "Working on it", "Purchase Complete!"), so the store isn't read between them
        private bool m_purchasing;
        // When to read the store again after one of those popups closed (-1: not waiting)
        private float m_readAt = -1f;

        internal static void Frame()
        {
            var store = TavernBrawlStore.Get();
            if (store != null && store.IsShown())
            {
                s_instance.Watch(store);
                return;
            }
            if (!ReferenceEquals(s_instance.m_target, null))
            {
                GameUi.StartFresh(s_instance);
            }
            // The store closes while the purchase's popups are still over it: the brawl screen becomes the screen under
            // them, and reads itself once they've closed and the brawl is active
            if (Ui.IsCurrentScreen(s_instance) && TavernBrawlDisplay.Get() != null)
            {
                Ui.SetScreen(BrawlScreen.Get().Attach(TavernBrawlDisplay.Get()));
            }
        }

        private void Watch(TavernBrawlStore store)
        {
            if (store != m_target)
            {
                GameUi.StartFresh(this);
                m_target = store;
                m_wasUnderstood = IsUnderstood();
            }
            string offers = $"{IsUnderstood()}|{CanContinue()}|{GoldState()}|{GoldPrice()}|{StoreRunestones.Key(Entry())}|{AreRunestonesOn()}";
            if (offers != m_offers)
            {
                bool isFirst = m_offers == null;
                m_offers = offers;
                MakeMenu(isFirst);
            }
            ReadAfterPurchasePopup();
        }

        // A popup of the purchase closed and the store got the focus back: it's read again only if it's still up a
        // moment later with nothing over it and no purchase going on (the purchase was cancelled or failed). Read at
        // once, it would ask to spend the same again right after Confirm, before "Working on it".
        private void ReadAfterPurchasePopup()
        {
            if (m_readAt < 0f || Time.realtimeSinceStartup < m_readAt)
            {
                return;
            }
            if (!Ui.IsCurrentlyFocused(this))
            {
                // The purchase's next popup is up and speaks for itself; the store waits for it to close
                m_readAt = -1f;
                return;
            }
            if (IsPurchaseGoingOn())
            {
                m_readAt = Time.realtimeSinceStartup + PURCHASE_POPUP_GAP;
                return;
            }
            m_readAt = -1f;
            m_purchasing = false;
            m_menu?.StartReading();
        }

        public void OnGainedFocus()
        {
            if (m_purchasing)
            {
                m_readAt = Time.realtimeSinceStartup + PURCHASE_POPUP_GAP;
                return;
            }
            m_menu?.StartReading();
        }

        // ---- What the game offers

        private static TavernBrawlMission Brawl => TavernBrawlManager.Get().CurrentMission();

        private TavernBrawlDetailsDataModel Details => m_target.Field<TavernBrawlDetailsDataModel>("m_tavernBrawlDetailsDataModel");

        private static bool IsPurchaseGoingOn() => StoreManager.Get()?.TransactionInProgress() == true;

        // "I understand!" has been pressed. If a game update renames this, gold is offered from the start.
        private bool IsUnderstood() => !Reflect.HasField(typeof(TavernBrawlStore), "m_isUnderstood") || m_target.Field<bool>("m_isUnderstood");

        // The card's button, which the game switches off when you don't have the tickets (ShowPaidRunIntro). A new
        // player who hasn't finished Apprentice gets a warning instead of the card (HeroicTavernBrawlIntro).
        private bool CanContinue() => GameUi.IsOn(m_target.m_ContinueButton) && IsAllowedIn;

        private static bool IsAllowedIn => GameUtils.HasCompletedApprentice();

        // The card's button says what a run costs in tickets once "I understand!" has turned it over, and from the
        // start in a Pre-Release brawl (the layout's PRERELEASE states)
        private string ContinueText()
        {
            var details = Details;
            if (details == null || !IsUnderstood() && details.PopupType != TavernBrawlPopupType.POPUP_TYPE_PRERELEASE)
            {
                return GameStrings.Get("GLUE_HEROIC_BRAWL_CONTINUE");
            }
            return details.IsFreeRun ? GameStrings.Get("GLUE_TAVERN_BRAWL_PRERELEASE_CONTINUE_FREE") : details.ContinueButtonText;
        }

        // The tickets a run needs, as the shop sells them; null when you have enough
        private ProductInfo Entry() => m_target.Field<ProductInfo>("m_bundle");

        private string GoldState() => Reflect.Call(m_target, "GetGoldButtonState")?.ToString();

        private long GoldPrice() => Entry() != null && Entry().TryGetVCPrice(CurrencyType.GOLD, out long price) ? price : 0;

        private bool AreRunestonesOn() => Reflect.Call(m_target, "GetVCButtonState")?.ToString() == "ENABLED";

        // ---- The menu

        private void MakeMenu(bool readTitle, bool focusEntry = false)
        {
            m_description = null;
            m_menu = new UiMenu(this, BrawlScreen.Scenario(Brawl)?.Name ?? "", GoBack);
            m_menu.AddOption(Words.Get(WordKey.UI_SHOP_ITEM_READ_DESCRIPTION), ReadDescription);
            int count = 1;
            if (CanContinue())
            {
                m_menu.AddOption(ContinueText(), m_target.m_ContinueButton.TriggerRelease);
                count++;
            }
            bool hasGold = IsUnderstood() && AddGold();
            bool hasRunestones = IsUnderstood() && AddRunestones();
            m_menu.AddOption(CommonWords.SCREEN_GO_BACK, GoBack);
            // "I understand!" has just turned the card over: the way in that it shows comes next (and after No)
            if ((hasGold || hasRunestones) && (focusEntry || !m_wasUnderstood))
            {
                m_menu.SetIndex(count);
            }
            m_wasUnderstood = IsUnderstood();
            // While a purchase is going on its popups speak: the menu works but isn't read (ReadAfterPurchasePopup)
            if (m_purchasing)
            {
                m_menu.ContinueSilently();
            }
            else if (Ui.IsCurrentlyFocused(this))
            {
                m_menu.StartReading(readTitle);
            }
            else
            {
                // Reads it (OnGainedFocus)
                Ui.SetScreen(this);
            }
        }

        private bool AddGold()
        {
            long price = GoldPrice();
            string state = GoldState();
            if (price > 0 && state == "ENABLED")
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_BRAWL_ENTER_WITH_GOLD", "Enter with {0} gold", price), () => ConfirmGold(price));
                return true;
            }
            if (price > 0 && state == "DISABLED_NOT_ENOUGH_GOLD")
            {
                // Enter says it again
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_BRAWL_NOT_ENOUGH_GOLD", "Entry costs {0} gold. You don't have enough gold", price), () => m_menu.ReadCurrentOption());
                return true;
            }
            return false;
        }

        private bool AddRunestones()
        {
            var price = AreRunestonesOn() ? StoreRunestones.Price(Entry()) : null;
            if (price == null)
            {
                return false;
            }
            if (StoreRunestones.Covered(price))
            {
                var currency = price.Currency;
                long amount = StoreRunestones.Amount(price);
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_BRAWL_ENTER_WITH_RUNESTONES", "Enter with {0} Runestones", amount), () => ConfirmRunestones(currency, amount));
            }
            else
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_BRAWL_NOT_ENOUGH_RUNESTONES", "Entry costs {0} Runestones. You don't have enough Runestones", StoreRunestones.Amount(price)), () => m_menu.ReadCurrentOption());
            }
            return true;
        }

        private void ConfirmGold(long price)
        {
            Confirm(Text.Get("ACCESSIBILITY_REWRITE_BRAWL_CONFIRM_GOLD", "Spend {0} gold to enter?", price), Text.Get("ACCESSIBILITY_REWRITE_SHOP_YES_SPEND_GOLD", "Yes, spend the gold"), m_target.m_buyWithGoldButton,
                () => IsUnderstood() && GoldState() == "ENABLED" && GoldPrice() == price);
        }

        // Checked again the moment before the game's button: the same price, still covered by what you have, so the
        // game doesn't go on to selling you more
        private void ConfirmRunestones(CurrencyType currency, long amount)
        {
            Confirm(Text.Get("ACCESSIBILITY_REWRITE_BRAWL_CONFIRM_RUNESTONES", "Spend {0} Runestones to enter?", amount), Text.Get("ACCESSIBILITY_REWRITE_SHOP_YES_SPEND_RUNESTONES", "Yes, spend the Runestones"), m_target.m_buyWithVCButton,
                () => IsUnderstood() && AreRunestonesOn() && StoreRunestones.StillCovered(Entry(), currency, amount, this));
        }

        private void Confirm(string question, string yes, UIBButton buy, Func<bool> canBuy)
        {
            Action backToMenu = () => MakeMenu(false, true);
            m_menu = new UiMenu(this, question, backToMenu) { IsQuestion = true };
            m_menu.AddOption(yes, () =>
            {
                if (IsPurchaseGoingOn())
                {
                    Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT, true);
                }
                else if (canBuy())
                {
                    // The store's own menu comes back, unread, for when the purchase's popups have closed without it
                    // going ahead
                    m_purchasing = true;
                    backToMenu();
                    buy.TriggerRelease();
                }
            });
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_NO", "No"), backToMenu);
            m_menu.StartReading();
        }

        private void GoBack() => m_target.m_backButton.TriggerRelease();

        // ---- The description: the brawl, its rewards, when it ends and, for a Pre-Release brawl, what a run costs

        private void ReadDescription()
        {
            var scenario = BrawlScreen.Scenario(Brawl);
            string rewards = Details?.RewardDesc;
            var lines = new List<string>
            {
                scenario?.Name,
                scenario?.Description,
                string.IsNullOrEmpty(rewards) ? null : GameStrings.Get(rewards),
                TavernBrawlManager.Get().EndingTimeText,
                EntranceFee(),
                IsAllowedIn ? null : GameStrings.Get("GLUE_HEROIC_BRAWL_APPRENTICE_WARNING"),
            };
            m_description = new UiTextLines(this, lines.Where(line => !string.IsNullOrWhiteSpace(line)).ToList());
            m_description.ReadAllLines();
        }

        private string EntranceFee()
        {
            var details = Details;
            if (details == null || details.PopupType != TavernBrawlPopupType.POPUP_TYPE_PRERELEASE)
            {
                return null;
            }
            return details.IsFreeRun ? GameStrings.Get("GLUE_TAVERN_BRAWL_PRERELEASE_REWARDS_ENTRANCE_FEE_FREE") : details.FeeDesc;
        }

        public void HandleInput()
        {
            if (m_description == null)
            {
                m_menu?.HandlePopupInput();
            }
            else if (KeyBinding.BACK.IsPressed())
            {
                m_description = null;
                m_menu?.StartReading();
            }
            else
            {
                m_description.HandlePopupInput();
            }
        }

        public string GetHelp() => m_description != null ? Sayings.PRESS_BACK_TO_GO_BACK : m_menu?.GetHelp() ?? "";
    }
}
