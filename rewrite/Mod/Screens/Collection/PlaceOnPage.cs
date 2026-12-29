using System.Collections.Generic;

namespace HearthstoneAccess
{
    // Where a card, hero skin, coin or card back is on the collection's pages. The game's own card there
    // (CollectionCardVisual) shows its keywords when the mouse is over it, marks it as seen, goes into the deck when
    // clicked and opens its details when right-clicked: here it's told so directly.
    internal sealed class PlaceOnPage
    {
        private readonly CollectionCardActors m_actors;
        private CollectionCardVisual m_visual;

        internal PlaceOnPage(CollectionCardActors actors)
        {
            m_actors = actors;
        }

        private static BookPageManager Pages => CollectionManager.Get()?.GetCollectibleDisplay()?.GetPageManager();

        // The one that has this card now: the game uses the same ones again for each page it shows
        private CollectionCardVisual Visual()
        {
            if (m_visual == null || m_visual.GetCollectionCardActors() != m_actors)
            {
                m_visual = null;
                foreach (var page in new[] { "m_pageA", "m_pageB" })
                {
                    var visuals = Pages?.Field<BookPageDisplay>(page)?.Field<List<CollectionCardVisual>>("m_collectionCardVisuals");
                    m_visual = m_visual != null ? m_visual : visuals?.Find(v => v != null && v.GetCollectionCardActors() == m_actors);
                }
            }
            return m_visual;
        }

        // Each frame while it's being read. The game's card ignores the mouse while the pages turn or a card is open.
        internal void Hover()
        {
            var visual = Visual();
            if (visual != null)
            {
                GameHover.Over(visual, !Pages.ArePagesTurning() && !(CraftingManager.Get()?.IsCardShowing() ?? false), m_actors);
            }
        }

        // The page can reuse actors. Look up the current lock at the time of the key.
        internal string CannotAdd(EntityDef card)
        {
            var visual = Visual();
            if (visual == null || !visual.IsShown()) return CommonWords.GLOBAL_PLEASE_WAIT;
            var type = visual.Field<CollectionCardVisual.LockType>("m_lockType");
            if (type == CollectionCardVisual.LockType.NONE) return null;
            if (type == CollectionCardVisual.LockType.BANNED) return GameStrings.Get("GLUE_COLLECTION_LOCK_CARD_BANNED");
            string reason = visual.m_cardLock?.Field<string>("m_lockReason");
            if (!string.IsNullOrEmpty(reason)) return reason;
            if (type == CollectionCardVisual.LockType.MAX_COPIES_IN_DECK)
                return GameStrings.Format("GLUE_COLLECTION_LOCK_MAX_DECK_COPIES", card?.IsElite() == true ? 1 : 2);
            return GameStrings.Get(type == CollectionCardVisual.LockType.NO_MORE_INSTANCES
                ? "GLUE_COLLECTION_LOCK_NO_MORE_INSTANCES" : "GLUE_COLLECTION_LOCK_CARD_NOT_PLAYABLE");
        }

        // Into the deck being edited; or its details, while crafting
        internal void Click()
        {
            if (CraftingTray.Get()?.IsShown() ?? false)
            {
                GameHover.Leave();
            }
            GameUi.Press(Visual());
        }

        // Its details: crafting, or the preview of a hero skin, card back or coin
        internal void RightClick()
        {
            var visual = Visual();
            GameHover.Leave();
            if (visual != null)
            {
                visual.TriggerRightClick();
            }
        }
    }
}
