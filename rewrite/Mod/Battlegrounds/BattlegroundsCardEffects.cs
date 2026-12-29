using HearthstoneAccess.Core;
using System.Collections.Generic;

namespace HearthstoneAccess
{
    public class BattlegroundsCardEffects
    {
        private static HashSet<string> s_relevantAvengerCards = new HashSet<string>() {
            "BG21_009", "BG21_009_G", "BG21_030", "BG21_030_G", "BG21_031", "BG21_031_G",
            "BG22_HERO_002_Buddy", "BG22_HERO_002_Buddy_G", "BG22_HERO_003_Buddy", "BG22_HERO_003_Buddy_G",
            "BG22_HERO_002p", "BG22_HERO_003p"
        };

        private static HashSet<string> s_relevantTriggerCards = new HashSet<string>()
        {
            "BGS_110", "BGS_111", "BGS_204", "BG21_024", "BG21_024_G", "BG20_HERO_100_Buddy", "BG20_HERO_100_Buddy_G", "BG22_HERO_305_Buddy", "BG22_HERO_305_Buddy_G",
            "BG20_HERO_100p",
            "BG24_708", "BG24_708_G", "BG24_300", "BG24_300_G"
        };

        private static HashSet<string> s_tarecgosas = new HashSet<string>()
        {
            "BG21_015", "BG21_015_G",
        };

        internal static bool ShouldOutputStateDiff(PowerTaskList taskList, MatchState before, MatchState after)
        {
            if (!IsFriendlyPlayerTriggerEffect(taskList))
            {
                return false;
            }

            var sourceEntityId = taskList.GetSourceEntity().GetEntityId();
            var sourceEntityCardId = taskList.GetSourceEntity().GetCardId();

            // Not all minions trigger in the same task as their underlying effects e.g. BG buddies trigger in a
            // previous task
            if (s_relevantAvengerCards.Contains(sourceEntityCardId) && HasAvengeTriggered(before, after, sourceEntityId))
            {
                return true;
            }

            return s_relevantTriggerCards.Contains(sourceEntityCardId);
        }

        private static bool HasAvengeTriggered(MatchState before, MatchState after, int entityId)
        {
            var beforeEntity = before.GetEntity(entityId);
            var afterEntity = after.GetEntity(entityId);

            if (beforeEntity == null || afterEntity == null)
            {
                return false;
            }

            var avengeTotal = afterEntity.GetTag(GAME_TAG.SCORE_VALUE_1);

            var beforeCurAvenge = beforeEntity.GetTag(GAME_TAG.SCORE_VALUE_2);
            var afterCurAvenge = afterEntity.GetTag(GAME_TAG.SCORE_VALUE_2);

            if (afterCurAvenge > 0 && afterCurAvenge == avengeTotal)
            {
                // The effect itself comes after: first SCORE_VALUE_2 becomes SCORE_VALUE_1, and a later task list sets
                // SCORE_VALUE_2 to 0
                return true;
            }
            else if (afterCurAvenge == 0 && beforeCurAvenge == avengeTotal)
            {
                // We're in the task that actually applies the effects on the other minions
                return true;
            }

            return false;
        }

        private static bool IsFriendlyPlayerTriggerEffect(PowerTaskList taskList)
        {
            if (taskList == null)
            {
                return false;
            }

            if (!taskList.IsTriggerBlock())
            {
                return false;
            }

            var sourceEntity = taskList.GetSourceEntity();

            if (sourceEntity == null)
            {
                return false;
            }

            if (!sourceEntity.IsControlledByFriendlySidePlayer())
            {
                return false; // your opponent's would be too much to listen to
            }

            return true;
        }

        internal static List<string> GetTarecgosaDiffs(PowerTaskList taskList, MatchState prevState, MatchState newState, MatchState stateAtStartOfCombatPhase)
        {
            var ret = new List<string>();

            if (!IsFriendlyPlayerTriggerEffect(taskList))
            {
                return ret;
            }

            if (MatchState.WasAnyPlayerMinionBuffedOrDebuffed(prevState, newState, s_tarecgosas))
            {
                var tarecgosasAfter = GetTarecgosas(newState);
                var tarecgosasBefore = GetTarecgosas(prevState);
                var tarecgosasAtStartOfCombatPhase = GetTarecgosas(stateAtStartOfCombatPhase);

                var tarecgosaLines = GetTarecgosaLines(tarecgosasAtStartOfCombatPhase, tarecgosasBefore, tarecgosasAfter);

                if (tarecgosaLines.Count > 0)
                {
                    var triggerSource = EntityNames.GetEntityName(taskList.GetSourceEntity());

                    ret.Add(Words.Format(WordKey.GAMEPLAY_PLAYER_CARD_TRIGGERED, triggerSource));
                    ret.AddRange(tarecgosaLines);
                }
            }

            return ret;
        }

