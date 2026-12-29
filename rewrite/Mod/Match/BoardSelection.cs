using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The gap the player last heard. A trigger can replace either neighbour without
    // changing the number of cards, or the gap can move when the board shrinks.
    internal struct BoardSelection
    {
        internal int Slot;
        internal Card Left, Right;
        internal bool Ready;

        // True when the new position must be read before it can be confirmed.
        internal bool Update(BoardSlots<Card> slots, int start)
        {
            int position = Slot == 0 ? start : Slot;
            bool repeat = false;
            if (KeyBinding.READ_PREV_ITEM.IsPressed()) position--;
            else if (KeyBinding.READ_NEXT_ITEM.IsPressed()) position++;
            else if (KeyBinding.READ_FIRST_ITEM.IsPressed()) { position = 1; repeat = true; }
            else if (KeyBinding.READ_LAST_ITEM.IsPressed()) { position = slots.Last; repeat = true; }
            else if (KeyContext.NumberDown() is int number) { position = number; repeat = true; }

            int slot = slots.Clamp(position);
            var left = slots.CardAt(slot - 1);
            var right = slots.CardAt(slot);
            bool ready = (slot == 1 || (left != null && left.GetEntity() != null)) &&
                (slot == slots.Last || (right != null && right.GetEntity() != null));
            bool changed = slot != Slot || left != Left || right != Right || ready != Ready;
            Slot = slot;
            Left = left;
            Right = right;
            Ready = ready;
            return changed || (repeat && slots.Last > 1);
        }
    }
}
