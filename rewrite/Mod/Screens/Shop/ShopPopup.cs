using System.Collections;
using System.Linq;
using System.Collections.Generic;
using Hearthstone.DataModels;
using UnityEngine;
using HearthstoneAccess.Core;

// The shop (Shop): your gold and Runestones, its tabs and sections, and the products in them you can buy with what you
// have earned or own. Driven by the shop-* hooks (CollectionHooks.cs).
namespace HearthstoneAccess
{
    internal class ShopPopup : IUiPopup
    {
        private static readonly ShopPopup s_instance = new ShopPopup();

        internal static ShopPopup Get() => s_instance;

        private Shop m_target;

        internal ShopPopup Attach(Shop target)
        {
            if (target != null && target != m_target)
            {
                if (m_target != null)
                {
                    m_target.OnClosed -= OnGameShopClosed;
                }
                // A new shop object: whatever was being read in the old one is over (so this one is read when it opens)
                m_readingShop = false;
                m_shopSession++;
                GameUi.StartFresh(this);
            }
            m_target = target;
            return this;
        }

        private ShopBrowser m_browser => m_target.Field<ShopBrowser>("m_browser");
        private ProductPageController m_productPageController => m_target.Field<ProductPageController>("m_productPageController");
        private ShopDataModel m_shopData => m_target.Field<ShopDataModel>("m_shopData");
        private ShopTabController m_shopTabController => m_target.Field<ShopTabController>("m_shopTabController");

        private enum State
        {
            LOADING,
            MAIN_MENU,
            SUB_TAB_MENU,
            PRODUCT_MENU
        }

        private State m_curState;
        private UiMenu m_mainMenu;
        private UiMenu m_subTabMenu;
        private UiMenu m_productMenu;

        private int m_curTabIdx, m_curSubTabIdx;
        private bool m_readingShop;
        private int m_shopSession;
        private int m_tabChange;
        internal bool m_productPageOpened;

        internal IEnumerator OnShopOpened()
        {
            if (m_readingShop)
            {
                yield break;
            }
            var shop = m_target;
            int session = ++m_shopSession;
            m_readingShop = true;
            shop.OnClosed += OnGameShopClosed;
            Ui.ShowUI(this);
            m_wasFocused = true;
            Ui.Output(this, CommonWords.GLOBAL_LOADING);
            Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
            m_curState = State.LOADING;
            m_readAgainAt = -1f;
            yield return WaitForBrowser(shop, session);

            if (IsCurrentShop(shop, session))
            {
                m_curTabIdx = m_shopTabController.ActiveTabIndex;
                m_curSubTabIdx = m_shopTabController.ActiveSubTabIndex;
                ReadShop();
            }
        }

        private bool IsCurrentShop(Shop shop, int session)
        {
            return shop != null && shop == m_target && shop.IsOpen() && m_shopSession == session;
        }

        private IEnumerator WaitForBrowser(Shop shop, int session)
        {
            while (IsCurrentShop(shop, session) && (!shop.IsBrowserReady || shop.IsBrowserDirty))
            {
                yield return null;
            }
        }

        private void ReadShop()
        {
            m_mainMenu = new UiMenu(this, "", () => m_target.Close(true));
            m_mainMenu.AddOption(Words.Get(WordKey.UI_SHOP_READ_GOLD), () => ShopWords.ReadGold(this));
            m_mainMenu.AddOption(Words.Get(WordKey.UI_SHOP_READ_RUNESTONES), () => ShopWords.ReadRunestones(this));
            if (ShopWords.InChina)
            {
                m_mainMenu.AddOption(Words.Get(WordKey.UI_SHOP_READ_ARCANE_ORBS), () => ShopWords.ReadArcaneOrbs(this));
            }

            foreach (var tab in m_shopTabController.Field<List<ShopTab>>("m_tabs"))
            {
                if (tab == null || tab.CurrentData == null)
                {
                    continue;
                }

                if (tab.CurrentData.Id != "runestones") // Runestones are bought with money (ShopTabController's RunestoneTabId)
                {
                    m_mainMenu.AddOption(() => ShopLabels.Tab(tab, GameStrings.Get(tab.CurrentData.Name)), () => TryActivateTab(tab));
                }
            }

            if (ShopWords.InChina)
            {
                m_mainMenu.AddOption(GameStrings.Get("GLUE_SHOP_CONVERT_TO_ARCANE_ORBS_HEADER"), OpenArcaneOrbConversionPage);
            }

            ReadMainMenu();
        }

