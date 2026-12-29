using System;
using Hearthstone.DataModels;
using Hearthstone.Store;
using HearthstoneAccess.Core;

// The older purchase popup, which an adventure's wings and the whole adventure are bought on (AdventureStore): the
// product's title and description as it opens, then a menu of what you can buy it with: gold, and Runestones when you
// already have enough (StoreRunestones), each after a confirmation; real money never. Backspace goes back. The Tavern
// Brawl entry (TavernBrawlStore) has its own reader, and the game no longer opens the Arena's (ArenaStore): Arena runs
// take Tavern Tickets, bought on the shop's ticket page, which the shop reader reads. MenuHooks.Frame runs Frame.
namespace HearthstoneAccess
{
    internal class StorePopup : IUiPopup
    {
        private static readonly StorePopup s_instance = new StorePopup();

        private AdventureStore m_target;
        private UiMenu m_menu;
        private string m_signature;

        internal static void Frame()
        {
            AdventureStore store = null;
            try
            {
                store = StoreManager.Get()?.GetCurrentStore() as AdventureStore;
            }
            catch (Exception)
            {
                // No store manager yet
            }
            // Once it's shown with no dialog over it
            bool open = store != null && store.IsOpen() && DialogManager.Get()?.ShowingDialog() != true;
            if (!open)
            {
                if (!ReferenceEquals(s_instance.m_target, null))
                {
                    Ui.HideUI(s_instance);
                    s_instance.m_target = null;
                    s_instance.m_menu = null;
                    s_instance.m_signature = null;
                }
                return;
            }
            s_instance.Watch(store);
        }

        // The wing (or the rest of the adventure) the popup was opened for, and the whole adventure, while it can be
        // bought (AdventureStore.SetAdventureProduct and RefreshBuyFullAdventureButton)
        private ProductInfo WingBundle() => m_target.Field<ProductInfo>("m_bundle");

        private ProductInfo FullBundle()
        {
            var bundle = m_target.Field<ProductInfo>("m_fullAdventureBundle");
            return bundle != null && StoreManager.Get().CanBuyBundle(bundle) ? bundle : null;
        }

        // What the game decided about each way to pay (Store.DetermineBuyButtonState): "ENABLED", or why not. Its start
        // value is "ENABLED" too, so it only counts with a product that has that price
        private string GoldState() => GoldPrice() == null ? "" : Reflect.Call(m_target, "GetGoldButtonState")?.ToString();

        private string RunestonesState() => Reflect.Call(m_target, "GetVCButtonState")?.ToString();

        private string GoldPrice()
        {
            var bundle = WingBundle();
            return bundle != null && bundle.TryGetVCPrice(CurrencyType.GOLD, out var price) ? price.ToString() : null;
        }

        // The wing's Runestones price while the game offers it (enabled, or short of Runestones), else null
        private PriceDataModel WingRunestones()
        {
            var state = RunestonesState();
            return state == "ENABLED" || state == "DISABLED_NOT_ENOUGH_VC" ? StoreRunestones.Price(WingBundle()) : null;
        }

        private PriceDataModel FullRunestones() => StoreRunestones.Price(FullBundle());

        private string Signature() => $"{GoldState()}|{GoldPrice()}|{RunestonesState()}|{StoreRunestones.Key(WingBundle())}|{StoreRunestones.Key(FullBundle())}";

        // Read as it opens, and again when what can be bought changes (the popup fills in after it opens)
        private void Watch(AdventureStore store)
        {
            bool first = store != m_target;
            if (first)
            {
                m_target = store;
                m_signature = null;
            }
            var signature = Signature();
            if (signature == m_signature)
            {
                return;
            }
            m_signature = signature;
            Ui.ShowUI(this);
            if (first)
            {
                var product = StoreRunestones.Product(WingBundle());
                if (product != null)
                {
                    Ui.Output(this, product.DescriptionHeader);
                    Ui.Output(this, product.FlavorText);
                }
            }
            BuildMenu();
        }

