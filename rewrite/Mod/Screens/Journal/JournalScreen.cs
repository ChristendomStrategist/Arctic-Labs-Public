using System;
using System.Collections.Generic;
using System.Linq;
using Assets;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using HearthstoneAccess.Core;
using JournalTab = Hearthstone.Progression.JournalTrayDisplay.JournalTab;

namespace HearthstoneAccess
{
    // The journal: the main one, which is a book with a scene of its own (SPJWidget), and the older window (JournalPopup)
    // that Battlegrounds and new players have. A menu of what's in it, then each part read from the game's own data: its
    // quests and the special event (JournalScreen.Quests.cs), the rewards tracks (JournalScreen.Rewards.cs), the
    // achievements (JournalScreen.Achievements.cs), what came when several rewards were claimed at once
    // (JournalScreen.Collect.cs), and what only the book has (JournalScreen.Book.cs, .Story.cs and .Profile.cs).
    // MenuHooks.RegisterJournal drives it.
    internal partial class JournalScreen : IUiPopup
    {
        private static readonly JournalScreen s_instance = new JournalScreen();

        internal static JournalScreen Get() => s_instance;

        private Widget m_journal;
        private Global.RewardTrackType m_trackType;
        private UiMenu m_mainMenu;
        private object m_lastSection; // a tab, or the number of a story in the book

        // What's being read: what the keys do there, its help, and where you are in it, to be said once more after a
        // scene that played over it
        private Action m_keys;
        private Func<string> m_help;
        private Action m_again;

        internal void OnJournalOpened(Widget journal, Global.RewardTrackType trackType)
        {
            m_journal = journal;
            m_trackType = trackType;
            m_lastSection = null;
            Ui.ShowUI(this);
            ReadJournal();
        }

        internal void OnJournalClosed()
        {
            Read(null, null);
            m_mainMenu = null;
            m_journal = null;
            m_inBook = false;
            Ui.CloseWithGame(this);
        }

        private void StopCollecting()
        {
            m_collector?.GiveBack();
            m_collector = null;
        }

        public void HandlePopupInput() => m_keys?.Invoke();

        public string GetPopupHelp() => m_help?.Invoke() ?? "";

        // Every part of the journal starts here: what was being read before ends
        private void Read(Action keys, Func<string> help)
        {
            m_quests = null;
            m_questMenu = null;
            m_questSource = null;
            m_noQuestsLeft = null;
            m_otherQuests = null;
            m_claimStartedAt = null;
            m_claimedFrom = null;
            StopCollecting();
            m_keys = keys;
            m_help = help;
            m_again = null;
        }

        private void Read(UiMenu menu, bool withName = true)
        {
            Read(() => menu.HandlePopupInput(), menu.GetHelp);
            m_again = menu.ReadCurrentOption;
            menu.StartReading(withName);
        }

        private void Read<T>(UiList<T> list, Action back) where T : UiItem
        {
            list.SetGoBackAction(back);
            Read(() => list.HandlePopupInput(), () => list.GetHelp(hasBackButton: true));
            list.StartReading();
        }

        // ---- What's in it

        internal void ReadJournal()
        {
            m_mainMenu = new UiMenu(this, Words.Get(WordKey.GLOBAL_JOURNAL), () => GameUi.Send(m_journal, "HIDE"));
            switch (m_trackType)
            {
                case Global.RewardTrackType.BATTLEGROUNDS:
                    AddBattlegroundsParts();
                    break;
                case Global.RewardTrackType.APPRENTICE:
                    AddApprenticeParts();
                    break;
                default:
                    if (m_inBook)
                    {
                        AddBookParts();
                    }
                    else
                    {
                        AddParts();
                    }
                    break;
            }
            Read(m_mainMenu);
        }

        private void AddParts()
        {
            if (SpecialEventManager.Get().GetCurrentSpecialEvent() != null)
            {
                AddTab("GLUE_PROGRESSION_EVENT_TAB_TITLE", JournalTab.Event, EventNews());
            }
            AddTab("GLUE_PROGRESSION_QUESTS_TITLE", JournalTab.Quest);
            AddRewards();
            AddAchievements();
        }

        private void AddRewards() => AddSection(Marked("GLUE_PROGRESSION_REWARDS_TITLE", ToClaim(RewardTrackManager.Get().GetRewardTrack(m_trackType))), JournalTab.Reward, () => ReadRewardsTrack(ofEvent: false));

        private void AddAchievements() => AddTab("GLUE_PROGRESSION_ACHIEVEMENTS_TITLE", JournalTab.Achievment, ToClaim(AchievementManager.Get().Categories?.Stats?.Unclaimed ?? 0));

        // ---- What's new in a part, after its name: the marks on the game's tabs

        private static string Marked(string title, string news)
        {
            title = GameStrings.Get(title);
            return news == null ? title : WithNews(title, news);
        }

        private static string WithNews(string title, string news) => Text.Get("ACCESSIBILITY_REWRITE_JOURNAL_NEWS", "{0}, {1}", title, news);

        private static string ToClaim(int count) => count <= 0 ? null : Text.Get("ACCESSIBILITY_REWRITE_JOURNAL_TO_CLAIM", "{0} to claim", count);