        private void ReadMainMenu()
        {
            m_curState = State.MAIN_MENU;
            m_readAgainAt = -1f;
            m_mainMenu.StartReading();
        }

        private void TryActivateTab(ShopTab tab)
        {
            if (tab?.CurrentData == null || tab.CurrentData.Locked)
            {
                m_mainMenu.ReadCurrentOption();
            }
            else if (tab.CurrentData.Id == m_shopData.CurrentTab?.Id)
            {
                ReadCurrentTab();
            }
            else
            {
                ActivateTab(tab);
            }
        }

        private void TryActivateSubTab(ShopSubTab tab)
        {
            if (tab?.CurrentData == null || tab.CurrentData.Locked) m_subTabMenu.ReadCurrentOption();
            else if (tab.CurrentData.Id == m_shopData.CurrentSubTab?.Id)
            {
                ReadProducts();
            }
            else
            {
                ActivateTab(tab);
            }
        }

        // What a click on the tab tells it (ShopTabBase.HandleEvent)
        private static void ActivateTab(ShopTabBase tab)
        {
            Reflect.Call(tab, "HandleEvent", "SHOP_TAB_CLICKED");
        }

        private void OpenArcaneOrbConversionPage()
        {
            if (ShopWords.Runestones == 0)
            {
                Ui.Output(this, Words.Get(WordKey.UI_SHOP_NOT_ENOUGH_RUNESTONES));
                return;
            }
            m_productPageController.OpenBoosterCurrencyPurchase();
        }

        private void ReadCurrentTab()
        {
            if (m_shopTabController.GetNumberOfActiveSubTabs() > 1)
            {
                ReadSubTabs();
            }
            else
            {
                ReadProducts();
            }
        }

        private void ReadSubTabs(bool returning = false)
        {
            m_subTabMenu = new UiMenu(this, "", ReadMainMenu);
            var tabs = m_shopTabController.Field<List<ShopSubTab>>("m_subTabs");
            int count = System.Math.Min(tabs?.Count ?? 0, m_shopTabController.GetNumberOfActiveSubTabs());
            for (int i = 0; i < count; i++)
            {
                var tab = tabs[i];
                if (tab == null || tab.CurrentData == null)
                {
                    continue;
                }

                if (returning && i == m_shopTabController.ActiveSubTabIndex) m_subTabMenu.SetIndex(m_subTabMenu.GetNumItems());
                m_subTabMenu.AddOption(() => ShopLabels.Tab(tab, tab.CurrentData?.Name), () => TryActivateSubTab(tab));
            }
            if (m_shopData.CurrentTab?.Id == "battlegrounds") AddTokens(m_subTabMenu);
            if (m_subTabMenu.GetNumItems() == 0)
            {
                ReadMainMenu();
                return;
            }
            m_curState = State.SUB_TAB_MENU;
            m_readAgainAt = -1f;
            m_subTabMenu.StartReading();
        }

        private void AddTokens(UiMenu menu) =>
            menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_SHOP_TOKENS", "Read Battlegrounds tokens"), () => ShopWords.ReadTokens(this));

        private void ReadProducts()
        {
            m_productsChanged = false;
            var slots = new List<ShopSlot>();
            var chains = new HashSet<long>();
            int previous = m_curState == State.PRODUCT_MENU ? m_productMenu?.GetIndex() ?? 0 : 0;
            m_productMenu = new UiMenu(this, "", BackFromProductMenu);
            foreach (var section in m_browser.GetActiveSections())
            {
                if (section.ProductSectionData.IsChainOfferSection)
                {
                    foreach (var tile in section.GetActiveSlots())
                    {
                        var chain = tile?.Widget?.GetDataModel<ChainOfferDataModel>();
                        if (!ChainMenu.Listable(chain) || !chains.Add(chain.ChainId)) continue;
                        string title = tile.BrowserButtonDataModel?.DisplayText;
                        m_productMenu.AddOption(() => ChainMenu.Title(chain, title), () =>
                        {
                            if (tile?.Widget?.GetDataModel<ChainOfferDataModel>() == chain) tile.ClickOpen();
                            else ReadProducts();
                        });
                    }
                    continue;
                }
                slots.AddRange(section.GetActiveSlots());
            }

            foreach (var slot in ShopWords.SlotsToOffer(slots))
            {
                var model = slot.BrowserButtonDataModel;
                var product = model.DisplayProduct;
                m_productMenu.AddOption(() => ShopLabels.Product(product, model.DisplayText, false), () =>
                {
                    if (slot == null || slot.BrowserButtonDataModel?.DisplayProduct != product)
                    {
                        ReadProducts();
                        return;
                    }
                    if (!CanOpen(product))
                    {
                        m_productMenu.ReadCurrentOption();
                        return;
                    }
                    OpenProduct(slot, product);
                });
            }
            if (m_shopData.CurrentTab?.Id == "battlegrounds" && m_shopTabController.GetNumberOfActiveSubTabs() <= 1) AddTokens(m_productMenu);
            if (m_shopData.CurrentTab?.Id == "other" && m_shopData.CurrentSubTab?.Id == "tickets")
                m_productMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_SHOP_TICKETS", "Read Tavern Tickets"), () => ShopWords.ReadTickets(this));
            m_productMenu.SetIndex(System.Math.Min(previous, System.Math.Max(0, m_productMenu.GetNumItems() - 1)));
            m_curState = State.PRODUCT_MENU;
            m_readAgainAt = -1f;
            m_productMenu.StartReading();
        }

