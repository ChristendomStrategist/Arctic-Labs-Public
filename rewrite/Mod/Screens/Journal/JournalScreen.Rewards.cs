using System;
using System.Collections.Generic;
using System.Linq;
using Assets;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using HearthstoneAccess.Core;
using UnityEngine;

namespace HearthstoneAccess
{
    // The journal's rewards tracks (the season's, the Battlegrounds season's, a new player's and a special event's):
    // claiming their rewards, going through all of them, and how far the track is. Also the choice some rewards and
    // achievements give.
    internal partial class JournalScreen
    {
        private bool m_ofEvent; // the special event's track, not the journal's own

        // Set while the game hasn't answered a claim, with what's read again after it: the track's menu, or its reward
        private float? m_claimStartedAt;
        private Action m_claimedFrom;

        private Hearthstone.Progression.RewardTrack Track => m_ofEvent
            ? RewardTrackManager.Get().GetCurrentEventRewardTrack()
            : RewardTrackManager.Get().GetRewardTrack(m_trackType);

        private void ReadRewardsTrack(bool ofEvent)
        {
            m_ofEvent = ofEvent;
            Action back = ReadJournal;
            if (m_trackType == Global.RewardTrackType.BATTLEGROUNDS)
            {
                back = () => GameUi.Send(m_journal, "HIDE");
            }
            else if (ofEvent && SpecialEventManager.Get()?.GetEventDataModelForCurrentEvent() is SpecialEventDataModel details)
            {
                back = () => ReadEventMenu(details);
            }
            var menu = new UiMenu(this, "", back);
            menu.AddOption(() => Words.Format(WordKey.UI_REWARDS_TRACK_CLAIM_REWARDS, Unclaimed().Count), () => ClaimRewards(() => Read(menu)));
            menu.AddOption(Words.Get(WordKey.UI_REWARDS_TRACK_READ_LEVEL), ReadLevel);
            menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_REWARDS_TRACK_BROWSE", "Browse rewards"), () => BrowseRewards(() => Read(menu)));
            Read(menu);
        }

        private void ReadLevel()
        {
            var track = Track?.TrackDataModel;
            if (track == null)
            {
                return;
            }
            Ui.Output(this, track.Level.ToString());
            Ui.Output(this, Words.Format(WordKey.UI_REWARDS_TRACK_XP_PROGRESS, track.Xp, track.XpNeeded));
            if (m_ofEvent)
            {
                Ui.Output(this, GameStrings.Format("GLUE_PROGRESSION_EVENT_TAB_REWARD_POPUP_INCOMPLETE_LEVEL", track.TotalXp)); // (its rewards are priced in all of it)
            }
            if (track.XpBonusPercent > 0)
            {
                Ui.Output(this, GameStrings.Format("GLUE_PROGRESSION_REWARD_TRACK_XP_TOOLTIP_BOOST_BODY", track.XpBonusPercent));
            }
        }

        // ---- All of its rewards, one after another: Left and Right

        private void BrowseRewards(Action back)
        {
            var rewards = TrackReward.On(Track).ToList();
            var items = rewards.Where(reward => !reward.IsBonus).Select(reward => new TrackRewardItem(this, new List<TrackReward> { reward })).ToList();
            var bonus = rewards.FindAll(reward => reward.IsBonus);
            if (bonus.Count > 0)
            {
                items.Add(new TrackRewardItem(this, bonus));
            }
            var list = new UiList<TrackRewardItem>(this, items);
            list.SetGoBackAction(back);

            // It opens where the game's track does: at what can be claimed, or else at the next level
            int start = items.FindIndex(item => item.ToClaim().Count > 0);
            if (start < 0)
            {
                start = items.FindIndex(item => !item.IsReached);
            }
            ReadTrack(list, start < 0 ? items.Count - 1 : start);
        }

        private void ReadTrack(UiList<TrackRewardItem> list, int from)
        {
            int page = Math.Max(1, list.Count / 10);
            Read(() =>
            {
                if (KeyBinding.READ_NEXT_PAGE.IsPressed())
                {
                    list.ReadNextItem(page);
                }
                else if (KeyBinding.READ_PREV_PAGE.IsPressed())
                {
                    list.ReadNextItem(-page);
                }
                else if (KeyBinding.CONFIRM.IsPressed() && list.GetItemBeingRead() is TrackRewardItem item)
                {
                    ClaimFrom(item, () => ReadTrack(list, list.GetItemBeingReadIndex()));
                }
                else
                {
                    list.HandlePopupInput();
                }
            }, () => Text.Get("ACCESSIBILITY_REWRITE_REWARDS_TRACK_BROWSE_HELP", "Use the left and right arrow keys to go through the rewards. Press {0} or {1} to move faster. Use the up and down arrow keys to read one. Press {2} to claim it. Press {3} to go back",
                KeyBinding.READ_NEXT_PAGE, KeyBinding.READ_PREV_PAGE, KeyBinding.CONFIRM, KeyBinding.BACK));
            list.StartReadingFromIndex(from);
        }

