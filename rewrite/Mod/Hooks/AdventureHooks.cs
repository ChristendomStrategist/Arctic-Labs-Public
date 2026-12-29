using static HearthstoneAccess.Hooks;

namespace HearthstoneAccess
{
    // Adventures (Screens/Adventure): dungeon runs (AdventureDungeonCrawlDisplay), the older adventures' boss list
    // (AdventureMissionDisplay) and book adventures (AdventureBookPageDisplay), driven by the adv-* hooks. They're
    // optional: one a game update breaks only loses that action. What happens inside the game's coroutines is caught at
    // a method the coroutine calls.
    internal static class AdventureHooks
    {
        private static bool s_missionNeedsDeck;

        // Runs and clears what waits, once, for a state animation's end (StateEventTable)
        private static void EndAnimationWait(StateEventTable table, string state)
        {
            var once = table?.Field<Blizzard.T5.Core.Map<string, System.Collections.Generic.List<StateEventTable.StateEventTrigger>>>("m_StateEventEndOnceListeners");
            if (once != null && once.TryGetValue(state, out var listeners) && listeners != null && listeners.Count > 0)
            {
                ModLog.Detail($"not waiting for the {state} animation");
                var waiting = listeners.ToArray();
                listeners.Clear();
                foreach (var listener in waiting)
                {
                    listener(null);
                }
            }
        }

        internal static void Register()
        {
            // Dungeon runs
            After("adv-crawl-initialized", (i, a, r) => DungeonRunScreen.Get().Attach(i as AdventureDungeonCrawlDisplay).OnInitialized());
            // HandleOptionIntroAnimations (a coroutine) is done when it calls PlaySelectedOptionVO
            Before("adv-crawl-options-shown", (i, a) => DungeonRunScreen.Get().Attach(AdventureDungeonCrawlDisplay.Get()).OnOptionsShown());
            // The boss hero power tooltip is a visual pointer: not shown with accessibility on
            After("adv-crawl-tooltip", (i, a, r) =>
            {
                if (Ui.IsAccessibilityEnabled())
                {
                    i.SetField("m_shouldShowBossHeroPowerTooltip", false);
                }
            });

            // The older adventures' boss list
            Before("adv-mission-awake", (i, a) => AdventureMissionScreen.BeforeAwake());
            After("adv-mission-awake", (i, a, r) => AdventureMissionScreen.Get().Attach(i as AdventureMissionDisplay).OnAwake());
            After("adv-mission-boss", (i, a, r) => AdventureMissionScreen.Get().Attach(i as AdventureMissionDisplay).OnBossShown((ScenarioDbId)a[0]));
            Before("adv-mission-deck", (i, a) => s_missionNeedsDeck = AdventureConfig.Get().DoesSelectedMissionRequireDeck());
            After("adv-mission-deck", (i, a, r) =>
            {
                if (s_missionNeedsDeck)
                {
                    AdventureMissionScreen.Get().Attach(i as AdventureMissionDisplay).OnChoosingDeck();
                }
            });
            Before("adv-mission-complete", (i, a) => Ui.Output(null, Words.Get(WordKey.SCREEN_ADVENTURE_SCREEN_ADVENTURE_COMPLETE)));
            // The game isn't kept waiting for the Frozen Throne rune animation, whose end never arrived
            After("adv-frozen-rune", (i, a, r) => i.SetField("m_waitingForRuneAnimationEnd", false));
            // ... and for the big chest's (all nine classes have beaten the Lich King), the same way: the coroutine
            // waits on a once-only listener for the chest animation's end, so it's run now and the reward popups come
            // next
            After("adv-frozen-chest", (i, a, r) => EndAnimationWait(i.Field<FrozenThroneEventTable>("m_frozenThroneEventTable"), "BigChestSecondaryOpen"));
            // ... and for a wing's big chest when its last boss is beaten (Naxxramas, Blackrock Mountain, the League of
            // Explorers, Karazhan, the Frozen Throne's wings), which waits the same way before the boss list can be
            // used again
            After("adv-wing-chest", (i, a, r) => EndAnimationWait((i as AdventureWing)?.m_WingEventTable, "BigChestOpen"));

            // Book adventures: what ShowPageUpdateVisualsWhenReady (a coroutine) calls once a page is there, for a
            // chapter, for the map, and for the page that shows a completed adventure
            Before("adv-book-chapter", (i, a) => AdventureBookScreen.Get().OnChapterShown(i as AdventureBookPageDisplay));
            Before("adv-book-map", (i, a) => AdventureBookScreen.Get().OnMapShown(i as AdventureBookPageDisplay));
            Before("adv-book-completed", (i, a) =>
            {
                if (i is AdventureBookPageDisplay page && AdventureBookScreen.DataOf(page).PageType == AdventureBookPageType.MAP)
                {
                    AdventureBookScreen.Get().OnMapShown(page);
                }
            });
        }
    }
}
