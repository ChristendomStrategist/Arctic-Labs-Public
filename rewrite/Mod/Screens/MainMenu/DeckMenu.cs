using System;
using System.Collections;
using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The decks to choose from in the game's deck picker (DeckPickerTrayDisplay), for ranked, casual and friendly
    // games, practice and adventures. Left and Right go through all of them, starting at the one chosen last time; the
    // game turns to the page of the deck being read.
    internal static class DeckMenu
    {
        internal static HorizontalMenu<DeckBoxItem> Of(DeckPickerTrayDisplay tray, IUiComponent reader, Action<CollectionDeckBoxVisual> choose, Action goBack)
        {
            var menu = new HorizontalMenu<DeckBoxItem>(reader, Words.Get(WordKey.SCREEN_CHOOSE_DECK_TITLE), goBack);
            menu.NameOf = item => item.Name;
            long lastTime = tray.GetLastChosenDeckId();
            int start = 0;
            var pages = tray.Field<List<CustomDeckPage>>("m_customPages");
            for (int i = 0; i < pages.Count; i++)
            {
                if (!IsOffered(tray, pages[i]))
                {
                    continue;
                }
                int page = i;
                foreach (var deck in pages[i].Field<List<CollectionDeckBoxVisual>>("m_customDecks"))
                {
                    if (deck.GetDeckID() == -1L && !deck.IsLoanerDeck())
                    {
                        continue; // no deck in this place
                    }
                    if (deck.GetDeckID() == lastTime)
                    {
                        start = menu.GetNumItems();
                    }
                    menu.AddOption(new DeckBoxItem(reader, deck), () =>
                    {
                        var reason = DisabledReason(deck);
                        if (!string.IsNullOrEmpty(reason)) Ui.Output(reader, reason);
                        else choose(deck);
                    }, () => ShowPage(tray, page));
                }
            }
            menu.SetIndex(start);
            return menu;
        }

        // The picker silently ignores disabled decks. Use the same explanations
        // as the deck box tooltip, and recheck at the time of the key press.
        internal static string DisabledReason(CollectionDeckBoxVisual deck)
        {
            if (deck == null) return CommonWords.GLOBAL_PLEASE_WAIT;
            if (deck.Field<bool>("m_isLocked")) return GameStrings.Get("GLUE_LOCKED_DECK_DESC");
            if (DeckPickerTrayDisplay.Get() == null || deck.IsDeckEnabled()) return null;
            var cards = deck.GetCollectionDeck();
            if (cards == null) return GameStrings.Format("GLUE_DISABLED_DECK_HEADER", GameStrings.GetFormatName(deck.GetFormatType()));
            if (!GameUtils.HasUnlockedClass(cards.GetClass())) return GameStrings.Get("GLUE_DISABLED_DECK_CLASS_LOCKED_DESC");
            if (cards.IsLoanerDeck) return GameStrings.Get("GLUE_COLLECTION_DECK_INVALID_LOANER_DECK_TOOLTIP_BODY");
            if (CollectionDeck.DoesModeRequireSpecificFormat(SceneMgr.Get().GetMode(), Options.GetInRankedPlayMode()))
                return GameStrings.Format("GLUE_DISABLED_DECK_DESC", GameStrings.GetFormatName(Options.GetFormatType()));
            return GameStrings.Get("GLUE_DISABLED_DECK_IN_CURRENT_MODE_DESC");
        }

        // DeckPickerTrayDisplay.IsPageValidForCurrentFormat: m_formatConfig[the format].EnabledPageTypes.Contains(the
        // page's type). Its classes are the game's own, so it's asked without naming them.
        private static bool IsOffered(DeckPickerTrayDisplay tray, CustomDeckPage page)
        {
            var config = tray.Field<IDictionary>("m_formatConfig")?[MenuGameExtensions.CurrentVisualsFormatType()];
            var types = config?.GetType().GetField("EnabledPageTypes")?.GetValue(config);
            var contains = types?.GetType().GetMethod("Contains");
            return contains == null || (bool)contains.Invoke(types, new object[] { page.DeckPageType });
        }

        private static void ShowPage(DeckPickerTrayDisplay tray, int page)
        {
            if (tray.GetCurrentPageIndex() != page)
            {
                tray.ShowPage(page);
            }
        }
    }
}
