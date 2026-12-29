using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Mercenaries PvP (the village's arena, LettucePlayDisplay): your rating, the season's reward tiers, and a team to
    // queue with. Enter on a team selects it, Enter again finds a game; the "finding opponent" popup can cancel.
    internal class MercenariesFightingPitScreen : MercenariesPartyScreen<LettucePlayDisplay>
    {
        private static readonly MercenariesFightingPitScreen s_instance = new MercenariesFightingPitScreen();

        internal static MercenariesFightingPitScreen Get() => s_instance;

        internal static bool IsReady(LettucePlayDisplay display) => display.IsFinishedLoading(out _);

        private static NetCache.NetCacheMercenariesPlayerInfo Info => NetCache.Get()?.GetNetObject<NetCache.NetCacheMercenariesPlayerInfo>();

        protected override string ConfirmText => Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONFIRM_FIND_GAME", "Press Enter again to find a game");

        protected override void BuildMenu()
        {
            // Left and right: your rating and the season's rewards first (Enter reads them all), then your parties, each
            // with its mercenaries on the line after its name; Backspace goes back
            m_menu = MercenariesMenu.Choice(this, GameStrings.Get("GLUE_LETTUCE_PVP_HEADER"), GoBack);
            var info = Info;
            if (info != null)
            {
                var lines = new List<string>
                {
                    Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PIT_RATING", "Rating {0}", info.PvpRating),
                    info.PvpRewardChestWinsRequired > 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PIT_CHEST", "Chest, {0} of {1} wins", info.PvpRewardChestWinsProgress, info.PvpRewardChestWinsRequired) : null,
                    Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PVP_SEASON_REWARDS", "Season rewards"),
                };
                m_menu.AddOption(lines, ReadRewards);
            }
            AddParties(CollectionManager.Get().GetTeams(), m_display.Field<LettuceTeam>("m_selectedTeam"));
            AddEditParties();
        }

        // The season's reward tiers by rating (the screen's rating popup)
        private static List<string> RewardLines(NetCache.NetCacheMercenariesPlayerInfo info)
        {
            var lines = new List<string>();
            var records = LettucePlayDisplay.SortedRewardRecords;
            if (info == null || records == null)
            {
                return lines;
            }
            foreach (var record in records)
            {
                bool earned = info.PvpSeasonHighestRating >= record.MinPublicRatingUnlock;
                lines.Add(earned ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PVP_REWARD_EARNED", "Rating {0}: earned", record.MinPublicRatingUnlock) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PVP_REWARD_NOT_YET", "Rating {0}: not yet", record.MinPublicRatingUnlock));
            }
            return lines;
        }

        private void ReadRewards()
        {
            var lines = RewardLines(Info);
            Ui.Output(this, lines.Count == 0 ? CommonWords.MENU_NO_ITEMS : string.Join(". ", lines));
        }
    }
}
