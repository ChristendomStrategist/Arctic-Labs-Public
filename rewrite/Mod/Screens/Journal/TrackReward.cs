using System.Collections.Generic;
using System.Linq;
using Assets;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using HearthstoneAccess.Core;
using PegasusShared;
using PegasusUtil;
using RewardTrack = Hearthstone.Progression.RewardTrack;

namespace HearthstoneAccess
{
    // One reward of a rewards track: a level's free one, or one of its passes'
    internal sealed class TrackReward
    {
        private readonly RewardTrack m_track;
        private readonly RewardTrackLevelDbfRecord m_level;

        internal RewardTrackPaidType Kind { get; }
        internal RewardListDbfRecord Rewards { get; }
        internal int Level => m_level.Level;

        private TrackReward(RewardTrack track, RewardTrackLevelDbfRecord level, RewardTrackPaidType kind, RewardListDbfRecord rewards)
        {
            m_track = track;
            m_level = level;
            Kind = kind;
            Rewards = rewards;
        }

        // All of a track's, the lowest level first
        internal static IEnumerable<TrackReward> On(RewardTrack track)
        {
            if (track == null || !track.IsValid)
            {
                yield break;
            }
            foreach (var level in GameUtils.GetRewardTrackLevelsForRewardTrack(track.RewardTrackId).OrderBy(level => level.Level))
            {
                foreach (var kind in ProgressUtils.AllValidRewardTrackPaidType)
                {
                    var rewards = ProgressUtils.GetRewardListRecord(level, kind);
                    if (rewards != null && GameUtils.GetRewardItemsForRewardList(rewards.ID)?.Count > 0)
                    {
                        yield return new TrackReward(track, level, kind, rewards);
                    }
                }
            }
        }

        private PlayerRewardTrackLevelState State => m_track.Field<PlayerState<PlayerRewardTrackLevelState>>("m_rewardTrackLevelState").GetState(Level);

        internal bool IsReached => m_track.TrackDataModel.Level >= Level;
        internal bool IsOwned => m_track.HasOwnedRewardTrackPaidType(Kind); // the free one always is
        internal bool IsClaimed => ProgressUtils.HasClaimedRewardTrackReward(ProgressUtils.GetRewardStatus(State, Kind));
        internal bool CanBeClaimed => IsReached && !Rewards.Locked && IsOwned && !IsClaimed;

        // Past the levels the track goes through one by one
        internal bool IsBonus => m_track.RewardTrackAsset.LevelCapSoft > 0 && Level > m_track.RewardTrackAsset.LevelCapSoft;

        internal bool OfEvent => ProgressUtils.IsEventRewardTrackType(m_track.TrackDataModel.RewardTrackType);

        // A new player's track describes its rewards with tips ("Buy card packs and sets with Gold!")
        internal bool HasDescription => m_track.TrackDataModel.RewardTrackType != Global.RewardTrackType.APPRENTICE && !string.IsNullOrEmpty(Rewards.Description?.GetString());

        internal string Pass
        {
            get
            {
                if (Kind == RewardTrackPaidType.RTPT_FREE)
                {
                    return null;
                }
                bool battlegrounds = m_track.TrackDataModel.RewardTrackType == Global.RewardTrackType.BATTLEGROUNDS;
                string pass = GameStrings.Get(battlegrounds ? "GLUE_PROGRESSION_REWARD_TRACK_PASS_BATTLEGROUNDS" : "GLUE_PROGRESSION_REWARD_TRACK_PASS");
                return Kind == RewardTrackPaidType.RTPT_PAID_PREMIUM ? pass + "+" : pass; // "Season Pass+", as the game writes it
            }
        }

        // All the experience it takes to get to its level
        internal int Xp => RewardTrackFactory.CalculateCumulativeXpForLevel(m_track.RewardTrackAsset, Level);

        // False when the game refuses. It answers with the reward itself.
        internal bool Claim(int chosen = 0)
        {
            bool sent = m_track.ClaimReward(m_track.RewardTrackId, Level, Kind, chosen);
            ModLog.Detail($"rewards track: claiming level {Level} ({Kind}): {(sent ? "sent" : "refused by the game")}, claims pending={m_track.IsRewardClaimPending}");
            return sent;
        }

        // What's in it, as the game's track shows it: which one a random reward turned out to be, for example
        internal RewardListDataModel Contents()
        {
            // The game's factory can dereference a missing cosmetic record. Keep this level and its
            // claim state available even when it cannot supply a preview.
            try
            {
                return CreateContents();
            }
            catch (System.NullReferenceException)
            {
                ModLog.Detail($"rewards track: missing preview for level {Level} ({Kind})");
                return null;
            }
        }

        private RewardListDataModel CreateContents()
        {
            var shown = RewardTrackFactory.CreateRewardTrackNodeRewardsDataModel(m_track.RewardTrackAsset, Rewards, m_track.TrackDataModel, Kind, State, Xp, m_level).Items ?? new RewardListDataModel();
            // Classes, modes and loaner decks to unlock are kept apart from the rest
            var unlocks = RewardUtils.CreateRewardListDataModelFromRewardListRecord(Rewards, includeAdditionalRewards: true)?.Items;
            if (unlocks?.Count > 0)
            {
                shown.Items = unlocks.Concat(shown.Items).ToDataModelList();
            }
            return shown;
        }
    }

