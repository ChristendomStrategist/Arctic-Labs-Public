using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using static HearthstoneAccess.Hooks;

namespace HearthstoneAccess
{
    // The smaller things the game does that are worth a word, and the visual-only ones that are skipped: the detail-*
    // hooks. Each is optional: one a game update breaks only loses that action.
    internal static class DetailHooks
    {
        // Skips the game method, only with accessibility on (F8 turns it off for a sighted helper: the game's visual
        // tips come back)
        private static void Skip(string id, Action<object, object[]> first = null) => Hooks.Prefix(id, (i, a) =>
        {
            if (!Ui.IsAccessibilityEnabled())
            {
                return false;
            }
            if (first != null)
            {
                Guard(id, () => first(i, a));
            }
            return true;
        });

        private static string s_status; // what the game's status line says now

        // At the end of a coroutine: the prefix calls the game's own (non-virtual) method again, which
        // its prefix lets through, and returns it wrapped so atEnd runs when it has finished
        private static bool s_callingGame;

        internal static void AtCoroutineEnd(string id, Type type, string method, Action<object, object[]> atEnd) =>
            WrapCoroutine(id, type, method, null, null, (i, a) => { atEnd(i, a); return null; }, null);

        // At the start of a coroutine's body: runs when the game starts the coroutine, not when it
        // makes it (MulliganManager makes WaitForOpponentToFinishMulligan twice and starts only one). Without the
        // wrapper (an older bootstrap) it runs when the coroutine is made.
        internal static void AtCoroutineStart(string id, Type type, string method, Action<object, object[]> atStart) =>
            WrapCoroutine(id, type, method, null, atStart, null, atStart);

        // The general form: atStart when the game's coroutine starts, then (after it ends) the coroutine `then`
        // returns, run inside the same coroutine so whatever waits for the game's one waits for it too (something said
        // at the end of a coroutine, with its own waits). `applies` decides per call (an instance of the right class,
        // say); when it says no, the game's method runs untouched. The game's method is called again by reflection to
        // get its coroutine, so `type.method` must not be overridden for the instances `applies` accepts.
        internal static void WrapCoroutine(string id, Type type, string method, Func<object, object[], bool> applies,
            Action<object, object[]> atStart, Func<object, object[], IEnumerator> then, Action<object, object[]> fallback)
        {
            Hooks.Prefix(id, (i, a) =>
            {
                if (s_callingGame)
                {
                    return false;
                }
                try
                {
                    if (applies != null && !applies(i, a))
                    {
                        return false;
                    }
                    var info = Hooks.CanSupplyResults ? type.GetMethod(method, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly) : null;
                    if (info == null)
                    {
                        if (fallback != null)
                        {
                            Guard(id, () => fallback(i, a));
                        }
                        return false;
                    }
                    IEnumerator inner;
                    s_callingGame = true;
                    try
                    {
                        inner = info.Invoke(i, a) as IEnumerator;
                    }
                    finally
                    {
                        s_callingGame = false;
                    }
                    if (inner == null)
                    {
                        return false;
                    }
                    Action start = atStart == null ? (Action)null : () => Guard(id, () => atStart(i, a));
                    Func<IEnumerator> next = then == null ? (Func<IEnumerator>)null : () =>
                    {
                        IEnumerator sequence = null;
                        Guard(id, () => sequence = then(i, a));
                        return sequence;
                    };
                    return Hooks.SkipWith(Wrapped(id, inner, start, next));
                }
                catch (Exception e)
                {
                    ModLog.Error($"{id} failed: {e}");
                    return false;
                }
            });
        }

        private static IEnumerator Wrapped(string id, IEnumerator inner, Action atStart, Func<IEnumerator> then)
        {
            try
            {
                atStart?.Invoke();
                while (inner.MoveNext())
                {
                    yield return inner.Current;
                }
            }
            finally
            {
                (inner as IDisposable)?.Dispose();
            }

            var sequence = then?.Invoke();
            try
            {
                while (sequence != null)
                {
                    bool more;
                    try
                    {
                        more = sequence.MoveNext();
                    }
                    catch (Exception e)
                    {
                        ModLog.Error($"{id} sequence failed: {e}");
                        break;
                    }
                    if (!more)
                    {
                        break;
                    }
                    yield return sequence.Current;
                }
            }
            finally
            {
                (sequence as IDisposable)?.Dispose();
            }
        }

        private static CollectionScreen CM => CollectionScreen.Get();

        // OnOptionRejected: the game says "Too late! Your turn is over." for every move the server refuses
        internal static bool RejectedWhileTurnGoing;

