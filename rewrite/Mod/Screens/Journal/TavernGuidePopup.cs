using System;
using System.Linq;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The journal's tavern guide, for new players: its chapters, the quest sets in each, and a set's quests. Enter on a
    // finished set claims its reward. Before the first chapter there's only the innkeeper's first lesson.
    internal class TavernGuidePopup : IUiPopup
    {
        private static TavernGuidePopup s_open;

        private readonly TavernGuideTabDisplay m_page;
        private Action m_keys;
        private Func<string> m_help;

        private TavernGuidePopup(TavernGuideTabDisplay page)
        {
            m_page = page;
        }

        // The game makes a new one when what's in it changes
        private TavernGuideDataModel Guide => m_page.Field<TavernGuideDataModel>("m_tavernGuideDatamodel");

        internal static void Open()
        {
            Close();
            s_open = new TavernGuidePopup(Live.Newest<TavernGuideTabDisplay>());
            if (s_open.Guide == null)
            {
                ModLog.Error("the tavern guide's page isn't there");
            }
            else if (TavernGuideManager.Get().CanShowAllQuestSets())
            {
                Ui.ShowUI(s_open);
                s_open.ReadChapters();
            }
            else if (RewardTrackManager.Get().GetApprenticeTrackLevel() == 1)
            {
                Ui.ShowUI(s_open);
                s_open.ReadFirstLesson();
            }
            else
            {
                ModLog.Error("the tavern guide has nothing to show yet");
            }
        }

        internal static void Close()
        {
            if (s_open != null)
            {
                Ui.CloseWithGame(s_open);
                s_open = null;
            }
        }

        public void HandlePopupInput() => m_keys?.Invoke();

        public string GetPopupHelp() => m_help?.Invoke() ?? "";

        private void Read(UiMenu menu)
        {
            m_keys = () => menu.HandlePopupInput();
            m_help = menu.GetHelp;
            menu.StartReading();
        }

        private void ReadChapters()
        {
            var menu = new UiMenu(this, "", () =>
            {
                Close();
                JournalScreen.Get().ReadJournal();
            });
            var chapters = Guide.TavernGuideQuestSetCategories;
            for (int i = 0; i < chapters.Count; i++)
            {
                int chapter = i;
                menu.AddOption(chapters[i].Title, () => ReadChapter(chapter));
            }
            Read(menu);
        }

        private void ReadChapter(int chapter)
        {
            Guide.SelectedCategoryIndex = chapter;
            Guide.IsOpening = false;
            var menu = new UiMenu(this, "", ReadChapters);
            for (int i = chapter == 0 ? 1 : 0; i < Set(chapter).Count; i++) // the very first set is the first lesson
            {
                int set = i;
                menu.AddOption(() => Described(Set(chapter)[set]), () => ReadSet(chapter, set));
            }
            Read(menu);
        }

        private Hearthstone.UI.DataModelList<TavernGuideQuestSetDataModel> Set(int chapter) => Guide.TavernGuideQuestSetCategories[chapter].TavernGuideQuestSets;

        private static string Described(TavernGuideQuestSetDataModel set)
        {
            return (CanClaim(set) ? Words.Get(WordKey.TAVERN_GUIDE_CLAIM_REWARD) + " " : "")
                + Words.Format(WordKey.TAVERN_GUIDE_QUEST_SET_LABEL, set.Title, set.Description);
        }

        private static bool CanClaim(TavernGuideQuestSetDataModel set)
        {
            return set.CompletionAchievement != null && set.CompletionAchievement.Status == AchievementManager.AchievementStatus.COMPLETED;
        }

        private void ReadSet(int chapter, int index)
        {
            Guide.SelectedQuestSetIndex = index;
            Guide.IsOpening = false;
            var set = Set(chapter)[index];
            if (CanClaim(set))
            {
                AchievementManager.Get().ClaimAchievementReward(set.CompletionAchievement.ID);
                return;
            }
            var quests = new UiList<TavernGuideQuestItem>(this, set.Quests.Select(quest => new TavernGuideQuestItem(this, quest)).ToList());
            quests.SetGoBackAction(() => ReadChapter(chapter));
            m_keys = () => quests.HandlePopupInput();
            m_help = () => quests.GetHelp(true);
            quests.StartReading();
        }

        private void ReadFirstLesson()
        {
            m_keys = () =>
            {
                if (KeyBinding.CONFIRM.IsPressed())
                {
                    Start(Set(0)[0].Quests[0]);
                }
            };
            m_help = () => Words.Format(WordKey.PRESS_KEY_TO_START, KeyBinding.CONFIRM);
            Ui.Output(this, GameStrings.Get("GLUE_PROGRESSION_APPRENTICE_TUTORIALS_INNKEEEPER_LEARN_ROPES"));
            Ui.Output(this, GetPopupHelp());
        }

        // As the game's own button does it (TavernGuideInnerTray)
        private static void Start(TavernGuideQuestDataModel quest)
        {
            string link = quest.Quest.DeepLink;
            if (!string.IsNullOrEmpty(link))
            {
                QuestPlaces.Go(s_open, link, () => DeepLinkManager.ExecuteDeepLink(QuestPlaces.Parts(link), DeepLinkManager.DeepLinkSource.TAVERN_GUIDE, quest.ID));
            }
        }
    }
}
