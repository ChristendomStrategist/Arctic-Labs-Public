using System;
using System.Collections.Generic;
using System.Reflection;
using Assets;
using UnityEngine;
using HearthstoneAccess.Core;
using static HearthstoneAccess.Hooks;

namespace HearthstoneAccess
{
    // What happens in the menus, told to their screens (Mod/Screens): install-time hooks in the game's methods (menu-*,
    // dialog-*, quest-*, journal-* in hooks.txt). What happens inside the game's coroutines and jobs is detected each
    // frame (Frame).
    internal static class MenuHooks
    {
        internal static readonly string[] Required =
        {
            "menu-hub-opened", "menu-pack-count", "menu-game-modes", "menu-adventure-scene",
            "menu-adventure-chooser", "menu-practice-shown", "menu-deck-pages", "menu-deck-selected",
            "menu-deck-picker-start", "menu-deck-picker-header", "menu-format-popup", "menu-format-popup-rotation", "menu-intro-done-enter",
            "menu-intro-done-ranked", "menu-intro-done-stars", "menu-format-popup-closed", "menu-game-menu-shown",
            "menu-game-menu-hidden", "menu-options-shown", "menu-options-hidden", "menu-sound-options-shown",
            "menu-sound-options-hidden", "menu-options-transition", "dialog-hide", "dialog-alert-shown",
            "dialog-alert-buttons", "dialog-basic-shown", "notify-popup-text", "notify-quote-silent",
            "quest-popup-init", "quest-popup-shown", "quest-popup-hide", "quest-popup-destroy",
            "quest-toast-shown", "achievement-toast-shown", "message-list", "message-closed", "journal-shown",
            "journal-destroyed", "journal-tab-selected", "journal-quest-abandon", "journal-quest-granted",
            "journal-reward-ack", "journal-reward-hidden", "journal-guide-destroyed",
            "dialog-shown-FriendlyChallengeDialog",
            "dialog-shown-CompletedQuestsUpdatedPopup",
            "dialog-shown-RankedIntroPopup",
            "dialog-shown-RankedBonusStarsPopup",
            "dialog-shown-SetRotationRotatedBoostersPopup",
            "dialog-shown-OutstandingDraftTicketDialog",
            "dialog-shown-DeckArchetypesIntroPopup",
            "dialog-shown-BattlegroundsSuggestDialog",
            "dialog-shown-BattlegroundsInviteDialog",
            "dialog-shown-PrivacyFeaturesPopup",
            "dialog-shown-LeaguePromoteSelfManuallyDialog",
            "dialog-shown-MultiPagePopup",
        };

        private static bool s_ready;
        private static bool s_transitioningToOptions;
        private static SceneMgr.Mode s_screenScene = SceneMgr.Mode.INVALID;
        private static IUiScreen s_lastScreen;

        // True when the menus are read (all their hooks are in the game file)
        internal static bool Ready => s_ready;

        internal static bool AllInstalled(out string missing)
        {
            return Hooks.AllInstalled(Required, out missing);
        }

        internal static void Initialize()
        {
            // Each part is set up on its own, so one that fails (logged) can't stop the others
            Guard("set up Live.Register", Live.Register);
            Guard("set up MenuHooks.Register", Register);
            Guard("set up CollectionHooks.Register", CollectionHooks.Register);
            Guard("set up CollectionHooks.RegisterPacks", CollectionHooks.RegisterPacks);
            Guard("set up CollectionHooks.RegisterFriends", CollectionHooks.RegisterFriends);
            Guard("set up CollectionHooks.RegisterShop", CollectionHooks.RegisterShop);
            Guard("set up CollectionHooks.RegisterSeasonEnd", CollectionHooks.RegisterSeasonEnd);
            Guard("set up ArenaHooks.Register", ArenaHooks.Register);
            Guard("set up AdventureHooks.Register", AdventureHooks.Register);
            Guard("set up BrawlHooks.Register", BrawlHooks.Register);
            Guard("set up DetailHooks.Register", DetailHooks.Register);
            Guard("set up TutorialHooks.Register", TutorialHooks.Register);
            Guard("set up MercenariesHooks.Register", MercenariesHooks.Register);
            Guard("set up EndScreenHooks.Register", EndScreenHooks.Register);
            Guard("set up BattlegroundsHooks.Register", BattlegroundsHooks.Register);
            Guard("set up PopupHooks.Register", PopupHooks.Register);
            Guard("set up DropHooks.Register", DropHooks.Register);
            Guard("set up PopupData.Register", PopupData.Register);
            Guard("set up MenuData.Register", MenuData.Register);
            Guard("set up Tooltips.Register", Tooltips.Register);
            Guard("set up TextBoxKeys.Register", TextBoxKeys.Register);
            s_ready = true;
            ModLog.Info("menus ready");
        }

