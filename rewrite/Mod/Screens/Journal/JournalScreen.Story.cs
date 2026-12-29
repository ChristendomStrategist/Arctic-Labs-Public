using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using HearthstoneAccess.Core;
using UnityEngine;

namespace HearthstoneAccess
{
    // The book's story, "Journey": the quest that's open with its goals, reward and story, going on to the next one, and
    // everything told so far
    internal partial class JournalScreen
    {
        private const float StoryWait = 10f; // for the server's answer
        private const string OwnScene = "HearthstoneAccess";

        private int m_story;
        private string m_storyMark; // where it was when it was asked to go on
        private float m_storyWaited;
        private float m_storyMovedFor;
        private List<string> m_toldBefore;

        // What's new in it, for the journal's menu
        private static string StoryNews(int story)
        {
            switch (StoryQuests.Now(story)?.State)
            {
                case SpjMissionState.COMPLETION_AVAILABLE_SUCCESS:
                case SpjMissionState.COMPLETION_AVAILABLE_FAILURE:
                    return Text.Get("ACCESSIBILITY_REWRITE_JOURNAL_QUEST_DONE", "quest complete");
                case SpjMissionState.SELECTION_AVAILABLE:
                    return Text.Get("ACCESSIBILITY_REWRITE_JOURNAL_NEXT_QUEST", "new quest");
                default:
                    return null;
            }
        }

        private void ReadStory(int story)
        {
            m_story = story;
            BookPages.TurnTo(story);
            ReadStoryMenu(withName: true);
        }

        private void ReadStoryMenu(bool withName)
        {
            var menu = new UiMenu(this, StoryQuests.NameOf(StoryQuests.StoryOf(m_story)), ReadJournal);
            var now = StoryQuests.Now(m_story);
            if (now == null)
            {
                menu.AddOption(GameStrings.Get("GLUE_SPJ_ERROR_NO_CONTENT"), null);
            }
            else if (now.Quest == null)
            {
                menu.AddOption(SpokenText.CombineSentences(now.Place, GameStrings.Get("GLUE_SPJ_SECTION_COMPLETE_LABEL")), null);
                if (now.NextPart != null)
                {
                    menu.AddOption(SpokenText.CombineWordsWithColon(GameStrings.Get("GLUE_SPJ_NEXT_SECTION_UNLOCK_LABEL"), now.NextPart), null);
                }
            }
            else
            {
                AddQuest(menu, now);
            }
            menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_STORY_SO_FAR", "The story so far"), ReadTold);
            Read(menu, withName);
        }

        private void AddQuest(UiMenu menu, StoryQuests.Step now)
        {
            var quest = now.Quest;
            string title = SpokenText.CombineWordsWithColon(GameStrings.Format("GLUE_SPJ_MISSION_PROGRESS_NUMBER", now.Number, now.Of), quest.Name);
            string goOn = GameStrings.Get("GLUE_SPJ_BUTTON_LABEL_CONTINUE");
            switch (now.State)
            {
                case SpjMissionState.COMPLETION_AVAILABLE_SUCCESS:
                    menu.AddOption(Sentences(title, SpokenText.Curate(GameStrings.Get("GLUE_SPJ_MISSION_OBJECTIVE_COMPLETE")), goOn), () => FinishQuest(quest));
                    AddRewards(menu, quest, "GLUE_SPJ_REWARD_CLAIM_LABEL");
                    AddText(menu, quest.CompletedDescription);
                    break;
                case SpjMissionState.COMPLETION_AVAILABLE_FAILURE:
                    menu.AddOption(Sentences(title, GameStrings.Get("GLUE_SPJ_MISSION_TIMER_OBJECTIVE_FAILED"), goOn), () => FinishQuest(quest));
                    AddText(menu, quest.CompletedDescription);
                    break;
                case SpjMissionState.SELECTION_AVAILABLE:
                    // (its goal and reward are folded away on the page until it's begun, and so they are here)
                    title = Text.Get("ACCESSIBILITY_REWRITE_STORY_NEXT", "Next, {0}", title);
                    var choices = quest.NextMissionOptions?.Where(option => option != null).ToList() ?? new List<SpjSelectMissionOptionDataModel>();
                    menu.AddOption(Sentences(title, goOn), () =>
                    {
                        if (choices.Count > 1)
                        {
                            ReadStoryChoices(quest, choices);
                        }
                        else
                        {
                            StartQuest(quest.MissionId);
                        }
                    });
                    AddText(menu, quest.Description);
                    AddScene(menu, quest);
                    break;
                default:
                    menu.AddOption(Sentences(title, now.Place), null);
                    foreach (var goal in StoryQuests.Goals(quest.Stats, started: true))
                    {
                        menu.AddOption(goal, null);
                    }
                    AddText(menu, quest.MultiQuotaContextDescription);
                    if (StoryQuests.TimeLeft(quest) is string left)
                    {
                        menu.AddOption(left, null);
                    }
                    AddRewards(menu, quest, "GLUE_SPJ_REWARD_LABEL");
                    AddText(menu, quest.Description);
                    AddScene(menu, quest);
                    AddPlace(menu, quest.GameModeId != SpjGameMode.INVALID ? quest.GameModeId : StoryQuests.StoryOf(m_story)?.GameModeId ?? SpjGameMode.INVALID);
                    break;
            }
        }

