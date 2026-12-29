using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Something on a page of the collection: a card, a hero skin, a coin, a card back, a finisher
    abstract class CollectibleItem : UiItem
    {
        protected CollectibleItem(IUiComponent parent) : base(parent)
        {
        }

        // Enter on it
        internal abstract void Activate();

        // Each frame while it's being read: the game shows its keywords and marks it as seen
        internal abstract void Hover();

        internal abstract string GetName();

        protected string MarkedName(bool isNew) => isNew ? SpokenText.CombineWordsWithComma(GetName(), CommonWords.COLLECTION_CARD_NEW) : GetName();
    }
}
