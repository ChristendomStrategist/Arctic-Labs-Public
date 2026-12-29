using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // One of the redraft slots in the Arena's deck editor: the card in it, or that it's empty
    internal class RedraftSlotItem : UiItem
    {
        private readonly DraftCardItem m_card;

        internal RedraftCardSlot Slot { get; }

        internal RedraftSlotItem(IUiComponent parent, RedraftCardSlot slot, EntityDef card) : base(parent)
        {
            Slot = slot;
            m_card = card == null ? null : new DraftCardItem(parent, card, RelatedCards.Sideboard(DraftManager.Get()?.GetDraftDeck(), card.GetCardId()));
        }

        internal override List<string> GetLines()
        {
            return m_card?.GetLines() ?? new List<string> { Words.Format(WordKey.ARENA_REDRAFT_EMPTY_SLOT, Slot.Index + 1) };
        }

        internal override IEnumerable<List<string>> GetPages() => m_card?.GetPages() ?? base.GetPages();
    }
}
