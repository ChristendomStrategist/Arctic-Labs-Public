using System;
using System.Collections;
using System.Collections.Generic;
using Blizzard.T5.Core;
using Hearthstone.DataModels;
using PegasusShared;

namespace HearthstoneAccess
{
    // What the collection's screens need from the game's collection classes that those keep to themselves
    internal static class CollectionGameExtensions
    {
        internal static bool IsSelected(this BookTab tab) => tab.Field<bool>("m_selected");

        // Opens a finisher's details, as clicking it does
        internal static void OnFinisherClicked(this BaconCollectionPageDisplay page, BattlegroundsFinisherDataModel finisher)
        {
            var pageModel = (BattlegroundsFinisherCollectionPageDataModel)Reflect.Call(page, "GetOrCreateFinisherCollectionPageDataModel");
            var display = CollectionManager.Get().GetCollectibleDisplay() as BaconCollectionDisplay;
            if (display == null)
            {
                return;
            }
            if (!string.IsNullOrEmpty(finisher.DetailsRenderConfig))
            {
                Reflect.Call(display, "ShowFinisherDetailsRendered", finisher, pageModel);
            }
            else
            {
                Reflect.Call(display, "ShowFinisherDetailsDisplay", finisher, pageModel);
            }
            Reflect.Call(page, "MarkFinisherSeen", finisher);
        }

        // The Battlegrounds collection's page that's open
        internal static BaconCollectionPageDisplay CurrentBattlegroundsPage() => CollectionScreen.Get().GetBattlegroundsPageManager() is BookPageManager manager ? Reflect.Call(manager, "GetCurrentPage") as BaconCollectionPageDisplay : null;

        // Opens a board's details, as clicking it does (BoardSkinDisplayEventListener)
        internal static void OnBoardClicked(this BaconCollectionPageDisplay page, BattlegroundsBoardSkinDataModel board, BattlegroundsBoardSkinCollectionPageDataModel pageModel)
        {
            if (!(CollectionManager.Get().GetCollectibleDisplay() is BaconCollectionDisplay display))
            {
                return;
            }
            if (!string.IsNullOrEmpty(board.DetailsRenderConfig))
            {
                display.ShowBoardDetailsRendered(board, pageModel);
            }
            else
            {
                display.ShowBoardDetailsDisplay(board, pageModel);
            }
            Reflect.Call(page, "MarkBoardSeen", board);
        }

        // Opens an emote's details, as clicking it does (EmoteDisplayEventListener)
        internal static void OnEmoteClicked(this BaconCollectionPageDisplay page, BattlegroundsEmoteDataModel emote, BattlegroundsEmoteCollectionPageDataModel pageModel)
        {
            if (CollectionInputMgr.Get().HasHeldEmote() || !(CollectionManager.Get().GetCollectibleDisplay() is BaconCollectionDisplay display))
            {
                return;
            }
            display.ShowEmoteDetailsDisplay(emote, pageModel);
            Reflect.Call(page, "MarkEmoteSeen", emote);
        }

        internal static RuneIndicatorVisual RuneIndicator(this CollectionDeckTray tray) => tray.Field<RuneIndicatorVisual>("m_runeIndicatorVisual");

        internal static bool IsZilliaxSideboardOpen(this CollectionDeckTray tray) => tray.IsSideboardOpen && tray.Field<DeckSideboardTray>("m_currentSideboardTray") is ZilliaxDeckSideboardTray;

        internal static void OnBackOutOfCollectionScreen(this CollectionDeckTray tray) => Reflect.Call(tray, "OnBackOutOfCollectionScreen");

        // A deck is being deleted
        internal static bool IsDeleteDeckPending(this CollectionManager manager) => manager.Field<ICollection>("m_pendingDeckDeleteList")?.Count > 0;

        internal static List<DeckTrayDeckTileVisual> GetCardTiles(this DeckTrayCardListContent content) => content.Field<List<DeckTrayDeckTileVisual>>("m_cardTiles");

        internal static bool ShouldSeeFilterButton(this CollectionManagerDisplay display) => (bool)(Reflect.Call(display, "ShouldSeeFilterButton") ?? false);

        // What changing a deck to each format is called in its menu (DeckOptionsMenu)
        internal static readonly Map<FormatType, string> s_FORMAT_TO_SWITCH_STRING = new Map<FormatType, string>
        {
            { FormatType.FT_STANDARD, "GLUE_COLLECTION_TO_STANDARD" },
            { FormatType.FT_WILD, "GLUE_COLLECTION_TO_WILD" },
        };

        // Copies the deck being edited as a deck code, as the game's own copy key does
        internal static void CopyEditedDeck()
        {
            CollectionDeck editedDeck = CollectionManager.Get().GetEditedDeck();
            if (editedDeck != null && UIStatus.Get() != null)
            {
                bool canCopy = editedDeck.CanCopyAsShareableDeck(out DeckRuleViolation topViolation);
                if (topViolation != null)
                {
                    string message = CollectionDeck.GetUserFriendlyCopyErrorMessageFromDeckRuleViolation(topViolation);
                    if (!string.IsNullOrEmpty(message))
                    {
                        UIStatus.Get().AddInfo(message);
                    }
                }
                if (canCopy)
                {
                    ClipboardUtils.CopyToClipboard(editedDeck.GetShareableDeck().Serialize());
                    UIStatus.Get().AddInfo(GameStrings.Get("GLUE_COLLECTION_DECK_COPIED_TOAST"));
                }
            }
        }

        // A Death Knight deck's rune slots
        internal static int RuneSlotCount(this RuneIndicatorVisual visual) => visual.runeButtons?.Length ?? 0;

        internal static RuneType RuneAt(this RuneIndicatorVisual visual, int index)
        {
            return index >= 0 && index < visual.RuneSlotCount() ? visual.runeButtons[index].RuneType : RuneType.RT_NONE;
        }

        // Changes a slot to the next rune, as clicking it does
        internal static bool NextRune(this RuneIndicatorVisual visual, int index)
        {
            var currentDeck = visual.Field<CollectionDeck>("m_currentDeck");
            if (currentDeck == null || index < 0 || index >= visual.RuneSlotCount())
            {
                return false;
            }
            RuneButton runeButton = visual.runeButtons[index];
            runeButton.ShowNextRune();
            currentDeck.SetRuneAtIndex(runeButton.ButtonIndex, runeButton.RuneType);
            // RuneIndicatorVisual.RunePatternChanged?.Invoke(m_currentDeck): a static event, raised through its field
            var handler = typeof(RuneIndicatorVisual).GetField("RunePatternChanged", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)?.GetValue(null) as Action<CollectionDeck>;
            handler?.Invoke(currentDeck);
            foreach (KeyValuePair<string, SideboardDeck> sideboard in currentDeck.GetAllSideboards())
            {
                sideboard.Value.UpdateInvalidCardsData();
            }
            return true;
        }

        // What a mana cost filter shows (ManaFilterTab.UpdateManaText)
        internal static string ManaCostText(this ManaFilterTab tab)
        {
            int manaId = tab.Field<int>("m_manaID");
            if (manaId == -1)
            {
                return GameStrings.Get("GLUE_COLLECTION_ALL");
            }
            var text = manaId.ToString();
            return manaId == 7 ? text + GameStrings.Get("GLUE_COLLECTION_PLUS") : text;
        }

        internal const int NUM_MANA_FILTERS = 7;
    }
}
