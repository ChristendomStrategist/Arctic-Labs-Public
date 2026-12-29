using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Blizzard.GameService.SDK.Client.Integration;
using Hearthstone.DataModels;
using Hearthstone.UI;
using HearthstoneAccess.Core;
using UnityEngine;

namespace HearthstoneAccess
{
    // The eight places of a Battlegrounds party, from the game's own list (BaconParty.m_memberInfo, whose class is
    // private), and the teams they make in Duos (Core/DuosTeams.cs has the rules): the leader's swaps, keeping them after
    // a match, and the news when the teams change without a swap.
    internal static class PartyTeams
    {
        private static PartyManager Party => PartyManager.Get();

        private static IList Places(BaconParty party) => party.Field<IList>("m_memberInfo");

        private static BnetGameAccountId PlayerOn(object place) => place.Field<BnetGameAccountId>("playerGameAccountId");

        // Who is on each place, in order; null: nobody
        internal static List<BnetGameAccountId> Players(BaconParty party) => Places(party).Cast<object>().Select(PlayerOn).ToList();

        internal static List<bool> Taken(List<BnetGameAccountId> players) => players.ConvertAll(player => player != null);

        // As it is now: it can change without the list being shown again
        internal static BaconParty.Status StatusOf(BaconParty party, BnetGameAccountId player)
        {
            foreach (var place in Places(party))
            {
                if (PlayerOn(place) == player)
                {
                    return place.Field<BaconParty.Status>("status");
                }
            }
            return BaconParty.Status.Inactive;
        }

        internal static bool InDuos => BaconLobbyMgr.Get()?.IsInDuosMode() == true;

        // Duos with players in more than one team: before that there are no teams to speak of
        internal static bool HasTeams(BaconParty party) => InDuos && DuosTeams.Several(Taken(Players(party)));

        // ---- The leader's swaps

        internal static bool CanSwap => Party.IsPartyLeader() && DemoMgr.Get().GetMode() != DemoMode.BLIZZCON_BATTLEGROUNDS_DUOS;

        // Someone is being added or removed: for that half second the game goes on with the places as they were
        internal static bool IsBusy(BaconParty party) =>
            party.Field<bool>("m_animating") || !(Reflect.Call(party, "IsLoadedAndReady") is bool loaded && loaded);

        // What's on two places changes places, by the game's own move for a player who's dragged onto a place. The words
        // for the teams of the players it was about, or null when nobody was moved.
        internal static string Swap(BaconParty party, int a, int b)
        {
            var players = Players(party);
            DuosTeams.MoveFor(Taken(players), a, b, out int from, out int to);
            var widgets = party.Field<List<Widget>>("m_members");
            if (widgets[to].transform.GetSiblingIndex() != to)
            {
                ModLog.Error("duos party: the places on the screen aren't in the list's order; nobody was moved"); // the game goes by that order
                return null;
            }
            GiveSlots(party);
            MatchWidgets(party, widgets);
            party.MovePlayerToSlot(widgets[from].GetDataModel<BattlegroundsDuosTeamBuilderPlayerDataModel>(), widgets[to]);
            MatchWidgets(party, widgets);
            var now = Players(party);
            if (now.SequenceEqual(players))
            {
                return null;
            }
            Told(Teammates(party, now));
            return TeamsOf(party, new[] { a, DuosTeams.Beside(a), b, DuosTeams.Beside(b) }.Select(place => players[place]));
        }

        // An invited player has no slot until they've joined, and the game takes a team without slots for an empty one: when
        // it closes up the teams (somebody left, or was swapped), the next team would take the invited player's place in
        // the list. So everyone on the leader's screen gets the slot their place has. The game itself sends it once they join.
        private static void GiveSlots(BaconParty party)
        {
            var places = Places(party);
            for (int i = 0; i < places.Count; i++)
            {
                if (PlayerOn(places[i]) != null && places[i].Field<int>("slotId") == 0)
                {
                    places[i].SetField("slotId", i + 1);
                }
            }
        }