        private static readonly MethodInfo s_updateTextInput = Reflect.FindMethod(typeof(UniversalInputManager), "UpdateTextInput", 0);

        // UniversalInputManager.UpdateInput: text boxes first, then the mod has the keys and the game's own shortcuts
        // don't run. Off while one of the simple screens (Screens/: the general dialog reader, the deck list used when
        // hooks are missing) is up, except the general reader on a game popup (Ui.SwallowGameKeys).
        // It keeps the game's shortcuts off too, so Escape there doesn't also go back in the game.
        private static bool OnUpdateInput(object instance)
        {
            bool simpleScreen = Ui.SwallowGameKeys;
            if ((!Ui.HasKeys && !simpleScreen) || !Ui.IsAccessibilityEnabled())
            {
                return false;
            }
            if (s_updateTextInput != null && (bool)s_updateTextInput.Invoke(instance, null))
            {
                // A game text box has the keys: the mod's keys stay off, but it still speaks what you type there
                Guard("text box", () => Ui.HandleTextBoxFrame());
                return true;
            }
            if (simpleScreen)
            {
                return true; // it reads the keys itself (AccessBehaviour)
            }
            Guard("keys", Ui.HandleKeyboardInput);
            return true;
        }

        // Used for matches too, so registered with the match code (MatchHooks.Initialize)
        internal static void RegisterKeyboard()
        {
            Hooks.Prefix("keyboard", (instance, args) => OnUpdateInput(instance));
        }

