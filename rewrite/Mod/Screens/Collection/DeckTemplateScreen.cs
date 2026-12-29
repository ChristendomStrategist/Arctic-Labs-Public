using System.Collections.Generic;
using PegasusShared;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Choosing a recommended deck, or a custom one, when you make a new deck (DeckTemplatePicker). DetailHooks.cs
    // drives it.
    internal class DeckTemplateScreen : IUiScreen
    {
        private static readonly DeckTemplateScreen s_instance = new DeckTemplateScreen();

        internal static DeckTemplateScreen Get() => s_instance;

        private enum State
        {
            LOADING,
            CHOOSING_TEMPLATE,
            TEMPLATE_CHOSEN,
            CUSTOM_DECK_CHOSEN
        }

        private DeckTemplatePicker m_target;
        private State m_state;
        private UiList<DeckCardItem> m_preview;
        private HorizontalMenu<DeckTemplateItem> m_decks;

        internal DeckTemplateScreen Attach(DeckTemplatePicker target)
        {
            if (target != null && target != m_target)
            {
                GameUi.StartFresh(this);
            }
            m_target = target;
            return this;
        }

        internal void Read()
        {
            m_state = State.LOADING;
            Ui.SetScreen(this);
            ReadDecks();
        }

        // The decks the game offers for the class and format (DeckTemplatePicker.SetDeckFormatAndClass: one button
        // each), then the custom deck
        private void ReadDecks()
        {
            m_preview = null;
            var heroClass = m_target.Field<TAG_CLASS>("m_currentSelectedClass");
            var templates = CollectionManager.Get().GetNonStarterTemplateDecks(m_target.Field<FormatType>("m_currentSelectedFormat"), heroClass);
            var buttons = m_target.Field<List<DeckTemplatePickerButton>>("m_pickerButtons");

            m_decks = new HorizontalMenu<DeckTemplateItem>(this, GameStrings.Format("GLUE_DECK_TEMPLATE_CHOOSE_DECK", GameStrings.GetClassName(heroClass)), LeaveTemplates);
            for (int i = 0; i < buttons.Count && i < (templates?.Count ?? 0); i++)
            {
                var button = buttons[i];
                m_decks.AddOption(new DeckTemplateItem(this, button, templates[i].m_title), () => button.TriggerRelease());
            }
            var custom = m_target.m_customDeckButton;
            m_decks.AddOption(new DeckTemplateItem(this, custom, GameStrings.Get("GLUE_DECK_TEMPLATE_CUSTOM_DECK"), true), () => custom.TriggerRelease());
            m_decks.StartReading();

            m_state = State.CHOOSING_TEMPLATE;
        }

        private void LeaveTemplates()
        {
            if (SceneMgr.Get()?.GetMode() != SceneMgr.Mode.COLLECTIONMANAGER)
            {
                GameUi.GoBackToHub();
                return;
            }
            m_state = State.LOADING;
            Navigation.GoBack();
        }

        private void PreviewCards()
        {
            // The game has put the selected recipe into the tray without creating a deck.
            var deck = CollectionDeckTray.Get()?.GetCardsContent()?.GetEditingDeck();
            if (deck == null || deck.GetSlots().Count == 0)
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            m_preview = new UiList<DeckCardItem>(this, deck.GetSlots().ConvertAll(slot => new DeckCardItem(this, slot, false, deck)));
            m_preview.StartReading();
        }

        // The game chooses one itself as it opens: only said while the player is choosing
        internal void OnChosen(bool isCustomDeck)
        {
            if (m_state == State.CHOOSING_TEMPLATE)
            {
                m_state = isCustomDeck ? State.CUSTOM_DECK_CHOSEN : State.TEMPLATE_CHOSEN;
                var recipe = m_target.Field<CollectionManager.TemplateDeck>("m_currentSelectedDeck");
                Ui.Output(this, isCustomDeck ? GameStrings.Get("GLUE_DECK_TEMPLATE_CUSTOM_DECK_DESCRIPTION") : recipe?.m_description);
                Ui.Output(this, Words.Format(isCustomDeck ? WordKey.SCREEN_COLLECTION_MANAGER_CUSTOM_DECK_CHOOSE_HELP
                    : WordKey.SCREEN_COLLECTION_MANAGER_RECIPE_CHOOSE_HELP, KeyBinding.CONFIRM, KeyBinding.BACK));
            }
        }

        public void HandleInput()
        {
            if (m_preview != null)
            {
                if (KeyBinding.BACK.IsPressed())
                {
                    m_preview = null;
                    m_decks?.ReadCurrentOption();
                }
                else m_preview.HandlePopupInput();
            }
            else if (m_state == State.TEMPLATE_CHOSEN && KeyBinding.SEE_PLAYER_DECK.IsPressed())
            {
                PreviewCards();
            }
            else if (m_state == State.CHOOSING_TEMPLATE)
            {
                m_decks?.HandlePopupInput();
            }
            else if (m_state == State.TEMPLATE_CHOSEN || m_state == State.CUSTOM_DECK_CHOSEN)
            {
                if (KeyBinding.CONFIRM.IsPressed())
                {
                    m_target.m_chooseButton?.TriggerRelease();
                }
                else if (KeyBinding.BACK.IsPressed())
                {
                    ReadDecks();
                }
            }
        }

        public string GetHelp()
        {
            if (m_preview != null) return m_preview.GetHelp(true);
            switch (m_state)
            {
                case State.TEMPLATE_CHOSEN:
                    return SpokenText.CombineSentences(Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_RECIPE_CHOOSE_HELP, KeyBinding.CONFIRM, KeyBinding.BACK),
                        Text.Get("ACCESSIBILITY_REWRITE_DECK_RECIPE_PREVIEW", "Press {0} to read the recommended cards", KeyBinding.SEE_PLAYER_DECK));
                case State.CUSTOM_DECK_CHOSEN:
                    return Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_CUSTOM_DECK_CHOOSE_HELP, KeyBinding.CONFIRM, KeyBinding.BACK);
                case State.CHOOSING_TEMPLATE:
                    return m_decks?.GetHelp();
            }
            return "";
        }

        public void OnGainedFocus()
        {
            if (m_preview != null) m_preview.StartReadingFromIndex(m_preview.GetItemBeingReadIndex());
            else if (m_state == State.CHOOSING_TEMPLATE)
            {
                m_decks?.StartReading();
            }
            else if (m_state != State.LOADING)
            {
                Ui.Output(this, GetHelp());
            }
        }
    }
}
