using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone;
using Hearthstone.DataModels;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A Battlegrounds strike's, board's or emote's details in the collection (BaconFinisherCollectionDetails,
    // BaconBoardCollectionDetails, BaconEmoteCollectionDetails). An emote goes into the emote deck from here: the game
    // drags it there. DetailHooks.cs drives it.
    internal class BaconDetailsPopup : IUiPopup
    {
        private static readonly BaconDetailsPopup s_instance = new BaconDetailsPopup();

        internal static BaconDetailsPopup Get() => s_instance;

        private BaconCollectionDetails m_target;
        private UiMenu m_menu;
        private UiMenu m_slotMenu; // which emote a new one replaces, when the deck is full

        internal BaconDetailsPopup Attach(BaconCollectionDetails target)
        {
            if (target != null && target != m_target)
            {
                GameUi.StartFresh(this);
            }
            m_target = target;
            return this;
        }

        internal void ReadFinisher()
        {
            var finisher = m_target.Field<BattlegroundsFinisherDataModel>("m_dataModel");
            StartMenu(finisher.DetailsDisplayName, finisher.Description);
            AddFavorite("CanToggleFavoriteBattlegroundsStrike", finisher, () => finisher.IsOwned);
            Open();
        }

        internal void ReadBoard()
        {
            var board = m_target.Field<BattlegroundsBoardSkinDataModel>("m_dataModel");
            StartMenu(board.DetailsDisplayName, board.Description);
            AddFavorite("CanToggleFavoriteBattlegroundsBoardSkin", board, () => board.IsOwned);
            Open();
        }

        internal void ReadEmote()
        {
            // Hiding the details clears their data model: this keeps the emote
            var emote = m_target.Field<BattlegroundsEmoteDataModel>("m_dataModel");
            StartMenu(emote.DisplayName, emote.Description);
            if (emote.IsOwned)
            {
                var deck = GameStrings.Get("GLUE_BACON_COLLECTION_MANAGER_EMOTE_DECK_TITLE");
                m_menu.AddOption(() => EmoteDeck.Has(emote) ? Text.Get("ACCESSIBILITY_REWRITE_EMOTE_REMOVE", "Remove from {0}", deck) : Text.Get("ACCESSIBILITY_REWRITE_EMOTE_ADD", "Add to {0}", deck), () => AddOrRemove(emote, deck));
            }
            Open();
        }

        private void StartMenu(string title, string description)
        {
            m_slotMenu = null;
            m_menu = new UiMenu(this, title, m_target.Hide);
            m_menu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_READ_FLAVOR), () => Ui.Output(this, description));
        }

        private void AddFavorite(string canToggle, object dataModel, Func<bool> owned)
        {
            FavoriteChoice.Add(m_menu, this, null, () => (bool)(Reflect.Call(m_target, canToggle, dataModel) ?? false), owned, () =>
            {
                if (!m_target.CanHide())
                {
                    Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                    return;
                }
                Reflect.Call(m_target, "ToggleFavorite");
                m_target.Hide();
            });
        }

        private void Open()
        {
            Ui.ShowUI(this);
            m_menu.StartReading();
        }

        private void AddOrRemove(BattlegroundsEmoteDataModel emote, string deck)
        {
            var slots = EmoteDeck.Slots();
            if (slots == null)
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            if (EmoteDeck.Has(emote))
            {
                int index = slots.FindIndex(e => e?.EmoteDbiId == emote.EmoteDbiId);
                Ui.Output(this, index >= 0 && EmoteDeck.Edit(index, -1, emote.EmoteDbiId, 0)
                    ? Text.Get("ACCESSIBILITY_REWRITE_EMOTE_REMOVED", "Removed") : CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            var empty = slots.FindIndex(slot => slot.EmoteDbiId == 0);
            if (empty >= 0)
            {
                Add(emote, empty, 0);
            }
            else
            {
                m_slotMenu = new UiMenu(this, Text.Get("ACCESSIBILITY_REWRITE_EMOTE_REPLACE", "The {0} is full. Replace which emote?", deck), () =>
                {
                    m_slotMenu = null;
                    m_menu.ReadCurrentOption();
                }) { IsQuestion = true };
                for (var i = 0; i < slots.Count; i++)
                {
                    var slot = i;
                    m_slotMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_EMOTE_SLOT", "{0}: {1}", slot + 1, BattlegroundsPlay.EmoteName(slots[slot].EmoteDbiId)), () =>
                    {
                        m_slotMenu = null;
                        Add(emote, slot, slots[slot].EmoteDbiId);
                    });
                }
                m_slotMenu.StartReading();
            }
        }

        private void Add(BattlegroundsEmoteDataModel emote, int slot, int expected)
        {
            Ui.Output(this, EmoteDeck.Edit(-1, slot, emote.EmoteDbiId, expected, emote) ? GameStrings.Get("GLUE_BACON_COLLECTION_EQUIPPED_EMOTE") : CommonWords.GLOBAL_PLEASE_WAIT);
        }

        public void HandlePopupInput() => (m_slotMenu ?? m_menu)?.HandlePopupInput();

        public string GetPopupHelp() => (m_slotMenu ?? m_menu)?.GetHelp();
    }

    // The six emotes you take into Battlegrounds games: the emote deck beside the emotes page (BaconEmoteTray). The game
    // fills it by dragging an emote over a slot, or anywhere over the deck for the first empty slot, and empties a slot
    // by dragging its emote away; these do what those drops do.
    internal static class EmoteDeck
    {
        private static BaconEmoteTray Tray => (CollectionManager.Get()?.GetCollectibleDisplay() as BaconCollectionDisplay)?.Field<BaconEmoteTray>("m_emoteTray");

        // Each slot's emote (0 for an empty one); null while the deck isn't out
        internal static List<BattlegroundsEmoteDataModel> Slots()
        {
            var tray = Tray;
            return tray != null && tray.IsLoadoutValid() ? tray.GetLoadoutDataModel().EmoteList?.ToList() : null;
        }

        internal static bool Has(BattlegroundsEmoteDataModel emote) => CollectionManager.Get()?.IsEquippedBattlegroundsEmote(BattlegroundsEmoteId.FromTrustedValue(emote.EmoteDbiId)) ?? false;

        // -1 indicates a drop from or to the collection. Ignore stale choices and a mouse drag already in progress.
        internal static bool Edit(int from, int to, int source, int destination, BattlegroundsEmoteDataModel incoming = null)
        {
            var tray = Tray;
            var slots = Slots();
            if (tray == null || slots == null || from == to || from >= slots.Count || to >= slots.Count ||
                tray.Field<int>("m_draggedIndex") != -1 || !(Reflect.Call(tray, "IsShufflingEmotes") is false)) return false;
            var emote = from < 0 ? incoming : slots[from];
            if (source <= 0 || emote?.EmoteDbiId != source || (to >= 0 && slots[to]?.EmoteDbiId != destination) ||
                (from < 0 && (!emote.IsOwned || slots.Any(e => e?.EmoteDbiId == source)))) return false;

            int hovered = tray.Field<int>("m_hoveredEmoteIndex");
            try
            {
                tray.SetField("m_draggedIndex", from);
                tray.SetField("m_hoveredEmoteIndex", to);
                if (to < 0) tray.RemoveEmote(emote);
                else tray.DropOverEmoteTray(emote);
            }
            finally
            {
                tray.SetField("m_hoveredEmoteIndex", hovered);
                tray.SetField("m_draggedIndex", -1);
            }
            var after = Slots();
            return after?.Count == slots.Count && (from < 0 || after[from]?.EmoteDbiId == destination)
                && (to < 0 || after[to]?.EmoteDbiId == source);
        }
    }
}
