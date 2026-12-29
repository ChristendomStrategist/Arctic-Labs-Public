using System.Text;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    class RankWords
    {
        // The friends list shows one medal. Its mode travels with the rating and can differ
        // from the player's current activity or the mode selected in our lobby.
        internal static string GetBattlegroundsRating(BnetGameAccount account)
        {
            var ranks = RankMgr.Get();
            if (account == null || ranks == null ||
                !ranks.GetBattlegroundsMedalFromRankPresenceField(account, out var rating, out var mode) || rating < 0)
            {
                return null;
            }
            switch (mode)
            {
                case PegasusShared.GameType.GT_BATTLEGROUNDS:
                    return Text.Get("ACCESSIBILITY_REWRITE_FRIENDS_SOLOS_RATING", "{0} Solos rating {1}", CommonWords.HUB_BATTLEGROUNDS_OPTION, rating);
                case PegasusShared.GameType.GT_BATTLEGROUNDS_DUO:
                    return Text.Get("ACCESSIBILITY_REWRITE_FRIENDS_DUOS_RATING", "{0} Duos rating {1}", CommonWords.HUB_BATTLEGROUNDS_OPTION, rating);
                default:
                    return null;
            }
        }

        public static string GetBestRank(MedalInfoTranslator medalInfo)
        {
            if (medalInfo == null)
            {
                return null;
            }
            if (medalInfo.IsDisplayable())
            {
                var sb = new StringBuilder();
                var bestFormat = medalInfo.GetBestCurrentRankFormatType();

                if (bestFormat != PegasusShared.FormatType.FT_STANDARD)
                {
                    sb.Append($"{GameStrings.GetFormatName(bestFormat)} ");
                }

                var bestMedal = medalInfo.GetCurrentMedal(bestFormat);
                sb.Append(GetRankText(bestMedal));

                return sb.ToString();
            }

            return "";
        }

        public static string GetRankText(TranslatedMedalInfo medalInfo)
        {
            var sb = new StringBuilder();

            sb.Append(medalInfo.GetRankName());

            if (medalInfo.IsLegendRank())
            {
                sb.Append($" {medalInfo.legendIndex}");
            }

            return sb.ToString();
        }

        public static string GetRankStarsText(TranslatedMedalInfo medalInfo)
        {
            if (!medalInfo.IsLegendRank())
            {
                var earnedStars = medalInfo.earnedStars;
                var maxStars = medalInfo.RankConfig.Stars;

                return Words.Format(WordKey.SCREEN_HEARTHSTONE_RANKED_READ_RANK_CURRENT_STARS, earnedStars, maxStars);
            }

            return null;
        }

        public static string GetStarBonusText(TranslatedMedalInfo medalInfo)
        {
            if (!medalInfo.IsLegendRank() && medalInfo.starsPerWin > 1)
            {
                return Words.Format(WordKey.SCREEN_HEARTHSTONE_RANKED_READ_RANK_CURRENT_STAR_BONUS, medalInfo.starsPerWin);
            }

            return null;
        }

        public static bool PlayerHasStandardDecks()
        {
            return CollectionManager.Get().GetNumberOfStandardDecks() > 0 || PlayerHasLoanerDecks();
        }

        public static bool PlayerHasCasualDecks()
        {
            // This is highly inefficient but maintainability and less conflicts are more important here
            var numStandardDecks = CollectionManager.Get().GetNumberOfStandardDecks();
            var numWildDecks = CollectionManager.Get().GetNumberOfWildDecks();

            var numEligibleDecks = numStandardDecks + numWildDecks;

            return numEligibleDecks > 0 || PlayerHasLoanerDecks();
        }

        public static bool PlayerHasLoanerDecks()
        {
            var freeDeckMgr = FreeDeckMgr.Get();
            return freeDeckMgr.Status == FreeDeckMgr.FreeDeckStatus.TRIAL_PERIOD && freeDeckMgr.GetLoanerDecksCount() > 0;
        }

        public static bool PlayerCanPlayWild()
        {
            if (!CollectionManager.Get().ShouldAccountSeeStandardWild())
            {
                return false;
            }

            // This is highly inefficient but maintainability and less conflicts are more important here
            var numStandardDecks = CollectionManager.Get().GetNumberOfStandardDecks();
            var numWildDecks = CollectionManager.Get().GetNumberOfWildDecks();

            var numEligibleDecks = numStandardDecks + numWildDecks;

            return numEligibleDecks > 0;
        }
    }
}