        private static void Register()
        {
            // Hub.Job_Initialize: OnHubOpened right after the hub registers its listeners, when connected
            Hooks.Postfix("menu-hub-opened", (instance, args, result) =>
            {
                if (Box.Get() != null && Network.ShouldBeConnectedToAurora())
                {
                    Guard("hub", () => HubScreen.Get().OnHubOpened());
                }
            });
            Hooks.Postfix("menu-pack-count", (instance, args, result) => MenuGameExtensions.NumPacks = (int)args[0]);

            Hooks.Postfix("menu-game-modes", (instance, args, result) =>
            {
                var display = instance as GameModeDisplay;
                var model = display != null ? display.GetGameModeSceneDataModel() : null;
                if (model != null)
                {
                    Guard("game modes", () => GameModesScreen.Get().OnDisplayReady(model));
                }
            });

            Hooks.Postfix("menu-adventure-scene", (instance, args, result) =>
            {
                s_lastSubScene = AdventureData.Adventuresubscene.INVALID;
                Guard("adventure scene", () => AdventureScreen.Get().OnSceneShown());
            });
            Hooks.Postfix("menu-adventure-chooser", (instance, args, result) =>
            {
                if (instance is AdventureChooserTray tray)
                {
                    Guard("adventure chooser", () => AdventureScreen.Get().OnChooserMade(tray));
                }
            });
            Hooks.Postfix("menu-practice-shown", (instance, args, result) =>
            {
                if (instance is PracticePickerTrayDisplay tray)
                {
                    Guard("practice opponents", () => AdventureScreen.Get().OnOpponentsShown(tray));
                }
            });

            Hooks.Postfix("menu-deck-pages", (instance, args, result) =>
            {
                if (instance is DeckPickerTrayDisplay tray)
                {
                    DeckPickerScreen.Get().Attach(tray);
                    Guard("deck pages", () => DeckPickerScreen.Get().OnSetupDeckPages());
                }
            });
            Hooks.Postfix("menu-deck-selected", (instance, args, result) =>
            {
                if (instance is DeckPickerTrayDisplay tray && result is bool selected && selected)
                {
                    DeckPickerScreen.Get().Attach(tray);
                    Guard("deck selected", () => DeckPickerScreen.Get().OnSelectedDeck());
                }
            });
            // The end of DeckPickerTrayDisplay.ShowIntroPopupsIfNeeded_Routine: the class list is read when the picker
            // is for choosing one (a new deck, Tavern Brawls that pick a class). The routine's last step is always one
            // of these three methods, and nothing else calls them
            Action<object, object[], object> introDone = (instance, args, result) =>
            {
                if (instance is DeckPickerTrayDisplay tray)
                {
                    DeckPickerScreen.Get().Attach(tray);
                    Guard("deck picker intro", DeckPickerScreen.Get().OnOpened);
                }
            };
            Hooks.Postfix("menu-intro-done-enter", introDone);
            Hooks.Postfix("menu-intro-done-ranked", introDone);
            Hooks.Postfix("menu-intro-done-stars", introDone);
            // AbsDeckPickerTrayDisplay.FireFormatTypePickerClosedEvent (after a format is chosen, or the picker is
            // dismissed): the format picker's menu closes, so the keys go back to the deck picker
            Hooks.Prefix("menu-format-popup-closed", (instance, args) =>
            {
                Guard("format popup closed", FormatPickerPopup.Hide);
                return false;
            });
            Hooks.Postfix("menu-deck-picker-start", (instance, args, result) => Guard("format popup", FormatPickerPopup.Hide));
            Action<object> formatPopup = instance =>
            {
                if (instance is DeckPickerTrayDisplay tray)
                {
                    Guard("format popup", () => FormatPickerPopup.Show(tray));
                }
            };
            // GameMenu.Show / Hide (Escape). Show returns early, without showing, when it closes the options menu
            // instead
            Hooks.Postfix("menu-game-menu-shown", (instance, args, result) =>
            {
                if (instance is GameMenu menu && menu.IsShown() && !s_transitioningToOptions)
                {
                    Guard("game menu", () => GameMenuPopup.Get().OnShown(menu));
                }
            });
            Hooks.Postfix("menu-game-menu-hidden", (instance, args, result) =>
            {
                // While the options menu is coming, the game menu keeps the focus until the options
                // menu's popup takes it, so the screen under it isn't read in between
                if (!s_transitioningToOptions)
                {
                    Guard("game menu hidden", GameMenuPopup.Get().OnHidden);
                }
            });
            Hooks.Prefix("menu-options-transition", (instance, args) =>
            {
                s_transitioningToOptions = true;
                return false;
            });
            Hooks.Postfix("menu-options-transition", (instance, args, result) => s_transitioningToOptions = false);
            Hooks.Postfix("menu-options-shown", (instance, args, result) =>
            {
                if (instance is OptionsMenu menu)
                {
                    // The game menu (still focused through the transition) hands over to the options menu
                    Ui.HideUI(GameMenuPopup.Get());
                    Guard("options menu", () => OptionsPopup.Get().OnShown(menu));
                }
            });
            Hooks.Prefix("menu-options-hidden", (instance, args) =>
            {
                Guard("options menu hidden", OptionsPopup.Get().OnHidden);
                return false;
            });
            Hooks.Postfix("menu-sound-options-shown", (instance, args, result) =>
            {
                if (instance is SoundOptionsMenu menu)
                {
                    Guard("sound options", () => SoundOptionsPopup.Get().OnShown(menu));
                }
            });
            Hooks.Prefix("menu-sound-options-hidden", (instance, args) =>
            {
                Guard("sound options hidden", SoundOptionsPopup.Get().OnHidden);
                return false;
            });
            // The Other and Privacy menus (ButtonListMenu.Show / Hide; the game menu is GameMenuPopup's), the privacy
            // settings, and the credits they lead to (Screens/Options/OtherMenus.cs, CreditsScreen.cs)
            Hooks.Postfix("menu-list-shown", (instance, args, result) =>
            {
                if (instance is ButtonListMenu menu && ButtonListPopup.TitleOf(menu) != null && menu.IsShown())
                {
                    Guard("button list menu", () => ButtonListPopup.Get().OnShown(menu));
                }
            });
            Hooks.Postfix("menu-list-hidden", (instance, args, result) =>
            {
                if (instance is ButtonListMenu menu && ButtonListPopup.TitleOf(menu) != null)
                {
                    Guard("button list menu hidden", () => ButtonListPopup.Get().OnHidden(menu));
                }
            });
            Hooks.Postfix("menu-privacy-settings-shown", (instance, args, result) =>
            {
                if (instance is PrivacySettingsMenu menu)
                {
                    Guard("privacy settings", () => PrivacySettingsPopup.Get().OnShown(menu));
                }
            });
            Hooks.Postfix("menu-privacy-settings-hidden", (instance, args, result) =>
            {
                if (instance is PrivacySettingsMenu menu)
                {
                    Guard("privacy settings hidden", () => PrivacySettingsPopup.Get().OnHidden(menu));
                }
            });
            Hooks.Postfix("credits-start", (instance, args, result) =>
            {
                if (instance is CreditsDisplay credits)
                {
                    Guard("credits", () => CreditsScreen.Get().OnOpened(credits));
                }
            });
            TipBubbles.Register();

            // Quests popup, toasts and the game's news messages (Screens/Journal/QuestPopups.cs)
            Hooks.Prefix("quest-popup-init", (instance, args) =>
            {
                if (instance is Hearthstone.Progression.QuestNotificationPopup popup)
                {
                    Guard("quest popup", () => QuestNewsPopup.For(popup).OnInitialize(args[0] as Hearthstone.DataModels.QuestListDataModel));
                }
                return false;
            });
            Hooks.Postfix("quest-popup-shown", (instance, args, result) =>
            {
                if (instance is Hearthstone.Progression.QuestNotificationPopup popup)
                {
                    Guard("quest popup", QuestNewsPopup.For(popup).ReadPopup);
                }
            });
            Func<object, object[], bool> questHidden = (instance, args) =>
            {
                if (instance is Hearthstone.Progression.QuestNotificationPopup popup)
                {
                    Guard("quest popup hidden", QuestNewsPopup.For(popup).OnHidden);
                }
                return false;
            };
            Hooks.Prefix("quest-popup-hide", questHidden);
            Hooks.Prefix("quest-popup-destroy", questHidden);
            Hooks.Postfix("quest-toast-shown", (instance, args, result) =>
            {
                if (instance is Hearthstone.Progression.QuestProgressToast toast)
                {
                    Guard("quest toast", () => Toasts.ReadQuestToast(toast));
                }
            });
            Hooks.Postfix("achievement-toast-shown", (instance, args, result) =>
            {
                if (instance is Hearthstone.Progression.AchievementToast toast)
                {
                    Guard("achievement toast", () => Toasts.ReadAchievementToast(toast));
                }
            });
            Hooks.Postfix("message-list", (instance, args, result) =>
            {
                if (instance is Hearthstone.InGameMessage.UI.MessageModal modal && args[0] is List<Hearthstone.InGameMessage.UI.MessageUIData> messages && messages.Count > 0)
                {
                    Guard("messages", () => MessagePopup.Get().ReadMessages(modal, messages));
                }
            });
            // First: the game then runs its closed callbacks, which can show the next message
            Hooks.Prefix("message-closed", (instance, args) =>
            {
                Guard("messages closed", MessagePopup.Get().OnClosed);
                return false;
            });

            RegisterJournal();

            // Dialogs (Screens/Dialogs): DialogBase.Hide gives the focus back; each type with a reader is read when
            // shown
            Hooks.Prefix("dialog-hide", (instance, args) =>
            {
                Guard("dialog hidden", () => DialogPopup.OnHide(instance as DialogBase));
                return false;
            });
            Hooks.Postfix("dialog-alert-buttons", (instance, args, result) =>
                Guard("alert buttons", () => DialogPopup.Do<AlertDialogReader>(instance as DialogBase, alert => alert.ReadButtons())));
            foreach (var id in new[] { "dialog-alert-shown", "dialog-basic-shown", "dialog-shown-FriendlyChallengeDialog", "dialog-shown-CompletedQuestsUpdatedPopup", "dialog-shown-RankedIntroPopup", "dialog-shown-RankedBonusStarsPopup", "dialog-shown-SetRotationRotatedBoostersPopup", "dialog-shown-OutstandingDraftTicketDialog", "dialog-shown-DeckArchetypesIntroPopup", "dialog-shown-BattlegroundsSuggestDialog", "dialog-shown-BattlegroundsInviteDialog", "dialog-shown-PrivacyFeaturesPopup", "dialog-shown-LeaguePromoteSelfManuallyDialog" })
            {
                Hooks.Postfix(id, (instance, args, result) => Guard(id, () => DialogPopup.OnShown(instance as DialogBase)));
            }
            // Read as each of its pages shows (the first once it has loaded them all); false: no page, and it closes
            Hooks.Postfix("dialog-shown-MultiPagePopup", (instance, args, result) => Guard("dialog-shown-MultiPagePopup", () =>
            {
                if (result is bool shown && shown)
                {
                    DialogPopup.OnShown(instance as DialogBase);
                }
            }));
            Hooks.Postfix("menu-format-popup", (instance, args, result) => formatPopup(instance));
            Hooks.Postfix("menu-format-popup-rotation", (instance, args, result) => formatPopup(instance));
        }