        private void BuildMenu()
        {
            m_menu = new UiMenu(this, "", Back);
            var gold = GoldPrice();
            if (GoldState() == "ENABLED" && gold != null)
            {
                // The gold button's headline ("Buy with Gold") and the price on it
                string label = GameStrings.Get("GLUE_STORE_GOLD_BUTTON_TOOLTIP_HEADLINE") + " " + gold;
                m_menu.AddOption(label, () => ConfirmGold(label, gold));
            }
            else if (GoldState() == "DISABLED_NOT_ENOUGH_GOLD")
            {
                m_menu.AddOption(GameStrings.Get("GLUE_STORE_FAIL_NOT_ENOUGH_GOLD"), () => { });
            }
            var wing = WingRunestones();
            if (wing != null)
            {
                string label = Words.Format(WordKey.UI_SHOP_ITEM_BUY_FOR_N_RUNESTONES, StoreRunestones.Amount(wing));
                AddRunestones(label, wing, WingBundle, () => RunestonesState() == "ENABLED", () => m_target.m_buyWithVCButton.TriggerRelease());
            }
            var full = FullRunestones();
            if (full != null)
            {
                // The game's words on its button ("Full Adventure (4 wings 2,000 Runestones)")
                string label = GameStrings.Get("GLUE_STORE_DUNGEON_BUTTON_TEXT") + " " +
                    GameStrings.Format("GLUE_STORE_DUNGEON_BUTTON_COST_TEXT", FullBundle().Items?.Count, GameStrings.Format("GLUE_SHOP_PRICE_RUNESTONES", StoreRunestones.Amount(full)));
                AddRunestones(label, full, FullBundle, () => FullBundle() != null, () => m_target.m_BuyDungeonButton.TriggerRelease());
            }
            m_menu.AddOption(CommonWords.SCREEN_GO_BACK, Back);
            m_menu.StartReading();
        }

        private void ConfirmGold(string label, string gold)
        {
            var confirm = new UiMenu(this, Text.Get("ACCESSIBILITY_REWRITE_SHOP_CONFIRM_PURCHASE", "{0}?", label), BuildMenu) { IsQuestion = true };
            confirm.AddOption(Text.Get("ACCESSIBILITY_REWRITE_SHOP_YES_SPEND_GOLD", "Yes, spend the gold"), () =>
            {
                if (GoldState() == "ENABLED" && GoldPrice() == gold)
                {
                    m_target.m_buyWithGoldButton.TriggerRelease();
                }
                else
                {
                    ShopWords.SayPriceUnsure(this);
                    BuildMenu();
                }
            });
            confirm.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_NO", "No"), BuildMenu);
            m_menu = confirm;
            m_menu.StartReading();
        }

        // A Runestones option: offered to buy (after a confirmation) only when what you have covers the price;
        // otherwise it says you don't have enough, and nothing is pressed
        private void AddRunestones(string label, PriceDataModel price, Func<ProductInfo> bundle, Func<bool> buttonReady, Action press)
        {
            if (StoreRunestones.Covered(price) && buttonReady())
            {
                var currency = price.Currency;
                long amount = StoreRunestones.Amount(price);
                m_menu.AddOption(label, () => ConfirmRunestones(label, currency, amount, bundle, buttonReady, press));
            }
            else
            {
                m_menu.AddOption(label, () => Ui.Output(this, GameStrings.Get("GLUE_STORE_FAIL_NOT_ENOUGH_RUNESTONES")));
            }
        }

        private void ConfirmRunestones(string label, CurrencyType currency, long amount, Func<ProductInfo> bundle, Func<bool> buttonReady, Action press)
        {
            var confirm = new UiMenu(this, Text.Get("ACCESSIBILITY_REWRITE_SHOP_CONFIRM_PURCHASE", "{0}?", label), BuildMenu) { IsQuestion = true };
            confirm.AddOption(Text.Get("ACCESSIBILITY_REWRITE_SHOP_YES_SPEND_RUNESTONES", "Yes, spend the Runestones"), () =>
            {
                // Checked again the moment before the game's button: the same price, still covered by what you have
                if (buttonReady() && StoreRunestones.StillCovered(bundle(), currency, amount, this))
                {
                    press();
                }
            });
            confirm.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_NO", "No"), BuildMenu);
            m_menu = confirm;
            m_menu.StartReading();
        }

        // The store puts its own back handler on the game's navigation
        private void Back()
        {
            Navigation.GoBack();
        }

        public void HandlePopupInput()
        {
            if (m_target == null)
            {
                return;
            }
            m_menu?.HandlePopupInput();
        }

        public string GetPopupHelp() => m_menu?.GetHelp() ?? "";
    }
}