        // Every place on the screen has the data of the player who's on it in the list: that's how the game knows who is
        // dragged and who they're dropped on. It doesn't keep it right itself. When it moves the teams after an empty one
        // up, the data stays behind, and a player dropped on one of them would take their place in the list.
        private static void MatchWidgets(BaconParty party, List<Widget> widgets)
        {
            var places = Places(party);
            var datas = widgets.ConvertAll(widget => widget.GetDataModel<BattlegroundsDuosTeamBuilderPlayerDataModel>());
            for (int i = 0; i < places.Count; i++)
            {
                var player = PlayerOn(places[i]);
                // (The leader's place never has any: nobody can be dropped there)
                var data = player == null || i == 0 ? null : datas.Find(d => IsFor(d, player)) ?? NewData(player);
                if (ReferenceEquals(data, datas[i]))
                {
                    continue;
                }
                widgets[i].UnbindDataModel(BattlegroundsDuosTeamBuilderPlayerDataModel.ModelId);
                if (data != null)
                {
                    widgets[i].BindDataModel(data);
                }
            }
        }

        private static bool IsFor(BattlegroundsDuosTeamBuilderPlayerDataModel data, BnetGameAccountId player) =>
            data?.GameAccountId != null && data.GameAccountId.High == player.High && data.GameAccountId.Low == player.Low;

        // As the game makes it (BaconParty.RefreshDisplay)
        private static BattlegroundsDuosTeamBuilderPlayerDataModel NewData(BnetGameAccountId player) => new BattlegroundsDuosTeamBuilderPlayerDataModel
        {
            GameAccountId = new GameAccountIdDataModel { High = player.High, Low = player.Low },
            DisplayName = Party.GetPartyMemberName(player),
            BattlegroundsDuosRating = Party.GetBattlegroundsPartyMemberRating(player),
        };

        // Describe the current teams of the selected players.
        private static string TeamsOf(BaconParty party, IEnumerable<BnetGameAccountId> who)
        {
            var players = Players(party);
            var teams = who.Where(player => player != null).Select(player => players.IndexOf(player)).Where(place => place >= 0)
                .Select(DuosTeams.TeamOf).Distinct().OrderBy(team => team);
            return SpokenText.CombineLines(teams.Select(team => Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PARTY_TEAM", "Team {0}: {1}", team,
                Text.JoinAnd(players.Where((player, place) => player != null && DuosTeams.TeamOf(place) == team).Select(Party.GetPartyMemberName).ToList()))).ToList());
        }

        // On returning to the lobby, restore the seats before the leader broadcasts
        // the join order. Only do this when party membership has stayed the same.

        // The leader's list as it was last shown, whose party it was, and who had joined it (the others were only invited)
        private static Dictionary<BnetGameAccountId, int> s_places = new Dictionary<BnetGameAccountId, int>();
        private static List<BnetGameAccountId> s_joined = new List<BnetGameAccountId>();
        private static BnetPartyId s_placesParty;
        private static bool s_listing, s_listedAnew;

        private static void Remember(List<BnetGameAccountId> players)
        {
            s_places = players.Where(player => player != null).ToDictionary(player => player, player => players.IndexOf(player));
            s_joined = s_places.Keys.Where(Party.IsPlayerInCurrentParty).ToList();
            s_placesParty = Party.GetCurrentPartyId();
        }

        // Around BaconParty.RefreshDisplay
        internal static void OnListing(bool begins)
        {
            s_listing = begins;
            s_listedAnew |= begins;
        }

        // Before BaconParty.RefreshVisuals. In Solo there are no teams: then it's once the leader changes to Duos.
        internal static void BeforeShown(BaconParty party)
        {
            if (!s_listedAnew || !InDuos || !Party.IsInBattlegroundsParty() || !CanSwap)
            {
                return;
            }
            s_listedAnew = false;
            if (s_placesParty != Party.GetCurrentPartyId() || !s_joined.All(Party.IsPlayerInCurrentParty) || (!s_listing && IsBusy(party)))
            {
                return; // another party, someone has left, or the game is moving someone right now
            }
            var players = Players(party);
            var back = DuosTeams.PutBack(players, s_places);
            if (back.SequenceEqual(players))
            {
                return;
            }
            var places = Places(party);
            var infos = places.Cast<object>().ToList();
            var free = new Queue<object>(infos.Where(info => PlayerOn(info) == null));
            for (int i = 0; i < infos.Count; i++)
            {
                places[i] = back[i] != null ? infos[players.IndexOf(back[i])] : free.Dequeue();
                if (back[i] == null)
                {
                    places[i].SetField("status", back[DuosTeams.Beside(i)] != null ? BaconParty.Status.Vacant : BaconParty.Status.Inactive);
                }
            }
            MatchWidgets(party, party.Field<List<Widget>>("m_members"));
            ModLog.Info("duos party: listed anew, and everyone put back on the place they had");
        }

