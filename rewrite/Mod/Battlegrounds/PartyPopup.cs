using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Blizzard.GameService.SDK.Client.Integration;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Your Battlegrounds party: who's in it and whether they're ready, spectating and (for its leader) removing players. In
    // Duos, once there's more than one team, everyone's team too, and Space opens the leader's swap menu: who the player
    // you're on changes places with (the player's idea, 23 December 2026; the game has them dragged onto each other).
    internal class PartyPopup : IUiPopup
    {
        private enum State { Members, Member, Swap }

        private static readonly PartyPopup s_instance = new PartyPopup();

        private BaconParty m_target;
        private State m_state = State.Members;
        private UiList<PartyMemberItem> m_members;
        private PartyMemberItem m_member; // who the menu that's open is for (or which empty place)
        private UiMenu m_memberMenu;
        private UiList<PartyMemberItem> m_swapMenu;

        internal static PartyPopup Get() => s_instance;

        internal PartyPopup Attach(BaconParty target)
        {
            if (target != m_target)
            {
                GameUi.StartFresh(this);
                m_target = target;
                m_members = null;
                m_state = State.Members;
            }
            return this;
        }

        internal void ReadParty()
        {
            if (m_target == null)
            {
                return;
            }
            m_state = State.Members;
            Ui.ShowUI(this);
            if (m_members == null)
            {
                m_members = new UiList<PartyMemberItem>(this, new List<PartyMemberItem>());
                m_members.SetGoBackAction(GoBack);
            }
            UpdateMembers();
            m_members.StartReading();
        }

        internal void UpdateMembers()
        {
            if (m_members == null || m_target == null)
            {
                return;
            }
            var members = Members();
            var on = m_members.GetItemBeingRead();
            int index = m_members.GetItemBeingReadIndex();
            m_members.UpdateItems(members, preserveFocus: true);
            if (on != null && !members.Contains(on))
            {
                m_members.ContinueSilentlyFrom(index); // they've left: on from the place they had
            }
            if (m_state != State.Members && !members.Contains(m_member))
            {
                GoBack(); // they've left
            }
            else if (m_state == State.Swap)
            {
                UpdateSwapMenu();
            }
        }

        // Everyone in the party, by place. When there are teams, the empty place beside someone who is alone too.
        private List<PartyMemberItem> Members()
        {
            var players = PartyTeams.Players(m_target);
            var taken = PartyTeams.Taken(players);
            bool teams = PartyTeams.HasTeams(m_target);
            return Enumerable.Range(0, players.Count).Where(place => taken[place] || (teams && DuosTeams.IsShown(taken, place)))
                .Select(place => new PartyMemberItem(this, m_target, players[place], place, teams)).ToList();
        }

        // The search for a game started: the party is done
        internal void OnGameSearchStarted() => Ui.HideUI(this);

        private void GoBack()
        {
            if (m_state == State.Members)
            {
                Ui.HideUI(this);
            }
            else
            {
                m_state = State.Members;
                m_members.StartReading();
            }
        }

        private void OpenMember(PartyMemberItem member)
        {
            if (member == null)
            {
                return;
            }
            if (member.Account == null)
            {
                if (PartyTeams.CanSwap)
                {
                    OpenSwapMenu(member); // all there is to do with an empty place
                }
                return;
            }
            m_memberMenu = new UiMenu(this, null, GoBack);
            if (member.Status == BaconParty.Status.Spectate)
            {
                m_memberMenu.AddOption(GameStrings.Get("GLOBAL_SPECTATE"), () => Spectate(member.Account));
            }
            if (Party.IsPartyLeader() && DemoMgr.Get().GetMode() != DemoMode.BLIZZCON_BATTLEGROUNDS_DUOS && BattleNet.GetMyGameAccountId() != member.Account)
            {
                m_memberMenu.AddOption(GameStrings.Get("GLOBAL_FRIENDLIST_BATTLEGROUNDS_PARTY_KICK"), () => Party.KickPlayerFromParty(member.Account));
            }
            if (PartyTeams.CanSwap && PartyTeams.HasTeams(m_target))
            {
                m_memberMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PARTY_SWAP", "Swap with another player"), () => OpenSwapMenu(member));
            }
            if (m_memberMenu.GetNumItems() > 0)
            {
                m_member = member;
                m_state = State.Member;
                m_memberMenu.StartReading();
            }
        }

        private static PartyManager Party => PartyManager.Get();

        // ---- Swapping two players

        private void OpenSwapMenu(PartyMemberItem member)
        {
            if (member == null || !PartyTeams.InDuos)
            {
                return; // no teams in solo
            }
            if (!PartyTeams.CanSwap)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PARTY_SWAP_LEADER_ONLY", "Only the party's leader can change the teams"));
                return;
            }
            var others = OthersFor(member);
            if (others.Count == 0)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PARTY_SWAP_ONE_TEAM", "There's no other team to swap with"));
                return;
            }
            m_member = member;
            m_swapMenu = new UiList<PartyMemberItem>(this, others);
            m_swapMenu.SetGoBackAction(GoBack);
            m_state = State.Swap;
            Ui.Output(this, member.Account != null
                ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PARTY_SWAP_WITH", "Swap {0} with", member.Name)
                : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PARTY_SWAP_MOVE_TO", "Move to team {0}", member.Team));
            m_swapMenu.StartReading();
        }

        // Who can change places with them, and the empty places they can go to; for an empty place, who can come there.
        // Not where nobody would play with someone else than before.
        private List<PartyMemberItem> OthersFor(PartyMemberItem member)
        {
            var members = Members();
            member = members.Find(member.Equals); // where they are now (null: they've just left)
            var taken = PartyTeams.Taken(PartyTeams.Players(m_target));
            return members.FindAll(other => member != null && DuosTeams.SwapChangesTeams(taken, member.Place, other.Place));
        }

        // Someone joined, left or was moved while it's open
        private void UpdateSwapMenu()
        {
            var others = OthersFor(m_member);
            if (others.Count == 0)
            {
                GoBack(); // everyone else has left
                return;
            }
            var on = m_swapMenu.GetItemBeingRead();
            m_swapMenu.UpdateItems(others, preserveFocus: true);
            if (!on.Equals(m_swapMenu.GetItemBeingRead()))
            {
                m_swapMenu.StartReading(); // Enter would now choose someone else
            }
        }

        private void SwapWith(PartyMemberItem other)
        {
            var members = Members();
            var member = members.Find(m_member.Equals);
            other = members.Find(other.Equals);
            if (member == null || other == null || PartyTeams.IsBusy(m_target))
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            m_state = State.Members;
            var teams = PartyTeams.Swap(m_target, member.Place, other.Place);
            ModLog.Info($"duos party: swapped places {member.Place + 1} and {other.Place + 1}" + (teams == null ? ", but nobody was moved" : ""));
            UpdateMembers();
            var moved = member.Account != null ? member : other;
            m_members.ContinueSilentlyFrom(m_members.Items.FindIndex(moved.Equals));
            Ui.Output(this, teams ?? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PARTY_SWAP_FAILED", "The teams didn't change"));
        }

        // As the game's own Spectate button: its click blocker goes on first (the game takes it off again when it's
        // done), so a second press can't start a second one
        private void Spectate(BnetGameAccountId player)
        {
            if (GameUi.IsOn(m_target.m_ClickBlocker))
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            GameUi.PressOnce(this, () =>
            {
                if (Reflect.Call(m_target, "SpectatePlayerWithAnimations", player) is IEnumerator spectate)
                {
                    m_target.m_ClickBlocker.SetActive(true);
                    m_target.StartCoroutine(spectate);
                }
            });
        }

        public void HandlePopupInput()
        {
            if (m_members == null || !Party.IsInBattlegroundsParty())
            {
                Ui.HideUI(this); // another lobby, or no party any more: you left it, were removed, or its leader left
            }
            else if (m_state == State.Member)
            {
                m_memberMenu.HandlePopupInput();
            }
            else if (m_state == State.Swap)
            {
                if (KeyBinding.CONFIRM.IsPressed())
                {
                    SwapWith(m_swapMenu.GetItemBeingRead());
                }
                else
                {
                    m_swapMenu.HandlePopupInput();
                }
            }
            else if (KeyBinding.CONFIRM.IsPressed())
            {
                OpenMember(m_members.GetItemBeingRead());
            }
            else if (KeyBinding.SPACE.IsPressed())
            {
                OpenSwapMenu(m_members.GetItemBeingRead());
            }
            else
            {
                m_members.HandlePopupInput();
            }
        }

        public string GetPopupHelp()
        {
            switch (m_state)
            {
                case State.Member:
                    return m_memberMenu.GetHelp();
                case State.Swap:
                    return SpokenText.CombineSentences(m_member.Account != null
                        ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PARTY_SWAP_HELP", "Choose who {0} changes places with", m_member.Name)
                        : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PARTY_SWAP_MOVE_TO_HELP", "Choose who moves to team {0}", m_member.Team), m_swapMenu.GetHelp(true));
                default:
                    return PartyTeams.CanSwap && PartyTeams.HasTeams(m_target)
                        ? SpokenText.CombineSentences(m_members.GetHelp(true), Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PARTY_HELP_SWAP", "Press {0} to swap the player you're on with one from another team", KeyBinding.SPACE))
                        : m_members.GetHelp(true);
            }
        }
    }

    // Someone joined, declined or left
    internal static class PartyNews
    {
        private static BnetPartyId s_party;
        private static float s_checkAt;
        private static Dictionary<BnetGameAccountId, bool> s_announced = new Dictionary<BnetGameAccountId, bool>();
        private static Dictionary<BnetGameAccountId, bool> s_last = new Dictionary<BnetGameAccountId, bool>();

        internal static void Reset()
        {
            s_announced.Clear();
            s_last.Clear();
            s_checkAt = 0;
        }

        // Only the leader is guaranteed a redraw on a readiness change. Sample the
        // other clients too, but let a change settle across two polls before speaking.
        internal static void Frame()
        {
            float now = UnityEngine.Time.realtimeSinceStartup;
            if (now < s_checkAt) return;
            s_checkAt = now + 1f;
            var manager = PartyManager.Get();
            if (SceneMgr.Get()?.GetMode() != SceneMgr.Mode.BACON || manager?.IsInBattlegroundsParty() != true ||
                GameMgr.Get()?.IsFindingGame() == true || BaconParty.Get() == null)
            {
                s_announced.Clear();
                s_last.Clear();
                return;
            }
            var party = BaconParty.Get();
            var next = new Dictionary<BnetGameAccountId, bool>();
            foreach (var id in PartyTeams.Players(party))
            {
                if (id == null || id == BattleNet.GetMyGameAccountId()) continue;
                var status = PartyTeams.StatusOf(party, id);
                if (status == BaconParty.Status.Ready || status == BaconParty.Status.NotReady || status == BaconParty.Status.Spectate)
                    next[id] = status == BaconParty.Status.Ready;
            }
            Track(manager, next);
        }

        private static void Track(PartyManager manager, Dictionary<BnetGameAccountId, bool> next)
        {
            var party = manager.GetCurrentPartyId();
            if (s_party != party)
            {
                s_party = party;
                s_announced.Clear();
            }
            bool changed = false;
            foreach (var old in s_announced.Keys.Where(id => !next.ContainsKey(id)).ToList()) s_announced.Remove(old);
            foreach (var member in next)
            {
                if (!s_announced.TryGetValue(member.Key, out bool spoken))
                {
                    s_announced[member.Key] = member.Value;
                    continue;
                }
                if (spoken == member.Value || !s_last.TryGetValue(member.Key, out bool last) || last != member.Value) continue;
                s_announced[member.Key] = member.Value;
                string who = manager.GetPartyMemberName(member.Key);
                Ui.Output(null, member.Value ? Text.Get("ACCESSIBILITY_REWRITE_BG_READY", "{0} is ready", who)
                    : Text.Get("ACCESSIBILITY_REWRITE_BG_UNREADY", "{0} is no longer ready", who));
                changed |= member.Value;
            }
            s_last = next;
            if (changed && manager.IsPartyLeader() && manager.GetCurrentPartySize() > 1 && manager.GetReadyPartyMemberCount() == manager.GetCurrentPartySize())
                Ui.Output(null, Text.Get("ACCESSIBILITY_REWRITE_BG_ALL_READY", "Everyone is ready"));
        }

        internal static void Announce(PartyManager.PartyInviteEvent what, BnetGameAccountId player)
        {
            var words = WordsFor(what);
            if (words != null)
            {
                Ui.Output(null, Words.Format(words, PartyManager.Get().GetPartyMemberName(player)));
            }
        }

        private static WordKey WordsFor(PartyManager.PartyInviteEvent what)
        {
            switch (what)
            {
                case PartyManager.PartyInviteEvent.FRIEND_ACCEPTED_INVITE:
                    return WordKey.BATTLEGROUNDS_PARTY_PLAYER_JOINED;
                case PartyManager.PartyInviteEvent.FRIEND_DECLINED_INVITE:
                    return WordKey.BATTLEGROUNDS_PARTY_PLAYER_DECLINED_INVITE;
                case PartyManager.PartyInviteEvent.INVITE_EXPIRED:
                case PartyManager.PartyInviteEvent.FRIEND_LEFT:
                    return WordKey.BATTLEGROUNDS_PARTY_PLAYER_LEFT;
                default:
                    return null;
            }
        }
    }

    // Someone in the party, or in Duos the empty place beside someone who is alone
    internal class PartyMemberItem : UiItem, IEquatable<PartyMemberItem>
    {
        private readonly BaconParty m_party;
        private readonly bool m_withTeam;

        internal readonly BnetGameAccountId Account; // null: the place is empty
        internal readonly int Place;

        internal PartyMemberItem(IUiComponent parent, BaconParty party, BnetGameAccountId account, int place, bool withTeam) : base(parent)
        {
            m_party = party;
            Account = account;
            Place = place;
            m_withTeam = withTeam;
        }

        internal BaconParty.Status Status => PartyTeams.StatusOf(m_party, Account);

        internal string Name => PartyManager.Get().GetPartyMemberName(Account);

        internal int Team => DuosTeams.TeamOf(Place);

        // The same player, wherever they are now
        public bool Equals(PartyMemberItem other) => other != null && Account == other.Account && (Account != null || Place == other.Place);

        public override bool Equals(object other) => Equals(other as PartyMemberItem);

        public override int GetHashCode() => Account?.GetHashCode() ?? Place;

        // (With a team it's a sentence of its own, so that "team 2" and the "3 of 4" that follows don't run together)
        internal override List<string> GetLines()
        {
            if (Account == null)
            {
                return new List<string> { SpokenText.EndSentence(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PARTY_EMPTY_PLACE", "Empty place, team {0}", Team)) };
            }
            var lines = new List<string> { m_withTeam ? SpokenText.EndSentence(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PARTY_MEMBER", "{0}, team {1}", Name, Team)) : Name };
            var status = StatusWords();
            if (status != null)
            {
                lines.Add(Words.Get(status));
            }
            return lines;
        }

        private WordKey StatusWords()
        {
            switch (Status)
            {
                case BaconParty.Status.Waiting:
                    return WordKey.SCREEN_BATTLEGROUNDS_PARTY_MEMBER_WAITING;
                case BaconParty.Status.Ready:
                    return WordKey.SCREEN_BATTLEGROUNDS_PARTY_MEMBER_READY;
                case BaconParty.Status.NotReady:
                    return WordKey.SCREEN_BATTLEGROUNDS_PARTY_MEMBER_NOT_READY;
                case BaconParty.Status.Leader:
                    return WordKey.SCREEN_BATTLEGROUNDS_PARTY_MEMBER_LEADER;
                case BaconParty.Status.Spectate:
                    return WordKey.SCREEN_BATTLEGROUNDS_PARTY_MEMBER_SPECTATE;
                default:
                    return null;
            }
        }
    }
}
