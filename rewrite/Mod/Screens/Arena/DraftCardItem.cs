using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A card offered in the Arena draft or a dungeon run: a hero, a hero power or any other card
    internal class DraftCardItem : UiItem
    {
        private readonly EntityDef m_card;
        private readonly List<string> m_sideboard; // the cards inside it, or null

        internal int ChoiceIndex { get; }

        internal DraftCardItem(IUiComponent parent, EntityDef card, List<string> sideboard = null) : this(parent, card, sideboard, -1)
        {
        }

        internal DraftCardItem(IUiComponent parent, EntityDef card, List<string> sideboard, int choiceIndex) : base(parent)
        {
            m_card = card;
            m_sideboard = sideboard;
            ChoiceIndex = choiceIndex;
        }

        // What the Arena shows in its tray beside a card
        internal override IEnumerable<List<string>> GetPages() => RelatedCards.InDeck(m_card, m_sideboard);

        internal override List<string> GetLines()
        {
            switch (m_card.GetCardType())
            {
                case TAG_CARDTYPE.HERO:
                    return HeroLines();
                case TAG_CARDTYPE.HERO_POWER:
                    return HeroPowerLines();
                default:
                    var lines = CardWords.GetLinesForNormalEntityDef(m_card, TAG_PREMIUM.NORMAL);
                    CardWords.AddLineIfExists(CardWords.GetSet(m_card), lines);
                    return lines;
            }
        }

        private List<string> HeroLines()
        {
            var lines = new List<string> { Name };
            if (m_card.IsHeroSkin())
            {
                lines.Add(GameStrings.GetClassName(m_card.GetClass()));
            }
            else if (m_card.GetArmor() > 0)
            {
                // A hero card you play
                lines.Add(CardWords.GetCardCost(m_card.GetCost()));
                lines.Add(CardWords.GetType(m_card.GetCardType()));
                lines.Add(Words.Format(WordKey.READ_HERO_CARD_ARMOR, m_card.GetArmor()));
                CardWords.AddLineIfExists(m_card.GetCardTextInHand(), lines);
                lines.AddRange(CardWords.GetHeroPowerCardLinesForHeroCard(m_card.GetCardId()));
                CardWords.AddLineIfExists(CardWords.GetRarity(m_card), lines);
                CardWords.AddLineIfExists(CardWords.GetSet(m_card), lines);
            }
            else
            {
                CardWords.AddLineIfExists(CardWords.GetResourcesForEntityDef(m_card), lines);
            }
            return lines;
        }

        private List<string> HeroPowerLines()
        {
            var lines = new List<string> { Name, CardWords.GetCardCost(m_card.GetCost()) };
            CardWords.AddLineIfExists(m_card.GetCardTextInHand(), lines);
            return lines;
        }

        private string Name => CardWords.GetNameWithPremium(m_card.GetName(), TAG_PREMIUM.NORMAL);
    }
}
