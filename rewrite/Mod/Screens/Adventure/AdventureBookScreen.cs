using System.Collections.Generic;
using Assets;
using Hearthstone.DataModels;
using HearthstoneAccess.Core;
using PegasusShared;

namespace HearthstoneAccess
{
    // Book adventures (Book of Heroes and the like, AdventureBookPageDisplay): the missions of the chapter that's open
    // and, in the adventures that have a map, its chapters. Driven by the adv-book-* hooks (AdventureHooks.cs).
    internal sealed class AdventureBookScreen : IUiScreen
    {
        private static readonly AdventureBookScreen s_instance = new AdventureBookScreen();

        internal static AdventureBookScreen Get() => s_instance;

        // One of the two, for the page that's open
        private HorizontalMenu<UiTextLines> m_missions;
        private UiMenu m_unlock;
        private AdventureDbId m_lastBook;
        private int m_lastChapter = -1;
        private HorizontalMenu<UiTextLines> m_chapters;

        // ---- The map

        internal void OnMapShown(AdventureBookPageDisplay page)
        {
            if (m_chapters != null && Ui.IsCurrentScreen(this))
            {
                return; // open already: the game goes through the newly unlocked chapters one by one
            }
            m_missions = null;
            m_unlock = null;
            m_chapters = new HorizontalMenu<UiTextLines>(this, Words.Get(WordKey.SCREEN_ADVENTURE_SCREEN_CHOOSE_CHAPTER_TITLE), () => Navigation.GoBack());
            var open = page.Field<AdventureBookPageDisplay.FlipToChapterCallback>("m_flipToChapterCallback");
            foreach (var chapter in DataOf(page).AllChaptersData)
            {
                var lines = new List<string> { chapter.Name + ", " + StateName(chapter.ChapterState == AdventureChapterState.LOCKED, chapter.ChapterState == AdventureChapterState.COMPLETED) };
                CardWords.AddLineIfExists(chapter.Description, lines);
                CardWords.AddLineIfExists(LockedReason(chapter), lines);
                int number = chapter.ChapterNumber;
                if (m_lastBook == AdventureConfig.Get().GetSelectedAdventure() && number == m_lastChapter)
                    m_chapters.SetIndex(m_chapters.GetNumItems());
                m_chapters.AddOption(new UiTextLines(this, lines), () => open(number));
            }
            Ui.ReadScreen(this);
        }

        internal static AdventureBookPageDataModel DataOf(AdventureBookPageDisplay page) => page.Field<AdventureBookPageDataModel>("m_pageDataModel");

        private static string StateName(bool locked, bool completed)
        {
            return Words.Get(locked ? WordKey.SCREEN_ADVENTURE_SCREEN_MISSION_LOCKED : completed ? WordKey.SCREEN_ADVENTURE_SCREEN_MISSION_COMPLETED : WordKey.SCREEN_ADVENTURE_SCREEN_MISSION_AVAILABLE);
        }

        // ---- A chapter

        internal void OnChapterShown(AdventureBookPageDisplay page)
        {
            m_chapters = null;
            m_unlock = null;
            var chapter = DataOf(page).ChapterData;
            m_lastBook = AdventureConfig.Get().GetSelectedAdventure();
            m_lastChapter = chapter.ChapterNumber;
            string title = SpokenText.CombineSentences(chapter.Name ?? "", Words.Get(WordKey.SCREEN_ADVENTURE_SCREEN_CHOOSE_MISSION_TITLE));
            m_missions = new HorizontalMenu<UiTextLines>(this, title, () => Navigation.GoBack());
            int number = 1;
            foreach (var mission in chapter.Missions)
            {
                bool locked = mission.MissionState == AdventureMissionState.LOCKED;
                bool completed = mission.MissionState == AdventureMissionState.COMPLETED;
                string state = StateName(locked, completed);
                var scenario = mission.ScenarioId;
                var heading = Words.Format(WordKey.SCREEN_ADVENTURE_SCREEN_CHOOSE_MISSION_OPTION, number++, state);
                var lines = AdventureDetails.Mission(this, heading, GameDbf.Scenario.GetRecord((int)scenario), !locked, false);
                if (locked) CardWords.AddLineIfExists(LockedReason(chapter), lines);
                if (!completed)
                {
                    AdventureDetails.Reward(lines, RewardModelItem.Names(this, mission.Rewards));
                    if (chapter.Missions.Count == 1) AdventureDetails.Reward(lines, RewardModelItem.Names(this, chapter.CompletionRewards));
                }
                m_missions.AddOption(new UiTextLines(this, lines), () =>
                {
                    if (mission.MissionState == AdventureMissionState.LOCKED)
                    {
                        Ui.Output(this, LockedReason(chapter) ?? Words.Get(WordKey.SCREEN_ADVENTURE_SCREEN_PLAYING_MISSION_LOCKED));
                    }
                    else
                    {
                        GameUi.PressOnce(this, () => Play(scenario));
                    }
                });
            }
            AddAnomalyMode((WingDbId)chapter.WingId);
            if (OffersUnlock(chapter))
            {
                m_missions.AddOption(new UiTextLines(this, GameStrings.Get("GLUE_ADVENTURE_UNLOCK")), () => OfferUnlock(page, chapter));
            }
            Ui.ReadScreen(this);
        }

