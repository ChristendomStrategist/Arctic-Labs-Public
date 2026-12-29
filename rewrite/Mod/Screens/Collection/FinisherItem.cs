using System.Collections.Generic;
using Hearthstone.DataModels;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    class FinisherItem : CollectibleItem
    {
        private CollectibleBattlegroundsFinisher m_finisher;

        private readonly bool m_new;

        internal FinisherItem(IUiComponent parent, CollectibleBattlegroundsFinisher finisher) : base(parent)
        {
            m_finisher = finisher;
            m_new = finisher.IsNewCollectible;
        }

        internal override void Activate()
        {
            var curPage = CollectionGameExtensions.CurrentBattlegroundsPage();
            var pageDataModel = (BattlegroundsFinisherCollectionPageDataModel)Reflect.Call(curPage, "GetOrCreateFinisherCollectionPageDataModel");
            BattlegroundsFinisherDataModel finisherDataModel = null;
            foreach (var dataModel in pageDataModel.FinisherList)
            {
                if (dataModel.FinisherDbiId == m_finisher.DbfRecord.ID)
                {
                    finisherDataModel = dataModel;
                }
            }

            if (finisherDataModel == null)
            {
                ModLog.Error("collection: this finisher isn't on the page's list, so its details may not behave as they should");
                finisherDataModel = m_finisher.CreateFinisherDataModel();
            }

            curPage.OnFinisherClicked(finisherDataModel);
        }

        internal override List<string> GetLines()
        {
            var lines = new List<string>();
            lines.Add(MarkedName(m_new));
            if (CollectionManager.Get().IsFavoriteBattlegroundsFinisher(m_finisher.FinisherId))
            {
                lines.Add(GameStrings.Get("GLUE_BACON_COLLECTION_FAVORITE_FINISHER"));
            }

            CardWords.AddOwnedLine(lines, m_finisher.OwnedCount);
            CardWords.AddLineIfExists(GameStrings.GetRarityText((TAG_RARITY)m_finisher.DbfRecord.Rarity), lines);

            return lines;
        }

        internal override string GetName()
        {
            return m_finisher.DbfRecord.CollectionName;
        }

        // Nothing to hover: it opens through the page itself
        internal override void Hover()
        {
        }
    }
}
