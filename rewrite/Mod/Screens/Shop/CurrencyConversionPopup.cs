using HearthstoneAccess.Core;

// The shop page that turns Runestones into Arcane Orbs, the booster currency in China (CurrencyConversionPage; it has
// no product container, so ProductPopup doesn't see it). Left and Right change the amount (said each time), Home and
// End go to the least and the most you can afford, Enter buys, Backspace closes. Enter only buys with a currency you
// own and only what you can afford (never real money), as in the rest of the shop. MenuHooks.Frame runs Frame.
namespace HearthstoneAccess
{
    internal class CurrencyConversionPopup : IUiPopup
    {
        private static readonly CurrencyConversionPopup s_instance = new CurrencyConversionPopup();

        private CurrencyConversionPage m_target;

        internal static void Frame()
        {
            var page = Shop.Get()?.ProductPageController?.CurrentProductPage as CurrencyConversionPage;
            if (page == null || !page.IsOpen)
            {
                if (!ReferenceEquals(s_instance.m_target, null))
                {
                    Ui.HideUI(s_instance);
                    s_instance.m_target = null;
                }
                return;
            }
            if (page != s_instance.m_target)
            {
                s_instance.m_target = page;
                s_instance.Read();
            }
        }

        private int MaxAffordable => m_target.Field<int>("m_maxAffordable");

        private int Selected => m_target.Field<int>("m_selectedQuantity");

        private void Read()
        {
            Ui.ShowUI(this);
            Ui.Output(this, Words.Format(WordKey.UI_SHOP_CURRENCY_CONVERSION_PAGE_MAX_AMOUNT, MaxAffordable));
            Ui.Output(this, GetPopupHelp());
        }

        private void Increment(int delta)
        {
            Reflect.Call(m_target, "IncrementQuantity", delta);
            Ui.Output(this, Selected.ToString());
        }

        private void Buy()
        {
            // Checked on what's actually charged (the selected variant's price)
            if (!ShopWords.ChargesOwnedCurrency(m_target, 0, null, this))
            {
                return;
            }
            if (Selected < 1 || Selected > MaxAffordable)
            {
                Ui.Output(this, Words.Get(WordKey.UI_SHOP_NOT_ENOUGH_RUNESTONES));
                return;
            }
            Reflect.Call(m_target, "TryBuy", 0);
        }

        private void Close()
        {
            Ui.HideUI(this);
            m_target.Close();
        }

        public void HandlePopupInput()
        {
            if (m_target == null)
            {
                return;
            }
            if (KeyBinding.GLOBAL_LEFT.IsPressed())
            {
                Increment(-1);
            }
            else if (KeyBinding.GLOBAL_RIGHT.IsPressed())
            {
                Increment(1);
            }
            else if (KeyBinding.READ_FIRST_ITEM.IsPressed())
            {
                Increment(-Selected);
            }
            else if (KeyBinding.READ_LAST_ITEM.IsPressed())
            {
                Increment(MaxAffordable);
            }
            else if (KeyBinding.GLOBAL_BACK.IsPressed())
            {
                Close();
            }
            else if (KeyBinding.GLOBAL_CONFIRM.IsPressed())
            {
                Buy();
            }
        }

        public string GetPopupHelp()
        {
            return SpokenText.CombineSentences(Words.Get(WordKey.UI_SHOP_CURRENCY_CONVERSION_PAGE_HELP), CommonWords.GLOBAL_PRESS_ENTER_TO_CONFIRM_OR_BACKSPACE_TO_CANCEL);
        }
    }
}
