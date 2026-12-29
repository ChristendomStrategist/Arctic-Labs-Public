using System;
using System.Collections.Generic;

namespace HearthstoneAccess.Core
{
    // The game's insertion slots start at 1. A held minion is removed when picked up,
    // then added back before the game asks for a slot. Neither step changes the gaps.
    internal readonly struct BoardSlots<T> where T : class
    {
        private readonly IList<T> m_row;
        private readonly int m_held;

        internal BoardSlots(IList<T> row, T held)
        {
            m_row = row;
            m_held = held == null ? -1 : row.IndexOf(held);
        }

        internal int Last => m_row.Count + (m_held < 0 ? 1 : 0);
        internal int Clamp(int slot) => Math.Max(1, Math.Min(slot, Last));

        // Prediction looks up neighbours in the full row, then ignores the dragged
        // minion. Usually it has been appended at the end. If it is still earlier
        // in the row, a gap beyond it is one slot further along in the full row.
        internal int PredictionSlot(int slot)
        {
            int gap = Clamp(slot);
            return m_held >= 0 && m_held < gap - 1 ? gap + 1 : gap;
        }

        // The gap at slot n has card n - 1 on the left and card n on the right.
        internal T CardAt(int position)
        {
            if (position < 1 || position >= Last) return null;
            int index = position - 1;
            return m_row[m_held >= 0 && index >= m_held ? index + 1 : index];
        }
    }
}
