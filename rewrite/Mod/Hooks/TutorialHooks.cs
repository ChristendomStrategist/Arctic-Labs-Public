using System;
using System.Collections;
using Game.Missions;
using HearthstoneAccess.Core;
using static HearthstoneAccess.Hooks;

namespace HearthstoneAccess
{
    // The tutorial (the three new-player fights, the screen between them and the welcome at login), driven by the tut-*
    // hooks in Tutorial_Fight_001/002/003, Login and TutorialProgressScreen. The spoken walkthrough is in
    // Screens/Tutorial/TutorialFights and runs at the end of the game's own turn, mission event and played-card
    // scripts. Each hook is optional.
    internal static class TutorialHooks
    {
        private static bool Is<T>(object instance) => instance != null && instance.GetType() == typeof(T);

        // Login.ChangeMode_Tutorial is running again after the "Game loaded" Enter (tut-login-tutorial)
        private static bool s_tutorialLoginConfirmed;

        // Played cards in the first and third fights: waits for the card to be known and its sound to finish before
        // speaking
        private static IEnumerator AfterCardSound(object game, Entity entity, Func<Entity, IEnumerator> next)
        {
            while (entity.GetCardType() == TAG_CARDTYPE.INVALID)
            {
                yield return null;
            }
            if (Reflect.Call(game, "WaitForEntitySoundToFinish", entity) is IEnumerator sound)
            {
                yield return sound;
            }
            var sequence = next(entity);
            if (sequence != null)
            {
                yield return sequence;
            }
        }

