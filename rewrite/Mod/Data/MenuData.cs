using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace HearthstoneAccess
{
    // What the menus say, from the data the game draws them from. Each says which of the game's methods it follows.
    internal static class MenuData
    {
        private static object s_headerTray; // the deck picker whose header the game set last, and what it set
        private static string s_header;

        internal static void Register()
        {
            Hooks.Prefix("menu-deck-picker-header", (instance, args) =>
            {
                s_headerTray = instance;
                s_header = args.Length > 0 ? args[0] as string : null;
                return false;
            });
            Hooks.Postfix("menu-black-market-button", (instance, args, result) => s_blackMarketButton = instance as BlackMarketButton);
            Hooks.Prefix("menu-set-filter-name", (instance, args) =>
            {
                if (instance is SetFilterItem item)
                {
                    s_setFilterNames.Remove(item);
                    s_setFilterNames.Add(item, args[0] as string ?? "");
                }
                return false;
            });
        }

        // What the game has written on a set, or a group of sets, in the collection's set filter (SetFilterItem.Text)
        internal static string SetFilterName(SetFilterItem item) => item != null && s_setFilterNames.TryGetValue(item, out var name) ? name : null;

        private static readonly ConditionalWeakTable<SetFilterItem, string> s_setFilterNames = new ConditionalWeakTable<SetFilterItem, string>();

        // The Black Market's button on the box, which the game loads while the event is on and tells when it may be
        // used (BlackMarketButton.SetButtonEnabledAndVisible); null when it isn't on offer
        internal static BlackMarketButton BlackMarketOnOffer =>
            s_blackMarketButton != null && s_blackMarketButton.Field<bool>("m_buttonEnabledAndVisible") ? s_blackMarketButton : null;

        private static BlackMarketButton s_blackMarketButton;

        // AbsDeckPickerTrayDisplay.SetUpHeroCrowns: whether the adventure is complete with this hero
        internal static bool AdventureCompleteWith(HeroPickerButton button)
        {
            var config = AdventureConfig.Get();
            var hero = button.GetEntityDef();
            if (hero == null || SceneMgr.Get().GetMode() != SceneMgr.Mode.ADVENTURE || !GameUtils.DoesAdventureModeUseDungeonCrawlFormat(config.GetSelectedMode()))
            {
                return false;
            }
            var adventure = GameUtils.GetAdventureDataRecord((int)config.GetSelectedAdventure(), (int)config.GetSelectedMode());
            var progress = GameSaveDataManager.Get();
            if (adventure == null || !progress.IsDataReady((GameSaveKeyId)adventure.GameSaveDataServerKey))
            {
                return false;
            }
            var key = (GameSaveKeyId)adventure.GameSaveDataServerKey;
            long card = GameUtils.TranslateCardIdToDbId(hero.GetCardId());
            long wins;
            if (adventure.DungeonCrawlDisplayHeroWinsPerChapter)
            {
                var wing = GameUtils.GetWingRecordFromMissionId((int)config.GetMission());
                return wing != null && GameSaveDataManager.GetProgressSubkeysForDungeonCrawlWing(wing, out var chapter)
                    && progress.GetSubkeyValue(key, chapter.heroCardWins, out List<long> heroes) && heroes != null && heroes.Contains(card);
            }
            if (GameSaveDataManager.AdventureDungeonCrawlHeroToSubkeyMapping.TryGetValue(card, out var heroWins))
            {
                if (!progress.GetSubkeyValue(key, heroWins, out wins))
                {
                    return false;
                }
                if (wins > 0)
                {
                    return true;
                }
            }
            return GameSaveDataManager.GetProgressSubkeyForDungeonCrawlClass(button.m_heroClass, out var byClass)
                && progress.GetSubkeyValue(key, byClass.runWins, out wins) && wins > 0;
        }

        // Box.UpdateUIState: no count while it waits for the server, otherwise the booster count as the button draws it
        // (PackOpeningButton.SetPackCount: nothing for none)
        internal static string PackCount()
        {
            var box = Box.Get();
            if (box == null)
            {
                return null;
            }
            if (box.Field<bool>("m_waitingForNetData"))
            {
                return "";
            }
            int packs = BoosterPackUtils.GetTotalBoosterCount();
            return packs <= 0 ? "" : GameStrings.Format("GLUE_PACK_OPENING_BOOSTER_COUNT", packs);
        }

        // The collection's words for a page with nothing on it, as a GameStrings key
        // (CollectionPageDisplay.ShowNoMatchesFound)
        internal static string NothingFound(CollectionManager.FindCardsResult found, bool showHints)
        {
            const string Nothing = "GLUE_COLLECTION_NO_RESULTS";
            var collection = CollectionManager.Get();
            var display = collection?.GetCollectibleDisplay();
            if (!showHints || found == null || display == null)
            {
                return Nothing;
            }
            if (display.GetViewSubmode() == CollectionUtils.ViewSubmode.CARD_ZILLIAX_MODULES)
            {
                return "GLUE_COLLECTION_NO_SAVED_VERSIONS";
            }
            if (NoTouristCards(collection, display.GetPageManager() as CollectionPageManager, found))
            {
                return "GLUE_COLLECTION_NO_CLASS_CARDS";
            }
            return found.m_resultsWithoutManaFilterExist ? "GLUE_COLLECTION_NO_RESULTS_IN_SELECTED_COST"
                : found.m_resultsWithoutSetFilterExist ? "GLUE_COLLECTION_NO_RESULTS_IN_CURRENT_SET"
                : found.m_resultsUnownedExist ? "GLUE_COLLECTION_NO_RESULTS_BUT_CRAFTABLE"
                : found.m_resultsInWildExist ? "GLUE_COLLECTION_NO_RESULTS_IN_STANDARD"
                : Nothing;
        }

        // The page of a class the deck's Tourists let it use cards from (its Perils in Paradise cards), and you have
        // none of those; with some that just don't match what's searched for, the other explanations apply
        private static bool NoTouristCards(CollectionManager collection, CollectionPageManager pages, CollectionManager.FindCardsResult found)
        {
            var deck = collection.GetEditedDeck();
            if (deck == null || pages == null)
            {
                return false;
            }
            var pageClass = pages.GetCurrentClassContextClassTag();
            bool FromTourists(CollectibleCard card) => card.Class == pageClass && card.Set == TAG_CARD_SET.ISLAND_VACATION;
            return deck.GetTouristClasses().Contains(pageClass) && (found.m_cards.Any(FromTourists) || !collection.GetOwnedCards().Any(FromTourists));
        }

        // The flavor text of the card the crafting view shows (CardInfoPane.UpdateContent,
        // CraftingManager.GetShownCardInfo), with the notice the game adds for a recently changed card
        internal static string CardFlavor()
        {
            var crafting = CraftingManager.Get();
            if (crafting == null || !crafting.GetShownCardInfo(out var entityDef, out var premium, out var variant) || entityDef == null)
            {
                return null;
            }
            string flavor = GameUtils.IsSavedZilliaxVersion(entityDef) ? (string)GameDbf.GetIndex().GetCardRecord("TOY_330").FlavorText : entityDef.GetFlavorText();
            string text = "<color=#000000ff>" + flavor + "</color>";
            if (!CraftingData.HasValueDefinition(entityDef)) return text;
            var value = CraftingManager.GetCardValue(entityDef.GetCardId(), premium, variant, out var record);
            if (value != null && value.IsOverrideActive() && CraftingUI.IsCraftingEventForCardActive(entityDef.GetCardId(), premium, variant, out _))
            {
                text += "\n\n";
                text += record == null || record.SellState != Assets.CardValue.SellState.PERMANENT_OVERRIDE_USE_CUSTOM_VALUE
                    ? GameStrings.Get("GLUE_COLLECTION_RECENTLY_NERFED")
                    : GameStrings.Get("GLUE_COLLECTION_PERMANENTLY_OVERRIDDEN_DISENCHANT");
            }
            return text;
        }

        // Card backs: the name and description in the card back's record (CardBackInfoManager, the collection's card
        // backs)
        internal static string CardBackName(int? id) => id.HasValue ? (string)GameDbf.CardBack.GetRecord(id.Value)?.Name : null;

        internal static string CardBackDescription(int? id) => id.HasValue ? (string)GameDbf.CardBack.GetRecord(id.Value)?.Description : null;

        // AbsDeckPickerTrayDisplay.SetHeaderText: the mode's name as the game last set it on this tray
        internal static string DeckPickerHeader(object tray) => ReferenceEquals(tray, s_headerTray) ? s_header ?? "" : "";
    }
}
