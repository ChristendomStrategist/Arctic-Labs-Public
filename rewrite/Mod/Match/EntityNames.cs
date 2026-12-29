using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace HearthstoneAccess
{
    // How a card or character is called when it's spoken about: "your Wisp", "your opponent's second Wisp", "2 Wisps"
    internal static class EntityNames
    {
        // ---- One of them

        // What it's called by itself: heroes and hero powers by their type, a card that's hidden as "card"
        internal static string GetName(Entity entity)
        {
            // (The mulligan says the heroes' real names, for Battlegrounds Duos)
            if ((entity.IsHero() && !GameState.Get().IsMulliganManagerActive()) || entity.IsHeroPower())
            {
                return GameStrings.GetCardTypeName(entity.GetCardType());
            }
            return entity.GetCardType() == TAG_CARDTYPE.INVALID ? CommonWords.GLOBAL_CARD : GetEntityName(entity);
        }

        internal static string GetEntityName(Entity entity)
        {
            return MatchGame.IsPlayingBattlegrounds() ? CardWords.GetInGameEntityNameWithPremium(entity) : SpokenName(entity);
        }

        // A Mercenaries ability's card name ends in its tier ("Crusader's Blow 1"); said without it
        internal static string SpokenName(Entity entity)
        {
            var name = entity?.GetName();
            if (name != null && (entity.IsLettuceAbility() || entity.IsLettuceEquipment()))
            {
                name = Regex.Replace(name, @"\s+\d+$", "");
            }
            return name;
        }

        // "your Wisp", "your opponent's Wisp", "the bartender's Wisp"
        internal static string GetFullName(Entity entity)
        {
            return Words.Format(Choose(entity, WordKey.GAMEPLAY_DIFF_PLAYER_ENTITY_FULL_NAME, WordKey.GAMEPLAY_DIFF_OPPONENT_ENTITY_FULL_NAME,
                WordKey.BATTLEGROUNDS_GAMEPLAY_DIFF_BARTENDER_ENTITY_FULL_NAME), GetName(entity));
        }

        // "your second Wisp", for telling apart things with the same name
        internal static string GetOrdinalFullName(Entity entity, int number)
        {
            return Words.Format(Choose(entity, WordKey.GAMEPLAY_DIFF_PLAYER_ENTITY_FULL_NAME_IN_LIST, WordKey.GAMEPLAY_DIFF_OPPONENT_ENTITY_FULL_NAME_IN_LIST,
                WordKey.BATTLEGROUNDS_GAMEPLAY_DIFF_BARTENDER_ENTITY_FULL_NAME_IN_LIST), Words.GetOrdinalNumber(number), GetName(entity));
        }

        private static WordKey Choose(Entity entity, WordKey mine, WordKey opponents, WordKey bartenders)
        {
            return entity.IsControlledByFriendlySidePlayer() ? mine : BattlegroundsGame.IsShopPhase() ? bartenders : opponents;
        }

        // With its order when others of the same name are in its zone
        internal static string GetFullNameInZone(Entity entity)
        {
            switch (entity.GetZone())
            {
                case TAG_ZONE.GRAVEYARD:
                case TAG_ZONE.INVALID:
                case TAG_ZONE.REMOVEDFROMGAME:
                case TAG_ZONE.SETASIDE:
                    return GetFullName(entity);
            }
            // A Mercenaries ability can resolve before it has a card or after leaving the zone.
            var cards = entity.GetCard()?.GetZone()?.GetCards();
            if (cards == null) return GetFullName(entity);
            var inZone = new List<Entity>(cards.Count);
            foreach (var card in cards)
            {
                var other = card?.GetEntity();
                if (other != null) inZone.Add(other);
            }
            return GetFullNameInList(entity, inZone);
        }

        internal static string GetFullNameInList(Entity entity, List<Entity> entities)
        {
            var name = GetFullName(entity);
            int number = 0;
            int count = 0;
            foreach (var other in entities)
            {
                if (GetFullName(other).Equals(name))
                {
                    count++;
                }
                if (other.GetEntityId() == entity.GetEntityId())
                {
                    number = count;
                }
            }
            return count <= 1 || number == 0 ? name : GetOrdinalFullName(entity, number);
        }

        // ---- Several

        // The mulligan's cards ("2 Wisps and Fireball"). From copies, because a card that's being replaced is hidden by
        // then.
        internal static string GetNames(List<Card> cards)
        {
            var names = new List<string>();
            foreach (var card in cards)
            {
                names.Add(GetEntityName(card.GetEntity().CopyForSpeech()));
            }
            return CountNames(names);
        }

        // "You drew X" or "You drew X and 2 Y"; null for no cards
        internal static string FormatZoneMovementText(List<string> names, WordKey one, WordKey several)
        {
            if (names.Count == 0)
            {
                return null;
            }
            return names.Count == 1 ? Words.Format(one, names[0]) : Words.Format(several, CountNames(names));
        }

        // Each name once, in order, with how many there are when it's more than one
        internal static string CountNames(IEnumerable<string> names)
        {
            var order = new List<string>();
            var counts = new Dictionary<string, int>();
            foreach (var name in names)
            {
                if (counts.TryGetValue(name, out var count))
                {
                    counts[name] = count + 1;
                }
                else
                {
                    counts[name] = 1;
                    order.Add(name);
                }
            }
            var hiddenCard = Words.Get(WordKey.GLOBAL_CARD);
            var separator = Words.Get(WordKey.FORMATTING_LIST_SEPARATOR);
            var finalSeparator = Words.Get(WordKey.FORMATTING_LIST_FINAL_SEPARATOR);
            var sb = new StringBuilder();
            for (int i = 0; i < order.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(i < order.Count - 1 ? $"{separator} " : $" {finalSeparator} ");
                }
                var name = order[i];
                int count = counts[name];
                if (name.Equals(hiddenCard))
                {
                    // "1 card", "2 cards"
                    sb.Append(Words.Format(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES, count, count > 1 ? Words.Get(WordKey.GLOBAL_CARD_PLURAL) : name));
                }
                else if (count > 1)
                {
                    sb.Append(Words.Format(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES, count, name));
                }
                else
                {
                    // The message starts with the count, which there isn't
                    sb.Append(Words.Format(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES, "", name).TrimStart());
                }
            }
            return sb.ToString();
        }
    }
}
