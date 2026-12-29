using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using static HearthstoneAccess.Hooks;

namespace HearthstoneAccess
{
    // What happens in a match, told to the match screens (Mod/Match, Mod/Battlegrounds, Mod/Mercenaries): the match-*
    // hooks in hooks.txt. The mulligan's dealing sequence, inside a coroutine in the game, is detected from the game's
    // state each frame instead.
    internal static class MatchHooks
    {
        private static bool s_ready;

        // True while a match (or its end screen) is the screen
        internal static bool Active => s_ready && (Ui.CurrentScreen is MatchPlay || Ui.CurrentScreen is EndScreen);

        internal static bool Ready => s_ready;

        // True while there's a screen or a popup (a match or a menu)
        internal static bool HasScreen => s_ready && (Ui.CurrentScreen != null || Ui.HasFocusedUI);

        // Every hook the match screens need. If a game update took one away, the simple match screen
        // (Screens/MatchScreen) is used instead.
        internal static readonly string[] Required =
        {
            "match-create-task", "match-task-start-realtime", "match-task-start", "match-task-start-concede",
            "match-tasklist-ended", "match-remove-queued", "match-can-process", "match-create-game",
            "match-score-screen", "match-gameplay-start", "match-two-scoops", "match-wait-opponent-mulligan",
            "match-end-mulligan", "match-coin-card", "match-show-choices", "match-custom-choice-reveal",
            "match-sub-options", "match-toggle-choices", "match-show-big-card", "match-played-big-card",
            "match-triggered-big-card",
            "match-show-emotes", "match-enemy-emote", "match-pending-choice-target", "match-turn-timer",
            "match-attack-sources", "match-launch-attack", "match-hide-entity", "match-end-screen", "match-two-scoop",
        };

        internal static bool AllInstalled(out string missing)
        {
            return Hooks.AllInstalled(Required, out missing);
        }

        private sealed class Box<T> { public T Value; }

        private static readonly ConditionalWeakTable<PowerTask, PowerTaskList> s_taskOwners = new ConditionalWeakTable<PowerTask, PowerTaskList>();
        private static readonly ConditionalWeakTable<PowerTaskList, Box<bool>> s_started = new ConditionalWeakTable<PowerTaskList, Box<bool>>();
        private static readonly ConditionalWeakTable<AttackSpellController, AttackNarration> s_attacks = new ConditionalWeakTable<AttackSpellController, AttackNarration>();
        private static readonly ConditionalWeakTable<TurnTimer, Box<int>> s_timerSeconds = new ConditionalWeakTable<TurnTimer, Box<int>>();
        private static PowerTaskList s_runningTaskList; // the one whose tasks are running for real (RunTask)
        private static PowerTaskList s_endingTaskList;
        private static bool s_twoScoopsWereDisplayed;
        private static bool s_choicesWereShown;
        private static ChoiceCardMgr.ChoiceState s_lastOpponentChoice;

        internal static void Initialize(GameObject root)
        {
            try
            {
                Ui.Initialize(root);
                ModLog.Info("speech queue and simulated mouse ready (inputs: " + Pointer.Install(root) + ")");
                Register();
                MenuHooks.RegisterKeyboard();
                s_ready = true;
            }
            catch (Exception e)
            {
                ModLog.Error("starting the screens failed: " + e);
            }
        }

        private static bool InGame => s_ready && GameState.Get() != null;

        private static void StartTaskList(PowerTask task)
        {
            if (!InGame || task == null || !s_taskOwners.TryGetValue(task, out var list))
            {
                return;
            }
            if (s_started.TryGetValue(list, out var started) && started.Value)
            {
                return;
            }
            s_started.Remove(list);
            s_started.Add(list, new Box<bool> { Value = true });
            Guard("task list start", () => TaskListNarration.Get().OnPowerTaskListStart(list));
        }

        // A task runs for real (PowerTask.DoTask), as the game gets to its list. Each one is also done once ahead of
        // time, as the list arrives from the server (DoRealTimeTask), and a whole Mercenaries round arrives at once.
        private static void RunTask(PowerTask task)
        {
            StartTaskList(task);
            if (!InGame || task == null || !s_taskOwners.TryGetValue(task, out var list) || list == s_runningTaskList)
            {
                return;
            }
            s_runningTaskList = list;
            Guard("task list runs", () => TaskListNarration.Get().OnPowerTaskListRuns(list));
        }

