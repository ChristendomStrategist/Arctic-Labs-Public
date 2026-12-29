using System.Collections.Generic;
using System.Linq;
using Blizzard.T5.Services;
using Blizzard.T5.WebView;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using HearthstoneAccess.Core;
using UnityEngine;
using JournalTab = Hearthstone.Progression.JournalTrayDisplay.JournalTab;

namespace HearthstoneAccess
{
    // The journal as a book (SPJWidget), with a scene of its own: the season's story ("Journey") and whatever is on for a
    // while (an event, a Tavern Brawl) are stories on its pages, and quests, rewards, achievements and the profile are
    // tabs that lie over it.
    internal partial class JournalScreen
    {
        // How long it's waited for, in seconds: a tab the game doesn't open, and the book itself
        private const float TabWait = 6f;
        private const float BookWait = 15f;

        private bool m_inBook;
        private UiMenu m_eventMenu;
        private JournalTab? m_tabAsked;
        private float m_tabAskedAt;
        private float m_askAgainAt;
        private float m_bookDueAt;

        private static bool s_bookFailed;

        // Whether the journal opens as a book: not for a new player, nor while the game has its button off. Once it didn't
        // open, the older window is used from then on, so that quests can always be reached.
        private static bool CanOpenBook => !s_bookFailed && Hooks.IsInstalled("journal-book-shown") && Hooks.IsInstalled("journal-book-destroyed")
            && GameUtils.HasCompletedApprentice() && Box.Get().GetRailroadManager()?.ShouldDisableButtonType(Box.ButtonType.SPJ) != true;

        // What the button in the main menu does (SPJEntryButton.ShowSpj)
        internal static void Open(IUiComponent speaker)
        {
            if (!Box.Get().IsInStateWithButtons() || PopupDisplayManager.Get().IsShowing)
            {
                Ui.Output(speaker, CommonWords.GLOBAL_PLEASE_WAIT);
            }
            else if (CanOpenBook)
            {
                DeepLinkManager.ExecuteDeepLink(new[] { "spj" }, DeepLinkManager.DeepLinkSource.NONE, 0);
            }
            else
            {
                Box.Get().GetOldJournalButton()?.ShowJournal();
            }
        }

        internal void OnBookOpened(SPJWidget book)
        {
            m_inBook = true;
            OnJournalOpened(book.Widget, SPJWidget.GetJournalRewardTrackType());
        }

        internal void OnBookClosed()
        {
            BookPages.Stop();
            m_tabAsked = null;
            if (m_inBook)
            {
                OnJournalClosed();
            }
        }

        // What the book's own tabs send (its layout): their page, with the title and the button marked as chosen
        private static readonly Dictionary<JournalTab, string[]> s_bookTabEvents = new Dictionary<JournalTab, string[]>
        {
            { JournalTab.Quest, new[] { "QUESTS_SELECTED" } },
            { JournalTab.Reward, new[] { "REWARDS_SELECTED" } },
            { JournalTab.Achievment, new[] { "ACHIEVEMENTS_SELECTED" } },
            { JournalTab.Profile, new[] { "PROFILE_SELECTED" } },
            { JournalTab.TavernGuide, new[] { "TAVERN_GUIDE_SELECTED" } },
        };

