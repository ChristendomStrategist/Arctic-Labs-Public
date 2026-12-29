using System.Collections.Generic;
using Hearthstone.DataModels;

namespace HearthstoneAccess
{
    // RankChangeTwoScoop_NEW, the ranked stars screen after a game: the stars earned (with the bonuses) or lost, then
    // the rank. EndScreenHooks.cs drives it.
    internal class RankChange
    {
        private static readonly RankChange s_instance = new RankChange();

        private const int WinStreakBonus = 2;

        private RankChangeTwoScoop_NEW m_target;
        private List<string> m_lines = new List<string>();

        internal static RankChange For(RankChangeTwoScoop_NEW target)
        {
            if (target != s_instance.m_target)
            {
                s_instance.m_target = target;
                s_instance.m_lines = new List<string>();
            }
            return s_instance;
        }

        private TranslatedMedalInfo Now => m_target.Field<TranslatedMedalInfo>("m_currMedalInfo");
        private TranslatedMedalInfo Before => m_target.Field<TranslatedMedalInfo>("m_prevMedalInfo");
        private RankedPlayDataModel StarsNow => m_target.Field<RankedPlayDataModel>("m_currMedalDataModel");
        private RankedPlayDataModel StarsBefore => m_target.Field<RankedPlayDataModel>("m_prevMedalDataModel");

        internal bool StarsUnchanged => StarsNow.Stars == StarsBefore.Stars;

        private void Output(string text)
        {
            Ui.Output(EndScreen.Get(), text);
            m_lines.Add(text);
        }

        internal void ReadCurrentRank()
        {
            var rank = RankWords.GetRankText(Now);
            Output(Words.Format(RankWords.GetRankText(Before) == rank ? WordKey.UI_RANK_CHANGE_UI_CURRENT_RANK : WordKey.UI_RANK_CHANGE_UI_NEW_RANK, rank));
            if (!Now.IsLegendRank())
            {
                Output(Words.Format(WordKey.UI_RANK_CHANGE_UI_CURRENT_STARS, Now.earnedStars, Now.RankConfig.Stars));
            }
            // Enter mustn't cut the rank and the stars off: they follow "You've earned 1 star"
            Ui.KeepSpeechThroughNextKey();
            // Up and Down go through it all again
            EndScreen.Get().SetupLines(m_lines);
        }

        // PlayStarChange, with what the rank doesn't let you lose
        internal void ReadStarChange(bool canLoseStars, bool canLoseLevel)
        {
            if (StarsNow.IsLegend)
            {
                return;
            }
            if (StarsNow.StarLevel != StarsBefore.StarLevel || !StarsUnchanged)
            {
                ReadStars();
            }
            else if (!StarsNow.IsNewPlayer && !canLoseStars)
            {
                Output(GameStrings.Get("GLOBAL_RANK_SCRUB_RANK_DESC"));
            }
            else if (!StarsNow.IsNewPlayer && !canLoseLevel)
            {
                Output(GameStrings.Get("GLOBAL_RANK_CANT_LOSE_LEVEL"));
            }
        }

        internal void ReadStars()
        {
            if (Now.IsLegendRank())
            {
                if (!Before.IsLegendRank())
                {
                    ReadEarned(); // legend was just reached
                }
                return;
            }
            int change = StarsNow.StarLevel - StarsBefore.StarLevel;
            if (change == 0)
            {
                change = StarsNow.Stars - StarsBefore.Stars;
            }
            if (change > 0)
            {
                ReadEarned();
            }
            else if (change < 0)
            {
                Output(Words.Format(WordKey.UI_RANK_CHANGE_UI_LOST_STARS, 1));
            }
        }

        private void ReadEarned()
        {
            int stars = Before.starsPerWin;
            if (StarsBefore.StarMultiplier > 1)
            {
                Output(Words.Format(WordKey.UI_RANK_CHANGE_UI_STAR_BONUS_MULT, StarsBefore.StarMultiplier));
            }
            if (m_target.Field<bool>("m_isOnWinStreak"))
            {
                Output(Words.Format(WordKey.UI_RANK_CHANGE_UI_WIN_STREAK_MULT, WinStreakBonus));
                stars *= WinStreakBonus;
            }
            Output(Words.Format(WordKey.UI_RANK_CHANGE_UI_EARNED_STARS, stars));
        }
    }
}
