using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using Hearthstone.UI;
using HearthstoneAccess.Core;
using PegasusShared;

namespace HearthstoneAccess
{
    // The Arena draft. While choosing (a hero, a hero power, then the cards): Right and Left through the choices, Enter
    // takes one (a hero or hero power is confirmed with a second Enter), and D switches to your deck so far and back.
    // After an Underground loss and its new cards, the deck editor: Enter moves a card between your deck and the
    // redraft slots, Space picks one up to swap it with another, C and D switch between the slots and the deck, Shift+D
    // says how many cards are in the deck, and E, then E or Enter, finishes.
    internal class DraftScreen : IUiRefocusable
    {
        private static readonly DraftScreen s_instance = new DraftScreen();

        internal static DraftScreen Get() => s_instance;

        private DraftDisplay m_display;
        private UiList<DraftCardItem> m_choices;
        private UiList<DeckCardItem> m_deck; // your deck so far while it's being read, or null

        // The deck editor
        private UiList<DeckCardItem> m_editedDeck;
        private UiList<RedraftSlotItem> m_slots; // while the redraft slots are being read, or null
        private bool m_askedToFinish;

        internal DraftScreen Attach(DraftDisplay display)
        {
            if (display != m_display)
            {
                GameUi.StartFresh(this);
                m_display = display;
            }
            return this;
        }

        private bool Editing => m_display.GetDraftMode() == DraftDisplay.DraftMode.ACTIVE_DRAFT_DECK;

        private static DraftSlotType SlotType => DraftManager.Get().GetSlotType();

        // DraftDisplay.PositionAndShowChoices: there's something to choose
        internal void OnChoicesShown()
        {
            var cards = new List<DraftCardItem>();
            // The game skips missing actors but still numbers each choice by its original slot.
            bool legendary = true;
            int index = 0;
            foreach (var choice in GameChoices())
            {
                var actor = choice.Field<Actor>("m_actor");
                var card = actor != null ? actor.GetEntityDef() : null;
                if (card != null)
                {
                    legendary &= card.GetRarity() == TAG_RARITY.LEGENDARY;
                    cards.Add(new DraftCardItem(this, card, SideboardOf(choice), index));
                }
                index++;
            }
            m_choices = new UiList<DraftCardItem>(this, cards);
            Ui.ShowUI(this);
            if (m_deck == null && cards.Count > 0)
            {
                SayPhase(legendary);
                m_choices.StartReading();
            }
        }

        private void SayPhase(bool legendary)
        {
            var draft = DraftManager.Get();
            if (SlotType == DraftSlotType.DRAFT_SLOT_HERO_POWER)
                Ui.Output(this, draft.CurrentSeasonIsDualClass
                    ? Text.Get("ACCESSIBILITY_REWRITE_ARENA_FIRST_CLASS", "Choose a hero power for your first class")
                    : GameStrings.Get("GLUE_ARENA_PHASE_HERO_POWER"));
            else if (SlotType == DraftSlotType.DRAFT_SLOT_HERO)
                Ui.Output(this, draft.CurrentSeasonIsDualClass
                    ? Text.Get("ACCESSIBILITY_REWRITE_ARENA_SECOND_CLASS", "Choose a hero for your second class")
                    : GameStrings.Get("GLUE_ARENA_PHASE_HERO"));
            else if (draft.IsRedrafting())
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_ARENA_NEW_PICK", "New card {0} of {1}", draft.GetRedraftSlot() + 1, draft.GetMaxRedraftSlot() + 1));
            else if (draft.GetDraftDeck() is CollectionDeck deck)
            {
                if (legendary) Ui.Output(this, GameStrings.Get("GLUE_ARENA_DRAFT_LEG_DETAIL").TrimEnd(':', ' '));
                Ui.Output(this, ArenaDeckList.Count(deck));
            }
        }

