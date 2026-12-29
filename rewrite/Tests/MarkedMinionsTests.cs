using System;
using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess.Tests
{
    // Marked minions in Battlegrounds: the game replaces your minions with copies, again and again, and names what each was
    // made from. "12<2" is minion 12, made from 2.
    internal static class MarkedMinionsTests
    {
        private sealed class Game
        {
            private readonly Dictionary<int, int> m_from = new Dictionary<int, int>();
            private readonly Dictionary<int, int[]> m_goldenOf = new Dictionary<int, int[]>();
            internal readonly MarkedMinions Marks;
            private List<int> m_yours = new List<int>();

            internal Game()
            {
                Marks = new MarkedMinions(minion => m_from.TryGetValue(minion, out int from) ? from : 0);
            }

            private List<int> Read(string minions) => minions.Split(' ').Where(word => word.Length > 0).Select(word =>
            {
                var parts = word.Split('<');
                int minion = int.Parse(parts[0]);
                if (parts.Length > 1)
                {
                    m_from[minion] = int.Parse(parts[1]);
                }
                return minion;
            }).ToList();

            // What's on your side in the tavern now; which are marked
            internal string Tavern(string minions)
            {
                m_yours = Read(minions);
                Marks.Look(m_yours, (golden, used) => m_goldenOf.TryGetValue(golden, out var three) && three.Contains(used));
                return string.Join(" ", m_yours.Where(Marks.IsMarked));
            }

            internal void Golden(int golden, params int[] three) => m_goldenOf[golden] = three;

            // The fight's copies are never looked at, only made
            internal void Fight(string copies)
            {
                Marks.TavernClosed();
                Read(copies);
            }
        }

        private static void Eq(object expected, object actual, string what)
        {
            if (!Equals(expected, actual))
            {
                throw new Exception($"{what}: expected \"{expected}\", got \"{actual}\"");
            }
        }

        internal static void Fights()
        {
            var game = new Game();
            Eq("", game.Tavern("1 2 3"), "nothing is marked at first");
            Eq(true, game.Marks.Toggle(2), "marked");
            Eq("2", game.Tavern("1 2 3"), "the one that was marked");
            game.Fight("11<1 12<2 13<3");
            Eq("22", game.Tavern("21<1 22<2 23<3"), "after a fight, copies of the tavern's minions");
            game.Fight("31<21 32<22 33<23");
            Eq("42", game.Tavern("41<31 42<32 43<33"), "after a fight, copies of the fight's copies");
            game.Fight("51<41 52<42");
            Eq("42", game.Tavern("41 42 43"), "after a fight, the same minions");
            Eq(false, game.Marks.Toggle(42), "unmarked");
            game.Fight("61<41 62<42 63<43");
            Eq("", game.Tavern("71<41 72<42 73<43"), "it stays unmarked after the next fight");
            game.Marks.Toggle(73);
            game.Marks.Clear();
            Eq("", game.Tavern("71 72 73"), "a new match has no marks");
        }

        internal static void Copies()
        {
            var game = new Game();
            game.Tavern("1 2");
            game.Marks.Toggle(2);
            Eq("2", game.Tavern("1 2 3<2"), "a copy that a card makes beside it isn't marked");
            game.Fight("11<1 12<2 13<3");
            Eq("22", game.Tavern("21<11 22<12 23<13"), "nor after the fight");
            Eq("24", game.Tavern("21 24<22 23"), "a copy in its place is");
            Eq("24", game.Tavern("21 24 23 25<23"), "a copy of one that isn't marked isn't");
        }

        internal static void Golden()
        {
            var game = new Game();
            game.Tavern("1 2 3 4");
            game.Marks.Toggle(2);
            Eq("2", game.Tavern("1 2 3 4"), "one of the three is marked");
            game.Golden(9, 2, 3, 4);
            game.Tavern("1");
            Eq("9", game.Tavern("1 9"), "the golden minion has the mark");
            game.Fight("11<1 19<9");
            Eq("29", game.Tavern("21<1 29<9"), "also after a fight");
            game.Golden(39, 5, 6, 7);
            Eq("29", game.Tavern("21 29 39"), "a golden one of three others isn't marked");

            game = new Game();
            game.Tavern("1 2 3 4");
            game.Marks.Toggle(2);
            game.Tavern("1 2 3 4");
            game.Golden(9, 2, 3, 4);
            game.Golden(10, 2, 3, 4);
            Eq("9", game.Tavern("1 9 10"), "one mark goes to one golden minion");
            game.Marks.Toggle(9);
            Eq("", game.Tavern("1 9 10"), "and can be taken off");
        }
    }
}
