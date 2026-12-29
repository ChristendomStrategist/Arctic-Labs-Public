using System;
using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // What Bob's Tavern asks for its cards. A spell always shows its price. A minion shows one only once a card changed
    // it (Hostile Haggler, Crooked Banker); when, and the sum, are the game's own rule: Actor.ShouldHideCost and
    // Actor.UpdateCostTextMesh. Entities, not cards: the snapshots from before and after a change are compared.
    internal static class TavernPrices
    {
        // (The game's own number for a minion nothing says otherwise about)
        private const int MINION_PRICE = 3;
        // Client 37.2 leaves this tag unnamed. On a buy action it identifies
        // the minion being sold. A spent action can still be present at cost 0.
        private const GAME_TAG OfferedMinion = (GAME_TAG)2442;

        private static bool IsForSale(Entity entity)
        {
            return BattlegroundsGame.IsShopPhase() && entity != null && entity.GetZone() == TAG_ZONE.PLAY
                && !entity.IsControlledByFriendlySidePlayer() && (entity.IsMinion() || entity.IsBaconSpell())
                // (Timewarped cards cost Chronum, which they always say)
                && entity.GetAlternateCost() != TAG_CARD_ALTERNATE_COST.ALT_TAVERN_COIN
                && !entity.HasTag(GAME_TAG.HIDE_COST) && !entity.HasTag(GAME_TAG.HIDE_STATS);
        }

        // Leeching Felhound, or a minion under Demonic Tapestry
        internal static bool CostsHealth(Entity entity) => IsForSale(entity) && entity.HasTag(GAME_TAG.BACON_COSTS_HEALTH_TO_BUY);

        private static bool ShowsNumber(Entity minion)
        {
            return minion.HasTag(GAME_TAG.BACON_SHOW_OVERRIDEN_MINION_COST)
                && (minion.HasTag(GAME_TAG.BACON_OVERRIDE_BG_COST) || minion.HasTag(GAME_TAG.BACON_REDUCE_BUY_COST));
        }

        private static int Amount(Entity entity)
        {
            if (!entity.IsMinion())
            {
                return entity.GetCost();
            }
            if (!ShowsNumber(entity))
            {
                return UsualMinionPrice();
            }
            int price = entity.HasTag(GAME_TAG.BACON_OVERRIDE_BG_COST) ? entity.GetTag(GAME_TAG.BACON_OVERRIDE_BG_COST) : MINION_PRICE;
            return Math.Max(0, price - entity.GetTag(GAME_TAG.BACON_REDUCE_BUY_COST));
        }

        // The area a minion is dragged to costs what buying one does (2 with Millhouse Manastorm)
        private static int UsualMinionPrice()
        {
            var area = GameState.Get().GetEntityMap().Values.FirstOrDefault(e => e.GetCardId() == "TB_BaconShop_DragBuy"
                && !e.HasTag(OfferedMinion) && e.IsControlledByFriendlySidePlayer());
            return area != null && area.HasTag(GAME_TAG.COST) ? area.GetCost() : MINION_PRICE;
        }

        // "2 gold", "3 health"
        private static string Price(Entity entity)
            => FormatPrice(entity, Amount(entity));

        private static string FormatPrice(Entity entity, int amount)
        {
            var key = entity.HasTag(GAME_TAG.BACON_COSTS_HEALTH_TO_BUY) ? WordKey.READ_HERO_CARD_HEALTH : WordKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_COST;
            return Words.Format(key, amount);
        }

        // The line on a minion for sale: "2 gold", "costs 3 health"; null when it shows no price of its own
        internal static string LineFor(Entity minion)
        {
            if (!IsForSale(minion))
            {
                return null;
            }
            // Only consult today's buy action when reading a live card. It
            // wouldn't tell us what the same card cost in a previous snapshot.
            int cost = 0;
            if (!ShowsNumber(minion) && minion.IsMinion() && minion.GetEntityId() > 0)
            {
                int id = minion.GetEntityId();
                var offer = GameState.Get().GetEntityMap().Values.LastOrDefault(e => e.GetTag(OfferedMinion) == id && e.IsControlledByFriendlySidePlayer());
                cost = offer?.GetCost() ?? 0;
            }
            if (CostsHealth(minion))
            {
                // (Not just "3 health", which would be the minion's own)
                return Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_COSTS", "costs {0}", cost > 0 ? FormatPrice(minion, cost) : Price(minion));
            }
            if (ShowsNumber(minion)) return Price(minion);
            return cost > 0 && cost != MINION_PRICE ? FormatPrice(minion, cost) : null;
        }

        // The new price of a card for sale, or null when it's the same as before
        internal static string Change(Entity before, Entity after)
        {
            if (!IsForSale(before) || !IsForSale(after) || MatchPlay.IsHiddenByTavernFilter(after.GetCard()))
            {
                return null;
            }
            var price = Price(after);
            return price != Price(before) ? price : null;
        }

        // Cards that came into the tavern at another price than the one they have on their own: "Alleycat costs 2 gold".
        // Nothing when every minion has the same one (an anomaly or a hero power, which already says so).
        internal static List<string> OfNewCards(IEnumerable<Entity> cards)
        {
            var ret = new List<string>();
            var shown = cards.Where(c => IsForSale(c) && !MatchPlay.IsHiddenByTavernFilter(c.GetCard())).ToList();
            var minions = shown.Where(c => c.IsMinion()).ToList();
            bool allAlike = minions.Count > 1 && minions.Select(Price).Distinct().Count() == 1;
            foreach (var price in shown.Where(c => IsUnusual(c) && !(allAlike && c.IsMinion())).GroupBy(Price))
            {
                var names = price.Select(EntityNames.GetEntityName).ToList();
                ret.Add(names.Count == 1
                    ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_CARD_COSTS", "{0} costs {1}", names[0], price.Key)
                    : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_CARDS_COST", "{0} cost {1}", EntityNames.CountNames(names), price.Key));
            }
            return ret;
        }

        // (Cut-rate Crewman always costs 2, as its text says: not worth a line each time it comes by)
        private static bool IsUnusual(Entity entity)
        {
            var def = entity.GetEntityDef();
            if (def == null)
            {
                return false;
            }
            if (entity.HasTag(GAME_TAG.BACON_COSTS_HEALTH_TO_BUY) != def.HasTag(GAME_TAG.BACON_COSTS_HEALTH_TO_BUY))
            {
                return true;
            }
            if (!entity.IsMinion())
            {
                return entity.GetCost() != def.GetCost();
            }
            return ShowsNumber(entity) && Amount(entity) != (def.HasTag(GAME_TAG.BACON_OVERRIDE_BG_COST) ? def.GetTag(GAME_TAG.BACON_OVERRIDE_BG_COST) : MINION_PRICE);
        }
    }
}
