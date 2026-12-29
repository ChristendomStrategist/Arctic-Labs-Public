using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Choosing the deck you keep once the loaner decks' time is up (LoanerDeckDisplay). PopupHooks.cs drives it.
    internal class LoanerDecksScreen : IUiScreen
    {
        private static readonly LoanerDecksScreen s_instance = new LoanerDecksScreen();

        internal static LoanerDecksScreen Get() => s_instance;

        private enum State
        {
            INTRO,
            BROWSING_DECKS,
            VIEW_DECK_MENU,
            VIEW_DECK_CARDS
        }

        private LoanerDeckDisplay m_target;
        private State m_state;
        private UiMenu m_deckMenu;
        private UiList<LoanerDeckItem> m_decks;
        private LoanerDeckItem m_deck;
        private UiList<DeckCardItem> m_deckCards;

        internal LoanerDecksScreen Attach(LoanerDeckDisplay target)
        {
            if (target != m_target)
            {
                GameUi.StartFresh(this);
                m_target = target;
            }
            return this;
        }

        internal void Read()
        {
            if (Ui.IsCurrentlyFocused(this))
            {
                return;
            }
            m_decks = new UiList<LoanerDeckItem>(null, Decks());
            m_deckCards = new UiList<DeckCardItem>(null, new List<DeckCardItem>());
            SetupDeckMenu();
            m_state = State.INTRO;
            Ui.SetScreen(this);
            Ui.Output(this, GameStrings.Get("GLUE_LOANER_DECK_TIME_REACHED"));
            Ui.Output(this, GameStrings.Get("GLUE_LOANER_DECK_CHOOSE_DECK"));
            Ui.Output(this, Sayings.PRESS_ENTER_TO_CONTINUE);
        }

        // The decks in the order the game gives its buttons (InitializeDeckSelectorButtons, which shows none when it
        // has fewer buttons than decks)
        private List<LoanerDeckItem> Decks()
        {
            var items = new List<LoanerDeckItem>();
            var decks = FreeDeckMgr.Get().GetLoanerDecksAsMap();
            var templates = FreeDeckMgr.Get().GetLoanerDeckTemplateMap();
            if (m_target.ClassButtonReferences.Count < templates.Count)
            {
                ModLog.Error("loaner decks: the game has fewer buttons than decks");
                return items;
            }
            foreach (var template in templates)
            {
                if (decks.TryGetValue(template.Key, out var deck))
                {
                    items.Add(new LoanerDeckItem(deck, template.Value));
                }
            }
            return items;
        }

        private void SetupDeckMenu()
        {
            m_deckMenu = new UiMenu(null, null, OnGoBackFromDeckMenu);
            m_deckMenu.AddOption(Words.Get(WordKey.SCREEN_ADVENTURE_SCREEN_ADVENTURE_MENU_READ_DECK_OPTION), ReadDeckCards);
            m_deckMenu.AddOption(GameStrings.Get("GLUE_LOANER_DECK_CLAIM"), () => m_target.ConfirmDeckSelection("ConfirmDeckChoice"));
            m_deckMenu.AddOption(Words.Get(WordKey.SCREEN_GO_BACK), OnGoBackFromDeckMenu);
        }

        private void ReadDeckCards()
        {
            m_deckCards.Items.Clear();
            foreach (var slot in m_deck.Deck.GetSlots())
            {
                m_deckCards.Items.Add(new DeckCardItem(null, slot, deck: m_deck.Deck));
            }
            m_state = State.VIEW_DECK_CARDS;
            m_deckCards.StartReadingFromIndex(0);
        }

        private void OnGoBackFromDeckMenu()
        {
            m_state = State.BROWSING_DECKS;
            m_decks.StartReading();
        }

        // What the deck's button does (LoanerDeckSelectButton.OnDeckChoiceButtonClicked): the game shows it, and it's
        // the one it claims
        private void Choose(LoanerDeckItem item)
        {
            m_deck = item;
            var template = item.Template;
            var choice = m_target.LoanerDeckInfoDataModel;
            if (choice != null)
            {
                var record = GameDbf.Deck.GetRecord(template.DeckId);
                choice.DeckChoiceTemplateId = template.ID;
                choice.DeckChoiceName = record.Name;
                choice.DeckChoiceFlavourText = record.Description;
                choice.DeckChoiceClassName = GameStrings.GetClassName((TAG_CLASS)template.ClassId);
            }
            var details = m_target.Field<LoanerDeckDetailsController>("m_loanerDeckDetailsController");
            if (details != null)
            {
                details.ShowDeckChoiceDetails(template);
                details.ShowDeckCardList(template.DeckRecord);
            }
            m_target.SetCurrentlySelectedDeckTemplate(template);
        }

        public void HandleInput()
        {
            switch (m_state)
            {
                case State.INTRO:
                    if (KeyBinding.CONFIRM.IsPressed())
                    {
                        m_target.OnLoanerDeckTimeExpired(); // the notice's own button calls it
                        m_state = State.BROWSING_DECKS;
                        m_decks.StartReading();
                    }
                    break;
                case State.BROWSING_DECKS:
                    if (KeyBinding.CONFIRM.IsPressed())
                    {
                        if (m_decks.GetItemBeingRead() is LoanerDeckItem item)
                        {
                            Choose(item);
                            m_state = State.VIEW_DECK_MENU;
                            m_deckMenu.SetIndex(0);
                            m_deckMenu.StartReading();
                        }
                        return;
                    }
                    m_decks.HandlePopupInput();
                    break;
                case State.VIEW_DECK_MENU:
                    m_deckMenu.HandlePopupInput();
                    break;
                case State.VIEW_DECK_CARDS:
                    if (KeyBinding.BACK.IsPressed())
                    {
                        m_state = State.VIEW_DECK_MENU;
                        m_deckMenu.StartReading();
                        return;
                    }
                    m_deckCards.HandlePopupInput();
                    break;
            }
        }

        public string GetHelp()
        {
            switch (m_state)
            {
                case State.INTRO:
                    return Sayings.PRESS_ENTER_TO_CONTINUE;
                case State.BROWSING_DECKS:
                    return m_decks.GetHelp(false);
                case State.VIEW_DECK_MENU:
                    return m_deckMenu.GetHelp();
                case State.VIEW_DECK_CARDS:
                    return m_deckCards.GetHelp(true);
            }
            return null;
        }

        public void OnGainedFocus()
        {
        }
    }
}
