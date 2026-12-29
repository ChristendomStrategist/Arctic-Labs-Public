using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The cards that come with a legendary card in the Arena draft: taking it takes them all. Right and Left through
    // them, Enter takes them, Backspace goes back to the choices.
    internal class DraftPackagePopup : IUiPopup
    {
        private static readonly DraftPackagePopup s_instance = new DraftPackagePopup();

        internal static DraftPackagePopup Get() => s_instance;

        private DraftDisplay m_display;
        private HorizontalMenu<UiItem> m_cards;
        private bool m_hasBannedCard;

        // DraftDisplay.DisplayPackageCardsConfirmation showed it for one of the choices
        internal void OnShown(DraftDisplay display, int index)
        {
            var choice = DraftScreen.GameChoices().ElementAtOrDefault(index);
            var cards = choice?.Field<List<string>>("m_packageCardIds");
            if (cards == null)
            {
                return;
            }
            m_display = display;
            m_hasBannedCard = cards.Any(GameUtils.IsBannedByArenaDenylist);
            m_cards = new HorizontalMenu<UiItem>(this, Text.Get("ACCESSIBILITY_REWRITE_ARENA_LEGENDARY_PACKAGE", "Arena legendary package"), GoBack);
            foreach (var card in cards)
            {
                m_cards.AddOption(new DraftCardItem(this, DefLoader.Get().GetEntityDef(card)), Take);
            }
            foreach (var card in RelatedCards.InSideboard(DraftScreen.SideboardOf(choice)))
            {
                m_cards.AddOption(new UiTextLines(this, card), Take);
            }
            Ui.ShowUI(this);
            m_cards.StartReading();
        }

        // PackageCardsPopup.HideTray: they were taken, or the mod went back
        internal void OnHidden()
        {
            m_cards = null;
            Ui.HideUI(this);
        }

        // What the popup's Choose button sends, which the game has off when one of the cards has been banned
        private void Take()
        {
            if (m_hasBannedCard)
            {
                Ui.Output(this, GameStrings.Get("GLUE_GHOST_CARD_BANNED_TITLE"));
                return;
            }
            GameUi.SendDown(m_display.m_packageCardsPopupWidget, "button_floaty_clicked");
        }

        // What a click beside the popup does. The choices can be taken again once the game's popup has closed: that's
        // done here at once.
        private void GoBack()
        {
            GameUi.Send(m_display.m_packageCardsPopupWidget, "SHRINK");
            foreach (var choice in m_display.GetCardVisuals() ?? new List<DraftCardVisual>())
            {
                choice.SetChosenFlag(false);
            }
            m_display.Field<PackageCardsPopup>("m_packageCardsPopup").HideTray();
        }

        public void HandlePopupInput() => m_cards?.HandlePopupInput();

        // Not a menu's usual help: it must be clear that Enter takes every one of these cards
        public string GetPopupHelp() => Words.Format(WordKey.ARENA_DRAFT_PACKAGE_HELP, KeyBinding.CONFIRM, KeyBinding.BACK);
    }
}