        private static string LockedReason(AdventureChapterDataModel chapter)
        {
            if (chapter.TimeLocked && !string.IsNullOrWhiteSpace(chapter.TimeLockInfoMessage)) return chapter.TimeLockInfoMessage;
            if (chapter.ChapterState != AdventureChapterState.LOCKED) return null;
            if (AdventureConfig.Get().GetSelectedMode() == AdventureModeDbId.DUNGEON_CRAWL_HEROIC)
                return GameStrings.Get("GLUE_ADVENTURE_STORYMODE_DUNGEONCRAWL_HEROICMODE_LOCKED");
            if (chapter.PlayerOwnsChapter) return null;
            return chapter.IsPreviousChapterOwned ? Text.Get("ACCESSIBILITY_REWRITE_BOOK_CHAPTER_MISSING", "You don't own this chapter")
                : GameStrings.Get("GLUE_ADVENTURE_STORYMODE_UNLOCK_PREVIOUSCHAPTER");
        }

        private static bool OffersUnlock(AdventureChapterDataModel chapter)
        {
            var config = AdventureConfig.Get();
            if (chapter.PlayerOwnsChapter || chapter.TimeLocked || config.ShouldSeeFirstTimeFlow ||
                GameUtils.IsModeHeroic(config.GetSelectedMode())) return false;
            var wing = GameDbf.Wing.GetRecord(chapter.WingId);
            if (wing == null || wing.PmtProductIdForSingleWingPurchase <= 0) return false;
            if (!chapter.IsPreviousChapterOwned && config.GetSelectedAdventure() != AdventureDbId.DRAGONS) return false;
            return chapter.AvailableForPurchase || wing.PmtProductIdForThisAndRestOfAdventure > 0;
        }

        // Only opens the game's store window. Its own price and confirmation screens follow.
        private void OfferUnlock(AdventureBookPageDisplay page, AdventureChapterDataModel chapter)
        {
            if (!OffersUnlock(chapter)) return;
            void OpenStore(bool book)
            {
                m_unlock = null;
                if (page == null || DataOf(page)?.ChapterData != chapter || !OffersUnlock(chapter)) return;
                if (!book && !chapter.AvailableForPurchase) return;
                GameUi.PressOnce(this, () => Reflect.Call(page, "OnBookStoreChosenEvent", book ? "book_selected" : "chapter_selected"));
            }
            if (GameDbf.Wing.GetRecord(chapter.WingId).PmtProductIdForThisAndRestOfAdventure == 0)
            {
                OpenStore(false);
                return;
            }
            m_unlock = new UiMenu(this, GameStrings.Get("GLUE_ADVENTURE_UNLOCK"), () =>
            {
                m_unlock = null;
                m_missions.ReadCurrentOption();
            });
            if (chapter.AvailableForPurchase)
                m_unlock.AddOption(Text.Get("ACCESSIBILITY_REWRITE_BOOK_UNLOCK_ONE", "Unlock this chapter"), () => OpenStore(false));
            m_unlock.AddOption(Text.Get("ACCESSIBILITY_REWRITE_BOOK_UNLOCK_REST", "Unlock the remaining chapters"), () => OpenStore(true));
            m_unlock.StartReading();
        }

