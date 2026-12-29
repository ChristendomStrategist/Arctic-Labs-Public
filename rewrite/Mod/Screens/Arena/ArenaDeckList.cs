using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Your Arena deck so far, read from the Arena's main menu and while drafting
    internal static class ArenaDeckList
    {
        internal static string Count(CollectionDeck deck)
        {
            return Text.Get("ACCESSIBILITY_REWRITE_ARENA_DRAFT_COUNT", "{0} of {1} cards drafted", deck.GetTotalCardCount(), deck.GetMaxCardCount());
        }

        internal static string Description()
        {
            var deck = DraftManager.Get().GetDraftDeck();
            if (deck == null) return CommonWords.GLOBAL_PLEASE_WAIT;
            var result = Count(deck);
            var classes = deck.GetClasses()?.Where(c => c != TAG_CLASS.INVALID && c != TAG_CLASS.NEUTRAL).Distinct().Select(c => GameStrings.GetClassName(c));
            if (classes != null) foreach (var name in classes) result = SpokenText.CombineSentences(result, name);
            var power = deck.HeroPowerCardID;
            if (string.IsNullOrEmpty(power) && !string.IsNullOrEmpty(deck.HeroCardID)) power = GameUtils.GetHeroPowerCardIdFromHero(deck.HeroCardID);
            return string.IsNullOrEmpty(power) ? result : SpokenText.CombineSentences(result, DefLoader.Get()?.GetEntityDef(power)?.GetName());
        }

        // Reads it and gives the list, or says it's empty and gives null
        internal static UiList<DeckCardItem> Read(IUiComponent reader)
        {
            var draft = DraftManager.Get().GetDraftDeck();
            var cards = draft?.GetSlots().Select(slot => new DeckCardItem(reader, slot, false, draft)).ToList();
            if (cards == null || cards.Count == 0)
            {
                Ui.Output(reader, Words.Get(WordKey.ARENA_EMPTY_DECK));
                return null;
            }
            var deck = new UiList<DeckCardItem>(reader, cards);
            deck.StartReading();
            return deck;
        }
    }
}
