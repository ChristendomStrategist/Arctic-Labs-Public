using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone.Progression;
using HearthstoneAccess.Core;
using PegasusShared;
using JournalTab = Hearthstone.Progression.JournalTrayDisplay.JournalTab;

namespace HearthstoneAccess
{
    // The book's profile: how far you've come in each mode, and with each class. The page asks the server for what the
    // game doesn't know yet, so it's opened too, and each line is made when it's read.
    internal partial class JournalScreen
    {
        private void ReadProfile()
        {
            AskForTab(JournalTab.Profile);
            ReadProfileMenu(fromClasses: false);
        }

        private void ReadProfileMenu(bool fromClasses)
        {
            var menu = new UiMenu(this, GameStrings.Get("GLUE_PROGRESSION_PROFILE_TITLE"), ReadJournal);
            menu.AddOption(() => SpokenText.CombineWordsWithColon(GameStrings.Get("GLOBAL_PROGRESSION_PROFILE_PLAY_MODE"), Wins("GLOBAL_PROGRESSION_PROFILE_TOTAL_WINS", WinsIn(GameType.GT_RANKED))), null);
            foreach (FormatType format in Enum.GetValues(typeof(FormatType)))
            {
                if (format != FormatType.FT_UNKNOWN && RankMgr.Get().IsFormatAllowedInLeague(format))
                {
                    menu.AddOption(() => RankIn(format), null);
                }
            }
            menu.AddOption(() => ModeLine("GLUE_QUEST_LOG_ARENA", NetCache.Get().GetNetObject<NetCache.NetCacheProfileProgress>() is NetCache.NetCacheProfileProgress arena
                ? Text.Get("ACCESSIBILITY_REWRITE_PROFILE_ARENA", "best run {0}, {1} in total", Wins("GLOBAL_PROGRESSION_PROFILE_ARENA_WINS", arena.BestForgeWins), Wins("GLOBAL_PROGRESSION_PROFILE_ARENA_WINS", WinsIn(GameType.GT_ARENA, GameType.GT_UNDERGROUND_ARENA))) : null), null);
            menu.AddOption(() => ModeLine("GLOBAL_BATTLEGROUNDS", NetCache.Get().GetNetObject<NetCache.NetCacheBaconRatingInfo>() is NetCache.NetCacheBaconRatingInfo battlegrounds
                ? Rated(battlegrounds.Rating, TopFourFinishes()) : null), null);
            menu.AddOption(() => ModeLine("GLOBAL_MERCENARIES", NetCache.Get().GetNetObject<NetCache.NetCacheMercenariesPlayerInfo>() is NetCache.NetCacheMercenariesPlayerInfo mercenaries
                ? Rated(mercenaries.PvpRating, Wins("GLOBAL_PROGRESSION_PROFILE_MERCENARIES_TOTAL_BOUNTIES", mercenaries.BountyInfoMap?.Values.Sum(bounty => bounty.Completions) ?? 0)) : null), null);
            if (fromClasses)
            {
                menu.SetIndex(menu.GetNumItems());
            }
            menu.AddOption(GameStrings.Get("GLUE_PROGRESSION_PROFILE_CLASS_TITLE"), ReadClasses);
            Read(menu);
        }

        // "120 Wins": the game's words with a number, in its plural
        private static string Wins(string words, int count) => GameStrings.FormatPlurals(words, new[] { new GameStrings.PluralNumber { m_index = 0, m_number = count } }, count);

        private static int WinsIn(params GameType[] modes) => NetCache.Get().GetNetObject<NetCache.NetCachePlayerRecords>()?.Records?
            .Where(record => record != null && record.Data == 0 && modes.Contains(record.RecordType)).Sum(record => record.Wins) ?? 0;

        // Null: the server hasn't said yet
        private static string ModeLine(string mode, string text) => SpokenText.CombineWordsWithColon(GameStrings.Get(mode), text ?? CommonWords.GLOBAL_LOADING);

        private static string Rated(int rating, string more)
        {
            string line = Text.Get("ACCESSIBILITY_REWRITE_PROFILE_RATING", "rating {0}", rating);
            return more == null ? line : Text.Get("ACCESSIBILITY_REWRITE_JOURNAL_NEWS", "{0}, {1}", line, more);
        }

