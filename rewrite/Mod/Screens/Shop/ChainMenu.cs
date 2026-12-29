using System;
using System.Linq;
using Hearthstone.DataModels;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // ChainOfferPage is opened without a ProductPageContainer and has a different price button for each currency.
    internal sealed class ChainMenu : IUiPopup
    {
        private static ChainMenu s_current;
        private readonly ChainOfferPage m_page;
        private UiMenu m_menu;
        private bool m_bought;

        private ChainMenu(ChainOfferPage page) => m_page = page;

        private ChainOfferContainer Container => m_page.Field<ChainOfferContainer>("m_chainBundleContainer");

        internal static bool Listable(ChainOfferDataModel chain) =>
            chain?.Nodes?.Any(n => ShopWords.HasOwnedPrice(n?.Product) || n?.Product?.Availability == ProductAvailability.ALREADY_OWNED) == true;

        internal static string Title(ChainOfferDataModel chain, string title)
        {
            var current = chain.Nodes?.FirstOrDefault(n => n != null && !n.Locked && ShopWords.CanBuy(n.Product));
            if (chain.IsEntireChainOwned) return SpokenText.CombineWordsWithComma(title, Text.Get("ACCESSIBILITY_REWRITE_SHOP_BOUGHT", "Purchased"));
            return current == null ? title : Text.Get("ACCESSIBILITY_REWRITE_SHOP_CHAIN_STEP", "{0}, step {1} of {2}", title, current.Rank, chain.Nodes.Count);
        }

        internal static void Open(ChainOfferPage page)
        {
            if (s_current?.m_page == page || page == null) return;
            if (s_current != null) Ui.HideUI(s_current);
            s_current = new ChainMenu(page);
            Ui.ShowUI(s_current);
            s_current.ReadList();
        }

        internal static void Closed(ChainOfferPage page)
        {
            if (s_current == null || (page != null && s_current.m_page != page)) return;
            var last = s_current;
            s_current = null;
            Ui.HideUI(last);
            ShopPopup.Get().OnProductPageClosed(last.m_bought);
        }

        internal static void ReturnTo(ChainOfferPage page, bool bought)
        {
            var menu = s_current;
            if (menu == null || menu.m_page != page || !page.IsOpen) return;
            if (bought)
            {
                menu.m_bought = true;
                ShopWords.ReadWhatsLeft(menu);
            }
            menu.ReadList();
        }

        private void Close()
        {
            // CloseCurrentPage skips standalone chain offers. Follow the page's own Back action.
            // The shop-chain-close hook restores the selected item in the shop.
            if (!m_page.IsAnimating) m_page.Close();
        }

        private void ReadList()
        {
            m_menu = new UiMenu(this, Text.Get("ACCESSIBILITY_REWRITE_SHOP_CHAIN_TITLE", "Chain offers"), Close);
            // Offers can arrive after the page opens or change while a rank is being read.
            var chain = Container?.Field<ChainOfferDataModel>("m_chainOffer");
            if (chain?.Nodes != null)
            {
                foreach (var step in chain.Nodes.Where(n => n?.Product != null).OrderBy(n => n.Rank))
                {
                    if (step == chain.SelectedNode) m_menu.SetIndex(m_menu.GetNumItems());
                    var product = step.Product;
                    m_menu.AddOption(() => Describe(step), () => ReadStep(chain, step, product));
                }
            }
            if (m_menu.GetNumItems() == 0) m_menu.AddOption(CommonWords.GLOBAL_PLEASE_WAIT, ReadList);
            m_menu.StartReading();
        }

        private static string Describe(ChainNodeDataModel step)
        {
            if (step.Product == null) return ShopLabels.Status(null);
            string title = step.Product.Name;
            if (!step.Locked) return ShopLabels.Product(step.Product, title, true);
            return SpokenText.CombineSentences(title, string.IsNullOrWhiteSpace(step.RequiredProductsString)
                ? GameStrings.Get("GLUE_STORE_UNAVAILABLE_REASON_TITLE_LOCKED") : step.RequiredProductsString);
        }

        private void ReadStep(ChainOfferDataModel chain, ChainNodeDataModel step, ProductDataModel product)
        {
            var container = Container;
            if (container == null || container.Field<ChainOfferDataModel>("m_chainOffer") != chain ||
                chain.Nodes?.Contains(step) != true || step.Product != product)
            {
                ReadList();
                return;
            }
            if (step.Locked || chain.IsEntireChainOwned || !ShopWords.CanBuy(product))
            {
                Ui.Output(this, Describe(step));
                return;
            }
            container.SelectProductInChain(product.PmtId);
            m_menu = new UiMenu(this, product.Name, ReadList);
            var description = RewardModelItem.Names(this, product.RewardList) ?? product.Description;
            if (!string.IsNullOrWhiteSpace(description)) m_menu.AddOption(description, null);
            for (int i = 0; i < Math.Min(2, product.Prices.Count); i++)
            {
                int index = i;
                var price = product.Prices[i];
                var label = ShopLabels.Price(price, true);
                if (string.IsNullOrEmpty(label)) continue;
                float amount = price.Amount;
                var currency = price.Currency;
                m_menu.AddOption(label, () =>
                {
                    if (!m_page.IsOpen || m_page.IsAnimating || m_page.WidgetComponent == null ||
                        container == null || Container != container || container.Field<ChainOfferDataModel>("m_chainOffer") != chain ||
                        !StillOffered(chain, step, product, index, price, amount, currency))
                    {
                        ShopWords.SayPriceUnsure(this);
                        return;
                    }
                    if (ShopUtils.GetDeficit(price) != 0)
                    {
                        Ui.Output(this, ShopWords.NotEnough(currency));
                        return;
                    }
                    GameUi.Send(m_page.WidgetComponent, index == 0 ? "SHOP_BUY_WITH_FIRST_CURRENCY" : "SHOP_BUY_WITH_ALT_CURRENCY", product);
                });
                if (amount == 0) break;
            }
            if (m_menu.GetNumItems() == 0) m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_SHOP_UNAVAILABLE", "Not available"), ReadList);
            m_menu.StartReading();
        }

        // The game consumes the product in the event payload. Check that exact object and button immediately before sending it.
        internal static bool StillOffered(ChainOfferDataModel chain, ChainNodeDataModel step, ProductDataModel product, int index,
            PriceDataModel price, float amount, CurrencyType currency) =>
            chain != null && !chain.IsEntireChainOwned && chain.Nodes?.Contains(step) == true && chain.SelectedNode == step &&
            step != null && !step.Locked && step.Product == product && ShopWords.IsAvailable(product) &&
            index >= 0 && index < 2 && index < product.Prices?.Count && product.Prices[index] == price &&
            ShopWords.IsWholePrice(price) && price.Amount == amount && price.Currency == currency && ShopWords.IsOwned(currency);

        public void HandlePopupInput()
        {
            if (m_page == null || !m_page.IsOpen) Closed(m_page);
            else m_menu?.HandlePopupInput();
        }

        public string GetPopupHelp() => m_menu?.GetHelp();
    }
}
