using HearthstoneAccess.Core;
using System.Collections.Generic;

namespace HearthstoneAccess
{
    class CardWords
    {
        internal static string GetType(TAG_CARDTYPE type)
        {
            return type == TAG_CARDTYPE.HERO_POWER ? Words.Get(WordKey.GAMEPLAY_ZONE_PLAYER_HERO_POWER) : GameStrings.GetCardTypeName(type); // (the game's own is "HeroPower")
        }

        // GetRaceText supplies the school on spells. Read it with the localized type
        // in one arrow step, while leaving minion races and factions on their own lines.
        internal static void AddTypeLines(List<string> lines, TAG_CARDTYPE type, string raceOrSchool,
            string faction = null, bool showType = true)
        {
            string kind = showType ? GetType(type) : null;
            if ((type == TAG_CARDTYPE.SPELL || type == TAG_CARDTYPE.BATTLEGROUND_SPELL)
                && !string.IsNullOrWhiteSpace(raceOrSchool) && !string.IsNullOrWhiteSpace(kind))
            {
                kind = Text.Get("ACCESSIBILITY_REWRITE_CARD_SPELL_SCHOOL", "{0} {1}", raceOrSchool, kind);
            }
            else
            {
                AddLineIfExists(raceOrSchool, lines);
            }
            AddLineIfExists(faction, lines);
            AddLineIfExists(kind, lines);
        }

        internal static string GetRarity(EntityDef entityDef)
        {
            if (entityDef.IsElite())
            {
                // All elite cards are legendary at the moment. Legendary cards like Cairne Bloodhoof are elite but have
                // their rarity set to invalid for some reason
                return GameStrings.GetRarityText(TAG_RARITY.LEGENDARY);
            }

            var rarity = entityDef.GetRarity();

            if (rarity == TAG_RARITY.INVALID || rarity == TAG_RARITY.FREE)
            {
                return "";
            }

            return GameStrings.GetRarityText(rarity);
        }

        internal static string GetSet(EntityDef entityDef)
        {
            return GameStrings.GetCardSetNameShortened(entityDef.GetCardSet());
        }

        internal static List<string> GetLinesForNormalEntityDef(EntityDef entityDef, TAG_PREMIUM premiumType, string className = null, bool readOwned = false, int numCopies = 0)
        {
            var ret = new List<string>();

            ret.Add(GetNameWithPremium(entityDef.GetName(), premiumType)); // Golden/Diamond/Signature edition

            if (readOwned)
            {
                AddOwnedLine(ret, numCopies);
            }

            if (className != null)
            {
                ret.Add(className); // We don't always want to show the class name but it's useful sometimes e.g. pack opening
            }

            AddLineIfExists(GetEntityDefCost(entityDef), ret);
            AddLineIfExists(GetRunes(entityDef), ret);

            AddLineIfExists(GetResourcesForEntityDef(entityDef), ret); // Resources
            AddLineIfExists(entityDef.GetCardTextInHand(), ret); // Description
            AddTypeLines(ret, entityDef.GetCardType(), entityDef.GetRaceText(), GetFaction(entityDef));

            AddLineIfExists(GetRarity(entityDef), ret); // Legendary, elite, etc.

            return ret;
        }

        internal static void AddOwnedLine(List<string> lines, int numCopies)
        {
            if (numCopies > 0)
            {
                lines.Add(GameStrings.Get("GLUE_COLLECTION_MANAGER_SEARCH_OWNED"));
            }
            else
            {
                lines.Add(GameStrings.Get("GLUE_COLLECTION_MANAGER_SEARCH_MISSING"));
            }
        }

        internal static void AddLineIfExists(string line, List<string> lines)
        {
            if (line == null || line.Length == 0)
            {
                return;
            }

            lines.Add(line);
        }