        // The game's own list (of a class private to it): what's offered, with the cards that come with it
        internal static IEnumerable<object> GameChoices() => (DraftDisplay.Get().Field<object>("m_choices") as IList)?.Cast<object>() ?? Enumerable.Empty<object>();

        // The cards inside a card that's offered (E.T.C.'s band, Zilliax's modules)
        internal static List<string> SideboardOf(object choice) => choice.Field<List<string>>("m_sideboardCardIds");

        // DraftDisplay.OnHeroClicked: a hero or hero power was picked, and a second Enter confirms it
        internal void OnHeroPicked()
        {
            if (SlotType == DraftSlotType.DRAFT_SLOT_HERO)
            {
                Ui.Output(this, Words.Format(WordKey.ARENA_DRAFT_HERO_CONFIRM_PROMPT, KeyBinding.CONFIRM, KeyBinding.BACK));
            }
            else if (SlotType == DraftSlotType.DRAFT_SLOT_HERO_POWER)
            {
                Ui.Output(this, Words.Format(WordKey.ARENA_DRAFT_HERO_POWER_CONFIRM_PROMPT, KeyBinding.CONFIRM, KeyBinding.BACK));
            }
        }

        // DraftDisplay.SetupEditDeckTray: the deck editor opened
        internal void OnEditorOpened()
        {
            Ui.ShowUI(this);
            m_slots = null;
            m_askedToFinish = false;
            m_editedDeck = new UiList<DeckCardItem>(this, EditedCards());
            if (m_editedDeck.Count > 0)
            {
                m_editedDeck.StartReading();
            }
        }

        // What was over it closed: what was being read is read again, except after a card was taken (the next ones are
        // on their way)
        public void OnGainedFocus()
        {
            if (Editing)
            {
                ReadEditor();
            }
            else if (m_deck != null)
            {
                m_deck.StartReading();
            }
            else if (m_choices?.Count > 0 && m_display.GetCardVisuals()?.Any(card => card.IsChosen()) != true)
            {
                m_choices.StartReading();
            }
        }

        public void HandlePopupInput()
        {
            if (Editing)
            {
                HandleEditorKeys();
            }
            else if (KeyBinding.ARENA_REDRAFT_DECK_COUNT.IsPressed())
            {
                DeckReadings.ReadCurve(this, DraftManager.Get().GetDraftDeck());
            }
            else if (m_deck != null)
            {
                if (KeyBinding.BACK.IsPressed() || KeyBinding.ARENA_TOGGLE_DRAFTING_DECK.IsPressed())
                {
                    m_deck = null;
                    if (m_choices?.Count > 0)
                    {
                        m_choices.StartReading();
                    }
                }
                else
                {
                    m_deck.HandlePopupInput();
                }
            }
            else
            {
                HandleChoiceKeys();
            }
        }

        // ---- Choosing

        private void HandleChoiceKeys()
        {
            bool heroPicked = m_display.IsInHeroSelectMode();
            bool confirm = KeyBinding.CONFIRM.IsPressed();
            bool cancel = heroPicked && KeyBinding.BACK.IsPressed();
            if (heroPicked && (confirm || cancel))
            {
                // The zoomed hero or power remains selected while it moves back. Confirming it
                // then can submit the cancelled pick. Normal confirmation happens during zoom.
                var state = m_display.Field<DraftDisplay.HeroAnimationState>("m_heroAnimationState");
                if (state == DraftDisplay.HeroAnimationState.ANIMATING_CANCEL || state == DraftDisplay.HeroAnimationState.ANIMATING_SELECT)
                {
                    if (confirm) Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                    return;
                }
            }
            if (confirm)
            {
                var current = m_choices?.GetItemBeingRead();
                if (current == null)
                {
                    Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                    return;
                }
                Choose(current.ChoiceIndex, heroPicked);
            }
            else if (cancel)
            {
                m_display.DoHeroCancelAnimation();
            }
            else if (KeyBinding.BACK.IsPressed())
            {
                LeaveDraft();
            }
            else if (KeyBinding.ARENA_TOGGLE_DRAFTING_DECK.IsPressed())
            {
                m_deck = ArenaDeckList.Read(this);
            }
            else
            {
                m_choices?.HandlePopupInput();
            }
        }

