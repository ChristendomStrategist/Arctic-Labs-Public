using System;
using System.Collections.Generic;
using System.Linq;
using Assets;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    using QuestTile = Hearthstone.Progression.QuestTile; // not the older quests' class of the same name

    // The journal's quests, and its special event: a letter, its quests and its own rewards track
    internal partial class JournalScreen
    {
        // The quests being read, if any: the list, where it comes from (rerolling one changes it), what to read when the
        // last one is abandoned, and what can be done with the one you're on, while that's open
        private UiList<QuestItem> m_quests;
        private Func<List<QuestDataModel>> m_questSource;
        private Action m_noQuestsLeft;
        private UiMenu m_questMenu;
        private string m_otherQuests; // where Tab goes: Weekly from Daily, Daily from Weekly, or null for one list

        private void ReadQuestLog()
        {
            bool battlegrounds = m_trackType == Global.RewardTrackType.BATTLEGROUNDS;
            if (battlegrounds ? JournalQuests.Battlegrounds().Count == 0 && JournalQuests.Banked() == null : JournalQuests.Daily().Count == 0 && JournalQuests.Weekly().Count == 0)
            {
                // The journal's menu is still what the keys read: it isn't read again
                Ui.Output(this, Words.Get(WordKey.UI_QUEST_LOG_NO_QUESTS));
                return;
            }
            if (battlegrounds)
            {
                ReadQuests(JournalQuests.Battlegrounds, ReadJournal, ReadJournal);
                return;
            }
            ReadQuestGroup(weekly: JournalQuests.Daily().Count == 0);
        }

        // Daily and Weekly are two groups: Tab goes from one to the other, and the arrow keys stay in the one you're in.
        // (The user's choice, 24 December 2026. One long list of both took longer to get through, and a menu of the two
        // was a step more.)
        private void ReadQuestGroup(bool weekly)
        {
            Ui.Output(this, QuestGroup(weekly));
            ReadQuests(weekly ? JournalQuests.Weekly : JournalQuests.Daily, ReadJournal, ReadJournal);
            m_otherQuests = QuestGroup(!weekly);
            m_quests.TabAction = m_quests.ShiftTabAction = () => ReadQuestGroup(!weekly);
        }

        private static string QuestGroup(bool weekly) => GameStrings.Get(weekly ? "GLUE_PROGRESSION_QUEST_WEEKLY" : "GLUE_PROGRESSION_QUEST_DAILY");

        private List<QuestItem> Items(List<QuestDataModel> quests)
        {
            var items = quests.ConvertAll(quest => new QuestItem(this, quest, inJournal: true));
            if (m_trackType == Global.RewardTrackType.BATTLEGROUNDS && JournalQuests.Banked() is string banked)
            {
                items.Add(new BankedQuestsItem(this, banked));
            }
            return items;
        }

        private void ReadQuests(Func<List<QuestDataModel>> source, Action leave, Action noneLeft)
        {
            var quests = new UiList<QuestItem>(this, Items(source()), Words.Get(WordKey.UI_QUEST_LOG_NO_QUESTS));
            quests.SetGoBackAction(leave);
            Read(HandleQuestKeys, QuestHelp);
            m_quests = quests;
            m_questSource = source;
            m_noQuestsLeft = noneLeft;
            quests.StartReading();
        }

        private void HandleQuestKeys()
        {
            if (m_questMenu != null)
            {
                m_questMenu.HandlePopupInput();
            }
            else if (m_inBook && BookPages.IsOpeningEvent &&
                (KeyBinding.CONFIRM.IsPressed() || KeyBinding.REROLL_QUEST.IsPressed() || KeyBinding.ABANDON_QUEST.IsPressed()))
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
            }
            else if (KeyBinding.CONFIRM.IsPressed())
            {
                OpenQuestMenu(m_quests.GetItemBeingRead());
            }
            else
            {
                m_quests.HandlePopupInput();
            }
        }

        // Enter on a quest: what can be done with it. R and A reroll and abandon it at once.
        private void OpenQuestMenu(QuestItem quest)
        {
            if (quest == null)
            {
                return;
            }
            var menu = new UiMenu(this, "", () =>
            {
                m_questMenu = null;
                m_quests.StartReading();
            });
            void Add(string option, Action<QuestDataModel> action) => menu.AddOption(option, () =>
            {
                m_questMenu = null;
                action(quest.Quest);
            });
            var place = quest.Place;
            if (place != null)
            {
                Add(Text.Get("ACCESSIBILITY_REWRITE_QUESTS_GO_TO", "Go to {0}", place), data => QuestPlaces.Go(this, data.DeepLink, () => JournalQuests.GoToPlace(data)));
            }
            if (quest.CanReroll)
            {
                Add(GameStrings.Get("GLUE_BACON_REROLL"), JournalQuests.Reroll);
            }
            if (quest.CanAbandon)
            {
                Add(GameStrings.Get("GLUE_PROGRESSION_ABANDON_QUEST_HEADER"), JournalQuests.Abandon); // the game asks first
            }
            if (menu.GetNumItems() == 0)
            {
                quest.SayNoRerolls();
                return;
            }
            m_questMenu = menu;
            menu.StartReading();
        }

        private string QuestHelp()
        {
            if (m_questMenu != null)
            {
                return m_questMenu.GetHelp();
            }
            var help = Words.Get(m_quests.Count > 0 ? WordKey.UI_QUEST_NOTIFICATION_POPUP_HELP : WordKey.UI_QUEST_LOG_NO_QUESTS);
            if (m_otherQuests != null)
            {
                help = SpokenText.CombineSentences(help, Text.Get("ACCESSIBILITY_REWRITE_QUESTS_TAB_HELP", "Press {0} to go to {1}", KeyBinding.READ_NEXT_VALID_ITEM, m_otherQuests));
            }
            if (m_quests.Count == 0)
            {
                return SpokenText.CombineSentences(help, Sayings.PRESS_BACK_TO_GO_BACK);
            }
            return SpokenText.CombineSentences(help, m_quests.Items.Any(quest => quest.Place != null)
                ? Text.Get("ACCESSIBILITY_REWRITE_QUESTS_PLACES_HELP", "Press {0} to go to where a quest is played, or to reroll or abandon it, if you can. Press {1} to go back", KeyBinding.CONFIRM, KeyBinding.BACK)
                : Text.Get("ACCESSIBILITY_REWRITE_QUESTS_HELP", "Press {0} to reroll or abandon a quest, if you can. Press {1} to go back", KeyBinding.CONFIRM, KeyBinding.BACK));
        }

        // The tile has its new quest: read from there
        internal void OnQuestRerolled(QuestTile tile)
        {
            if (m_quests == null)
            {
                return;
            }
            m_questMenu = null;
            var quests = m_questSource();
            var grantedId = JournalQuests.On(tile)?.QuestId;
            int granted = quests.FindIndex(quest => quest.QuestId == grantedId);
            m_quests.UpdateItems(Items(quests));
            m_quests.StartReadingFromIndex(granted >= 0 ? granted : m_quests.GetItemBeingReadIndex());
        }

        internal void OnQuestAbandoned(QuestTile tile)
        {
            if (m_quests == null)
            {
                return;
            }
            Ui.ShowUI(this); // so it's heard while the game's question closes
            int gone = JournalQuests.On(tile)?.QuestId ?? 0;
            m_quests.UpdateItems(m_quests.Items.FindAll(item => item.Quest.QuestId != gone));
            if (m_quests.Count > 0)
            {
                m_quests.StartReading();
            }
            else
            {
                m_noQuestsLeft();
            }
        }

        internal void OnQuestAbandonCancel()
        {
            if (m_quests == null)
            {
                return;
            }
            Ui.ShowUI(this); // so it's heard while the game's question closes
            m_quests.StartReading();
        }

        // ---- The special event

        private void ReadEvent()
        {
            var details = SpecialEventManager.Get()?.GetEventDataModelForCurrentEvent();
            if (details == null)
            {
                ReadJournal(); // it ended while the journal was open
                return;
            }
            var now = EventState();
            if ((now.EventActive && now.EventIsNew) || (IsEventFinished && !now.EventCompleted))
            {
                ReadLetter(details);
                // It's closed the way a click on it does, so the game knows it's been read
                if (m_inBook)
                {
                    BookPages.CloseLetter();
                }
                else
                {
                    GameUi.Send(Live.Newest<EventTabDisplay>().Field<Widget>("m_widget"), "HIDE_INFO_LETTER");
                }
            }
            ReadEventMenu(details);
        }

        // Whether it's on, new, and closed: what its page is told as it opens
        private static JournalMetaDataModel EventState()
        {
            var now = new JournalMetaDataModel();
            SpecialEventManager.Get()?.UpdateJournalMetaWithSpecialEvent(now);
            return now;
        }

        private static bool IsEventFinished => RewardTrackManager.Get()?.GetCurrentEventRewardTrack()?.TrackDataModel is RewardTrackDataModel track && track.Level > 0 && track.Level == track.LevelHardCap;

        // The invitation, and the closing letter once its rewards track is finished (EventTab's and EventLetterContents'
        // layouts)
        private void ReadLetter(SpecialEventDataModel details)
        {
            var letter = IsEventFinished
                ? new[] { details.Name, details.ShortConclusion, details.LongConclusion }
                : new[] { details.Name, details.ShortDescription, details.LongDescription };
            foreach (var text in letter.Where(text => !string.IsNullOrEmpty(text)))
            {
                Ui.Output(this, text);
            }
        }

        private void LeaveEvent()
        {
            if (m_inBook)
            {
                BookPages.CloseEvent();
            }
            ReadJournal();
        }

        private void ReadEventMenu(SpecialEventDataModel details)
        {
            var menu = new UiMenu(this, details.Name, LeaveEvent);
            if (!string.IsNullOrEmpty(details.ChooseTrackPrompt) && details.ActiveTrackId == 0)
            {
                menu.AddOption(details.ChooseTrackPrompt, () => ReadTrackChoice(details));
            }
            else
            {
                menu.AddOption(GameStrings.Get("GLUE_PROGRESSION_QUESTS_TITLE"), () => ReadEventQuests(details));
                menu.AddOption(Marked("GLUE_PROGRESSION_REWARDS_TITLE", ToClaim(RewardTrackManager.Get().GetCurrentEventRewardTrack())), () => ReadRewardsTrack(ofEvent: true));
            }
            menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_EVENT_LETTER", "Read the event's letter"), () => ReadLetter(details));
            if (m_inBook)
            {
                AddTimedLines(menu, StoryQuests.EventStory);
            }
            menu.KeepPlace(m_eventMenu); // back from its quests or rewards
            m_eventMenu = menu;
            Read(menu);
        }

        private void ReadEventQuests(SpecialEventDataModel details)
        {
            if (JournalQuests.Event().Count == 0)
            {
                Ui.Output(this, Words.Get(WordKey.UI_QUEST_LOG_NO_QUESTS));
                ReadEventMenu(details);
                return;
            }
            ReadQuests(JournalQuests.Event, () => ReadEventMenu(details), () => ReadEventMenu(details));
        }

        // An event with more than one rewards track: Left and Right go through them, Up and Down through one's rewards
        private void ReadTrackChoice(SpecialEventDataModel details)
        {
            var menu = new HorizontalMenu<UiTextLines>(this, details.ChooseTrackPrompt, () => ReadEventMenu(details));
            foreach (int id in details.RewardTracks)
            {
                var track = GameDbf.RewardTrack.GetRecord(id);
                if (track == null)
                {
                    continue;
                }
                var lines = new List<string> { track.Name.GetString() };
                foreach (var level in track.Levels)
                {
                    var rewards = level.FreeRewardListRecord;
                    // (a level's own XpNeeded is what it takes from there to the next one)
                    lines.Add(Words.Format(WordKey.ACCESSIBILITY_JOURNAL_EVENT_REWARD_TRACK_PREVIEW, level.Level, RewardTrackFactory.CalculateCumulativeXpForLevel(track, level.Level))
                        + (rewards != null ? Words.Format(WordKey.ACCESSIBILITY_JOURNAL_EVENT_REWARD_TRACK_DESC, rewards.Description.GetString()) : ""));
                }
                menu.AddOption(new UiTextLines(this, lines), () =>
                {
                    var prompt = GameDbf.EventRewardTrack.GetRecord(r => r.EventRewardTrackId == id)?.ChoiceConfirmationText?.GetString();
                    ConfirmSelection(prompt, lines[0], () =>
                    {
                        RewardTrackManager.Get().SetActiveEventRewardTrack(id);
                        LeaveEvent();
                    }, () =>
                    {
                        Read(() => menu.HandlePopupInput(), menu.GetHelp);
                        menu.ReadCurrentOption();
                    });
                });
            }
            Read(() => menu.HandlePopupInput(), menu.GetHelp);
            menu.StartReading();
        }
    }
}
