using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Hearthstone.Core.Streaming;
using Hearthstone.DataModels;
using Hearthstone.Streaming;
using Hearthstone.UI;

namespace HearthstoneAccess
{
    // What the menus need from the game's own classes that the game keeps to itself. The names looked up here are in
    // game-names.txt.
    internal static class MenuGameExtensions
    {
        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        // VisualsFormatTypeExtensions.GetCurrentVisualsFormatType (the class is internal to the game)
        private static MethodInfo s_currentVisualsFormat;

        internal static VisualsFormatType CurrentVisualsFormatType()
        {
            if (s_currentVisualsFormat == null)
            {
                s_currentVisualsFormat = typeof(GameState).Assembly.GetType("VisualsFormatTypeExtensions")?.GetMethod("GetCurrentVisualsFormatType", All);
            }
            return s_currentVisualsFormat != null ? (VisualsFormatType)s_currentVisualsFormat.Invoke(null, null) : VisualsFormatType.VFT_STANDARD;
        }

        internal static TAG_CLASS GetClass(this CollectionDeckBoxVisual deck)
        {
            var fullDef = deck.Field<DefLoader.DisposableFullDef>("m_fullDef");
            return fullDef?.EntityDef?.GetClass() ?? TAG_CLASS.INVALID;
        }

        internal static bool IsLoanerDeck(this CollectionDeckBoxVisual deck) => deck.GetCollectionDeck()?.IsLoanerDeck ?? false;

        // As a click on it does: the display gets the event a click sends, then runs its own handler
        internal static void SelectMode(this GameModeDisplay display, GameModeButtonDataModel mode)
        {
            var controller = GameUi.Part<VisualController>(display);
            var owner = controller != null ? controller.Owner : null;
            if (owner == null)
            {
                return;
            }
            var eventModel = owner.GetDataModel<EventDataModel>() ?? new EventDataModel();
            eventModel.Payload = mode;
            owner.BindDataModel(eventModel);
            Reflect.Call(display, "OnGameModeSelected");
        }

        internal static bool CanEnterMode(this GameModeDisplay display, out string reason, out GameModeDisplay.ModeLockedStatus lockedStatus)
        {
            var args = new object[] { null, null };
            var ok = (bool)(Reflect.Call(display, "CanEnterMode", args) ?? false);
            reason = args[0] as string ?? "";
            lockedStatus = args[1] is GameModeDisplay.ModeLockedStatus status ? status : GameModeDisplay.ModeLockedStatus.Locked;
            return ok;
        }

        // Starts the download a mode needs, without the game's question
        internal static bool StartModuleDownload(this GameModeDisplay display)
        {
            var selected = display.Field<GameModeButtonDataModel>("m_selectedGameModeButtonDataModel");
            if (selected == null)
            {
                return false;
            }
            var record = GameDbf.GameMode.GetRecord(selected.GameModeRecordId);
            var moduleTag = (DownloadTags.Content)Reflect.Call(display, "GetModuleTagForGameMode", record);
            if (moduleTag == DownloadTags.Content.Unknown)
            {
                return false;
            }
            var downloads = GameDownloadManagerProvider.Get();
            if (downloads != null && !downloads.IsModuleRequested(moduleTag))
            {
                downloads.DownloadModule(moduleTag);
            }
            selected.IsDownloading = true;
            display.Field<VisualController>("m_gameModeButtonController")?.SetState("GAME_MODE_DOWNLOADING");
            display.Field<PlayButton>("m_playButton")?.Disable(keepLabelTextVisible: true);
            return true;
        }

        // The deck picker
        internal static int? GetCurrentPageIndex(this DeckPickerTrayDisplay tray) => tray.Field<int>("m_currentPageIndex");

        internal static long GetLastChosenDeckId(this DeckPickerTrayDisplay tray) => (long)(Reflect.Call(tray, "GetLastChosenDeckId") ?? -1L);

        internal static void ShowPage(this DeckPickerTrayDisplay tray, int pageNum)
        {
            try
            {
                Reflect.Call(tray, "ShowPage", pageNum, false);
            }
            catch (TargetInvocationException e) when (e.InnerException is NullReferenceException && tray.GetCurrentPageIndex() == pageNum)
            {
                // The adventure deck picker has no page arrows: the game shows the page, then fails while updating them
                ModLog.Detail("ShowPage: page " + pageNum + " shown; the game's page arrows failed: " + e.InnerException.Message);
            }
        }

