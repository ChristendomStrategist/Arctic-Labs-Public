using System;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Where a quest is played: most event quests and the tavern guide's have a button that goes there, following the link
    // in their data ("hearthstone://battlegrounds/duos"). What each link opens is in DeepLinkManager.InternalExecuteDeepLink.
    internal static class QuestPlaces
    {
        private const string Start = "hearthstone://";

        internal static string[] Parts(string link) =>
            link != null && link.StartsWith(Start) ? link.Substring(Start.Length).Split('/') : new[] { "" };

        // The place in the game's words, or null for a link that leads nowhere (Duels, which the game no longer has)
        internal static string NameOf(string link)
        {
            var parts = Parts(link);
            switch (parts[0])
            {
                case "ranked":
                    return GameStrings.Get("GLOBAL_RANKED");
                case "battlegrounds":
                    return parts.Length > 1 && parts[1] == "duos" ? Text.Get("ACCESSIBILITY_REWRITE_QUESTS_PLACE_DUOS", "Battlegrounds Duos") : GameStrings.Get("GLOBAL_BATTLEGROUNDS");
                case "arena":
                    return GameStrings.Get("GLOBAL_ARENA");
                case "tb":
                case "tavernbrawl":
                    return GameStrings.Get("GLOBAL_TAVERN_BRAWL");
                case "lettuce":
                case "mercenaries":
                    return GameStrings.Get("GLOBAL_MERCENARIES");
                case "adventure":
                    return GameStrings.Get("GLUE_ADVENTURE");
                case "practice":
                    return GameStrings.Get("GLUE_PRACTICE");
                case "cm":
                case "collectionmanager":
                    return GameStrings.Get("GLUE_TOOLTIP_BUTTON_COLLECTION_HEADLINE");
                case "packopening":
                    return GameStrings.Get("GLUE_OPEN_PACKS");
                case "store":
                    return GameStrings.Get("GLUE_TOOLTIP_BUTTON_STORE_HEADLINE");
                default:
                    return null;
            }
        }

        // Goes there the way the game's button does (go). A mode that's locked, over or not downloaded doesn't open, and
        // the game says nothing about it.
        internal static void Go(IUiComponent speaker, string link, Action go)
        {
            ModLog.Info("quest: going to " + link);
            go();
            bool opens = GameUi.SceneChanging() || Parts(link)[0] == "store"; // (the shop opens over the screen you're on)
            Ui.Output(speaker, opens ? CommonWords.GLOBAL_LOADING : Text.Get("ACCESSIBILITY_REWRITE_QUESTS_PLACE_CLOSED", "That can't be opened right now"));
        }
    }
}