        // Press the tray's own button so both the animation and the client
        // state change. Its OnMovedToLanding hook returns focus to the menu.
        private void LeaveDraft()
        {
            if (m_display.DraftAnimationIsComplete() && !GameUtils.IsAnyTransitionActive()
                && m_display.GetCardVisuals()?.Any(card => card != null && card.IsChosen()) != true)
            {
                var widget = m_display.Field<Widget>("m_arenaDraftScreenWidget");
                var exit = GameUi.LayoutPart(widget, click =>
                {
                    if (!click.Active) return false;
                    var node = click.transform;
                    while (node.parent != null && node.parent.name != "DraftTray") node = node.parent;
                    return node.parent != null && (node.name == "ExitButton" || node.name == "Button_Framed_Simple");
                });
                var target = exit?.PegUIElement();
                if (target != null)
                {
                    GameUi.PressOnce(this, () => GameUi.Press(target));
                    return;
                }
            }
            Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
        }

        private void Choose(int index, bool heroPicked)
        {
            if (heroPicked)
            {
                // Again on the same one confirms it; on another one, the choice is open again
                if (index == m_display.Field<int>("m_zoomedHeroIndex") - 1)
                {
                    m_display.ClickConfirmButton();
                }
                else
                {
                    m_display.DoHeroCancelAnimation();
                }
                return;
            }
            var card = ChoiceCard(index);
            if (card == null || card.IsChosen() || !m_display.DraftAnimationIsComplete() || GameUtils.IsAnyTransitionActive())
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
            }
            else if (!m_display.IsChoiceValid(index + 1))
            {
                Ui.Output(this, GameStrings.Get("GLUE_GHOST_CARD_BANNED_TITLE"));
            }
            else
            {
                card.ChooseThisCard();
            }
        }

        // The part of a choice that takes it when it's clicked. A hero power's is on the power itself, the others' on
        // the card.
        private DraftCardVisual ChoiceCard(int index)
        {
            if (SlotType == DraftSlotType.DRAFT_SLOT_HERO_POWER)
            {
                var powers = m_display.Field<Actor[]>("m_subclassHeroPowerActors");
                return powers == null || index < 0 || index >= powers.Length ? null : GameUi.Part<DraftCardVisual>(powers[index]?.GetCollider());
            }
            var cards = m_display.GetCardVisuals();
            return cards?.Find(card => card != null && card.GetChoiceNum() == index + 1);
        }

        // ---- The deck editor after an Underground loss

        // The card that's been picked up to swap it, if any
        private string PickedUp => m_display.Field<string>("m_draggingCardId");
        private bool PickedUpFromDeck => m_display.IsDraggingCardFromDeck();
        private bool PickedUpFromSlot => !string.IsNullOrEmpty(PickedUp) && !PickedUpFromDeck;

        // The game's own list. It puts each slot in when that has loaded, in whatever order that is, and then takes a
        // slot's number for its place in the list. So the list is put in the order of the numbers: until a card has been
        // moved that changes nothing else, as the slots all start alike.
        private List<RedraftCardSlot> Slots
        {
            get
            {
                var slots = m_display.Field<List<RedraftCardSlot>>("m_redraftCardSlots");
                if (slots != null && slots.TrueForAll(slot => slot != null))
                {
                    slots.Sort((a, b) => a.Index.CompareTo(b.Index));
                }
                return slots;
            }
        }

