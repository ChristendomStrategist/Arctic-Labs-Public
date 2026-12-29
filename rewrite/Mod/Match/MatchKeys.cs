using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The keys that are a match's own while a list is open in it (the game board, the play history, the minion pool, the
    // leaderboard while you shop): its letters, and in Duos the key for the last ping. They close the list and do what
    // they always do. Enter, Space, Tab, the arrows and the numbers stay the list's: they mustn't play a card behind it.
    internal static class MatchKeys
    {
        internal static bool AnyDown => KeyContext.Down.Any(IsForMatch);

        private static bool IsForMatch(KeyPress key) => !key.Control && !key.Option && !key.Command
            && (key.Code == KeyBinding.BATTLEGROUNDS_DUOS_READ_LAST_PINGED_CARD.Code || (key.Code.Length == 1 && Letters.Contains(key.Code)));

        // (Without the ones a match has no use for. Battlegrounds handles the clock separately.
        // Mercenaries has no mana, decks, secrets, weapons and heroes.)
        private static string Letters => MatchGame.IsPlayingBattlegrounds() ? "ABCDFGIJKLMNOPQRSTUVWY"
            : MercenariesWords.IsPlayingMercenaries() ? "BCEGIKLORY" : "ABCDEFGIJKLORSTUVWY";
    }
}
