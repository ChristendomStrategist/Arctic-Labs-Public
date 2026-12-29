using System;
using System.Collections.Generic;
using System.Linq;
using Blizzard.T5.Core;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A team on the Battlegrounds leaderboard: one player, or the two of a Duos team
    class LeaderboardItem : UiItem
    {
        private const int CombatsShown = 2; // in the game's panel beside a player

        private readonly PlayerLeaderboardTeam m_team;

        internal LeaderboardItem(IUiComponent parent, PlayerLeaderboardTeam team) : base(parent)
        {
            m_team = team;
        }

        internal PlayerLeaderboardTeam Team => m_team;

        private List<PlayerLeaderboardCard> Members => m_team.Members.Where(member => member != null && member.Entity != null).ToList();

        internal List<Entity> GetHeroes() => Members.Select(member => member.Entity).ToList();

        internal bool IsEmpty => Members.Count == 0;

        internal override List<string> GetLines()
        {
            var lines = new List<string>();
            var members = Members;
            if (members.Count == 0)
            {
                return lines;
            }
            var heroes = members.Select(member => member.Entity).ToList();
            bool duos = GameMgr.Get().IsBattlegroundDuoGame();

            var title = string.Join($" {Words.Get(WordKey.FORMATTING_LIST_FINAL_SEPARATOR)} ", heroes.Select(NameOf));
            if (BattlegroundsGame.NextOpponent?.m_parent == m_team)
            {
                title = BattlegroundsGame.IsCombatPhase()
                    ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FACING", "{0}, your opponent", title)
                    : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FACING_NEXT", "{0}, your next opponent", title);
            }
            CardWords.AddLineIfExists(title, lines);
            if (duos && heroes.Count == 2 && heroes[0].GetCurrentHealth() > 0 && heroes[0].GetTag(GAME_TAG.PLAYER_ID) > 0)
                lines.Add(BattlegroundsGame.FirstFighter(heroes[0].GetTag(GAME_TAG.PLAYER_ID)));
            // The place the leaderboard shows: the server sends the next one as a fight begins, and the game moves the
            // teams after it (PlayerLeaderboardManager.SortPlayers)
            CardWords.AddLineIfExists(PlaceName(BattlegroundsGame.Teams().IndexOf(m_team) + 1), lines);
            AddHealth(heroes[0], lines); // a Duos team shares it
            int limit = BattlegroundsGame.DamageLimit;
            if (limit > 0) lines.Add(BattlegroundsGame.LimitText(limit));
            foreach (var member in members)
            {
                var hero = member.Entity;
                if (duos)
                {
                    CardWords.AddLineIfExists(NameOf(hero), lines);
                }
                int tier = hero.GetRealTimePlayerTechLevel();
                CardWords.AddLineIfExists(tier == 0 ? "" : Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_TIER, tier), lines);
                CardWords.AddLineIfExists(MainType(member.m_overlay), lines);
                lines.Add(SpokenText.CombineWordsWithColon(Words.Get(WordKey.BATTLEGROUNDS_GAMEPLAY_LEADERBOARD_STATS_PLAYER_TRIPLES_CREATED), hero.GetTag(GAME_TAG.PLAYER_TRIPLES).ToString()));
                AddCombats(hero, lines);
                // (Your own have keys: P, W and Q)
                if (hero.GetTag(GAME_TAG.PLAYER_ID) != GameState.Get().GetFriendlyPlayerId())
                {
                    lines.AddRange(PlayerPowers.All(hero));
                }
            }
            return lines;
        }

        private static string NameOf(Entity hero)
        {
            var player = GameState.Get().GetGameEntity().GetBestNameForPlayer(hero.GetTag(GAME_TAG.PLAYER_ID));
            return $"{player} {GameStrings.Format("GAMEPLAY_BACON_ALTERNATE_PLAYER_NAME", hero.GetName())}";
        }

        private static string PlaceName(int place)
        {
            if (place == 0)
            {
                return "";
            }
            bool duos = GameMgr.Get().IsBattlegroundDuoGame() && place <= 4;
            return GameStrings.Get((duos ? "GAMEPLAY_DUOS_END_OF_GAME_PLACE_" : "GAMEPLAY_END_OF_GAME_PLACE_") + place);
        }

        private static void AddHealth(Entity hero, List<string> lines)
        {
            // (Kel'Thuzad's is below zero for a while)
            lines.Add(Words.Format(WordKey.READ_HERO_CARD_HEALTH, Math.Max(0, hero.GetCurrentHealth())));
            if (hero.GetArmor() > 0)
            {
                lines.Add(Words.Format(WordKey.READ_HERO_CARD_ARMOR, hero.GetArmor()));
            }
        }

        // The type most of their minions are, as the game's panel picks it
        // (PlayerLeaderboardRecentCombatsPanel.SetRaces): minions of every type count for each, and it's "Mixed" when
        // two tie or none leads. Nothing for an empty board.
        private static string MainType(PlayerLeaderboardPlayerOverlay overlay)
        {
            var counts = overlay.Field<Map<TAG_RACE, int>>("m_raceCounts");
            if (counts == null)
            {
                return "";
            }
            int all = counts.ContainsKey(TAG_RACE.ALL) ? counts[TAG_RACE.ALL] : 0;
            var best = TAG_RACE.ALL;
            int most = all, second = 0;
            foreach (var pair in counts)
            {
                int count = pair.Value + all;
                if (pair.Key == TAG_RACE.ALL || count <= 0)
                {
                    continue;
                }
                if (count >= most)
                {
                    second = most;
                    most = count;
                    best = pair.Key;
                }
                else if (count >= second)
                {
                    second = count;
                }
            }
            if (best == TAG_RACE.ALL || most == second)
            {
                return most == 0 ? "" : GameStrings.Get("GLOBAL_RACE_MIXED_BATTLEGROUNDS");
            }
            return SpokenText.CombineWordsWithColon(GameStrings.GetRaceNameBattlegrounds(best), most.ToString());
        }

        // Their win streak and last fights, the latest first
        private static void AddCombats(Entity hero, List<string> lines)
        {
            var combats = PlayerLeaderboardManager.Get().GetRecentCombatHistoryForPlayer(hero.GetTag(GAME_TAG.PLAYER_ID));
            if (combats == null || combats.Count == 0)
            {
                return;
            }
            lines.Add(SpokenText.CombineWordsWithColon(GameStrings.Get("GAMEPLAY_BACON_WIN_STREAK_ICON"), combats[combats.Count - 1].winStreak.ToString()));
            for (int i = combats.Count - 1; i >= Math.Max(0, combats.Count - CombatsShown); i--)
            {
                CardWords.AddLineIfExists(Summary(combats[i]), lines);
            }
        }

        private static string Summary(PlayerLeaderboardRecentCombatsPanel.RecentCombatInfo combat)
        {
            var first = BattlegroundsGame.Tile(combat.opponentId)?.GetHeroName();
            var second = BattlegroundsGame.Tile(combat.opponentTeammateId)?.GetHeroName();
            if (string.IsNullOrEmpty(first) && string.IsNullOrEmpty(second)) return null;
            var names = combat.opponentIsFirst ? new[] { first, second } : new[] { second, first };
            string opponent = Text.JoinAnd(names.Where(n => !string.IsNullOrEmpty(n)).ToList());
            if (combat.damageTarget == combat.ownerId)
            {
                return Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_LEADERBOARDS_PLAYER_STATS_TOOK_DAMAGE, combat.damage, opponent);
            }
            if (combat.damageTarget == combat.opponentId)
            {
                string line = Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_LEADERBOARDS_PLAYER_STATS_DEALT_DAMAGE, combat.damage, opponent);
                return combat.isDefeated ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_ELIMINATION", "{0}. Opponent eliminated", line) : line;
            }
            return Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_LEADERBOARDS_PLAYER_STATS_TIED, opponent);
        }
    }
}