        // The game binds these asynchronously. Its move methods validate the slot index against
        // the first list, then use it in both lists after already changing the deck.
        private bool SlotsReady()
        {
            var slots = Slots;
            var widgets = m_display.m_redraftCardSlotWidgets;
            if (slots != null && slots.Count > 0 && widgets != null && widgets.Count >= slots.Count)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    if (slots[i] == null || slots[i].Index != i || widgets[i] == null)
                    {
                        Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                        return false;
                    }
                }
                return true;
            }
            Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
            return false;
        }

        private static CardDataModel CardIn(RedraftCardSlot slot) => slot?.GetWidget()?.GetDataModel<CardDataModel>();

        // Match the game's check before adding a slot to the deck, including through a swap.
        private bool CanAdd(CardDataModel card)
        {
            if (!string.IsNullOrEmpty(card.CardId) && !GameUtils.IsBannedByArenaDenylist(card.CardId)) return true;
            Ui.Output(this, Words.Get(WordKey.GLOBAL_CANNOT_DO_THAT));
            return false;
        }

        // The rows of the game's deck list in the editor
        private List<DeckCardItem> EditedCards()
        {
            foreach (var tray in m_display.m_draftDeckTrays)
            {
                var rows = tray?.GetCardsContent()?.GetCardTiles();
                if (rows != null && rows.Count > 0)
                {
                    return rows.Where(row => row.IsInUse()).Select(row => new DeckCardItem(this, row)).ToList();
                }
            }
            return new List<DeckCardItem>();
        }

        private List<RedraftSlotItem> SlotItems()
        {
            var items = new List<RedraftSlotItem>();
            foreach (var slot in Slots)
            {
                var card = CardIn(slot);
                items.Add(new RedraftSlotItem(this, slot, card == null ? null : DefLoader.Get().GetEntityDef(card.CardId)));
            }
            return items;
        }

        // From where you were, with what's there now (the game's question about too many cards can put the old deck
        // back)
        private void ReadEditor()
        {
            if (m_slots != null)
            {
                m_slots.UpdateItems(SlotItems());
                m_slots.StartReading();
            }
            else if (m_editedDeck != null)
            {
                m_editedDeck.UpdateItems(EditedCards());
                m_editedDeck.StartReading();
            }
        }

        private void HandleEditorKeys()
        {
            if (m_editedDeck == null || HandleFinish())
            {
                return;
            }
            if (KeyBinding.BACK.IsPressed() && !string.IsNullOrEmpty(PickedUp))
            {
                PutDown();
                Ui.Output(this, Words.Get(WordKey.ARENA_REDRAFT_DRAG_CANCELLED));
            }
            else if (KeyBinding.ARENA_REDRAFT_DECK_COUNT.IsPressed())
            {
                Ui.Output(this, Words.Format(WordKey.ARENA_REDRAFT_DECK_COUNT, m_display.Field<int>("m_deckCount")));
            }
            else if (m_slots != null)
            {
                HandleSlotKeys();
            }
            else
            {
                HandleDeckKeys();
            }
        }

        // E asks whether you're done, and E or Enter right after it says yes
        private bool HandleFinish()
        {
            if (m_askedToFinish && (KeyBinding.CONFIRM.IsPressed() || KeyBinding.ARENA_EXIT_REDRAFT.IsPressed()))
            {
                m_askedToFinish = false;
                m_display.HandleArenaDraftScreenEvent("EDITDECK_PRESSED"); // the game's Done button
                return true;
            }
            if (KeyBinding.ARENA_EXIT_REDRAFT.IsPressed())
            {
                m_askedToFinish = true;
                Ui.Output(this, Words.Format(WordKey.ARENA_EXIT_REDRAFT_CONFIRM, KeyBinding.CONFIRM, KeyBinding.ARENA_EXIT_REDRAFT));
                return true;
            }
            if (KeyContext.AnyKeyDown)
            {
                m_askedToFinish = false;
            }
            return false;
        }

        private void HandleDeckKeys()
        {
            if (KeyBinding.CONFIRM.IsPressed())
            {
                var card = m_editedDeck.GetItemBeingRead()?.GetCardTile();
                if (card != null)
                {
                    MoveToSlot(card);
                }
            }
            else if (KeyBinding.ARENA_REDRAFT_START_DRAG.IsPressed())
            {
                PickUpFromDeck();
            }
            else if (KeyBinding.ARENA_REDRAFTING_VIEW_SLOTS.IsPressed())
            {
                PutDown();
                ReadSlots();
            }
            else
            {
                m_editedDeck.HandlePopupInput();
            }
        }

        // Out of the deck into the first free slot, or in place of the card that was picked up from a slot
        private void MoveToSlot(DeckTrayDeckTileVisual card)
        {
            if (!SlotsReady())
            {
                return;
            }
            if (PickedUpFromSlot)
            {
                if (Swap(card.GetCardID(), card.GetPremium(), PickedUp, m_display.Field<TAG_PREMIUM>("m_draggingCardPremium"), m_display.Field<RedraftCardSlot>("m_draggingOriginCardSlot")))
                {
                    m_editedDeck.UpdateItems(EditedCards());
                    m_editedDeck.ReadNextItem(0);
                }
                PutDown();
                return;
            }
            m_display.UpdateHoveredCardSlot(null);
            if (m_display.RemoveCardFromArenaDeck(card.GetCardID(), card.GetPremium()))
            {
                m_editedDeck.UpdateItems(EditedCards());
            }
            m_editedDeck.ReadNextItem(0);
        }

        private void PickUpFromDeck()
        {
            if (PickedUpFromSlot)
            {
                Ui.Output(this, Words.Format(WordKey.ARENA_REDRAFT_ALREADY_DRAGGING_FROM_SLOT, KeyBinding.CONFIRM, KeyBinding.BACK));
                return;
            }
            var card = m_editedDeck.GetItemBeingRead()?.GetCardTile();
            if (card != null)
            {
                PickUp(card.GetCardID(), card.GetPremium(), null);
                Ui.Output(this, Words.Format(WordKey.ARENA_REDRAFT_PROMPT_SWAP_SLOT, KeyBinding.CONFIRM));
                ReadSlots();
            }
        }

        private void ReadSlots()
        {
            if (Slots == null || Slots.Count == 0)
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                PutDown();
                return;
            }
            m_slots = new UiList<RedraftSlotItem>(this, SlotItems());
            m_slots.StartReading();
        }

        private void HandleSlotKeys()
        {
            var slot = m_slots.GetItemBeingRead()?.Slot;
            if (KeyBinding.CONFIRM.IsPressed() && slot != null)
            {
                MoveToDeck(slot);
            }
            else if (KeyBinding.ARENA_REDRAFT_START_DRAG.IsPressed() && slot != null)
            {
                PickUpFromSlot(slot);
            }
            else if (KeyBinding.ARENA_REDRAFTING_VIEW_DECK.IsPressed())
            {
                PutDown();
                ReadEditedDeck();
            }
            else
            {
                m_slots.HandlePopupInput();
            }
        }

        // Out of a slot into the deck, or in place of the card that was picked up from the deck
        private void MoveToDeck(RedraftCardSlot slot)
        {
            if (!SlotsReady())
            {
                return;
            }
            var card = CardIn(slot);
            bool swapping = PickedUpFromDeck;
            if (card == null || !slot.HasCard)
            {
                if (swapping)
                {
                    Ui.Output(this, Words.Get(WordKey.ARENA_REDRAFT_SLOT_EMPTY_ERROR));
                }
                else
                {
                    m_slots.ReadNextItem(0);
                }
                return;
            }
            if (!CanAdd(card)) return;
            bool moved = swapping
                ? Swap(PickedUp, m_display.Field<TAG_PREMIUM>("m_draggingCardPremium"), card.CardId, card.Premium, slot)
                : Reflect.Call(m_display, "AddCardtoArenaDeck", card.CardId, card.Premium, slot.Index) as bool? == true;
            if (swapping)
            {
                PutDown();
            }
            if (moved)
            {
                m_editedDeck.UpdateItems(EditedCards());
                ReadSlots();
            }
        }

        private void PickUpFromSlot(RedraftCardSlot slot)
        {
            if (PickedUpFromDeck)
            {
                Ui.Output(this, Words.Format(WordKey.ARENA_REDRAFT_ALREADY_DRAGGING_FROM_DECK, KeyBinding.CONFIRM, KeyBinding.BACK));
                return;
            }
            var card = CardIn(slot);
            if (card == null || !slot.HasCard)
            {
                Ui.Output(this, Words.Get(WordKey.ARENA_REDRAFT_SLOT_EMPTY_ERROR));
                return;
            }
            if (!CanAdd(card)) return;
            PickUp(card.CardId, card.Premium, slot);
            Ui.Output(this, Words.Format(WordKey.ARENA_REDRAFT_PROMPT_SWAP_DECK, KeyBinding.CONFIRM));
            ReadEditedDeck();
        }

        private void ReadEditedDeck()
        {
            m_slots = null;
            m_editedDeck.StartReading();
        }

        // The game's own steps of dragging a card, which it keeps the record of: from a slot, or from the deck when
        // slot is null
        private void PickUp(string cardId, TAG_PREMIUM premium, RedraftCardSlot slot) => Reflect.Call(m_display, "StartDragState", cardId, premium, slot != null, slot);

        private void PutDown() => Reflect.Call(m_display, "ResetDragState");

        private bool Swap(string deckCard, TAG_PREMIUM deckPremium, string slotCard, TAG_PREMIUM slotPremium, RedraftCardSlot slot)
        {
            return slot != null && Reflect.Call(m_display, "SwapCardFromDraftAndCollection", deckCard, deckPremium, slotCard, slotPremium, slot) as bool? == true;
        }

        // ---- Help

        public string GetPopupHelp()
        {
            if (Editing)
            {
                var help = Words.Format(m_slots != null ? WordKey.ARENA_REDRAFT_SLOT_HELP : WordKey.ARENA_REDRAFT_DECK_HELP,
                    KeyBinding.CONFIRM, KeyBinding.ARENA_REDRAFT_START_DRAG, KeyBinding.CONFIRM, KeyBinding.ARENA_REDRAFT_STOP_DRAG);
                return help + " " + Words.Format(WordKey.ARENA_REDRAFT_GENERAL_HELP, KeyBinding.ARENA_REDRAFT_DECK_COUNT, KeyBinding.ARENA_EXIT_REDRAFT);
            }
            var keys = Words.Format(WordKey.ARENA_DRAFT_SWITCH_HELP, KeyBinding.ARENA_TOGGLE_DRAFTING_DECK);
            var more = Text.Get("ACCESSIBILITY_REWRITE_ARENA_CHOICE_HELP", "{0} reads the mana curve and hero power. {1} goes back.", KeyBinding.ARENA_REDRAFT_DECK_COUNT, KeyBinding.BACK);
            if (m_deck != null)
            {
                return more + " " + m_deck.GetHelp(true) + ". " + keys;
            }
            if (SlotType == DraftSlotType.DRAFT_SLOT_HERO_POWER)
            {
                keys = Words.Format(WordKey.ARENA_DRAFT_HERO_POWER_CONFIRM_HELP, KeyBinding.CONFIRM, KeyBinding.BACK);
            }
            else if (SlotType == DraftSlotType.DRAFT_SLOT_HERO || m_display.IsInHeroSelectMode())
            {
                keys = Words.Format(WordKey.ARENA_DRAFT_HERO_CONFIRM_HELP, KeyBinding.CONFIRM, KeyBinding.BACK);
            }
            return m_choices?.GetHelp(false) + ". " + keys + " " + more;
        }
    }
}
