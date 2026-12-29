using System.Collections.Generic;
using Hearthstone.DataModels;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A product with a list of its cards: a mini-set (MiniSetProductPage) or a deck (SellableDeckProductPage)
    internal class CardListPage : ShopProductPage
    {
        private UiList<CollectionCardItem> m_cards;

        protected override void AddMenuOptions()
        {
            var variant = m_page.Field<ProductSelectionDataModel>("m_productSelection").Variant;
            m_menu.AddOption(Words.Get(WordKey.UI_SHOP_ITEM_READ_DESCRIPTION), () => ReadDescription(variant));
            m_menu.AddOption(Words.Get(WordKey.UI_SHOP_READ_CARDS), ReadCards);
            AddPrices(variant);
        }

        private void ReadCards()
        {
            var cards = new List<CollectionCardItem>();
            foreach (var tile in m_page.Field<ShopCardList>("m_cardList").Field<MiniSetDetailsDataModel>("m_dataModel").CardTiles)
            {
                var card = CardVariants.NewCard(GameUtils.GetCardRecord(tile.CardId), DefLoader.Get().GetEntityDef(tile.CardId), TAG_PREMIUM.NORMAL);
                if (card != null)
                {
                    card.OwnedCount = tile.Count;
                    cards.Add(new CollectionCardItem(Popup, card, true, true));
                }
            }
            m_cards = new UiList<CollectionCardItem>(Popup, cards);
            m_cards.StartReading();
            m_state = State.CARDS;
        }

        internal override void Resume()
        {
            if (m_state == State.CARDS && m_cards != null) m_cards.StartReadingFromIndex(m_cards.GetItemBeingReadIndex());
            else base.Resume();
        }

        internal override void HandlePopupInput()
        {
            if (m_state != State.CARDS)
            {
                base.HandlePopupInput();
            }
            else if (KeyBinding.BACK.IsPressed())
            {
                ReadMenu();
            }
            else if (m_cards.HandlePopupInput())
            {
                // The page scrolls along
                var scrollbar = m_page.Field<UIBScrollable>("m_scrollbar");
                var rows = scrollbar.Field<List<UIBScrollableItem>>("m_scrollableItems");
                int row = m_cards.GetItemBeingReadIndex();
                if (rows != null && row >= 0 && row < rows.Count)
                {
                    GameUi.CenterInView(scrollbar, rows[row].gameObject);
                }
            }
        }

        internal override string GetPopupHelp() => m_state == State.CARDS ? Words.Get(WordKey.UI_SHOP_READ_CARDS_HELP) : base.GetPopupHelp();
    }
}
