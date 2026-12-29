using Hearthstone.DataModels;
using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // What the Mercenaries screens say about mercenaries, abilities and treasures
    static class MercenariesWords
    {
        private static bool? s_supportEnabled;

        // Accessibility/disable-mercenaries.txt turns the Mercenaries screens off
        internal static bool IsSupportEnabled()
        {
            if (!s_supportEnabled.HasValue)
            {
                try
                {
                    s_supportEnabled = !System.IO.File.Exists(System.IO.Path.Combine(Paths.GameRoot, "Accessibility", "disable-mercenaries.txt"));
                }
                catch (Exception)
                {
                    s_supportEnabled = true;
                }
            }
            return s_supportEnabled.Value;
        }

        internal static bool IsPlayingMercenaries()
        {
            try
            {
                return GameState.Get()?.GetGameEntity() is LettuceMissionEntity;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // The game's name of one of the player's mercenaries
        internal static string NameOf(int mercenaryId) => CollectionManager.Get()?.GetMercenary(mercenaryId)?.m_mercName ?? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_UNKNOWN_NAME", "Mercenary");

        internal static string Coins(int quantity, string name) =>
            Text.Get("ACCESSIBILITY_REWRITE_REWARD_MERCENARY_COINS", "{0} {1} |4(coin,coins)", quantity, name);

        // Experience a mercenary got: how much, and the level it reached with it
        internal static string ExperienceGained(MercenaryExpRewardData reward) => ExperienceGained(NameOf(reward.MercenaryId), reward.Amount, reward.InitialExperience, reward.FinalExperience);

        internal static string ExperienceGained(string name, int amount, int before, int after)
        {
            int level = GameUtils.GetMercenaryLevelFromExperience(after);
            return level > GameUtils.GetMercenaryLevelFromExperience(before)
                ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PLUS_EXPERIENCE_LEVEL_UP", "{0}: plus {1} experience, now level {2}.", name, amount, level)
                : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PLUS_EXPERIENCE", "{0}: plus {1} experience", name, amount);
        }

        internal static string GetRoleName(TAG_ROLE role)
        {
            switch (role)
            {
                case TAG_ROLE.TANK:
                    return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ROLE_PROTECTOR", "Protector");
                case TAG_ROLE.FIGHTER:
                    return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ROLE_FIGHTER", "Fighter");
                case TAG_ROLE.CASTER:
                    return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ROLE_CASTER", "Caster");
                default:
                    return "";
            }
        }

        // What a mercenary has chosen for this round: "Will use Backlash, speed 3, on Boggy"
        // In a Pit battle the other player's plans can already be in the client.
        // Their actual actions are narrated by MercenariesActionNarration.
        internal static bool CanReadPlan(Entity merc) => merc != null && (merc.IsControlledByFriendlySidePlayer() ||
            !(GameState.Get()?.GetGameEntity() is LettucePvPMissionEntity));

        internal static bool HasSpeed(EntityBase card) => !card.HasTag(GAME_TAG.LETTUCE_PASSIVE_ABILITY) &&
            !card.HasTag(GAME_TAG.LETTUCE_START_OF_GAME_ABILITY) && !card.HasTag(GAME_TAG.HIDE_COST);

        internal static string ActionOrder(Card card)
        {
            if (!(GameState.Get()?.GetGameEntity() is LettuceMissionEntity mission) ||
                mission.Field<int>("m_gamePhase") == 3 || !mission.Field<bool>("m_abilityOrderSpeechBubblesEnabled")) return null;
            var merc = card.GetEntity();
            if (!CanReadPlan(merc) || (!merc.IsControlledByFriendlySidePlayer() &&
                !mission.Field<bool>("m_enemyAbilityOrderSpeechBubblesEnabled"))) return null;
            int index = card.GetLettuceAbilityActionOrder();
            if (index < 1 || card.GetPreparedLettuceAbilityEntity() == null) return null;
            string place = GameStrings.GetOrdinalNumber(index);
            return card.Field<bool>("m_lettuceAbilityActionOrderIsTied")
                ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ORDER_TIE", "Tied for {0}", place)
                : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ORDER", "Acts {0}", place);
        }

        internal static string DoubleDamage(Entity target)
        {
            if (target.IsControlledByFriendlySidePlayer() || target.IsDormant() || target.HasTag(GAME_TAG.UNTOUCHABLE)) return null;
            var source = ZoneMgr.Get()?.GetLettuceAbilitiesSourceEntity();
            if (source?.IsControlledByFriendlySidePlayer() != true) return null;
            // A marked target also carries the ID of the mercenary who marked it.
            if (!source.IsMyLettuceRoleStrongAgainst(target) && !target.GetEnchantments().Exists(e =>
                e.GetCardId() == "LETL_000_07e" && e.GetTag(GAME_TAG.TAG_SCRIPT_DATA_NUM_1) == source.GetEntityId())) return null;
            return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ROLE_DAMAGE", "{0} deals double damage to this target", source.GetName());
        }

        internal static string WillUse(Entity merc, Entity ability, Entity target)
        {
            return On(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_WILL_USE", "Will use {0}, speed {1}", EntityNames.SpokenName(ability), ability.GetCost()), merc, target);
        }

        // The same with the mercenary's name, for the player you watch
        internal static string MercenaryWillUse(Entity merc, Entity ability, Entity target)
        {
            return On(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MERCENARY_WILL_USE", "{0} will use {1}, speed {2}", merc.GetName(), EntityNames.SpokenName(ability), ability.GetCost()), merc, target);
        }

        private static string On(string text, Entity merc, Entity target)
        {
            return target == null || target == merc ? text : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_WILL_USE_ON", "{0}, on {1}", text, NameOfTarget(target));
        }

        // A target by its name, and whose it is when another one in play has the same name (an arrow points at it on
        // screen)
        private static string NameOfTarget(Entity target)
        {
            foreach (var player in new[] { GameState.Get().GetFriendlySidePlayer(), GameState.Get().GetOpposingSidePlayer() })
            {
                foreach (var card in player.GetBattlefieldZone().GetCards())
                {
                    var other = card?.GetEntity();
                    if (other != null && other != target && other.GetName() == target.GetName())
                    {
                        return EntityNames.GetFullNameInZone(target);
                    }
                }
            }
            return target.GetName();
        }

        internal static string GetNodeStateName(object state)
        {
            switch (state?.ToString())
            {
                case "UNLOCKED":
                    return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NODE_AVAILABLE", "available");
                case "COMPLETE":
                    return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COMPLETED", "completed");
                case "LOCKED":
                    return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LOCKED", "locked");
                case "DEFEAT":
                    return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NODE_LOST", "lost");
                default:
                    return state?.ToString()?.ToLowerInvariant() ?? "";
            }
        }

        // A card's lines (the name first), for the lists you move through with left and right
        internal static List<string> GetLinesForEntityDef(string cardId)
        {
            if (string.IsNullOrEmpty(cardId))
            {
                return new List<string>();
            }
            var def = DefLoader.Get().GetEntityDef(cardId);
            if (def == null)
            {
                return new List<string>();
            }
            if (def.IsLettuceAbility() || def.IsLettuceEquipment())
            {
                return GetLinesForAbilityDef(def);
            }
            return CardWords.GetLinesForNormalEntityDef(def, TAG_PREMIUM.NORMAL);
        }

        // Treasures and abilities outside a battle, read as an ability in a battle is (MatchCard): the name without its
        // tier number, the speed (an ability's cost is its speed), the text, the cooldown and the school
        private static List<string> GetLinesForAbilityDef(EntityDef def)
        {
            var lines = new List<string>();
            lines.Add(System.Text.RegularExpressions.Regex.Replace(def.GetName() ?? "", @"\s+\d+$", ""));
            var text = def.GetCardTextInHand();
            bool passive = def.GetCost() == 0 && text != null && text.TrimStart().StartsWith("Passive", StringComparison.OrdinalIgnoreCase);
            if (def.IsLettuceAbility() && !passive && HasSpeed(def))
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SPEED", "Speed {0}", def.GetCost()));
            }
            CardWords.AddLineIfExists(NumbersOfItsMinion(def), lines);
            CardWords.AddLineIfExists(text, lines);
            int cooldown = def.GetTag(GAME_TAG.LETTUCE_COOLDOWN_CONFIG);
            if (cooldown > 0)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COOLDOWN", "Cooldown {0} |4(turn,turns)", cooldown));
            }
            CardWords.AddLineIfExists(def.GetRaceText(), lines);
            return lines;
        }

        // The attack and health of the minion that an ability brings, which the game writes on the ability's card, or "".
        // In a battle they're the ability's own, as they are by then, if it has any.
        internal static string NumbersOfItsMinion(EntityBase ability)
        {
            int minion = ability.GetTag(GAME_TAG.LETTUCE_ABILITY_SUMMONED_MINION);
            EntityBase numbers = ability.GetATK() != 0 || ability.GetHealth() != 0 ? ability
                : minion == 0 ? null : DefLoader.Get().GetEntityDef(minion, false);
            return minion == 0 || numbers == null ? "" : Words.Format(WordKey.READ_CARD_ATK_HEALTH, numbers.GetATK(), numbers.GetHealth());
        }

        // A model may change the card's tags for equipment, treasure level or a
        // Mythic upgrade. Work on a copy so a preview never modifies the next card.
        internal static EntityDef DisplayedCard(CardDataModel card)
        {
            if (string.IsNullOrEmpty(card?.CardId)) return null;
            var copy = DefLoader.Get().GetEntityDef(card.CardId)?.Clone();
            if (copy == null) return null;
            if (card.Mana != 0) copy.SetTag(GAME_TAG.COST, card.Mana);
            if (card.Cooldown != 0) copy.SetTag(GAME_TAG.LETTUCE_COOLDOWN_CONFIG, card.Cooldown);
            if (card.Attack != 0) copy.SetTag(GAME_TAG.ATK, card.Attack);
            if (card.Health != 0) copy.SetTag(GAME_TAG.HEALTH, card.Health);
            if (card.GameTagOverrides != null)
            {
                foreach (var change in card.GameTagOverrides)
                {
                    if (change.IsReferenceValue) copy.SetReferencedTag((int)change.GameTag, change.Value);
                    if (change.IsPowerKeywordTag || !change.IsReferenceValue) copy.SetTag(change.GameTag, change.Value);
                }
            }
            return copy;
        }

        internal static List<string> GetLinesForCardDataModel(CardDataModel card)
        {
            if (card == null)
            {
                return new List<string>();
            }

            try
            {
                var displayed = DisplayedCard(card);
                var fromDef = displayed == null ? new List<string>() :
                    displayed.IsLettuceAbility() || displayed.IsLettuceEquipment() ? GetLinesForAbilityDef(displayed)
                    : CardWords.GetLinesForNormalEntityDef(displayed, TAG_PREMIUM.NORMAL);
                if (displayed != null && fromDef.Count > 0 && displayed.HasTag(GAME_TAG.CARD_NAME_DATA_1))
                    fromDef[0] = displayed.GetName();
                if (!string.IsNullOrEmpty(SpokenText.CombineLines(fromDef)))
                {
                    return fromDef;
                }
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }

            var lines = new List<string>();
            if (!string.IsNullOrEmpty(card.Name)) lines.Add(card.Name);
            if (!string.IsNullOrEmpty(card.CardText)) lines.Add(card.CardText);
            return lines;
        }

        internal static string DescribeMercenaryDataModel(LettuceMercenaryDataModel merc, bool includeStats)
        {
            return SpokenText.CombineLines(GetLinesForMercenaryDataModel(merc, includeStats));
        }

        internal static List<string> GetLinesForMercenaryDataModel(LettuceMercenaryDataModel merc, bool includeStats)
        {
            var lines = new List<string>();
            if (merc == null)
            {
                return lines;
            }

            string name = merc.MercenaryName;
            if (string.IsNullOrEmpty(name))
            {
                name = merc.Card?.Name ?? "";
            }
            lines.Add(name);

            if (merc.MercenaryLevel > 0)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LEVEL_NUMBER", "Level {0}", merc.MercenaryLevel));
            }

            try
            {
                if (!string.IsNullOrEmpty(merc.Card?.CardId))
                {
                    var def = DefLoader.Get().GetEntityDef(merc.Card.CardId);
                    if (def != null)
                    {
                        string role = GetRoleName(def.GetTag<TAG_ROLE>(GAME_TAG.LETTUCE_ROLE));
                        if (!string.IsNullOrEmpty(role)) lines.Add(role);
                    }
                }
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }

            if (includeStats && merc.Card != null && (merc.Card.Attack > 0 || merc.Card.Health > 0))
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ATTACK_HEALTH", "{0} attack, {1} health", merc.Card.Attack, merc.Card.Health));
            }

            if (merc.DeadInMapRun)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_DEFEATED", "defeated"));
            }

            return lines;
        }
    }
}
