using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace HearthstoneAccess
{
    // A row of cards the arrow keys move through: one of the game's zones, or cards put together as if they were one
    // (your teammate's board in Battlegrounds Duos, your hero powers). Slots are counted from 1, as the game does.
    internal interface IZone
    {
        int GetCardCount();
        Card GetCardAtSlot(int slot);
        int FindCardPos(Card card);
    }

    // One of the game's zones. The same object each time for the same zone, so two can be compared.
    internal sealed class GameZone : IZone
    {
        private static readonly ConditionalWeakTable<Zone, GameZone> s_all = new ConditionalWeakTable<Zone, GameZone>();

        internal readonly Zone Zone;

        private GameZone(Zone zone)
        {
            Zone = zone;
        }

        internal static IZone Of(Zone zone) => zone == null ? null : s_all.Of(zone, z => new GameZone(z));

        // The type of the game's zone (ZoneHand, ZonePlay...), or of the row itself
        internal static Type TypeOf(IZone zone) => zone is GameZone game ? game.Zone?.GetType() : zone?.GetType();

        public int GetCardCount() => Zone.GetCardCount();
        public Card GetCardAtSlot(int slot) => Zone.GetCardAtSlot(slot);
        public int FindCardPos(Card card) => Zone.FindCardPos(card);
    }

    // Cards that aren't in a zone of the game (or are shown in another order). Each card knows the row it's in.
    internal sealed class VirtualZone : IZone
    {
        private static readonly ConditionalWeakTable<Card, VirtualZone> s_zoneOfCard = new ConditionalWeakTable<Card, VirtualZone>();

        // Rows that belong to something of the game's (a player, a teammate's board), by what's in them
        private static readonly ConditionalWeakTable<object, Dictionary<string, VirtualZone>> s_rows = new ConditionalWeakTable<object, Dictionary<string, VirtualZone>>();

        private List<Card> m_cards = new List<Card>();

        // A Battlegrounds reward or trinket can appear under both P and W or Q. Announce the row
        // the player opened, even though the card itself keeps its original type.
        internal bool IsHeroPowerRow { get; private set; }

        internal static VirtualZone ForHeroPowers(object owner, IEnumerable<Card> cards, bool opposing = false)
        {
            var row = For(owner, opposing ? "opposing hero powers" : "hero powers", cards);
            row.IsHeroPowerRow = true;
            return row;
        }

        // An owner's row of one kind, brought up to date with these cards
        internal static VirtualZone For(object owner, string kind, IEnumerable<Card> cards)
        {
            var rows = s_rows.Of(owner, o => new Dictionary<string, VirtualZone>());
            if (!rows.TryGetValue(kind, out var row))
            {
                rows[kind] = row = new VirtualZone();
            }
            row.SetCards(cards);
            return row;
        }

        internal static VirtualZone Of(Card card) => card is null ? null : s_zoneOfCard.TryGetValue(card, out var zone) ? zone : null;

        // The row's cards replaced in place, so the row stays the same object (a card's row is checked against the one
        // being read: a new row each time lost your place)
        internal void SetCards(IEnumerable<Card> cards)
        {
            var next = new List<Card>();
            foreach (var card in cards)
            {
                if (card != null && !next.Contains(card))
                {
                    next.Add(card);
                }
            }
            foreach (var old in m_cards)
            {
                if (!next.Contains(old) && Of(old) == this)
                {
                    s_zoneOfCard.Remove(old);
                }
            }
            m_cards = next;
            foreach (var card in m_cards)
            {
                if (Of(card) == this) continue;
                s_zoneOfCard.Remove(card);
                s_zoneOfCard.Add(card, this);
            }
        }

        public int GetCardCount() => m_cards.Count;
        public Card GetCardAtSlot(int slot) => slot > 0 && slot <= m_cards.Count ? m_cards[slot - 1] : null;
        public int FindCardPos(Card card) => 1 + m_cards.FindIndex(c => c == card);
    }

    internal static class CardRows
    {
        // Where a card is for the mod: the row it was put in, or the game's zone
        internal static IZone GetRow(this Card card) => (IZone)VirtualZone.Of(card) ?? GameZone.Of(card.GetZone());
    }
}