        // The Journal (Screens/Journal/JournalScreen.cs), driven by hooks in JournalPopup, JournalTrayDisplay,
        // QuestTile, RewardTrack, Reward and TavernGuideTabDisplay
        private static Hearthstone.Progression.JournalTrayDisplay s_journalTray;
        private static bool s_journalTabDelayed;
        private static int s_tabBefore = -1;
        private static bool s_questGrantWillRead;

        private static void RegisterJournal()
        {
            // JournalPopup.Show: OnJournalOpened when the widget is done changing states (a listener after the game's
            // own)
            Hooks.Postfix("journal-shown", (instance, args, result) =>
            {
                var popup = instance as Hearthstone.Progression.JournalPopup;
                var widget = popup != null ? popup.Field<Hearthstone.UI.Widget>("m_widget") : null;
                if (widget == null)
                {
                    return;
                }
                widget.RegisterDoneChangingStatesListener(_ => Guard("journal opened", () =>
                {
                    var meta = popup.Field<Hearthstone.DataModels.JournalMetaDataModel>("m_journalMetaDatamodel");
                    var track = popup.Field<Assets.Global.RewardTrackType>("m_rewardTrackType");
                    bool apprentice = meta != null && (meta.IsApprenticeTrackActive || meta.IsTavernGuideActive);
                    JournalScreen.Get().OnJournalOpened(widget, apprentice ? Assets.Global.RewardTrackType.APPRENTICE : track);
                }), null, callImmediatelyIfSet: true, doOnce: true);
            });
            Hooks.Postfix("journal-destroyed", (instance, args, result) => Guard("journal closed", JournalScreen.Get().OnJournalClosed));

            // A tab is shown straight away when it was already chosen, or when the game's delayed show finishes
            // (DelayShowWhileJournalOpening, which WatchJournalTab waits for)
            Hooks.Prefix("journal-tab-selected", (instance, args) =>
            {
                s_journalTray = instance as Hearthstone.Progression.JournalTrayDisplay;
                s_tabBefore = s_journalTray?.Field<Hearthstone.DataModels.JournalMetaDataModel>("m_journalMetaDatamodel")?.TabIndex ?? -1;
                return false;
            });
            Hooks.Postfix("journal-tab-selected", (instance, args, result) =>
            {
                var tray = instance as Hearthstone.Progression.JournalTrayDisplay;
                var meta = tray?.Field<Hearthstone.DataModels.JournalMetaDataModel>("m_journalMetaDatamodel");
                if (tray == null || meta == null || meta.DoneChangingTabs)
                {
                    return; // the game didn't take the click
                }
                if (meta.TabIndex == s_tabBefore && !tray.Field<bool>("m_simulateFirstTransition"))
                {
                    Guard("journal tab", () => JournalScreen.Get().OnTabShown(meta));
                }
                else
                {
                    s_journalTabDelayed = true;
                }
            });

            Hooks.Postfix("journal-quest-abandon", (instance, args, result) =>
            {
                if (args[0] is AlertPopup.Response response && response == AlertPopup.Response.CANCEL)
                {
                    Guard("abandon cancelled", JournalScreen.Get().OnQuestAbandonCancel);
                }
                else if (instance is Hearthstone.Progression.QuestTile tile && tile.Field<bool>("m_isRerollAnimPlaying"))
                {
                    Guard("quest abandoned", () => JournalScreen.Get().OnQuestAbandoned(tile));
                }
            });
            Hooks.Prefix("journal-quest-granted", (instance, args) =>
            {
                s_questGrantWillRead = instance is Hearthstone.Progression.QuestTile tile && !tile.Field<bool>("m_isRerollPending")
                    && !tile.Field<bool>("m_isRerollAnimPlaying") && tile.Field<bool>("m_wasRerollSuccessful");
                return false;
            });
            Hooks.Postfix("journal-quest-granted", (instance, args, result) =>
            {
                if (s_questGrantWillRead && instance is Hearthstone.Progression.QuestTile tile)
                {
                    s_questGrantWillRead = false;
                    Guard("quest rerolled", () => JournalScreen.Get().OnQuestRerolled(tile));
                }
            });
            Hooks.Postfix("journal-reward-ack", (instance, args, result) =>
            {
                if (result is bool acked && acked)
                {
                    Guard("reward claimed", JournalScreen.Get().OnRewardClaimed);
                }
            });
            Hooks.Postfix("journal-reward-queued", (instance, args, result) => Guard("reward queued", () => RewardCollector.OnQueued(instance as Hearthstone.Progression.RewardPresenter)));
            Hooks.Postfix("journal-reward-hidden", (instance, args, result) => Guard("reward hidden", () =>
            {
                RewardPopup.Hide(instance as Reward);
                JournalScreen.Get().OnRewardClaimed();
            }));
            Hooks.Prefix("journal-guide-destroyed", (instance, args) =>
            {
                Guard("tavern guide closed", TavernGuidePopup.Close);
                return false;
            });

            // The journal as a book: open once its first page is chosen (the server's answers are there by then)
            Hooks.After("journal-book-shown", (instance, args, result) => JournalScreen.Get().OnBookOpened(instance as SPJWidget));
            Hooks.After("journal-book-destroyed", (instance, args, result) => JournalScreen.Get().OnBookClosed());
            Hooks.After("journal-scene-line", (instance, args, result) => StoryScenePopup.OnLine(instance as NarrativeSequencePopup, args[0] as NarrativeSequenceDialogOverride));
            Hooks.Before("journal-scene-destroyed", (instance, args) => StoryScenePopup.OnClosed(instance as NarrativeSequencePopup));
        }

