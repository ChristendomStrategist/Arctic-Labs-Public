using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // While a purchase goes through (StorePurchaseAuth): "Working on it...", then whether it worked, and why not. Its
    // words are game strings picked by StartNewTransaction, and the reason given to ShowPurchaseFailure. Driven by the
    // shop-auth-* hooks (CollectionHooks.cs).
    internal class PurchasePopup : IUiPopup
    {
        private static readonly PurchasePopup s_instance = new PurchasePopup();

        internal static PurchasePopup Get() => s_instance;

        private StorePurchaseAuth m_target;
        private bool m_free; // what's "bought" costs nothing (StartNewTransaction's isZeroCostLicense): other words
        private bool m_open;
        // Ui.HideUI restores the page synchronously. The purchase result is responsible for its single reading.
        internal static bool Returning { get; private set; }
        private bool m_finished; // the OK button is up
        private UiTextLines m_text;

        internal PurchasePopup Attach(StorePurchaseAuth target)
        {
            if (target != null && target != m_target)
            {
                GameUi.StartFresh(this);
            }
            m_target = target;
            return this;
        }

        internal void OnTransaction(bool free)
        {
            m_free = free;
        }

        private string Phrase(string key) => GameStrings.Get((m_free ? "GLUE_STORE_AUTH_ZERO_COST_" : "GLUE_STORE_AUTH_") + key);

        internal void ReadPopup()
        {
            m_open = true;
            Ui.ShowUI(this);
            Read(false, Phrase("WAITING"));
        }

        internal void ReadPurchaseSuccess()
        {
            Read(true, Phrase("SUCCESS_HEADLINE"), Sayings.PRESS_ENTER_TO_CONTINUE);
        }

        internal void ReadPurchaseFailure(string details)
        {
            Read(true, Phrase("FAIL_HEADLINE"), details, Sayings.PRESS_ENTER_TO_CONTINUE);
        }

        private void Read(bool finished, params string[] lines)
        {
            m_text = new UiTextLines(this, lines);
            m_text.ReadAllLines();
            m_finished = finished;
        }

        internal void HideThis()
        {
            if (!m_open) return;
            m_open = false;
            Returning = true;
            try { Ui.HideUI(this); }
            finally { Returning = false; }
            ShopProductPage.For(Shop.Get()?.ProductPageController?.CurrentProductPage)?.OnPurchaseClosed(m_target.Field<bool>("m_showingSuccess"));

            // Unblock interface since we're shortcutting a lot of stuff
            StoreManager.Get()?.SetCanTapOutConfirmationUI(closeConfirmationUI: true);
            StoreManager.Get()?.UnblockStoreInterface();
        }

        public void HandlePopupInput()
        {
            m_text?.HandlePopupInput();
            if (m_finished && KeyBinding.CONFIRM.IsPressed())
            {
                m_target.m_okButton.TriggerRelease();
            }
        }

        public string GetPopupHelp() => m_finished ? Sayings.PRESS_ENTER_TO_CONTINUE : "";
    }
}