        internal static PlayButton PlayButton(this AbsDeckPickerTrayDisplay tray) => tray.Field<PlayButton>("m_playButton");

        internal static int GetNumQueuedDialogs(this DialogManager manager) => manager.Field<ICollection>("m_dialogRequests")?.Count ?? 0;

        internal static bool HandleEscapeKey(this BnetBar bar) => (bool)(Reflect.Call(bar, "HandleEscapeKey") ?? false);

        // The Treasures shop page
        internal static bool IsRolling(this LuckyDrawWidget widget) => widget.Field<bool>("m_isInPullPurchaseFlow");

        internal static bool CanRoll(this LuckyDrawWidget widget) => widget.Field<PopupRoot>("m_currentPopupRoot") != null && !widget.Field<bool>("m_isInErrorState");

        internal static void Roll(this LuckyDrawWidget widget) => Reflect.Call(widget, "StartLuckyDrawTransaction");

        internal static void ShowTreasure(this LuckyDrawWidget widget, int boxId)
        {
            if (!widget.Field<bool>("m_isInPullPurchaseFlow") && boxId > 0 && boxId != LuckyDrawWidget.LuckyDrawID)
            {
                Reflect.Call(widget, "SetBoxId", boxId);
            }
        }

        internal static void CloseShopPage(this LuckyDrawWidget widget) => Reflect.Call(widget, "Close");

        // A pack's card that several classes have, as the game names them on it (PackOpeningCard)
        internal static string GetFamilyClassNames(EntityDef entityDef)
        {
            var list = new List<TAG_CLASS>();
            entityDef.GetClasses(list);
            if (list.Count == 10)
            {
                return GameStrings.Get("GLUE_PACK_OPENING_ALL_CLASSES");
            }
            if (list.Count > 2)
            {
                return GameStrings.Format("GLOBAL_KEYWORD_MULTICLASS", list.Count);
            }
            string text = "";
            for (int i = 0; i < list.Count; i++)
            {
                text += GameStrings.GetClassName(list[i]);
                if (i != list.Count - 1)
                {
                    text = text + GameStrings.Get("GLOBAL_COMMA_SEPARATOR") + " ";
                }
            }
            return text;
        }

        // The coin a collection card is
        internal static CosmeticCoinDbfRecord GetCoinRecord(this CosmeticCoinManager manager, CollectibleCard card)
        {
            var map = manager.Field<Blizzard.T5.Core.Map<int, int>>("m_cardIdCoinIdMap");
            if (map == null || !map.TryGetValue(card.CardDbId, out var coinId))
            {
                ModLog.Error($"Could not find coin record for coin with DB ID: {card.CardDbId}");
                return null;
            }
            var coinRecord = GameDbf.CosmeticCoin.GetRecord(coinId);
            if (coinRecord == null)
            {
                ModLog.Error($"Could not find coin record for coin with coin ID: {coinId} (coin DB IS was {card.CardDbId})");
            }
            return coinRecord;
        }

        // One of the coins that can be chosen in the collection
        internal static bool IsCoinCard(this CosmeticCoinManager manager, string cardId)
        {
            return manager.Field<List<CollectibleCard>>("m_coinCards")?.Exists(coin => coin.CardId.Equals(cardId)) ?? false;
        }

        internal static CollectionDeck GetDeck(this DeckTrayDeckTileVisual tile) => tile.Field<CollectionDeck>("m_deck");

        // How many of the ten first heroes the player has
        internal static int NumDefaultHeroesUnlocked()
        {
            int ret = 0;
            foreach (TAG_CLASS heroClass in GameUtils.DEFAULT_HERO_CLASSES)
            {
                var heroLevel = GameUtils.GetHeroLevel(heroClass);
                if (heroLevel != null && heroLevel.CurrentLevel.Level != 0)
                {
                    ret++;
                }
            }
            return ret;
        }

        // The number on the main menu's pack button, as the game sets it (the menu-pack-count hook)
        internal static int NumPacks { get; set; }
    }
}
