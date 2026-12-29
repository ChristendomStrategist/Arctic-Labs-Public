using System.Linq;
using System.Runtime.CompilerServices;
using Hearthstone.DataModels;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A product's page in the shop (ProductPage), one per page of the game: its variants, what it is, and what you can
    // buy it with (gold, Runestones or Arcane Orbs, never money). The popup it's in (ProductPopup) has the focus and
    // speaks; it hands the keys to the current page.
    internal class ShopProductPage
    {
        private static readonly ConditionalWeakTable<ProductPage, ShopProductPage> s_pages = new ConditionalWeakTable<ProductPage, ShopProductPage>();

        internal static ShopProductPage For(ProductPage page) =>
            page == null ? null : s_pages.Of(page, p => p is SellableDeckProductPage || p is MiniSetProductPage ? new CardListPage { m_page = p } : new ShopProductPage { m_page = p });

        protected enum State
        {
            NOTHING, // also when nothing on the page can be bought with what you own
            VARIANTS,
            MENU,
            DESCRIPTION,
            CARDS,
        }

        protected ProductPage m_page;
        protected State m_state;

        // The product's variants, then what you can do with the chosen one (or with the product, when there's only one)
        private UiMenu m_variants;
        protected UiMenu m_menu;
        private UiTextLines m_description;

        protected ProductPopup Popup => ProductPopup.For(m_page.Field<ProductPageContainer>("m_container"));

        // The pages selling Runestones for money are excluded. A chain has its own reader and no product container.
        private bool IsRead => !(m_page is VirtualCurrencyMenuProductPage) && !(m_page is VirtualCurrencyPurchasePage) && !(m_page is ChainOfferPage);

        internal void Read()
        {
            if (!IsRead)
            {
                return;
            }
            m_state = State.NOTHING;
            var product = Popup.Product;
            m_variants = null;
            m_menu = null;
            if (product == null) return;
            if (!(product.Variants?.Count > 1))
            {
                if (ShopWords.CanBuy(product))
                {
                    m_page.SelectVariant(product);
                    m_menu = new UiMenu(Popup, m_page.GetSelectedVariant().Name, () => Popup.Close());
                    AddMenuOptions();
                    ReadMenu();
                }
                return;
            }
            var offered = ShopWords.VariantsToOffer(product);
            if (offered.Count == 0)
            {
                return;
            }
            m_variants = new UiMenu(Popup, product.Name, () => Popup.Close());
            foreach (var variant in offered)
            {
                m_variants.AddOption(() => ShopLabels.Product(variant, variant.VariantName, true), () =>
                {
                    if (!ShopWords.CanBuy(variant) || Popup.Product?.Variants?.Contains(variant) != true)
                    {
                        m_variants.ReadCurrentOption();
                        return;
                    }
                    m_page.SelectVariant(variant);
                    m_menu = new UiMenu(Popup, "", ReadVariants);
                    AddMenuOptions();
                    ReadMenu();
                });
            }
            ReadVariants();
        }

        private void ReadVariants()
        {
            m_variants.StartReading();
            m_state = State.VARIANTS;
        }

        protected void ReadMenu()
        {
            m_menu.StartReading();
            m_state = State.MENU;
        }

        protected virtual void AddMenuOptions()
        {
            var variant = m_page.GetSelectedVariant();
            m_menu.AddOption(Words.Get(WordKey.UI_SHOP_ITEM_READ_DESCRIPTION), () => ReadDescription(variant));
            AddPrices(variant);
            if (variant.ProductSupportsQuantitySelect())
            {
                m_menu.AddOption(GameStrings.Get("GLUE_STORE_QUANTITY_HEADLINE"), () => m_page.ShowQuantityPromptForVariant(m_page.Field<ProductSelectionDataModel>("m_productSelection").VariantIndex));
            }
        }

        protected void AddPrices(ProductDataModel variant)
        {
            if (!ShopWords.CanBuy(variant)) return;
            foreach (var price in variant.Prices)
            {
                if (ShopWords.IsWholePrice(price) && ShopWords.IsOwned(price.Currency))
                {
                    // The game changes the displayed price object in place when quantity changes.
                    var currency = price.Currency;
                    float amount = price.Amount;
                    m_menu.AddOption(ShopLabels.Price(price, true), () => Buy(variant, price, currency, amount));
                    if (price.Amount == 0f)
                    {
                        break; // free: no other price matters
                    }
                }
            }
        }

        // Only for a currency the player owns, and only when the game would charge that same one
        private void Buy(ProductDataModel variant, PriceDataModel price, CurrencyType currency, float amount)
        {
            if (!ShopWords.IsAvailable(variant))
            {
                Ui.Output(Popup, ShopLabels.Status(variant));
                return;
            }
            if (m_page.GetSelectedVariant() != variant || !ShopWords.IsOwned(currency) || price.Currency != currency || price.Amount != amount)
            {
                ShopWords.SayPriceUnsure(Popup);
                return;
            }
            if (ShopUtils.GetDeficit(price) != 0)
            {
                Ui.Output(Popup, ShopWords.NotEnough(price.Currency));
                return;
            }
            int option = variant.Prices?.IndexOf(price) ?? -1;
            if (ShopWords.ChargesOwnedCurrency(m_page, option, currency, Popup, amount))
            {
                Reflect.Call(m_page, "TryBuy", option);
            }
        }

        protected void ReadDescription(ProductDataModel variant)
        {
            m_description = new UiTextLines(Popup, ShopWords.DescriptionLines(variant));
            m_description.ReadAllLines();
            m_state = State.DESCRIPTION;
        }

        internal void OnPurchaseClosed(bool bought)
        {
            if (m_page is ChainOfferPage chain)
            {
                ChainMenu.ReturnTo(chain, bought);
                return;
            }
            if (!IsRead || m_page == null || !m_page.IsOpen)
            {
                return;
            }
            if (bought)
            {
                ShopWords.ReadWhatsLeft(Popup);
            }
            if (m_state != State.MENU)
            {
                Resume();
                return;
            }
            // Keep the same variant only while the game still offers it. A purchase can change prices in place.
            if (ShopWords.CanBuy(m_page.GetSelectedVariant()))
            {
                ReadMenuAgain();
            }
            else if (m_variants != null && Popup.Product?.Variants?.Any(ShopWords.CanBuy) == true)
            {
                ReadVariants();
            }
            else Popup.Close(true);
        }

        internal virtual void Resume()
        {
            if (m_page == null || !IsRead || !m_page.IsOpen) return;
            switch (m_state)
            {
                case State.MENU: m_menu?.ReadCurrentOption(); break;
                case State.VARIANTS: m_variants?.ReadCurrentOption(); break;
                case State.DESCRIPTION: m_description?.ReadAllLines(); break;
            }
        }

        // After the question how many you want (ProductPage.ShowQuantityPromptForVariant)
        internal void ReadMenuAgain()
        {
            if (m_menu == null)
            {
                return;
            }
            m_menu.Clear();
            AddMenuOptions();
            m_menu.StartReading(false);
        }

        internal virtual void HandlePopupInput()
        {
            if (!IsRead || m_state == State.NOTHING)
            {
                if (KeyBinding.BACK.IsPressed())
                {
                    Popup?.Close();
                }
                return;
            }
            switch (m_state)
            {
                case State.VARIANTS:
                    m_variants.HandlePopupInput();
                    break;
                case State.MENU:
                    m_menu.HandlePopupInput();
                    break;
                case State.DESCRIPTION:
                    if (KeyBinding.BACK.IsPressed())
                    {
                        ReadMenu();
                    }
                    else
                    {
                        m_description.HandlePopupInput();
                    }
                    break;
            }
        }

        internal virtual string GetPopupHelp()
        {
            switch (IsRead ? m_state : State.NOTHING)
            {
                case State.VARIANTS:
                    return m_variants.GetHelp();
                case State.MENU:
                    return m_menu.GetHelp();
                case State.DESCRIPTION:
                    return Sayings.PRESS_BACK_TO_GO_BACK;
                default:
                    return Sayings.PRESS_BACK_TO_GO_BACK;
            }
        }
    }
}