        internal static void Register()
        {
            // A deck's format changed in its options (SwitchFormat is a coroutine)
            AtCoroutineEnd("detail-deck-format", typeof(DeckOptionsMenu), "SwitchFormat", (i, a) => CM.OnDeckFormatChanged(i.Field<CollectionDeck>("m_deck")));

            // A move the server refused while the turn clock still runs: the game's "Too late!" isn't true then
            // (Hooks.RegisterAll)
            Before("detail-option-rejected", (i, a) => RejectedWhileTurnGoing = MatchGame.TurnStillGoing());

            // The anomaly banner at the start of a game (a coroutine): the anomalies are read when it has finished
            AtCoroutineEnd("detail-anomaly-intro", typeof(Banner), "ShowHearthstoneAnomalyIntro", (i, a) =>
            {
                if (MatchHooks.Active)
                {
                    MatchPlay.Get().ReadAnomalies(true);
                }
            });

            // Streamer mode switched with its key
            bool streamerBefore = false;
            Before("detail-streamer", (i, a) => streamerBefore = Options.Get().GetBool(Option.STREAMER_MODE));
            After("detail-streamer", (i, a, r) =>
            {
                bool now = Options.Get().GetBool(Option.STREAMER_MODE);
                if (now != streamerBefore)
                {
                    Ui.OutputNotification(Words.Get(now ? WordKey.GLOBAL_STREAMER_MODE_ON : WordKey.GLOBAL_STREAMER_MODE_OFF));
                }
            });

            // A page of card backs in the collection (once their actors have loaded)
            After("detail-cardbacks-page", (i, a, r) =>
            {
                if (a[2] is CollectionUtils.ViewMode mode && mode == CollectionUtils.ViewMode.CARD_BACKS && a[0] is List<CollectionCardActors> actors)
                {
                    var pages = CollectionManager.Get()?.GetCollectibleDisplay()?.Field<CollectiblePageManager>("m_pageManager");
                    if (pages != null)
                    {
                        CM.OnCardBacksPageChanged(pages.CurrentPageNum, actors);
                    }
                }
            });

            // The popup while a deck is saved, renamed or made from a code
            Before("detail-spinner-show", (i, a) =>
            {
                if (!i.Field<bool>("m_shown"))
                {
                    Ui.ShowUI(ShopWaitPopup.Get().Attach(i as CollectionManagerSpinnerPopup));
                }
            });
            Before("detail-spinner-hide", (i, a) =>
            {
                if (i.Field<bool>("m_shown"))
                {
                    Ui.HideUI(ShopWaitPopup.Get().Attach(i as CollectionManagerSpinnerPopup));
                }
            });
            After("detail-spinner-waiting", (i, a, r) => ShopWaitPopup.Get().Attach(i as CollectionManagerSpinnerPopup).OnWaiting());
            After("detail-spinner-success", (i, a, r) => ShopWaitPopup.Get().Attach(i as CollectionManagerSpinnerPopup).OnSuccess());
            After("detail-spinner-failure", (i, a, r) => ShopWaitPopup.Get().Attach(i as CollectionManagerSpinnerPopup).OnFailure());
            After("detail-spinner-timeout", (i, a, r) => ShopWaitPopup.Get().Attach(i as CollectionManagerSpinnerPopup).OnFailure());

            // The sideboard tutorial popup (E.T.C., Zilliax...)
            After("detail-sideboard-tutorial", (i, a, r) =>
            {
                if (i.Field<Notification>("m_sideboardCardPopup") != null && !ModOptionsPopup.SkipTips)
                {
                    Ui.Output(null, Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_ETC_TUTORIAL));
                }
            });

            // The game's status line ("Deck copied", "BattleTag copied", errors): every message it shows is read, once
            // while it's up
            Before("detail-status-text", (i, a) =>
            {
                var message = a[0] as string ?? "";
                if (message != s_status && i.Field<bool>("m_allowMessages"))
                {
                    s_status = message;
                    if (message.Length > 0)
                    {
                        Ui.Output(null, message);
                    }
                }
            });
            After("detail-status-gone", (i, a, r) => s_status = null);

            // A mission's turn counter changed (MatchGame.OnTurnCounterText)
            After("detail-turn-counter", (i, a, r) => MatchGame.OnTurnCounterText(a[0] as string, a[1] as string));

            // The loading text on the splash screen
            After("detail-splash-text", (i, a, r) =>
            {
                if (a[0] is string text && !string.IsNullOrEmpty(text))
                {
                    Ui.OutputNotification(text);
                }
            });

