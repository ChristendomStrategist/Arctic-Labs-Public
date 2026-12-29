using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    class HeroBuddyCard : BattlegroundsCard
    {
        private Card m_heroCard;

        internal HeroBuddyCard(IUiComponent parent, Card card, Card heroCard) : base(parent, card)
        {
            m_heroCard = heroCard;
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string>();

            ret.AddRange(CardWords.GetHeroBuddyCardLinesForHeroCard(m_heroCard.GetEntity()));

            if (!CardWords.IsCostHidden(m_card)) ret.Insert(1, CardWords.GetCost(m_card));

            return ret;
        }

        internal override IEnumerable<List<string>> GetPages() => RelatedCards.Of(DefLoader.Get().GetEntityDef(m_heroCard.GetEntity().GetHeroBuddyCardId()));
    }
}
