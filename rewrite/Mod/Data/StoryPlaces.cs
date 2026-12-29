using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Where a story quest, an event or a Tavern Brawl in the Journal's book is played: what the button on its page
    // (SpjGameModeButton) goes to, and why it can't be pressed
    internal static class StoryPlaces
    {
        private const string Start = "hearthstone://";

        private static readonly Dictionary<SpjGameMode, string> s_links = new Dictionary<SpjGameMode, string>
        {
            { SpjGameMode.ARENA, "arena" },
            { SpjGameMode.TAVERN_BRAWL, "tavernbrawl" },
            { SpjGameMode.BATTLEGROUNDS, "battlegrounds" },
            { SpjGameMode.SOLO_ADVENTURES, "adventure" },
            { SpjGameMode.MERCENARIES, "mercenaries" },
            { SpjGameMode.RANKED_STANDARD, "ranked/FT_STANDARD" },
            { SpjGameMode.RANKED_WILD, "ranked/FT_WILD" },
            { SpjGameMode.RANKED_CLASSIC, "ranked/FT_CLASSIC" },
        };

        private static readonly Dictionary<SpjGameMode, Box.ButtonType> s_boxButtons = new Dictionary<SpjGameMode, Box.ButtonType>
        {
            { SpjGameMode.ARENA, Box.ButtonType.ARENA },
            { SpjGameMode.TAVERN_BRAWL, Box.ButtonType.TAVERN_BRAWL },
            { SpjGameMode.BATTLEGROUNDS, Box.ButtonType.BACON },
            { SpjGameMode.SOLO_ADVENTURES, Box.ButtonType.GAME_MODES },
            { SpjGameMode.MERCENARIES, Box.ButtonType.GAME_MODES },
            { SpjGameMode.RANKED_STANDARD, Box.ButtonType.TRADITIONAL },
            { SpjGameMode.RANKED_WILD, Box.ButtonType.TRADITIONAL },
            { SpjGameMode.RANKED_CLASSIC, Box.ButtonType.TRADITIONAL },
        };

        // The page's own link, or its mode's. Null: it has no button.
        internal static string LinkOf(SpjGameMode mode, string own = null)
        {
            if (mode == SpjGameMode.INVALID)
            {
                return null;
            }
            if (string.IsNullOrWhiteSpace(own))
            {
                return s_links.TryGetValue(mode, out var link) ? Start + link : null;
            }
            return own.StartsWith(Start, StringComparison.OrdinalIgnoreCase) ? Start + own.Substring(Start.Length) : Start + own;
        }

        // Null when it can be played now
        internal static string WhyLocked(SpjGameMode mode)
        {
            if (s_boxButtons.TryGetValue(mode, out var button) && Box.Get()?.GetRailroadManager()?.ShouldDisableButtonType(button) == true)
            {
                return GameStrings.Get("GLUE_TOOLTIP_BUTTON_DISABLED_DESC");
            }
            bool unlocked = SpjUtils.IsRankedGameMode(mode) ? GameUtils.HasCompletedApprentice()
                : SpjUtils.TryGetUnlockableGameMode(mode, out var toUnlock) && GameModeUtils.HasUnlockedMode(toUnlock);
            if (!unlocked)
            {
                return GameStrings.Format("GLUE_GAME_MODE_LOCKED_APPRENTICE_COMPLETION_REQUIRED", SpjUtils.GetGameModeDisplayName(mode));
            }
            var brawl = TavernBrawlManager.Get();
            return mode == SpjGameMode.TAVERN_BRAWL && brawl != null && !brawl.IsTavernBrawlActive(brawl.CurrentBrawlType)
                ? GameStrings.Get("GLOBAL_FRIENDLIST_CHALLENGE_TOOLTIP_NO_TAVERN_BRAWL") : null;
        }

        internal static void Go(IUiComponent speaker, string link)
        {
            QuestPlaces.Go(speaker, link, () => DeepLinkManager.ExecuteDeepLink(QuestPlaces.Parts(link), DeepLinkManager.DeepLinkSource.SPJ, 0));
        }
    }
}
