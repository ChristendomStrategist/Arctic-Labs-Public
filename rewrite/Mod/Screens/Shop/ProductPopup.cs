using System.Runtime.CompilerServices;
using Hearthstone.DataModels;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The popup a product's page opens in (ProductPageContainer): it has the focus while a page is open, speaks for it
    // and hands it the keys
    internal class ProductPopup : IUiPopup, IUiRefocusable
    {
        private static readonly ConditionalWeakTable<ProductPageContainer, ProductPopup> s_popups = new ConditionalWeakTable<ProductPageContainer, ProductPopup>();

        internal static ProductPopup For(ProductPageContainer container) => container == null ? null : s_popups.Of(container, c => new ProductPopup { m_container = c });

        // Whether the shop's list is made again once the page has closed (something in it was bought): the game's Close
        // takes no argument, so the hook reads it from here
        internal static bool s_regenerateOnClose;

        private ProductPageContainer m_container;

        private ShopProductPage Page => ShopProductPage.For(m_container.Field<ProductPage>("m_currentProductPage"));

        internal ProductDataModel Product => m_container.Product;

        internal void Close(bool regenerateMenu = false)
        {
            s_regenerateOnClose = regenerateMenu;
            m_container.Close();
        }

        internal void OnOpenProductPage() => Ui.ShowUI(this);

        internal void ReadProductPage() => Page?.Read();

        public void OnGainedFocus()
        {
            if (m_container != null && !PurchasePopup.Returning) Page?.Resume();
        }

        internal void HideThis(bool regenerateMenu = false)
        {
            Ui.HideUI(this);
            ShopPopup.Get().OnProductPageClosed(regenerateMenu);
        }

        public void HandlePopupInput()
        {
            if (m_container == null)
            {
                HideThis();
                return;
            }
            var page = Page;
            if (page == null && KeyBinding.BACK.IsPressed())
            {
                Close();
                return;
            }
            page?.HandlePopupInput();
        }

        public string GetPopupHelp() => Page?.GetPopupHelp() ?? Sayings.PRESS_BACK_TO_GO_BACK;
    }
}