        private void ClaimFrom(TrackRewardItem item, Action back)
        {
            var rewards = item.ToClaim();
            if (rewards.Count == 0)
            {
                Ui.Output(this, item.WhyNotNow());
            }
            else if (rewards.Count > 1)
            {
                Collect(rewards, back); // (the bonus levels')
            }
            else
            {
                Claim(rewards[0], back);
            }
        }

        // ---- Claiming

        // What can be claimed now, the lowest level first
        private List<TrackReward> Unclaimed() => TrackReward.On(Track).Where(reward => reward.CanBeClaimed).ToList();

        // All of them at once, but for the ones that are a choice, which are made one by one after it. A new player's
        // are claimed one by one too: the game goes on teaching them as each is closed.
        private void ClaimRewards(Action back)
        {
            var rewards = Unclaimed();
            var together = m_trackType == Global.RewardTrackType.APPRENTICE && !m_ofEvent ? new List<TrackReward>() : rewards.FindAll(reward => !reward.Rewards.ChooseOne);
            if (rewards.Count == 0)
            {
                Ui.Output(this, Words.Get(WordKey.UI_REWARDS_TRACK_CLAIM_REWARDS_NO_REWARDS));
            }
            else if (together.Count > 1)
            {
                Collect(together, back);
            }
            else
            {
                Claim(together.Count == 1 ? together[0] : rewards[0], back);
            }
        }

        private void Collect(List<TrackReward> rewards, Action back)
        {
            if (IsOffline())
            {
                return;
            }
            var claims = rewards.ConvertAll(reward => new RewardCollector.Claim { Ask = () => reward.Claim(), IsClaimed = () => reward.IsClaimed });
            Collect(Text.Get("ACCESSIBILITY_REWRITE_REWARDS_CLAIMING", "Claiming {0} |4(reward,rewards)", rewards.Count),
                new RewardCollector(RewardTrackManager.Get().GetRewardPresenter(), claims), Items, back);
        }

        private void Claim(TrackReward reward, Action back)
        {
            if (reward.Rewards.ChooseOne)
            {
                ReadChoices(reward.Rewards, chosen => Claim(reward, back, chosen.AssetId), back);
            }
            else
            {
                Claim(reward, back, 0);
            }
        }

        // The game answers with the reward itself, then OnRewardClaimed when that's closed. It can also refuse (a claim
        // is already under way, or the level isn't reached), or never answer: the track is read again then, not waited
        // for.
        private void Claim(TrackReward reward, Action back, int chosen)
        {
            if (IsOffline())
            {
                return;
            }
            if (!reward.Claim(chosen))
            {
                ReadClaimNotAnswered(back);
                return;
            }
            Read(WaitForClaim, null);
            m_claimStartedAt = Time.realtimeSinceStartup;
            m_claimedFrom = back;
        }

        // The game says so itself when something's claimed while it isn't connected
        private static bool IsOffline()
        {
            if (Network.IsLoggedIn())
            {
                return false;
            }
            ProgressUtils.ShowOfflinePopup();
            return true;
        }

        private void WaitForClaim()
        {
            float waited = Time.realtimeSinceStartup - m_claimStartedAt ?? 0f;
            if (waited > 3f && KeyContext.AnyKeyDown)
            {
                ModLog.Detail($"rewards track: no answer to the claim after {waited:0.0} s");
                ReadClaimNotAnswered(m_claimedFrom);
            }
        }

        private static string NotAnswered => Text.Get("ACCESSIBILITY_REWRITE_REWARDS_TRACK_CLAIM_NO_ANSWER", "The game didn't hand out that reward. Try claiming again.");

        private void ReadClaimNotAnswered(Action back)
        {
            Ui.Output(this, NotAnswered);
            back();
        }

        internal void OnRewardClaimed()
        {
            if (m_claimStartedAt != null)
            {
                m_claimedFrom();
            }
        }

        // ---- A choice of one reward. A deck's cards can be gone through before it's chosen.

        private static bool AreAll(RewardListDbfRecord rewards, RewardItem.RewardType type) => rewards.RewardItems.All(choice => choice.RewardType == type);

        internal static string ChoicePrompt(RewardListDbfRecord rewards)
        {
            return GameStrings.Get(AreAll(rewards, RewardItem.RewardType.HERO_SKIN) ? "GLUE_PROGRESSION_REWARD_TRACK_POPUP_SKIN_CHOICE_TITLE"
                : AreAll(rewards, RewardItem.RewardType.DECK) ? "GLUE_STORE_SELLABLEDECKS_CHOOSE_A_DECK" : "GAMEPLAY_CHOOSE_ONE");
        }

