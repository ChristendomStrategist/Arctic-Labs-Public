using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using Hearthstone.UI;
using HearthstoneAccess.Core;
using UnityEngine;

namespace HearthstoneAccess
{
    // Several rewards claimed with one key (a rewards track's, the achievements'), then what came as one list: Left and
    // Right go through it, Up and Down read one, and Enter or Backspace goes back to where they were claimed.
    internal partial class JournalScreen
    {
        private const float ProgressEvery = 4f; // seconds without a word would sound as if it had stopped

        private RewardCollector m_collector; // while they're being claimed

        private void Collect(string saying, RewardCollector collector, Func<List<RewardScrollDataModel>, List<UiItem>> read, Action back)
        {
            float saidAt = Time.realtimeSinceStartup;
            Ui.Output(this, saying);
            Read(() =>
            {
                if (KeyBinding.BACK.IsPressed())
                {
                    collector.Stop();
                }
                if (collector.IsDone())
                {
                    ReadCollected(collector, read, back);
                }
                else if (Time.realtimeSinceStartup - saidAt > ProgressEvery)
                {
                    saidAt = Time.realtimeSinceStartup;
                    Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_REWARDS_CLAIMED_SO_FAR", "{0} of {1}", collector.Claimed, collector.Count));
                }
            }, () => Text.Get("ACCESSIBILITY_REWRITE_REWARDS_CLAIMING_HELP", "Your rewards are being claimed. Press {0} to stop", KeyBinding.BACK));
            m_collector = collector;
        }

        private void ReadCollected(RewardCollector collector, Func<List<RewardScrollDataModel>, List<UiItem>> read, Action back)
        {
            var rewards = new UiList<UiItem>(this, read(collector.Finish()));
            Action leave = () =>
            {
                if (collector.Failed)
                {
                    Ui.Output(this, NotAnswered);
                }
                back();
            };
            if (rewards.Count == 0)
            {
                leave();
                return;
            }
            Read(() =>
            {
                if (KeyBinding.CONFIRM.IsPressed() || KeyBinding.BACK.IsPressed())
                {
                    leave();
                }
                else
                {
                    rewards.HandlePopupInput();
                }
            }, () => SpokenText.CombineSentences(Words.Get(WordKey.UI_REWARD_SCROLL_HELP), Sayings.PRESS_ENTER_TO_CONTINUE));
            Ui.Output(this, CommonWords.UI_REWARDS_TITLE);
            rewards.StartReading();
        }

        // One item for each reward, with what it was for (the scroll's title: "Level 5 Reward!") as its last line. Gold
        // and the like is added up, and then it's for nothing in particular.
        private List<UiItem> Items(List<RewardScrollDataModel> scrolls)
        {
            var from = new Dictionary<RewardItemDataModel, RewardScrollDataModel>();
            foreach (var scroll in scrolls)
            {
                foreach (var reward in scroll.RewardList.Items)
                {
                    from[reward] = scroll;
                }
            }
            return Together(scrolls.SelectMany(scroll => scroll.RewardList.Items)).ConvertAll(reward =>
            {
                from.TryGetValue(reward, out var scroll); // none when it's a sum
                var lines = new List<string>(RewardModelItem.Named(this, reward, scroll?.RewardList.Items.Count == 1 ? scroll.Description : null).GetLines());
                CardWords.AddLineIfExists(scroll?.DisplayName, lines);
                return (UiItem)new UiTextLines(this, lines);
            });
        }

        // The rewards with the amounts of the same thing (gold, packs of one kind, a card twice) as one
        internal static List<RewardItemDataModel> Together(IEnumerable<RewardItemDataModel> rewards)
        {
            var together = new List<RewardItemDataModel>();
            foreach (var reward in rewards)
            {
                int same = together.FindIndex(other => AddUp(other, reward));
                if (same < 0)
                {
                    together.Add(reward);
                    continue;
                }
                var sum = together[same].CloneDataModel();
                sum.Quantity += reward.Quantity;
                together[same] = sum;
            }
            return together;
        }

        private static bool AddUp(RewardItemDataModel a, RewardItemDataModel b)
        {
            if (a.ItemType != b.ItemType)
            {
                return false;
            }
            switch (a.ItemType)
            {
                case RewardItemType.GOLD:
                case RewardItemType.DUST:
                case RewardItemType.ARENA_TICKET:
                case RewardItemType.TAVERN_BRAWL_TICKET:
                case RewardItemType.CN_ARCANE_ORBS:
                case RewardItemType.CN_RUNESTONES:
                case RewardItemType.ROW_RUNESTONES:
                case RewardItemType.BATTLEGROUNDS_TOKEN:
                case RewardItemType.REWARD_TRACK_XP:
                    return true;
                case RewardItemType.BOOSTER:
                    return a.Booster?.Type == b.Booster?.Type;
                case RewardItemType.CARD:
                    return a.Card?.CardId == b.Card?.CardId && a.Card?.Premium == b.Card?.Premium && a.Card?.PremiumVariantId == b.Card?.PremiumVariantId;
                default:
                    return false;
            }
        }
    }
}
