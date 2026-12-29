using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A Battlegrounds board on the collection's page. Enter opens its details, as clicking it does.
    class BoardItem : CollectibleItem
    {
        private readonly CollectibleBattlegroundsBoard m_board;

        private readonly bool m_new;

        internal BoardItem(IUiComponent parent, CollectibleBattlegroundsBoard board) : base(parent)
        {
            m_board = board;
            m_new = board.IsNewCollectible;
        }

        internal override void Activate()
        {
            var page = CollectionGameExtensions.CurrentBattlegroundsPage();
            var pageModel = (BattlegroundsBoardSkinCollectionPageDataModel)Reflect.Call(page, "GetOrCreateBoardCollectionPageDataModel");
            var board = pageModel?.BoardSkinList?.FirstOrDefault(b => b.BoardDbiId == m_board.DbfRecord.ID) ?? m_board.CreateBoardDataModel();
            page?.OnBoardClicked(board, pageModel);
        }

        internal override List<string> GetLines()
        {
            var lines = new List<string> { MarkedName(m_new) };
            if (m_board.IsFavorite)
            {
                lines.Add(GameStrings.Get("GLUE_BACON_COLLECTION_FAVORITE_BOARD"));
            }
            CardWords.AddOwnedLine(lines, m_board.OwnedCount);
            CardWords.AddLineIfExists(GameStrings.GetRarityText((TAG_RARITY)m_board.DbfRecord.Rarity), lines);
            return lines;
        }

        internal override string GetName() => m_board.DbfRecord.CollectionName;

        // Nothing to hover: it opens through the page itself
        internal override void Hover()
        {
        }
    }

    // A Battlegrounds emote on the collection's page. Enter opens its details, where it goes into the emote deck.
    class EmoteItem : CollectibleItem
    {
        private readonly CollectibleBattlegroundsEmote m_emote;

        private readonly bool m_new;

        internal EmoteItem(IUiComponent parent, CollectibleBattlegroundsEmote emote) : base(parent)
        {
            m_emote = emote;
            m_new = emote.IsNewCollectible;
        }

        internal override void Activate()
        {
            var page = CollectionGameExtensions.CurrentBattlegroundsPage();
            var pageModel = (BattlegroundsEmoteCollectionPageDataModel)Reflect.Call(page, "GetOrCreateEmoteCollectionPageDataModel");
            var emote = pageModel?.EmoteList?.FirstOrDefault(e => e.EmoteDbiId == m_emote.DbfRecord.ID) ?? m_emote.CreateEmoteDataModel();
            page?.OnEmoteClicked(emote, pageModel);
        }

        internal override List<string> GetLines()
        {
            var lines = new List<string> { MarkedName(m_new) };
            if (CollectionManager.Get().IsEquippedBattlegroundsEmote(m_emote.EmoteId))
            {
                lines.Add(GameStrings.Get("GLUE_BACON_COLLECTION_EQUIPPED_EMOTE"));
            }
            CardWords.AddOwnedLine(lines, m_emote.OwnedCount);
            CardWords.AddLineIfExists(GameStrings.GetRarityText((TAG_RARITY)m_emote.DbfRecord.Rarity), lines);
            return lines;
        }

        internal override string GetName() => m_emote.DbfRecord.CollectionShortName;

        internal override void Hover()
        {
        }
    }
}
