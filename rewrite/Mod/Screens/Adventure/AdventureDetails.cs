using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The information below a mission button, before Enter commits to a fight.
    internal static class AdventureDetails
    {
        internal static List<string> Power(string id)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(id)) return result;
            var card = DefLoader.Get()?.GetEntityDef(id);
            if (card == null) return result;
            result.Add(SpokenText.CombineSentences(Words.Get(WordKey.GAMEPLAY_ZONE_PLAYER_HERO_POWER), card.GetName()));
            CardWords.AddLineIfExists(CardWords.GetEntityDefCost(card), result);
            CardWords.AddLineIfExists(card.GetCardTextInHand(), result);
            return result;
        }

        internal static void Reward(List<string> lines, string description)
        {
            if (!string.IsNullOrWhiteSpace(description))
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_ADVENTURE_PRIZE", "Reward, {0}", description));
        }

        internal static string PrizeNames(IUiComponent reader, IEnumerable<RewardData> rewards)
        {
            if (rewards == null) return null;
            var items = rewards.Select(RewardUtils.RewardDataToRewardItemDataModel).Where(item => item != null);
            var names = items.Select(item => RewardModelItem.Named(reader, item).GetLines().FirstOrDefault())
                .Where(name => !string.IsNullOrEmpty(name)).ToList();
            return names.Count > 0 ? SpokenText.HumanizeList(names) : null;
        }

        internal static List<string> Mission(IUiComponent reader, string heading, ScenarioDbfRecord record,
            bool visible, bool immediateRewards)
        {
            var lines = new List<string> { heading };
            if (record == null) return lines;
            if (visible)
            {
                string opponent = record.ShortName;
                if (!string.IsNullOrWhiteSpace(opponent) && !heading.Contains(opponent)) lines.Add(opponent);
                CardWords.AddLineIfExists(record.Description, lines);
                lines.AddRange(Power(GameUtils.GetMissionHeroPowerCardId(record.ID)));
            }
            if (immediateRewards)
                Reward(lines, PrizeNames(reader, AdventureProgressMgr.Get().GetImmediateRewardsForDefeatingScenario(record.ID)));
            return lines;
        }
    }
}
