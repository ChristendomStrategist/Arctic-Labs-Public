using System;
using System.Collections.Generic;
using System.Linq;
using Assets;
using Hearthstone.DataModels;
using Hearthstone.UI;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The Journal's story ("Journey"): chapters of parts, and in each part a row of quests, one open at a time. From the
    // game's tables and the player's progress, which the book's pages are made from as well: the pages themselves are only
    // up to date while they're open.
    internal static class StoryQuests
    {
        internal sealed class Step
        {
            internal SpjMissionDataModel Quest; // none when the last part there is has been finished
            internal SpjMissionState State;
            internal string Place;              // "Chapter 1, Part 2"
            internal int Number;
            internal int Of;
            internal string NextPart;           // when the next part comes ("3 days left"), once this one is finished
        }

        internal sealed class Part
        {
            internal string Name;
            internal readonly List<string> Lines = new List<string>();
            internal readonly Dictionary<int, int> Scenes = new Dictionary<int, int>(); // a line that plays a scene, and which
        }

        internal static SpjBookDataModel Book => SPJWidget.Get()?.GetSpjBookDataModel();

        // The story the book's Journey button opens, or 0
        internal static int StoryId => Book?.DefaultStoryId ?? 0;

        internal static SpjStoryDataModel StoryOf(int id) => id == 0 ? null : Book?.Stories?.FirstOrDefault(story => story != null && story.ID == id);

        internal static string NameOf(SpjStoryDataModel story) => StoryText.Name(story?.Name);

        // A story with quests, one after another. The others are pages that are only there for a while.
        internal static bool HasQuests(SpjStoryDataModel story) => !story.IsTlp;

        internal static bool IsEvent(SpjStoryDataModel story) => PagesOf(story).Any(page => page.PageType == SpjPageType.EVENT);

        // The special event's, or 0
        internal static int EventStory => Book?.Stories?.FirstOrDefault(story => story != null && story.ID != 0 && IsEvent(story))?.ID ?? 0;

        internal static List<SpjPageDataModel> PagesOf(SpjStoryDataModel story) => story.Pages?.Where(page => page != null).ToList() ?? new List<SpjPageDataModel>();

        internal static NetCache.SpjStoryState StateOf(int storyId) => storyId == 0 ? null : SpjManager.Get()?.GetStoryProgressState(storyId);

        // Where the story is: changes when the server has moved it on
        internal static string MarkOf(int storyId) => StateOf(storyId) is NetCache.SpjStoryState state ? state.MissionId + " " + state.MissionState : "";

        internal static Step Now(int storyId)
        {
            var state = StateOf(storyId);
            var last = state == null ? null : PartsSoFar(storyId, state).LastOrDefault();
            if (last == null)
            {
                return null;
            }
            if (SpjUtils.IsPartCompleted(last.ID))
            {
                return new Step { Place = PlaceOf(last), State = SpjMissionState.COMPLETED, NextPart = NextPart(last) };
            }
            var quest = SpjUtils.CreateMissionDataModelFromState(state);
            if (quest == null)
            {
                return null;
            }
            // Until a quest is started, the progress still names the one before it, and the game counts that one
            SpjUtils.TryGetPartIdFromStoryState(state, out int partBefore);
            int partId = SpjUtils.TryGetMissionPartId(quest.MissionId, out int own) ? own : partBefore;
            var part = GameDbf.SpjPart.GetRecord(partId) ?? last;
            int done = part.ID == partBefore ? Math.Max(0, SpjUtils.TryGetNumberOfMissionsProgressedIntoPart(part)) : 0;
            return new Step
            {
                Quest = quest,
                State = quest.MissionState,
                Place = PlaceOf(part),
                Number = quest.MissionState == SpjMissionState.SELECTION_AVAILABLE ? done + 1 : done,
                Of = SpjUtils.TryGetNumberOfMissionsNeededToCompletePart(part),
            };
        }

        // The parts that are open or finished, in order
        private static IEnumerable<SpjPartDbfRecord> PartsSoFar(int storyId, NetCache.SpjStoryState state)
        {
            var tables = GameDbf.GetIndex();
            foreach (var chapter in tables.GetSpjChaptersByStoryId(storyId) ?? new List<SpjChapterDbfRecord>())
            {
                if (!SpjUtils.IsChapterAvailable(state, chapter))
                {
                    yield break;
                }
                foreach (var part in tables.GetSpjPartsByChapterId(chapter.ID) ?? new List<SpjPartDbfRecord>())
                {
                    if (!SpjUtils.IsPartAvailable(state, part.ID))
                    {
                        break;
                    }
                    yield return part;
                }
            }
        }

        private static string PlaceOf(SpjPartDbfRecord part)
        {
            var chapter = GameDbf.SpjChapter.GetRecord(part.SpjChapterId);
            string name = GameStrings.Format("GLUE_SPJ_PART_LABEL", part.PartIndex + 1);
            return chapter == null ? name : GameStrings.Format("GLUE_SPJ_CHAPTER_TITLE", GameStrings.Format("GLUE_SPJ_CHAPTER_LABEL", chapter.ChapterIndex + 1), name);
        }

        private static string NextPart(SpjPartDbfRecord finished)
        {
            if (finished.IsNextPartAvailable() || !SpjUtils.TryGetNextPart(finished.ID, out var next) || next == null)
            {
                return null;
            }
            var wait = EventTimingManager.Get()?.GetTimeUntilEventStart(next.Event) ?? TimeSpan.Zero;
            return wait > TimeSpan.Zero && wait.TotalDays < 3650 ? Durations.Say(wait) : null;
        }

        // ---- A quest's goals: a line each, "or" or "and" before the second

        internal static List<string> Goals(IEnumerable<StatProgressDataModel> stats, bool started)
        {
            var goals = new List<string>();
            string link = null;
            foreach (var stat in stats ?? Enumerable.Empty<StatProgressDataModel>())
            {
                if (stat.Type == "OR" || stat.Type == "AND")
                {
                    link = stat.ProgressText?.FirstOrDefault() ?? "";
                    continue;
                }
                string goal = started ? StoryText.Goal(TextOf(stat, 1), stat.Progress, stat.Thresholds?.ToList(), TextOf(stat, 2)) : StoryText.Goal(TextOf(stat, 1));
                goals.Add(string.IsNullOrEmpty(link) ? goal : link + " " + goal);
                link = null;
            }
            return goals;
        }

        // What a goal's page draws: its count, what to do, and the name of what's collected
        private static string TextOf(StatProgressDataModel stat, int index) => stat.ProgressText != null && stat.ProgressText.Count > index ? stat.ProgressText[index] : null;

        // A quest with a time limit
        internal static string TimeLeft(SpjMissionDataModel quest)
        {
            return string.IsNullOrEmpty(quest.TimeRemainingText) ? null : TimeLeft(GameDbf.SpjMission.GetRecord(quest.MissionId)?.Event);
        }

        // An event, or a Tavern Brawl that's only on for a while
        internal static string TimeLeft(int storyId) => TimeLeft(GameDbf.SpjStory.GetRecord(storyId)?.Event);

        private static string TimeLeft(EventTimingType? timing) => timing == null ? null : Durations.Left(EventTimingManager.Get()?.GetTimeLeftForEvent(timing.Value) ?? TimeSpan.Zero);

        // ---- What has been told

        internal static List<Part> Told(int storyId)
        {
            var state = StateOf(storyId);
            var told = new List<Part>();
            var chaptersBegun = new HashSet<int>();
            foreach (var record in state == null ? Enumerable.Empty<SpjPartDbfRecord>() : PartsSoFar(storyId, state))
            {
                var part = new Part { Name = PlaceOf(record) };
                var layouts = new List<int> { record.PartUiContent };
                if (chaptersBegun.Add(record.SpjChapterId))
                {
                    layouts.Insert(0, GameDbf.SpjChapter.GetRecord(record.SpjChapterId)?.ChapterUiContent ?? 0);
                }
                foreach (var block in layouts.Where(layout => layout > 0).SelectMany(layout => GameDbf.GetIndex().GetSpjPages(layout)).SelectMany(Blocks))
                {
                    Add(part, block);
                }
                if (SpjUtils.IsPartCompleted(record.ID))
                {
                    part.Name = Text.Get("ACCESSIBILITY_REWRITE_STORY_PART_FINISHED", "{0}, finished", part.Name);
                }
                told.Add(part);
            }
            return told;
        }

        // The words themselves, out of the game's data (tools/measure.py knows these two lines: nothing drawn is read)
        internal static string TextOf(TextElementDataModel element) => element.Text;
        internal static string TextOf(SpjStoryBlockDataModel block) => block.Text;

        private static void Add(Part part, SpjStoryBlockDataModel block)
        {
            switch (block.Type)
            {
                case SpjStoryData.BlockType.CHAPTER_TITLE:
                case SpjStoryData.BlockType.PART_TITLE:
                    if (!string.IsNullOrEmpty(TextOf(block)))
                    {
                        part.Name = SpokenText.CombineWordsWithColon(part.Name, TextOf(block));
                    }
                    break;
                case SpjStoryData.BlockType.CUTSCENE_REPLAY_BUTTON:
                    part.Scenes[part.Lines.Count] = block.NarrativeSequenceId;
                    part.Lines.Add(GameStrings.Get("GLUE_SPJ_CUTSCENE_PLAY_BUTTON_LABEL"));
                    break;
                default:
                    part.Lines.AddRange(StoryText.Paragraphs(TextOf(block)));
                    break;
            }
        }

        // The texts of a page that are open to the player now (a quest that's done opens its own)
        internal static IEnumerable<SpjStoryBlockDataModel> Blocks(SpjPageDbfRecord page)
        {
            var type = page.Type.ToGameplayPageType();
            if (type != SpjPageType.SCROLLABLE_STORY && type != SpjPageType.STATIC_STORY && type != SpjPageType.AUTOMATIC_STORY)
            {
                return Enumerable.Empty<SpjStoryBlockDataModel>();
            }
            var now = new SpjPageDataModel { PageId = page.ID, PageType = SpjPageType.SCROLLABLE_STORY, StoryBlocks = new DataModelList<SpjStoryBlockDataModel>() };
            SpjUtils.UpdatePageDataModelStoryBlocks(now);
            return now.StoryBlocks.ToList();
        }

        // Every paragraph told so far, for what a finished quest adds
        internal static List<string> Paragraphs(int storyId) => Told(storyId).SelectMany(part => part.Lines.Where((line, i) => !part.Scenes.ContainsKey(i))).ToList();

        // ---- The message after a match: the quest, and what counted for it

        internal static List<string> News(NetCache.SpjStoryState state, int statId)
        {
            var quest = state == null ? null : SpjUtils.CreateMissionDataModelFromState(state);
            if (quest == null)
            {
                return new List<string>();
            }
            var lines = new List<string> { SpokenText.CombineWordsWithColon(GameStrings.Get("GLUE_PROGRESSION_JOURNEY_TITLE"), quest.Name) };
            if (quest.MissionState == SpjMissionState.COMPLETION_AVAILABLE_SUCCESS)
            {
                lines[0] = SpokenText.CombineSentences(lines[0], GameStrings.Get("GLUE_SPJ_MISSION_OBJECTIVE_COMPLETE"));
            }
            else if (quest.MissionState == SpjMissionState.COMPLETION_AVAILABLE_FAILURE)
            {
                lines[0] = SpokenText.CombineSentences(lines[0], GameStrings.Get("GLUE_SPJ_MISSION_TIMER_OBJECTIVE_FAILED"));
            }
            var stat = quest.Stats?.FirstOrDefault(shown => shown.StatId == statId);
            if (stat != null)
            {
                lines.AddRange(Goals(new[] { stat }, started: true));
            }
            return lines;
        }
    }
}