        private void AddBookParts()
        {
            var book = StoryQuests.Book;
            AddStory(StoryQuests.StoryOf(StoryQuests.StoryId), isJourney: true);
            foreach (var tab in book?.Tabs?.ToList() ?? new List<SpjBookTabDataModel>())
            {
                AddStory(StoryQuests.StoryOf(tab.StoryId), isJourney: false);
            }
            if (StoryQuests.EventStory == 0 && SpecialEventManager.Get().GetCurrentSpecialEvent() != null)
            {
                AddSection(Marked("GLUE_PROGRESSION_EVENT_TAB_TITLE", EventNews()), JournalTab.Event, () => OpenEvent(0)); // (it has no page in the book)
            }
            if (Tab()?.IsTavernGuideActive == true)
            {
                AddTab("GLUE_PROGRESSION_TAVERN_GUIDE_TITLE", JournalTab.TavernGuide);
            }
            else
            {
                AddTab("GLUE_PROGRESSION_QUESTS_TITLE", JournalTab.Quest);
            }
            AddRewards();
            AddAchievements();
            AddSection(GameStrings.Get("GLUE_PROGRESSION_PROFILE_TITLE"), JournalTab.Profile, ReadProfile);
            // SpjWebViewButton is regional. Only its title and new marker are readable.
            if (ServiceManager.TryGet<WebViewService>(out var web) && web?.IsServiceAvailable == true)
            {
                string title = HubScreen.WithBadge(web.WebviewEventData.title, web.IsNewEventAvailable);
                m_mainMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_JOURNAL_WEB_EVENT",
                    "{0}. The mod can't read this in-game web page.", title), null);
            }
        }

        private void AddStory(SpjStoryDataModel story, bool isJourney)
        {
            if (story == null || story.ID == 0)
            {
                return;
            }
            if (StoryQuests.HasQuests(story))
            {
                string name = isJourney ? GameStrings.Get("GLUE_PROGRESSION_JOURNEY_TITLE") : StoryQuests.NameOf(story);
                AddSection(StoryNews(story.ID) is string news ? WithNews(name, news) : name, story.ID, () => ReadStory(story.ID));
                return;
            }
            bool isEvent = StoryQuests.IsEvent(story);
            string title = StoryQuests.NameOf(story);
            if (isEvent && EventNews() is string eventNews)
            {
                title = WithNews(title, eventNews);
            }
            string end = isEvent && IsEventFinished ? GameStrings.Get("GLUE_SPJ_TLP_COMPLETED_EVENT") : StoryQuests.TimeLeft(story.ID);
            AddSection(end == null ? title : WithNews(title, end), story.ID, () =>
            {
                if (isEvent)
                {
                    OpenEvent(story.ID);
                }
                else
                {
                    ReadTimedStory(story);
                }
            });
        }

        // An event's quests can be rerolled only while they're open in the book
        private void OpenEvent(int story)
        {
            m_eventMenu = null;
            if (story != 0)
            {
                BookPages.TurnTo(story, isEvent: true);
            }
            ReadEvent();
        }

        // A Tavern Brawl, an Arena season, the shop's black market: where it's played, then what its page says
        private void ReadTimedStory(SpjStoryDataModel story)
        {
            BookPages.TurnTo(story.ID);
            var menu = new UiMenu(this, StoryQuests.NameOf(story), ReadJournal);
            foreach (var page in StoryQuests.PagesOf(story))
            {
                // The market has its own page type and no corresponding SpjGameMode.
                if (page.PageType == SpjPageType.BLACK_MARKET)
                    menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_QUESTS_GO_TO", "Go to {0}", GameStrings.Get("GLUE_TOOLTIP_BUTTON_BLACK_MARKET_HEADLINE")),
                        () => StoryPlaces.Go(this, "hearthstone://blackmarket"));
                else
                    AddPlace(menu, page.GameModeId, page.Deeplink, page.DeeplinkLabel);
            }
            AddTimedLines(menu, story.ID);
            Read(menu);
        }

        // The button to where it's played, or why it can't be yet
        private void AddPlace(UiMenu menu, SpjGameMode mode, string ownLink = null, string label = null)
        {
            string link = StoryPlaces.LinkOf(mode, ownLink);
            if (link == null)
            {
                return;
            }
            bool isOwn = !string.IsNullOrWhiteSpace(ownLink);
            string name = isOwn && !string.IsNullOrEmpty(label) ? label : Text.Get("ACCESSIBILITY_REWRITE_QUESTS_GO_TO", "Go to {0}", (isOwn ? QuestPlaces.NameOf(link) : null) ?? SpjUtils.GetGameModeDisplayName(mode));
            if (!isOwn && StoryPlaces.WhyLocked(mode) is string why)
            {
                menu.AddOption(SpokenText.CombineSentences(SpjUtils.GetGameModeDisplayName(mode), why), null);
                return;
            }
            menu.AddOption(name, () => StoryPlaces.Go(this, link));
        }

        // What a page says that's only there for a while, after what can be done there
        private void AddTimedLines(UiMenu menu, int storyId)
        {
            var story = StoryQuests.StoryOf(storyId);
            if (story == null)
            {
                return;
            }
            var said = new HashSet<string> { StoryQuests.NameOf(story) }; // (each of its pages can have the same title)
            foreach (var page in StoryQuests.PagesOf(story))
            {
                foreach (var line in page.TextElements.Select(element => StoryQuests.TextOf(element)).Concat(page.StoryBlocks.Select(block => StoryQuests.TextOf(block))).SelectMany(StoryText.Paragraphs).Where(said.Add))
                {
                    menu.AddOption(line, null);
                }
                if (page.PageType == SpjPageType.BLACK_MARKET)
                {
                    menu.AddOption(Labelled("GLUE_SPJ_BLACKMARKET_YOURWALLET", page.CurrencyBalance.ToString()), null);
                }
                if (page.PageType == SpjPageType.EVENT && RewardModelItem.Names(this, page.RewardList) is string reward)
                {
                    menu.AddOption(Labelled("GLUE_SPJ_QUEST_EVENT_REWARDTEXT", reward), null);
                }
            }
            if (StoryQuests.TimeLeft(storyId) is string left)
            {
                menu.AddOption(left, null);
            }
        }

        // The game's labels end with a colon of their own, or don't
        private static string Labelled(string label, string text) => SpokenText.CombineWordsWithColon(GameStrings.Get(label).TrimEnd(' ', ':'), text);

        // ---- The book's tabs. It takes one click at a time, and none while it opens or a page turns: it's asked again
        // until the tab is there. What's read doesn't come from the page, so after a while it's read without it.

        private void AskForTab(JournalTab tab)
        {
            m_tabAsked = tab;
            m_tabAskedAt = Time.realtimeSinceStartup;
            m_askAgainAt = 0f;
            WatchTab();
        }

        private void WatchTab()
        {
            if (m_tabAsked == null)
            {
                return;
            }
            float now = Time.realtimeSinceStartup;
            bool isLate = now > m_tabAskedAt + TabWait;
            if (JournalTrayDisplay.IsTabTransitionInProgress && !isLate)
            {
                return;
            }
            var asked = m_tabAsked.Value;
            if (Tab()?.TabIndex == (int)asked || isLate)
            {
                ReadTab(asked);
            }
            else if (now >= m_askAgainAt)
            {
                m_askAgainAt = now + 1.5f;
                SwitchTo(asked);
            }
        }

        // Every frame
        internal static void Frame()
        {
            s_instance.WatchTab();
            BookPages.Frame();
            s_instance.WatchBook();
        }

        // Its scene is there but the book isn't (it waits for the server's answers): back to the main menu, and the older
        // window from then on
        private void WatchBook()
        {
            if (m_inBook || SceneMgr.Get()?.GetMode() != SceneMgr.Mode.JOURNAL || GameUi.SceneChanging())
            {
                m_bookDueAt = 0f;
                return;
            }
            float now = Time.realtimeSinceStartup;
            if (m_bookDueAt == 0f)
            {
                m_bookDueAt = now + BookWait;
            }
            else if (now > m_bookDueAt)
            {
                m_bookDueAt = 0f;
                s_bookFailed = true;
                ModLog.Error("journal: the book didn't open");
                Ui.OutputNotification(Text.Get("ACCESSIBILITY_REWRITE_JOURNAL_BOOK_FAILED", "The Journal didn't open. Going back to the main menu. Open it again there for the older one."));
                SceneMgr.Get().SetNextMode(SceneMgr.Mode.HUB);
            }
        }
    }
}
