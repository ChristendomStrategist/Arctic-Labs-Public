using System;
using System.Collections.Generic;
using Blizzard.GameService.SDK.Client.Integration;
using HearthstoneAccess.Core;
using static HearthstoneAccess.Hooks;

namespace HearthstoneAccess
{
    // The smaller screens and popups: finding a game, loading, the fatal error screen, rewards, chat and toasts, driven
    // by the popup-* hooks. They're optional: one a game update breaks only loses that popup.
    internal static class PopupHooks
    {
        private static bool s_cardBackWasAnimating;
        private static bool s_heroWillBeChosen;
        private static bool s_chatEnabled;
        private static bool s_standardTutorialMarked;

        private static void MarkStandardTutorialSeen()
        {
            if (s_standardTutorialMarked || Options.Get() == null)
            {
                return;
            }
            s_standardTutorialMarked = true;
            if (!Options.Get().GetBool(Option.HAS_SEEN_STANDARD_MODE_TUTORIAL, false))
            {
                Options.Get().SetBool(Option.HAS_SEEN_STANDARD_MODE_TUTORIAL, true);
            }
        }
        private static int s_mulliganSeconds;
        private static MulliganTimer s_mulliganTimer;

        private static void JoustSpeech(string speech)
        {
            Ui.Output(MatchPlay.Get(), speech);
            PlayHistory.Get().AddEntry(speech);
        }

        // ChatMgr.PopupNewChatBubble: sent to / received from
        private static void ReadWhisper(BnetWhisper whisper)
        {
            if (whisper == null)
            {
                return;
            }
            Ui.OutputNotification(ChatHistory.Sentence(whisper));
        }

        // Let the game handle ordinary, deferred and suppressed achievements. Only an
        // unreadable custom widget at the front of the queue needs our acknowledgement.
        private static bool SkipCustomRewardWidget(object instance, object[] args)
        {
            if (instance == null || !Ui.IsAccessibilityEnabled() || args == null || args.Length < 2 ||
                !(args[1] is bool suppressed) || suppressed ||
                !(args[0] is List<Achievement> queue) || queue.Count == 0) return false;

            var reward = queue[0];
            if (reward == null || string.IsNullOrEmpty(reward.CustomVisualWidget) || AssetLoader.Get() == null)
                return false;
            if (reward.ShowToReturningPlayer == Assets.Achieve.ShowToReturningPlayer.SUPPRESSED)
            {
                var returning = ReturningPlayerMgr.Get();
                if (returning != null && returning.SuppressOldPopups) return false;
            }

            DismissQuestNotices();
            if (queue.Count == 0 || !ReferenceEquals(queue[0], reward)) return true;
            var showing = instance.Field<Action<bool>>("SetIsShowing");
            try
            {
                showing?.Invoke(true);
                instance.Field<Action>("OnPopupShown")?.Invoke();
                // A callback may already have moved on. Never pass the next reward to
                // the original handler as if it were the one that triggered this hook.
                if (queue.Count == 0 || !ReferenceEquals(queue[0], reward)) return true;
                queue.RemoveAt(0);
                Guard("acknowledging custom reward", () => reward.AckCurrentProgressAndRewardNotices());
                return true;
            }
            finally
            {
                if (showing != null) Guard("closing custom reward", () => showing(false));
            }
        }

        private static void DismissQuestNotices()
        {
            var quest = QuestToast.IsQuestActive() ? QuestToast.GetCurrentToast() : null;
            if (quest != null) quest.CloseQuestToast();

            // Closing the quest can change which replacement reward is on screen.
            var replacement = QuestToast.IsReplacementRewardScrollActive()
                ? QuestToast.GetCurrentReplacementRewardScroll() : null;
            if (replacement != null) replacement.Hide();
        }