        private static string Sentences(params string[] parts) => parts.Aggregate(SpokenText.CombineSentences);

        private static void AddText(UiMenu menu, string text)
        {
            foreach (var paragraph in StoryText.Paragraphs(text))
            {
                menu.AddOption(paragraph, null);
            }
        }

        // One line, or a line for each step of a quest that gives more the further it goes
        private void AddRewards(UiMenu menu, SpjMissionDataModel quest, string label)
        {
            var rewards = (quest.MissionRewards?.ToList() ?? new List<RewardListDataModel>()).Select(list => RewardModelItem.Names(this, list)).Where(names => names != null).ToList();
            if (rewards.Count == 1)
            {
                menu.AddOption(Labelled(label, rewards[0]), null);
                return;
            }
            for (int i = 0; i < rewards.Count; i++)
            {
                menu.AddOption(SpokenText.CombineWordsWithColon(GameStrings.Format("GLUE_SPJ_REWARD_TIER_LABEL", i + 1).TrimEnd(' ', ':'), rewards[i]), null);
            }
        }

        private void AddScene(UiMenu menu, SpjMissionDataModel quest)
        {
            if (quest.MissionStartCutsceneId != 0)
            {
                menu.AddOption(GameStrings.Get("GLUE_SPJ_CUTSCENE_PLAY_BUTTON_LABEL"), () => PlayScene(quest.MissionStartCutsceneId));
            }
        }

        // ---- Two quests to choose from. The story goes on from the one that's picked, so it's asked once more.

        private void ReadStoryChoices(SpjMissionDataModel quest, List<SpjSelectMissionOptionDataModel> choices)
        {
            string question = string.IsNullOrEmpty(quest.ChoiceDescription) ? GameStrings.Get("GAMEPLAY_CHOOSE_ONE") : quest.ChoiceDescription;
            var menu = new UiMenu(this, question, () => ReadStoryMenu(withName: true));
            foreach (var choice in choices)
            {
                var goals = StoryQuests.Goals(choice.Stats, started: false);
                var lines = new[] { choice.Name }.Concat(goals).Concat(StoryText.Paragraphs(choice.Description)
                    .Where(paragraph => !StoryText.IsSaid(goals, paragraph))).ToList();
                menu.AddOption(SpokenText.CombineLines(lines), () =>
                    AskForChoice(Text.Get("ACCESSIBILITY_REWRITE_STORY_PATH_CHOICE",
                        "Choose {0}? This choice is permanent. Press {1} to confirm or {2} to go back",
                        choice.Name, KeyBinding.CONFIRM, KeyBinding.BACK), () => StartQuest(choice.MissionId), ReadPaths));
            }
            ReadPaths();

            void ReadPaths()
            {
                // The path selector accepts the book's Up and Down and the previous Left and Right layout.
                Read(() =>
                {
                    int move = KeyBinding.READ_NEXT_ITEM.IsPressed() ? 1 : KeyBinding.READ_PREV_ITEM.IsPressed() ? -1 : 0;
                    if (move == 0) menu.HandlePopupInput();
                    else if (menu.GetIndex() + move < 0 || menu.GetIndex() + move >= menu.GetNumItems()) SilentKeys.AtEdge();
                    else
                    {
                        menu.SetIndex(menu.GetIndex() + move);
                        menu.ReadCurrentOption();
                    }
                }, () => SpokenText.CombineSentences(menu.GetHelp(), Text.Get("ACCESSIBILITY_REWRITE_JOURNAL_PATH_HELP",
                    "Left and Right also move between paths")));
                menu.StartReading();
            }
        }

        // ---- Going on: the server answers with the story's new state, and with the rewards, which the game shows over
        // everything (their popup has the keys meanwhile, so the wait stands still)

        private void FinishQuest(SpjMissionDataModel quest) => GoOn(() => SpjManager.Get().SendMissionCompleteRequest(quest.MissionId));

        private void StartQuest(int quest) => GoOn(() => SpjManager.Get().SendConfirmMissionSelectRequest(m_story, quest));