        private static bool CanOpen(ProductDataModel product) =>
            ShopWords.CanBuy(product) || product.Variants?.Any(ShopWords.CanBuy) == true;

        // A product of the Battle.net web shop (a free gift, a bundle sold there) opens in the browser, and the game shows
        // nothing while it does: ask first, in the words the game uses for its other link to the browser (the
        // Innkeeper's Special on phones)
        private void OpenProduct(ShopSlot slot, ProductDataModel product)
        {
            string url = slot.WebshopUrl();
            if (string.IsNullOrEmpty(url))
            {
                slot.ClickOpen();
                return;
            }
            int session = m_shopSession;
            var shop = m_target;
            long productId = product.PmtId;
            ModLog.Info("shop: a product of the Battle.net web shop, asking before the browser opens");
            DialogManager.Get().ShowPopup(new AlertPopup.PopupInfo
            {
                m_showAlertIcon = false,
                m_headerText = GameStrings.Format("GLUE_INNKEEPERS_SPECIAL_CONFIRM_POPUP_HEADER"),
                m_text = GameStrings.Get("GLUE_INNKEEPERS_SPECIAL_CONFIRM_POPUP_MESSAGE"),
                m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL,
                m_responseCallback = (response, userData) =>
                {
                    if (response != AlertPopup.Response.CONFIRM || !m_readingShop || !IsCurrentShop(shop, session) ||
                        m_curState != State.PRODUCT_MENU) return;
                    // Shop slots are reused. Consent only applies to the offer and link the player heard.
                    if (m_productsChanged || !shop.IsBrowserReady || shop.IsBrowserDirty ||
                        slot == null || slot.BrowserButtonDataModel?.DisplayProduct != product ||
                        product.PmtId != productId || !CanOpen(product) || slot.WebshopUrl() != url ||
                        !m_browser.GetActiveSections().Any(section => section.GetActiveSlots().Contains(slot)))
                        m_productsChanged = true;
                    else slot.ClickOpen();
                },
            });
        }

        private void BackFromProductMenu()
        {
            m_productsChanged = false;
            if (m_shopTabController.GetNumberOfActiveSubTabs() <= 1)
            {
                ReadMainMenu();
            }
            else
            {
                ReadSubTabs(returning: true);
            }
        }

        internal IEnumerator OnTabChanged(int tabIdx, int subTabIdx)
        {
            if (!m_readingShop || m_mainMenu == null || !Ui.IsCurrentlyFocused(this)
                || (m_curState != State.LOADING && m_curTabIdx == tabIdx && m_curSubTabIdx == subTabIdx))
            {
                yield break;
            }
            var shop = m_target;
            int session = m_shopSession;
            int change = ++m_tabChange;
            if (m_curState != State.LOADING)
            {
                m_stateBeforeTabChange = m_curState;
            }
            m_curState = State.LOADING;
            m_readAgainAt = -1f;
            yield return WaitForBrowser(shop, session);
            if (!IsCurrentShop(shop, session) || change != m_tabChange)
            {
                yield break;
            }
            if (m_curTabIdx != tabIdx)
            {
                ReadCurrentTab();
            }
            else if (m_curSubTabIdx != subTabIdx)
            {
                ReadProducts();
            }
            else
            {
                m_curState = m_stateBeforeTabChange;
            }
            m_curTabIdx = tabIdx;
            m_curSubTabIdx = subTabIdx;
        }

