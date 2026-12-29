using System;

namespace HearthstoneAccess.Core
{
    // On-demand timing for regular turns. The game can send the real deadline
    // well after a turn begins. Never start an estimate when the player presses H.
    internal sealed class TurnClock
    {
        internal enum Reading { Exact, Estimate, Elapsed }

        private int m_startedTurn = -1;
        private float m_startedAt;
        private int m_deadlineTurn = -1;
        private float m_deadline;
        private bool m_serverDeadline;

        internal void Begin(int turn, float now)
        {
            if (turn == m_startedTurn) return;
            m_startedTurn = turn;
            m_startedAt = now;
        }

        internal void SetDeadline(int turn, float deadline)
        {
            m_deadlineTurn = turn;
            m_deadline = deadline;
            m_serverDeadline = true;
        }

        internal int? Read(int turn, float now, float displayed, int limit, out Reading kind)
        {
            kind = Reading.Exact;
            // A turn can change before the previous rope disappears. The game
            // also clears the rope while a hidden server deadline is still valid.
            if (turn != m_deadlineTurn || !m_serverDeadline)
            {
                if (float.IsNaN(displayed) || float.IsInfinity(displayed)) return null;
                if (displayed > 0 && (m_deadlineTurn == turn || Math.Abs(now + displayed - m_deadline) > 0.05f))
                {
                    m_deadline = now + displayed;
                    m_deadlineTurn = turn;
                    m_serverDeadline = false;
                }
            }
            if (m_deadlineTurn == turn)
            {
                float left = m_deadline - now;
                // Do not restart an expired clock or count through a reconnect.
                return left > 0 && !float.IsInfinity(left) ? (int?)Math.Ceiling(left) : null;
            }
            if (turn != m_startedTurn || now < m_startedAt) return null;
            int elapsed = (int)Math.Floor(now - m_startedAt);
            if (limit > 0)
            {
                kind = Reading.Estimate;
                return elapsed < limit ? limit - elapsed : (int?)null;
            }
            kind = Reading.Elapsed;
            return elapsed;
        }
    }
}
