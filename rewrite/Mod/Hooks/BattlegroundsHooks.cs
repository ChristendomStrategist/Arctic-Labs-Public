using System.Collections.Generic;
using Blizzard.GameService.SDK.Client.Integration;
using HearthstoneAccess.Core;
using static HearthstoneAccess.Hooks;

namespace HearthstoneAccess
{
    // The Battlegrounds lobby and party (the bg-* hooks, in BaconScene, BaconDisplay and BaconParty) and what happens
    // in a game (bgm-*). They're optional: one a game update breaks only loses that action.
    internal static class BattlegroundsHooks
    {
        private static bool s_listening;

        private static void Listen()
        {
            if (s_listening || BaconLobbyMgr.Get() == null || GameMgr.Get() == null)
            {
                return;
            }
            s_listening = true;
            BaconLobbyMgr.Get().AddBattlegroundsGameModeChangedListener((mode, showParty, data) => Guard("game mode changed", () => BattlegroundsScreen.Get().OnGameModeChanged()));
            GameMgr.Get().RegisterFindGameEvent((evt, data) =>
            {
                if (evt.m_state == FindGameState.CLIENT_STARTED)
                {
                    Guard("find game", PartyPopup.Get().OnGameSearchStarted);
                }
                return false;
            });
        }

        // Use the match mode shown on the results banner, even if a different lobby is selected.
        internal static void ReadRatingChange(int ratingChange, int newRating)
        {
            var game = GameMgr.Get();
            var mode = game != null && game.IsBattlegrounds() ? BattlegroundsScreen.RatingMode(game.IsBattlegroundDuoGame()) : null;

            // A player can silence the change or the total independently. Label the first audible line once.
            void Say(string line)
            {
                if (string.IsNullOrWhiteSpace(line)) return;
                Ui.Output(EndScreen.Get(), string.IsNullOrWhiteSpace(mode) ? line : SpokenText.CombineWordsWithColon(mode, line));
                mode = null;
            }

            if (ratingChange > 0)
            {
                Say(Words.Format(WordKey.UI_BATTLEGROUNDS_RATING_CHANGE_INCREASED, ratingChange));
            }
            else if (ratingChange < 0)
            {
                Say(Words.Format(WordKey.UI_BATTLEGROUNDS_RATING_CHANGE_DECREASED, -(long)ratingChange));
            }
            Say(Words.Format(ratingChange == 0 ? WordKey.UI_BATTLEGROUNDS_RATING_NO_CHANGE : WordKey.UI_BATTLEGROUNDS_RATING_CHANGE_NEW_RATING, newRating));
        }

        internal static void Register()
        {
            // BaconScene.NotifySceneLoadedWhenReady (a coroutine) read the lobby after the base class's, which ends
            // with SceneMgr.NotifySceneLoaded
            After("bg-scene-loaded", (i, a, r) =>
            {
                if (SceneMgr.Get()?.GetScene() is BaconScene scene)
                {
                    Listen();
                    BattlegroundsScreen.Get().Attach(scene).ReadScreen();
                }
            });
            After("bg-party-changed", (i, a, r) =>
            {
                PartyPopup.Get().Attach(i as BaconParty);
                var what = (PartyManager.PartyInviteEvent)a[0];
                if (what == PartyManager.PartyInviteEvent.I_CREATED_PARTY)
                {
                    PartyInvites.OnPartyMade();
                }
                PartyNews.Announce(what, a[1] as BnetGameAccountId);
                PartyTeams.OnShown(i as BaconParty);
            });
            Before("bg-party-listed", (i, a) => PartyTeams.OnListing(true));
            After("bg-party-listed", (i, a, r) => PartyTeams.OnListing(false));
            Before("bg-party-refresh", (i, a) => PartyTeams.BeforeShown(i as BaconParty));
            After("bg-party-refresh", (i, a, r) =>
            {
                PartyPopup.Get().Attach(i as BaconParty).UpdateMembers();
                PartyTeams.OnShown(i as BaconParty);
            });
            Before("party-invite-received", (i, a) =>
            {
                if ((OnlineEventType)a[0] == OnlineEventType.ADDED)
                {
                    PartyInvites.OnReceived(a[1] as PartyInfo, a[3] as BnetGameAccountId);
                }
            });
            Prefix("party-invite-answered", (i, a) =>
            {
                bool notYet = false;
                Guard("party-invite-answered", () => notYet = PartyInvites.OnAnswer((bool)a[0]));
                return notYet;
            });

            RegisterMatch();
        }

        private static BattlegroundsPlay Gameplay => MatchPlay.Get() as BattlegroundsPlay;