        // After a purchase, the reward popups (the hero set, then its card back) close back onto the shop's product
        // list. When the shop gets the keys back from another reader, the option you're on is read again (with one
        // product left, Up and Down say nothing at the list's ends, so the shop seemed frozen), a moment later so that
        // a popup coming straight after (the second reward) isn't talked over.
        private bool m_wasFocused;
        private bool m_productsChanged;
        private float m_readAgainAt = -1f;
        private State m_stateBeforeTabChange;

        internal static void Frame() => s_instance.WatchFocus();

        private void WatchFocus()
        {
            if (!m_readingShop)
            {
                return;
            }
            if (m_target == null || !m_target.IsOpen())
            {
                OnGameShopClosed(null);
                return;
            }
            bool focused = Ui.IsCurrentlyFocused(this) && Ui.HasFocusedUI;
            if (!focused)
            {
                m_readAgainAt = -1f;
            }
            else if (m_productsChanged && m_curState == State.PRODUCT_MENU)
            {
                if (m_target.IsBrowserReady && !m_target.IsBrowserDirty) ReadProducts();
            }
            else if (!m_wasFocused)
            {
                m_readAgainAt = Time.realtimeSinceStartup + 0.4f;
            }
            else if (m_readAgainAt > 0f && Time.realtimeSinceStartup >= m_readAgainAt)
            {
                m_readAgainAt = -1f;
                ReadWhereYouAre();
            }
            m_wasFocused = focused;
        }

        private void OnGameShopClosed(StoreClosedArgs args)
        {
            if (!m_readingShop)
            {
                return;
            }
            if (m_target != null)
            {
                m_target.OnClosed -= OnGameShopClosed;
            }
            m_readingShop = false;
            m_shopSession++;
            m_mainMenu = null;
            m_subTabMenu = null;
            m_productMenu = null;
            m_productPageOpened = false;
            m_productsChanged = false;
            ChainMenu.Closed(null);
            m_wasFocused = false;
            m_readAgainAt = -1f;
            Ui.HideUI(this);
        }

        private void ReadWhereYouAre()
        {
            ModLog.Info($"shop: keys back from another reader, reading {m_curState} again");
            switch (m_curState)
            {
                case State.MAIN_MENU:
                    m_mainMenu?.StartReading();
                    break;
                case State.SUB_TAB_MENU:
                    m_subTabMenu?.StartReading();
                    break;
                case State.PRODUCT_MENU:
                    m_productMenu?.StartReading();
                    break;
            }
        }

        internal void OnProductPageClosed(bool regenerateMenu)
        {
            if (!m_productPageOpened)
            {
                return;
            }
            m_productPageOpened = false;
            if (!m_readingShop || m_target == null || !m_target.IsOpen())
            {
                return;
            }
            // Read here already: no second reading when the shop gets the keys back
            m_wasFocused = true;
            m_readAgainAt = -1f;
            if (m_curState == State.PRODUCT_MENU && (regenerateMenu || !m_target.IsBrowserReady || m_target.IsBrowserDirty))
            {
                // The successful purchase may cause the store to rebuild all slot widgets on the next frame.
                m_productsChanged = true;
            }
            else if (m_curState == State.PRODUCT_MENU)
            {
                m_productMenu?.ReadCurrentOption();
            }
            else ReadWhereYouAre();
        }

        public void HandlePopupInput()
        {
            switch (m_curState)
            {
                case State.LOADING:
                    if (KeyBinding.BACK.IsPressed() && m_target != null)
                    {
                        m_target.Close(true);
                    }
                    break;
                case State.MAIN_MENU:
                    m_mainMenu.HandlePopupInput();
                    break;
                case State.SUB_TAB_MENU:
                    m_subTabMenu.HandlePopupInput();
                    break;
                case State.PRODUCT_MENU:
                    if (!m_productsChanged || KeyBinding.BACK.IsPressed()) m_productMenu.HandlePopupInput();
                    else if (KeyContext.AnyKeyDown) Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                    break;
                default:
                    return;
            }
        }

        public string GetPopupHelp()
        {
            switch (m_curState)
            {
                case State.MAIN_MENU:
                    return m_mainMenu?.GetHelp() ?? "";
                case State.SUB_TAB_MENU:
                    return m_subTabMenu?.GetHelp() ?? "";
                case State.PRODUCT_MENU:
                    return m_productMenu?.GetHelp() ?? "";
                default:
                    return CommonWords.GLOBAL_PLEASE_WAIT;
            }
        }
    }
}