        private static void Register()
        {
            // Power task lists: start (the first task of a list starts) and end (just before the game removes the
            // entities queued for removal)
            Hooks.Postfix("match-create-task", (instance, args, result) =>
            {
                if (result is PowerTask task && instance is PowerTaskList list)
                {
                    s_taskOwners.Remove(task);
                    s_taskOwners.Add(task, list);
                }
            });
            Hooks.Prefix("match-task-start-realtime", (instance, args) => { StartTaskList(instance as PowerTask); return false; });
            Hooks.Prefix("match-task-start", (instance, args) => { RunTask(instance as PowerTask); return false; });
            Hooks.Prefix("match-task-start-concede", (instance, args) => { StartTaskList(instance as PowerTask); return false; });
            Hooks.Prefix("match-tasklist-ended", (instance, args) => { s_endingTaskList = args[0] as PowerTaskList; return false; });
            Hooks.Prefix("match-remove-queued", (instance, args) =>
            {
                var list = s_endingTaskList;
                s_endingTaskList = null;
                s_runningTaskList = null;
                if (list != null && InGame)
                {
                    Guard("task list end", () => list.RunWhenEnded());
                }
                return false;
            });

            // The game waits while the old narration is still speaking (game speed)
            Hooks.Prefix("match-can-process", (instance, args) =>
                Active && TaskListNarration.Get().IsBusy());
            Hooks.Prefix("match-create-game", (instance, args) =>
            {
                // Entity ids start again in every game
                BigCards.Forget();
                if (s_ready && MatchAllowed)
                {
                    Guard("game start", () => TaskListNarration.Get().OnGameStart());
                }
                return false;
            });
            // The score screens of some modes aren't read: skipped
            Hooks.Prefix("match-score-screen", (instance, args) => Active);

            Hooks.Prefix("match-gameplay-start", (instance, args) =>
            {
                if (s_ready && MatchAllowed)
                {
                    Guard("gameplay start", () =>
                    {
                        ResetMulligan();
                        MatchPlay.Get().OnGameplayScreenStart();
                    });
                }
                return false;
            });

            Hooks.Prefix("match-two-scoops", (instance, args) =>
            {
                s_twoScoopsWereDisplayed = instance.Field<bool>("m_twoScoopsDisplayed");
                return false;
            });
            Hooks.Postfix("match-two-scoops", (instance, args, result) =>
            {
                if (Active && !s_twoScoopsWereDisplayed && instance.Field<TurnStartIndicator>("m_turnStartInstance") != null)
                {
                    Guard("turn start", () => MatchPlay.Get().OnTurnStart());
                }
            });

            // Said when the game starts the coroutine (it makes it twice)
            DetailHooks.AtCoroutineStart("match-wait-opponent-mulligan", typeof(MulliganManager), "WaitForOpponentToFinishMulligan", (instance, args) =>
            {
                if (Active) Guard("waiting for mulligan", () => MatchPlay.Get().WaitingForOpponentToFinishMulligan());
            });
            Hooks.Prefix("match-end-mulligan", (instance, args) =>
            {
                if (Active) Guard("end mulligan", () => MatchPlay.Get().EndMulligan());
                return false;
            });
            Hooks.Prefix("match-coin-card", (instance, args) =>
            {
                if (Active) Guard("coin card", () => MatchPlay.Get().OnCoinCard());
                return false;
            });

            // Choices (Discover, Choose One, sub-options)
            ChoiceBanner.Register();
            Hooks.Postfix("match-show-choices", (instance, args, result) =>
            {
                if (Active && args[1] is bool friendly && friendly && args[0] is ChoiceCardMgr.ChoiceState state)
                {
                    Guard("choices", () => OnChoice((ChoiceCardMgr)instance, state));
                }
                else if (Active) Guard("opposing choices", () => OnOpponentChoice((ChoiceCardMgr)instance, args[0] as ChoiceCardMgr.ChoiceState));
            });
            Hooks.Postfix("match-custom-choice-reveal", (instance, args, result) =>
            {
                if (Active && args[1] is ChoiceCardMgr.ChoiceState state && state.m_isFriendly)
                {
                    Guard("custom choices", () => OnChoice((ChoiceCardMgr)instance, state));
                }
                else if (Active) Guard("opposing custom choices", () => OnOpponentChoice((ChoiceCardMgr)instance, args[1] as ChoiceCardMgr.ChoiceState));
            });
            Hooks.Postfix("match-sub-options", (instance, args, result) =>
            {
                if (Active && result is bool shown && shown && args[1] is ChoiceCardMgr.ChoiceState state && state.m_isFriendly)
                {
                    var subState = instance.Field<object>("m_subOptionState");
                    var cards = subState.Field<List<Card>>("m_cards");
                    if (cards != null)
                    {
                        Guard("sub-options", () => MatchPlay.Get().OnSubOption(cards));
                    }
                }
            });
            Hooks.Prefix("match-toggle-choices", (instance, args) =>
            {
                s_choicesWereShown = instance.Field<bool>("m_friendlyChoicesShown");
                return false;
            });
            Hooks.Postfix("match-toggle-choices", (instance, args, result) =>
            {
                if (Active && s_choicesWereShown && !instance.Field<bool>("m_friendlyChoicesShown"))
                {
                    Guard("choices hidden", () => MatchPlay.Get().OnChoicesHidden());
                }
            });

            // Big cards (what was played or triggered), with the task list that caused them
            Hooks.Prefix("match-played-big-card", (instance, args) =>
            {
                BigCards.Remember(args[0] as Entity, BigCards.CurrentTaskList());
                return false;
            });
            Hooks.Prefix("match-triggered-big-card", (instance, args) =>
            {
                BigCards.Remember(args[0] as Entity, BigCards.CurrentTaskList());
                return false;
            });
            Hooks.Postfix("match-show-big-card", (instance, args, result) =>
            {
                var card = instance as HistoryCard;
                if (Active && card != null && card.GetEntity() != null)
                {
                    Guard("big card", () => MatchPlay.Get().OnShowBigCard(card));
                }
            });

            Hooks.Postfix("match-show-emotes", (instance, args, result) =>
            {
                if (Active) Guard("emotes", () => MatchPlay.Get().OnEmotesShown(instance.Field<List<EmoteOption>>("m_availableEmotes")));
            });
            Hooks.Postfix("match-enemy-emote", (instance, args, result) =>
            {
                if (Active) Guard("enemy emotes", () => MatchPlay.Get().OnEnemyEmotesShown((EnemyEmoteHandler)instance));
            });
            // The mulligan's coin lands: whether you go first
            Hooks.Postfix("match-coin", (instance, args, result) =>
            {
                if (Active) Guard("coin result", () => MatchPlay.Get().OnCoinResult((bool)args[0]));
            });
            Hooks.Postfix("match-pending-choice-target", (instance, args, result) =>
            {
                if (Active) Guard("choice target", () => MatchPlay.Get().ForceAnnounceChooseTarget());
            });

            // The turn timer's "10 seconds remaining"
            Hooks.Postfix("match-turn-timer", (instance, args, result) =>
            {
                var timer = instance as TurnTimer;
                if (!Active || timer == null)
                {
                    return;
                }
                if (!s_timerSeconds.TryGetValue(timer, out var prev))
                {
                    prev = new Box<int>();
                    s_timerSeconds.Add(timer, prev);
                }
                int cur = Mathf.RoundToInt(timer.ComputeCountdownRemainingSec());
                GameUi.OutputTimerIfNecessary(cur, prev.Value);
                prev.Value = cur;
            });

            // Attacks
            Hooks.Postfix("match-attack-sources", (instance, args, result) =>
            {
                if (instance is AttackSpellController controller && args[0] is PowerTaskList list)
                {
                    s_attacks.Remove(controller);
                    s_attacks.Add(controller, new AttackNarration(list));
                }
            });
            Hooks.Prefix("match-launch-attack", (instance, args) =>
            {
                if (Active && instance is AttackSpellController controller && s_attacks.TryGetValue(controller, out var acc))
                {
                    Guard("attack", () => acc.OnLaunchAttack());
                }
                return false;
            });

            // The end of the game (Enter continues)
            Hooks.Prefix("match-end-screen", (instance, args) =>
            {
                if (Active) Guard("end screen", () => EndScreen.Get().OnShow());
                return false;
            });
            Hooks.Postfix("match-end-screen", (instance, args, result) =>
            {
                if (Active) Guard("end screen shown", () => EndScreen.Get().OnShown(instance.Field<PegUIElement>("m_hitbox")));
            });
            Hooks.Postfix("match-two-scoop", (instance, args, result) =>
            {
                // Only when no XP bar animates (EndScreenHooks decides when its hooks are there)
                // (not on the Lich King's victory screens, where Enter works only later: IccFinale says it then)
                if (Active && !IccFinale.WaitsForLines(EndGameScreen.Get())
                    && (TwoScoopSpeaks == null || (instance is EndGameTwoScoop twoScoop && !(args.Length > 0 && args[0] is bool showXpBar && !showXpBar) && TwoScoopSpeaks(twoScoop))))
                {
                    Guard("two scoop", () => Ui.Output(EndScreen.Get(), Sayings.PRESS_ENTER_TO_CONTINUE));
                }
            });

            Hooks.Prefix("match-hide-entity", (instance, args) =>
            {
                if (instance is Entity entity)
                {
                    SpokenCopy.RememberBeforeHide(entity);
                }
                return false;
            });
        }

