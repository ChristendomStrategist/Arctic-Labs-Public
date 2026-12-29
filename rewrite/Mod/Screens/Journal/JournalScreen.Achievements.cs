using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The journal's achievements: the recent ones, and every category's, a part at a time. Enter claims the one being
    // read, Tab goes between all of them and those still to do. When some are complete, all of them can be claimed from
    // the list of categories.
    internal partial class JournalScreen
    {
        private const int RecentAchievements = 5;

        private UiMenu m_achievementCategories;
        private AchievementCategoryListDataModel m_categoriesOf; // the game makes a new list when it connects again
        private bool m_canClaimAchievements;
        private AchievementDataModel m_claimedAchievement;

        private void ReadAchievementCategories()
        {
            var categories = AchievementManager.Get().Categories;
            bool canClaim = UnclaimedAchievements().Any();
            bool readBefore = m_achievementCategories != null && m_categoriesOf == categories;
            if (readBefore && canClaim == m_canClaimAchievements)
            {
                Read(m_achievementCategories, withName: false);
                return;
            }
            // (the place in it stays the same when the first option comes or goes)
            int place = readBefore ? Math.Max(0, m_achievementCategories.GetIndex() + (canClaim ? 1 : -1)) : 0;
            m_categoriesOf = categories;
            m_canClaimAchievements = canClaim;
            m_achievementCategories = new UiMenu(this, Words.Get(WordKey.ACHIEVEMENT_CATEGORY_TITLE), ReadJournal);
            if (canClaim)
            {
                m_achievementCategories.AddOption(() => Text.Get("ACCESSIBILITY_REWRITE_ACHIEVEMENTS_CLAIM_ALL", "Claim {0} |4(achievement,achievements)", UnclaimedAchievements().Count()), ClaimAchievements);
            }
            m_achievementCategories.AddOption(Words.Get(WordKey.ACHIEVEMENT_CATEGORY_RECENT), ReadRecentAchievements);
            foreach (var category in categories.Categories)
            {
                m_achievementCategories.AddOption(() => Described(category.Name, category.Stats), () => ReadAchievementCategory(category));
            }
            m_achievementCategories.SetIndex(place);
            Read(m_achievementCategories, withName: !readBefore);
        }

        private static string Described(string name, AchievementStatsDataModel stats)
        {
            return Words.Format(WordKey.ACHIEVEMENT_CATEGORY_ITEM, name, stats.Points, stats.AvailablePoints, stats.CompletionPercentage, stats.CompletedAchievements, stats.TotalAchievements);
        }

        private void ReadAchievementCategory(AchievementCategoryDataModel category)
        {
            if (category?.Subcategories?.Subcategories == null || category.Subcategories.Subcategories.Count == 0)
            {
                Ui.Output(this, UiOutput.NoItems());
                return;
            }
            // The game selects the category before loading all of its reward previews. A missing
            // Mercenaries record can break that last step while the achievement text is available.
            try
            {
                AchievementManager.Get().SelectCategory(category);
            }
            catch (NullReferenceException) when (category.SelectedSubcategory != null)
            {
                ModLog.Info("Some achievement previews were unavailable after selecting a category.");
            }
            var menu = new UiMenu(this, category.Name, ReadAchievementCategories);
            foreach (var part in category.Subcategories.Subcategories)
            {
                menu.AddOption(() => Described(part.Name, part.Stats), () =>
                {
                    try
                    {
                        AchievementManager.Get().SelectSubcategory(part);
                    }
                    catch (NullReferenceException) when (category.SelectedSubcategory == part)
                    {
                        ModLog.Info("Some achievement previews were unavailable after selecting a subcategory.");
                    }
                    // The ones to claim come first in each of its sections
                    ReadAchievements(part.Sections.Sections.SelectMany(section => section.Achievements.Achievements.OrderBy(CanBeClaimed)).ToList(), () => ReadAchievementCategory(category));
                });
            }
            Read(menu);
        }

        private void ReadRecentAchievements()
        {
            var recent = AchievementManager.Get().GetRecentlyCompletedAchievements().GetCurrentSortedAchievements().SortByStatusThenClaimedDate();
            ReadAchievements(recent.Take(RecentAchievements).ToList(), ReadAchievementCategories);
        }

        private void ReadAchievements(List<AchievementDataModel> achievements, Action back, bool onlyToDo = false)
        {
            var shown = achievements;
            if (onlyToDo)
            {
                shown = achievements.FindAll(achievement => string.IsNullOrEmpty(achievement.CompletionDate));
                Ui.Output(this, Words.Format(WordKey.ACHIEVEMENT_SHOWING_INCOMPLETE, shown.Count, achievements.Count));
            }
            var list = new UiList<AchievementItem>(this, shown.Select(achievement => new AchievementItem(this, achievement)).ToList());
            list.SetGoBackAction(back);
            list.TabAction = () => ReadAchievements(achievements, back, !onlyToDo);
            ReadAchievements(list);
        }

        private void ReadAchievements(UiList<AchievementItem> list)
        {
            int page = Math.Max(1, list.Count / 10);
            Read(() =>
            {
                SayClaimedAchievement();
                if (KeyBinding.READ_NEXT_PAGE.IsPressed())
                {
                    list.ReadNextItem(page);
                }
                else if (KeyBinding.READ_PREV_PAGE.IsPressed())
                {
                    list.ReadNextItem(-page);
                }
                else if (KeyBinding.CONFIRM.IsPressed() && list.GetItemBeingRead() is AchievementItem item)
                {
                    Claim(item.Achievement, () => ReadAchievements(list));
                }
                else
                {
                    list.HandlePopupInput();
                }
            }, () => Sayings.MENU_ACHIEVEMENT_HELP);
            list.StartReading();
        }

        private static int CanBeClaimed(AchievementDataModel achievement) => achievement.Status == AchievementManager.AchievementStatus.COMPLETED && !achievement.IsLocked ? 0 : 1;

        // Complete, with nothing to choose first
        private static IEnumerable<AchievementDataModel> UnclaimedAchievements()
        {
            return AchievementManager.Get().Categories.Categories
                .SelectMany(category => category.Subcategories.Subcategories)
                .SelectMany(part => part.Sections.Sections)
                .SelectMany(section => section.Achievements.Achievements)
                .Where(achievement => achievement.Status == AchievementManager.AchievementStatus.COMPLETED && !achievement.IsLocked
                    && GameDbf.Achievement.GetRecord(achievement.ID)?.RewardListRecord?.ChooseOne != true);
        }

        private void ClaimAchievements()
        {
            if (IsOffline())
            {
                return;
            }
            var manager = AchievementManager.Get();
            var achievements = UnclaimedAchievements().ToList();
            var claims = achievements.ConvertAll(achievement => new RewardCollector.Claim
            {
                Ask = () => manager.ClaimAchievementReward(achievement.ID),
                IsClaimed = () => ProgressUtils.IsAchievementClaimed(achievement.Status),
            });
            Collect(Text.Get("ACCESSIBILITY_REWRITE_ACHIEVEMENTS_CLAIMING", "Claiming {0} |4(achievement,achievements)", achievements.Count),
                new RewardCollector(manager.GetRewardPresenter(), claims), scrolls => AchievementRewards(scrolls, achievements), ReadAchievementCategories);
        }

        // What they gave: rewards first, then the experience and the points in all, each with the achievements it's from
        private List<UiItem> AchievementRewards(List<RewardScrollDataModel> scrolls, List<AchievementDataModel> achievements)
        {
            var claimed = achievements.FindAll(achievement => ProgressUtils.IsAchievementClaimed(achievement.Status));
            claimed.ForEach(AchievementManager.Get().LoadReward); // (the game does this for the part it's showing)
            var items = Items(scrolls);
            AddTotal(items, claimed, achievement => achievement.RewardTrackXpBonusAdjusted, ProgressUtils.FormatRewardTrackXP);
            AddTotal(items, claimed, achievement => achievement.Points, ProgressUtils.FormatAchievementPoints);
            return items;
        }

        private void AddTotal(List<UiItem> items, List<AchievementDataModel> claimed, Func<AchievementDataModel, int> amount, Func<int, string> describe)
        {
            string total = describe(claimed.Sum(amount));
            if (total != null)
            {
                items.Add(new UiTextLines(this, new[] { total }.Concat(claimed.Where(achievement => amount(achievement) > 0).Select(achievement => achievement.Name)).ToList()));
            }
        }

        // Most give only points or experience, which the game shows no reward for: said once the server has answered
        private void SayClaimedAchievement()
        {
            if (m_claimedAchievement != null && ProgressUtils.IsAchievementClaimed(m_claimedAchievement.Status))
            {
                var gave = new[] { ProgressUtils.FormatRewardTrackXP(m_claimedAchievement.RewardTrackXpBonusAdjusted), ProgressUtils.FormatAchievementPoints(m_claimedAchievement.Points) };
                string claimed = GameStrings.Get("GLUE_PROGRESSION_REWARD_TRACK_POPUP_SKIN_CHOICE_CLAIMED");
                string all = SpokenText.HumanizeList(gave.Where(text => text != null).ToList());
                Ui.Output(this, string.IsNullOrEmpty(all) ? claimed : SpokenText.CombineWordsWithColon(claimed, all));
                m_claimedAchievement = null;
            }
        }

        // As the game does it: a choice of rewards is made first. The reward shows itself when the game has it.
        private void Claim(AchievementDataModel achievement, Action readAgain)
        {
            if (achievement.Status != AchievementManager.AchievementStatus.COMPLETED || IsOffline())
            {
                return;
            }
            var rewards = GameDbf.Achievement.GetRecord(achievement.ID)?.RewardListRecord;
            if (rewards == null || !rewards.ChooseOne)
            {
                if (AchievementManager.Get().ClaimAchievementReward(achievement.ID) && !(rewards?.RewardItems?.Count > 0))
                {
                    m_claimedAchievement = achievement;
                }
                return;
            }
            ReadChoices(rewards, chosen =>
            {
                AchievementManager.Get().ClaimAchievementReward(achievement.ID, chosen.AssetId);
                readAgain();
            }, readAgain);
        }
    }

    internal class AchievementItem : UiItem
    {
        internal AchievementDataModel Achievement { get; }

        internal AchievementItem(IUiComponent parent, AchievementDataModel achievement) : base(parent)
        {
            Achievement = achievement;
        }

        internal override List<string> GetLines()
        {
            var lines = new List<string> { Achievement.Name };
            if (!ProgressUtils.IsAchievementClaimed(Achievement.Status) && !string.IsNullOrEmpty(Achievement.CompletionDate))
            {
                lines.Add(Words.Get(WordKey.ACHIEVEMENT_CLAIMABLE));
            }
            if (Achievement.MaxTier > 1)
            {
                lines.Add(Words.Format(WordKey.ACHIEVEMENT_VIEW_TIER, Achievement.Tier, Achievement.MaxTier));
            }
            lines.Add(Achievement.Description);
            if (Achievement.Quota > 1)
            {
                lines.Add(Words.Format(WordKey.ACHIEVEMENT_VIEW_PROGRESS, Achievement.Progress, Achievement.Quota));
            }
            if (!string.IsNullOrEmpty(Achievement.RewardSummary))
            {
                lines.Add(Achievement.RewardSummary);
            }
            if (!string.IsNullOrEmpty(Achievement.CompletionDate))
            {
                lines.Add(Achievement.CompletionDate);
            }
            return lines;
        }
    }
}
