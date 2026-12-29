using System;
using System.Globalization;
using Hearthstone.DataModels;
using Hearthstone.UI;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A hero skin's preview in the collection (BaseHeroSkinInfoManager): its description, making it a favorite, and
    // buying it with gold, Runestones or Arcane Orbs you already have, never real money. PopupHooks.cs drives it.
    internal class HeroSkinInfoPopup : IUiPopup
    {
        private static readonly HeroSkinInfoPopup s_instance = new HeroSkinInfoPopup();

        internal static HeroSkinInfoPopup For(BaseHeroSkinInfoManager target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        private BaseHeroSkinInfoManager m_target;
        private UiMenu m_menu;

        private EntityDef Hero => m_target.Field<EntityDef>("m_currentEntityDef");
        private bool IsVanillaHero => m_target.Field<string>("m_desiredVisibilityState") == "SHOW_VANILLA_HERO";
        private UIBButton FavoriteButton => IsVanillaHero ? m_target.m_vanillaHeroFavoriteButton : m_target.m_newHeroFavoriteButton;
        private UIBButton BuyButton => IsVanillaHero ? m_target.m_vanillaHeroBuyButton : m_target.m_newHeroBuyButton;

        internal void ReadHeroSkinPreview()
        {
            Ui.ShowUI(this);
            m_menu = new UiMenu(this, Hero.GetName(), m_target.CancelPreview);
            m_menu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_READ_FLAVOR),
                () =>
                {
                    Ui.Output(this, m_target.Field<CardHeroDbfRecord>("m_currentHeroRecord")?.Description);
                    CollectionScreen.SayArtist(this, Hero.GetArtistName(TAG_PREMIUM.NORMAL));
                });
            string id = Hero.GetCardId();
            FavoriteChoice.Add(m_menu, this, FavoriteButton?.GetText(), () => Hero.GetCardId() == id &&
                (bool)(Reflect.Call(m_target, "CanToggleFavorite") ?? false),
                () => Owns(id),
                () => FavoriteButton.TriggerRelease());
            AddBuyOption();
            m_menu.StartReading();
        }

        private bool Owns(string id)
        {
            var collection = CollectionManager.Get();
            int dbId = GameUtils.TranslateCardIdToDbId(id);
            if (m_target is BaconGuideSkinInfoManager) return collection.OwnsBattlegroundsGuideSkin(dbId);
            if (m_target is BaconHeroSkinInfoManager)
                return !collection.IsBattlegroundsHeroSkinCard(dbId) || collection.OwnsBattlegroundsHeroSkin(dbId);
            return HeroSkinUtils.IsHeroSkinOwned(id);
        }

        // By the state the game gives the preview (UpdateView). A hero skin can have a price in money too, and the
        // game's button would sell it for that: it isn't offered then.
        private void AddBuyOption()
        {
            var price = Price();
            bool isOffered = price != null && ShopWords.IsOwned(price.Currency);
            switch (m_target.Field<VisualController>("m_userActionVisualController")?.State)
            {
                case "SUFFICIENT_CURRENCY" when isOffered:
                    m_menu.AddOption(BuyLabel(price), () => Buy(price));
                    break;
                case "INSUFFICIENT_CURRENCY" when isOffered:
                    m_menu.AddOption(BuyLabel(price), () => Ui.Output(this, StoreRunestones.IsRunestones(price.Currency)
                        ? Words.Get(WordKey.UI_SHOP_NOT_ENOUGH_RUNESTONES)
                        : GameStrings.Get("GAMEPLAY_PlayErrors_REQ_ENOUGH_COIN")));
                    break;
                case "AVAILABLE_IN_LUCKY_DRAW" when m_target.m_buyInLuckyDrawButton != null:
                    m_menu.AddOption(GameStrings.Get("GLUE_LUCKY_DRAW_CM_DEEPLINK_BUTTON_TEXT"), m_target.m_buyInLuckyDrawButton.TriggerRelease);
                    break;
            }
        }

        // The game asks "are you sure" and then charges the price it has at that moment: still the one offered here
        private void Buy(PriceDataModel offered)
        {
            var now = Price();
            if (now == null || now.Currency != offered.Currency || now.Amount != offered.Amount)
            {
                ShopWords.SayPriceUnsure(this);
                return;
            }
            BuyButton.TriggerRelease();
        }

        // What the game charges for it: the purchase starts with this price's currency and amount
        private PriceDataModel Price()
        {
            try
            {
                return HeroSkinUtils.GetCollectionManagerHeroSkinPriceDataModel(Hero.GetCardId());
            }
            catch (Exception e)
            {
                ModLog.Error("hero skin price: " + e.Message);
                return null;
            }
        }

        private static string BuyLabel(PriceDataModel price)
        {
            var text = StoreRunestones.IsRunestones(price.Currency) ? WordKey.UI_SHOP_ITEM_BUY_FOR_N_RUNESTONES
                : price.Currency == CurrencyType.CN_ARCANE_ORBS ? WordKey.UI_SHOP_ITEM_BUY_FOR_N_ARCANE_ORBS : WordKey.UI_SHOP_ITEM_BUY_FOR_N_GOLD;
            return Words.Format(text, price.Amount.ToString("0.##", CultureInfo.InvariantCulture));
        }

        internal void HideThis() => Ui.HideUI(this);

        public void HandlePopupInput() => m_menu?.HandlePopupInput();

        public string GetPopupHelp() => m_menu?.GetHelp();
    }
}
