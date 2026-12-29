using System;
using System.Collections.Generic;

namespace HearthstoneAccess.Core
{
    // The minions a player has marked in Battlegrounds, by the numbers the game gives them (entity ids). A fight is shown
    // with copies of your board, and the tavern can open again with copies too: each names the one it was made from. So
    // whether a minion is marked is what was last decided for it, or for the nearest one it goes back to.
    public sealed class MarkedMinions
    {
        // What was decided: by the player's key, for a copy that a card made beside its original, for a golden minion
        private readonly Dictionary<int, bool> m_decided = new Dictionary<int, bool>();
        // Minions that have been looked at in a tavern, so that each is judged once, when it's new
        private readonly HashSet<int> m_seen = new HashSet<int>();
        // Marked ones that have left your side in this tavern: a new golden one may be made of them
        private readonly HashSet<int> m_gone = new HashSet<int>();
        private HashSet<int> m_marksHere = new HashSet<int>();

        // The minion this one was made from, or 0
        private readonly Func<int, int> m_madeFrom;

        public MarkedMinions(Func<int, int> madeFrom)
        {
            m_madeFrom = madeFrom;
        }

        public void Clear()
        {
            m_decided.Clear();
            m_seen.Clear();
            m_gone.Clear();
            m_marksHere.Clear();
        }

        public bool IsMarked(int minion)
        {
            if (m_decided.Count == 0)
            {
                return false;
            }
            foreach (int number in Line(minion))
            {
                if (m_decided.TryGetValue(number, out bool marked))
                {
                    return marked;
                }
            }
            return false;
        }

        // Whether it's marked now
        public bool Toggle(int minion)
        {
            bool marked = !IsMarked(minion);
            m_decided[minion] = marked;
            m_seen.Add(minion);
            return marked;
        }

        // The minions on your side while the tavern is open, after each thing that happens there.
        //   couldBeOf: whether this new golden minion can have been made of that one, which has left
        public void Look(ICollection<int> yours, Func<int, int, bool> couldBeOf)
        {
            foreach (int gone in m_marksHere)
            {
                if (!yours.Contains(gone))
                {
                    m_gone.Add(gone);
                }
            }
            foreach (int minion in yours)
            {
                if (!m_seen.Contains(minion))
                {
                    Judge(minion, yours, couldBeOf);
                }
            }
            m_seen.UnionWith(yours);
            m_marksHere = new HashSet<int>();
            foreach (int minion in yours)
            {
                if (IsMarked(minion))
                {
                    m_marksHere.Add(minion);
                    m_gone.Remove(minion);
                }
            }
        }

        private void Judge(int minion, ICollection<int> yours, Func<int, int, bool> couldBeOf)
        {
            foreach (int earlier in Line(minion))
            {
                if (earlier == minion || !m_seen.Contains(earlier))
                {
                    continue;
                }
                // Known before: it's the same one after a fight. But one made beside its original is a minion of its own.
                if (yours.Contains(earlier) && IsMarked(minion))
                {
                    m_decided[minion] = false;
                }
                return;
            }
            foreach (int used in m_gone)
            {
                if (couldBeOf(minion, used))
                {
                    m_decided[minion] = true;
                    m_gone.Remove(used); // (not for the next golden one too)
                    return;
                }
            }
        }

        // The tavern closed: what left it before the fight isn't part of what comes after
        public void TavernClosed()
        {
            m_gone.Clear();
            m_marksHere.Clear();
        }

        // This one and those it goes back to, the nearest first
        private IEnumerable<int> Line(int minion)
        {
            for (int number = minion, steps = 0; number != 0 && steps < 50; number = m_madeFrom(number), steps++)
            {
                yield return number;
            }
        }
    }
}
