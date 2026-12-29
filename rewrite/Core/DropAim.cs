using System.Collections.Generic;

namespace HearthstoneAccess.Core
{
    // Where the simulated mouse drops a minion or location "at the right" or "at the left" of the board, when the game
    // decides by the mouse (DropHooks answers for it otherwise). The game takes a dropped card only when the mouse is
    // over the board's hitbox, and at the very edge of the zone that test passes or fails by rounding at the screen's
    // resolution. Halfway between the outermost minion and the edge is well inside the zone, and still past that
    // minion, so the game's own slot (InputManager.PlayZoneSlotMousedOver) is the same end.
    public static class DropAim
    {
        // The x to aim at: center and edge are the zone's middle and its right (or left) edge, cards the x of the cards
        // on the board (not the one being placed or moved). A card at or past the edge (still moving) doesn't count.
        public static float EndX(float center, float edge, IEnumerable<float> cards, bool right)
        {
            var end = new End(center, edge, right);
            foreach (var x in cards) end.Include(x);
            return end.X;
        }

        // The preview runs every frame. Accumulate the outermost card in place so
        // callers do not have to build an enumerable of positions for each frame.
        internal struct End
        {
            private readonly float m_edge;
            private readonly bool m_right;
            private float m_outer;

            internal End(float center, float edge, bool right)
            {
                m_outer = center;
                m_edge = edge;
                m_right = right;
            }

            internal void Include(float x)
            {
                if (m_right ? x > m_outer && x < m_edge : x < m_outer && x > m_edge)
                    m_outer = x;
            }

            internal float X => (m_outer + m_edge) / 2f;
        }
    }
}
