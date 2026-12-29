using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // One of the decks you can keep when the loaner decks' time is up
    class LoanerDeckItem : UiItem
    {
        internal readonly CollectionDeck Deck;
        internal readonly DeckTemplateDbfRecord Template;

        internal LoanerDeckItem(CollectionDeck deck, DeckTemplateDbfRecord template) : base(null)
        {
            Deck = deck;
            Template = template;
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string> { Deck.Name, GameStrings.GetClassName(Deck.GetClass()) };
            CardWords.AddLineIfExists(Template.DeckRecord.Description, ret);
            return ret;
        }
    }
}