        private void GoOn(Action ask)
        {
            if (IsOffline())
            {
                return;
            }
            m_storyMark = StoryQuests.MarkOf(m_story);
            m_toldBefore = StoryQuests.Paragraphs(m_story);
            m_storyWaited = 0f;
            m_storyMovedFor = 0f;
            Read(WaitForStory, () => CommonWords.GLOBAL_PLEASE_WAIT);
            ask();
        }

        private void WaitForStory()
        {
            m_storyWaited += Time.unscaledDeltaTime;
            var manager = SpjManager.Get();
            var rewards = manager.GetRewardPresenter();
            bool isRewarding = rewards != null && (rewards.HasReward() || rewards.IsShowingReward());
            bool hasMoved = StoryQuests.MarkOf(m_story) != m_storyMark && !manager.IsExpectingStateUpdate();
            // (the rewards come right after the state, not with it)
            m_storyMovedFor = hasMoved && !isRewarding ? m_storyMovedFor + Time.unscaledDeltaTime : 0f;
            if (m_storyMovedFor > 0.5f)
            {
                ReadWhatsNew(StoryText.New(m_toldBefore, StoryQuests.Paragraphs(m_story)));
            }
            else if (m_storyWaited > StoryWait && !isRewarding && !hasMoved)
            {
                ModLog.Info($"journal: the story didn't go on in {StoryWait} s");
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_STORY_NO_ANSWER", "The game didn't answer. Try again."));
                ReadStoryMenu(withName: false);
            }
        }

        // What the story has come to, then the quest that's next. A scene can begin right after it and talk over it: then
        // it's read once more when that's over.
        private void ReadWhatsNew(List<string> added)
        {
            foreach (var paragraph in added)
            {
                Ui.Output(this, paragraph);
            }
            ReadStoryMenu(withName: false);
            var readAgain = m_again;
            var keys = m_keys;
            m_again = () =>
            {
                foreach (var paragraph in added)
                {
                    Ui.Output(this, paragraph);
                }
                readAgain();
            };
            m_keys = () =>
            {
                if (KeyContext.AnyKeyDown)
                {
                    m_again = readAgain;
                    m_keys = keys;
                }
                keys();
            };
        }

        // ---- The story so far: Left and Right go through its parts, Up and Down through one's paragraphs

        private void ReadTold()
        {
            var parts = StoryQuests.Told(m_story).ConvertAll(part => new StoryPartItem(this, part));
            var list = new UiList<StoryPartItem>(this, parts);
            list.SetGoBackAction(() => ReadStoryMenu(withName: true));
            Read(() =>
            {
                int scene = KeyBinding.CONFIRM.IsPressed() ? list.GetItemBeingRead()?.Scene ?? 0 : 0;
                if (scene != 0)
                {
                    PlayScene(scene);
                }
                else
                {
                    list.HandlePopupInput();
                }
            }, () => Text.Get("ACCESSIBILITY_REWRITE_STORY_SO_FAR_HELP", "Use the left and right arrow keys to go through the story's parts, and the up and down arrow keys to read one. Press {0} on a scene to play it. Press {1} to go back", KeyBinding.CONFIRM, KeyBinding.BACK));
            m_again = () => list.GetItemBeingRead()?.ReadLine();
            list.StartReadingFromIndex(parts.Count - 1);
        }

        private sealed class StoryPartItem : UiItem
        {
            private readonly StoryQuests.Part m_part;

            internal StoryPartItem(IUiComponent parent, StoryQuests.Part part) : base(parent)
            {
                m_part = part;
            }

            internal override List<string> GetLines() => new[] { m_part.Name }.Concat(m_part.Lines).ToList();

            // The one the line that's being read plays, or 0
            internal int Scene => m_part.Scenes.TryGetValue(CurrentLineIndex - 1, out int scene) ? scene : 0;
        }

        // ---- Scenes. The game plays one at a time: two asked for at once leave the second one open for good.

        private void PlayScene(int scene)
        {
            var book = SPJWidget.Get();
            if (book == null || NarrativeManager.Get().IsNarrativeSequencePlaying || book.Field<HashSet<string>>("m_fullClickBlockerIds")?.Count > 0)
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            Ui.Output(this, CommonWords.GLOBAL_LOADING);
            book.BlockFullInput(block: true, OwnScene);
            NarrativeManager.Get().ShowNarrativeSequence(scene, NarrativeSequence.SourceType.Spj, () => Unblock(book), () =>
            {
                Unblock(book);
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_QUESTS_PLACE_CLOSED", "That can't be opened right now"));
            });
        }

        private static void Unblock(SPJWidget book)
        {
            if (book != null)
            {
                book.BlockFullInput(block: false, OwnScene);
            }
        }

        internal void OnSceneOver()
        {
            Unblock(SPJWidget.Get()); // (the game doesn't say when it's closed before its end)
            if (m_inBook)
            {
                m_again?.Invoke();
            }
        }
    }
}