        private static void WatchJournalTab()
        {
            if (!s_journalTabDelayed || s_journalTray == null)
            {
                return;
            }
            var meta = s_journalTray.Field<Hearthstone.DataModels.JournalMetaDataModel>("m_journalMetaDatamodel");
            if (meta != null && meta.DoneChangingTabs && s_journalTray.Field<UnityEngine.Coroutine>("m_showDelayCoroutine") == null)
            {
                s_journalTabDelayed = false;
                JournalScreen.Get().OnTabShown(meta);
            }
        }

        // The app requests a normal exit for an update (empty file) or a confirmed repair.
        // A match may have started while the app was waiting for confirmation.
        private static float s_nextQuitCheck;
        private static bool s_quitRequested;

        private static void WatchQuitRequest()
        {
            if (Time.realtimeSinceStartup < s_nextQuitCheck)
            {
                return;
            }
            s_nextQuitCheck = Time.realtimeSinceStartup + 1f;
            var request = Paths.Setting(".quit-game-request");
            if (!System.IO.File.Exists(request))
            {
                return;
            }
            var age = DateTime.UtcNow - System.IO.File.GetLastWriteTimeUtc(request);
            string action = System.IO.File.ReadAllText(request);
            bool repair = action == "repair";
            // An elevated Windows updater may leave an empty request the game cannot remove.
            // A refused repair must never be retried after the player leaves the match.
            try { System.IO.File.Delete(request); } catch (Exception) { if (repair) return; }
            if (!repair && action.Length != 0) return;
            if (s_quitRequested)
            {
                return;
            }
            if (age > (repair ? TimeSpan.FromSeconds(20) : TimeSpan.FromMinutes(2)))
            {
                return;
            }
            if (repair && GameUi.GameStarting())
            {
                ModLog.Info("repair postponed because a match is starting or in progress");
                return;
            }
            ModLog.Info(repair ? "the app asked to close Hearthstone for repair" : "the app asked to close Hearthstone (to install an update)");
            s_quitRequested = true;
            Hearthstone.HearthstoneApplication.Get().Exit();
        }