        // What the game's Battlegrounds classes tell the match
        private static void RegisterMatch()
        {
            TimewarpAudio.Register();
            After("bgm-ping", (i, a, r) => Gameplay?.OnEntityPinged(i as Actor, (TEAMMATE_PING_TYPE)a[0]));
            // An emote shown on a player's place in the leaderboard (yours too, once sent)
            After("bgm-emote", (i, a, r) => Gameplay?.OnEmote((int)a[0], (EmoteType)a[1], (int)a[2]));
            // The game has just asked the server for another hero
            After("bgm-hero-reroll", (i, a, r) =>
            {
                if (a[0] is Entity entity)
                {
                    Gameplay?.OnBattlegroundsHeroRerollRequested(entity);
                }
            });
            // TB_BaconShop's shop and combat phase popups (ShowPopup("Shop") and ("Combat"))
            After("bgm-phase-popup", (i, a, r) =>
            {
                if (r == null || !MatchHooks.Active)
                {
                    return;
                }
                if (a[0] as string == "Shop")
                {
                    MatchPlay.Get().OnBattlegroundsShopPhasePopupShown();
                }
                else if (a[0] as string == "Combat")
                {
                    MatchPlay.Get().OnBattlegroundsCombatPhasePopupShown();
                }
            });
            // Your Duos teammate: what they choose from, what they do in their tavern and what they chose
            After("bgm-teammate-discover", (i, a, r) => Gameplay?.OnTeammateChoices());
            After("bgm-teammate-board", (i, a, r) =>
            {
                if (Gameplay != null)
                {
                    TeammateActivity.OnBoardUpdated();
                }
            });
            After("bgm-teammate-discover-chose", (i, a, r) =>
            {
                if (Gameplay != null && i is TeammateDiscoverViewer viewer)
                {
                    TeammateActivity.OnChoiceMade(viewer);
                }
            });
            After("bgm-teammate-heroes", (i, a, r) => Gameplay?.OnTeammateMulliganEntitiesReceived(i.Field<List<Card>>("m_mulliganHeroes")));
            After("bgm-teammate-highlight", (i, a, r) => Gameplay?.OnTeammateHeroHighlight((int)a[0], (bool)a[1]));
            After("bgm-teammate-chose", (i, a, r) => Gameplay?.OnTeammateChoseHero(i.Field<Card>("m_chosenMulliganHero")));
            // Before the method ends the attack's task list (which is what gets narrated)
            Before("bgm-finisher", (i, a) => MatchHooks.AttackFor(i as AttackSpellController)?.OnBattlegroundsFinisherFinished());
            // ChooseBGTrinket: picking a trinket proposes it; then Enter confirms it and Backspace takes it back
            After("bgm-trinket-chosen", (i, a, r) =>
            {
                if ((bool)(Reflect.Call(i, "IsFriendlyMagicItemDiscover") ?? false))
                {
                    Gameplay?.OnWaitingForChoiceConfirmation();
                }
            });
            // InputManager.HandleClickOnCardInBattlefield: with accessibility on, clicking your own
            // minion with an Activate ability picks it up (to move or sell it) instead of activating it; the mod
            // activates with its own key (TriggerActivateAbility). Done here as the game does for any other minion.
            Hooks.Prefix("bgm-interactable-click", (i, a) =>
            {
                bool handled = false;
                Guard("bgm-interactable-click", () =>
                {
                    var input = i as InputManager;
                    var entity = a[0] as Entity;
                    var state = GameState.Get();
                    if (input == null || entity == null || state == null || !Ui.IsAccessibilityEnabled() || !MatchHooks.Active)
                    {
                        return;
                    }
                    var gameEntity = state.GetGameEntity();
                    var card = entity.GetCard();
                    if (!entity.HasTag(GAME_TAG.INTERACTABLE_OBJECT) || !entity.IsControlledByFriendlySidePlayer() || !entity.IsMinion() ||
                        gameEntity == null || !gameEntity.HasTag(GAME_TAG.ALLOW_MOVE_MINION) || state.IsInTargetMode() ||
                        input.Field<Card>("m_heldCard") != null || card == null || !card.IsInputEnabled() || entity.HasTag(GAME_TAG.CANT_MOVE_MINION) ||
                        (bool)(Reflect.Call(input, "HasPendingChoiceTarget") ?? false) ||
                        !(bool)(Reflect.Call(input, "PermitDecisionMakingInput") ?? false))
                    {
                        return;
                    }
                    if (!gameEntity.NotifyOfBattlefieldCardClicked(entity, false))
                    {
                        handled = true;
                        return;
                    }
                    Reflect.Call(input, "GrabCard", card.gameObject);
                    state.EnterMoveMinionMode(entity);
                    handled = true;
                });
                return handled;
            });
            Before("bgm-moused-over", (i, a) =>
            {
                BattlegroundsPlay.MousedOver = a[0] as Card;
                TimewarpAudio.Hover(BattlegroundsPlay.MousedOver);
            });

            // The end of a Battlegrounds game: the place, then the rating change once the game has counted to the new
            // rating
            After("bgm-two-scoop-place", (i, a, r) =>
            {
                if (MatchHooks.Active)
                {
                    Ui.Output(EndScreen.Get(), GameState.Get().GetGameEntity().GetVictoryScreenBannerText());
                }
            });
            DetailHooks.AtCoroutineEnd("bgm-rating-change", typeof(BaconTwoScoop), "PlayRatingChangeAnimation", (i, a) =>
            {
                if (MatchHooks.Active)
                {
                    ReadRatingChange(i.Field<int>("m_ratingChange"), i.Field<int>("m_newRating"));
                }
            });
        }
    }
}
