using System;
using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess.Tests
{
    // Swapping players between the teams of a Battlegrounds Duos party. A party is written as its places: "LB|A-" is the
    // leader with B in team 1, and A beside an empty place in team 2.
    internal static class DuosTeamsTests
    {
        private static void Eq(object expected, object actual, string what)
        {
            if (!Equals(expected, actual))
            {
                throw new Exception($"{what}: expected \"{expected}\", got \"{actual}\"");
            }
        }

        private static char[] Party(string places) => places.Replace("|", "").PadRight(8, '-').ToCharArray();

        private static bool[] Taken(char[] party) => party.Select(player => player != '-').ToArray();

        // Who plays with whom, whatever the teams' numbers
        private static string Pairs(char[] party) => string.Join(" ", Enumerable.Range(0, 4)
            .Select(team => new string(new[] { party[team * 2], party[team * 2 + 1] }.Where(player => player != '-').OrderBy(player => player).ToArray()))
            .Where(pair => pair.Length > 0).OrderBy(pair => pair, StringComparer.Ordinal));

        private static char[] Exchanged(char[] party, int a, int b)
        {
            var swapped = (char[])party.Clone();
            swapped[a] = party[b];
            swapped[b] = party[a];
            return swapped;
        }

        // What the swap menu lists for a player (or an empty place)
        private static string Choices(string places, int place)
        {
            var party = Party(places);
            var taken = Taken(party);
            return string.Join(" ", Enumerable.Range(0, 8).Where(other => DuosTeams.IsShown(taken, other) && DuosTeams.SwapChangesTeams(taken, place, other))
                .Select(other => party[other] == '-' ? "empty" + DuosTeams.TeamOf(other) : party[other].ToString()));
        }

        internal static void Places()
        {
            Eq("1 1 2 2 3 3 4 4", string.Join(" ", Enumerable.Range(0, 8).Select(DuosTeams.TeamOf)), "the team of each place");
            Eq("1 0 3 2 5 4 7 6", string.Join(" ", Enumerable.Range(0, 8).Select(DuosTeams.Beside)), "the place beside each");
            Eq(false, DuosTeams.Several(Taken(Party("LB"))), "two players: one team");
            Eq(true, DuosTeams.Several(Taken(Party("LB|A-"))), "three players: two teams");
            Eq(true, DuosTeams.Several(Taken(Party("L-|A-"))), "two players, each alone");
        }

        internal static void Menu()
        {
            Eq("A C", Choices("LB|AC", 1), "B: the two of the other team");
            Eq("A C", Choices("LB|AC", 0), "the leader too");
            Eq("A empty2", Choices("LB|A-", 1), "B with a team that has an empty place");
            Eq("L B", Choices("LB|A-", 2), "A, who is alone");
            Eq("L B", Choices("LB|A-", 3), "the empty place beside A: who comes there");
            Eq("empty2", Choices("L-|A-", 0), "both alone: only the place beside the other");
            Eq("empty1", Choices("L-|A-", 2), "the same for the other");
            Eq("A", Choices("L-|A-", 1), "the empty place beside the leader");
            Eq("", Choices("LB", 1), "one team: nobody");
            Eq("L B C D", Choices("LB|AE|CD", 3), "three teams");
        }

        // Every party of up to eight, every two places: when the menu offers it, the game's move gives the teams of
        // exchanging the two, and when it doesn't, exchanging them would change nothing
        internal static void Moves()
        {
            int tried = 0;
            for (int who = 1; who < 256; who += 2) // the leader is always there
            {
                var party = Enumerable.Range(0, 8).Select(place => (who >> place & 1) != 0 ? "LBACDEFG"[place] : '-').ToArray();
                var taken = Taken(party);
                for (int a = 0; a < 8; a++)
                {
                    for (int b = 0; b < 8; b++)
                    {
                        string what = $"{new string(party)}, places {a} and {b}";
                        string wanted = Pairs(Exchanged(party, a, b));
                        Eq(wanted != Pairs(party), DuosTeams.SwapChangesTeams(taken, a, b), what + ": changes the teams");
                        if (wanted == Pairs(party))
                        {
                            continue;
                        }
                        DuosTeams.MoveFor(taken, a, b, out int from, out int to);
                        Eq(true, taken[from], what + ": a player is moved");
                        Eq(true, from != 0 && to != 0, what + ": the leader stays");
                        Eq(wanted, Pairs(Exchanged(party, from, to)), what + ": the teams");
                        tried++;
                    }
                }
            }
            Eq(true, tried > 3000, "enough of them tried");
        }

        // After a match the game lists everyone in the order they joined: back on the places they had
        internal static void PutBack()
        {
            string Back(string now, string had)
            {
                var before = Party(had);
                var places = Enumerable.Range(0, 8).Where(place => before[place] != '-').ToDictionary(place => before[place].ToString(), place => place);
                var players = Party(now).Select(player => player == '-' ? null : player.ToString()).ToList();
                return string.Concat(DuosTeams.PutBack(players, places).Select(player => player ?? "-")).TrimEnd('-');
            }
            Eq("LCAB", Back("LABC", "LC|AB"), "swapped");
            Eq("L-AB", Back("LAB", "L-|AB"), "the leader alone");
            Eq("LABC", Back("LABC", "LA|BC"), "never swapped");
            Eq("LD-ABC", Back("LABCD", "LD|-A|BC"), "alone on the second place of a team");
            Eq("LCABD", Back("LABCD", "LC|AB"), "someone new: a team of their own");
            Eq("LDAB", Back("LABD", "L-|AB"), "someone new: beside who is alone");
            Eq("LDABE", Back("LABDE", "L-|AB"), "two new ones");
            Eq("LCAB", Back("LABC", "LC|I-|AB"), "someone who was only invited is gone, and their team with them");
            Eq("LC-B", Back("LBC", "LC|IB"), "someone who was only invited is gone: their place stays free");
            Eq("LCJB", Back("LBCJ", "LC|IB"), "and someone new gets it");
            Eq("LGFEDCBA", Back("LABCDEFG", "LG|FE|DC|BA"), "eight");
        }

        internal static void News()
        {
            Dictionary<string, string> Teams(string places)
            {
                var party = Party(places);
                return Enumerable.Range(0, 8).Where(place => party[place] != '-').ToDictionary(place => party[place].ToString(),
                    place => party[DuosTeams.Beside(place)] == '-' ? null : party[DuosTeams.Beside(place)].ToString());
            }
            string Moved(string before, string now) => string.Concat(Teams(now).Keys.Where(player => DuosTeams.WasMoved(Teams(before), Teams(now), player)));

            Eq("", Moved("LB|AC", "LB|AC"), "the same teams");
            Eq("", Moved("LB|AC", "BL|CA"), "the same teams, the other way round");
            Eq("LCAB", Moved("LB|AC", "LC|AB"), "two players swapped");
            Eq("", Moved("LB|A-", "LB|AC"), "someone joined");
            Eq("", Moved("LB|AC", "LB|A-"), "someone left");
            Eq("LAB", Moved("LB|A-", "LA|B-"), "swapped with someone who was alone");
            Eq("AC", Moved("LB|AD|CE", "LB|AC"), "two left alone were put together");
            Eq("", Moved("", "LB|A-"), "nothing known before");
        }
    }
}