        // The Dalaran Heist's and the Tombs of Terror's Anomaly Mode, a switch beside the Play button
        // (AdventureLocationSelectBook.AnomalyModeButtonRelease), with the game's words. It's on for the run started
        // from this page; the game turns it off when the page turns. The run's deck list then has the anomaly's card.
        private void AddAnomalyMode(WingDbId wing)
        {
            var config = AdventureConfig.Get();
            var adventure = config.GetSelectedAdventure();
            var mode = config.GetSelectedMode();
            if ((GameUtils.GetAdventureDataRecord((int)adventure, (int)mode)?.AnomalyModeDefaultCardId ?? 0) == 0)
            {
                return;
            }
            string name = GameStrings.Get("GLUE_ADVENTURE_DUNGEON_CRAWL_ANOMALY_MODE_BUTTON_TOOLTIP_HEADER");
            string Label() => $"{Words.Format(WordKey.OPTIONS_MENU_CHECKBOX_LABEL, name)} {Words.Get(config.AnomalyModeActivated ? WordKey.OPTIONS_MENU_CHECKBOX_CHECKED : WordKey.OPTIONS_MENU_CHECKBOX_NOT_CHECKED)}";
            var line = new List<string> { Label() };
            m_missions.AddOption(new UiTextLines(this, line), () =>
            {
                // What its tooltip says when it can't be turned on
                if (!AdventureUtils.IsAnomalyModeAllowed(wing))
                {
                    Ui.Output(this, SpokenText.CombineSentences(GameStrings.Get("GLUE_ADVENTURE_DUNGEON_CRAWL_ANOMALY_MODE_BUTTON_LOCKED_TOOLTIP_HEADER"), GameStrings.Get("GLUE_ADVENTURE_DUNGEON_CRAWL_ANOMALY_MODE_UNAVAILABLE_TOOLTIP_BODY")));
                    return;
                }
                if (AdventureUtils.IsAnomalyModeLocked(adventure, mode))
                {
                    Ui.Output(this, SpokenText.CombineSentences(GameStrings.Get("GLUE_ADVENTURE_DUNGEON_CRAWL_ANOMALY_MODE_BUTTON_LOCKED_TOOLTIP_HEADER"), GameStrings.Get("GLUE_ADVENTURE_DUNGEON_CRAWL_ANOMALY_MODE_BUTTON_LOCKED_TOOLTIP_BODY")));
                    return;
                }
                config.AnomalyModeActivated = !config.AnomalyModeActivated;
                line[0] = Label();
                ModLog.Detail("anomaly mode " + (config.AnomalyModeActivated ? "on" : "off"));
                m_missions.ReadCurrentOption();
                if (config.AnomalyModeActivated)
                {
                    Ui.Output(this, GameStrings.Get("GLUE_ADVENTURE_DUNGEON_CRAWL_ANOMALY_MODE_PANEL_DESCRIPTION"));
                }
            });
        }

        // What the mission screen's own Play button does: to the deck or hero choice where the mission needs one, or
        // straight into the game
        private static void Play(ScenarioDbId mission)
        {
            ModLog.Detail("playing mission " + mission);
            var config = AdventureConfig.Get();
            var boss = config.GetBossDef(mission);
            if (boss != null && boss.m_IntroLinePlayTime == AdventureBossDef.IntroLinePlayTime.MissionStart)
            {
                AdventureUtils.PlayMissionQuote(boss, NotificationManager.DEFAULT_CHARACTER_POS);
            }
            config.SetMission(mission);
            if (!AdventureConfig.DoesMissionRequireDeck(mission))
            {
                GameMgr.Get().FindGame(GameType.GT_VS_AI, FormatType.FT_WILD, (int)mission, 0, 0L, null, null, restoreSavedGameState: false, null, null, 0L);
                return;
            }
            bool heroFirst = !GameUtils.DoesAdventureModeUseDungeonCrawlFormat(config.GetSelectedMode()) || config.IsHeroSelectedBeforeDungeonCrawlScreenForSelectedAdventure();
            config.ChangeSubScene(heroFirst ? config.SubSceneForPickingHeroForCurrentAdventure() : AdventureData.Adventuresubscene.DUNGEON_CRAWL);
        }

        // ---- Keys

        public void HandleInput()
        {
            if (m_unlock != null)
            {
                m_unlock.HandlePopupInput();
                return;
            }
            if (m_missions != null)
            {
                m_missions.HandlePopupInput();
            }
            else
            {
                m_chapters?.HandlePopupInput();
            }
        }

        public string GetHelp() => m_unlock?.GetHelp() ?? m_missions?.GetHelp() ?? m_chapters?.GetHelp() ?? "";

        public void OnGainedFocus()
        {
            if (m_unlock != null)
            {
                m_unlock.StartReading();
                return;
            }
            if (m_missions != null)
            {
                m_missions.StartReading();
            }
            else
            {
                m_chapters?.StartReading();
            }
        }
    }
}