        internal static void Register()
        {
            // Finding a game and loading one
            After("popup-login-queue", (i, a, r) =>
            {
                if (a[0] is Network.QueueInfo update) LoginQueue.Instance.Update(i as SplashScreen, update.secondsTilEnd);
            });
            After("popup-matching-shown", (i, a, r) => MatchingGamePopup.For(i as MatchingPopupDisplay).OnShow());
            After("popup-matching-hidden", (i, a, r) => MatchingGamePopup.For(i as MatchingPopupDisplay).OnHide());
            // LoadingPopupDisplay has no Show of its own in the game: its base class's
            After("popup-transition-shown", (i, a, r) =>
            {
                if (i is LoadingPopupDisplay loading)
                {
                    LoadingGamePopup.For(loading).OnShow();
                }
            });
            // How long the game expects the queue to take
            After("popup-queue-time", (i, a, r) =>
            {
                if (i is MatchingQueueTab tab && a[0] is uint least && a[1] is uint most)
                {
                    MatchingGamePopup.OnQueueTime(tab, least, most);
                }
            });
            After("popup-loading-hidden", (i, a, r) => LoadingGamePopup.For(i as LoadingPopupDisplay).OnHide());

            // The fatal error screen, at the end of WaitForUIThenFinishSetup (a coroutine), which
            // shows the screen first
            After("popup-fatal-shown", (i, a, r) => ErrorScreen.Get().ReadScreen());

            // The collection's card back and hero skin previews
            Before("popup-cardback-shown", (i, a) => s_cardBackWasAnimating = i.Field<bool>("m_animating"));
            After("popup-cardback-shown", (i, a, r) =>
            {
                if (!s_cardBackWasAnimating)
                {
                    CardBackInfoPopup.For(i as CardBackInfoManager).ReadCardBackPreview();
                }
            });
            After("popup-cardback-cancel", (i, a, r) => CardBackInfoPopup.For(i as CardBackInfoManager).HideThis());
            Before("popup-cardback-destroy", (i, a) => CardBackInfoPopup.For(i as CardBackInfoManager).HideThis());
            After("popup-heroskin-shown", (i, a, r) => HeroSkinInfoPopup.For(i as BaseHeroSkinInfoManager).ReadHeroSkinPreview());
            Before("popup-heroskin-cancel", (i, a) => HeroSkinInfoPopup.For(i as BaseHeroSkinInfoManager).HideThis());

            // Trial cards: read when the popup's widget is ready (a listener registered here after the one the game's
            // two Init methods register)
            Action<object, object[], object> trialInit = (i, a, r) =>
            {
                if (i is TrialCardPeriodPopup popup)
                {
                    GameUi.Part<Hearthstone.UI.Widget>(popup)?.RegisterReadyListener(_ => Guard("trial popup", () => TrialCardsPopup.For(popup).ReadPopup()));
                }
            };
            After("popup-trial-started", trialInit);
            After("popup-trial-ended", trialInit);
            Before("popup-trial-closed", (i, a) => Ui.HideUI(TrialCardsPopup.For(i as TrialCardPeriodPopup)));

            // The duplicate-card reroll popup
            After("popup-nde-shown", (i, a, r) => RedundantCardPopup.For(i as RedundantNDEPopup).ReadPopup());
            Before("popup-nde-hide", (i, a) => Ui.HideUI(RedundantCardPopup.For(i as RedundantNDEPopup)));

            // Reward chests
            After("popup-chest-quest", (i, a, r) =>
            {
                if (r is bool shown && shown)
                {
                    ChestRewardPopup.For(i as ChestRewardDisplay).Read(a[2] as string, a[3] as string);
                }
            });
            After("popup-chest-brawl", (i, a, r) => ChestRewardPopup.For(i as ChestRewardDisplay).ReadBrawl());
            After("popup-chest-league", (i, a, r) => ChestRewardPopup.For(i as ChestRewardDisplay).ReadPromotion());
            Before("popup-chest-done", (i, a) => Ui.HideUI(ChestRewardPopup.For(i as ChestRewardDisplay)));

            // The summary after opening many packs (PackOpeningDirector.ShowMassPackOpeningSummaryScreen)
            After("popup-pack-summary", (i, a, r) =>
            {
                var summary = i.Field<MassPackOpeningSummary>("m_massPackOpeningSummary");
                if (i.Field<Hearthstone.UI.Widget>("m_massPackOpeningSummaryWidget") != null && summary != null)
                {
                    MassOpenSummaryPopup.For(summary).ReadSummary();
                }
            });

            // Choose a free deck: read once every class button is set up
            After("popup-choose-deck-start", (i, a, r) =>
            {
                if (i is ChooseDeckReward reward)
                {
                    ChooseDeckPopup.For(reward).m_numButtonsLoading = reward.m_classButtonReferences.Length;
                }
            });
            After("popup-choose-deck-button", (i, a, r) =>
            {
                var popup = ChooseDeckPopup.For(i as ChooseDeckReward);
                popup.m_numButtonsLoading--;
                if (popup.m_numButtonsLoading == 0)
                {
                    popup.ReadChoices();
                }
            });

            // The quest toast
            After("popup-quest-toast", (i, a, r) =>
            {
                if (i is QuestToast toast)
                {
                    Ui.OutputNotification(CommonWords.UI_POPUP, true);
                    Ui.OutputNotification(Words.Get(WordKey.TOAST_QUEST_TOAST_TITLE));
                    Ui.OutputNotification(toast.Field<string>("m_toastName"));
                    Ui.OutputNotification(toast.Field<string>("m_toastDescription"));
                }
            });

            // The ranked reward display after a game: read, and a click skips its animation
            After("popup-ranked-reward-shown", (i, a, r) =>
            {
                Ui.Output(EndScreen.Get(), GameStrings.Get("GLUE_RANKED_REWARD_IN_GAME_TITLE"));
                Ui.Output(EndScreen.Get(), GameStrings.Get("GLUE_RANKED_REWARD_IN_GAME_FOOTER"));
            });
            Hooks.Prefix("popup-ranked-reward-click", (i, a) =>
            {
                if (!Ui.IsAccessibilityEnabled())
                {
                    return false;
                }
                Guard("ranked reward click", () => Reflect.Call(i, "SendPlayMakerDeath"));
                return true;
            });
            After("popup-ranked-reward-hide", (i, a, r) =>
            {
                if (i.Field<bool>("m_doPositionForDebugShow"))
                {
                    EndScreen.Get().OnDebugEndGameScreenHide();
                }
            });

            // With accessibility on, Tavern Brawl reward chests (not readable) are acknowledged
            // instead of shown, so an invisible chest can't block the main menu; the rewards are already in the account
            Hooks.Prefix("popup-brawl-rewards", (i, a) =>
            {
                if (!Ui.IsAccessibilityEnabled())
                {
                    return false;
                }
                Guard("tavern brawl rewards", () =>
                {
                    var notices = NetCache.Get()?.GetNetObject<NetCache.NetCacheProfileNotices>();
                    var tbNotice = notices?.Notices?.Find((NetCache.ProfileNotice obj) => obj.Type == NetCache.ProfileNotice.NoticeType.TAVERN_BRAWL_REWARDS);
                    if (tbNotice != null && SceneMgr.Get()?.GetMode() == SceneMgr.Mode.HUB && Network.Get() != null)
                    {
                        Network.Get().AckNotice(tbNotice.NoticeID);
                        Ui.OutputNotification(Text.Get("ACCESSIBILITY_REWRITE_BRAWL_REWARDS_ADDED", "Tavern Brawl rewards have been added to your collection."));
                    }
                });
                return true;
            });

            // Add a friend
            // Banner popups
            After("popup-banner-shown", (i, a, r) => BannerReader.For(i as BannerPopup).ReadPopup(a[0] as string, a[1] as string));
            Before("popup-banner-destroy", (i, a) => Ui.HideUI(BannerReader.For(i as BannerPopup)));

            // The old welcome quests
            After("popup-welcome-quests-shown", (i, a, r) => WelcomeQuestsPopup.For(i as WelcomeQuests).ReadQuests());
            Before("popup-welcome-quests-destroy", (i, a) => Ui.HideUI(WelcomeQuestsPopup.For(i as WelcomeQuests)));
            Before("popup-welcome-quests-reinit", (i, a) => Ui.HideUI(WelcomeQuestsPopup.For(i as WelcomeQuests)));
            Before("popup-welcome-quests-close", (i, a) => Ui.HideUI(WelcomeQuestsPopup.For(i as WelcomeQuests)));

            // Achievements with a custom reward widget are acknowledged and passed over: they can't be read
            Hooks.Prefix("popup-quest-custom-widget", (i, a) =>
            {
                bool skip = false;
                Guard("custom reward widget", () => skip = SkipCustomRewardWidget(i, a));
                return skip;
            });

            // Visual-only start-of-session screens are skipped: the Standard mode tutorial (its option is set, which
            // the game reads), the set rotation intro and the age ratings
            // splash
            // (set when the game first asks about the set rotation intro, once its options are loaded: at mod start
            // they aren't, and setting one then failed and stopped the menus loading)
            Hooks.Prefix("popup-set-rotation-intro", (i, a) =>
            {
                if (!Ui.IsAccessibilityEnabled())
                {
                    return false;
                }
                Guard("standard mode tutorial", MarkStandardTutorialSeen);
                return true;
            });
            Hooks.Prefix("popup-ratings-region", (i, a) => Ui.IsAccessibilityEnabled());

            // Whispers and chat
            After("popup-chat-bubble", (i, a, r) => ReadWhisper(a[0] as BnetWhisper));
            // The quick chat's keyboard handling is off (Enter would open it)
            Hooks.Prefix("popup-chat-gui-input", (i, a) =>
            {
                if (!Ui.IsAccessibilityEnabled())
                {
                    return false;
                }
                // The chat feature is on from the start (the game's field is off until its features load): set the
                // first time this runs, once the chat manager exists
                if (!s_chatEnabled)
                {
                    s_chatEnabled = true;
                    Guard("chat feature", () => i.SetField("m_isChatFeatureEnabled", true));
                }
                return true;
            });
            After("popup-chat-input-shown", (i, a, r) =>
            {
                Ui.OutputNotification(Words.Get(WordKey.UI_SOCIAL_CHAT_TYPE_MESSAGE_PROMPT));
                Ui.AllowTextInput();
            });
            // Tab doesn't cycle recent whisper partners: it's the mod's key for the next available thing
            Hooks.Prefix("popup-chat-preprocess", (i, a) => Ui.IsAccessibilityEnabled());
            // The game queues offline notices without a sound.
            Before("popup-social-toast", (i, a) =>
            {
                var queue = i.Field<System.Collections.IEnumerable>("m_toastQueue");
                if (queue == null)
                {
                    return;
                }
                foreach (var toast in queue)
                {
                    string message = toast.Field<string>("m_message");
                    if (FriendPresence.ShouldRead(message, toast.Field<bool>("m_playSound")))
                    {
                        LogPrivacy.GatherNow();
                        Ui.OutputNotification(message);
                    }
                    break;
                }
            });

            // The guest hero picker (adventures and brawls with guest heroes)
            // InitModeWhenReady (a coroutine) read the picker right after its ShowFirstPage call
            After("popup-guest-heroes-ready", (i, a, r) => GuestHeroScreen.For(i as GuestHeroPickerTrayDisplay).Read());
            Before("popup-guest-heroes-destroy", (i, a) =>
            {
                if (i is GuestHeroPickerTrayDisplay tray)
                {
                    Ui.HideUI(GuestHeroScreen.For(tray));
                }
            });
            // AbsDeckPickerTrayDisplay.SelectHero, for a newly chosen hero: the deck
            // picker's (choosing a class for a new deck) and the guest hero picker's
            Before("popup-hero-selected", (i, a) => s_heroWillBeChosen = !ReferenceEquals(a[0], i.Field<HeroPickerButton>("m_selectedHeroButton")) || (bool)UniversalInputManager.UsePhoneUI);
            After("popup-hero-selected", (i, a, r) =>
            {
                if (!s_heroWillBeChosen)
                {
                    return;
                }
                if (i is DeckPickerTrayDisplay)
                {
                    DeckPickerScreen.Get().OnChosenHero();
                }
                else if (i is GuestHeroPickerTrayDisplay tray)
                {
                    GuestHeroScreen.For(tray).OnChosenHero();
                }
            });

            // In a match: where a dropped minion or location lands. The game works the slot out from the mouse
            // (InputManager.PlayZoneSlotMousedOver); while the player is placing a card with the keyboard, the slot
            // they chose is given to it instead, so the card lands exactly where it was announced
            Hooks.Prefix("match-drop-slot", (i, a) =>
            {
                if (!MatchHooks.Active || !Hooks.CanSupplyResults)
                {
                    return false;
                }
                int? slot = null;
                Guard("drop slot", () =>
                {
                    var zone = a[0] as ZonePlay;
                    var card = a[1] as Card;
                    slot = DropHooks.ChosenSlot(zone, card) ?? MatchPlay.Get()?.ChosenSummonSlot(zone, card);
                });
                return slot.HasValue && Hooks.SkipWith(slot.Value);
            });

            // In a match: Joust reveals (spoken and added to the history)
            After("match-joust-shown", (i, a, r) =>
            {
                var card = a[0]?.Field<Card>("m_card");
                var entity = card?.GetEntity();
                if (entity == null)
                {
                    return;
                }
                if (entity.IsControlledByFriendlySidePlayer())
                {
                    JoustSpeech(Words.Format(WordKey.GAMEPLAY_JOUST_PLAYER_REVEALED_CARD, entity.GetDefCost(), entity.GetName()));
                }
                else if (entity.GetCardType() != TAG_CARDTYPE.INVALID)
                {
                    // Some cards reuse the Joust mechanic even though they're not really Jousts
                    JoustSpeech(Words.Format(WordKey.GAMEPLAY_JOUST_OPPONENT_REVEALED_CARD, entity.GetDefCost(), entity.GetName()));
                }
            });
            After("match-joust-none", (i, a, r) =>
            {
                if (a[0] is Player player)
                {
                    JoustSpeech(Words.Get(player.IsFriendlySide() ? WordKey.GAMEPLAY_JOUST_PLAYER_NO_VALID_CARDS : WordKey.GAMEPLAY_JOUST_OPPONENT_NO_VALID_CARDS));
                }
            });
            // The mulligan timer: the remaining seconds as it counts down
            After("match-mulligan-timer", (i, a, r) =>
            {
                if (!ReferenceEquals(i, s_mulliganTimer))
                {
                    // A new timer starts counting from nothing
                    s_mulliganTimer = i as MulliganTimer;
                    s_mulliganSeconds = 0;
                }
                if (MatchGame.SecondsLeft(s_mulliganTimer) is int seconds && seconds != s_mulliganSeconds)
                {
                    GameUi.OutputTimerIfNecessary(seconds, s_mulliganSeconds);
                    s_mulliganSeconds = seconds;
                }
            });
            // Starship launches
            After("match-starship-shown", (i, a, r) => StarshipPopup.For(i as StarshipHUDManager).Read());
            Before("match-starship-hide", (i, a) =>
            {
                if (i.Field<Spell>("m_OpenCloseHudSpell") != null)
                {
                    StarshipPopup.For(i as StarshipHUDManager).OnClosing();
                }
            });
            After("match-starship-closed", (i, a, r) =>
            {
                if (a[1] is SpellStateType state && state == SpellStateType.DEATH)
                {
                    Ui.HideUI(StarshipPopup.For(i as StarshipHUDManager));
                }
            });
            // The Puzzle Lab: a puzzle's opening panel, which waits for its Confirm button
            After("match-puzzle-words", (i, a, r) => PuzzleIntroPopup.Get().OnWords(i as PuzzleProgressUI, a[0] as string, a[1] as string));
            After("match-puzzle-intro", (i, a, r) => PuzzleIntroPopup.Get().OnShown(i as PuzzleProgressUI, (int)a[0], (int)a[1]));
            // Bob's tavern in an adventure: its message, unless you've had it already
            After("match-tavern-intro", (i, a, r) =>
            {
                if (a[2] is bool skip && !skip)
                {
                    TavernIntroPopup.Get().OnComing(i as InfoPopupMulliganIntro);
                }
            });
            // Assembling a card from halves
            After("match-assemble-shown", (i, a, r) => AssemblePopup.For(i as AssembleUIManager).OnChoicesShown());
            Before("match-assemble-outro", (i, a) => Ui.HideUI(AssemblePopup.For(i as AssembleUIManager)));
            After("match-assemble-hidden", (i, a, r) => Ui.HideUI(AssemblePopup.For(i as AssembleUIManager)));
            // First: Cleanup clears the game's instance
            Before("match-assemble-cleanup", (i, a) =>
            {
                var instance = AssembleUIManager.Get();
                if (instance != null)
                {
                    Ui.HideUI(AssemblePopup.For(instance));
                }
            });

            // Loaner decks
            After("popup-loaner-expired", (i, a, r) =>
            {
                if (FreeDeckMgr.Get() != null)
                {
                    LoanerDecksScreen.Get().Attach(i as LoanerDeckDisplay).Read();
                }
            });
        }
    }
}