        // ---- The news. Only the leader changes the teams, and the game says nothing about it to anyone. It also puts
        // everyone in the order they joined after a match in which somebody left, and always when the leader doesn't have
        // this version of the mod.

        // Each player's teammate (null: none), as it was last told, and as it is on the screen
        private static Dictionary<BnetGameAccountId, BnetGameAccountId> s_told = new Dictionary<BnetGameAccountId, BnetGameAccountId>();
        private static Dictionary<BnetGameAccountId, BnetGameAccountId> s_shown = new Dictionary<BnetGameAccountId, BnetGameAccountId>();
        private static BnetPartyId s_toldParty;
        private static float s_tellAt; // 0: nothing to tell

        // Without those who are only invited, and for a member, without those the leader's game hasn't given a place yet
        private static Dictionary<BnetGameAccountId, BnetGameAccountId> Teammates(BaconParty party, List<BnetGameAccountId> players)
        {
            bool leader = Party.IsPartyLeader();
            var there = players.ConvertAll(player => player != null && StatusOf(party, player) != BaconParty.Status.Waiting && (leader || Party.GetPlayerDuosSlot(player) != 0));
            var teammates = new Dictionary<BnetGameAccountId, BnetGameAccountId>();
            for (int place = 0; place < players.Count; place++)
            {
                if (there[place])
                {
                    int beside = DuosTeams.Beside(place);
                    teammates[players[place]] = there[beside] ? players[beside] : null;
                }
            }
            return teammates;
        }

        private static bool Same(Dictionary<BnetGameAccountId, BnetGameAccountId> a, Dictionary<BnetGameAccountId, BnetGameAccountId> b) =>
            a.Count == b.Count && a.All(pair => b.TryGetValue(pair.Key, out var teammate) && teammate == pair.Value);

        private static void Told(Dictionary<BnetGameAccountId, BnetGameAccountId> teammates)
        {
            s_told = s_shown = teammates;
            s_tellAt = 0f;
        }

        // The party is shown again, or somebody came or went. Two players who are swapped by the leader's game arrive one
        // after the other, so it's told once it has stayed the same for a second.
        internal static void OnShown(BaconParty party)
        {
            if (!InDuos || !Party.IsInBattlegroundsParty())
            {
                return;
            }
            var players = Players(party);
            if (Party.IsPartyLeader() && players.Count > 0 && players[0] != null) // (nobody there: the lobby hasn't made its list yet)
            {
                GiveSlots(party);
                Remember(players);
            }
            if (s_toldParty != Party.GetCurrentPartyId())
            {
                s_toldParty = Party.GetCurrentPartyId();
                Told(new Dictionary<BnetGameAccountId, BnetGameAccountId>()); // nothing is known about its teams yet
            }
            var teammates = Teammates(party, players);
            if (teammates.ContainsKey(BattleNet.GetMyGameAccountId()) && !Same(teammates, s_shown))
            {
                s_shown = teammates;
                s_tellAt = Time.realtimeSinceStartup + 1f;
            }
        }

        // Each frame (MenuHooks.Frame)
        internal static void Frame()
        {
            if (s_tellAt == 0f || Time.realtimeSinceStartup < s_tellAt)
            {
                return;
            }
            var party = BaconParty.Get();
            if (party == null || !Party.IsInBattlegroundsParty())
            {
                s_tellAt = 0f;
                return;
            }
            var before = s_told;
            Told(s_shown);
            if (HasTeams(party))
            {
                var news = News(party, before, s_told);
                if (news != null)
                {
                    Ui.Output(null, news);
                }
            }
        }

        // For the leader every team that changed; for the others who their own teammate is now
        private static string News(BaconParty party, Dictionary<BnetGameAccountId, BnetGameAccountId> before, Dictionary<BnetGameAccountId, BnetGameAccountId> now)
        {
            var moved = now.Keys.Where(player => DuosTeams.WasMoved(before, now, player)).ToList();
            if (moved.Count > 0 && Party.IsPartyLeader())
            {
                return SpokenText.CombineSentences(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PARTY_TEAMS_CHANGED", "The teams have changed"), TeamsOf(party, moved));
            }
            var me = BattleNet.GetMyGameAccountId();
            before.TryGetValue(me, out var had);
            now.TryGetValue(me, out var teammate);
            if (teammate != null && teammate != had)
            {
                return Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PARTY_TEAMMATE", "Your teammate is now {0}", Party.GetPartyMemberName(teammate));
            }
            return moved.Contains(me) ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PARTY_NO_TEAMMATE", "You don't have a teammate now") : null;
        }
    }
}
