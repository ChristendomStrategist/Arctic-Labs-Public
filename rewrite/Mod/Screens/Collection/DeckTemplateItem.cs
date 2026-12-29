using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A recommended deck with how many of its cards you have, or the custom deck
    class DeckTemplateItem : UiItem
    {
        private readonly DeckTemplatePickerButton m_button;
        private readonly string m_title;
        private readonly bool m_isCustomDeck;

        internal DeckTemplateItem(IUiComponent parent, DeckTemplatePickerButton button, string title, bool isCustomDeck = false) : base(parent)
        {
            m_button = button;
            m_title = title;
            m_isCustomDeck = isCustomDeck;
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string> { m_title };
            if (!m_isCustomDeck)
            {
                ret.Add(Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_RECIPE_OWNED_CARDS_COUNT, m_button.GetOwnedCardCount(), CollectionManager.Get().GetDeckSize()));
            }
            return ret;
        }
    }
}
