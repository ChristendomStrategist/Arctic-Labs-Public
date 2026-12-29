using System.Collections.Generic;
using UnityEngine;

namespace HearthstoneAccess
{
    // Parts of the game the mod reads from or acts on, that the game keeps no record of itself: the journal's button,
    // its pages and quest tiles, an adventure's Class Challenges and Final Challenge, the pages of Mercenaries. Each one
    // is noted as the game makes it (the made-* hooks), so nothing is searched for on the screen.
    internal static class Live
    {
        private static readonly string[] s_hooks = { "made-quest-tile", "made-quest-log", "made-quest-log-battlegrounds", "made-event-tab", "made-event-page", "made-tavern-guide",
            "made-class-challenges", "made-bonus-challenge", "made-journal-button", "made-tutorial-dialog", "made-merc-village",
            "made-merc-bounties", "made-merc-teams", "made-merc-pvp", "made-merc-friendly", "made-corpse-counter" };

        private static readonly List<Object> s_made = new List<Object>();

        internal static void Register()
        {
            foreach (var id in s_hooks)
            {
                Hooks.After(id, (i, a, r) => Note(i as Object));
            }
        }

        private static void Note(Object made)
        {
            s_made.RemoveAll(other => other == null);
            if (made != null && !s_made.Contains(made))
            {
                s_made.Add(made);
            }
        }

        // The ones there are now, the oldest first
        internal static List<T> All<T>() where T : Object
        {
            var all = new List<T>();
            foreach (var made in s_made)
            {
                if (made is T wanted && wanted != null)
                {
                    all.Add(wanted);
                }
            }
            return all;
        }

        internal static T Newest<T>() where T : Object
        {
            for (int i = s_made.Count - 1; i >= 0; i--)
            {
                if (s_made[i] is T wanted && wanted != null)
                {
                    return wanted;
                }
            }
            return null;
        }
    }
}