        // Both hooks can describe the same group of card backs. Announce its size once.
        private static void OnOpponentChoice(ChoiceCardMgr choices, ChoiceCardMgr.ChoiceState choice)
        {
            if (choice == null || choice.m_isFriendly || choice == s_lastOpponentChoice || !(choice.m_cards?.Count > 0) ||
                MatchGame.IsPlayingBattlegrounds() || IsMercenaries() || !(Ui.CurrentScreen is MatchPlay)) return;
            var opponent = GameState.Get()?.GetOpposingSidePlayer();
            if (opponent == null || choices.GetChoiceStateForPlayer(opponent.GetPlayerId()) != choice) return;
            s_lastOpponentChoice = choice;
            Ui.Output(null, MatchCues.Choosing(choice.m_cards.Count));
        }

        private static void OnChoice(ChoiceCardMgr choices, ChoiceCardMgr.ChoiceState state)
        {
            var question = state.m_isMagicItemDiscover ? Words.Get(WordKey.BATTLEGROUNDS_GAMEPLAY_BUY_TRINKET)
                : ChoiceBanner.Headline(choices.Field<Banner>("m_choiceBanner"), state.m_sourceEntityId);
            MatchPlay.Get().OnChoice(state.m_cards, question);
        }

        // Set by EndScreenHooks when its XP bar hooks are installed
        internal static Func<EndGameTwoScoop, bool> TwoScoopSpeaks;