            // Catch-up packs
            Before("detail-catchup-finish", (i, a) => Ui.HideUI(OpenedPackPopup.Get().Attach(i as PackOpeningDirector)));
            After("detail-catchup-opened", (i, a, r) =>
            {
                if (a[1] is bool catchup && catchup)
                {
                    OpenedPackPopup.Get().Attach(i as PackOpeningDirector).OnCatchupPackOpened(a[0] as List<NetCache.BoosterCard>);
                }
            });
            After("detail-catchup-cards", (i, a, r) => OpenedPackPopup.Get().Attach(i as PackOpeningDirector).ReadCards());
            // The summary after opening many packs, closed
            After("detail-mass-summary-event", (i, a, r) =>
            {
                var summary = i.Field<MassPackOpeningSummary>("m_massPackOpeningSummary");
                if (summary != null && a[0] as string == "HIDE_MPO_SUMMARY")
                {
                    Ui.HideUI(MassOpenSummaryPopup.For(summary));
                }
            });

            // A reward shown on its own
            After("detail-reward-show", (i, a, r) =>
            {
                // The Heroic Brawl rewards are read together once Done can be pressed
                if (!HeroicBrawlRewardPopup.Owns(i as Reward))
                {
                    RewardPopup.Read(i as Reward);
                }
            });
            foreach (var id in new[] { "detail-reward-hide", "detail-reward-fx-hide", "detail-reward-destroy" })
            {
                Before(id, (i, a) => RewardPopup.Hide(i as Reward));
            }

            // Darkmoon Faire Treasures (the roll is for free ones and Runestones only, never real money)
            After("detail-luckydraw-open", (i, a, r) => LuckyDrawScreen.Get().OnOpened(i as LuckyDrawWidget));
            After("detail-luckydraw-updated", (i, a, r) =>
            {
                if (a[0] is bool ok && ok)
                {
                    LuckyDrawScreen.Get().OnUpdated(i as LuckyDrawWidget);
                }
            });
            After("detail-luckydraw-rolled", (i, a, r) => LuckyDrawScreen.Get().OnRollDone(i as LuckyDrawWidget, a[0] is bool ok && ok));
            After("detail-luckydraw-purchase", (i, a, r) =>
            {
                if (a[0] is bool ok && !ok)
                {
                    LuckyDrawScreen.Get().OnRollCancelled(i as LuckyDrawWidget);
                }
            });
            Before("detail-luckydraw-close", (i, a) => LuckyDrawScreen.Get().OnClosed(i as LuckyDrawWidget));

            // A Battlegrounds strike's, board's or emote's details in the collection. Emotes have no Show or Hide of
            // their own: the details' base class has them, for the others too.
            After("detail-finisher-show", (i, a, r) => BaconDetailsPopup.Get().Attach(i as BaconFinisherCollectionDetails).ReadFinisher());
            Before("detail-finisher-hide", (i, a) => Ui.HideUI(BaconDetailsPopup.Get().Attach(i as BaconFinisherCollectionDetails)));
            After("detail-board-show", (i, a, r) => BaconDetailsPopup.Get().Attach(i as BaconBoardCollectionDetails).ReadBoard());
            Before("detail-board-hide", (i, a) => Ui.HideUI(BaconDetailsPopup.Get().Attach(i as BaconBoardCollectionDetails)));
            After("detail-emote-show", (i, a, r) =>
            {
                if (i is BaconEmoteCollectionDetails emote)
                {
                    BaconDetailsPopup.Get().Attach(emote).ReadEmote();
                }
            });
            Before("detail-emote-hide", (i, a) =>
            {
                if (i is BaconEmoteCollectionDetails emote)
                {
                    Ui.HideUI(BaconDetailsPopup.Get().Attach(emote));
                }
            });

            // A pet's details in either collection, a skin's preview from them, and a pet you don't have yet
            After("detail-pet-show", (i, a, r) => PetDetailsPopup.Get().OnShown(i as PetDetailDisplay));
            After("detail-pet-hide", (i, a, r) => PetDetailsPopup.Get().OnHidden(i as PetDetailDisplay));
            After("detail-pet-favorite", (i, a, r) => PetDetailsPopup.Get().OnFavoriteChanged(i as PetDetailDisplay));
            After("detail-pet-skin-show", (i, a, r) => PetSkinPopup.Get().OnShown(i as PetPreviewDetail, a[0] as Hearthstone.DataModels.PetDataModel, a[1] is bool bg && bg));
            After("detail-pet-skin-event", (i, a, r) =>
            {
                if (a[0] as string == "CODE_HIDE_REQUEST")
                {
                    PetSkinPopup.Get().OnHidden(i as PetPreviewDetail);
                }
            });
            After("detail-pet-offer-show", (i, a, r) => PetOfferPopup.Get().OnShown(i as PetPreviewCM, a[0] as Hearthstone.DataModels.PetDataModel));
            After("detail-pet-offer-event", (i, a, r) =>
            {
                if (a[0] as string == "CODE_HIDE_REQUEST")
                {
                    PetOfferPopup.Get().OnHidden(i as PetPreviewCM);
                }
            });

