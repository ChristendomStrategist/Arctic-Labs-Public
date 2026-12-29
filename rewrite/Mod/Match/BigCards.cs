using System.Collections.Generic;

namespace HearthstoneAccess
{
    // The big cards the game shows at the side when something is played or triggers: whether it shows one, and which
    // task list made each one (the description of what happened goes with it)
    internal static class BigCards
    {
        // By entity id: a history card can hold a copy of the entity the game passed when creating it
        private static readonly Dictionary<int, PowerTaskList> s_origins = new Dictionary<int, PowerTaskList>();

        private static PowerProcessor Processor => GameState.Get()?.GetPowerProcessor();

        internal static PowerTaskList CurrentTaskList() => Processor?.GetCurrentTaskList();

        internal static bool ShowsPlayed(Entity source, Network.HistBlockStart block) => Processor != null && Reflect.Call(Processor, "ShouldShowPlayedBigCard", source, block) is true;

        internal static bool ShowsTriggered(Entity source) => Processor != null && Reflect.Call(Processor, "ShouldShowTriggeredBigCard", source) is true;

        // Recorded by the big-card hooks, as the game makes one
        internal static void Remember(Entity entity, PowerTaskList origin)
        {
            if (entity == null || origin == null)
            {
                return;
            }
            if (s_origins.Count > 500)
            {
                s_origins.Clear();
            }
            s_origins[entity.GetEntityId()] = origin;
        }

        internal static void Forget() => s_origins.Clear();

        // The task list a big card was made for; for one made another way, the task list being shown now
        internal static PowerTaskList OriginTaskList(this HistoryCard card)
        {
            var entity = card?.GetEntity();
            return entity != null && s_origins.TryGetValue(entity.GetEntityId(), out var origin) ? origin : CurrentTaskList();
        }
    }
}
