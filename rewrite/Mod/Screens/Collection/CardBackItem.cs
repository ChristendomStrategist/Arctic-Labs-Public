using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A card back on a page of the collection
    class CardBackItem : CollectibleItem
    {
        private readonly int m_id;
        private readonly PlaceOnPage m_place;

        internal CardBackItem(IUiComponent parent, int id, CollectionCardActors actors) : base(parent)
        {
            m_id = id;
            m_place = new PlaceOnPage(actors);
        }

        internal override List<string> GetLines()
        {
            var cardBacks = CardBackManager.Get();
            var ret = new List<string> { GetName() };
            if (cardBacks?.IsCardBackFavorited(m_id) ?? false)
            {
                ret.Add(GameStrings.Get("GLUE_COLLECTION_MANAGER_FAVORITE_CARD_BACK"));
            }
            CardWords.AddOwnedLine(ret, cardBacks?.IsCardBackOwned(m_id) ?? false ? 1 : 0);
            return ret;
        }

        internal int GetCardBackId() => m_id;

        internal override string GetName() => MenuData.CardBackName(m_id);

        // Into the deck being edited, as the game's click; else its preview
        internal override void Activate()
        {
            if (CollectionScreen.Get().IsInEditDeckMode())
            {
                m_place.Click();
            }
            else
            {
                m_place.RightClick();
            }
        }

        internal override void Hover() => m_place.Hover();
    }
}