        internal static void Register()
        {
            // The game reuses this widget each time Skip is chosen. It can also be answered with the mouse.
            After("tut-skip-shown", (i, a, r) =>
            {
                if (Ui.IsAccessibilityEnabled() && i is SkipTutorialConfirmationPopup popup)
                {
                    TutorialSkipPopup.Show(popup);
                }
            });
            After("tut-skip-response", (i, a, r) =>
            {
                if (r is Hearthstone.UI.WidgetEventListenerResponse response && response.Consumed)
                {
                    TutorialSkipPopup.Answered(i);
                    if (a[0] as string == TutorialSkipPopup.ConfirmEvent) TutorialFights.FinishGarroshIntro();
                }
            });

            // ---------- The first fight ----------
            DetailHooks.WrapCoroutine("tut-f1-turn", typeof(Tutorial_Fight_001), "HandleStartOfTurnWithTiming", null,
                (i, a) => Ui.ResetHelpSpeech(),
                (i, a) => TutorialFights.Fight1StartOfTurn((int)a[0]), null);
            DetailHooks.WrapCoroutine("tut-f1-event", typeof(Tutorial_Fight_001), "HandleMissionEventWithTiming", null, null, (i, a) =>
            {
                // Its visual popup is left out (tut-f1-show-notification): the text is spoken instead
                if ((int)a[0] == 652)
                {
                    TutorialFights.Speak(GameStrings.Get("TUTR_HELPER_Fight_01_MinionsDestroyed"));
                }
                return null;
            }, null);
            // No pointer popups in this fight: the walkthrough says what matters
            Hooks.Prefix("tut-f1-show-notification", (i, a) => Ui.IsAccessibilityEnabled());
            After("tut-f1-minion-played", (i, a, r) => TutorialFights.m_waitingForMinionSummoned = false);
            After("tut-f1-attacked", (i, a, r) => TutorialFights.m_waitingForOpponentHeroAttacked = false);
            After("tut-f1-mulligan", (i, a, r) => MatchPlay.Get().DisableManaCounters());
            After("tut-f1-end-turn", (i, a, r) =>
            {
                if (r is bool ended && ended)
                {
                    Ui.ResetHelpSpeech();
                }
            });
            After("tut-minion-died", (i, a, r) =>
            {
                if (Is<Tutorial_Fight_001>(i))
                {
                    TutorialFights.m_waitingForMinionKilled = false;
                }
            });
            // Played cards in the first and third fights (the game's own response, from Tutorial_MissionEntity, runs
            // first)
            DetailHooks.WrapCoroutine("tut-card-played", typeof(Tutorial_MissionEntity), "RespondToPlayedCardWithTiming",
                (i, a) => Is<Tutorial_Fight_001>(i) || Is<Tutorial_Fight_003>(i), null, (i, a) =>
                {
                    var entity = a[0] as Entity;
                    if (entity == null)
                    {
                        return null;
                    }
                    return Is<Tutorial_Fight_001>(i)
                        ? AfterCardSound(i, entity, TutorialFights.Fight1CardPlayed)
                        : AfterCardSound(i, entity, TutorialFights.Fight3CardPlayed);
                }, null);

            // ---------- The second fight ----------
            DetailHooks.WrapCoroutine("tut-f2-turn", typeof(Tutorial_Fight_002), "HandleStartOfTurnWithTiming", null, null, (i, a) =>
            {
                if ((int)a[0] == 1)
                {
                    TutorialFights.Fight2SeeMana();
                }
                return null;
            }, null);
            DetailHooks.WrapCoroutine("tut-f2-event", typeof(Tutorial_Fight_002), "HandleMissionEventWithTiming", null, null, (i, a) =>
            {
                if ((int)a[0] == 651)
                {
                    TutorialFights.Fight2HeroPower();
                }
                return null;
            }, null);
            // The hero power popup is left out: the walkthrough says it instead
            Hooks.Prefix("tut-f2-show-notification", (i, a) => Ui.IsAccessibilityEnabled() && a[2] as string == "TUTR_HELPER_Fight_01_HeroPower");
            DetailHooks.WrapCoroutine("tut-f2-card-played", typeof(Tutorial_Fight_002), "RespondToPlayedCardWithTiming", null, null,
                (i, a) => a[0] is Entity entity ? TutorialFights.Fight2CardPlayed(entity) : null, null);
            // The start of each tutorial game: the second fight begins with a spoken introduction
            After("tut-mulligan", (i, a, r) =>
            {
                if (i is Tutorial_MissionEntity)
                {
                    if (!Is<Tutorial_Fight_001>(i))
                    {
                        TutorialFights.Reset();
                    }
                    if (Is<Tutorial_Fight_002>(i))
                    {
                        Gameplay.Get()?.StartCoroutine(TutorialFights.DoGarroshIntro());
                    }
                }
            });
            Hooks.Prefix("tut-f1-mulligan", (i, a) =>
            {
                Guard("first fight start", TutorialFights.Reset);
                return false;
            });

            // ---------- The third fight ----------
            After("tut-f3-create", (i, a, r) => MatchPlay.Get().DisableCorpseCounters());

            // ---------- Login and the screen between fights ----------
            Hooks.Prefix("tut-login-tutorial", (i, a) =>
            {
                if (!Ui.IsAccessibilityEnabled())
                {
                    return false;
                }
                bool skip = false;
                Guard("login tutorial", () =>
                {
                    // Before going to the tutorial at all: says the game has loaded and waits for Enter (the game's
                    // only call to ChangeMode_Tutorial, so it's called again after Enter)
                    if (!s_tutorialLoginConfirmed)
                    {
                        Ui.Output(null, CommonWords.GLOBAL_GAME_LOADED);
                        Ui.Output(null, Sayings.PRESS_ENTER_TO_START);
                        Ui.WaitForForcedKey(KeyBinding.CONFIRM, () =>
                        {
                            s_tutorialLoginConfirmed = true;
                            Guard("login tutorial after Enter", () => Reflect.Call(i, "ChangeMode_Tutorial"));
                            s_tutorialLoginConfirmed = false;
                        });
                        skip = true;
                        return;
                    }
                    if (i.Field<int>("m_nextMissionId") == 5287)
                    {
                        // The very first fight: welcomes the player and waits for Enter
                        Ui.Output(null, Words.Get(WordKey.WELCOME_TO_HEARTHSTONE));
                        Ui.Output(null, Words.Get(WordKey.NEW_TUTORIAL_NARRATOR_INTRO));
                        Ui.Output(null, Words.Format(WordKey.TUTORIAL_NARRATOR_HELP_KEYS, KeyBinding.HELP));
                        Ui.Output(null, Words.Get(WordKey.NEW_TUTORIAL_REXXAR_START));
                        Ui.Output(null, Words.Format(WordKey.PRESS_KEY_TO_START, KeyBinding.CONFIRM));
                        Ui.WaitForForcedKey(KeyBinding.CONFIRM, () => Reflect.Call(i, "StartTutorial"));
                        skip = true;
                    }
                    else
                    {
                        Ui.Output(null, Words.Get(WordKey.TUTORIAL_WELCOME_BACK));
                    }
                });
                return skip;
            });
            Hooks.Prefix("tut-login-start", (i, a) =>
            {
                Guard("tutorial start", () => TutorialScreen.Get().OnStartTutorial());
                return false;
            });
            RegisterBattlegrounds();
            After("tut-progress", (i, a, r) =>
            {
                var progress = NetCache.Get()?.GetNetObject<NetCache.NetCacheProfileProgress>()?.CampaignProgress;
                if (progress.HasValue)
                {
                    TutorialScreen.Get().OnUpdateProgress(progress.Value);
                }
            });
        }

        internal static void RegisterBattlegrounds()
        {
            // The tutorial's dialogs (buying and selling, combat)
            After("bgt-dialog", (i, a, r) => BattlegroundsTutorial.OnDialog(r as TutorialNotification, a[1] as string, a[2] as string));
            // Its mission events: freezing (at the start of event 3) and, after a combat, the time help
            Hooks.Prefix("bgt-mission", (i, a) =>
            {
                Guard("battlegrounds tutorial event", () =>
                {
                    if (MatchHooks.Active && a[0] is int missionEvent && missionEvent == 70)
                    {
                        BattlegroundsTutorial.SayTimeHelp();
                    }
                });
                return false;
            });
        }

        // The first fight's pointer popups are left out: their texts aren't read either
        internal static bool SilencesPopups => GameState.Get()?.GetGameEntity() is Tutorial_Fight_001;
    }
}
