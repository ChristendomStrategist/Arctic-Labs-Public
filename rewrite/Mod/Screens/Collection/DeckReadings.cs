using System;
using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    internal static class DeckReadings
    {
        // A bar counts copies, including extras in an unfinished deck. The last bar is open-ended.
        internal static string ManaCurve(int[] counts)
        {
            var lines = new List<string>();
            for (int cost = 0; cost < counts.Length; ++cost)
            {
                if (counts[cost] == 0) continue;
                lines.Add(cost == counts.Length - 1
                    ? Text.Get("ACCESSIBILITY_REWRITE_DECK_CURVE_HIGH", "{0} or more mana, {1} |4(card,cards)", cost, counts[cost])
                    : Text.Get("ACCESSIBILITY_REWRITE_DECK_CURVE_COST", "{0} mana, {1} |4(card,cards)", cost, counts[cost]));
            }
            return lines.Count == 0 ? Words.Get(WordKey.ARENA_EMPTY_DECK)
                : lines.Aggregate(SpokenText.CombineSentences);
        }

        internal static void ReadCurve(IUiComponent speaker, CollectionDeck deck)
        {
            if (deck == null)
            {
                Ui.Output(speaker, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            var bars = new int[8];
            foreach (var slot in deck.GetSlots())
            {
                var card = slot.GetEntityDef();
                if (card == null)
                {
                    Ui.Output(speaker, CommonWords.GLOBAL_PLEASE_WAIT);
                    return;
                }
                bars[Math.Max(0, Math.Min(card.GetCost(), bars.Length - 1))] += slot.Count;
            }
            Ui.Output(speaker, ManaCurve(bars));
            var id = deck.HeroPowerCardID;
            if (string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(deck.HeroCardID)) id = GameUtils.GetHeroPowerCardIdFromHero(deck.HeroCardID);
            var power = string.IsNullOrEmpty(id) ? null : DefLoader.Get()?.GetEntityDef(id);
            if (power != null)
            {
                Ui.Output(speaker, SpokenText.CombineSentences(SpokenText.CombineWordsWithComma(power.GetName(), CardWords.GetCardCost(power.GetCost())), power.GetCardTextInHand()));
            }
        }

        // These are the progress bars and conditional names on the deck's own tiles.
        internal static IEnumerable<string> Requirements(CollectionDeck deck)
        {
            var seen = new HashSet<string>();
            foreach (var slot in deck.GetSlots())
            {
                if (!seen.Add(slot.CardID)) continue;
                var card = slot.GetEntityDef();
                if (card == null) continue;
                int goal = card.GetTag(GAME_TAG.DECK_BUILDER_BAR_AMOUNT);
                if (card.HasTag(GAME_TAG.SHOULD_TRACK_DECK_COST))
                    yield return Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_COST_OF_MINIONS_IN_DECK, deck.GetTotalDeckMinionCost(), goal);
                if (card.HasTag(GAME_TAG.SHOULD_TRACK_DECK_COST_COUNT))
                    yield return Text.Get("ACCESSIBILITY_REWRITE_DECK_DIFFERENT_COSTS", "{0}, {1} of {2} different costs", card.GetName(), deck.GetTotalDeckMinionCostCount(), goal);
                if (card.HasTag(GAME_TAG.MUG_ZEE))
                {
                    bool other = deck.HasOtherMinions(GAME_TAG.MUG_ZEE);
                    string name = deck.HasSpells() ? (other ? "NO_NAME" : "MUGS_NAME") : (other ? "ZEES_NAME" : "BOTH_NAMES");
                    yield return SpokenText.CombineWordsWithColon(card.GetName(), GameStrings.Get("GLUE_COLLECTION_SIDEBOARD_MUGZEE_" + name));
                }
            }
        }
    }
}