            // Recommended decks or a custom deck, when you make a new deck
            AtCoroutineEnd("detail-template-show", typeof(DeckTemplatePicker), "Show", (i, a) =>
            {
                if (a[0] is bool show && show)
                {
                    DeckTemplateScreen.Get().Attach(i as DeckTemplatePicker).Read();
                }
            });
            After("detail-template-chosen", (i, a, r) => DeckTemplateScreen.Get().Attach(i as DeckTemplatePicker).OnChosen(false));
            After("detail-template-custom", (i, a, r) => DeckTemplateScreen.Get().Attach(i as DeckTemplatePicker).OnChosen(true));

            // Typing in the collection search box: the keys go to the box until it closes
            After("detail-search-input", (i, a, r) => Ui.AllowTextInput());

            // Choosing the class for a new Tavern Brawl deck returns to the brawl screen (a coroutine)
            AtCoroutineEnd("detail-brawl-deck-hero", typeof(DeckPickerTrayDisplay), "SelectHeroForCollectionManagerImpl", (i, a) =>
            {
                var brawl = TavernBrawlDisplay.Get();
                if (brawl != null && SceneMgr.Get()?.GetMode() == SceneMgr.Mode.TAVERN_BRAWL)
                {
                    Ui.SetScreen(BrawlScreen.Get().Attach(brawl));
                }
            });

            // The old quest progress toast
            After("detail-quest-progress", (i, a, r) =>
            {
                Ui.OutputNotification(Words.Get(WordKey.TOAST_QUEST_PROGRESS_TOAST_TITLE));
                Ui.OutputNotification(a[0] as string);
                if (a[3] is int max && max > 1 && a[2] is int progress)
                {
                    Ui.OutputNotification(Words.Format(WordKey.TOAST_QUEST_PROGRESS_TOAST_PROGRESS, progress, max));
                }
            });

