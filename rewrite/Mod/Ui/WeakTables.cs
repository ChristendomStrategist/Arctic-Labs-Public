using System;
using System.Runtime.CompilerServices;

namespace HearthstoneAccess
{
    // What the mod keeps for one of the game's objects (its popup, its row of cards), for as long as that object lives
    internal static class WeakTables
    {
        // Made the first time it's asked for. (The game's trimmed runtime has neither GetValue nor GetOrCreateValue.)
        internal static TValue Of<TKey, TValue>(this ConditionalWeakTable<TKey, TValue> table, TKey key, Func<TKey, TValue> make)
            where TKey : class where TValue : class
        {
            if (!table.TryGetValue(key, out var value))
            {
                value = make(key);
                table.Add(key, value);
            }
            return value;
        }
    }
}
