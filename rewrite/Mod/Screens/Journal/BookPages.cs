using System.Linq;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using UnityEngine;

namespace HearthstoneAccess
{
    // Turns the Journal's book to what's being read. Nothing is read from its pages, so nothing waits for them: it's for
    // whoever sees the screen, for the scenes the story's page plays by itself, and for an event's quests, which can be
    // rerolled only while they're open. The game takes one turn at a time, and none while a page loads, so it's asked
    // until the page is there.
    internal static class BookPages
    {
        private static int s_story;    // the one to turn to, or 0
        private static bool s_isEvent; // and open its quests and rewards, which lie over the page
        private static bool s_closeLetter;
        private static float s_giveUp;
        private static float s_next;

        internal static void TurnTo(int story, bool isEvent = false)
        {
            s_story = story;
            s_isEvent = isEvent;
            s_giveUp = Time.realtimeSinceStartup + 12f;
            s_next = 0f;
        }

        internal static void Stop()
        {
            s_story = 0;
            s_closeLetter = false;
        }

        internal static bool IsOpeningEvent => s_story != 0 && s_isEvent;

        // The event's letter has been read. It's closed once it's there, so that the game knows.
        internal static void CloseLetter() => s_closeLetter = true;

        // The event's quests and rewards, back to the book's page
        internal static void CloseEvent()
        {
            Stop();
            foreach (var page in Live.All<SpjEventPage>().Where(IsOpen))
            {
                GameUi.Send(GameUi.Part<WidgetTemplate>(page), "SPJ_DISMISS_QUEST_EVENT");
            }
        }

        private static bool IsOpen(SpjEventPage page) => GameUi.IsOn(page.Field<GameObject>("m_questEventOverlay"));

        // Every frame
        internal static void Frame()
        {
            if (s_story == 0 || Time.realtimeSinceStartup < s_next)
            {
                return;
            }
            var journal = SPJWidget.Get();
            var book = journal == null ? null : journal.QuestBook;
            if (book == null || Time.realtimeSinceStartup > s_giveUp)
            {
                ModLog.Info($"journal: the book didn't turn to story {s_story}");
                Stop();
                return;
            }
            if (journal.Widget.IsChangingStates || JournalTrayDisplay.IsTabTransitionInProgress || book.IsBookAnimating || book.Field<bool>("m_isTurningPage"))
            {
                return;
            }
            s_next = Time.realtimeSinceStartup + 0.5f;
            if (journal.MetaDataModel.SelectedTab != JournalTrayDisplay.JournalTab.Campaign)
            {
                journal.SelectDestinationViaDeepLink(SPJWidget.SpjDeepLinkDestination.Journey);
            }
            else if (book.ActiveStoryDataModel?.ID != s_story)
            {
                GameUi.Send(GameUi.Part<WidgetTemplate>(book), "CODE_CHANGE_STORY", s_story);
            }
            else if (s_isEvent)
            {
                OpenEvent();
            }
            else if (book.BookDataModel.RightPageIndex < book.ActiveStoryDataModel.Pages.Count - 1)
            {
                GameUi.Send(GameUi.Part<WidgetTemplate>(book), "CODE_SKIP_FORWARD"); // to its last pages, where the quest is
            }
            else
            {
                Stop();
            }
        }

        private static void OpenEvent()
        {
            var page = Live.All<SpjEventPage>().LastOrDefault(made => made.PageDataModel?.StoryId == s_story);
            if (page == null)
            {
                return;
            }
            if (!IsOpen(page))
            {
                page.ShowQuestEventOverlay();
                return;
            }
            var tab = Live.Newest<EventTabDisplay>().Field<Widget>("m_widget");
            if (tab == null || !tab.IsReady || tab.IsChangingStates || tab.GetDataModel<JournalMetaDataModel>() == null)
            {
                return;
            }
            if (s_closeLetter)
            {
                GameUi.Send(tab, "HIDE_INFO_LETTER");
            }
            Stop();
        }
    }
}
