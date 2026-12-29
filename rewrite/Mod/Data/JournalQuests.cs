using System;
using System.Collections.Generic;
using System.Linq;
using Assets;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;

namespace HearthstoneAccess
{
    // Not the older quests' classes of the same names
    using QuestLog = Hearthstone.Progression.QuestLog;
    using QuestTile = Hearthstone.Progression.QuestTile;

    // The quests on the journal's pages: the lists the game drew them from, so what's read is what's shown. If a page
    // isn't known (an update removed its hook), the quest manager makes the same list.
    internal static class JournalQuests
    {
        internal static List<QuestDataModel> Daily() => On(Live.Newest<QuestLog>().Field<Widget>("m_dailyQuestsListWidget"))
            ?? Made(QuestPool.QuestPoolType.NONE, QuestPool.RewardTrackType.GLOBAL).Concat(Made(QuestPool.QuestPoolType.DAILY, QuestPool.RewardTrackType.GLOBAL)).ToList();

        internal static List<QuestDataModel> Weekly() => On(Live.Newest<QuestLog>().Field<Widget>("m_weeklyQuestsListWidget"))
            ?? Made(QuestPool.QuestPoolType.WEEKLY, QuestPool.RewardTrackType.GLOBAL);

        // Every Battlegrounds quest is a weekly one. (The list also has when the next ones come, which have no quest
        // yet.)
        internal static List<QuestDataModel> Battlegrounds() => (On(Live.Newest<QuestLogBattlegrounds>().Field<Widget>("m_widget"))
            ?? Made(QuestPool.QuestPoolType.WEEKLY, QuestPool.RewardTrackType.BATTLEGROUNDS)).FindAll(quest => quest.QuestId > 0);

        // Battlegrounds quests that are kept until there's room for them: how many, which only their page says ("Banked
        // Missions: 2"). Null when there are none.
        internal static string Banked()
        {
            var pools = GameDbf.QuestPool.GetRecords(pool => pool.RewardTrackType == QuestPool.RewardTrackType.BATTLEGROUNDS && pool.QuestPoolType == QuestPool.QuestPoolType.WEEKLY);
            int banked = pools.Sum(pool => QuestManager.Get()?.GetBankedQuestCountForPool(pool.ID) ?? 0);
            return banked > 0 ? GameStrings.Format("GLUE_PROGRESSION_QUESTS_BANKED", banked) : null;
        }

        // The special event's page has quests until its rewards track is finished
        internal static List<QuestDataModel> Event()
        {
            var track = RewardTrackManager.Get()?.GetCurrentEventRewardTrack()?.TrackDataModel;
            if (track == null || track.Level <= 0 || track.Level >= track.LevelHardCap)
            {
                return new List<QuestDataModel>();
            }
            var page = Live.Newest<EventTabDisplay>().Field<QuestListDataModel>("m_questList");
            return page != null ? page.Quests.ToList() : Made(QuestPool.QuestPoolType.EVENT, (QuestPool.RewardTrackType)track.RewardTrackType);
        }

        private static List<QuestDataModel> On(Widget page) => page != null ? page.GetDataModel<QuestListDataModel>()?.Quests.ToList() : null;

        private static List<QuestDataModel> Made(QuestPool.QuestPoolType pool, QuestPool.RewardTrackType track)
        {
            return QuestManager.Get()?.CreateActiveQuestsDataModel(pool, track, appendTimeUntilNextQuest: true)?.Quests.ToList() ?? new List<QuestDataModel>();
        }

        // ---- A quest's tile on the page, which rerolls and abandons it, and goes to where it's played

        internal static QuestTile TileOf(QuestDataModel quest)
        {
            var tiles = Live.All<QuestTile>();
            return tiles.Find(tile => ReferenceEquals(On(tile), quest))
                ?? tiles.Find(tile => On(tile) is QuestDataModel shown && shown.QuestId == quest.QuestId && shown.DisplayMode == QuestManager.QuestDisplayMode.Default);
        }

        internal static QuestDataModel On(QuestTile tile) => tile.Field<Widget>("m_widget")?.GetDataModel<QuestDataModel>();

        // Battlegrounds tiles have no button for it
        internal static bool CanAbandon(QuestDataModel quest)
        {
            return quest.Abandonable && quest.DisplayMode == QuestManager.QuestDisplayMode.Default && quest.RewardTrackType != Global.RewardTrackType.BATTLEGROUNDS && TileOf(quest) != null;
        }

        // The quest's own count is from when it was given, and can still have a reroll left after they're all used: the
        // quest manager has the count now, which it goes by itself (QuestManager.RerollQuest)
        internal static int RerollsLeft(QuestDataModel quest)
        {
            if (quest.IsChainQuest || quest.DisplayMode != QuestManager.QuestDisplayMode.Default || TileOf(quest) == null)
            {
                return 0;
            }
            var manager = QuestManager.Get();
            var record = GameDbf.Quest.GetRecord(quest.QuestId);
            return manager != null && record != null && Reflect.Call(manager, "GetQuestPoolRerollCount", record.QuestPool) is int left ? left : quest.RerollCount;
        }

        internal static void Reroll(QuestDataModel quest) => Press(quest, "CLICKED_REROLL");

        // The game asks first
        internal static void Abandon(QuestDataModel quest) => Press(quest, "CLICKED_ABANDON");

        // The name of the place its button goes to, or null for one without the button (as its tile's layout shows it)
        internal static string PlaceOf(QuestDataModel quest)
        {
            bool shown = quest.DisplayMode == QuestManager.QuestDisplayMode.Default && string.IsNullOrEmpty(quest.TimeUntilNextQuest) && TileOf(quest) != null;
            return shown ? QuestPlaces.NameOf(quest.DeepLink) : null;
        }

        internal static void GoToPlace(QuestDataModel quest) => Press(quest, "DEEP_LINK_BUTTON_PRESSED");

        private static void Press(QuestDataModel quest, string eventName) => GameUi.Send(TileOf(quest).Field<Widget>("m_widget"), eventName);

        // ---- What it gives

        // With the bonus the rewards track gives now (a Tavern Pass). The game puts the bonus in when it makes the
        // quest's data, which at login is before the track knows its bonus.
        internal static int Xp(QuestDataModel quest)
        {
            try
            {
                var record = GameDbf.Quest.GetRecord(quest.QuestId);
                var type = record != null && record.RewardTrackXp > 0 ? (Global.RewardTrackType)record.RewardTrackType : Global.RewardTrackType.NONE;
                if (type == Global.RewardTrackType.NONE)
                {
                    return quest.RewardTrackXp;
                }
                var track = RewardTrackManager.Get()?.GetRewardTrack(type);
                if (track == null || !track.IsValid)
                {
                    track = RewardTrackManager.Get()?.GetRewardTrackWithOverrideType(type);
                }
                return track == null ? quest.RewardTrackXp : Math.Max(quest.RewardTrackXp, track.ApplyXpBonusPercent(record.RewardTrackXp));
            }
            catch (Exception e)
            {
                ModLog.Detail("quest experience: " + e.Message);
                return quest.RewardTrackXp;
            }
        }
    }
}