        private static AdventureData.Adventuresubscene s_lastSubScene = AdventureData.Adventuresubscene.INVALID;
        private static bool s_wasLoading;

        // Every frame
        internal static void Frame()
        {
            if (s_ready)
            {
                Guard("adventure watch", WatchAdventureScene);
                Guard("dialog watch", DialogPopup.PruneHidden);
                Guard("journal watch", WatchJournalTab);
                Guard("journal book", JournalScreen.Frame);
                Guard("collection watch", CollectionHooks.Frame);
                Guard("season watch", CollectionHooks.WatchSeasonEnd);
                Guard("mercenaries dialogs", MercenariesDialogReader.Frame);
                Guard("silent popup watch", PopupWatch.Frame);
                Guard("store popup", StorePopup.Frame);
                Guard("card back preview", CardBackInfoPopup.Frame);
                Guard("hover", GameHover.Frame);
                Guard("shop focus", ShopPopup.Frame);
                Guard("currency conversion page", CurrencyConversionPopup.Frame);
                Guard("arena watch", ArenaHooks.Frame);
                Guard("quit request", WatchQuitRequest);
                Guard("brawl watch", BrawlHooks.Frame);
                Guard("mercenaries watch", MercenariesHooks.Frame);
                Guard("black market watch", BlackMarketScreen.Frame);
                Guard("duos party watch", PartyTeams.Frame);
                Guard("party readiness", PartyNews.Frame);
            }
            TrackScreenScene();
        }

