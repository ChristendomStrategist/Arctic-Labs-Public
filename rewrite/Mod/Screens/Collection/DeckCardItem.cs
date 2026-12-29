using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    class DeckCardItem : UiItem
    {
        private CollectionCardItem m_card;

        private CollectibleCard m_collectibleCard;

        private readonly DeckTrayDeckTileVisual m_cardTile;

        private readonly CollectionDeckSlot m_slot;
        private string m_cardId;

        private readonly CollectionDeck m_deck; // for the cards inside a card, or null

        private bool m_includeEligibility;

        public DeckCardItem(IUiComponent parent, DeckTrayDeckTileVisual cardTile, bool includeEligibility = true) : base(parent)
        {
            m_cardTile = cardTile;
            m_slot = cardTile?.GetSlot();
            m_deck = cardTile?.GetDeck();
            m_includeEligibility = includeEligibility;
            SetupCard();
        }

        public DeckCardItem(IUiComponent parent, CollectionDeckSlot slot, bool includeEligibility = true, CollectionDeck deck = null) : base(parent)
        {
            m_slot = slot;
            m_deck = deck;
            m_includeEligibility = includeEligibility;
            SetupCard();
        }

        private void SetupCard()
        {
            var cardId = m_slot?.CardID;
            if (string.IsNullOrEmpty(cardId) || (m_cardId != null && cardId != m_cardId)) return;
            m_cardId = cardId;
            if (m_cardTile != null && (m_cardTile.GetSlot() != m_slot || m_cardTile.GetActor() == null)) return;
            if (m_cardTile == null && CollectionManager.Get() == null) return;
            var cardRecord = GameUtils.GetCardRecord(cardId);
            if (cardRecord == null) return;
            var cardEntityDef = m_slot.GetEntityDef();
            var premium = m_cardTile != null ? m_cardTile.GetPremium() : m_slot.PreferredPremium;

            m_collectibleCard = CardVariants.NewCard(cardRecord, cardEntityDef, premium);
        }

        internal override List<string> GetLines()
        {
            // A deck tile's actor and card data can arrive after the row was built. Retry only for this slot.
            if (m_collectibleCard == null) SetupCard();
            if (m_collectibleCard == null)
            {
                return new List<string> { CommonWords.GLOBAL_PLEASE_WAIT };
            }
            int count = m_slot?.Count ?? 1;
            m_card = new CollectionCardItem(m_parent, m_collectibleCard, count);
            var lines = m_card.GetLines();
            var eligibility = m_includeEligibility ? GetEligibility() : null;
            if (eligibility != null)
            {
                lines.Insert(1, eligibility);
            }
            return lines;
        }

        internal override IEnumerable<List<string>> GetPages() => m_collectibleCard == null
            ? base.GetPages()
            : RelatedCards.InDeck(m_collectibleCard.GetEntityDef(), RelatedCards.Sideboard(m_deck, m_slot?.CardID));

        private string GetEligibility()
        {
            if (m_cardTile != null)
            {
                var deck = m_cardTile.GetDeck();
                if (deck == null || m_cardTile.GetSlot() != m_slot) return null;
                if (!deck.Runes.CanAddRunes(m_collectibleCard.Runes, 3))
                {
                    return Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_INVALID_CARD);
                }
                switch (deck.GetSlotStatus(m_cardTile.GetSlot()))
                {
                    case CollectionDeck.SlotStatus.MISSING:
                        return GameStrings.Get("GLUE_COLLECTION_MANAGER_SEARCH_MISSING");
                    case CollectionDeck.SlotStatus.NOT_VALID:
                        return Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_INVALID_CARD);
                    default:
                        return null;
                }
            }
            else if (!m_slot.Owned)
            {
                return GameStrings.Get("GLUE_COLLECTION_MANAGER_SEARCH_MISSING");
            }
            return null;
        }

        public DeckTrayDeckTileVisual GetCardTile()
        {
            return m_cardTile;
        }
    }
}