        // (as many as its "Claim rewards" will say)
        private static string ToClaim(Hearthstone.Progression.RewardTrack track) => track?.TrackDataModel?.Unclaimed > 0 ? ToClaim(TrackReward.On(track).Count(reward => reward.CanBeClaimed)) : null;

        private static string EventNews()
        {
            var now = EventState();
            return now.EventActive && now.EventIsNew ? Text.Get("ACCESSIBILITY_REWRITE_JOURNAL_NEW", "new") : ToClaim(RewardTrackManager.Get().GetCurrentEventRewardTrack());
        }

        private void AddBattlegroundsParts()
        {
            AddTab("GLUE_PROGRESSION_QUESTS_TITLE", JournalTab.Quest);
            if (RewardTrackManager.Get().GetRewardTrack(m_trackType)?.IsValid == true)
            {
                AddSection(Marked("GLUE_BACON_SEASONREWARDS_TITLE", ToClaim(RewardTrackManager.Get().GetRewardTrack(m_trackType))), JournalTab.Reward, () =>
                {
                    if (Tab()?.TabIndex != (int)JournalTab.Reward)
                    {
                        SwitchTo(JournalTab.Reward);
                    }
                    ReadRewardsTrack(ofEvent: false);
                });
            }
        }

        // A new player's journal: the tavern guide once its first reward is claimed, or the quests once it's finished
        private void AddApprenticeParts()
        {
            if (CanSeeTavernGuide())
            {
                AddTab("GLUE_PROGRESSION_TAVERN_GUIDE_TITLE", JournalTab.TavernGuide);
            }
            else if (GameSaveDataManager.Get().GetSubkeyValue(GameSaveKeyId.PLAYER_FLAGS, GameSaveKeySubkeyId.PLAYER_FLAGS_HAS_COMPLETED_TAVERN_GUIDE, out long completed) && completed == 1)
            {
                AddTab("GLUE_PROGRESSION_QUESTS_TITLE", JournalTab.Quest);
            }
            AddRewards();
        }

        private static bool CanSeeTavernGuide()
        {
            var tracks = RewardTrackManager.Get();
            return tracks.GetApprenticeTrackLevel() <= 2 ? !tracks.HasAnyUnclaimedApprenticeRewards() : TavernGuideManager.Get().IsTavernGuideActive();
        }

        // ---- The game's tabs

        // The events a tab's button sends (JournalPopup's layout): its page, then the title with the button marked as
        // chosen
        private static readonly Dictionary<JournalTab, string[]> s_tabEvents = new Dictionary<JournalTab, string[]>
        {
            { JournalTab.Event, new[] { "EVENT_SELECTED", "SET_EVENT_TITLE" } },
            { JournalTab.Quest, new[] { "QUEST_SELECTED", "SET_QUESTS_TITLE" } },
            { JournalTab.Reward, new[] { "REWARD_SELECTED", "SET_REWARDS_TITLE" } },
            { JournalTab.Achievment, new[] { "ACHIEVEMENT_SELECTED", "SET_ACHIEVEMENTS_TITLE" } },
            { JournalTab.TavernGuide, new[] { "TAVERN_GUIDE_SELECTED", "SET_TAVERN_GUIDE_TITLE" } },
        };

        private JournalMetaDataModel Tab() => m_journal != null ? m_journal.GetDataModel<JournalMetaDataModel>() : null;

        // Return to the same section even when an event appearing or ending moves it.
        private void AddSection(string name, object section, Action open)
        {
            if (section.Equals(m_lastSection))
            {
                m_mainMenu.SetIndex(m_mainMenu.GetNumItems());
            }
            m_mainMenu.AddOption(name, () =>
            {
                m_lastSection = section;
                m_tabAsked = null;
                BookPages.Stop(); // (so that it doesn't turn away from what's opened now)
                open();
            });
        }

        private void AddTab(string title, JournalTab tab, string news = null)
        {
            AddSection(Marked(title, news), tab, () =>
            {
                var now = Tab();
                if (m_inBook)
                {
                    AskForTab(tab);
                }
                else if (now != null && now.TabIndex == (int)tab)
                {
                    OnTabShown(now);
                }
                else
                {
                    SwitchTo(tab); // OnTabShown when it's there
                }
            });
        }

        private void SwitchTo(JournalTab tab)
        {
            foreach (var name in (m_inBook ? s_bookTabEvents : s_tabEvents)[tab])
            {
                GameUi.Send(m_journal, name);
            }
        }

        internal void OnTabShown(JournalMetaDataModel tab)
        {
            // (the book opens a tab by itself, the one of last time, while its menu is being read)
            if (m_journal == null || tab == null || (m_inBook && m_tabAsked != (JournalTab)tab.TabIndex))
            {
                return;
            }
            ReadTab((JournalTab)tab.TabIndex);
        }

        private void ReadTab(JournalTab tab)
        {
            m_tabAsked = null;
            ModLog.Detail($"journal: {tab} tab shown");
            switch (tab)
            {
                case JournalTab.Event:
                    ReadEvent();
                    break;
                case JournalTab.Quest:
                    ReadQuestLog();
                    break;
                case JournalTab.Achievment:
                    ReadAchievementCategories();
                    break;
                case JournalTab.TavernGuide:
                    TavernGuidePopup.Open();
                    break;
            }
        }
    }
}
