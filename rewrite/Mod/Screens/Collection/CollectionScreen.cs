using System;
using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    class CollectionScreen : IUiScreen, IUiPopup
    {
        private enum Mode
        {
            INVALID,
            TRADITIONAL,
            EMBEDDED,
            BACON,
            LETTUCE
        }

        private enum State
        {
            LOADING,
            MAIN_MENU,
            BROWSE_COLLECTION_MENU,
            BROWSING_CARDS,
            BROWSING_COINS,
            BROWSING_PETS,
            BROWSING_CARD_BACKS,
            BROWSING_HERO_SKINS,
            BROWSING_HERO_SKIN_CLASSES,
            MANAGE_DECKS_MENU,
            BROWSING_DECKS_FOR_EDITING,
            BROWSING_DECKS_FOR_DELETING,
            EDIT_DECK_MENU,
            EDIT_DECK_SEE_COLLECTION,
            EDIT_DECK_SEE_DECK,
            EDIT_DECK_RENAME_DECK,
            EDIT_DECK_COSMETIC_MENU, // the deck's hero skin, card back, coin or pet (DeckCosmetics.cs)
            EDIT_DECK_SEE_COSMETICS, // choosing one on the game's page of them
            CREATE_DECK_FROM_CLIPBOARD,
            CRAFTING_MENU,
            CRAFTING_FILTERS,
            CRAFTING_SEE_COLLECTION,
            VIEW_CARD,
            VIEW_CARD_READ_CARD,
            VIEW_CARD_VIEW_RELATED_CARDS,
            VIEW_CARD_CRAFTING,
            BATTLEGROUNDS_MAIN_MENU,
            BATTLEGROUNDS_BROWSING_HERO_SKINS,
            BATTLEGROUNDS_BROWSING_GUIDE_SKINS,
            BATTLEGROUNDS_BROWSING_FINISHERS,
            BATTLEGROUNDS_BROWSING_BOARDS,
            BATTLEGROUNDS_BROWSING_EMOTES,
            BATTLEGROUNDS_BROWSING_PETS,
        };

        private State m_curState;

        private Mode m_curMode;

        private UiMenu m_mainMenu;

        private UiMenu m_browseCollectionMenu;

        private UiMenu m_manageDecksMenu;

        private HorizontalMenu<DeckBoxItem> m_editDecksMenu;

        private HorizontalMenu<DeckBoxItem> m_deleteDecksMenu;

        private UiMenu m_editDeckMenu;

        // The deck's hero skin, card back, coin or pet being chosen, and what the deck had when it was last said
        private UiMenu m_deckCosmeticMenu;
        private DeckCosmetic m_deckCosmetic;
        private string m_deckCosmeticKey;
        private bool m_deckCosmeticRandom; // as the menu was made: with Random, or with Favorites Only
        private int m_deckCosmeticMenuIndex;

        // Collection book stuff
        private TAG_CLASS? m_curClassContext;
        private UiList<CollectibleItem> m_curPageCollectibles;
        private UiList<CardBackItem> m_curPageCardBacks; // Card backs code is different than everything else
        private UiList<CollectionHeroItem> m_heroPickerClassButtons; // Hero skins are grouped by classes now
        private bool m_justPressedLeft;
        private int m_curPageNum;
        private bool m_shouldAnnounceBattlegroundsHeroSkinFilterMode;

        // Crafting
        private UiMenu m_craftingMenu;
        private UiMenu m_craftingFiltersMenu;
        private UiMenu m_viewCardMenu;
        private UiMenu m_viewCardCraftingMenu;
        private CraftingUI m_craftingUI;
        private EntityDef m_cardBeingRead;
        private TAG_PREMIUM m_cardBeingReadPremium;
        private UiItem m_openCard;
        private UiList<UiTextLines> m_relatedCards;
        private State m_stateBeforeViewCard; // Used to go back to the right menu after closing a card view

        // Crafting filters
        private CheckBoxControl m_normalOwnedCheckbox;
        private CheckBoxControl m_normalMissingCheckbox;
        private CheckBoxControl m_premiumOwnedCheckbox;
        private CheckBoxControl m_premiumMissingCheckbox;
        private CheckBoxControl m_includeUncraftableCheckbox;

        private bool m_waitingForServerResponse; // Used to read things more intuitively when regaining focus in certain cases
        private float m_waitingSince;
        private const float AnswerTime = 10f; // seconds after which Backspace leaves a wait for the server

        private bool m_isExecutingDeeplink; // Used to prevent spam while opening from a deeplink.

        private bool m_justCanceledDisenchantPopup;

        private bool m_isTransitioning;

        internal bool m_willEditDeck;

        private static CollectionScreen s_instance = new CollectionScreen();

        internal static CollectionScreen Get()
        {
            return s_instance;
        }

        internal void OnCollectionManagerOpened()
        {
            SetMode();
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED && m_curMode != Mode.BACON)
            {
                return;
            }

            m_curState = State.LOADING;
            m_stateBeforeViewCard = State.LOADING;
            m_waitingForServerResponse = false;
            m_justCanceledDisenchantPopup = false;
            m_willEditDeck = false;
            m_shouldAnnounceBattlegroundsHeroSkinFilterMode = true;

            ModLog.Detail("CM OnCollectionManagerOpened");
            if (m_curMode == Mode.TRADITIONAL || m_curMode == Mode.BACON)
            {
                Ui.SetScreen(this);
            }
        }

        internal void OpenFromDeeplink()
        {
            m_isExecutingDeeplink = true;
        }

        private void SetMode()
        {
            switch (SceneMgr.Get().GetMode())
            {
                case SceneMgr.Mode.COLLECTIONMANAGER:
                    m_curMode = Mode.TRADITIONAL;
                    break;
                case SceneMgr.Mode.TAVERN_BRAWL:
                    m_curMode = Mode.EMBEDDED;
                    break;
                case SceneMgr.Mode.BACON_COLLECTION:
                case SceneMgr.Mode.BACON:
                    m_curMode = Mode.BACON;
                    break;
                case SceneMgr.Mode.LETTUCE_COLLECTION:
                    m_curMode = Mode.LETTUCE;
                    break;
                default:
                    m_curMode = Mode.INVALID;
                    break;
            }
        }

        private void HandlePageInput()
        {
            HandlePageInput(m_curPageCollectibles);
        }

        private void HandleCardBacksPageInput()
        {
            HandlePageInput(m_curPageCardBacks);
        }

        private void HandlePageInput<T>(UiList<T> items) where T : UiItem
        {
            if (items != null)
            {
                // (Left on the very first card leaves m_justPressedLeft on, with no page to turn to: every other way
                // to a page reads it from its first card)
                if (KeyBinding.READ_NEXT_PAGE.IsPressed())
                {
                    m_justPressedLeft = false;
                    GetPageManager()?.m_pageRightClickableRegion?.TriggerRelease();
                }
                else if (KeyBinding.READ_PREV_PAGE.IsPressed())
                {
                    m_justPressedLeft = false;
                    GetPageManager()?.m_pageLeftClickableRegion?.TriggerRelease();
                }
                else if (!items.HandlePopupInput())
                {
                    if (KeyBinding.READ_PREV_ITEM.IsPressed())
                    {
                        m_justPressedLeft = true;
                        GetPageManager()?.m_pageLeftClickableRegion?.TriggerRelease();
                    }
                    else if (KeyBinding.READ_NEXT_ITEM.IsPressed())
                    {
                        m_justPressedLeft = false;
                        GetPageManager()?.m_pageRightClickableRegion?.TriggerRelease();
                    }
                }
                else
                {
                    m_justPressedLeft = false;
                }
            }
        }

        private CollectibleDisplay GetCollectibleDisplay()
        {
            return CollectionManager.Get()?.GetCollectibleDisplay();
        }

        private CollectionManagerDisplay GetTraditionalCollectibleDisplay()
        {
            return GetCollectibleDisplay() as CollectionManagerDisplay;
        }

        private BaconCollectionDisplay GetBattlegroundsCollectibleDisplay()
        {
            return GetCollectibleDisplay() as BaconCollectionDisplay;
        }

        private ManaFilterTabManager GetManaFilterTabManager()
        {
            return GetTraditionalCollectibleDisplay()?.m_manaTabManager;
        }

        private BookPageManager GetPageManager()
        {
            return GetCollectibleDisplay()?.GetPageManager();
        }

        private CollectionPageManager GetTraditionalPageManager()
        {
            return GetPageManager() as CollectionPageManager;
        }

        internal BaconCollectionPageManager GetBattlegroundsPageManager()
        {
            return GetPageManager() as BaconCollectionPageManager;
        }

        internal void OnCancelDisenchantPopup()
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            m_justCanceledDisenchantPopup = true;
        }

        internal void OnPageChanged<TCollectible>(int curPageNum, ICollection<TCollectible> collectiblesToDisplay, List<CollectionCardActors> cardActors) where TCollectible : ICollectible
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED && m_curMode != Mode.BACON)
            {
                return;
            }

            ModLog.Detail("CM OnPageChanged");
            ModLog.Detail($"CM curPageNum {curPageNum}");

            var classContext = ShouldAnnounceClass() ? GetTraditionalPageManager().Field<CollectionTabInfo>("m_currentClassContext") as CollectionTabInfo? : null;

            ModLog.Detail($"CM classContext={classContext} | m_curClassContext={m_curClassContext}");

            if (m_curState == State.BATTLEGROUNDS_BROWSING_HERO_SKINS && m_shouldAnnounceBattlegroundsHeroSkinFilterMode)
            {
                ReadBattlegroundsHeroSkinFilterMode();
            }

            if (IsBrowsingCards() && (curPageNum != m_curPageNum || m_curClassContext != classContext?.tagClass))
            {
                Ui.Output(this, Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_COLLECTION_PAGE_NUM, curPageNum));
                Ui.Output(this, classContext == null ? null : ClassHeading(classContext.Value.tagClass, m_curClassContext != classContext.Value.tagClass));
            }
            else if (curPageNum != m_curPageNum && IsBrowsingOtherCollectibles())
            {
                Ui.Output(this, Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_COLLECTION_PAGE_NUM, curPageNum));
            }

            // A deck's cosmetics: the page comes while their menu is open, and is read from Choose
            bool deckCosmetics = m_curState == State.EDIT_DECK_COSMETIC_MENU || m_curState == State.EDIT_DECK_SEE_COSMETICS;
            var readOwned = IsBrowsingOtherCollectibles() || deckCosmetics || IsCrafting() || m_curMode == Mode.BACON;
            var readFavorites = m_curState == State.BROWSING_HERO_SKIN_CLASSES || m_curState == State.BROWSING_HERO_SKINS || m_curState == State.BROWSING_COINS || m_curState == State.BROWSING_PETS || deckCosmetics || m_curMode == Mode.BACON;

            var items = CollectibleItems.Make(collectiblesToDisplay, cardActors, readOwned, readFavorites);
            if (items == null)
            {
                return;
            }

            var curPageCards = new UiList<CollectibleItem>(this, items);

            if (IsWaitingForServerResponse() && (m_stateBeforeViewCard == State.CRAFTING_SEE_COLLECTION || m_stateBeforeViewCard == State.BROWSING_CARDS))
            {
                OnServerResponse();

                var prevIndex = m_curPageCollectibles?.GetItemBeingReadIndex() ?? 0;
                var readFromIndex = Math.Min(prevIndex, curPageCards.Count);

                if (m_curClassContext != classContext?.tagClass || m_curPageNum != curPageNum)
                {
                    readFromIndex = 0;
                }

                curPageCards.StartReadingFromIndex(readFromIndex);
            }
            else if (m_curPageCollectibles != null && curPageNum == m_curPageNum &&
                m_curClassContext == classContext?.tagClass && SameCards(curPageCards.Items, m_curPageCollectibles.Items))
            {
                // A second draw of the same page replaces the actors. Keep the cursor on the
                // same card, otherwise Right turns the page and Enter acts on the first card.
                if (m_curPageCollectibles.IsReading())
                {
                    curPageCards.ContinueSilentlyFrom(m_curPageCollectibles.GetItemBeingReadIndex());
                }
            }
            else
            {
                if (IsBrowsingCards() || IsBrowsingOtherCollectibles())
                {
                    if (m_justPressedLeft)
                    {
                        curPageCards.StartReadingReverse();
                    }
                    else
                    {
                        curPageCards.StartReading();
                    }
                }
            }

            m_curPageCollectibles = curPageCards;
            m_curClassContext = classContext?.tagClass;
            m_curPageNum = curPageNum;
            m_justPressedLeft = false;
        }

        private bool ShouldAnnounceClass()
        {
            return (m_curMode == Mode.TRADITIONAL || m_curMode == Mode.EMBEDDED) && (!CollectionDeckTray.Get()?.IsZilliaxSideboardOpen() ?? true);
        }

        internal void OnCardBacksPageChanged(int curPageNum, List<CollectionCardActors> cardActors)
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            ModLog.Detail("CM OnCardBacksPageChanged");
            ModLog.Detail($"CM curPageNum {curPageNum}");

            // While the deck's card back menu is open, the page is only kept: Choose reads it
            bool quiet = m_curState == State.EDIT_DECK_COSMETIC_MENU;
            if (curPageNum != m_curPageNum && !quiet)
            {
                Ui.Output(this, Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_COLLECTION_PAGE_NUM, curPageNum));
            }

            // The page's card backs, in the order the game made their places from
            // (CollectionPageManager.AssembleCardBackPage)
            var cardBacks = CardBackManager.Get().GetPageOfCardBacks(CollectionManager.Get().IsInEditMode(), curPageNum);
            var items = cardBacks.Take(cardActors?.Count ?? 0).Select((cardBack, i) => new CardBackItem(this, cardBack.m_cardBackId, cardActors[i])).ToList();
            var curPageCardBacks = new UiList<CardBackItem>(this, items);

            if (m_curPageCardBacks != null && curPageNum == m_curPageNum &&
                SameCardBacks(curPageCardBacks.Items, m_curPageCardBacks.Items))
            {
                if (m_curPageCardBacks.IsReading())
                {
                    curPageCardBacks.ContinueSilentlyFrom(m_curPageCardBacks.GetItemBeingReadIndex());
                }
            }
            else if (!quiet)
            {
                if (m_justPressedLeft)
                {
                    curPageCardBacks.StartReadingReverse();
                }
                else
                {
                    curPageCardBacks.StartReading();
                }
            }

            m_curPageCardBacks = curPageCardBacks;
            m_curClassContext = TAG_CLASS.NEUTRAL;
            m_curPageNum = curPageNum;
            m_justPressedLeft = false;
        }

        internal void OnShowNoMatchesFound(string key)
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED && m_curMode != Mode.BACON)
            {
                return;
            }

            var text = GameStrings.Get(key);
            m_curPageCollectibles = new UiList<CollectibleItem>(this, new List<CollectibleItem>(), text);
            m_curPageCollectibles.StartReading();
        }

        private bool SameCards(List<CollectibleItem> l1, List<CollectibleItem> l2)
        {
            if (l1.Count != l2.Count)
            {
                return false;
            }

            for (int i = 0; i < l1.Count; i++)
            {
                if (l1[i] is CollectionCardItem card && l2[i] is CollectionCardItem other)
                {
                    if (!card.SameCard(other)) return false;
                }
                else if (l1[i].GetType() != l2[i].GetType() || !string.Equals(l1[i].GetName(), l2[i].GetName(), StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        private bool SameCardBacks(List<CardBackItem> l1, List<CardBackItem> l2)
        {
            if (l1.Count != l2.Count)
            {
                return false;
            }

            for (int i = 0; i < l1.Count; i++)
            {
                if (l1[i].GetCardBackId() != l2[i].GetCardBackId())
                {
                    return false;
                }
            }

            return true;
        }

        internal void OnCollectionManagerClosed()
        {
            m_places = null;
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            m_isExecutingDeeplink = false;
            m_suggestions = null;

            ModLog.Detail("CM OnCollectionManagerClosed");
            Ui.TransitioningScreens();
        }

        internal void OnCollectibleDisplayReady()
        {
            ModLog.Detail("CM OnCollectibleDisplayReady");
            ModLog.Detail($"{SceneMgr.Get().GetMode()}");

            if (m_isExecutingDeeplink)
            {
                return;
            }

            if (m_curMode == Mode.TRADITIONAL)
            {
                SetupMainMenu();
            }
            else if (m_curMode == Mode.BACON)
            {
                SetupBattlegroundsMainMenu();
            }
        }

        internal void OnChangeViewMode(CollectionUtils.ViewMode prevMode, CollectionUtils.ViewMode curMode)
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            if (prevMode == CollectionUtils.ViewMode.MASS_DISENCHANT && curMode == CollectionUtils.ViewMode.CARDS)
            {
                MassDisenchantPopup.Get().HideThis();
            }
        }

        #region Battlegrounds
        private UiMenu m_BattlegroundsMainMenu;

        private static string CountNew(string title, int count) => count > 0
            ? Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_NEW_COUNT", "{0}, {1} new", title, count) : title;

        private string ClassHeading(TAG_CLASS tag, bool entered)
        {
            string name = GameStrings.GetClassName(tag);
            if (!entered || tag == TAG_CLASS.INVALID) return name;
            var pages = GetTraditionalPageManager();
            if (!(pages?.Field<CollectibleCardFilter>("m_cardsCollection") is CollectibleCardClassFilter)) return name;
            return CountNew(name, pages.GetNumNewCardsForClass(tag));
        }

        private void SetupBattlegroundsMainMenu()
        {
            // The individual cosmetic lists can be absent while the collection loads.
            // Read the same sets as CountNewBattlegrounds* without requiring every cache entry.
            static int Heroes() => NetCache.Get()?.GetNetObject<NetCache.NetCacheBattlegroundsHeroSkins>()?.UnseenSkinIds?.Count ?? 0;
            static int Guides() => NetCache.Get()?.GetNetObject<NetCache.NetCacheBattlegroundsGuideSkins>()?.Unseen?.Count ?? 0;
            static int Strikes() => NetCache.Get()?.GetNetObject<NetCache.NetCacheBattlegroundsFinishers>()?.UnseenSkinIds?.Count ?? 0;
            static int Boards() => NetCache.Get()?.GetNetObject<NetCache.NetCacheBattlegroundsBoardSkins>()?.UnseenSkinIds?.Count ?? 0;
            static int Emotes() => NetCache.Get()?.GetNetObject<NetCache.NetCacheBattlegroundsEmotes>()?.UnseenEmoteIds?.Count ?? 0;

            m_BattlegroundsMainMenu = new UiMenu(this, Words.Get(WordKey.GLOBAL_MY_COLLECTION), () => Navigation.GoBack());
            m_BattlegroundsMainMenu.AddOption(() => CountNew(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_BROWSE_HERO_SKINS), Heroes()), BattlegroundsBrowseHeroSkins);
            m_BattlegroundsMainMenu.AddOption(() => CountNew(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_BROWSE_GUIDE_SKINS), Guides()), BattlegroundsBrowseGuideSkins);
            m_BattlegroundsMainMenu.AddOption(() => CountNew(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_BROWSE_FINISHERS), Strikes()), BattlegroundsBrowseFinishers);
            // The tabs the game shows (ShouldShowTab: what's turned on for everyone)
            var pages = GetBattlegroundsPageManager();
            AddBattlegroundsTab(pages?.m_boardSkinsTab, Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_BATTLEGROUNDS_BROWSE_BOARDS", "Browse boards"), State.BATTLEGROUNDS_BROWSING_BOARDS, Boards);
            AddBattlegroundsTab(pages?.m_emotesTab, Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_BATTLEGROUNDS_BROWSE_EMOTES", "Browse emotes"), State.BATTLEGROUNDS_BROWSING_EMOTES, Emotes);
            AddBattlegroundsTab(pages?.m_petsTab, Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_BATTLEGROUNDS_BROWSE_PETS", "Browse pets"), State.BATTLEGROUNDS_BROWSING_PETS);

            ReadBattlegroundsMainMenu();
        }

        private void AddBattlegroundsTab(CollectionClassTab tab, string label, State state, Func<int> count = null)
        {
            if (tab != null && tab.IsVisible())
            {
                m_BattlegroundsMainMenu.AddOption(() => CountNew(label, count?.Invoke() ?? 0), () => BattlegroundsBrowse(state, tab));
            }
        }

        private void ReadBattlegroundsMainMenu(bool readMenuName = true)
        {
            m_BattlegroundsMainMenu.StartReading(readMenuName);
            m_curState = State.BATTLEGROUNDS_MAIN_MENU;
        }

        private void RereadBattlegroundsMainMenu()
        {
            ReadBattlegroundsMainMenu(false);
        }

        private void BattlegroundsBrowseHeroSkins()
        {
            var heroSkinsTab = GetBattlegroundsPageManager()?.m_heroSkinsTab;
            if (!TabAvailable(heroSkinsTab)) return;
            m_curState = State.BATTLEGROUNDS_BROWSING_HERO_SKINS;
            if (heroSkinsTab.IsSelected())
            {
                ReadBattlegroundsHeroSkinFilterMode();
                StartReadingCurrentPage(m_curPageCollectibles);
            }
            else
            {
                ChangeToTab(heroSkinsTab);
            }
        }

        private void BattlegroundsBrowseGuideSkins() => BattlegroundsBrowse(State.BATTLEGROUNDS_BROWSING_GUIDE_SKINS, GetBattlegroundsPageManager()?.m_guideSkinsTab);

        private void BattlegroundsBrowseFinishers() => BattlegroundsBrowse(State.BATTLEGROUNDS_BROWSING_FINISHERS, GetBattlegroundsPageManager()?.m_finishersTab);

        // The page that's open if it's this tab's, or the tab's first page
        private void BattlegroundsBrowse(State state, BookTab tab)
        {
            if (!TabAvailable(tab)) return;
            m_curState = state;
            if (tab.IsSelected())
            {
                StartReadingCurrentPage(m_curPageCollectibles);
            }
            else
            {
                ChangeToTab(tab);
            }
        }

        private void ReadBattlegroundsHeroSkinFilterMode()
        {
            m_shouldAnnounceBattlegroundsHeroSkinFilterMode = false;
            var currentFilterMode = GetBattlegroundsCollectibleDisplay().GetHeroSkinFilterMode();
            switch (currentFilterMode)
            {
                case CollectionUtils.BattlegroundsHeroSkinFilterMode.DEFAULT:
                    Ui.Output(this, Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_HERO_SKIN_FILTER_MODE_OWNED));
                    break;
                case CollectionUtils.BattlegroundsHeroSkinFilterMode.ALL:
                    Ui.Output(this, Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_HERO_SKIN_FILTER_MODE_ALL));
                    break;
            }
        }

        #endregion

        #region Input

        private DeckSuggestions m_suggestions;

        public void HandleInput()
        {
            if (IsInEditDeckMode() && DeckHelper.IsActive())
            {
                var helper = DeckHelper.Get();
                if (m_suggestions == null || !m_suggestions.Current(helper))
                {
                    GameHover.Leave();
                    m_suggestions = new DeckSuggestions(this, helper);
                    m_suggestions.Read();
                }
                else m_suggestions.HandleInput();
                return;
            }
            if (m_suggestions != null)
            {
                m_suggestions = null;
                if (IsInEditDeckMode() && CollectionManager.Get()?.GetEditedDeck() != null)
                {
                    SetupEditDeckMenu();
                    return;
                }
            }
            switch (m_curState)
            {
                case State.BROWSING_CARDS:
                case State.BROWSING_COINS:
                case State.BROWSING_PETS:
                case State.BATTLEGROUNDS_BROWSING_FINISHERS:
                case State.BATTLEGROUNDS_BROWSING_GUIDE_SKINS:
                case State.BATTLEGROUNDS_BROWSING_HERO_SKINS:
                case State.BATTLEGROUNDS_BROWSING_BOARDS:
                case State.BATTLEGROUNDS_BROWSING_EMOTES:
                case State.BATTLEGROUNDS_BROWSING_PETS:
                    HandleBrowsingCollectionInput();
                    break;
                case State.BROWSING_HERO_SKINS:
                    HandleBrowsingCollectionInput(true);
                    break;
                case State.BROWSING_CARD_BACKS:
                    HandleBrowsingCardBacksInput();
                    break;
                case State.BROWSING_HERO_SKIN_CLASSES:
                    HandleBrowsingHeroSkinClassesInput();
                    break;
                case State.MANAGE_DECKS_MENU:
                    m_manageDecksMenu?.HandlePopupInput();
                    break;
                case State.BROWSING_DECKS_FOR_EDITING:
                    m_editDecksMenu?.HandlePopupInput();
                    break;
                case State.BROWSING_DECKS_FOR_DELETING:
                    m_deleteDecksMenu?.HandlePopupInput();
                    break;
                case State.MAIN_MENU:
                    m_mainMenu?.HandlePopupInput();
                    break;
                case State.BATTLEGROUNDS_MAIN_MENU:
                    m_BattlegroundsMainMenu?.HandlePopupInput();
                    break;
                case State.BROWSE_COLLECTION_MENU:
                    m_browseCollectionMenu?.HandlePopupInput();
                    break;
                case State.EDIT_DECK_MENU:
                    m_editDeckMenu?.HandlePopupInput();
                    break;
                case State.EDIT_DECK_COSMETIC_MENU:
                    m_deckCosmeticMenu?.HandlePopupInput();
                    WatchDeckCosmetic();
                    break;
                case State.EDIT_DECK_SEE_COSMETICS:
                    HandleEditDeckSeeCosmetics();
                    break;
                case State.EDIT_DECK_SEE_COLLECTION:
                    HandleEditDeckSeeCollection();
                    break;
                case State.EDIT_DECK_SEE_DECK:
                    HandleEditDeckSeeDeck();
                    break;
                case State.CRAFTING_MENU:
                    m_craftingMenu?.HandlePopupInput();
                    break;
                case State.CRAFTING_FILTERS:
                    m_craftingFiltersMenu?.HandlePopupInput();
                    break;
                case State.CRAFTING_SEE_COLLECTION:
                    HandleCraftingSeeCollection();
                    break;
                case State.VIEW_CARD:
                    m_viewCardMenu?.HandlePopupInput();
                    break;
                case State.VIEW_CARD_READ_CARD:
                    HandleViewCardReadCard();
                    break;
                case State.VIEW_CARD_VIEW_RELATED_CARDS:
                    HandleViewCardViewRelatedCards();
                    break;
                case State.VIEW_CARD_CRAFTING:
                    m_viewCardCraftingMenu?.HandlePopupInput();
                    break;
                case State.LOADING:
                    HandleCraftingAnswerInput();
                    break;
                default:
                    break;
            }
        }

        private void HandleCommonBrowseCollectionInput()
        {
            Hover(m_curPageCollectibles);

            if (KeyBinding.GLOBAL_FIND.IsPressed())
            {
                var collectionSearch = GetCollectibleDisplay()?.m_search;
                if (!CanClearSearch(collectionSearch) || collectionSearch.m_background == null)
                {
                    Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                    return;
                }
                m_justPressedLeft = false; // what's found is read from the first card
                Ui.Output(this, Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_SEARCH_PROMPT));
                collectionSearch.m_background.TriggerRelease();
                collectionSearch.ClearFilter(false);
                return;
            }

            if (IsBrowsingCards())
            {
                HandleCommonBrowsingCardsInput();
            }
            else
            {
                HandlePageInput();
            }
        }

        private void HandleCommonBrowsingCardsInput()
        {
            HandleManaFiltersInput();
            if (!HandleClassTabsInput())
            {
                HandlePageInput(); // Protect against tabs
            }

            if (KeyBinding.READ_TOOLTIP.IsPressed())
            {
                Tooltips.Read(this);
            }
        }

        private bool IsBrowsingCards()
        {
            return m_curState == State.BROWSING_CARDS || m_curState == State.CRAFTING_SEE_COLLECTION || m_curState == State.EDIT_DECK_SEE_COLLECTION;
        }

        private bool IsBrowsingOtherCollectibles()
        {
            switch (m_curState)
            {
                case State.BROWSING_HERO_SKIN_CLASSES:
                case State.BROWSING_HERO_SKINS:
                case State.BROWSING_CARD_BACKS:
                case State.BROWSING_COINS:
                case State.BROWSING_PETS:
                case State.BATTLEGROUNDS_BROWSING_FINISHERS:
                case State.BATTLEGROUNDS_BROWSING_GUIDE_SKINS:
                case State.BATTLEGROUNDS_BROWSING_HERO_SKINS:
                case State.BATTLEGROUNDS_BROWSING_BOARDS:
                case State.BATTLEGROUNDS_BROWSING_EMOTES:
                case State.BATTLEGROUNDS_BROWSING_PETS:
                case State.EDIT_DECK_SEE_COSMETICS:
                    return true;
                default:
                    return false;
            }
        }

        private bool IsCrafting()
        {
            return CraftingTray.Get()?.IsShown() ?? false;
        }

        private EmotePlaces m_places;

        private void HandleBrowsingCollectionInput(bool heroSkins = false)
        {
            if (m_curState == State.BATTLEGROUNDS_BROWSING_EMOTES)
            {
                if (m_places != null)
                {
                    m_places.HandleInput();
                    return;
                }
                if (KeyBinding.SEE_PLAYER_DECK.IsPressed())
                {
                    GameHover.Leave();
                    m_places = new EmotePlaces(this, () =>
                    {
                        m_places = null;
                        RereadIfPossible(m_curPageCollectibles);
                    });
                    m_places.Read(0);
                    return;
                }
            }

            if (m_curState == State.BATTLEGROUNDS_BROWSING_HERO_SKINS && (KeyBinding.READ_NEXT_VALID_ITEM.IsPressed() || KeyBinding.READ_PREV_VALID_ITEM.IsPressed()))
            {
                m_shouldAnnounceBattlegroundsHeroSkinFilterMode = true;
                GetBattlegroundsCollectibleDisplay().ToggleHeroSkinFilterMode();
                return;
            }

            HandleCommonBrowseCollectionInput();

            if (KeyBinding.BACK.IsPressed())
            {
                if (heroSkins && GetTraditionalPageManager()?.IsSearching() == false && m_heroPickerClassButtons != null)
                {
                    OnBrowseHeroSkins();
                }
                else
                {
                    if (m_curMode == Mode.TRADITIONAL)
                    {
                        RereadMainMenu();
                    }
                    else if (m_curMode == Mode.BACON)
                    {
                        RereadBattlegroundsMainMenu();
                    }
                    RemoveFiltersIfNecessary();
                }
            }
            else if (KeyBinding.CONFIRM.IsPressed())
            {
                m_curPageCollectibles?.GetItemBeingRead()?.Activate();
            }
        }

        private void HandleBrowsingCardBacksInput()
        {
            Hover(m_curPageCardBacks);
            HandleCardBacksPageInput();

            if (KeyBinding.BACK.IsPressed())
            {
                RereadMainMenu();
                RemoveFiltersIfNecessary();
            }
            else if (KeyBinding.CONFIRM.IsPressed())
            {
                m_curPageCardBacks?.GetItemBeingRead()?.Activate();
            }
        }

        private void HandleBrowsingHeroSkinClassesInput()
        {
            if (KeyBinding.BACK.IsPressed())
            {
                RereadMainMenu();
                GetCollectibleDisplay()?.SetViewMode(CollectionUtils.ViewMode.CARDS);
                RemoveFiltersIfNecessary();
            }
            else if (KeyBinding.CONFIRM.IsPressed())
            {
                ChooseHeroSkinClass(m_heroPickerClassButtons.GetItemBeingRead());
            }
            else
            {
                m_heroPickerClassButtons.HandlePopupInput();
            }
        }

        private void ChooseHeroSkinClass(CollectionHeroItem button)
        {
            if (button == null)
            {
                return;
            }

            button.GetHeroPickerButton().TriggerRelease();

            m_curState = State.BROWSING_HERO_SKINS;
        }

        // ClearFilter updates both controls immediately, even when called while changing tabs.
        private static bool CanClearSearch(CollectionSearch search)
        {
            return search != null && search.m_searchText != null && search.m_clearButton != null;
        }

        private void RemoveFiltersIfNecessary()
        {
            m_shouldAnnounceBattlegroundsHeroSkinFilterMode = true;

            var collectionSearch = GetCollectibleDisplay()?.m_search;
            if (CanClearSearch(collectionSearch)) collectionSearch.ClearFilter(true);

            var filterTabManager = GetManaFilterTabManager();

            if (filterTabManager?.IsFilterActive ?? false)
            {
                filterTabManager.ClearFilter(true);
            }

            if (CollectionDeckTray.Get()?.IsZilliaxSideboardOpen() ?? false)
            {
                GetTraditionalPageManager()?.m_ZilliaxModulesTab?.TriggerRelease();
            }
        }

        private void HandleEditDeckSeeCollection()
        {
            HandleCommonBrowseCollectionInput();

            if (KeyBinding.EDIT_DECK_ENTER_CRAFTING_MODE.IsPressed())
            {
                (m_curPageCollectibles?.GetItemBeingRead() as CollectionCardItem)?.Inspect();
            }
            else if (KeyBinding.BACK.IsPressed())
            {
                SetupEditDeckMenu();
                RemoveFiltersIfNecessary();
            }
            else if (KeyBinding.CONFIRM.IsPressed())
            {
                m_curPageCollectibles?.GetItemBeingRead()?.Activate();
            }
            else
            {
                HandleEditDeckShortcuts();
            }
        }

        private void HandleCraftingSeeCollection()
        {
            HandleCommonBrowseCollectionInput();

            if (KeyBinding.BACK.IsPressed())
            {
                ReadCraftingMenu();
                RemoveFiltersIfNecessary();
            }
            else if (KeyBinding.CONFIRM.IsPressed())
            {
                m_curPageCollectibles?.GetItemBeingRead()?.Activate();
            }
        }

        private void HandleEditDeckShortcuts()
        {
            if (KeyBinding.SEE_PLAYER_DECK.IsPressed())
            {
                EditDeckSeeDeck();
            }
            else if (KeyBinding.SEE_PLAYER_HAND.IsPressed())
            {
                EditDeckAddCards();
            }
        }

        private void HandleEditDeckSeeDeck()
        {
            HoverDeckCard();

            m_editingDeckCards?.HandlePopupInput();

            if (KeyBinding.BACK.IsPressed())
            {
                SetupEditDeckMenu();
            }
            else if (KeyBinding.CONFIRM.IsPressed())
            {
                GameUi.Press(m_editingDeckCards?.GetItemBeingRead()?.GetCardTile());
            }
            else if (KeyBinding.SPACE.IsPressed())
            {
                OpenSideboard();
            }
            else if (KeyBinding.EDIT_DECK_ENTER_CRAFTING_MODE.IsPressed())
            {
                m_editingDeckCards?.GetItemBeingRead()?.GetCardTile().TriggerRightClick();
            }
            else
            {
                HandleEditDeckShortcuts();
            }
        }

        internal bool IsInEditDeckMode()
        {
            return m_curState == State.EDIT_DECK_MENU || m_curState == State.EDIT_DECK_RENAME_DECK || m_curState == State.EDIT_DECK_SEE_COLLECTION || m_curState == State.EDIT_DECK_SEE_DECK
                || m_curState == State.EDIT_DECK_COSMETIC_MENU || m_curState == State.EDIT_DECK_SEE_COSMETICS;
        }

        private static void Hover<T>(UiList<T> items) where T : CollectibleItem
        {
            if (items != null && items.Count > 0)
            {
                items.GetItemBeingRead()?.Hover();
            }
        }

        private DeckCardItem m_prevCardBeingRead;

        private void HoverDeckCard()
        {
            var card = m_editingDeckCards?.GetItemBeingRead();
            if (card == null)
            {
                return;
            }
            if (card != m_prevCardBeingRead)
            {
                GameUi.CenterInView(CollectionDeckTray.Get().m_scrollbar, card.GetCardTile().gameObject);
            }
            GameHover.Over(card.GetCardTile(), shows: card);
            m_prevCardBeingRead = card;
        }

        private static bool s_justOutOfSetFilterTray;

        internal void OnSelectFilterItem()
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            s_justOutOfSetFilterTray = true;

            if (m_curState == State.MAIN_MENU)
            {
                // Reset main menu to ease journey
                m_mainMenu.SetIndex(0);
            }
            else if (m_curState == State.CRAFTING_MENU)
            {
                // Focus crafting menu on "browse cards" to ease journey
                if (CanMassDisenchant)
                {
                    m_craftingMenu.SetIndex(1);
                }
                else
                {
                    m_craftingMenu.SetIndex(0);
                }
            }
        }

        // There's something to disenchant: the game's button for it is on then (CraftingTray.Show)
        private static bool CanMassDisenchant
        {
            get
            {
                var tray = CraftingTray.Get();
                return tray != null && tray.Field<int>("m_dustAmount") > 0;
            }
        }

        private void HandleManaFiltersInput()
        {
            int? numKeyPressed = KeyContext.NumberDown();

            if (numKeyPressed.HasValue)
            {
                int pressedTab = numKeyPressed.Value;

                if (pressedTab == 10)
                {
                    pressedTab = 0;
                }
                else if (pressedTab > CollectionGameExtensions.NUM_MANA_FILTERS)
                {
                    return;
                }

                var tabs = GetManaFilterTabManager().Field<List<ManaFilterTab>>("m_tabs");

                if (pressedTab >= tabs.Count)
                {
                    return;
                }

                m_justPressedLeft = false;
                ClickManaFilter(tabs[pressedTab]);
            }
        }

        private void ClickManaFilter(ManaFilterTab manaFilterTab)
        {
            if (!GetManaFilterTabManager()?.IsManaValueActive(manaFilterTab.GetManaID()) ?? false)
            {
                Ui.Output(this, Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_MANA_FILTER_ON, manaFilterTab.ManaCostText()));
            }
            else
            {
                Ui.Output(this, Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_MANA_FILTER_OFF));
            }

            manaFilterTab.TriggerRelease();
        }

        private bool HandleClassTabsInput()
        {
            if (KeyBinding.READ_NEXT_VALID_ITEM.IsPressed())
            {
                FlipToNextClass(1);
                return true;
            }
            else if (KeyBinding.READ_PREV_VALID_ITEM.IsPressed())
            {
                FlipToNextClass(-1);
                return true;
            }

            return false;
        }

        private void FlipToFirstClassTab()
        {
            var classTabs = GetTraditionalPageManager().Field<List<CollectionClassTab>>("m_classTabs")?.FindAll(t => t != null && t.IsVisible()); // Show only visible tabs due to filters

            if (classTabs != null && classTabs.Count > 0)
            {
                classTabs[0].TriggerRelease();
            }
        }

        private void FlipToNextClass(int inc)
        {
            m_justPressedLeft = false;

            var classTabs = GetTraditionalPageManager().Field<List<CollectionClassTab>>("m_classTabs")?.FindAll(t => t != null && t.IsVisible()); // Show only visible tabs due to filters
            if (classTabs == null || classTabs.Count == 0)
            {
                return; // the search or the filters left none
            }

            var curClassTab = 0;
            for (int i = 0; i < classTabs.Count; i++)
            {
                if (classTabs[i].IsSelected())
                {
                    curClassTab = i;
                    break;
                }
            }

            int targetClassTab = curClassTab + inc;

            if (targetClassTab < 0)
            {
                targetClassTab = classTabs.Count - 1;
            }
            else if (targetClassTab >= classTabs.Count)
            {
                targetClassTab = 0;
            }

            classTabs[targetClassTab].TriggerRelease();
        }

        private void SetupMainMenu()
        {
            m_mainMenu = new UiMenu(this, Words.Get(WordKey.GLOBAL_MY_COLLECTION), () => Navigation.GoBack());
            m_mainMenu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_BROWSE_COLLECTION), OnBrowseCollection);
            m_mainMenu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_MY_DECKS), SetupDeckManagementMenu);

            if (CollectionManagerDisplay.ShouldSeeCraftingButton())
            {
                m_mainMenu.AddOption(GameStrings.Get("GLUE_COLLECTION_CRAFTING_MODE_SHORT"), ClickCraftingButton);
            }

            AddChangeSetButton(m_mainMenu);

            ReadMainMenu();
        }

        private void OnBrowseCollection()
        {
            m_browseCollectionMenu = new UiMenu(this, "", RereadMainMenu);

            m_browseCollectionMenu.AddOption(CommonWords.GLOBAL_CARD_PLURAL, OnBrowseCards);

            var pages = GetTraditionalPageManager();
            if (pages?.m_heroSkinsTab?.IsVisible() == true)
            {
                m_browseCollectionMenu.AddOption(GameStrings.Get("GLUE_COLLECTION_MANAGER_HERO_SKINS_TITLE"), OnBrowseHeroSkins);
            }

            if (pages?.m_cardBacksTab?.IsVisible() == true)
            {
                m_browseCollectionMenu.AddOption(GameStrings.Get("GLUE_COLLECTION_MANAGER_CARD_BACKS_TITLE"), OnBrowseCardBacks);
            }

            if (pages?.m_coinsTab?.IsVisible() == true)
            {
                m_browseCollectionMenu.AddOption(GameStrings.Get("GLUE_COLLECTION_MANAGER_COINS_TITLE"), OnBrowseCoins);
            }

            if (pages?.m_petsTab?.IsVisible() == true)
            {
                m_browseCollectionMenu.AddOption(GameStrings.Get("GLUE_COLLECTION_MANAGER_PET_TITLE"), OnBrowsePets);
            }

            m_browseCollectionMenu.StartReading();
            m_curState = State.BROWSE_COLLECTION_MENU;
        }

        private void OnBrowseHeroSkins()
        {
            var pages = GetTraditionalPageManager();
            var heroSkinsTab = pages?.m_heroSkinsTab;
            if (!TabAvailable(heroSkinsTab)) return;
            // A search opens its matches directly, with no class picker callback.
            if (pages.IsSearching())
            {
                m_curState = State.BROWSING_HERO_SKINS;
                if (heroSkinsTab.IsSelected()) StartReadingCurrentPage(m_curPageCollectibles);
                else ChangeToTab(heroSkinsTab);
            }
            else if (heroSkinsTab.IsSelected())
            {
                if (m_heroPickerClassButtons == null)
                {
                    Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                    return;
                }
                m_heroPickerClassButtons.StartReading();
                m_curState = State.BROWSING_HERO_SKIN_CLASSES;
            }
            else
            {
                m_curState = State.LOADING;
                ChangeToTab(heroSkinsTab);
            }
        }

        private void OnBrowseCardBacks()
        {
            var cardBacksTab = GetTraditionalPageManager()?.m_cardBacksTab;
            if (!TabAvailable(cardBacksTab)) return;
            m_curState = State.BROWSING_CARD_BACKS;
            if (cardBacksTab.IsSelected())
            {
                StartReadingCurrentPage(m_curPageCardBacks);
            }
            else
            {
                ChangeToTab(cardBacksTab);
            }
        }

        private void ResetBook()
        {
            m_curPageCollectibles = null;
            m_curPageCardBacks = null;
            m_curPageNum = 0;
            m_justPressedLeft = false;
            m_curClassContext = TAG_CLASS.NEUTRAL;
        }

        private void StartReadingCurrentPage<T>(UiList<T> items) where T : UiItem
        {
            if (items == null) return; // OnPageChanged reads the page when it arrives
            Ui.Output(this, Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_COLLECTION_PAGE_NUM, m_curPageNum));
            items.StartReading();
        }

        private void OnBrowseCoins()
        {
            var coinsTab = GetTraditionalPageManager()?.m_coinsTab;
            if (!TabAvailable(coinsTab)) return;
            m_curState = State.BROWSING_COINS;
            if (coinsTab.IsSelected())
            {
                StartReadingCurrentPage(m_curPageCollectibles);
            }
            else
            {
                ChangeToTab(coinsTab);
            }
        }

        private void OnBrowsePets()
        {
            var petsTab = GetTraditionalPageManager()?.m_petsTab;
            if (!TabAvailable(petsTab)) return;
            m_curState = State.BROWSING_PETS;
            if (petsTab.IsSelected())
            {
                StartReadingCurrentPage(m_curPageCollectibles);
            }
            else
            {
                ChangeToTab(petsTab);
            }
        }

        // A page can still be loading or the display can have changed under an open menu.
        private bool TabAvailable(BookTab tab)
        {
            if (tab == null || !tab.IsVisible())
            {
                Ui.Output(this, Words.Get(WordKey.GLOBAL_CANNOT_DO_THAT));
                return false;
            }
            // While its pages turn, the game ignores a tab (CollectionPageManager.OnHeroSkinsTabPressed and the others):
            // the page this would wait for never comes
            if (!tab.IsSelected() && Reflect.Call(GetPageManager(), "CanUserTurnPages") is false)
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return false;
            }
            return true;
        }

        private void ChangeToTab(PegUIElement tab)
        {
            ResetBook();
            tab.TriggerRelease();
        }

        private void ReadMainMenu(bool readMenuName = true)
        {
            m_mainMenu.StartReading(readMenuName);
            m_curState = State.MAIN_MENU;
        }

        private void RereadMainMenu()
        {
            ReadMainMenu(false);
        }

        private void OnBrowseCards()
        {
            FlipToFirstClassTab();
            OutputFilter();
            ReadCardsPage(State.BROWSING_CARDS);
        }

        // The page of cards the game has open. While that's still on its way (after the card backs, for one),
        // OnPageChanged reads it when it's there.
        private void ReadCardsPage(State state)
        {
            m_curState = state;
            if (m_curPageCollectibles == null)
            {
                return;
            }
            if (ShouldAnnounceClass())
            {
                Ui.Output(this, Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_COLLECTION_PAGE_NUM, m_curPageNum));
                Ui.Output(this, ClassHeading(m_curClassContext ?? TAG_CLASS.NEUTRAL, true));
            }
            m_curPageCollectibles.StartReading();
        }

        private void SetupDeckManagementMenu() => ReadDeckManagementMenu(returnToDelete: false);

        internal void ReturnFromClassPicker()
        {
            if (m_curMode != Mode.TRADITIONAL) return;
            m_curState = State.LOADING;
            Ui.SetScreen(this);
            ReadDeckManagementMenu(false, returnToNew: true);
        }

        private void ReadDeckManagementMenu(bool returnToDelete, bool returnToNew = false)
        {
            m_manageDecksMenu = new UiMenu(this, Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_MY_DECKS), RereadMainMenu);

            if (HasDecks())
            {
                m_manageDecksMenu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK), SetupEditDecksMenu);
            }

            if (CanCreateDecks())
            {
                if (returnToNew) m_manageDecksMenu.SetIndex(m_manageDecksMenu.GetNumItems());
                m_manageDecksMenu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_NEW_DECK), OnNewDeck);
            }

            if (CanDeleteDecks())
            {
                // Only Backspace from the list returns to Delete. A completed deletion starts at the top.
                if (returnToDelete) m_manageDecksMenu.SetIndex(m_manageDecksMenu.GetNumItems());
                m_manageDecksMenu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_DELETE_DECK), SetupDeleteDecksMenu);
            }

            m_manageDecksMenu.StartReading();
            m_curState = State.MANAGE_DECKS_MENU;
        }

        private void SetupDeleteDecksMenu()
        {
            m_deleteDecksMenu = new HorizontalMenu<DeckBoxItem>(this, Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_DELETE_DECK),
                () => ReadDeckManagementMenu(returnToDelete: true));
            m_deleteDecksMenu.NameOf = item => item.Name;
            var scrollbar = CollectionDeckTray.Get().m_scrollbar;

            foreach (var traySection in GetVisibleTraySections())
            {
                var deckBox = traySection.m_deckBox;

                m_deleteDecksMenu.AddOption(new DeckBoxItem(this, deckBox, true), () => DeleteDeck(deckBox), () => GameUi.CenterInView(scrollbar, deckBox.gameObject));
            }

            m_deleteDecksMenu.StartReading();
            m_curState = State.BROWSING_DECKS_FOR_DELETING;
        }

        private void DeleteDeck(CollectionDeckBoxVisual deck)
        {
            CollectionManager.Get().RegisterDeckDeletedListener(OnDeckDeleted);
            deck.m_deleteButton.TriggerRelease();
        }

        private void OnDeckDeleted(CollectionDeck removedDeck)
        {
            SetupDeckManagementMenu();

            CollectionManager.Get().RemoveDeckDeletedListener(OnDeckDeleted);
        }

        private void SetupEditDecksMenu()
        {
            m_editDecksMenu = new HorizontalMenu<DeckBoxItem>(this, Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK), SetupDeckManagementMenu);
            m_editDecksMenu.NameOf = item => item.Name;
            var scrollbar = CollectionDeckTray.Get().m_scrollbar;

            foreach (var traySection in GetVisibleTraySections())
            {
                var deckBox = traySection.m_deckBox;
                m_editDecksMenu.AddOption(new DeckBoxItem(this, deckBox, true), () => EditDeck(deckBox), () => GameUi.CenterInView(scrollbar, deckBox.gameObject));
            }

            m_editDecksMenu.StartReading();
            m_curState = State.BROWSING_DECKS_FOR_EDITING;
        }

        // The deck's name when the box for a new one opened
        private string m_deckNameBefore;
        private CollectionDeck m_renamingDeck;

        // typed: what was in the box, or nothing after Escape
        internal void OnFinishRenamingDeck(string typed, bool forceReread = false)
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            if (m_curState == State.EDIT_DECK_RENAME_DECK || forceReread)
            {
                var current = CollectionManager.Get()?.GetEditedDeck();
                var original = m_renamingDeck;
                m_renamingDeck = null;
                if (current == null || (original != null && current.ID != original.ID))
                {
                    return;
                }
                // Prevent against rename notifications when the deck closes
                if (original != null && m_curState == State.EDIT_DECK_RENAME_DECK && string.IsNullOrEmpty(typed))
                {
                    RestoreDeckName();
                }
                SetupEditDeckMenu();
            }
        }

        // The game keeps every letter as it's typed, and goes back to what was in the box when it opened: nothing, since
        // the mod opens it empty. So Escape after some letters left the deck with those.
        private void RestoreDeckName()
        {
            var deck = CollectionManager.Get().GetEditedDeck();
            if (deck != null && !string.IsNullOrEmpty(m_deckNameBefore))
            {
                deck.Name = m_deckNameBefore;
                var box = EditedDeckBox;
                if (box != null && box.GetDeckID() == deck.ID) box.SetDeckName(m_deckNameBefore);
            }
        }

        private static CollectionDeckBoxVisual EditedDeckBox => CollectionDeckTray.Get()?.GetDecksContent()?.GetEditingTraySection()?.m_deckBox;

        private List<TraySection> GetVisibleTraySections()
        {
            var ret = new List<TraySection>();

            var collectionDeckTray = CollectionDeckTray.Get();
            var decksContent = collectionDeckTray.GetDecksContent();

            foreach (var traySection in decksContent.Field<List<TraySection>>("m_traySections"))
            {
                if (traySection.IsDeckBoxShown())
                {
                    ret.Add(traySection);
                }
            }

            return ret;
        }

        // index: the option to start on (back from one of the deck's cosmetics, on its line)
        private void SetupEditDeckMenu(int index = 0)
        {
            ModLog.Detail("Setup EditDeckMenu");

            GameHover.Leave();

            var collectionDeckTray = CollectionDeckTray.Get();
            var decksContent = collectionDeckTray.GetDecksContent();
            var deckName = !collectionDeckTray.IsSideboardOpen ? CollectionManager.Get().GetEditedDeck().Name : Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_SIDEBOARD);

            m_editDeckMenu = new UiMenu(this, deckName, null);

            m_editDeckMenu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_ADD_CARDS_OPTION), EditDeckAddCards);
            if (!collectionDeckTray.IsSideboardOpen)
            {
                m_editDeckMenu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_SEE_DECK_OPTION), () => EditDeckSeeDeck());
                if (CollectionManager.Get().GetEditedDeck()?.GetClass() == TAG_CLASS.DEATHKNIGHT && collectionDeckTray.RuneIndicator() != null)
                {
                    m_editDeckMenu.AddOption(() => Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNES", "Runes: {0}", DescribeDeckRunes()), SetupRuneMenu);
                }
                var deck = CollectionManager.Get().GetEditedDeck();
                m_editDeckMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_DECK_READ_CURVE", "Mana curve and hero power"),
                    () => DeckReadings.ReadCurve(this, CollectionManager.Get().GetEditedDeck()));
                AddDeckButton(collectionDeckTray.m_cardsContent?.m_smartDeckCompleteButton, "GLUE_COLLECTION_DECK_COMPELTE_BUTTON", deck);
                AddDeckButton(collectionDeckTray.m_cardsContent?.m_deckTemplateHelpButton, "GLUE_COLLECTION_DECK_TEMPLATE_HELP_BUTTON", deck);
                if (m_curMode == Mode.TRADITIONAL) AddChangeSetButton(m_editDeckMenu);
                AddDeckCosmeticOptions();
                if (m_curMode == Mode.TRADITIONAL)
                {
                    m_editDeckMenu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_RENAME_DECK_OPTION), EditDeckRenameDeck);
                }
                m_editDeckMenu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_COPY_DECK_OPTION), EditDeckCopyDeck);
                if (m_curMode == Mode.TRADITIONAL)
                {
                    SetupEditDeckFormatSwitcherButtons();
                }
                if (SceneMgr.Get().IsInTavernBrawlMode())
                {
                    m_editDeckMenu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_DELETE_DECK), () => TavernBrawlDisplay.Get().m_editDeckButton.TriggerRelease());
                }
                m_editDeckMenu.AddOption(CollectionDeckTray.Get().m_doneButton.GetText(), EditDeckDone);
            }
            else
            {
                m_editDeckMenu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_SEE_SIDEBOARD_OPTION), () => EditDeckSeeDeck());
                if (collectionDeckTray.IsZilliaxSideboardOpen())
                {
                    m_editDeckMenu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_LOAD_SAVED_VERSION_OPTION), SetupSavedZilliaxVersions);
                }
                m_editDeckMenu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_BACK_TO_DECK_OPTION), CloseSideboard);
            }
            if (index > 0 && index < m_editDeckMenu.GetNumItems())
            {
                m_editDeckMenu.SetIndex(index);
            }
            m_editDeckMenu.StartReading();
            m_curState = State.EDIT_DECK_MENU;

            var sideboardContent = collectionDeckTray.GetSideboardCardsContent();
            sideboardContent?.UnregisterCardCountUpdated(OnSideboardCardCountUpdated);
            sideboardContent?.RegisterCardCountUpdated(OnSideboardCardCountUpdated);

            CollectionDeckTray.Get().m_cardsContent.UnregisterCardCountUpdated(OnDeckCardCountUpdated);
            CollectionDeckTray.Get().m_cardsContent.RegisterCardCountUpdated(OnDeckCardCountUpdated);
        }

        private void AddDeckButton(UIBButton button, string key, CollectionDeck deck)
        {
            if (!GameUi.IsOn(button)) return;
            m_editDeckMenu.AddOption(GameStrings.Get(key), () =>
            {
                if (deck != CollectionManager.Get()?.GetEditedDeck() || !GameUi.IsOn(button) || !button.IsEnabled(UIEventType.RELEASE))
                {
                    Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                    return;
                }
                button.TriggerRelease();
            });
        }

        // Death Knight runes: each of the 3 rune slots is an option; choosing one moves it to the next rune (Blood,
        // Frost, Unholy, empty), the same as clicking it. Cards that need runes the deck no longer has stay in the
        // deck (the game marks them invalid) until "Remove cards that don't fit the runes" takes them out.
        private void SetupRuneMenu()
        {
            var visual = CollectionDeckTray.Get().RuneIndicator();
            if (visual == null || CollectionManager.Get().GetEditedDeck() == null)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNES_LOCKED", "Runes can't be changed right now"));
                return;
            }
            m_editDeckMenu = new UiMenu(this, Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNES", "Runes: {0}", DescribeDeckRunes()), () => SetupEditDeckMenu());
            for (int i = 0; i < visual.RuneSlotCount(); i++)
            {
                int slot = i;
                m_editDeckMenu.AddOption(() => DescribeRuneSlot(visual, slot), () => CycleRuneSlot(visual, slot));
            }
            m_editDeckMenu.AddOption(() => Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_REMOVE_RUNE_MISFITS", "Remove cards that don't fit the runes ({0})", InvalidRuneCardCount()), RemoveCardsNotFittingRunes);
            m_editDeckMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_DONE", "Done"), () => SetupEditDeckMenu());
            m_editDeckMenu.StartReading();
            m_curState = State.EDIT_DECK_MENU;
        }

        private static string RuneName(PegasusShared.RuneType rune)
        {
            switch (rune)
            {
                case PegasusShared.RuneType.RT_BLOOD: return Words.Get(WordKey.READ_CARD_RUNE_BLOOD);
                case PegasusShared.RuneType.RT_FROST: return Words.Get(WordKey.READ_CARD_RUNE_FROST);
                case PegasusShared.RuneType.RT_UNHOLY: return Words.Get(WordKey.READ_CARD_RUNE_UNHOLY);
                default: return Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNE_EMPTY", "empty");
            }
        }

        private static string DescribeRuneSlot(RuneIndicatorVisual visual, int slot)
        {
            return Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNE_SLOT", "Rune {0}: {1}", slot + 1, RuneName(visual.RuneAt(slot)));
        }

        private static string DescribeDeckRunes()
        {
            var deck = CollectionManager.Get().GetEditedDeck();
            if (deck == null)
            {
                return Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNES_NONE", "none");
            }
            var text = CardWords.Runes(deck.Runes);
            return string.IsNullOrEmpty(text) ? Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNES_NONE", "none") : text;
        }

        private static int InvalidRuneCardCount()
        {
            return CollectionManager.Get().GetEditedDeck()?.GetTotalInvalidRuneCardCount() ?? 0;
        }

        private void CycleRuneSlot(RuneIndicatorVisual visual, int slot)
        {
            if (!visual.NextRune(slot))
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNES_LOCKED", "Runes can't be changed right now"));
                return;
            }
            var text = DescribeRuneSlot(visual, slot);
            int invalid = InvalidRuneCardCount();
            if (invalid > 0)
            {
                text += ". " + Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNE_MISFITS", "{0} |4(card doesn't,cards don't) fit the runes", invalid);
            }
            Ui.Output(this, text);
        }

        private void RemoveCardsNotFittingRunes()
        {
            var deck = CollectionManager.Get().GetEditedDeck();
            if (deck == null)
            {
                return;
            }
            var toRemove = new List<string>();
            foreach (var slot in deck.GetSlots())
            {
                var entityDef = slot.GetEntityDef();
                if (entityDef != null && !deck.CanAddRunes(entityDef.GetRuneCost(), deck.Runes.CombinedValue) && !toRemove.Contains(slot.CardID))
                {
                    toRemove.Add(slot.CardID);
                }
            }
            if (toRemove.Count == 0)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNES_ALL_FIT", "Every card fits the runes"));
                return;
            }
            int removed = 0;
            foreach (var cardId in toRemove)
            {
                if (CollectionDeckTray.Get().RemoveAllCopiesOfCard(cardId))
                {
                    removed++;
                }
            }
            Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNE_MISFITS_REMOVED", "Removed {0} |4(card that didn't,cards that didn't) fit the runes", removed));
        }

        private void SetupEditDeckFormatSwitcherButtons()
        {
            var deckOptionsMenu = CollectionDeckTray.Get().GetDecksContent().Field<DeckOptionsMenu>("m_deckOptionsMenu");
            foreach (var format in (System.Collections.Generic.IEnumerable<PegasusShared.FormatType>)Reflect.Call(deckOptionsMenu, "GetFormatTypesToConvert", CollectionManager.Get().GetEditedDeck().FormatType))
            {
                if (CollectionGameExtensions.s_FORMAT_TO_SWITCH_STRING.TryGetValue(format, out var switchString))
                {
                    m_editDeckMenu.AddOption(GameStrings.Get(switchString), () => deckOptionsMenu.StartCoroutine((System.Collections.IEnumerator)Reflect.Call(deckOptionsMenu, "SwitchFormat", format)));
                }
            }
        }

        internal void OnDeckFormatChanged(CollectionDeck deck)
        {
            if (CollectionManager.Get().GetEditedDeck() != deck)
            {
                return;
            }

            Ui.Output(this, Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_FORMAT_CHANGED));
            SetupEditDeckMenu();
        }

        private void SetupSavedZilliaxVersions()
        {
            GetTraditionalPageManager().m_ZilliaxBlueprintsTab.TriggerRelease();
            EditDeckAddCards();
        }

        private void OnCardCountUpdated(int cardCount, bool isSideboard)
        {
            if (m_isTransitioning)
            {
                return;
            }
            if ((m_curState == State.EDIT_DECK_SEE_DECK || m_curState == State.EDIT_DECK_SEE_COLLECTION) && (!CollectionDeckTray.Get().IsSideboardOpen || isSideboard))
            {
                int deckSize = GetDeckSize();

                if (CollectionDeckTray.Get().IsZilliaxSideboardOpen())
                {
                    // This is needed because we only want to count functional modules for Zilliax.
                    var sideboardDeck = CollectionManager.Get().GetEditedDeck().GetCurrentSideboardDeck() as ZilliaxSideboardDeck;
                    cardCount = sideboardDeck.GetFunctionalModules().Count;
                }

                Ui.Output(this, Words.Format(!isSideboard ? WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_CARDS_IN_DECK : WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_CARDS_IN_SIDEBOARD, cardCount, deckSize) + (!isSideboard ? UnusableCardsNote(cardCount) : ""));

                if (!isSideboard)
                {
                    var deck = CollectionManager.Get().GetEditedDeck();
                    if (deck == null)
                    {
                        return;
                    }
                    foreach (var line in DeckReadings.Requirements(deck)) Ui.Output(this, line);
                }

                // Update deck cards if needed
                if (m_curState == State.EDIT_DECK_SEE_DECK)
                {
                    UpdateEditingDeckCardsAfterCardRemoved();
                }
            }
        }

        private void OnDeckCardCountUpdated(int cardCount, int maxCount)
        {
            OnCardCountUpdated(cardCount, false);
        }

        private void OnSideboardCardCountUpdated(int cardCount, int maxCount)
        {
            OnCardCountUpdated(cardCount, true);
        }

        private int GetDeckSize()
        {
            var collectionDeckTray = CollectionDeckTray.Get();
            if (collectionDeckTray.IsSideboardOpen)
            {
                if (collectionDeckTray.IsZilliaxSideboardOpen())
                {
                    // Technically 3 cards, however we don't support changing the cosmetic module
                    return 2;
                }
                return (collectionDeckTray.GetCurrentDeckContext() as SideboardDeck).DataModel.MaxCards;
            }
            return CollectionManager.Get().GetDeckSize();
        }

        private void UpdateEditingDeckCardsAfterCardRemoved()
        {
            var numCardsBeforeRemovingCard = m_editingDeckCards.Count;
            var editingDeckCards = EditingDeckCards();
            var numCardsAfterRemovingCard = editingDeckCards.Count;

            ModLog.Detail($"CM card removed numCardsBeforeRemovingCard={numCardsBeforeRemovingCard} numCardsAfterRemovingCard={numCardsAfterRemovingCard}");

            if (editingDeckCards.Count == 0)
            {
                SetupEditDeckMenu();
            }
            else if (numCardsBeforeRemovingCard != numCardsAfterRemovingCard)
            {
                m_editingDeckCards.UpdateItems(editingDeckCards);
                m_editingDeckCards.StartReading();
            }
            else
            {
                m_editingDeckCards.GetItemBeingRead().Reset();
                m_editingDeckCards.StartReading();
            }
        }

        private void EditDeckRenameDeck()
        {
            var decksContent = CollectionDeckTray.Get()?.GetDecksContent();
            var box = decksContent?.GetEditingTraySection()?.m_deckBox;
            var deck = CollectionManager.Get()?.GetEditedDeck();
            if (box == null || deck == null || box.GetDeckID() != deck.ID ||
                CollectionDeckTray.Get()?.GetCardsContent()?.GetEditingDeck()?.ID != deck.ID)
            {
                Ui.Output(this, Words.Get(WordKey.GLOBAL_CANNOT_DO_THAT));
                return;
            }
            Ui.Output(this, Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_RENAME_DECK_PROMPT));

            m_renamingDeck = deck;
            m_deckNameBefore = deck.Name;
            box.SetDeckName("");
            decksContent.RenameCurrentlyEditingDeck();
            Ui.AllowTextInput();

            m_curState = State.EDIT_DECK_RENAME_DECK;
        }

        private void EditDeckCopyDeck()
        {
            CollectionGameExtensions.CopyEditedDeck();
        }

        private UiList<DeckCardItem> m_editingDeckCards;

        private void EditDeckSeeDeck(bool isReread = false)
        {
            var editingDeckCards = EditingDeckCards();
            var cachedCardIdx = m_editingDeckCards?.GetItemBeingReadIndex();

            if (editingDeckCards.Count == 0)
            {
                Ui.Output(this, Words.Get(!CollectionDeckTray.Get().IsSideboardOpen ? WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_SEE_DECK_OPTION_EMPTY_DECK : WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_SEE_DECK_OPTION_EMPTY_SIDEBOARD));
            }
            else
            {
                GameHover.Leave();

                if (!isReread)
                {
                    int cardCount = CountCards(editingDeckCards);
                    int deckSize = GetDeckSize();
                    Ui.Output(this, Words.Format(!CollectionDeckTray.Get().IsSideboardOpen ? WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_CARDS_IN_DECK : WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_CARDS_IN_SIDEBOARD, cardCount, deckSize) + (!CollectionDeckTray.Get().IsSideboardOpen ? UnusableCardsNote(cardCount) : ""));
                }

                m_editingDeckCards = new UiList<DeckCardItem>(this, editingDeckCards);
                if (isReread)
                {
                    m_editingDeckCards.StartReadingFromIndex(cachedCardIdx ?? 0);
                }
                else
                {
                    m_editingDeckCards.StartReading();
                }
                m_curState = State.EDIT_DECK_SEE_DECK;
            }
        }

        // The game's count includes cards you don't own, cards not allowed in the deck's format and cards that need
        // runes the deck doesn't have (a sighted player sees them marked); say how many of those there are
        private static string UnusableCardsNote(int cardCount)
        {
            var deck = CollectionManager.Get()?.GetEditedDeck();
            if (deck == null)
            {
                return "";
            }
            int unusable = Math.Max(cardCount - deck.GetTotalValidCardCount(), deck.GetTotalInvalidRuneCardCount());
            if (unusable <= 0)
            {
                return "";
            }
            return ", " + Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_UNUSABLE_CARDS", "{0} of them can't be used (missing, not allowed, or not fitting the runes)", unusable);
        }

        private static int CountCards(List<DeckCardItem> cards) => cards.Sum(card => card.GetCardTile().GetSlot()?.Count ?? 0);

        private List<DeckCardItem> EditingDeckCards() => GetCardTilesInUse().ConvertAll(tile => new DeckCardItem(this, tile));

        private List<DeckTrayDeckTileVisual> GetCardTilesInUse()
        {
            var ret = new List<DeckTrayDeckTileVisual>();

            CollectionDeckTray collectionDeckTray = CollectionDeckTray.Get();
            var cardTiles = collectionDeckTray.GetCurrentCardListContext().GetCardTiles();

            foreach (var cardTile in cardTiles)
            {
                if (cardTile.IsInUse())
                {
                    ret.Add(cardTile);
                }
            }

            return ret;
        }

        private void EditDeckAddCards()
        {
            ReadCardsPage(State.EDIT_DECK_SEE_COLLECTION);
        }

        #region The deck's hero skin, card back, coin and pet

        // One line for each the game has a tab for: "Card Backs: Classic", "Pets: Random, Favorites Only"
        private void AddDeckCosmeticOptions()
        {
            var pages = m_curMode == Mode.TRADITIONAL ? GetTraditionalPageManager() : null;
            if (pages == null)
            {
                return;
            }
            foreach (var cosmetic in DeckCosmetic.All)
            {
                var tab = cosmetic.Tab(pages);
                if (tab != null && tab.IsVisible())
                {
                    m_editDeckMenu.AddOption(() => cosmetic.Line(CollectionManager.Get().GetEditedDeck()), () => OpenDeckCosmetic(cosmetic));
                }
            }
        }

        // Its tab, as the game's click on it: the deck tray then shows the deck's slot for it
        private void OpenDeckCosmetic(DeckCosmetic cosmetic)
        {
            var tab = cosmetic.Tab(GetTraditionalPageManager());
            if (!TabAvailable(tab)) return;
            m_deckCosmeticMenuIndex = m_editDeckMenu?.GetIndex() ?? 0;
            m_deckCosmetic = cosmetic;
            m_curState = State.EDIT_DECK_COSMETIC_MENU; // before the tab, so its page isn't read yet
            if (!tab.IsSelected())
            {
                ChangeToTab(tab);
            }
            SetupDeckCosmeticMenu();
        }

        // Choose one from the page; back to Random; Favorites Only while it's random. index: the line to start on;
        // readTitle: say the deck's choice first
        private void SetupDeckCosmeticMenu(int index = 0, bool readTitle = true)
        {
            var cosmetic = m_deckCosmetic;
            var deck = CollectionManager.Get().GetEditedDeck();
            if (cosmetic == null || deck == null)
            {
                return;
            }
            m_deckCosmeticMenu = new UiMenu(this, cosmetic.Line(deck), CloseDeckCosmetic);
            m_deckCosmeticMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_DECK_COSMETIC_CHOOSE", "Choose"), SeeDeckCosmetics);
            if (cosmetic.Chosen(deck) != null)
            {
                m_deckCosmeticMenu.AddOption(GameStrings.Get("GLUE_COLLECTION_MANAGER_DECK_CARD_BACK_RANDOM_TITLE"), cosmetic.MakeRandom);
            }
            else
            {
                m_deckCosmeticMenu.AddOption(() => $"{Words.Format(WordKey.OPTIONS_MENU_CHECKBOX_LABEL, GameStrings.Get("GLUE_COLLECTION_MANAGER_DECK_CARD_BACK_RANDOM_TOGGLE"))} {Words.Get(cosmetic.FavoritesOnly(CollectionManager.Get().GetEditedDeck()) ? WordKey.OPTIONS_MENU_CHECKBOX_CHECKED : WordKey.OPTIONS_MENU_CHECKBOX_NOT_CHECKED)}",
                    cosmetic.ToggleFavoritesOnly);
            }
            if (index > 0 && index < m_deckCosmeticMenu.GetNumItems())
            {
                m_deckCosmeticMenu.SetIndex(index);
            }
            m_deckCosmeticKey = cosmetic.Key(deck);
            m_deckCosmeticRandom = cosmetic.Chosen(deck) == null;
            m_deckCosmeticMenu.StartReading(readTitle);
            m_curState = State.EDIT_DECK_COSMETIC_MENU;
        }

        // Says the deck's new choice once the game has made it: a click on the page gives it after an animation
        // (AnimateInCardBack and the like), the slot's own changes at once
        private void WatchDeckCosmetic()
        {
            var cosmetic = m_deckCosmetic;
            var deck = CollectionManager.Get().GetEditedDeck();
            if (cosmetic == null || deck == null)
            {
                return;
            }
            string key = cosmetic.Key(deck);
            if (key == m_deckCosmeticKey)
            {
                return;
            }
            m_deckCosmeticKey = key;
            if (m_curState == State.EDIT_DECK_COSMETIC_MENU)
            {
                // The menu again, on the line that was used: after Random, the deck's choice first (Favorites Only
                // takes Random's place); after Favorites Only, just the box
                bool random = cosmetic.Chosen(deck) == null;
                SetupDeckCosmeticMenu(m_deckCosmeticMenu?.GetIndex() ?? 0, random != m_deckCosmeticRandom);
            }
            else
            {
                Ui.Output(this, cosmetic.Line(deck));
            }
        }

        // The page of them: Enter gives the one being read to the deck (CollectibleItem.Activate clicks it while a deck
        // is being edited)
        private void SeeDeckCosmetics()
        {
            m_curState = State.EDIT_DECK_SEE_COSMETICS;
            if (m_deckCosmetic == DeckCosmetic.CardBack)
            {
                if (m_curPageCardBacks != null)
                {
                    StartReadingCurrentPage(m_curPageCardBacks);
                }
            }
            else if (m_curPageCollectibles != null)
            {
                StartReadingCurrentPage(m_curPageCollectibles);
            }
            // else the page is on its way: OnPageChanged reads it
        }

        private void HandleEditDeckSeeCosmetics()
        {
            if (m_deckCosmetic == DeckCosmetic.CardBack)
            {
                Hover(m_curPageCardBacks);
                HandleCardBacksPageInput();
                if (KeyBinding.CONFIRM.IsPressed())
                {
                    m_curPageCardBacks?.GetItemBeingRead()?.Activate();
                }
            }
            else
            {
                HandleCommonBrowseCollectionInput();
                if (KeyBinding.CONFIRM.IsPressed())
                {
                    m_curPageCollectibles?.GetItemBeingRead()?.Activate();
                }
            }
            if (KeyBinding.BACK.IsPressed())
            {
                GameHover.Leave();
                SetupDeckCosmeticMenu();
                return;
            }
            WatchDeckCosmetic();
        }

        // Back to the deck: the cards again (the first class tab, as the game's own), and its menu on the same line
        private void CloseDeckCosmetic()
        {
            m_deckCosmetic = null;
            m_deckCosmeticMenu = null;
            ResetBook();
            FlipToFirstClassTab();
            SetupEditDeckMenu(m_deckCosmeticMenuIndex);
        }

        private string GetHelpForEditDeckSeeCosmetics()
        {
            var lines = new List<string>();
            string list = m_deckCosmetic == DeckCosmetic.CardBack ? m_curPageCardBacks?.GetHelp(true) : m_curPageCollectibles?.GetHelp(true);
            if (!string.IsNullOrEmpty(list))
            {
                lines.Add(list);
            }
            lines.Add(Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_DECK_COSMETIC_HELP", "Press {0} to use it for this deck", KeyBinding.CONFIRM));
            return SpokenText.CombineLines(lines);
        }

        #endregion

        private void EditDeckDone()
        {
            CollectionDeckTray.Get().m_doneButton.TriggerRelease();
        }

        private void EditDeck(CollectionDeckBoxVisual deckBox)
        {
            PrepareToEditDeck();
            GameUi.Press(deckBox);
        }

        internal void PrepareToEditDeck()
        {
            m_willEditDeck = true;
        }

        internal void OnStartEditingDeck(bool isNew = false)
        {
            m_willEditDeck = false;
            if (isNew)
            {
                return; // Handled elsewhere.
            }
            if (m_curMode == Mode.EMBEDDED)
            {
                Ui.ShowUI(this);
            }
            SetupEditDeckMenu();
        }

        internal void OnDoneEditingDeck()
        {
            m_renamingDeck = null;
            if (m_curState != State.EDIT_DECK_MENU && m_curState != State.EDIT_DECK_SEE_COLLECTION && m_curState != State.EDIT_DECK_SEE_DECK
                && m_curState != State.EDIT_DECK_RENAME_DECK
                && m_curState != State.EDIT_DECK_COSMETIC_MENU && m_curState != State.EDIT_DECK_SEE_COSMETICS)
            {
                return;
            }
            m_willEditDeck = false;
            m_deckCosmetic = null;
            if (m_curMode == Mode.EMBEDDED)
            {
                Ui.HideUI(this);
            }
            else
            {
                ReadMainMenu();
            }
        }

        private void OnNewDeck()
        {
            GetNewDeckButton().TriggerRelease();
        }

        private bool CanCreateDecks()
        {
            var newDeckButton = GetNewDeckButton();

            return GameUi.IsOn(newDeckButton) && newDeckButton.IsUsable();
        }

        private bool CanDeleteDecks()
        {
            return HasDecks();
        }

        private CollectionDeckTrayButton GetNewDeckButton()
        {
            return CollectionDeckTray.Get()?.GetDecksContent()?.m_newDeckButton;
        }

        private bool HasDecks()
        {
            return GetVisibleTraySections().Count > 0;
        }

        internal void OnEditDeckScreen()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            // Just wait if we're creating from clipboard as it'll switch back once the cards fill
            if (m_curState != State.CREATE_DECK_FROM_CLIPBOARD)
            {
                if (m_curMode == Mode.TRADITIONAL)
                {
                    Ui.SetScreen(this);
                }
                else if (m_curMode == Mode.EMBEDDED)
                {
                    Ui.ShowUI(this);
                }

                SetupEditDeckMenu();
            }
        }

        private void OpenSideboard()
        {
            var curCard = m_editingDeckCards?.GetItemBeingRead()?.GetCardTile();
            if (curCard?.GetActor().GetEntityDef().HasSideboard ?? false)
            {
                m_isTransitioning = true;
                Reflect.Call(CollectionDeckTray.Get(), "OnDeckTileSideboardButtonPressed", curCard.GetActor());
            }
        }

        private void CloseSideboard()
        {
            var DeckTray = CollectionDeckTray.Get();
            if (DeckTray.IsSideboardOpen)
            {
                m_isTransitioning = true;
                DeckTray.OnSideboardDoneButtonPressed();
            }
        }

        internal void OnSideboardOpenedOrClosed()
        {
            SetupEditDeckMenu();
            m_isTransitioning = false;
        }

        private void SetupCraftingMenu(bool forceHideMassDisenchantButton = false)
        {
            GameHover.Leave();

            m_craftingMenu = new UiMenu(this, "", ClickCraftingButton);

            if (!forceHideMassDisenchantButton && CanMassDisenchant)
            {
                m_craftingMenu.AddOption(GameStrings.Get("GLUE_COLLECTION_CRAFTING_DISENCHANT_BUTTON_TEXT"), CraftingTray.Get().m_massDisenchantButton.TriggerRelease);
            }
            m_craftingMenu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARDS), CraftingBrowseCards);
            m_craftingMenu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_READ_DUST), ReadArcaneDust);

            AddChangeSetButton(m_craftingMenu);

            m_craftingMenu.AddOption(GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS"), SetupCraftingFilters);

            ReadCraftingMenu();
        }

        private void ReadCraftingMenu()
        {
            m_craftingMenu.StartReading();
            m_curState = State.CRAFTING_MENU;
        }

        private void SetupCraftingFilters()
        {
            var craftingTray = CraftingTray.Get();
            m_normalOwnedCheckbox = new CheckBoxControl(this, $"{GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS_NORMAL")} {GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS_OWNED")}", craftingTray.m_normalOwnedCheckbox);
            m_normalMissingCheckbox = new CheckBoxControl(this, $"{GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS_NORMAL")} {GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS_MISSING")}", craftingTray.m_normalMissingCheckbox);
            m_premiumOwnedCheckbox = new CheckBoxControl(this, $"{GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS_PREMIUM")} {GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS_OWNED")}", craftingTray.m_premiumOwnedCheckbox);
            m_premiumMissingCheckbox = new CheckBoxControl(this, $"{GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS_PREMIUM")} {GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS_MISSING")}", craftingTray.m_premiumMissingCheckbox);
            m_includeUncraftableCheckbox = new CheckBoxControl(this, GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS_UNCRAFTABLE"), craftingTray.m_includeUncraftableCheckbox);

            m_craftingFiltersMenu = new UiMenu(this, "", ReadCraftingMenu);
            m_craftingFiltersMenu.AddOption(m_normalOwnedCheckbox.GetText, m_normalOwnedCheckbox.Toggle);
            m_craftingFiltersMenu.AddOption(m_normalMissingCheckbox.GetText, m_normalMissingCheckbox.Toggle);
            m_craftingFiltersMenu.AddOption(m_premiumOwnedCheckbox.GetText, m_premiumOwnedCheckbox.Toggle);
            m_craftingFiltersMenu.AddOption(m_premiumMissingCheckbox.GetText, m_premiumMissingCheckbox.Toggle);
            m_craftingFiltersMenu.AddOption(m_includeUncraftableCheckbox.GetText, m_includeUncraftableCheckbox.Toggle);

            m_curState = State.CRAFTING_FILTERS;
            m_craftingFiltersMenu.StartReading();
        }

        private void CraftingBrowseCards()
        {
            FlipToFirstClassTab();
            OutputFilter();
            ReadCardsPage(State.CRAFTING_SEE_COLLECTION);
        }

        private void AddChangeSetButton(UiMenu menu)
        {
            if (GetTraditionalCollectibleDisplay()?.ShouldSeeFilterButton() == true)
            {
                menu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_CHANGE_SET), () =>
                {
                    BackToCardsView();
                    GetCollectibleDisplay().Field<SetFilterTray>("m_setFilterTray")?.m_toggleButton?.TriggerPress();
                });
            }
        }

        // The game turns its crafting button and set filter off while card backs, coins, hero skins or pets are shown,
        // and the main menu's Crafting and Change set press them: back to the cards first, as a sighted player does
        private void BackToCardsView()
        {
            var display = GetCollectibleDisplay();
            if (m_curMode != Mode.TRADITIONAL || display == null)
            {
                return;
            }
            var mode = display.GetViewMode();
            if (mode == CollectionUtils.ViewMode.CARD_BACKS || mode == CollectionUtils.ViewMode.COINS
                || mode == CollectionUtils.ViewMode.HERO_SKINS || mode == CollectionUtils.ViewMode.PETS)
            {
                display.SetViewMode(CollectionUtils.ViewMode.CARDS);
            }
        }

        private void OutputFilter()
        {
            var selected = GetCollectibleDisplay().Field<SetFilterTray>("m_setFilterTray")?.Field<SetFilterItem>("m_selected");
            if (selected != null)
            {
                Ui.Output(this, MenuData.SetFilterName(selected));
            }
        }

        private void ReadArcaneDust()
        {
            var arcaneDust = NetCache.Get().GetArcaneDustBalance();
            Ui.Output(this, Words.Format(WordKey.UI_REWARD_N_ARCANE_DUST, arcaneDust));
        }

        private void ClickCraftingButton()
        {
            var tray = CraftingTray.Get();
            bool trayWasShown = tray != null && tray.IsShown();
            BackToCardsView();
            if (!trayWasShown && tray != null && tray.IsShown())
            {
                return; // back on the cards, the game brought back the crafting tray it had hidden for the card backs
            }
            var button = GetCollectibleDisplay()?.m_craftingModeButton;
            if (button != null) button.TriggerRelease();
            else Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
        }

        internal void OnCraftingTrayOpened()
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            if (m_isExecutingDeeplink)
            {
                return;
            }

            SetupCraftingMenu();
        }

        internal void OnCraftingTrayClosed()
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            RereadMainMenu();
        }

        internal void OnEnterCraftMode(EntityDef cardBeingRead, TAG_PREMIUM cardBeingReadPremium, CraftingUI craftingUI)
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            m_isExecutingDeeplink = false;

            m_cardBeingRead = cardBeingRead;
            m_cardBeingReadPremium = cardBeingReadPremium;
            m_craftingUI = craftingUI;
            PushState();

            m_viewCardMenu = new UiMenu(this, "", CancelCraftMode);

            m_viewCardMenu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_READ_CARD), ReadCard);

            var relatedCardIds = GameUtils.GetRelatedCardIds(m_cardBeingRead, out bool unused);

            if (relatedCardIds.Count > 0)
            {
                m_viewCardMenu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_READ_RELATED_CARDS), () => ReadRelatedCards(relatedCardIds));
            }

            m_viewCardMenu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_READ_FLAVOR), ReadCardFlavor);
            m_viewCardMenu.AddOption(GameStrings.Get("GLUE_COLLECTION_CRAFTING_MODE_SHORT"), ViewCardCraftingMenu);

            ReadViewCard();
        }

        private void PushState()
        {
            ModLog.Detail($"PushState - {m_curState}");
            m_stateBeforeViewCard = m_curState;
        }

        private void PopState()
        {
            ModLog.Detail($"PopState - cur: {m_curState} ; prev: {m_stateBeforeViewCard}");
            m_curState = m_stateBeforeViewCard;

            if (m_curState == State.LOADING)
            {
                // Came here from deeplink
                CollectionDeckTray.Get().OnBackOutOfCollectionScreen();
            }
        }

        private void CancelCraftMode()
        {
            Navigation.GoBack();
        }

        private void ReadRelatedCards(List<string> cardIds)
        {
            m_relatedCards = new UiList<UiTextLines>(this, cardIds.ConvertAll(id => new UiTextLines(this, CardWords.GetLinesForNormalEntityDef(DefLoader.Get().GetEntityDef(id), m_cardBeingReadPremium))));
            m_relatedCards.StartReading();
            m_curState = State.VIEW_CARD_VIEW_RELATED_CARDS;
        }

        private void ReadCard()
        {
            // The collection can have no entry for this card and premium: then it's read as a card you may not own,
            // else from its card text alone
            var cardId = m_cardBeingRead.GetCardId();
            var collectibleCard = CardVariants.GetCard(cardId, m_cardBeingReadPremium)
                ?? CardVariants.NewCard(GameUtils.GetCardRecord(cardId), m_cardBeingRead, m_cardBeingReadPremium);
            if (collectibleCard != null)
            {
                m_openCard = new CollectionCardItem(this, collectibleCard);
            }
            else
            {
                ModLog.Error($"collection: no entry for {cardId} ({m_cardBeingReadPremium})");
                m_openCard = new UiTextLines(this, CardWords.GetLinesForNormalEntityDef(m_cardBeingRead, m_cardBeingReadPremium));
            }

            m_openCard.ReadLine();
            m_curState = State.VIEW_CARD_READ_CARD;
        }

        private void HandleViewCardReadCard()
        {
            if (KeyBinding.BACK.IsPressed())
            {
                ReadViewCard();
            }
            else
            {
                m_openCard.HandlePopupInput();
            }
        }

        private void HandleViewCardViewRelatedCards()
        {
            if (KeyBinding.BACK.IsPressed())
            {
                ReadViewCard();
            }
            else
            {
                m_relatedCards.HandlePopupInput();
            }
        }

        private void ReadCardFlavor()
        {
            Ui.Output(this, MenuData.CardFlavor());
            var manager = CraftingManager.Get();
            if (manager != null && manager.GetShownCardInfo(out var card, out var premium, out var variant) && card != null)
            {
                SayArtist(this, card.GetVariantArtistName(premium, variant));
            }
        }

        internal static void SayArtist(IUiComponent speaker, string artist)
        {
            if (!string.IsNullOrWhiteSpace(artist)) Ui.Output(speaker, GameStrings.Format("GLUE_COLLECTION_ARTIST", artist));
        }

        private void ReadViewCard()
        {
            m_viewCardMenu.StartReading();
            m_curState = State.VIEW_CARD;
        }

        private void ViewCardCraftingMenu()
        {
            var crafting = CraftingData.Current();
            if (crafting == null)
            {
                Ui.Output(this, Words.Get(WordKey.GLOBAL_CANNOT_DO_THAT));
                return;
            }
            if (!crafting.CanCraft)
            {
                Ui.Output(this, crafting.ReasonTitle);
                Ui.Output(this, crafting.Reason);
                return;
            }

            m_viewCardCraftingMenu = new UiMenu(this, "", ReadViewCard);

            if (crafting.Owned > 0)
            {
                m_viewCardCraftingMenu.AddOption(Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_DISENCHANT_CARD_FOR_N_DUST, crafting.DisenchantGain), () => ClickDisenchantCard(crafting));
            }
            if (crafting.CreateState == CraftingButton.CraftingState.CreateUpgrade)
            {
                if (crafting.UpgradeCost.HasValue)
                    m_viewCardCraftingMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_CRAFT_OR_UPGRADE", "Craft for {0} dust or upgrade to golden for {1} dust", crafting.CraftCost, crafting.UpgradeCost),
                        () => ClickGolden(crafting));
            }
            else
            {
                if (crafting.CreateState != CraftingButton.CraftingState.Upgrade)
                    m_viewCardCraftingMenu.AddOption(Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARD_FOR_N_DUST, crafting.CraftCost), () => ClickCraftCard(crafting));
                if (crafting.UpgradeCost.HasValue)
                    m_viewCardCraftingMenu.AddOption(GoldenChoice.Label(crafting), () =>
                    {
                        if (!StillShowingOffer(crafting)) return;
                        if (crafting.CreateState == CraftingButton.CraftingState.Disabled)
                        {
                            ClickGolden(crafting);
                            return;
                        }
                        var menu = m_viewCardCraftingMenu;
                        m_viewCardCraftingMenu = GoldenChoice.Confirm(this, crafting, ViewCardCraftingMenu, () =>
                        {
                            m_viewCardCraftingMenu = menu;
                            ClickGolden(crafting);
                        });
                    });
            }

            m_viewCardCraftingMenu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_READ_DUST), ReadArcaneDust);

            m_viewCardCraftingMenu.StartReading();
            m_curState = State.VIEW_CARD_CRAFTING;
        }

        private bool StillShowingOffer(CraftingData offered)
        {
            if (m_craftingUI != null && offered.Matches(CraftingData.Current())) return true;
            Ui.Output(this, Words.Get(WordKey.GLOBAL_CANNOT_DO_THAT));
            if (m_curState == State.VIEW_CARD_CRAFTING) ReadViewCard();
            return false;
        }

        private void ClickGolden(CraftingData offered)
        {
            if (!StillShowingOffer(offered)) return;
            if (offered.UpgradeCost > NetCache.Get().GetArcaneDustBalance())
            {
                Ui.Output(this, Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARD_ERROR_NOT_ENOUGH_DUST));
                return;
            }
            if ((offered.CreateState != CraftingButton.CraftingState.Upgrade && offered.CreateState != CraftingButton.CraftingState.CreateUpgrade)
                || m_craftingUI?.m_buttonCreate?.IsButtonEnabled() != true)
            {
                Ui.Output(this, Words.Get(WordKey.GLOBAL_CANNOT_DO_THAT));
                return;
            }
            m_craftingUI.m_buttonCreate.TriggerRelease();
        }

        private void ClickCraftCard(CraftingData offered)
        {
            if (!StillShowingOffer(offered)) return;
            if (ReachedCardLimit())
            {
                Ui.Output(this, Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARD_ERROR_CARD_LIMIT_REACHED));
            }
            else if (offered.CraftCost > NetCache.Get().GetArcaneDustBalance())
            {
                Ui.Output(this, Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARD_ERROR_NOT_ENOUGH_DUST));
            }
            else if (m_craftingUI?.m_buttonCreate?.IsButtonEnabled() ?? false)
            {
                m_craftingUI.m_buttonCreate.TriggerRelease();
            }
            else
            {
                Ui.Output(this, Words.Get(WordKey.GLOBAL_CANNOT_DO_THAT));
            }
        }

        private void ClickDisenchantCard(CraftingData offered)
        {
            if (!StillShowingOffer(offered)) return;
            if (m_craftingUI?.m_buttonDisenchant?.IsButtonEnabled() ?? false)
            {
                m_craftingUI.m_buttonDisenchant.TriggerRelease();
            }
            else
            {
                Ui.Output(this, Words.Get(WordKey.GLOBAL_CANNOT_DO_THAT));
            }
        }

        internal void OnCancelCraftMode()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            m_craftingUI = null;

            CraftingRereadIfPossible();
        }

        internal void OnCreateAnimStarted()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            m_curState = State.LOADING;
        }

        internal void OnCreateAnimDone()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            CommitCrafting();
        }

        internal void OnDisenchantAnimStarted()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            m_curState = State.LOADING;
        }

        internal void OnDisenchantAnimDone()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            CommitCrafting();
        }

        private void CommitCrafting()
        {
            WaitingForServerResponse();
            CancelCraftMode();
        }

        internal void OnMassDisenchantAnimStarted()
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            ModLog.Detail($"OnMassDisenchantAnimStarted() m_curState={m_curState}");
            m_curState = State.LOADING;
        }

        internal void OnMassDisenchantAnimDone()
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            ModLog.Detail($"OnMassDisenchantAnimDone() m_curState={m_curState}");
            CloseMassDisenchant();

            Ui.Output(this, Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_DISENCHANT_DONE));

            SetupCraftingMenu(true);
        }

        // The way the tray's button closes it. After disenchanting there's nothing left to disenchant, so the game
        // turns that button off: then back to the view before it, as the button would.
        private static void CloseMassDisenchant()
        {
            var tray = CraftingTray.Get();
            var display = CollectionManager.Get()?.GetCollectibleDisplay();
            if (CanMassDisenchant)
            {
                tray.m_massDisenchantButton.TriggerRelease();
            }
            else if (display != null && display.GetViewMode() == CollectionUtils.ViewMode.MASS_DISENCHANT)
            {
                var previous = tray != null ? tray.Field<CollectionUtils.ViewMode>("m_previousViewMode") : CollectionUtils.ViewMode.CARDS;
                display.SetViewMode(previous == CollectionUtils.ViewMode.MASS_DISENCHANT ? CollectionUtils.ViewMode.CARDS : previous);
            }
            MassDisenchantPopup.Get().HideThis();
        }

        internal void OnCardUpgraded()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED) return;
            Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_UPGRADE_DONE", "Upgraded to golden"));
            BackFromCrafting();
        }

        internal void OnCardCreated()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            Ui.Output(this, Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARD_DONE));
            BackFromCrafting();
        }

        internal void OnCardDisenchanted()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            ModLog.Detail($"OnCardDisenchanted");
            Ui.Output(this, Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_DISENCHANT_DONE));
            BackFromCrafting();
        }

        // The game didn't do it and says why in a popup: there's no answer to wait for any more. A price that changed
        // meanwhile is refused while the card's still closing, which is when OnCancelCraftMode goes on.
        internal void OnCraftRefused()
        {
            if ((m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED) || !IsWaitingForServerResponse())
            {
                return;
            }

            OnServerResponse();
            if (m_curState == State.LOADING && m_craftingUI == null)
            {
                CraftingRereadIfPossible();
            }
        }

        // An answer that never comes (the connection was lost, for one) must not keep the keys
        private void HandleCraftingAnswerInput()
        {
            if (!KeyBinding.BACK.IsPressed() || !IsWaitingForServerResponse())
            {
                return;
            }
            if (UnityEngine.Time.realtimeSinceStartup - m_waitingSince < AnswerTime)
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            OnServerResponse();
            CraftingRereadIfPossible();
        }

        // Among the cards the game draws the page again after the server's answer, and that page is what's read.
        // Nothing else comes for the deck or the menu the card was opened from.
        private void BackFromCrafting()
        {
            if (m_curState != State.LOADING)
            {
                return; // you didn't wait for it (HandleCraftingAnswerInput)
            }
            if (m_stateBeforeViewCard != State.BROWSING_CARDS && m_stateBeforeViewCard != State.CRAFTING_SEE_COLLECTION)
            {
                OnServerResponse();
            }
            PopState();
        }

        private void CraftingRereadIfPossible()
        {
            ModLog.Detail($"CraftingRereadIfPossible: IsWaitingForServerResponse: {IsWaitingForServerResponse()} ; m_curState: {m_curState} ; m_stateBeforeViewCard: {m_stateBeforeViewCard}");
            if (IsWaitingForServerResponse())
            {
                return;
            }

            if (m_stateBeforeViewCard == State.BROWSING_CARDS)
            {
                m_curPageCollectibles?.StartReading();
                m_curState = State.BROWSING_CARDS;
            }
            else if (m_stateBeforeViewCard == State.CRAFTING_SEE_COLLECTION)
            {
                m_curPageCollectibles?.StartReading();
                m_curState = State.CRAFTING_SEE_COLLECTION;
            }
            else if (m_stateBeforeViewCard == State.EDIT_DECK_SEE_COLLECTION)
            {
                m_curState = m_stateBeforeViewCard;
                m_curPageCollectibles?.StartReadingFromIndex(m_curPageCollectibles.GetItemBeingReadIndex());
            }
            else if (m_stateBeforeViewCard == State.EDIT_DECK_SEE_DECK)
            {
                EditDeckSeeDeck(isReread: true);
            }
            else if (m_stateBeforeViewCard == State.MANAGE_DECKS_MENU)
            {
                SetupDeckManagementMenu();
            }
            else if (m_stateBeforeViewCard == State.LOADING)
            {
                // Came here from deeplink
                CollectionDeckTray.Get().OnBackOutOfCollectionScreen();
            }
            else
            {
                ModLog.Error($"CraftingRereadIfPossible - reached unexpected state: {m_stateBeforeViewCard}");
            }
        }

        #endregion

        public void OnGainedFocus()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.BACON)
            {
                return;
            }

            if (m_curState == State.MAIN_MENU)
            {
                if (s_justOutOfSetFilterTray)
                {
                    s_justOutOfSetFilterTray = false;
                    RereadMainMenu();
                }
                else
                {
                    ReadMainMenu();
                }
            }
            else if (m_curState == State.BROWSING_DECKS_FOR_DELETING)
            {
                if (!CollectionManager.Get().IsDeleteDeckPending())
                {
                    m_deleteDecksMenu?.StartReading();
                }
            }
            else if (m_curState == State.CRAFTING_MENU)
            {
                m_craftingMenu?.StartReading();
            }
            else if (m_curState == State.CRAFTING_FILTERS)
            {
                m_craftingFiltersMenu?.StartReading();
            }
            else if (m_curState == State.EDIT_DECK_SEE_COSMETICS)
            {
                if (m_deckCosmetic == DeckCosmetic.CardBack)
                {
                    if (m_curPageCardBacks != null)
                    {
                        RereadIfPossible(m_curPageCardBacks);
                    }
                }
                else if (m_curPageCollectibles != null)
                {
                    RereadIfPossible(m_curPageCollectibles);
                }
            }
            else if (m_curState == State.EDIT_DECK_COSMETIC_MENU)
            {
                m_deckCosmeticMenu?.StartReading();
            }
            else if (m_curState == State.BATTLEGROUNDS_BROWSING_EMOTES && m_places != null)
            {
                m_places.Resume();
            }
            else if (m_curState == State.BROWSING_CARDS || m_curState == State.CRAFTING_SEE_COLLECTION || (IsBrowsingOtherCollectibles() && m_curState != State.BROWSING_HERO_SKIN_CLASSES && m_curState != State.BROWSING_CARD_BACKS))
            {
                RereadIfPossible(m_curPageCollectibles);
            }
            else if (m_curState == State.BROWSING_CARD_BACKS)
            {
                RereadIfPossible(m_curPageCardBacks);
            }
            else if (m_justCanceledDisenchantPopup)
            {
                m_justCanceledDisenchantPopup = false;
                m_viewCardCraftingMenu.StartReading();
            }
        }

        private void RereadIfPossible<T>(UiList<T> items) where T : UiItem
        {
            if (!IsWaitingForServerResponse())
            {
                items?.StartReading();
            }
        }

        private void RereadAfterServerResponse<T>(UiList<T> items) where T : UiItem
        {
            OnServerResponse();
            RereadIfPossible(items);
        }

        #region Help

        public string GetHelp()
        {
            if (m_suggestions != null && DeckHelper.IsActive()) return m_suggestions.Help;
            switch (m_curState)
            {
                case State.MAIN_MENU:
                    return m_mainMenu?.GetHelp();
                case State.BROWSE_COLLECTION_MENU:
                    return m_browseCollectionMenu?.GetHelp();
                case State.BROWSING_CARDS:
                    return GetHelpForBrowsingCollection();
                case State.BROWSING_COINS:
                    return GetHelpForBrowsingCoins();
                case State.BROWSING_CARD_BACKS:
                    return GetHelpForBrowsingCardBacks();
                case State.BROWSING_HERO_SKINS:
                    return GetHelpForBrowsingHeroSkins();
                case State.BROWSING_HERO_SKIN_CLASSES:
                    return GetHelpForBrowsingHeroSkins();
                case State.MANAGE_DECKS_MENU:
                    return m_manageDecksMenu?.GetHelp();
                case State.BROWSING_DECKS_FOR_EDITING:
                    return m_editDecksMenu?.GetHelp();
                case State.BROWSING_DECKS_FOR_DELETING:
                    return m_deleteDecksMenu?.GetHelp();
                case State.EDIT_DECK_MENU:
                    return m_editDeckMenu?.GetHelp();
                case State.EDIT_DECK_SEE_COLLECTION:
                    return GetHelpForEditDeckSeeCollection();
                case State.EDIT_DECK_SEE_DECK:
                    return GetHelpForEditDeckSeeDeck();
                case State.EDIT_DECK_RENAME_DECK:
                    return GetHelpForEditDeckRenameDeck();
                case State.EDIT_DECK_COSMETIC_MENU:
                    return m_deckCosmeticMenu?.GetHelp();
                case State.EDIT_DECK_SEE_COSMETICS:
                    return GetHelpForEditDeckSeeCosmetics();
                case State.CRAFTING_MENU:
                    return m_craftingMenu?.GetHelp();
                case State.CRAFTING_FILTERS:
                    return m_craftingFiltersMenu?.GetHelp();
                case State.CRAFTING_SEE_COLLECTION:
                    return GetHelpForCraftingSeeCollection();
                case State.VIEW_CARD:
                    return m_viewCardMenu?.GetHelp();
                case State.VIEW_CARD_READ_CARD:
                    return Sayings.PRESS_BACK_TO_GO_BACK;
                case State.VIEW_CARD_VIEW_RELATED_CARDS:
                    return m_relatedCards?.GetHelp(true);
                case State.VIEW_CARD_CRAFTING:
                    return m_viewCardCraftingMenu?.GetHelp();
                case State.BATTLEGROUNDS_MAIN_MENU:
                    return m_BattlegroundsMainMenu?.GetHelp();
                case State.BROWSING_PETS:
                case State.BATTLEGROUNDS_BROWSING_FINISHERS:
                case State.BATTLEGROUNDS_BROWSING_GUIDE_SKINS:
                case State.BATTLEGROUNDS_BROWSING_BOARDS:
                case State.BATTLEGROUNDS_BROWSING_PETS:
                    return m_curPageCollectibles?.GetHelp(true);
                case State.BATTLEGROUNDS_BROWSING_EMOTES:
                    return m_places?.Help ?? SpokenText.CombineSentences(m_curPageCollectibles?.GetHelp(true) ?? "",
                        Text.Get("ACCESSIBILITY_REWRITE_EMOTES_DECK_HELP", "Press {0} to inspect or equip an emote. Press {1} to manage the emote deck",
                            KeyBinding.CONFIRM, KeyBinding.SEE_PLAYER_DECK));
                case State.BATTLEGROUNDS_BROWSING_HERO_SKINS:
                    return GetHelpForBrowsingBattlegroundsHeroSkins();
            }

            return "";
        }

        private string GetHelpForBrowsingCollection()
        {
            return SpokenText.CombineLines(GetHelpLinesForBrowsingCollection());
        }

        private List<string> GetHelpLinesForBrowsingCollection()
        {
            var ret = new List<string>();

            ret.Add(Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_READ_COLLECTION_HELP, KeyBinding.READ_NEXT_VALID_ITEM));
            ret.Add(Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_READ_COLLECTION_FILTERS_HELP, KeyBinding.GLOBAL_FIND));

            return ret;
        }

        private string GetHelpForBrowsingCoins()
        {
            return Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_READ_COINS_HELP, KeyBinding.CONFIRM);
        }

        private string GetHelpForBrowsingCardBacks()
        {
            return Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_READ_CARD_BACKS_HELP, KeyBinding.CONFIRM);
        }

        private string GetHelpForBrowsingHeroSkins()
        {
            return Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_READ_HERO_SKINS_HELP, KeyBinding.CONFIRM);
        }

        private string GetHelpForBrowsingBattlegroundsHeroSkins()
        {
            // {1}: the key that switches between owned and all skins
            return Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_READ_BATTLEGROUNDS_HERO_SKINS_HELP, KeyBinding.CONFIRM, KeyBinding.READ_NEXT_VALID_ITEM);
        }

        internal void OnDeleteDeckCanceled()
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            m_deleteDecksMenu?.StartReading();
        }

        private string GetHelpForEditDeckSeeDeck()
        {
            var ret = new List<string>();

            ret.Add(Words.Get(WordKey.SCREEN_ADVENTURE_SCREEN_READING_DECK_HELP));
            ret.Add(Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_REMOVE_CARD_HELP, KeyBinding.CONFIRM));
            ret.Add(Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_CRAFT_CARD_HELP, KeyBinding.EDIT_DECK_ENTER_CRAFTING_MODE));

            return SpokenText.CombineLines(ret);
        }

        private string GetHelpForEditDeckSeeCollection()
        {
            var ret = GetHelpLinesForBrowsingCollection();

            ret.Add(Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_ADD_CARD_HELP, KeyBinding.CONFIRM));
            ret.Add(Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_CRAFT_CARD_HELP, KeyBinding.EDIT_DECK_ENTER_CRAFTING_MODE));

            return SpokenText.CombineLines(ret);
        }

        private string GetHelpForEditDeckRenameDeck()
        {
            return Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_RENAME_DECK_PROMPT);
        }

        private string GetHelpForCraftingSeeCollection()
        {
            var ret = GetHelpLinesForBrowsingCollection();

            return SpokenText.CombineLines(ret);
        }

        #endregion

        internal void OnCreateDeckFromClipboard()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            m_curState = State.CREATE_DECK_FROM_CLIPBOARD;
        }

        internal void OnFinishAutoAddCardsWithTiming()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            if (m_curState == State.CREATE_DECK_FROM_CLIPBOARD)
            {
                if (m_curMode == Mode.TRADITIONAL)
                {
                    Ui.SetScreen(this);
                }
                else if (m_curMode == Mode.EMBEDDED && SceneMgr.Get().IsInTavernBrawlMode())
                {
                    Ui.ShowUI(this);
                    // Tavern Brawl's own screen goes under this one (the brawl-deck-created hook in BrawlHooks does it
                    // too, for a deck that's created before this runs)
                    var brawl = TavernBrawlDisplay.Get();
                    if (brawl != null)
                    {
                        Ui.SetScreen(BrawlScreen.Get().Attach(brawl));
                    }
                }

                SetupEditDeckMenu();
            }
        }

        internal bool IsCreatingDeckFromClipboard()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return false;
            }

            return m_curState == State.CREATE_DECK_FROM_CLIPBOARD;
        }

        #region Favorites

        internal void OnFavoriteHeroSkinChanged(bool isFavorite)
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.BACON)
            {
                return;
            }

            SayFavorite(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_FAVORITE_HERO_SKIN_SET), isFavorite);
            RereadAfterServerResponse(m_curPageCollectibles);
        }

        internal void OnFavoriteBattlegroundsGuideSkinChanged(bool isFavorite)
        {
            if (m_curMode != Mode.BACON)
            {
                return;
            }

            SayFavorite(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_FAVORITE_BATTLEGROUNDS_GUIDE_SKIN_SET), isFavorite);
            RereadAfterServerResponse(m_curPageCollectibles);
        }

        internal void OnFavoriteBattlegroundsFinisherChanged(bool isFavorite)
        {
            if (m_curMode != Mode.BACON)
            {
                return;
            }

            SayFavorite(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_FAVORITE_BATTLEGROUNDS_FINISHER_SET), isFavorite);
            RereadAfterServerResponse(m_curPageCollectibles);
        }

        internal void OnFavoriteBattlegroundsBoardChanged(bool isFavorite)
        {
            if (m_curMode != Mode.BACON)
            {
                return;
            }

            SayFavorite(Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_FAVORITE_BOARDS_CHANGED", "Favorite boards changed"), isFavorite);
            RereadAfterServerResponse(m_curPageCollectibles);
        }

        internal void OnFavoriteCardBackChanged(bool isFavorite)
        {
            // (Where there's only one favorite, the game takes the old one away before it sets the new one:
            // CardBackManager.HandleFavoriteToggle)
            if (m_curMode != Mode.TRADITIONAL || (!isFavorite && !CardBackManager.Get().MultipleFavoriteCardBacksEnabled()))
            {
                return;
            }

            SayFavorite(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_FAVORITE_CARD_BACK_SET), isFavorite);
            RereadAfterServerResponse(m_curPageCardBacks);
        }

        internal void OnFavoriteCoinChanged(bool isFavorite)
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            SayFavorite(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_FAVORITE_COIN_SET), isFavorite);
            RereadAfterServerResponse(m_curPageCollectibles);
        }

        private void SayFavorite(string set, bool isFavorite) =>
            Ui.Output(this, isFavorite ? set : Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_FAVORITE_REMOVED", "Removed from favorites"));

        #endregion

        internal void WaitingForServerResponse()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.BACON && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            ModLog.Detail("WaitingForServerResponse()");
            m_waitingForServerResponse = true;
            m_waitingSince = UnityEngine.Time.realtimeSinceStartup;
        }

        private void OnServerResponse()
        {
            ModLog.Detail("OnServerResponse()");
            m_waitingForServerResponse = false;
        }

        private bool IsWaitingForServerResponse()
        {
            ModLog.Detail($"IsWaitingForServerResponse() -> {m_waitingForServerResponse}");
            return m_waitingForServerResponse;
        }

        internal void OnBrowsingHeroSkinClasses(CollectionHeroPickerButtons pickers)
        {
            // While a deck is edited, its class's skins come at once (CollectionPageManager.OnHeroSkinsTabPressed)
            if (m_curMode != Mode.TRADITIONAL || IsInEditDeckMode())
            {
                return;
            }

            var heroes = pickers.Field<List<HeroPickerButton>>("m_heroButtons").Select(button => new CollectionHeroItem(this, button)).ToList();
            m_heroPickerClassButtons = new UiList<CollectionHeroItem>(this, heroes);
            m_heroPickerClassButtons.StartReading();

            m_curState = State.BROWSING_HERO_SKIN_CLASSES;
        }

        public void HandlePopupInput()
        {
            HandleInput();
        }

        public string GetPopupHelp()
        {
            return GetHelp();
        }

        // The shown card is already at its collection limit: one copy of a legendary, two of anything else
        private bool ReachedCardLimit()
        {
            var crafting = CraftingManager.Get();
            var entityDef = crafting?.GetShownActor()?.GetEntityDef();
            return entityDef != null && crafting.GetNumOwnedIncludePending() >= (entityDef.IsElite() ? 1 : 2);
        }
    }
}