        private static string TopFourFinishes() => GameSaveDataManager.Get().IsDataReady(GameSaveKeyId.BACON)
            && GameSaveDataManager.Get().GetSubkeyValue(GameSaveKeyId.BACON, GameSaveKeySubkeyId.BACON_TOP_4_FINISHES, out long finishes)
            ? Wins("GLOBAL_PROGRESSION_PROFILE_BATTLEGROUNDS_TOP4", (int)finishes) : null;

        private static string RankIn(FormatType format)
        {
            var medal = RankMgr.Get().GetLocalPlayerMedalInfo().GetCurrentMedal(format);
            string name = GameStrings.HasFormatName(format) ? GameStrings.GetFormatName(format) : GameStrings.Get("GLOBAL_TWIST"); // (the only one it has no name for)
            string rank = SpokenText.CombineWordsWithColon(name, RankWords.GetRankText(medal));
            return RankWords.GetRankStarsText(medal) is string stars ? SpokenText.CombineSentences(rank, stars) : rank;
        }

        // Left and Right go through the classes, Up and Down through what there is about one
        private void ReadClasses()
        {
            var classes = CollectionPageManager.CLASS_TAB_ORDER.Where(tag => tag != TAG_CLASS.NEUTRAL)
                .Select(tag => (tag, lines: ClassLines(tag))).Where(known => known.lines != null).ToList();
            if (classes.Count == 0)
            {
                Ui.Output(this, CommonWords.GLOBAL_LOADING);
                return;
            }
            var list = new UiList<UiTextLines>(this, classes.ConvertAll(known => new UiTextLines(this, known.lines)))
            {
                NameOf = item => item.GetLine(0)
            };
            Read(list, () => ReadProfileMenu(fromClasses: true));
        }

        private static List<string> ClassLines(TAG_CLASS tag)
        {
            var levels = NetCache.Get().GetNetObject<NetCache.NetCacheHeroLevels>()?.Levels;
            if (levels == null || (GameUtils.HasUnlockedClass(tag) && !levels.Exists(known => known.Class == tag)))
            {
                return null;
            }
            var progress = ProfilePageClassProgress.BuildClassIconDataModel(tag);
            if (progress == null)
            {
                return null;
            }
            var lines = new List<string> { progress.Name };
            if (progress.IsUnlocked)
            {
                lines[0] = Text.Get("ACCESSIBILITY_REWRITE_JOURNAL_NEWS", "{0}, {1}", progress.Name, Text.Get("ACCESSIBILITY_REWRITE_PROFILE_LEVEL", "level {0}", progress.CurrentLevel));
                if (!progress.IsMaxLevel)
                {
                    lines.Add(Words.Format(WordKey.UI_REWARDS_TRACK_XP_PROGRESS, progress.CurrentLevelXP, progress.CurrentLevelXPMax));
                }
                lines.Add(progress.WinsText);
            }
            // What the next level gives ("Level 24: ..."), or how a class is unlocked
            if (!string.IsNullOrEmpty(progress.TooltipDesc))
            {
                lines.Add(string.IsNullOrEmpty(progress.TooltipTitle) || progress.TooltipTitle == progress.Name ? progress.TooltipDesc : SpokenText.CombineWordsWithColon(progress.TooltipTitle, progress.TooltipDesc));
            }
            var about = ClassUnlockPopup.BuildClassPreviewDataModel(tag, showClassWins: true);
            if (about != null)
            {
                lines.AddRange(StoryText.Paragraphs(about.Description));
                if (!string.IsNullOrEmpty(about.Strengths))
                {
                    lines.Add(Words.Format(WordKey.UI_REWARD_NEW_CLASS_STRENGTHS, about.Strengths));
                }
                if (!string.IsNullOrEmpty(about.Weaknesses))
                {
                    lines.Add(Words.Format(WordKey.UI_REWARD_NEW_CLASS_WEAKNESSES, about.Weaknesses));
                }
            }
            return lines;
        }
    }
}