    // A reward read as the game's track shows it: its level, the pass it's part of, what it is, and whether it's
    // claimed or ready to be. Then its details, and what it still needs. The levels past the last one shown are a
    // single item, as they are there.
    internal sealed class TrackRewardItem : UiItem
    {
        private readonly List<TrackReward> m_rewards; // one, or all the bonus levels'
        private readonly TrackReward m_first;

        internal TrackRewardItem(IUiComponent parent, List<TrackReward> rewards) : base(parent)
        {
            m_rewards = rewards;
            m_first = rewards[0];
        }

        internal bool IsReached => m_first.IsReached;

        internal List<TrackReward> ToClaim() => m_rewards.FindAll(reward => reward.CanBeClaimed);

        internal override List<string> GetLines()
        {
            var lines = m_first.IsBonus ? BonusLines() : RewardLines();
            string state = State();
            if (state != null)
            {
                lines[0] = SpokenText.CombineSentences(lines[0], state);
            }
            lines.AddRange(Needs());
            return lines;
        }

        // Why Enter does nothing for it
        internal string WhyNotNow()
        {
            var why = Needs();
            if (m_first.Rewards.Locked)
            {
                why.Insert(0, UnlocksLater);
            }
            return why.Count > 0 ? SpokenText.CombineLines(why) : State() ?? GetLine(0);
        }

        // "Unlocks February 2027": the game's own words
        private static string UnlocksLater => GameStrings.Get("GLUE_PROGRESSION_REWARD_TRACK_LOCKED_LABEL");

        private string State()
        {
            if (ToClaim().Count > 0)
            {
                return GameStrings.Get("GLUE_NEW_PLAYER_REWARD_PREVIEW_CLAIMABLE");
            }
            return m_rewards.All(reward => reward.IsClaimed) ? GameStrings.Get("GLUE_PROGRESSION_REWARD_TRACK_POPUP_SKIN_CHOICE_CLAIMED") : null;
        }

        private List<string> Needs()
        {
            var needs = new List<string>();
            var next = m_rewards.Find(reward => !reward.IsClaimed);
            if (next != null && !next.IsReached)
            {
                // Once the bonus levels have begun, every level brings the next one: nothing is missing for them
                needs.Add(next == m_first
                    ? GameStrings.Format("GLUE_PROGRESSION_REWARD_TRACK_POPUP_INCOMPLETE_LEVEL", next.Level)
                    : Text.Get("ACCESSIBILITY_REWRITE_REWARDS_TRACK_BONUS_CLAIMED", "Claimed up to level {0}", next.Level - 1));
            }
            if (!m_first.IsOwned)
            {
                needs.Add(Text.Get("ACCESSIBILITY_REWRITE_REWARDS_TRACK_REQUIRES_PASS", "Requires {0}", m_first.Pass));
            }
            return needs;
        }

        private List<string> BonusLines()
        {
            var first = m_first.Contents()?.Items?.FirstOrDefault();
            if (first == null)
            {
                return new List<string> { InPlace(Words.Get(WordKey.UI_REWARD_TYPE_UNKNOWN)) };
            }
            int gold = first.Quantity;
            return new List<string>
            {
                GameStrings.Get("GLUE_PROGRESSION_REWARD_TRACK_POPUP_BONUS_TITLE"),
                GameStrings.Format("GLUE_PROGRESSION_REWARD_TRACK_POPUP_BONUS_DESCRIPTION", gold, m_first.Level, m_rewards[m_rewards.Count - 1].Level),
            };
        }

        private List<string> RewardLines()
        {
            // What unlocks later in the season is a secret on the game's track
            if (m_first.Rewards.Locked)
            {
                return new List<string> { InPlace(UnlocksLater) };
            }
            var contents = m_first.Contents();
            if (contents?.Items == null || contents.Items.Count == 0)
            {
                // A season pass can describe a cosmetic without supplying any preview objects.
                string description = m_first.HasDescription ? contents?.Description : null;
                return new List<string> { InPlace(string.IsNullOrEmpty(description)
                    ? Words.Get(WordKey.UI_REWARD_TYPE_UNKNOWN) : description) };
            }
            var items = JournalScreen.Together(contents.Items).Select(reward => RewardModelItem.Named(m_parent, reward, m_first.HasDescription ? contents.Description : null).GetLines()).ToList();
            string what = m_first.Rewards.ChooseOne ? JournalScreen.ChoicePrompt(m_first.Rewards)
                : m_first.HasDescription ? contents.Description : Text.JoinAnd(items.ConvertAll(item => item[0]));
            var lines = new List<string> { InPlace(what) };
            if (m_first.Rewards.ChooseOne || contents.Random)
            {
                // Only one of these: a line for each, a skin's class with it
                lines.AddRange(items.Select(item => string.Join(", ", item.Take(2))));
            }
            else if (items.Count == 1)
            {
                lines.AddRange(items[0].Skip(1));
            }
            else if (items.Any(item => item.Count > 1))
            {
                lines.AddRange(items.SelectMany(item => item));
            }
            return lines;
        }

        private string InPlace(string what)
        {
            string part = m_first.OfEvent ? GameStrings.Format("GLUE_PROGRESSION_EVENT_TAB_REWARD_POPUP_INCOMPLETE_LEVEL", m_first.Xp) : m_first.Pass;
            return part == null
                ? Text.Get("ACCESSIBILITY_REWRITE_REWARDS_TRACK_REWARD", "Level {0}: {1}", m_first.Level, what)
                : Text.Get("ACCESSIBILITY_REWRITE_REWARDS_TRACK_PART_REWARD", "Level {0}, {1}: {2}", m_first.Level, part, what);
        }
    }
}
