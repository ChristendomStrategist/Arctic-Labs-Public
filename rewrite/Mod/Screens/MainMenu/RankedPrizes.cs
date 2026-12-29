using System.Collections.Generic;
using System.Linq;
using Assets;
using HearthstoneAccess.Core;
using PegasusShared;

namespace HearthstoneAccess
{
    internal partial class DeckPickerScreen
    {
        private UiList<UiTextLines> m_prizes;
        // These are the ten labels of the chest display, in increasing star order.
        private static readonly string[] ChestLabels = {
            "BRONZE1", "SILVER1", "SILVER2", "GOLD1", "GOLD2",
            "PLATINUM1", "PLATINUM2", "DIAMOND1", "DIAMOND2", "LEGEND1"
        };

        private void ReadChests()
        {
            var info = TournamentDisplay.Get()?.GetCurrentMedalInfo();
            var medals = info == null ? RankMgr.Get()?.GetLocalPlayerMedalInfo() : new MedalInfoTranslator(info);
            var medal = medals?.GetCurrentMedal(medals.GetBestCurrentRankFormatType(mustBeThisSeason: true));
            if (medal?.LeagueConfig?.Ranks == null)
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            var pages = new List<UiTextLines>();
            int start = 0;
            if (medal.IsNewPlayer())
            {
                const string prefix = "GLUE_RANKED_REWARD_APPRENTICE_";
                var milestone = GameDbf.Achieve.GetRecords().Where(a => a.LeagueType == Achieve.LeagueType.NEW_PLAYER && a.StarLevel > medal.starLevel)
                    .OrderBy(a => a.StarLevel).FirstOrDefault();
                if (milestone != null)
                {
                    var next = MedalInfoTranslator.CreateTranslatedMedalInfo(medal.format, medal.leagueId, milestone.StarLevel, -1);
                    pages.Add(new UiTextLines(this, GameStrings.Format(prefix + "RANKS_TITLE", next.GetMedalText()),
                        GameStrings.Get(prefix + "RANKS_HEADER"), GameStrings.Get(prefix + "RANKS_SUBTITLE")));
                }
                pages.Add(new UiTextLines(this, GameStrings.Get(prefix + "COMPLETE_TITLE"),
                    GameStrings.Get(prefix + "COMPLETE_HEADER"), GameStrings.Get(prefix + "COMPLETE_SUBTITLE")));
            }
            else
            {
                const string prefix = "GLUE_RANKED_REWARD_LIST_";
                var levels = medal.LeagueConfig.Ranks.Where(level => level.RewardBagId != 0).OrderBy(level => level.StarLevel).ToList();
                // Do not assign last season's descriptions to a changed league.
                if (levels.Count == ChestLabels.Length)
                {
                    int current = medal.seasonGames > 0 ? levels.FindLastIndex(level => level.StarLevel <= medal.starLevel) : -1;
                    start = System.Math.Max(0, current);
                    for (int i = 0; i < levels.Count; ++i)
                    {
                        string name = GameStrings.Get(prefix + "FLOOR_NAME_" + ChestLabels[i]);
                        if (i == current) name = Text.Get("ACCESSIBILITY_REWRITE_RANK_CURRENT_CHEST", "{0}, your chest", name);
                        pages.Add(new UiTextLines(this, SpokenText.CombineWordsWithColon(name, GameStrings.Get(prefix + "FLOOR_DESCRIPTION_" + ChestLabels[i]))));
                    }
                }
                pages.Add(new UiTextLines(this, SpokenText.CombineWordsWithColon(GameStrings.Get(prefix + "FLOOR_DESCRIPTION_SEASON_CARDBACK"),
                    medals.HasEarnedSeasonCardBack() ? GameStrings.Get(prefix + "FLOOR_OBJECTIVE_SEASON_CARDBACK_EARNED") :
                    GameStrings.Format(prefix + "CARDBACK_PROGRESS", medals.GetSeasonCardBackWinsRemaining()))));
            }
            m_prizes = new UiList<UiTextLines>(this, pages);
            m_prizes.SetGoBackAction(() => { m_prizes = null; Read(m_menu, State.RANKED_MENU); });
            m_state = State.RANKED_PRIZES;
            m_prizes.StartReadingFromIndex(start);
        }
    }
}