        private void ReadChoices(RewardListDbfRecord rewards, Action<RewardItemDataModel> choose, Action back)
        {
            Ui.Output(this, ChoicePrompt(rewards), true);

            // (A reward can be more than one item, but not in a choice)
            List<RewardItemDataModel> items;
            try
            {
                items = rewards.RewardItems.Select(choice => RewardFactory.CreateRewardItemDataModel(choice)?.FirstOrDefault()).ToList();
            }
            catch (NullReferenceException)
            {
                // As with a track preview, a missing cosmetic can prevent the game building the model.
                items = null;
            }
            if (items == null || items.Count == 0 || items.Any(item => item == null))
            {
                Ui.Output(this, Words.Get(WordKey.UI_REWARD_TYPE_UNKNOWN));
                back?.Invoke();
                return;
            }
            if (AreAll(rewards, RewardItem.RewardType.HERO_SKIN))
            {
                if (items.Any(item => GameDbf.RewardItem.GetRecord(item.AssetId)?.CardRecord == null))
                {
                    Ui.Output(this, Words.Get(WordKey.UI_REWARD_TYPE_UNKNOWN));
                    back?.Invoke();
                    return;
                }
                // The ones already in the collection can't be chosen, unless all of them are
                var missing = items.Where(item => !CollectionManager.Get().IsCardOwned(GameUtils.TranslateDbIdToCardId(GameDbf.RewardItem.GetRecord(item.AssetId).CardRecord.ID))).ToList();
                if (missing.Count > 0)
                {
                    items = missing;
                }
            }
            var choices = new UiList<RewardModelItem>(this, items.Select(item =>
                item.ItemType == RewardItemType.HERO_SKIN || item.ItemType == RewardItemType.DECK
                    ? new RewardModelItem(this, item, false) : RewardModelItem.Named(this, item)).ToList());
            choices.SetGoBackAction(back);
            ReadChoices(choices, choose, back != null);
        }

        private void ReadChoices(UiList<RewardModelItem> choices, Action<RewardItemDataModel> choose, bool canGoBack)
        {
            Read(() =>
            {
                if (!KeyBinding.CONFIRM.IsPressed())
                {
                    choices.HandlePopupInput();
                    return;
                }
                var chosen = choices.GetItemBeingRead().GetDataModel();
                if (chosen.ItemType == RewardItemType.DECK)
                {
                    var cards = Cards(chosen);
                    if (cards == null || cards.Count == 0)
                    {
                        Ui.Output(this, Words.Get(WordKey.UI_REWARD_TYPE_UNKNOWN));
                        return;
                    }
                    ReadDeck(cards, () => choose(chosen), () => ReadChoices(choices, choose, canGoBack));
                }
                else
                {
                    string name = choices.GetItemBeingRead().GetLine(0);
                    ConfirmSelection(null, name, () => choose(chosen), () => ReadChoices(choices, choose, canGoBack));
                }
            }, () => choices.GetHelp(canGoBack));
            choices.StartReading();
        }

        private UiList<DeckCardItem> Cards(RewardItemDataModel reward)
        {
            var record = GameDbf.DeckTemplate.GetRecord(reward.DeckTemplateId);
            var template = record == null ? null : CollectionManager.Get().GetTemplateDeck(record.DeckId);
            if (template == null)
            {
                return null;
            }
            var deck = new CollectionDeck();
            deck.FillFromTemplateDeck(template);
            return new UiList<DeckCardItem>(this, deck.GetSlots().Select(slot => new DeckCardItem(this, slot, false, deck)).ToList());
        }

        private void ReadDeck(UiList<DeckCardItem> cards, Action choose, Action back)
        {
            Read(() =>
            {
                if (KeyBinding.CONFIRM.IsPressed())
                {
                    ConfirmDeck(choose, () => ReadDeck(cards, choose, back));
                }
                else if (KeyBinding.BACK.IsPressed())
                {
                    back();
                }
                else
                {
                    cards.HandlePopupInput();
                }
            }, () => Words.Format(WordKey.UI_REWARDS_TRACK_BROWSE_DECK_HELP, KeyBinding.CONFIRM, KeyBinding.BACK));
            cards.StartReading();
        }

        private void ConfirmDeck(Action choose, Action back)
        {
            AskForChoice(Words.Format(WordKey.UI_REWARDS_TRACK_DECK_CHOICE_CONFIRMATION_PROMPT, KeyBinding.CONFIRM, KeyBinding.BACK), choose, back);
        }

        private void ConfirmSelection(string prompt, string name, Action choose, Action back)
        {
            string question = string.IsNullOrWhiteSpace(prompt)
                ? GameStrings.Format("GLUE_PROGRESSION_REWARD_TRACK_POPUP_GENERIC_CHOICE_CONFIRMATION_TEXT", name) : prompt;
            AskForChoice(SpokenText.CombineSentences(question.Replace(" ?", "?"), Text.Get("ACCESSIBILITY_REWRITE_JOURNAL_CONFIRM_KEYS",
                "Press {0} to choose or {1} to go back", KeyBinding.CONFIRM, KeyBinding.BACK)), choose, back);
        }

        private void AskForChoice(string question, Action choose, Action back)
        {
            Read(() =>
            {
                if (KeyBinding.CONFIRM.IsPressed())
                {
                    choose();
                }
                else if (KeyBinding.BACK.IsPressed())
                {
                    back();
                }
                else if (KeyBinding.READ_NEXT_LINE.IsPressed() || KeyBinding.READ_PREV_LINE.IsPressed())
                {
                    SilentKeys.AtEdge();
                }
            }, () => question);
            Ui.Output(this, question);
        }
    }
}
