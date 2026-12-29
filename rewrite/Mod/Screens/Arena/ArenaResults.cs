using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using HearthstoneAccess.Core;
using PegasusShared;

namespace HearthstoneAccess
{
    internal partial class ArenaScreen
    {
        private UiList<UiTextLines> m_results;
        private static readonly string[] Tiers =
        {
            "NOVICE", "APPRENTICE", "JOURNEYMAN", "BRONZE", "SILVER", "GOLD", "PLATINUM", "CHAMPION",
            "RUBY", "DIAMOND", "MOLTEN", "TORMENT", "LIGHTFORGED", "FROSTBORN", "DRACONIC"
        };

        // The last three medals share the same win count. Losses distinguish them.
        private static string PrizeTier(int wins, int losses)
        {
            int index = wins == 12 && losses >= 0 && losses <= 2 ? 12 + losses : wins < 12 ? wins : -1;
            return index < 0 ? null : GameStrings.Get("GLUE_ARENA_RANK_" + Tiers[index]);
        }

        private static string Finish(DraftManager draft)
        {
            var result = Words.Get(WordKey.ARENA_MENU_RUN_COMPLETE);
            var tier = PrizeTier(draft.GetWins(), draft.GetLosses());
            if (!string.IsNullOrEmpty(tier))
                result = SpokenText.CombineSentences(result, GameStrings.Format("GLUE_ARENA_REWARDCLAIM_TIER", tier));
            if (draft.IsCurrentRewardCrowdsFavor)
                result = SpokenText.CombineSentences(result, GameStrings.Get("GLUE_ARENA_CROWDS_FAVOR_BANNER"));
            return result;
        }

        private void AddSeason(DraftManager draft)
        {
            string key = draft.CurrentSeasonIsDualClass ? "GLUE_ARENA_NORUN_DUAL_CLASS_" : "GLUE_ARENA_NORUN_";
            var mode = m_page.Field<ArenaLandingPageModeDataModel>(m_underground ? "m_arenaUndergroundLandingPageDataModel" : "m_arenaNormalLandingPageDataModel");
            int wins = mode?.modeMaxWins > 0 ? mode.modeMaxWins : draft.GetMaxWins();
            int losses = mode?.modeMaxLosses > 0 ? mode.modeMaxLosses : draft.GetMaxLosses();
            if (wins > 0 && losses > 0)
                AddLine(() => SpokenText.CombineSentences(GameStrings.Get(key + (m_underground ? "HEADER_UG" : "HEADER")), GameStrings.Format(key + "BODY", wins, losses)));
        }

        private string Contents(ArenaRewardsRowDataModel row)
        {
            var parts = new List<string>();
            if (row?.rewards == null) return null;
            foreach (var slot in row.rewards)
            {
                if (slot?.rewards == null) continue;
                foreach (var item in slot.rewards)
                    if (item != null) parts.Add(RewardModelItem.Named(this, item).GetLine(0).TrimEnd('.'));
            }
            return string.Join(", ", parts);
        }

        // Use the game's current season table. The first and last rows can be
        // different in the two Arenas, even for two runs with the same record.
        private void AddResults(DraftManager draft)
        {
            var model = m_page.Field<ArenaRewardsDataModel>("m_arenaRewardsDataModel");
            var table = m_underground ? model?.UndergroundRewards : model?.NormalRewards;
            var rows = table?.rows?.Where(row => row != null).ToList();
            if (rows == null || rows.Count == 0) return;
            bool fresh = m_state == ArenaSessionState.NO_RUN || m_state == ArenaSessionState.INVALID;
            int start = fresh ? rows.Count - 1 : rows.FindIndex(row => row.wins == draft.GetWins() && row.losses == draft.GetLosses());
            if (start < 0) start = rows.FindIndex(row => row.wins == draft.GetWins());
            string title = fresh ? GameStrings.Get("GLUE_ARENA_MAXTIER_REWARDS_BANNER")
                : Text.Get("ACCESSIBILITY_REWRITE_ARENA_RESULT", "Arena rewards");
            string preview = start < 0 ? null : Contents(rows[start]);
            if (!string.IsNullOrEmpty(preview)) title = SpokenText.CombineWordsWithColon(title, preview);
            m_menu.AddOption(title, () =>
            {
                var pages = new List<UiTextLines>();
                foreach (var row in rows)
                {
                    string record = Words.Format(WordKey.ARENA_WINS_LOSSES, row.wins, row.losses);
                    var tier = PrizeTier(row.wins, row.losses);
                    if (!string.IsNullOrEmpty(tier)) record = SpokenText.CombineWordsWithColon(tier, record);
                    var lines = new List<string> { SpokenText.CombineSentences(record, Contents(row)) };
                    if (row.crowdsFavorChance > 0)
                    {
                        var favor = GameStrings.Get("GLUE_ARENA_CROWDS_FAVOR_BANNER");
                        lines.Add(Text.Get("ACCESSIBILITY_REWRITE_ARENA_FAVOR_ODDS", "{0}, {1} percent chance", favor, Math.Round(row.crowdsFavorChance, 2)));
                        var bonus = m_underground ? model.UndergroundCrowdsFavorRewards : model.NormalCrowdsFavorRewards;
                        var reward = bonus?.rows?.FirstOrDefault(x => x != null && x.wins == row.wins && x.losses == row.losses)
                            ?? bonus?.rows?.FirstOrDefault(x => x != null && x.wins == row.wins);
                        var extra = Contents(reward ?? model.CrowdsFavorRewards);
                        if (!string.IsNullOrEmpty(extra)) lines.Add(extra);
                        lines.Add(GameStrings.Get("GLUE_ARENA_CROWDS_FAVOR_EXPLAINER"));
                    }
                    pages.Add(new UiTextLines(this, lines));
                }
                m_results = new UiList<UiTextLines>(this, pages);
                m_results.SetGoBackAction(() => { m_results = null; m_menu.ReadCurrentOption(); });
                m_results.StartReadingFromIndex(Math.Max(start, 0));
            });
        }
    }
}