        // What's being said about an attack (Battlegrounds finishers)
        internal static AttackNarration AttackFor(AttackSpellController controller) => controller != null && s_attacks.TryGetValue(controller, out var attack) ? attack : null;

        // Not in Mercenaries when its support is turned off
        internal static bool MatchAllowed => !IsMercenaries() || MercenariesWords.IsSupportEnabled();

        internal static bool IsMercenaries()
        {
            var mgr = GameMgr.Get();
            return mgr != null && mgr.IsMercenaries();
        }

        // ---------- the mulligan's dealing sequence (inside a coroutine in the game, so watched each frame) ----------

        private static bool s_sentStartingHand, s_sentChoiceStart;

        private static void ResetMulligan()
        {
            s_lastOpponentChoice = null;
            s_sentStartingHand = s_sentChoiceStart = false;
        }

        private static void WatchMulligan()
        {
            var mm = MulliganManager.Get();
            if (mm == null || !mm.IsMulliganActive())
            {
                return;
            }
            var cards = mm.Field<List<Card>>("m_startingCards");
            if (cards == null || cards.Count == 0)
            {
                return;
            }
            var gameplay = MatchPlay.Get();
            // Battlegrounds' hero lobby (ShowMultiplayerWaitingArea, a coroutine): the waiting area is announced
            // when the game starts waiting for the player's choice; the normal mulligan steps don't happen there
            if (GameState.Get().GetBooleanGameOption(GameEntityOption.MULLIGAN_HAS_HERO_LOBBY))
            {
                if (!s_sentChoiceStart && mm.Field<bool>("m_waitingForUserInput") && !mm.Field<bool>("skipCardChoosing") && !NotificationManager.Get().IsQuotePlaying)
                {
                    s_sentChoiceStart = true;
                    var entity = GameState.Get().GetGameEntity();
                    var lobbyButton = mm.Field<NormalButton>("mulliganButton");
                    Guard("hero lobby", () => gameplay.OnEnterMultiplayerWaitingArea(cards, entity.GetMulliganBannerText(), entity.GetMulliganBannerSubtitleText(), lobbyButton));
                }
                return;
            }
            if (!s_sentStartingHand)
            {
                s_sentStartingHand = true;
                Guard("starting hand", () => gameplay.OnStartingHand(cards));
            }
            if (!s_sentChoiceStart && mm.Field<bool>("m_waitingForUserInput"))
            {
                s_sentChoiceStart = true;
                var button = mm.Field<NormalButton>("mulliganButton");
                Guard("mulligan choice", () => gameplay.OnMulliganChoiceStart(cards, button));
            }
        }

        // Every frame: the mulligan's and the menus' watches, and the keys when the game file has no keyboard hook
        // (otherwise they're handled inside the game's own input update, MenuHooks.OnUpdateInput)
        internal static void Frame()
        {
            if (!s_ready)
            {
                return;
            }
            TimewarpAudio.Frame();
            if (Active)
            {
                Guard("mulligan watch", WatchMulligan);
                Guard("opponent mulligan", OpponentMulligan.Frame);
                Guard("frozen throne finale", IccFinale.Frame);
                Guard("tavern message", TavernIntroPopup.Get().Frame);
            }
            MenuHooks.Frame();
            Guard("missed speech", Ui.SayMissedOnReturn);
            if (Ui.HasKeys && !Hooks.IsInstalled("keyboard"))
            {
                Guard("input", Ui.HandleKeyboardInput);
            }
        }

        internal static void Leave()
        {
            if (Ui.CurrentScreen != null)
            {
                Ui.ClearScreen(Ui.CurrentScreen);
            }
        }
    }
}