            // Visual-only tips and tutorials are left out with accessibility on
            Skip("detail-skip-template-tips");
            Skip("detail-skip-setfilter-tutorial");
            Skip("detail-skip-craft-notification");
            // CollectionDeckTray.RemoveCardTile: the Deck Helper is left out (the mod doesn't read it), so pressing
            // Enter on a card the deck can't use (missing, not allowed) removes it like any other. Without this the
            // game opened the Deck Helper over the deck list and every click after it went nowhere.
            Hooks.Prefix("detail-deck-helper", (i, a) =>
            {
                if (!Ui.IsAccessibilityEnabled() || !(i is CollectionDeckTray tray) || !(a[0] is DeckTrayDeckTileVisual tile))
                {
                    return false;
                }
                var display = CollectionManager.Get()?.GetCollectibleDisplay();
                if (display == null || display.GetViewMode() == CollectionUtils.ViewMode.DECK_TEMPLATE || CollectionInputMgr.Get() == null || CollectionInputMgr.Get().HasHeldCard()
                    || UniversalInputManager.Get().IsTouchMode() || TavernBrawlDisplay.IsTavernBrawlViewing())
                {
                    return false;
                }
                var deck = tray.GetCurrentDeckContext();
                var slot = tile.GetSlot();
                if (deck == null || slot == null || deck.Locked || deck is SideboardDeck
                    || deck.IsValidSlot(slot, ignoreOwnership: false, ignoreGameplayEvent: false, enforceRemainingDeckRuleset: true))
                {
                    return false; // the game's own removal
                }
                Guard("detail-deck-helper", () =>
                {
                    slot.GetUnpreferredPremiumVariant(out var removePremium, out var removeVariant);
                    tray.RemoveCard(tile.GetCardID(), removePremium, removeVariant, deck.IsValidSlot(slot));
                    SoundManager.Get().LoadAndPlay("collection_manager_card_remove_from_deck_instant.prefab:bcee588ddfc73844ea3a24beb63bc53f", tray.gameObject);
                });
                return true;
            });
            Skip("detail-skip-reroll-ftue");
            // MulliganManager.DealStartingCards, an account's first mulligan: the mod explains the mulligan (five
            // lines, queued before the starting hand is read) instead of the innkeeper's spoken tip. With no tip to
            // wait for, the game turns the confirm button on straight away.
            Hooks.Prefix("detail-first-mulligan", (i, a) =>
            {
                if (!Ui.IsAccessibilityEnabled() || a.Length < 4 || !(a[3] is string sound)
                    || !sound.StartsWith("VO_INNKEEPER_MULLIGAN_13", StringComparison.Ordinal))
                {
                    return false;
                }
                Guard("detail-first-mulligan", () =>
                {
                    if (TipBubbles.SkipOptionalTips) return;
                    Ui.NarrateAndWait(Sayings.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME);
                    Ui.NarrateAndWait(Sayings.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_B);
                    Ui.NarrateAndWait(Sayings.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_C);
                    Ui.NarrateAndWait(Sayings.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_D);
                    Ui.NarrateAndWait(Sayings.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_E);
                });
                return Hooks.SkipWith(null);
            });
            Skip("detail-skip-track-infographic", (i, a) =>
            {
                GameSaveDataManager.Get().SaveSubkey(new GameSaveDataManager.SubkeySaveRequest(GameSaveKeyId.FTUE, GameSaveKeySubkeyId.FTUE_HAS_SEEN_REWARD_TRACK_INFOGRAPHIC, 1L));
                (a[0] as Action)?.Invoke();
            });
            // Box.OnStoreButtonReleased: says the shop is closed when the button can't open it
            After("detail-shop-unavailable", (i, a, r) =>
            {
                if (i is Box box && !box.IsShopButtonReadyToOpen(out _, out _))
                {
                    Ui.Output(HubScreen.Get(), GameStrings.Get("GLUE_SHOP_CLOSED_ALERT_HEADER"));
                }
            });
            // The "new Tavern Brawl" banner: there is none, the game is told
            Hooks.Prefix("detail-skip-brawl-banner", (i, a) => Ui.IsAccessibilityEnabled() && Hooks.CanSupplyResults && Hooks.SkipWith(false));
            // Game features that are turned off because the mod can't make them work for its players:
            // the tutorials' preview videos ("not accessible and they break tutorials") and the Lucky Draw popup
            Hooks.Prefix("detail-no-tutorial-videos", (i, a) => Ui.IsAccessibilityEnabled() && Hooks.CanSupplyResults && Hooks.SkipWith(false));
            Hooks.Prefix("detail-no-lucky-draw-popup", (i, a) => Ui.IsAccessibilityEnabled() && Hooks.CanSupplyResults && Hooks.SkipWith(false));
            // CollectionManager.ShouldShowWildToStandardTutorial: never, as nothing reads the tutorial for
            // switching a deck or the collection from Wild to Standard
            Hooks.Prefix("detail-no-wild-to-standard", (i, a) => Ui.IsAccessibilityEnabled() && Hooks.CanSupplyResults && Hooks.SkipWith(false));
            // LoginManager.OnProfileProgressResponse: the new expansion cinematic at login isn't played
            // (marking it seen is what the game does once it has played)
            Hooks.Prefix("detail-no-login-cinematic", (i, a) =>
            {
                if (Ui.IsAccessibilityEnabled())
                {
                    Guard("detail-no-login-cinematic", () =>
                    {
                        if (!Options.Get().GetBool(Option.HAS_SEEN_NEW_CINEMATIC, false))
                        {
                            Options.Get().SetBool(Option.HAS_SEEN_NEW_CINEMATIC, true);
                        }
                    });
                }
                return false;
            });
            // ZilliaxDeckSideboardTray.Show: Zilliax's customising tutorial (tooltips that wait for clicks) counts as
            // seen; marking it seen is what the game does when a player finishes it
            Hooks.Prefix("detail-zilliax-ftue", (i, a) =>
            {
                if (Ui.IsAccessibilityEnabled())
                {
                    Guard("detail-zilliax-ftue", () =>
                    {
                        GameSaveDataManager.Get().GetSubkeyValue(GameSaveKeyId.FTUE, GameSaveKeySubkeyId.HAS_SEEN_ZILLIAX_CUSTOMIZABLE_FTUE, out long seen);
                        if (seen <= 0)
                        {
                            GameSaveDataManager.Get().SaveSubkey(new GameSaveDataManager.SubkeySaveRequest(GameSaveKeyId.FTUE, GameSaveKeySubkeyId.HAS_SEEN_ZILLIAX_CUSTOMIZABLE_FTUE, 1L));
                        }
                    });
                }
                return false;
            });
        }
    }
}