        // AdventureScene.LoadSubScene's load callbacks: when a sub-scene finishes loading
        private static void WatchAdventureScene()
        {
            var scene = AdventureScene.Get();
            if (scene == null)
            {
                s_wasLoading = false;
                return;
            }
            bool loading = scene.Field<bool>("m_isLoading");
            var subscene = AdventureConfig.Get() != null ? AdventureConfig.Get().CurrentSubScene : AdventureData.Adventuresubscene.INVALID;
            if (!loading && (s_wasLoading || subscene != s_lastSubScene) && subscene != AdventureData.Adventuresubscene.INVALID)
            {
                s_lastSubScene = subscene;
                AdventureScreen.Get().OnSubSceneLoaded(subscene);
            }
            s_wasLoading = loading;
        }

        // A screen belongs to the scene it was set in; one left over from a scene that has gone is cleared so its
        // keys don't act on objects that no longer exist
        private static void TrackScreenScene()
        {
            var mgr = SceneMgr.Get();
            if (mgr == null)
            {
                return;
            }
            var screen = Ui.CurrentScreen;
            bool transitioning = mgr.IsTransitioning();
            if (screen != s_lastScreen)
            {
                // A screen set while a scene is loading belongs to the scene being loaded: decided once it has
                s_lastScreen = screen;
                s_screenScene = transitioning ? SceneMgr.Mode.INVALID : mgr.GetMode();
            }
            if (transitioning)
            {
                return;
            }
            if (s_screenScene == SceneMgr.Mode.INVALID)
            {
                s_screenScene = mgr.GetMode();
            }
            if (screen != null && mgr.GetMode() != s_screenScene)
            {
                Ui.ClearScreen(screen);
                s_lastScreen = null;
            }
        }
    }
}
