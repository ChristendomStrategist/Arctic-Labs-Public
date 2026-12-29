using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace HearthstoneAccess
{
    // What the match screens ask the game that it has no ready answer for
    internal static class MatchGame
    {
        // Match the game's name banner, including its two Streamer Mode placeholders.
        internal static string BannerName(Player player)
        {
            if (player == null) return "";
            if (player.IsHuman() && Options.Get()?.GetBool(Option.STREAMER_MODE) == true &&
                SpectatorManager.Get()?.IsInSpectatorMode() != true)
            {
                return GameStrings.Get(player.IsLocalUser() ? "GAMEPLAY_HIDDEN_PLAYER_NAME" : "GAMEPLAY_MISSING_OPPONENT_NAME");
            }
            return player.GetName();
        }

        // ---- Characters

        internal static bool IsFreeze(this Entity entity) => entity.HasTag(GAME_TAG.FREEZE);

        internal static bool IsMagnet(this Entity entity) => entity.HasTag(GAME_TAG.MAGNET);

        internal static bool CanBeAttacked(this Entity entity) => !entity.HasTag(GAME_TAG.CANT_BE_ATTACKED) && !entity.HasTag(GAME_TAG.UNTOUCHABLE);

        internal static bool CanBeTargetedByOpponents(this Entity entity) => !entity.HasTag(GAME_TAG.CANT_BE_TARGETED_BY_OPPONENTS) && !entity.HasTag(GAME_TAG.UNTOUCHABLE);

        internal static IEnumerable<Card> HeroPowerCards(this Player player) =>
            ZoneMgr.Get().FindZonesOfType<ZoneHeroPower>(player.GetSide())
                .Select(z => z.GetFirstCard()).Where(c => c != null);

        // A player's hero powers as one row (each has a zone of its own in the game)
        internal static IZone GetHeroPowers(this Player player)
        {
            return VirtualZone.ForHeroPowers(player, player.HeroPowerCards()
                .OrderBy(c => c.GetEntity()?.GetTag(GAME_TAG.ADDITIONAL_HERO_POWER_INDEX) ?? 0));
        }

        // ---- What's happening

        // Selection indices can still refer to the previous packet when a new
        // one arrives. The game's selection getters index the live list directly.
        internal static Network.Options.Option.SubOption TargetOption(GameState state)
        {
            var list = state?.GetOptionsPacket()?.List;
            if (list == null) return null;
            int main = state.GetSelectedOption();
            if (main < 0 || main >= list.Count) return null;
            var option = list[main];
            if (option?.Main == null) return null;
            int sub = state.GetSelectedSubOption();
            if (sub == -1) return option.Main;
            return sub >= 0 && option.Subs != null && sub < option.Subs.Count ? option.Subs[sub] : null;
        }

        private static readonly ConditionalWeakTable<PowerTaskList, Action<PowerTaskList>> s_onEnd = new ConditionalWeakTable<PowerTaskList, Action<PowerTaskList>>();

        // Runs when the game has finished a task list, after everything it shows
        internal static void WhenEnded(this PowerTaskList taskList, Action<PowerTaskList> action)
        {
            s_onEnd.Remove(taskList);
            s_onEnd.Add(taskList, action);
        }

        // (The task list's end hook)
        internal static void RunWhenEnded(this PowerTaskList taskList)
        {
            if (taskList != null && s_onEnd.TryGetValue(taskList, out var action))
            {
                action(taskList);
            }
        }

        internal static bool IsTradeBlock(this PowerTaskList taskList) => taskList.IsBlockType(PegasusGame.HistoryBlock.Type.DECK_ACTION);

        internal static bool IsCardTrade(this PowerTask task, int entityId)
        {
            switch (task.GetPower())
            {
                case Network.HistTagChange change:
                    return change.Tag == (int)GAME_TAG.IS_USING_TRADE_OPTION && change.Value == 1;
                case Network.HistShowEntity show:
                    return show.Entity != null && show.Entity.ID == entityId && HasTag(show.Entity, GAME_TAG.IS_USING_TRADE_OPTION);
                default:
                    return false;
            }
        }

        internal static bool IsShowStartOfGameCard(this PowerTask task) => task.GetPower() is Network.HistShowEntity show && HasTag(show.Entity, GAME_TAG.START_OF_GAME_KEYWORD);

        private static bool HasTag(Network.Entity entity, GAME_TAG tag) => entity.Tags.Any(t => t.Name == (int)tag && t.Value == 1);

        // ---- Corpses

        // Whether the game shows this player's corpses: a Death Knight, or one with Death Knight cards about
        internal static bool ShowsCorpses(Player player)
        {
            if (player == null || (GameMgr.Get() != null && GameMgr.Get().IsBattlegrounds()))
            {
                return false;
            }
            if (IsDeathKnight(player.GetHero()) || IsDeathKnight(player.GetHeroPower()) || player.GetAttachments()?.Any(a => a != null && a.HasTag(GAME_TAG.CORPSE_SPENDER)) == true)
            {
                return true;
            }
            var zones = ZoneMgr.Get();
            if (zones == null)
            {
                return false;
            }
            if (AnyDeathKnight(player.GetBattlefieldZone()?.GetCards()) || AnyDeathKnight(player.GetSecretZone()?.GetCards())
                || IsDeathKnight(zones.FindZoneOfType<ZoneWeapon>(player.GetSide())?.GetFirstCard()?.GetEntity())
                || IsDeathKnight(player.GetHeroPowerCardWithIndex(0)?.GetEntity()) || IsDeathKnight(player.GetHeroPowerCardWithIndex(1)?.GetEntity()))
            {
                return true;
            }
            var choices = ChoiceCardMgr.Get();
            return player.GetSide() == Player.Side.FRIENDLY
                && (AnyDeathKnight(player.GetHandZone()?.GetCards()) || (choices != null && choices.IsFriendlyShown() && AnyDeathKnight(choices.GetFriendlyCards())));
        }

        private static bool AnyDeathKnight(IEnumerable<Card> cards) => cards != null && cards.Any(c => c != null && IsDeathKnight(c.GetEntity()));

        private static bool IsDeathKnight(Entity entity)
        {
            if (entity == null)
            {
                return false;
            }
            var counter = Live.Newest<CorpseCounter>();
            return counter != null && Reflect.Call(counter, "IsDeathKnightEntity", entity) is bool answer ? answer : entity.GetClass() == TAG_CLASS.DEATHKNIGHT;
        }

        // ---- Battlegrounds

        internal static bool IsPlayingBattlegrounds(this GameMgr manager) => manager != null && (manager.IsBattlegrounds() || manager.GetMissionId() == 3539);

        internal static bool IsPlayingBattlegrounds() => GameMgr.Get().IsPlayingBattlegrounds();

        internal static bool IsPlayingTutorial() => GameState.Get().GetGameEntity() is Tutorial_MissionEntity;

        // Hearthstone Duos (the 2v2 Tavern Brawl): the game shows your ally's board by swapping in their whole game,
        // where you aren't a player. True while that's what the game holds (or the boards are being swapped), so
        // nothing from it is taken as your own game (MatchPlay.Track2v2Board).
        internal static bool IsAwayFromOwnBoardIn2v2()
        {
            var mgr = GameMgr.Get();
            var state = GameState.Get();
            return mgr != null && state != null && mgr.Is2v2Game() && !mgr.IsSpectator() && state.GetLocalSidePlayer() == null;
        }

        // Whether a move the server refused came while the turn was still going, so the refusal isn't announced as
        // "your turn is over" when it isn't
        internal static bool TurnStillGoing()
        {
            try
            {
                var state = GameState.Get();
                var timer = TurnTimer.Get();
                return state != null && state.IsFriendlySidePlayerTurn() && timer != null && timer.ComputeCountdownRemainingSec() > 1f;
            }
            catch (Exception)
            {
                return false;
            }
        }

        internal static int GetCurPhase(this TB_BaconShop shop) => shop.Field<int>("m_gamePhase");

        // The seconds left to choose your starting cards or hero, as the game's timer counts them; none before it's set
        internal static int? SecondsLeft(MulliganTimer timer) =>
            timer != null && timer.Field<bool>("m_remainingTimeSet") ? Mathf.Max(0, Mathf.RoundToInt(timer.ComputeCountdownRemainingSec())) : (int?)null;

        // The anomalies of the game being played (card database ids)
        internal static List<int> GetAnomalies()
        {
            var game = GameState.Get()?.GetGameEntity();
            var found = new List<int>();
            foreach (var tag in new[] { GAME_TAG.ANOMALY1, GAME_TAG.ANOMALY2 })
            {
                int anomaly = game?.GetTag(tag) ?? 0;
                if (anomaly != 0)
                {
                    found.Add(anomaly);
                }
            }
            return found;
        }

        // A quest's reward text when it depends on the quest (a minion type, or a card)
        internal static string FormatDynamicQuestRewardText(Entity quest, EntityDef reward)
        {
            if (quest.HasTag(GAME_TAG.BACON_MINION_TYPE_REWARD))
            {
                return TextUtils.TryFormat(CardTextBuilder.GetDefaultCardTextInHand(reward), GameStrings.GetRaceNameBattlegrounds((TAG_RACE)quest.GetTag(GAME_TAG.BACON_MINION_TYPE_REWARD)));
            }
            if (quest.HasTag(GAME_TAG.BACON_CARD_DBID_REWARD))
            {
                var card = GameDbf.Card.GetRecord(quest.GetTag(GAME_TAG.BACON_CARD_DBID_REWARD));
                if (card != null)
                {
                    return TextUtils.TryFormat(CardTextBuilder.GetDefaultCardTextInHand(reward), (string)card.Name);
                }
            }
            return null;
        }

        internal static RerollUIManager RerollTryGet() => Reflect.StaticField<RerollUIManager>(typeof(RerollUIManager), "s_instance");

        // ---- The counter beside the opponent's hero (turns left, parts to find and the like)

        // Every mission's counter sets its text the same way (Notification.ChangeDialogText with the words and the
        // count), so the turn counter's hook reads them all from there. The last text stays for the opponent's hero
        // after the counter is gone.
        private static GameEntity s_counterGame;
        private static string s_counterText = "";

        internal static void OnTurnCounterText(string headline, string count)
        {
            var game = GameState.Get()?.GetGameEntity();
            // Battlegrounds' tavern tier counters use the same text with no count
            if (!(game is MissionEntity) || string.IsNullOrEmpty(headline) || !int.TryParse(count, out _))
            {
                return;
            }
            s_counterGame = game;
            s_counterText = $"{count} {headline}";
            Ui.Output(MatchPlay.Get(), s_counterText);
        }

        internal static bool IsTurnCounterBasedMission(this GameEntity game) => game != null && game == s_counterGame;

        internal static string GetTurnCounterText(this MissionEntity game) => game.IsTurnCounterBasedMission() ? s_counterText : "";

        // ---- Parts of the board

        internal static bool IsShowingFriendlyCards(this ChoiceCardMgr choices) => choices.Field<bool>("m_friendlyChoicesShown");

        internal static NormalButton GetConfirmButton(this ChoiceCardMgr choices) => choices.Field<NormalButton>("m_confirmChoiceButton");

        // What the game offers when you point at your opponent's hero: mute their emotes, or hear them again
        // (everyone's in Battlegrounds; in Duos the opponents' and your teammate's on their own), each with the game's
        // own click
        internal static List<KeyValuePair<string, Action>> MuteChoices(this EnemyEmoteHandler handler)
        {
            var choices = new List<KeyValuePair<string, Action>>();
            void Offer(string button, string label) => choices.Add(new KeyValuePair<string, Action>(GameStrings.Get(label), () => Reflect.Call(handler, "DoSquelchClick", handler.Field<object>(button))));

            Offer("m_emote1", Reflect.Call(handler, "GetEmoteString") as string);
            if (GameMgr.Get().IsBattlegroundDuoGame())
            {
                bool muted = handler.IsSquelched(GameState.Get().GetFriendlySidePlayer().GetTag(GAME_TAG.BACON_DUO_TEAMMATE_PLAYER_ID));
                Offer("m_emote2", handler.Field<string>(muted ? "m_unsquelchTeamamteStringTag" : "m_squelchTeammateStringTag"));
            }
            return choices;
        }
    }
}
