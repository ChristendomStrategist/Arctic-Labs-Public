using System;
using System.Collections.Generic;
using System.Linq;

namespace HearthstoneAccess.Core
{
    // The teams of a Battlegrounds Duos party, by the places its players have in the game's list: the first two places are
    // team 1, the next two team 2, and so on. The party's leader has the first place, and the game never moves them.
    // "taken" is whether there's a player on each place. No game here, so the tests check it (PartyTeams.cs uses it).
    public static class DuosTeams
    {
        public static int TeamOf(int place) => place / 2 + 1;

        // The other place of the same team
        public static int Beside(int place) => place ^ 1;

        // Players in more than one team: until then there's nothing to say about teams, and nothing to swap
        public static bool Several(IList<bool> taken)
        {
            int teams = 0;
            for (int place = 0; place < taken.Count; place += 2)
            {
                if (taken[place] || taken[Beside(place)])
                {
                    teams++;
                }
            }
            return teams > 1;
        }

        // A place to list: a player's, or the empty one beside a player
        public static bool IsShown(IList<bool> taken, int place) => taken[place] || taken[Beside(place)];

        // Whether who plays with whom is different once what's on two places has changed places. It isn't within one team,
        // or for two players who are both alone.
        public static bool SwapChangesTeams(IList<bool> taken, int a, int b) =>
            TeamOf(a) != TeamOf(b) && (taken[a] || taken[b]) && (taken[Beside(a)] || taken[Beside(b)]);

        // The game's move for that swap: the player on "from" is dropped on "to", and whoever is there comes back to
        // "from". When one of the two is the leader, the places beside them change instead, which gives the same teams.
        public static void MoveFor(IList<bool> taken, int a, int b, out int from, out int to)
        {
            if (a == 0 || b == 0)
            {
                a = Beside(a);
                b = Beside(b);
            }
            // An empty place can only be dropped on; between two players, onto the earlier place, as with the mouse
            bool ontoFirst = !taken[a] || (taken[b] && a < b);
            from = ontoFirst ? b : a;
            to = ontoFirst ? a : b;
        }

        // Everyone back on the place they had, after the game has listed the party anew. "players" is who's on each place now
        // (null: nobody); returned is who's on each place then. Someone new gets the first free place, as when a player
        // joins. A team whose players are gone (they were only invited) is closed up.
        public static List<T> PutBack<T>(IList<T> players, IDictionary<T, int> had) where T : class
        {
            T Of(int place) => players.FirstOrDefault(player => player != null && had.TryGetValue(player, out int theirs) && theirs == place);
            var back = new List<T>();
            for (int place = 0; place < players.Count; place += 2)
            {
                var two = new[] { Of(place), Of(Beside(place)) };
                if (two[0] != null || two[1] != null)
                {
                    back.AddRange(two);
                }
            }
            back.AddRange(new T[players.Count - back.Count]);
            foreach (var player in players.Where(player => player != null && !had.ContainsKey(player)))
            {
                back[back.IndexOf(null)] = player;
            }
            return back;
        }

        // Whether someone's teammate was changed by moving players between teams. (Teammates by player, null for someone
        // who is alone.) Someone joining or leaving the party isn't that.
        public static bool WasMoved<T>(IDictionary<T, T> before, IDictionary<T, T> now, T player) where T : class
        {
            if (!before.TryGetValue(player, out var had) || !now.TryGetValue(player, out var has) || Equals(had, has))
            {
                return false;
            }
            return has != null ? before.ContainsKey(has) : now.ContainsKey(had);
        }
    }
}
