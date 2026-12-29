using System;
using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // What your Duos teammate does in their tavern, said while you're looking at their board: bought, played, sold, a
    // refresh (with what appeared), cards they got, their tavern tier, and what they choose. The server updates the
    // board several times a second; after each update their hand, board and tavern are compared with the last ones.
    // The mod options can turn it off.
    internal static class TeammateActivity
    {
        private enum Where { Hand, Board, Tavern }

        private struct Seen
        {
            internal Where Zone;
            internal string Name;
            internal bool Golden;
        }

        private static Dictionary<int, Seen> s_last;
        private static int s_lastTurn = -1;
        private static int s_lastTier = -1;
        private static object s_game;

        // TeammateBoardViewer.UpdateTeammateEntities, after it has updated every viewer
        internal static void OnBoardUpdated()
        {
            var now = Snapshot();
            int turn = GameState.Get()?.GetTurn() ?? -1;
            int tier = TeammateBoard.Tags?.GetTag(GAME_TAG.PLAYER_TECH_LEVEL) ?? -1;
            var game = GameState.Get()?.GetGameEntity();
            bool watched = s_last != null && ReferenceEquals(game, s_game) && turn == s_lastTurn && BattlegroundsGame.IsShopPhase() && TeammateBoard.IsShown;
            var lines = watched ? Describe(s_last, now) : new List<string>();
            if (watched && tier > 0 && s_lastTier > 0 && tier != s_lastTier)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TEAMMATE_TIER", "Your teammate's tavern is now tier {0}", tier));
            }
            s_last = now;
            s_lastTurn = turn;
            s_lastTier = tier;
            s_game = game;
            if (lines.Count > 0 && !ModOptionsPopup.SkipTeammateNews)
            {
                var text = string.Join(". ", lines);
                ModLog.Debug("teammate activity: " + text);
                Ui.Output(null, text);
            }
        }

        private static Dictionary<int, Seen> Snapshot()
        {
            var seen = new Dictionary<int, Seen>();
            void Add(TeammateViewer viewer, Func<Entity, Where> where)
            {
                var actors = viewer?.GetEntityActors();
                if (actors == null)
                {
                    return;
                }
                foreach (var pair in actors)
                {
                    var entity = pair.Value?.GetEntity();
                    if (entity != null && !seen.ContainsKey(pair.Key))
                    {
                        seen[pair.Key] = new Seen { Zone = where(entity), Name = EntityNames.GetEntityName(entity), Golden = entity.GetPremiumType() != TAG_PREMIUM.NORMAL };
                    }
                }
            }
            Add(TeammateBoard.HandViewer, entity => Where.Hand);
            Add(TeammateBoard.MinionViewer, entity => TeammateBoard.IsTheirs(entity) ? Where.Board : Where.Tavern);
            return seen;
        }

        private static List<string> Describe(Dictionary<int, Seen> before, Dictionary<int, Seen> after)
        {
            var bought = new List<string>();
            var played = new List<string>();
            var sold = new List<string>();
            var got = new List<string>();
            var appeared = new List<string>();
            int tavernGone = 0;
            foreach (var pair in after)
            {
                if (!before.TryGetValue(pair.Key, out var was))
                {
                    if (pair.Value.Zone == Where.Tavern) appeared.Add(pair.Value.Name);
                    else if (pair.Value.Zone == Where.Hand) got.Add(pair.Value.Name);
                    continue;
                }
                if (was.Zone == Where.Tavern && pair.Value.Zone != Where.Tavern) bought.Add(pair.Value.Name);
                else if (was.Zone == Where.Hand && pair.Value.Zone == Where.Board) played.Add(pair.Value.Name);
            }
            // A golden copy made from copies on the board or in the hand isn't a sale
            var newGolden = after.Where(p => !before.ContainsKey(p.Key) && p.Value.Golden).Select(p => p.Value.Name).ToList();
            foreach (var pair in before)
            {
                if (after.ContainsKey(pair.Key))
                {
                    continue;
                }
                if (pair.Value.Zone == Where.Tavern)
                {
                    tavernGone++;
                }
                else if (pair.Value.Zone == Where.Board && !newGolden.Any(g => g.Contains(pair.Value.Name)))
                {
                    sold.Add(pair.Value.Name);
                }
            }

            var lines = new List<string>();
            if (bought.Count > 0) lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TEAMMATE_BOUGHT", "Your teammate bought {0}", Text.JoinAnd(bought)));
            if (played.Count > 0) lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TEAMMATE_PLAYED", "Your teammate played {0}", Text.JoinAnd(played)));
            if (sold.Count > 0) lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TEAMMATE_SOLD", "Your teammate sold {0}", Text.JoinAnd(sold)));
            if (got.Count > 0) lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TEAMMATE_GOT", "Your teammate got {0}", Text.JoinAnd(got)));
            if (appeared.Count > 0)
            {
                var tavern = EntityNames.FormatZoneMovementText(appeared,
                    WordKey.BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_TAVERN,
                    WordKey.BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_TAVERN);
                // Most of the tavern replaced at once: a refresh
                lines.Add(tavernGone > 0 && appeared.Count >= tavernGone ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TEAMMATE_REFRESHED", "Your teammate refreshed. {0}", tavern) : tavern);
            }
            return lines;
        }

        // TeammateDiscoverViewer.ChooseEntitySelected: what they chose (a trinket, a discover)
        internal static void OnChoiceMade(TeammateDiscoverViewer viewer)
        {
            var chosen = viewer.GetChosenActor()?.GetEntity();
            if (chosen != null && TeammateBoard.IsShown && !ModOptionsPopup.SkipTeammateNews)
            {
                Ui.Output(null, Words.Format(WordKey.BATTLEGROUNDS_DUOS_GAMEPLAY_TEAMMATE_CHOSE_HERO, EntityNames.GetEntityName(chosen)));
            }
        }
    }
}