        internal static string GetResourcesForEntityDef(EntityDef entityDef)
        {
            if (entityDef.GetCardType() == TAG_CARDTYPE.MINION)
            {
                return Words.Format(WordKey.READ_CARD_ATK_HEALTH, entityDef.GetATK(), entityDef.GetHealth());
            }
            else if (entityDef.GetCardType() == TAG_CARDTYPE.WEAPON)
            {
                return Words.Format(WordKey.READ_CARD_ATK_DURABILITY, entityDef.GetATK(), entityDef.GetHealth());
            }
            else if (entityDef.GetCardType() == TAG_CARDTYPE.LOCATION)
            {
                // This is internally tracked as health, but most game literature refers to it as durability so we do
                // too
                return Words.Format(WordKey.READ_CARD_DURABILITY, entityDef.GetHealth());
            }
            else if (entityDef.GetCardType() == TAG_CARDTYPE.HERO)
            {
                var atk = entityDef.GetATK();
                var hp = entityDef.GetHealth();
                var armor = entityDef.GetArmor();

                var stats = new List<string>();

                if (atk > 0)
                {
                    stats.Add(Words.Format(WordKey.READ_HERO_CARD_ATK, atk));
                }
                if (armor > 0)
                {
                    stats.Add(Words.Format(WordKey.READ_HERO_CARD_ARMOR, armor));
                }

                stats.Add(Words.Format(WordKey.READ_HERO_CARD_HEALTH, hp));

                return SpokenText.HumanizeList(stats);
            }
            else
            {
                return "";
            }
        }

        public static List<string> GetHeroPowerCardLinesForHeroCard(string heroCardId)
        {
            var ret = new List<string>();

            var heroPowerCardId = GameUtils.GetHeroPowerCardIdFromHero(heroCardId);
            EntityDef entityDef = DefLoader.Get().GetEntityDef(heroPowerCardId);
            if (entityDef == null)
            {
                return ret; // a hero without a hero power of its own
            }
            var heroPowerName = entityDef.GetName();

            ret.Add(SpokenText.CombineSentences(Words.Get(WordKey.GAMEPLAY_ZONE_PLAYER_HERO_POWER), heroPowerName));

            AddLineIfExists(GetEntityDefCost(entityDef), ret);
            AddLineIfExists(entityDef.GetCardTextInHand(), ret);

            return ret;
        }

        public static List<string> GetHeroBuddyCardLinesForHeroCard(Entity heroCard)
        {
            var ret = new List<string>();

            var heroBuddyCardId = heroCard.GetHeroBuddyCardId();
            EntityDef entityDef = DefLoader.Get().GetEntityDef(heroBuddyCardId);
            var buddyName = entityDef.GetName();

            ret.Add(SpokenText.CombineSentences(Words.Get(WordKey.BATTLEGROUNDS_GAMEPLAY_ZONE_HERO_BUDDY), buddyName));

            ret.Add($"{entityDef.GetATK()} {entityDef.GetHealth()}");

            AddLineIfExists(entityDef.GetCardTextInHand(), ret);

            AddLineIfExists(entityDef.GetRaceText(), ret);

            ret.Add(Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_TIER, entityDef.GetTag(GAME_TAG.TECH_LEVEL)));

            return ret;
        }

        internal static string GetEntityDefCost(EntityDef entityDef)
        {
            if (entityDef.HasTag(GAME_TAG.HIDE_STATS) || entityDef.HasTag(GAME_TAG.HIDE_COST))
            {
                return null;
            }

            return CostWords(entityDef, entityDef.GetCost());
        }

        public static string GetRunes(EntityDef entityDef)
        {
            return Runes(entityDef.GetRuneCost());
        }

        // "2 blood and 1 frost"
        public static string Runes(RunePattern runes)
        {
            var said = new List<string>();
            void Add(int count, WordKey rune)
            {
                if (count > 0)
                {
                    said.Add(count + " " + Words.Get(rune));
                }
            }
            Add(runes.Blood, WordKey.READ_CARD_RUNE_BLOOD);
            Add(runes.Frost, WordKey.READ_CARD_RUNE_FROST);
            Add(runes.Unholy, WordKey.READ_CARD_RUNE_UNHOLY);
            return SpokenText.HumanizeList(said);
        }

        public static List<string> GetQuestRewardCardLines(Entity questEnt, string cardId)
        {
            var ret = new List<string>();

            EntityDef entityDef = DefLoader.Get().GetEntityDef(cardId);
            var cardName = entityDef.GetName();

            ret.Add(Words.Format(WordKey.UI_QUEST_REWARD_DESCRIPTION, cardName));

            if (!entityDef.HasTag(GAME_TAG.HIDE_STATS) && !entityDef.HasTag(GAME_TAG.HIDE_COST))
            {
                AddLineIfExists(GetEntityDefCost(entityDef), ret);
            }

            CardWords.AddLineIfExists(GetResources(entityDef), ret);

            var formattedText = MatchGame.FormatDynamicQuestRewardText(questEnt, entityDef);
            var text = formattedText != null ? formattedText : entityDef.GetCardTextInHand();
            CardWords.AddLineIfExists(text, ret);

            AddTypeLines(ret, entityDef.GetCardType(), entityDef.GetRaceText());

            CardWords.AddLineIfExists(GetRarity(entityDef), ret);

            return ret;
        }

