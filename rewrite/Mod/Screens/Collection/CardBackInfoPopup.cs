using System;
using Hearthstone.UI;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A card back's preview in the collection: its description, making it a favorite and, where the game sells it
    // there, buying it with gold (CardBackInfoManager). PopupHooks.cs drives it.
    internal class CardBackInfoPopup : IUiPopup
    {
        private static readonly CardBackInfoPopup s_instance = new CardBackInfoPopup();

        internal static CardBackInfoPopup For(CardBackInfoManager target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        // What the game offers for the card back, by the names it gives the preview's states (UpdateView)
        private const string ENOUGH_GOLD = "SUFFICIENT_CURRENCY";
        private const string NOT_ENOUGH_GOLD = "INSUFFICIENT_CURRENCY";
        private const string OWNED = "MAKE_FAVORITE";

        private CardBackInfoManager m_target;
        private UiMenu m_menu;
        // What the menu was made from
        private string m_menuOffer;

        private string Offer => m_target.Field<VisualController>("m_userActionVisualController")?.State;
        private int? CardBack => m_target.Field<int?>("m_currentCardBackIdx");
        private bool CanFavorite => CardBack is int id && (CardBackManager.Get()?.CanToggleFavoriteCardBack(id) ?? false);

        internal void ReadCardBackPreview()
        {
            Ui.ShowUI(this);
            BuildMenu();
            m_menu.StartReading();
        }

        private void BuildMenu()
        {
            var id = CardBack;
            m_menu = new UiMenu(this, MenuData.CardBackName(id), m_target.CancelPreview);
            m_menu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_READ_FLAVOR), () => Ui.Output(this, MenuData.CardBackDescription(id)));
            FavoriteChoice.Add(m_menu, this, GameStrings.Get(CardBackManager.Get().MultipleFavoriteCardBacksEnabled()
                ? "GLUE_COLLECTION_MANAGER_FAVORITE_BUTTON_MULTIPLE" : "GLUE_COLLECTION_MANAGER_FAVORITE_BUTTON"),
                () => CardBack == id && CanFavorite, () => id.HasValue && CardBackManager.Get().IsCardBackOwned(id.Value),
                () => m_target.m_favoriteButton.TriggerRelease());
            AddBuyOption();
            m_menuOffer = OfferAndFavorite();
        }

        // The game sells card backs here for gold only (StartPurchaseTransaction) and asks its own "Are you sure"
        // first, so the option presses its Buy button; with too little gold it says so instead
        private void AddBuyOption()
        {
            var offer = Offer;
            if (offer != ENOUGH_GOLD && offer != NOT_ENOUGH_GOLD)
            {
                return;
            }
            long price = GoldPrice();
            if (price <= 0)
            {
                return;
            }
            string label = Words.Format(WordKey.UI_SHOP_ITEM_BUY_FOR_N_GOLD, price);
            if (offer == ENOUGH_GOLD)
            {
                m_menu.AddOption(label, () =>
                {
                    if (Offer == ENOUGH_GOLD)
                    {
                        m_target.m_buyButton.TriggerRelease();
                    }
                });
            }
            else
            {
                m_menu.AddOption(label, () => Ui.Output(this, GameStrings.Get("GAMEPLAY_PlayErrors_REQ_ENOUGH_COIN")));
            }
        }

        // Its price when that's in gold; 0 otherwise
        private long GoldPrice()
        {
            try
            {
                var price = CardBack is int id ? CardBackManager.Get()?.GetCollectionManagerCardBackPriceDataModel(id) : null;
                return price != null && price.Currency == CurrencyType.GOLD ? (long)Math.Round(price.Amount) : 0;
            }
            catch (Exception e)
            {
                ModLog.Error("card back price: " + e.Message);
                return 0;
            }
        }

        private string OfferAndFavorite() => $"{Offer}|{CanFavorite}";

        // Each frame (MenuHooks.Frame): the game updates the preview when a purchase finishes (the card back is yours
        // and can be made a favorite) or your gold changes. Once the preview has the focus again, the menu follows:
        // read again after a change to buying, made again quietly when the game had only just set the preview up.
        internal static void Frame()
        {
            var me = s_instance;
            if (me.m_target == null || me.m_menu == null || !Ui.IsCurrentlyFocused(me))
            {
                return;
            }
            var before = me.m_menuOffer;
            if (me.OfferAndFavorite() == before)
            {
                return;
            }
            int index = me.m_menu.GetIndex();
            bool wasBuying = before != null && (before.StartsWith(ENOUGH_GOLD + "|") || before.StartsWith(NOT_ENOUGH_GOLD + "|"));
            me.BuildMenu();
            if (wasBuying)
            {
                // Bought: on to making it a favorite (the option after the flavor text)
                if (me.Offer == OWNED && me.CanFavorite && me.m_menu.GetNumItems() > 1)
                {
                    me.m_menu.SetIndex(1);
                }
                me.m_menu.StartReading();
            }
            else
            {
                me.m_menu.SetIndex(Math.Max(0, Math.Min(index, me.m_menu.GetNumItems() - 1)));
                me.m_menu.ContinueSilently();
            }
        }

        internal void HideThis() => Ui.HideUI(this);

        public void HandlePopupInput() => m_menu?.HandlePopupInput();

        public string GetPopupHelp() => m_menu?.GetHelp();
    }
}
