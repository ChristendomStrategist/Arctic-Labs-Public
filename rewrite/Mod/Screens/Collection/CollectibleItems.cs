using System.Collections.Generic;
using System.Linq;

namespace HearthstoneAccess
{
    // The collection page's items to read: cards (hero skins, coins and pets too) or Battlegrounds strikes, boards and
    // emotes; null for others
    internal static class CollectibleItems
    {
        internal static List<CollectibleItem> Make<TCollectible>(ICollection<TCollectible> collectibles, List<CollectionCardActors> cardActors, bool readOwned, bool readFavorites) where TCollectible : ICollectible
        {
            var screen = CollectionScreen.Get();
            switch (collectibles)
            {
                case List<CollectibleCard> cards:
                    return cards.Select((card, i) => (CollectibleItem)new CollectionCardItem(screen, card, true, false, readOwned, readFavorites, cardActors != null && i < cardActors.Count ? cardActors[i] : null)).ToList();
                case List<CollectibleBattlegroundsFinisher> finishers:
                    return finishers.ConvertAll(finisher => (CollectibleItem)new FinisherItem(screen, finisher));
                case List<CollectibleBattlegroundsBoard> boards:
                    return boards.ConvertAll(board => (CollectibleItem)new BoardItem(screen, board));
                case List<CollectibleBattlegroundsEmote> emotes:
                    return emotes.ConvertAll(emote => (CollectibleItem)new EmoteItem(screen, emote));
                default:
                    return null;
            }
        }
    }
}
