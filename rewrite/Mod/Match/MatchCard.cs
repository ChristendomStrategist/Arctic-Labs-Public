using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    class MatchCard : CardItem
    {
        private MatchCard m_linkedCard; // see GetLinesForNightmareBonus for what this is.

        internal MatchCard(IUiComponent parent, Card card) : base(parent, card)
        {
        }

        internal override List<string> GetLines()
        {
            if (m_card.GetEntity().IsHero())
            {
                return GetLinesForHero();
            }
            else if (m_card.GetEntity().IsHeroPower())
            {
                return GetLinesForHeroPower();
            }
            else if (m_card.GetEntity().IsWeapon())
            {
                return GetLinesForWeapon();
            }
            else if (m_card.GetEntity().IsQuest())
            {
                return GetLinesForQuest();
            }
            else if (m_card.GetEntity().IsPuzzle())
            {
                return GetLinesForPuzzle();
            }
            else if (m_card.GetEntity().IsSideQuest())
            {
                return GetLinesForSideQuest();
            }
            else if (m_card.GetEntity().IsQuestline())
            {
                return GetLinesForQuestline();
            }
            else if (CardWords.IsConcealedSecret(m_card.GetEntity()))
            {
                return GetLinesForOpponentSecret();
            }
            else if (m_card.GetEntity().HasTag(GAME_TAG.IS_NIGHTMARE_BONUS))
            {
                return GetLinesForNightmareBonus();
            }
            else if (m_card.GetEntity().IsLettuceAbility())
            {
                return GetLinesForMercenaryAbility();
            }
            else if (m_card.GetEntity().IsMercenary() && m_card.GetEntity().GetZone() == TAG_ZONE.PLAY)
            {
                return GetLinesForMercenaryInPlay();
            }
            else if (m_card.GetEntity().IsMercenary() && (m_card.GetEntity().GetZone() == TAG_ZONE.HAND || m_card.GetEntity().GetZone() == TAG_ZONE.DECK))
            {
                return GetLinesForMercenaryOnBench(); // (the deck: while abilities are chosen)
            }
            else
            {
                return GetLinesForNormalCard();
            }
        }

        private List<string> GetLinesForMercenaryAbility()
        {
            var entity = m_card.GetEntity();
            var lines = new List<string>();
            var header = EntityNames.SpokenName(entity);

            var owner = entity.GetLettuceAbilityOwner();
            if (MercenariesWords.CanReadPlan(owner) && owner.GetSelectedLettuceAbilityID() == entity.GetEntityId())
            {
                header = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_CHOSEN", "{0}, chosen", header);
            }

            int cooldown = entity.GetTag(GAME_TAG.LETTUCE_CURRENT_COOLDOWN);
            if (cooldown > 0)
            {
                header = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_ON_COOLDOWN", "{0}, on cooldown for {1} |4(turn,turns)", header, cooldown);
            }
            else if (GameState.Get() != null && GameState.Get().IsInMainOptionMode() && entity.IsControlledByFriendlySidePlayer() && !GameState.Get().IsValidOption(entity))
            {
                header = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_CANT_USE_NOW", "{0}, can't be used now", header);
            }
            lines.Add(header);

            if (MercenariesWords.HasSpeed(entity))
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SPEED", "Speed {0}", entity.GetCost()));

            CardWords.AddLineIfExists(MercenariesWords.NumbersOfItsMinion(entity), lines);

            CardWords.AddLineIfExists(GetDescription(), lines);

            int cooldownConfig = entity.GetTag(GAME_TAG.LETTUCE_COOLDOWN_CONFIG);
            if (cooldownConfig > 0)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COOLDOWN", "Cooldown {0} |4(turn,turns)", cooldownConfig));
            }

            CardWords.AddLineIfExists(GetRace(), lines);

            return lines;
        }

        // A mercenary on the bench says its role too, in the same place as on the battlefield, so you can pick who to
        // bring in
        private List<string> GetLinesForMercenaryOnBench()
        {
            var lines = GetLinesForNormalCard();
            var roleName = MercenariesWords.GetRoleName(m_card.GetEntity().GetMercenaryRole());
            if (!string.IsNullOrEmpty(roleName))
            {
                lines.Insert(Math.Min(lines.Count, 2), roleName);
            }
            return lines;
        }

        private List<string> GetLinesForMercenaryInPlay()
        {
            var entity = m_card.GetEntity();
            var lines = GetLinesForNormalCard();

            var extra = new List<string>();
            var role = entity.GetMercenaryRole();
            var roleName = MercenariesWords.GetRoleName(role);
            if (!string.IsNullOrEmpty(roleName))
            {
                // (Not which role it's strong against: that only matters while learning the game)
                extra.Add(roleName);
            }

            CardWords.AddLineIfExists(MercenariesWords.DoubleDamage(entity), extra);
            int selectedAbilityId = MercenariesWords.CanReadPlan(entity) ? entity.GetSelectedLettuceAbilityID() : 0;
            if (selectedAbilityId > 0)
            {
                var ability = GameState.Get().GetEntity(selectedAbilityId);
                if (ability != null)
                {
                    extra.Add(MercenariesWords.WillUse(entity, ability, GameState.Get().GetEntity(entity.GetTag(GAME_TAG.LETTUCE_SELECTED_TARGET))));
                    CardWords.AddLineIfExists(MercenariesWords.ActionOrder(m_card), extra);
                }
            }
            else if (entity.IsControlledByFriendlySidePlayer())
            {
                extra.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_ABILITY_CHOSEN", "No ability chosen"));
            }

            int insertAt = Math.Min(lines.Count, 2);
            lines.InsertRange(insertAt, extra);
            return lines;
        }

        private List<string> GetLinesForHero()
        {
            var zone = m_card.GetEntity().GetZone();

            if (zone == TAG_ZONE.PLAY)
            {
                if (IsTurnBasedHero())
                {
                    // e.g. Some BoH missions which use x turns to hold out instead of attack/health
                    return GetLinesForTurnBasedHeroInPlayZone();
                }
                else
                {
                    return GetLinesForHeroInPlayZone();
                }
            }
            else
            {
                return GetLinesForHeroCard();
            }
        }

        private bool IsTurnBasedHero()
        {
            if (!GameState.Get().GetGameEntity().IsTurnCounterBasedMission())
            {
                return false;
            }

            return m_card.GetEntity().IsControlledByOpposingSidePlayer();
        }

        private List<string> GetLinesForTurnBasedHeroInPlayZone()
        {
            var lines = new List<string>();
            lines.AddRange(GetHeader());

            var missionEntity = GameState.Get().GetGameEntity() as MissionEntity;
            lines.Add(missionEntity.GetTurnCounterText());

            lines.Add(m_card.GetEntity().GetEntityDef().GetName());

            return lines;
        }

        private List<string> GetLinesForHeroInPlayZone()
        {
            var lines = new List<string>();
            lines.AddRange(GetHeader());

            var resources = GetResources();
            if (resources.Length > 0)
            {
                var effects = GetEffects();
                if (effects.Length > 0)
                {
                    resources = $"{resources} {effects}";
                }

                lines.Add(resources);
            }
            else
            {
                CardWords.AddLineIfExists(GetEffects(), lines);
            }

            lines.Add(m_card.GetEntity().GetEntityDef().GetName());

            try
            {
                if (GameUi.IsInPvPGame())
                {
                    lines.Add(MatchGame.BannerName(m_card.GetController()));
                    lines.Add(GameStrings.GetClassName(m_card.GetEntity().GetClass()));
                    CardWords.AddLineIfExists(GetRankText(), lines);
                }
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }

            return lines;
        }

        private string GetRankText()
        {
            // We're only supposed to know the opponent's rank if we're in legend, however the server sends it
            // regardless.

            var controller = m_card.GetController();
            if (controller == null) return null;
            if (!controller.IsFriendlySide() && (GameMgr.Get()?.GetGameType() != PegasusShared.GameType.GT_RANKED ||
                GameState.Get().GetFriendlySidePlayer()?.GetRank()?.GetCurrentMedalForCurrentFormatType()?.IsLegendRank() != true))
                return null;
            var medal = controller.GetRank()?.GetCurrentMedalForCurrentFormatType();
            return medal == null ? null : RankWords.GetRankText(medal);
        }

        private List<string> GetLinesForHeroCard()
        {
            var lines = new List<string>();
            lines.AddRange(GetHeader());
            CardWords.AddLineIfExists(CardWords.GetCost(m_card), lines);
            lines.Add(GetCardType());

            var armor = m_card.GetEntity().GetArmor();

            lines.Add(Words.Format(WordKey.READ_HERO_CARD_ARMOR, armor));

            CardWords.AddLineIfExists(GetDescription(), lines);

            try
            {
                lines.AddRange(CardWords.GetHeroPowerCardLinesForHeroCard(m_card.GetEntity().GetCardId()));
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }

            CardWords.AddLineIfExists(GetRarity(), lines);

            return lines;
        }

        private List<string> GetLinesForWeapon()
        {
            var isWielded = m_card.GetZone()?.GetType() == typeof(ZoneWeapon);

            var lines = new List<string>();
            lines.AddRange(GetHeader());

            if (!isWielded)
            {
                CardWords.AddLineIfExists(CardWords.GetCost(m_card), lines);
            }

            CardWords.AddLineIfExists(GetResources(), lines);
            CardWords.AddLineIfExists(GetDescription(), lines);

            if (!isWielded)
            {
                lines.Add(GetCardType());
            }

            CardWords.AddLineIfExists(GetRarity(), lines);

            return lines;
        }

        private List<string> GetLinesForNightmareBonus()
        {
            var linkedEntity = GameState.Get()?.GetEntity(m_card.GetEntity().GetTag(GAME_TAG.TAG_SCRIPT_DATA_ENT_1));
            var linkedCard = linkedEntity?.GetCard();
            if (linkedCard == null || linkedEntity == m_card.GetEntity())
            {
                // The link can arrive after the choice itself. Keep the choice readable and
                // try again on the next read instead of speaking a previous minion's details.
                m_linkedCard = null;
                return GetHeader();
            }
            if (m_linkedCard == null || m_linkedCard.m_card != linkedCard)
            {
                m_linkedCard = new MatchCard(m_parent, linkedCard);
            }

            // (The linked card is always a minion)
            return m_linkedCard.GetLinesForNormalCard(m_card.GetEntity());
        }

        private List<string> GetLinesForNormalCard(Entity extraEntity = null)
        {
            var zone = m_card.GetEntity().GetZone();
            var isInPlayZone = zone == TAG_ZONE.PLAY;
            var isInSecretZone = zone == TAG_ZONE.SECRET;
            // (Mercenaries have no mana, so their cost isn't read)
            var shouldReadCost = !isInPlayZone && !isInSecretZone && !m_card.GetEntity().IsMercenary();

            var lines = new List<string>();
            lines.AddRange(GetHeader());

            if (shouldReadCost)
            {
                CardWords.AddLineIfExists(CardWords.GetCost(m_card), lines);
            }

            var resources = GetResources();
            if (resources.Length > 0)
            {
                if (isInPlayZone)
                {
                    var effects = GetEffects();
                    if (effects.Length > 0)
                    {
                        resources = $"{resources} {effects}";
                    }
                }

                lines.Add(resources);
            }
            else if (isInPlayZone)
            {
                CardWords.AddLineIfExists(GetEffects(), lines);
            }

            CardWords.AddLineIfExists(GetDescription(), lines);

            var darkGiftEntity = m_card.GetEntity().GetTag(GAME_TAG.DARK_GIFT_ENTITY);
            if (darkGiftEntity > 1 && extraEntity == null)
            {
                extraEntity = GameState.Get().GetEntity(darkGiftEntity);
            }

            if (extraEntity != null)
            {
                var textInHand = extraEntity.GetCardTextBuilder().BuildCardTextInHand(extraEntity);
                lines.Add(SpokenText.CombineWordsWithColon(extraEntity.GetName(), textInHand));
            }

            CardWords.AddTypeLines(lines, m_card.GetEntity().GetCardType(), GetRace(), GetFaction(), showType: !isInPlayZone);

            if (m_card.GetEntity().IsMinion() && isInPlayZone && !MatchGame.IsPlayingBattlegrounds() && !MercenariesWords.IsPlayingMercenaries())
            {
                CardWords.AddLineIfExists(CardWords.GetCost(m_card), lines);
            }

            CardWords.AddLineIfExists(GetRarity(), lines);

            return lines;
        }

        private List<string> GetLinesForSideQuest()
        {
            var lines = new List<string>();
            lines.AddRange(GetHeader());

            CardWords.AddLineIfExists(GetDescription(), lines);
            CardWords.AddLineIfExists(GetQuestProgress(), lines);

            return lines;
        }

        private List<string> GetLinesForQuestline()
        {
            var lines = new List<string>();
            lines.AddRange(GetHeader());

            CardWords.AddLineIfExists(GetDescription(), lines);

            CardWords.AddLineIfExists(GetQuestProgress(), lines);
            CardWords.AddLineIfExists(GetQuestlinePart(), lines);
            lines.AddRange(GetQuestlineProgress());
            lines.AddRange(GetQuestReward());
            CardWords.AddLineIfExists(GetNextQuestlinePart(), lines);

            return lines;
        }

        // ---- Questlines, as the game writes them when you point at one (QuestlineProgressUI)

        // "Part 1" to "Part 3", and the one after it
        private string GetQuestlinePart() => QuestlinePart(0);

        private string GetNextQuestlinePart() => QuestlinePart(1);

        private string QuestlinePart(int later)
        {
            var quest = m_card.GetEntity();
            int part = quest.HasTag(GAME_TAG.QUESTLINE) ? quest.GetTag(GAME_TAG.QUESTLINE_PART) : 0;
            return part >= 1 && part <= 3 ? GameStrings.Get("GAMEPLAY_QUESTLINE_PART_" + (part + later)) : "";
        }

        // The two questlines that ask for one of each (a school of spell, a cost), with what's been played already
        private List<string> GetQuestlineProgress()
        {
            var quest = m_card.GetEntity();
            var lines = new List<string>();
            var needed = QuestlineRequirements(quest.GetCardId());
            var met = new[] { GAME_TAG.QUESTLINE_REQUIREMENT_MET_1, GAME_TAG.QUESTLINE_REQUIREMENT_MET_2, GAME_TAG.QUESTLINE_REQUIREMENT_MET_3 };
            for (int i = 0; i < needed.Length; i++)
            {
                lines.Add($"{GameStrings.Get(needed[i])} {Words.Get(quest.HasTag(met[i]) ? WordKey.OPTIONS_MENU_CHECKBOX_CHECKED : WordKey.OPTIONS_MENU_CHECKBOX_NOT_CHECKED)}");
            }
            return lines;
        }

        private static string[] QuestlineRequirements(string card)
        {
            switch (card)
            {
                case QuestlineProgressUI.SORCERERS_GAMBIT:
                case QuestlineProgressUI.STALL_FOR_TIME:
                case QuestlineProgressUI.REACH_THE_PORTAL_ROOM:
                    return new[] { "GLOBAL_SPELL_SCHOOL_FIRE", "GLOBAL_SPELL_SCHOOL_FROST", "GLOBAL_SPELL_SCHOOL_ARCANE" };
                case QuestlineProgressUI.SEEK_GUIDANCE:
                    return new[] { "GAMEPLAY_COST_2", "GAMEPLAY_COST_3", "GAMEPLAY_COST_4" };
                case QuestlineProgressUI.DISCOVER_THE_VOID_SHARD:
                    return new[] { "GAMEPLAY_COST_5", "GAMEPLAY_COST_6" };
                case QuestlineProgressUI.ILLUMINATE_THE_VOID:
                    return new[] { "GAMEPLAY_COST_7", "GAMEPLAY_COST_8" };
                default:
                    return new string[0];
            }
        }

        private string GetRarity()
        {
            return CardWords.GetRarity(m_card.GetEntity().GetEntityDef());
        }
    }
}
