using System.Collections.Generic;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // After the quests: how many more there are, and what that means
    internal sealed class BankedQuestsItem : QuestItem
    {
        private readonly string m_count;

        internal BankedQuestsItem(IUiComponent parent, string count) : base(parent, new QuestDataModel())
        {
            m_count = count;
        }

        internal override List<string> GetLines() => new List<string> { m_count, GameStrings.Get("GLUE_PROGRESSION_BANKED_QUEST_INFO_BODY") };
    }

    // One of the reward track's quests: its name, what it gives, what to do and how far it is. In the journal it can
    // also be rerolled (R) and abandoned (A), and some go to where they're played (Enter has all three).
    internal class QuestItem : UiItem
    {
        private readonly bool m_inJournal;

        internal QuestDataModel Quest { get; }

        internal QuestItem(IUiComponent parent, QuestDataModel quest, bool inJournal = false) : base(parent)
        {
            Quest = quest;
            m_inJournal = inJournal;
        }

        internal override List<string> GetLines()
        {
            if (Quest.DisplayMode == QuestManager.QuestDisplayMode.NextQuestTime)
            {
                return new List<string> { Quest.TimeUntilNextQuest };
            }

            var ret = new List<string>();
            if (!string.IsNullOrEmpty(Quest.Name)) // most have none: what they give comes first
            {
                ret.Add(Quest.Name);
            }
            if (Quest.Status == QuestManager.QuestStatus.UNKNOWN && !string.IsNullOrEmpty(Quest.TimeUntilNextQuest))
            {
                ret.Add(SpokenText.CombineSentences(GameStrings.Get("GLUE_QUEST_UPCOMING_HEADER"), Quest.TimeUntilNextQuest));
            }
            CardWords.AddLineIfExists(GetRewards(), ret);
            ret.Add(Quest.Description);
            CardWords.AddLineIfExists(GetProgress(Quest), ret);
            if (CanAbandon)
            {
                ret.Add(Words.Format(WordKey.UI_QUEST_LOG_ABANDON_QUEST, KeyBinding.ABANDON_QUEST));
            }
            if (CanReroll)
            {
                ret.Add(Words.Format(WordKey.UI_QUEST_LOG_REROLL_QUEST, KeyBinding.REROLL_QUEST));
            }
            return ret;
        }

        internal bool CanAbandon => m_inJournal && JournalQuests.CanAbandon(Quest);

        internal bool CanReroll => m_inJournal && JournalQuests.RerollsLeft(Quest) > 0;

        // Where it's played, if it has a button that goes there
        internal string Place => m_inJournal ? JournalQuests.PlaceOf(Quest) : null;

        // (Nothing for one that's still to come)
        internal void SayNoRerolls()
        {
            if (Quest.Status == QuestManager.QuestStatus.ACTIVE || Quest.Status == QuestManager.QuestStatus.NEW)
            {
                Ui.Output(m_parent, Text.Get("ACCESSIBILITY_REWRITE_QUESTS_NO_REROLLS", "No rerolls left for this quest"));
            }
        }

        internal override bool HandlePopupInput()
        {
            if (base.HandlePopupInput())
            {
                return true;
            }
            if (KeyBinding.REROLL_QUEST.IsPressed() && m_inJournal)
            {
                if (CanReroll)
                {
                    JournalQuests.Reroll(Quest);
                }
                else
                {
                    SayNoRerolls();
                }
                return true;
            }
            if (KeyBinding.ABANDON_QUEST.IsPressed() && CanAbandon)
            {
                JournalQuests.Abandon(Quest);
                return true;
            }
            return false;
        }

        // Experience for most, anything else for some
        private string GetRewards()
        {
            if (Quest.RewardTrackXp > 0)
            {
                return Words.Format(WordKey.UI_QUEST_NO_NAME_XP_ONLY, JournalQuests.Xp(Quest));
            }
            var rewards = Quest.Rewards;
            if (rewards == null)
            {
                return "";
            }
            if (!string.IsNullOrEmpty(rewards.Description))
            {
                return Words.Format(WordKey.UI_QUEST_REWARD_DESCRIPTION, rewards.Description);
            }
            var names = new List<string>();
            foreach (var reward in rewards.Items)
            {
                names.Add(new RewardModelItem(m_parent, reward).GetLine(0));
            }
            var all = SpokenText.HumanizeList(names);
            return rewards.ChooseOne ? Words.Format(WordKey.UI_QUEST_REWARD_CHOOSE_ONE_DESCRIPTION, all) : all;
        }

        internal static string GetProgress(QuestDataModel quest)
        {
            return quest.Quota == 0 ? "" : Words.Format(WordKey.TOAST_QUEST_PROGRESS_TOAST_PROGRESS, quest.Progress, quest.Quota);
        }
    }
}