        private static string GetResources(EntityDef entityDef)
        {
            if (entityDef.IsMinion())
            {
                var atk = entityDef.GetATK();
                var hp = entityDef.GetHealth();
                return Words.Format(WordKey.READ_CARD_ATK_HEALTH, atk, hp);
            }
            else if (entityDef.IsWeapon())
            {
                var atk = entityDef.GetATK();
                var durability = entityDef.GetHealth();
                return Words.Format(WordKey.READ_CARD_ATK_DURABILITY, atk, durability);
            }
            else
            {
                return "";
            }
        }

        internal static string GetQuestProgressLine(Entity entity)
        {
            var curProgress = entity.GetTag(GAME_TAG.QUEST_PROGRESS);
            var questProgressTotal = entity.GetTag(GAME_TAG.QUEST_PROGRESS_TOTAL);

            return Words.Format(WordKey.TOAST_QUEST_PROGRESS_TOAST_PROGRESS, curProgress, questProgressTotal);
        }

        internal static string GetInGameCardNameWithPremium(Card card)
        {
            return GetInGameEntityNameWithPremium(card.GetEntity());
        }

        internal static string GetInGameEntityNameWithPremium(Entity entity)
        {
            var entityName = entity.GetName();
            var premiumType = entity.GetPremiumType();

            if (premiumType == TAG_PREMIUM.GOLDEN)
            {
                return Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_PREMIUM_GOLDEN, entityName);
            }
            else
            {
                return entityName;
            }
        }

        internal static string GetRewardCardIDFromQuestCardID(Entity entity)
        {
            return QuestController.GetRewardCardIDFromQuestCardID(entity);
        }

        internal static string GetNameWithPremium(string name, TAG_PREMIUM premiumType)
        {
            switch (premiumType)
            {
                case TAG_PREMIUM.GOLDEN:
                    return Words.Format(WordKey.READ_COLLECTION_CARD_NAME_GOLDEN, name);
                case TAG_PREMIUM.DIAMOND:
                    return Words.Format(WordKey.READ_COLLECTION_CARD_NAME_DIAMOND, name);
                case TAG_PREMIUM.SIGNATURE:
                    return Words.Format(WordKey.READ_COLLECTION_CARD_NAME_SIGNATURE, name);
                default:
                    return name;
            }
        }

        internal static string GetCardCost(int cost)
        {
            return Words.Format(WordKey.READ_CARD_COST, cost);
        }

        internal static string GetCardPackName(int packId)
        {
            BoosterDbfRecord record = GameDbf.Booster.GetRecord(packId);

            if (record == null)
            {
                return null;
            }

            var name = record.Name?.GetString();

            if (name == null || name.Length == 0)
            {
                if (record.Field<string>("m_noteDesc") != null && record.Field<string>("m_noteDesc").Length > 0)
                {
                    // e.g. standard warrior pack from BoH Garrosh
                    return record.Field<string>("m_noteDesc");
                }

                return null;
            }

            return name;
        }

        internal static bool ShouldShowFavoriteHeroText(EntityDef entityDef)
        {
            if (entityDef == null)
            {
                return false;
            }

            TAG_CLASS @class = entityDef.GetClass();
            string cardId = entityDef.GetCardId();

            return CollectionManager.Get().GetCountOfOwnedHeroesForClass(@class) > 1 && CollectionManager.Get().IsFavoriteHero(cardId);
        }

        internal static bool HasHiddenStats(Entity card)
        {
            return card.HasTag(GAME_TAG.HIDE_STATS);
        }

        internal static bool IsConcealedSecret(Entity card)
        {
            if (!card.IsSecret() || card.IsControlledByFriendlySidePlayer()) return false;
            // A visible spell in the hand is readable. Once it's played the secret is hidden.
            return card.GetZone() != TAG_ZONE.HAND || (!card.IsRevealed() && card.GetController()?.IsRevealed() != true);
        }

        internal static bool IsCursed(Entity entity)
        {
            if (entity == null)
            {
                return false;
            }

            return entity.HasTag(GAME_TAG.EVIL_GLOW);
        }

        internal static bool IsReady(Card card)
        {
            if (card.GetEntity().IsLocation())
            {
                return (card.GetEntity().GetZone() == TAG_ZONE.PLAY) && (!card.GetEntity().IsExhausted());
            }

            var actorStateType = card?.GetActor()?.GetActorStateType();

            return actorStateType == ActorStateType.CARD_POWERED_UP || actorStateType == ActorStateType.CARD_COMBO;
        }

        // A Titan's or an Old God's ability that can't be used again: the game puts it in chains
        internal static bool IsLockedAbility(Entity entity) => entity != null && entity.HasTag(GAME_TAG.LITERALLY_UNPLAYABLE) && entity.GetParentEntity()?.IsActivatableMinion() == true;

        internal static string Locked(string ability) => Text.Get("ACCESSIBILITY_REWRITE_CARD_ABILITY_LOCKED", "{0}, locked", ability);

        internal static bool IsSilencedMinion(Entity entity)
        {
            if (entity == null)
            {
                return false;
            }

            if (entity.GetCardType() != TAG_CARDTYPE.MINION || entity.GetZone() != TAG_ZONE.PLAY)
            {
                return false;
            }

            return entity.IsSilenced();
        }

        internal static string GetCost(Card card)
        {
            return IsCostHidden(card) ? "" : CostWords(card.GetEntity(), card.GetEntity().GetCost());
        }

        internal static string CostWords(EntityBase card, int cost)
        {
            // The real-time health flag covers BOTH players' health. Check the payer first.
            var currency = card.GetAlternateCost();
            if (currency == TAG_CARD_ALTERNATE_COST.OPPONENTS_HEALTH)
            {
                return Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_COST_OPPOSING_HEALTH", "{0} of the opponent's health", cost);
            }
            if (card is Entity live && (live.GetRealTimeCardCostsHealth() || TavernPrices.CostsHealth(live)))
                currency = TAG_CARD_ALTERNATE_COST.HEALTH;
            WordKey unit = currency switch
            {
                TAG_CARD_ALTERNATE_COST.ARMOR => WordKey.READ_HERO_CARD_ARMOR,
                TAG_CARD_ALTERNATE_COST.CORPSES => WordKey.GAMEPLAY_READ_CORPSES,
                TAG_CARD_ALTERNATE_COST.HEALTH => WordKey.READ_HERO_CARD_HEALTH,
                TAG_CARD_ALTERNATE_COST.ALT_TAVERN_COIN => WordKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_CHRONUM_COST,
                _ => MatchGame.IsPlayingBattlegrounds() ? WordKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_COST : WordKey.READ_CARD_COST,
            };
            return Words.Format(unit, cost);
        }

        internal static bool IsCostHidden(Card card)
        {
            return AreStatsHidden(card) || card.GetEntity().HasTag(GAME_TAG.HIDE_COST);
        }

        internal static bool AreStatsHidden(Card card)
        {
            return card.GetEntity().HasTag(GAME_TAG.HIDE_STATS);
        }

        internal static bool IsAttackHidden(Card card)
        {
            return AreStatsHidden(card) || card.GetEntity().HasTag(GAME_TAG.HIDE_ATTACK);
        }

        internal static bool IsHealthHidden(Card card)
        {
            return AreStatsHidden(card) || card.GetEntity().HasTag(GAME_TAG.HIDE_HEALTH);
        }

        internal static bool IsArmorHidden(Card card)
        {
            return AreStatsHidden(card);
        }

        internal static string GetAnomalyText(int anomalyId)
        {
            var entityDef = DefLoader.Get().GetEntityDef(anomalyId);
            return Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_ANOMALY, entityDef.GetName(), entityDef.GetCardTextInHand());
        }

        internal static string GetCardPingedText(Actor actor)
        {
            // (One that just left Bob's Tavern has no actor)
            if (actor != null && GameMgr.Get().IsBattlegroundDuoGame() && actor.GetActivePingType() != TEAMMATE_PING_TYPE.INVALID)
            {
                return Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_CARD_PINGED_LINE, BattlegroundsPlay.GetPingName(actor.GetActivePingType()));
            }
            return null;
        }

        internal static string GetFaction(EntityDef entityDef)
        {
            string key = null;
            if (entityDef.HasTag(GAME_TAG.PROTOSS))
            {
                key = "GLOBAL_KEYWORD_PROTOSS";
            }
            if (entityDef.HasTag(GAME_TAG.TERRAN))
            {
                key = "GLOBAL_KEYWORD_TERRAN";
            }
            if (entityDef.HasTag(GAME_TAG.ZERG))
            {
                key = "GLOBAL_KEYWORD_ZERG";
            }
            return key != null ? GameStrings.Get(key) : null;
        }
    }
}
