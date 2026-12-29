using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // What a Battlegrounds player has besides their minions, as the game shows it next to their hero on the leaderboard
    // (PlayerLeaderboardPlayerOverlay): the hero power, the quest's reward, the trinkets and the buddy, a line each. It's
    // all in the tags the server gives their hero, with the numbers as they are in this game.
    internal static class PlayerPowers
    {
        // A purchased trinket can occupy a power slot even outside a trinket season.
        // The game marks it with 3 on the card, including when a second power uses
        // physical slot 4. Ordinary trinkets never fill an empty power slot.
        internal static bool IsOwnedTrinket(Entity entity) =>
            entity != null && entity.IsBattlegroundTrinket() && !entity.HasTag(GAME_TAG.BACON_IS_POTENTIAL_TRINKET);

        internal static bool IsPowerTrinket(Entity entity) =>
            IsOwnedTrinket(entity) && entity.GetTag(GAME_TAG.TAG_SCRIPT_DATA_NUM_6) == 3;

        internal static bool IsPowerReward(Entity entity) =>
            entity != null && entity.IsBattlegroundQuestReward() && entity.HasTag(GAME_TAG.BACON_IS_HEROPOWER_QUESTREWARD);

        internal static IZone Live(Player player)
        {
            var trinkets = ZoneMgr.Get().FindZonesOfType<ZoneBattlegroundTrinket>(player.GetSide())
                .Select(z => z.GetFirstCard()).Where(c => c != null && IsPowerTrinket(c.GetEntity()));
            var rewards = player.GetQuestRewardCards().Where(c => c != null && IsPowerReward(c.GetEntity()));
            return PowerRow(player, player.HeroPowerCards().Concat(trinkets).Concat(rewards));
        }

        // A normal reward and a hero power reward can both be in slot zero.
        // Keep each real card so Down, Enter and the arrow keys work on it.
        internal static IZone RewardRow(object owner, IEnumerable<Card> rewards, bool opposing = false) =>
            VirtualZone.For(owner, opposing ? "opposing quest rewards" : "quest rewards", rewards.Where(c => c != null && c.GetEntity() != null)
                .OrderByDescending(c => IsPowerReward(c.GetEntity()))
                .ThenBy(c => c.GetEntity().GetTag(GAME_TAG.ADDITIONAL_HERO_POWER_INDEX)));

        // Rebuild on P. A real replacement power wins if both cards briefly overlap.
        // W and Q build their own rows on demand so each card can appear in either list.
        internal static IZone PowerRow(object owner, IEnumerable<Card> cards, bool opposing = false) =>
            VirtualZone.ForHeroPowers(owner, cards
                .GroupBy(c => c.GetEntity()?.GetTag(GAME_TAG.ADDITIONAL_HERO_POWER_INDEX) ?? 0)
                .OrderBy(slot => slot.Key)
                .Select(slot => slot.FirstOrDefault(c => c.GetEntity()?.IsHeroPower() == true) ?? slot.First()), opposing);

        // For the leaderboard: after each one, the card that goes with it (the minion a trinket gives, say)
        internal static IEnumerable<string> All(Entity hero)
        {
            foreach (var item in HeroPowerCards(hero).Concat(QuestRewardCards(hero)).Concat(TrinketCards(hero)).Concat(BuddyCards(hero)))
            {
                yield return item.Line;
                foreach (var related in RelatedCards.InOneLine(item.Card))
                {
                    yield return related;
                }
            }
        }

        // The same information, in a single utterance on the leaderboard
        // and in individual lines when a card is opened with a Shift key.
        internal readonly struct Entry
        {
            internal readonly EntityBase Card;
            internal readonly string Title, Numbers, Description;
            internal string Line => Card == null ? null : PlayerPowers.Line(Title, Numbers, Description);

            internal Entry(EntityBase card, string kind, string numbers, string description)
            {
                Card = card;
                Title = PlayerPowers.Line(kind, card is Entity entity ? entity.GetName() : ((EntityDef)card).GetName());
                Numbers = numbers;
                Description = description;
            }
        }

        internal static IEnumerable<Entry> HeroPowers(Entity hero)
        {
            // Shift+P includes the replacement. All already lists it in the appropriate group.
            if (!Shown(hero)) yield break;
            var replacement = QuestReward(hero, true);
            if (replacement.Card == null) replacement = PowerTrinket(hero);
            if (replacement.Card != null) yield return replacement;
            foreach (var power in HeroPowerCards(hero)) yield return power;
        }

        // (The game's panel shows none of it in the tutorial)
        private static bool Shown(Entity hero) => hero != null && !(GameState.Get().GetGameEntity() is TB_BaconShop_Tutorial);

        private static IEnumerable<Entry> HeroPowerCards(Entity hero)
        {
            if (!Shown(hero))
            {
                yield break;
            }
            var kind = Words.Get(WordKey.GAMEPLAY_ZONE_PLAYER_HERO_POWER);
            // (A reward or a trinket that takes the hero power's place is said with the others instead)
            if (hero.GetTag(GAME_TAG.BACON_HERO_HEROPOWER_QUEST_REWARD_DATABASE_ID) == 0 && hero.GetTag(GAME_TAG.BACON_HEROPOWER_TRINKET_DATABASE_ID) == 0)
            {
                var power = EntityIn(hero, GAME_TAG.HERO_POWER_ENTITY) ?? OnTheBoard(hero);
                if (power != null)
                {
                    yield return Power(kind, power);
                }
                else
                {
                    var card = hero.HasTag(GAME_TAG.HERO_POWER) ? GameUtils.TranslateDbIdToCardId(hero.GetTag(GAME_TAG.HERO_POWER)) : GameUtils.GetHeroPowerCardIdFromHero(hero.GetCardId());
                    var def = string.IsNullOrEmpty(card) ? null : DefLoader.Get().GetEntityDef(card);
                    if (def != null)
                    {
                        yield return new Entry(def, kind, Gold(def, def.GetCost()), def.GetCardTextInHand());
                    }
                }
            }
            var second = EntityIn(hero, GAME_TAG.ADDITIONAL_HERO_POWER_ENTITY_1);
            if (second != null && !second.HasTag(GAME_TAG.BACON_DONT_DISPLAY_HP_IN_LEADERBOARD_OR_STATS))
            {
                yield return Power(kind, second);
            }
        }

        internal static string ReplacementText(Entity hero) =>
            RewardText(hero, true) ?? PowerTrinketText(hero);

        internal static string RewardText(Entity hero, bool power) =>
            Shown(hero) ? QuestReward(hero, power).Line : null;

        internal static IEnumerable<Entry> QuestRewardCards(Entity hero)
        {
            if (!Shown(hero)) yield break;
            var inPowersPlace = QuestReward(hero, true);
            if (inPowersPlace.Card != null) yield return inPowersPlace;
            var reward = QuestReward(hero, false);
            if (reward.Card != null) yield return reward;
        }

        private static Entry QuestReward(Entity hero, bool power)
        {
            if (power) return Reward(hero, GAME_TAG.BACON_HERO_HEROPOWER_QUEST_REWARD_DATABASE_ID, GAME_TAG.BACON_HERO_HEROPOWER_QUEST_REWARD_COMPLETED,
                GAME_TAG.BACON_HERO_HEROPOWER_QUEST_REWARD_SDN1, GAME_TAG.BACON_HERO_HEROPOWER_QUEST_REWARD_SDN2, GAME_TAG.BACON_HERO_HEROPOWER_QUEST_REWARD_ALT_TEXT,
                GAME_TAG.BACON_HERO_HEROPOWER_REWARD_MINION_TYPE, GAME_TAG.BACON_HERO_HEROPOWER_REWARD_CARD_DBID);
            return !GameState.Get().BattlegroundsAllowQuests() ? default : Reward(hero, GAME_TAG.BACON_HERO_QUEST_REWARD_DATABASE_ID, GAME_TAG.BACON_HERO_QUEST_REWARD_COMPLETED,
                GAME_TAG.BACON_HERO_QUEST_REWARD_SDN1, GAME_TAG.BACON_HERO_QUEST_REWARD_SDN2, GAME_TAG.BACON_HERO_QUEST_REWARD_ALT_TEXT,
                GAME_TAG.BACON_HERO_REWARD_MINION_TYPE, GAME_TAG.BACON_HERO_REWARD_CARD_DBID);
        }

        internal static string RewardStatus(bool earned) => earned
            ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_QUEST_REWARD_EARNED", "Quest reward, earned")
            : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_QUEST_REWARD_NOT_YET", "Quest reward, not earned yet");

        private static Entry Reward(Entity hero, GAME_TAG card, GAME_TAG completed, GAME_TAG number1, GAME_TAG number2, GAME_TAG otherText, GAME_TAG type, GAME_TAG otherCard)
        {
            if (hero.GetTag(card) == 0) return default;
            var def = Numbered(hero, card, new[] { (GAME_TAG.TAG_SCRIPT_DATA_NUM_1, number1), (GAME_TAG.TAG_SCRIPT_DATA_NUM_2, number2), (GAME_TAG.USE_ALTERNATE_CARD_TEXT, otherText) });
            if (def == null)
            {
                return default;
            }
            // (The panel has an effect over one whose quest isn't done yet)
            var kind = RewardStatus(hero.GetTag(completed) != 0);
            // A reward about a type of minion or a card has its name in the text
            var about = hero.GetTag(otherCard) != 0 ? GameDbf.Card.GetRecord(hero.GetTag(otherCard))?.Name?.GetString()
                : hero.GetTag(type) != 0 ? GameStrings.GetRaceNameBattlegrounds((TAG_RACE)hero.GetTag(type)) : null;
            return new Entry(def, kind, null, about == null ? def.GetCardTextInHand() : CardTextBuilder.GetDefaultCardTextInHand(def).Replace("{0}", about));
        }

        private static string PowerTrinketText(Entity hero) =>
            Shown(hero) && hero.GetTag(GAME_TAG.BACON_HEROPOWER_TRINKET_DATABASE_ID) > 0 ? PowerTrinket(hero).Line : null;

        private static Entry PowerTrinket(Entity hero) =>
            Trinket(hero, GAME_TAG.BACON_HEROPOWER_TRINKET_DATABASE_ID, GAME_TAG.BACON_HERO_HEROPOWER_TRINKET_LEADERBOARD_SDN1, GAME_TAG.BACON_HERO_HEROPOWER_TRINKET_LEADERBOARD_SDN2, GAME_TAG.BACON_HERO_HEROPOWER_TRINKET_LEADERBOARD_SDN3, GAME_TAG.BACON_HERO_HEROPOWER_TRINKET_LEADERBOARD_ALT_TEXT);

        internal static IEnumerable<Entry> TrinketCards(Entity hero)
        {
            if (!Shown(hero))
            {
                yield break;
            }
            var trinkets = new[]
            {
                PowerTrinket(hero),
                Trinket(hero, GAME_TAG.BACON_FIRST_TRINKET_DATABASE_ID, GAME_TAG.BACON_HERO_FIRST_TRINKET_LEADERBOARD_SDN1, GAME_TAG.BACON_HERO_FIRST_TRINKET_LEADERBOARD_SDN2, GAME_TAG.BACON_HERO_FIRST_TRINKET_LEADERBOARD_SDN3, GAME_TAG.BACON_HERO_FIRST_TRINKET_LEADERBOARD_ALT_TEXT),
                Trinket(hero, GAME_TAG.BACON_SECOND_TRINKET_DATABASE_ID, GAME_TAG.BACON_HERO_SECOND_TRINKET_LEADERBOARD_SDN1, GAME_TAG.BACON_HERO_SECOND_TRINKET_LEADERBOARD_SDN2, GAME_TAG.BACON_HERO_SECOND_TRINKET_LEADERBOARD_SDN3, GAME_TAG.BACON_HERO_SECOND_TRINKET_LEADERBOARD_ALT_TEXT),
            };
            foreach (var trinket in trinkets.Where(t => t.Card != null))
            {
                yield return trinket;
            }
        }

        private static Entry Trinket(Entity hero, GAME_TAG card, GAME_TAG number1, GAME_TAG number2, GAME_TAG number3, GAME_TAG otherText)
        {
            var def = Numbered(hero, card, new[] { (GAME_TAG.TAG_SCRIPT_DATA_NUM_1, number1), (GAME_TAG.TAG_SCRIPT_DATA_NUM_2, number2), (GAME_TAG.TAG_SCRIPT_DATA_NUM_3, number3), (GAME_TAG.USE_ALTERNATE_CARD_TEXT, otherText) });
            return def == null ? default : new Entry(def, GameStrings.Get("GLOBAL_CARDTYPE_TRINKET"), null, def.GetCardTextInHand());
        }

        internal static IEnumerable<Entry> BuddyCards(Entity hero)
        {
            if (!Shown(hero) || !GameState.Get().BattlegroundAllowBuddies() || hero.GetHeroBuddyCardId() == 0)
            {
                yield break;
            }
            var def = DefLoader.Get().GetEntityDef(hero.GetHeroBuddyCardId());
            if (def != null)
            {
                // (The panel has an effect over one they haven't got yet, and shows two when they have two)
                int count = hero.GetTag(GAME_TAG.BACON_PLAYER_NUM_HERO_BUDDIES_GAINED);
                var kind = Words.Get(WordKey.BATTLEGROUNDS_GAMEPLAY_ZONE_HERO_BUDDY);
                if (count != 1)
                {
                    kind = count == 0 ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_NOT_EARNED_YET", "{0}, not earned yet", kind) : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_HAS_SEVERAL", "{0}, {1} of them", kind, count);
                }
                yield return new Entry(def, kind, $"{def.GetATK()} {def.GetHealth()}", def.GetCardTextInHand());
            }
        }

        // ---- Reading them

        private static Entity EntityIn(Entity hero, GAME_TAG tag) => hero.HasTag(tag) ? GameState.Get().GetEntity(hero.GetTag(tag)) : null;

        // The hero power of a hero that's on the board: yours, or your opponent's during a fight
        private static Entity OnTheBoard(Entity hero)
        {
            var player = hero.GetController();
            return player != null && player.GetHero() == hero && player.GetTag(GAME_TAG.PLAYER_ID) == hero.GetTag(GAME_TAG.PLAYER_ID) ? player.GetHeroPower() : null;
        }

        // The card a tag of the hero names, with the numbers it has for them (a copy, as the panel does)
        private static EntityDef Numbered(Entity hero, GAME_TAG card, (GAME_TAG Tag, GAME_TAG Source)[] numbers)
        {
            int id = hero.GetTag(card);
            var def = id == 0 ? null : DefLoader.Get().GetEntityDef(id)?.Clone();
            foreach (var number in numbers)
            {
                if (hero.GetTag(number.Source) != 0)
                {
                    def?.SetTag(number.Tag, hero.GetTag(number.Source));
                }
            }
            return def;
        }

        // (Not GetCardTextInHand: it's empty for a card whose picture isn't loaded, as another player's may not be)
        private static Entry Power(string kind, Entity power) => new Entry(power, kind, Gold(power, power.GetCost()), power.GetCardTextBuilder().BuildCardTextInHand(power));

        private static string Gold(EntityBase power, int cost)
        {
            return power.HasTag(GAME_TAG.HIDE_COST) || power.HasTag(GAME_TAG.HIDE_STATS) ? null : Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_COST, cost);
        }

        // "Hero Power. I Spy. 2 gold. Discover ..."
        private static string Line(params string[] parts) => parts.Where(part => !string.IsNullOrEmpty(part)).Aggregate("", SpokenText.CombineSentences);
    }
}