        private static List<string> GetTarecgosaLines(List<Entity> tarecgosasAtStartOfCombatPhase, List<Entity> tarecgosasBefore, List<Entity> tarecgosasAfter)
        {
            var ret = new List<string>();

            var socTarecgosasById = new Dictionary<int, Entity>();
            var beforeTarecgosasById = new Dictionary<int, Entity>();

            tarecgosasAtStartOfCombatPhase.ForEach(t => socTarecgosasById.Add(t.GetEntityId(), t));
            tarecgosasBefore.ForEach(t => beforeTarecgosasById.Add(t.GetEntityId(), t));

            foreach (var tarecgosa in tarecgosasAfter)
            {
                var entityId = tarecgosa.GetEntityId();

                if (socTarecgosasById.ContainsKey(entityId) && beforeTarecgosasById.ContainsKey(entityId))
                {
                    var diff = GetTarecgosaDiff(socTarecgosasById[entityId], beforeTarecgosasById[entityId], tarecgosa);

                    if (diff != null && diff.Length > 0)
                    {
                        var tarecgosaName = EntityNames.GetFullNameInZone(tarecgosa);
                        ret.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_SPEECHES_FORMAT, tarecgosaName, diff));
                    }
                }
            }

            return ret;
        }

        private static string GetTarecgosaDiff(Entity soc, Entity before, Entity after)
        {
            var lines = new List<string>();

            if (after.GetCurrentHealth() <= 0)
            {
                return null;
            }

            if (HasTransformed(before, after))
            {
                // Normal to Golden Tarecgosas would be covered by this
                lines.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_TRANSFORMED, EntityNames.GetEntityName(after)));
                return SpokenText.HumanizeList(lines);
            }

            var gainedDescriptions = new List<string>();

            // Effects
            var gainedDivineShield = after.HasDivineShield() && !before.HasDivineShield() && !soc.HasDivineShield();
            var gainedWindfury = after.HasWindfury() && !before.HasWindfury() && !soc.HasWindfury();
            var gainedTaunt = after.HasTaunt() && !before.HasTaunt() && !soc.HasTaunt();
            var gainedReborn = after.HasReborn() && !before.HasReborn() && !soc.HasReborn();
            var becamePoisonous = after.IsPoisonous() && !before.IsPoisonous() && !soc.IsPoisonous();
            // Deathrattles gained aren't said: whether they're permanent (N'Zoth's fish) can't be told from the tags
            // alone

            if (gainedDivineShield) gainedDescriptions.Add(CommonWords.GLOBAL_DIVINE_SHIELD);
            if (gainedWindfury) gainedDescriptions.Add(CommonWords.GLOBAL_WINDFURY);
            if (gainedTaunt) gainedDescriptions.Add(CommonWords.GLOBAL_TAUNT);
            if (gainedReborn) gainedDescriptions.Add(CommonWords.GLOBAL_REBORN);
            if (after.HasResilient() && !before.HasResilient() && !soc.HasResilient()) gainedDescriptions.Add(CommonWords.GLOBAL_RESILIENT);
            if (becamePoisonous) lines.Add(Words.Get(WordKey.GAMEPLAY_DIFF_ENTITY_BECAME_POISONOUS));

            // Stats
            var atkDiff = after.GetATK() - before.GetATK();
            var healthDiff = after.GetHealth() - before.GetHealth();

            if (atkDiff > 0) gainedDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_N_ATTACK, atkDiff));
            if (healthDiff > 0) gainedDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_N_HEALTH, healthDiff));

            // Group everything together
            var groupedGainedDescriptions = SpokenText.HumanizeList(gainedDescriptions);

            if (groupedGainedDescriptions.Length > 0)
            {
                lines.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_GAINED_STATS, groupedGainedDescriptions));
            }

            return SpokenText.HumanizeList(lines);
        }

        private static bool HasTransformed(Entity before, Entity after)
        {
            if (before == null || after == null)
            {
                return false;
            }

            var beforeName = EntityNames.GetEntityName(before);
            var afterName = EntityNames.GetEntityName(after);

            return !beforeName.Equals(afterName);
        }

        private static List<Entity> GetTarecgosas(MatchState state)
        {
            var ret = new List<Entity>();

            foreach (var minion in state.GetPlayerMinions())
            {
                if (IsTarecgosa(minion))
                {
                    ret.Add(minion);
                }
            }

            return ret;
        }

        private static bool IsTarecgosa(Entity minion)
        {
            if (minion == null)
            {
                return false;
            }

            return s_tarecgosas.Contains(minion.GetCardId());
        }
    }
}
