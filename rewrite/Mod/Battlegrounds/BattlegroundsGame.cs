using System;
using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // What's going on in a Battlegrounds game
    internal static class BattlegroundsGame
    {
        private const int Shopping = 1, Fighting = 2;

        private static TB_BaconShop Shop => GameState.Get().GetGameEntity() as TB_BaconShop;

        // (The timewarped tavern comes between the phases)
        internal static bool IsShopPhase() => MatchGame.IsPlayingBattlegrounds() && (Shop.GetCurPhase() == Shopping || IsTimewarpOpen());

        // The game has the timewarped tavern's choice as soon as the server sends it, while the fight before it is still
        // being shown (ChoiceCardMgr.WaitThenStartChoices): it's open once the game starts showing it
        private static bool IsTimewarpOpen() => ChoiceCardMgr.Get().IsFriendlyShopChoice() && !ChoiceCardMgr.Get().IsFriendlyWaitingToStartChoices();

        internal static bool IsCombatPhase() => MatchGame.IsPlayingBattlegrounds() && Shop.GetCurPhase() == Fighting;

        // The count shown on the friendly deck. Recruit and combat are two steps of the same turn.
        internal static string TurnText()
        {
            int turn = GameState.Get().GetTurn() / 2;
            return IsCombatPhase() ? GameStrings.Format("GAMEPLAY_TOOLTIP_BACON_COMBAT_HEADLINE", turn)
                : GameStrings.Format("GAMEPLAY_TOOLTIP_BACON_TURN_HEADLINE", turn + 1);
        }

        // The Timewarp medallion has different text on the turn before a visit. Its values
        // already include changes to the schedule, but not the player's extra Chronum.
        internal static string TimewarpInfo()
        {
            var state = GameState.Get();
            var game = state.GetGameEntity();
            if (game == null) return null;
            int Number(GAME_TAG tag, int fallback) => game.HasTag(tag) ? game.GetTag(tag) : fallback;
            string title = GameStrings.Get("GAMEPLAY_BACON_TOOLTIP_TIMEWARP_HEADER");
            if (game.HasTag(GAME_TAG.BACON_ALT_TAVERN_IN_PROGRESS))
                return SpokenText.CombineWordsWithColon(title, GameStrings.Get("GAMEPLAY_BACON_TOOLTIP_TIMEWARP_BODY_ACTIVE"));
            if (!game.HasTag(GAME_TAG.BACON_TURNS_UNTIL_ALT_TAVERN)) return null;
            if (game.GetTag(GAME_TAG.BACON_TURNS_UNTIL_ALT_TAVERN) != 2)
            {
                string schedule = GameStrings.Format("GAMEPLAY_BACON_TOOLTIP_TIMEWARP_BODY",
                    Number(GAME_TAG.BACON_TIMEWARP_TURN1_TOOLTIP, 6), Number(GAME_TAG.BACON_TIMEWARP_TURN2_TOOLTIP, 9));
                return SpokenText.CombineWordsWithColon(title, schedule);
            }
            int extra = state.GetLocalSidePlayer()?.GetTag(GAME_TAG.BACON_BLACK_MARKET_EXTRA_CHRONUM) ?? 0;
            string key = game.HasTag(GAME_TAG.BACON_TIMES_VISITED_ALT_TAVERN)
                ? "GAMEPLAY_BACON_TOOLTIP_TIMEWARP_BODY_MAJOR" : "GAMEPLAY_BACON_TOOLTIP_TIMEWARP_BODY_MINOR";
            return GameStrings.Format(key, Number(GAME_TAG.BACON_TIMEWARP_CHRONUM_TOOLTIP, 2) + extra);
        }

        // ---- The tavern

        internal static Card FreezeButton => Shop.GetFreezeButtonCard();
        internal static Card RefreshButton => Shop.GetRefreshButtonCard();
        internal static Card UpgradeButton => Shop.GetTavernUpgradeButtonCard();

        // (The game has no method of its own for this one)
        internal static Card DarkGiftButton => Reflect.Call(Shop, "GetGameModeButtonBySlot", 5) as Card;

        // The timewarped tavern's cards
        internal static ZonePlay ShopChoices => ZoneMgr.Get().FindZonesOfType<ZonePlay>(Player.Side.SECOND_SHOP).FirstOrDefault();

        // The tavern's buttons and drag areas, which the game makes out of cards
        private static readonly HashSet<string> s_tavernButtons = new HashSet<string>
        {
            "TB_BaconShopTechUp02_Button", "TB_BaconShopTechUp03_Button", "TB_BaconShopTechUp04_Button", "TB_BaconShopTechUp05_Button", "TB_BaconShopTechUp06_Button",
            "TB_BaconShopLockAll_Button", "TB_BaconShop_DragBuy", "TB_BaconShop_DragSell",
            "TB_BaconShop_1p_Reroll_Button", "TB_BaconShop_8p_Reroll_Button", "TB_BaconShop_DragBuy_Spell",
        };

        internal static bool IsTavernButton(Entity card) => card != null && s_tavernButtons.Contains(card.GetCardId());

        // ---- The game

        // The types of minion in this game, by name. A copy: the game's own list stays in its order.
        internal static List<TAG_RACE> Types()
        {
            var types = new List<TAG_RACE>(GameState.Get()?.GetAvailableRacesInBattlegroundsExcludingAmalgam() ?? new List<TAG_RACE>());
            types.Sort((a, b) => string.Compare(GameStrings.GetRaceNameBattlegrounds(a), GameStrings.GetRaceNameBattlegrounds(b), StringComparison.Ordinal));
            return types;
        }

        internal static int AnomalyId => GameState.Get().GetGameEntity().GetTag(GAME_TAG.BACON_GLOBAL_ANOMALY_DBID);

        // The Deity that friendly Aberrations awaken in this game, or null: the game only shows one when there are any
        // (Banner.LoadBGOldGodActor)
        internal static EntityDef Deity()
        {
            int id = GameState.Get().GetGameEntity().GetTag(GAME_TAG.BACON_GLOBAL_OLD_GOD_DBID);
            return id == 0 || !Types().Contains(TAG_RACE.ABERRATION) ? null : DefLoader.Get().GetEntityDef(id, false);
        }

        // While heroes are chosen
        internal static int PlayersReady => (int)(Reflect.Call(Shop, "CountPlayersFinishedMulligan") ?? 0);
        internal static int PlayersInGame => (int)(Reflect.Call(Shop, "CountPlayersInGame") ?? 0);

        // ---- The leaderboard

        internal static PlayerLeaderboardCard NextOpponent => Tile(GameState.Get()?.GetFriendlySidePlayer()?.GetTag(GAME_TAG.NEXT_OPPONENT_PLAYER_ID) ?? 0);
        internal static PlayerLeaderboardCard Me => Tile(GameState.Get()?.GetFriendlyPlayerId() ?? 0);

        internal static int DamageLimit
        {
            get
            {
                var game = GameState.Get()?.GetGameEntity();
                return game?.GetRealtimeBaconDamageCapEnabled() == true ? game.GetTag(GAME_TAG.BACON_COMBAT_DAMAGE_CAP) : 0;
            }
        }

        internal static string LimitText(int limit) => limit > 0
            ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_DAMAGE_LIMIT", "Damage cap {0}", limit)
            : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_LIMIT_REMOVED", "Damage cap removed");

        internal static string FirstFighter(int player) => player == GameState.Get().GetFriendlyPlayerId()
            ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FIRST_IN_TEAM", "You fight first")
            : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PLAYER_FIRST", "{0} fights first", GameState.Get().GetGameEntity().GetBestNameForPlayer(player));

        internal static PlayerLeaderboardCard Tile(int player)
        {
            var leaderboard = PlayerLeaderboardManager.Get();
            return leaderboard == null || player == 0 ? null : leaderboard.GetTileForPlayerId(player);
        }

        internal static List<PlayerLeaderboardTeam> Teams()
        {
            var leaderboard = PlayerLeaderboardManager.Get();
            return (leaderboard == null ? null : leaderboard.Field<List<PlayerLeaderboardTeam>>("m_teams")) ?? new List<PlayerLeaderboardTeam>();
        }

        // ---- The player's choice: whether each attack in combat is said

        private const string NarrateAttacksOption = "ACCESSIBILITY_BATTLEGROUNDS_NARRATE_ATTACKS";

        internal static bool NarrateAttacks() => StoredOptions.GetBool(NarrateAttacksOption, true);

        internal static bool ToggleNarrateAttacks()
        {
            bool narrate = !NarrateAttacks();
            StoredOptions.Set(NarrateAttacksOption, narrate);
            return narrate;
        }
    }
}
