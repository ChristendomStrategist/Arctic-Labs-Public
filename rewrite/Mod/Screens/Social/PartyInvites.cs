using System.Linq;
using Blizzard.GameService.SDK.Client.Integration;
using HearthstoneAccess.Core;
using PegasusShared;
using UnityEngine;

namespace HearthstoneAccess
{
    // Party invites that meet each other, or come to nothing. On its own the game gets lost when two friends invite each
    // other to Battlegrounds at about the same time (23 December 2026). Each has made a party to invite the other to, and
    // a game in a party declines every invite by itself. With that your party of one breaks up, and the number of the
    // invite that's still on your screen goes with it. Accept then answers an invite without a number, which fails without
    // a word, but the game counts you in their party from there on and tells your friends so: nobody can invite you, and
    // you can't invite anybody, until Hearthstone is started again.
    // So your invite doesn't go out while theirs is there, one of two that cross on the way gives way, your answer goes to
    // the invite on the screen, and a party you never got into is left again.
    internal static class PartyInvites
    {
        private const PartyType Battlegrounds = PartyType.BATTLEGROUNDS_PARTY;

        private static PartyManager Party => PartyManager.Get();

        // Every frame (AccessBehaviour.Frame)
        internal static void Frame(float now)
        {
            if (s_waiting != null)
            {
                SendWhenReady(now);
            }
            else if (s_invited != null)
            {
                CheckInvited(now);
            }
            if (s_acceptLater && !IsMakingParty)
            {
                s_acceptLater = false;
                Reflect.Call(Party, "OnInviteReceivedDialogResponse", true);
            }
            if (s_joining != null)
            {
                CheckJoined(now);
            }
        }

        // ---- Yours, sent once the lobby is open
        //
        // The game sends the invite at once, but the lobby leaves a party of one as it opens (BaconParty.ReconcileWhenReady),
        // and a new party counts as one until the server has the invite: the game would break it up, and the friend would be
        // told the invite was invalid. So the invite goes out a frame after the lobby's party panel has loaded, when the
        // lobby has made its check. If the panel hasn't loaded 30 seconds after the lobby began to open, it goes out anyway:
        // the lobby makes the check only once it has. Going somewhere else drops it, and a newer one replaces it.

        private static BnetPlayer s_waiting;
        private static float s_lobbyOpenedAt;
        private static float s_readyAt;
        private static int s_readyFrame;

        // Where the game stands with the one that went out: it makes a party first, and invites them once it has one
        private static BnetPlayer s_invited;
        private static float s_invitedAt;
        private static bool s_partyMade;
        private static bool s_cantInvite;

        internal static void SendFromLobby(BnetPlayer friend)
        {
            if (s_waiting != null)
            {
                ModLog.Info("Battlegrounds invite: replaces the one waiting for the lobby");
            }
            s_waiting = friend;
            s_invited = null;
            s_lobbyOpenedAt = -1f;
            s_readyAt = -1f;
            s_readyFrame = -1;
        }

        private static void SendWhenReady(float now)
        {
            var scenes = SceneMgr.Get();
            var mode = scenes?.GetMode();
            var next = scenes?.GetNextMode();
            if (next != SceneMgr.Mode.BACON && (mode != SceneMgr.Mode.BACON || next != SceneMgr.Mode.INVALID))
            {
                Drop("the lobby didn't open");
                return;
            }
            if (mode != SceneMgr.Mode.BACON)
            {
                return; // on the way
            }
            if (s_lobbyOpenedAt < 0f)
            {
                s_lobbyOpenedAt = now;
            }
            var lobby = BaconParty.Get();
            bool ready = lobby != null && Reflect.Call(lobby, "IsLoadedAndReady") is bool loaded && loaded;
            if (!ready && now - s_lobbyOpenedAt < 30f)
            {
                return;
            }
            if (s_readyFrame < 0)
            {
                s_readyFrame = Time.frameCount;
                s_readyAt = now;
            }
            if (ready && Time.frameCount == s_readyFrame)
            {
                return;
            }
            var friend = s_waiting;
            var id = friend.GetBestGameAccountId();
            if (PartyOnScreen is BnetPartyId asked)
            {
                if (BnetParty.GetReceivedInviteFrom(id, Battlegrounds)?.PartyId == asked)
                {
                    Drop("theirs is on the screen");
                }
                return; // someone else's: yours waits for your answer
            }
            if (Party.IsInParty() && !Party.IsPartyLeader())
            {
                Drop("you joined a party");
                return;
            }
            if (!Party.CanInvite(Battlegrounds, id))
            {
                // They may have just made a party to invite you to: theirs is on its way then
                if (now - s_readyAt >= 5f)
                {
                    Drop("they can't be invited");
                    CantInvite(friend);
                }
                return;
            }
            s_waiting = null;
            ModLog.Info(ready ? "Battlegrounds invite: sent, the lobby is ready" : "Battlegrounds invite: sent, the lobby's party panel didn't load in 30 seconds");
            if (!Party.IsInParty())
            {
                s_invited = friend;
                s_invitedAt = now;
                s_partyMade = false;
                s_cantInvite = false;
            }
            Party.SendInvite(Battlegrounds, id);
        }

        private static void Drop(string why)
        {
            ModLog.Info("Battlegrounds invite: not sent, " + why);
            s_waiting = null;
        }

        private static void CantInvite(BnetPlayer friend) => Ui.Output(null,
            Text.Get("ACCESSIBILITY_REWRITE_FRIENDS_CANT_INVITE_BATTLEGROUNDS", "You can't invite {0} to Battlegrounds right now", friend.GetBestName()));

        // The game made the party (PartyInviteEvent.I_CREATED_PARTY) and invites them next, unless they can't be invited any
        // more: then it says nothing, and you'd be left in a party on your own, which nobody could invite you out of
        internal static void OnPartyMade()
        {
            s_partyMade = true;
            s_cantInvite = s_invited != null && !Party.CanInvite(Battlegrounds, s_invited.GetBestGameAccountId());
        }

        private static void CheckInvited(float now)
        {
            if (!s_cantInvite && now - s_invitedAt < 10f)
            {
                return;
            }
            var friend = s_invited;
            s_invited = null;
            if (!IsAlone)
            {
                return;
            }
            ModLog.Info("Battlegrounds invite: the game made the party, but invited nobody");
            Leave();
            if (s_cantInvite)
            {
                SendFromLobby(friend); // theirs may be on its way
            }
            else
            {
                CantInvite(friend);
            }
        }

        // ---- Theirs

        private static BnetPartyId s_joining;
        private static float s_joiningSince;
        private static bool s_acceptLater;

        // The party of the invite the game is asking you about, or null
        private static BnetPartyId PartyOnScreen => Party.Field<BnetPartyId>("m_pendingParty");

        // Before the game deals with an invite that came in (party-invite-received). It declines it if you're in a party:
        // your own, if you've just invited them. Their game does the same with yours, and both would be told that the other
        // declined. Of two such invites, the one from the player with the lower number stays.
        internal static void OnReceived(PartyInfo theirs, BnetGameAccountId from)
        {
            if (theirs.Type != Battlegrounds || !Party.IsInBattlegroundsParty() || !Party.IsPartyLeader() || Party.GetMembers().Length > 1)
            {
                return;
            }
            // It would be declined all the same while a dialog is open, or while you're finding a game
            if (PopupDisplayManager.Get().IsShowing || !BnetPresenceMgr.Get().GetMyPlayer().GetHearthstoneGameAccount().CanBeInvitedToGame())
            {
                return;
            }
            var invited = Party.GetPendingInvites().Select(invite => invite.InviteeId).ToList();
            if (invited.Count == 0 && s_invited != null && !s_cantInvite)
            {
                invited.Add(s_invited.GetBestGameAccountId()); // on its way
            }
            if (invited.Any(id => id != from) || (invited.Count > 0 && !IsLower(from, BnetPresenceMgr.Get().GetMyGameAccountId())))
            {
                return;
            }
            ModLog.Info(invited.Count > 0 ? "party invite: you invited each other, and theirs stays" : "party invite: it came while you were in a party on your own");
            s_invited = null;
            Leave();
        }

        private static bool IsLower(BnetGameAccountId a, BnetGameAccountId b) => a.High != b.High ? a.High < b.High : a.Low < b.Low;

        // Before the game takes your answer (party-invite-answered). True: it doesn't yet
        internal static bool OnAnswer(bool accept)
        {
            if (accept && IsMakingParty)
            {
                s_acceptLater = true; // your own party would take the place of theirs as soon as it's made
                return true;
            }
            var theirs = PartyOnScreen;
            if (theirs == null)
            {
                return false; // they took it back: the game says so
            }
            if (accept && Party.IsInParty() && Party.IsPartyLeader() && Party.GetMembers().Length == 1)
            {
                ModLog.Info("party invite: accepted, so the party you made on your own is left");
                s_invited = null;
                Leave();
            }
            var data = Party.Field<PartyManager.PartyData>("m_partyData");
            var invite = BnetParty.GetReceivedInvites().FirstOrDefault(received => received.PartyId == theirs);
            if (invite != null && (data.m_inviteId != invite.InviteId || data.m_type != invite.PartyType))
            {
                ModLog.Info("party invite: the game had lost which one it was");
                data.m_inviteId = invite.InviteId;
                data.m_type = invite.PartyType;
            }
            if (data.m_inviteId == 0)
            {
                ModLog.Info("party invite: it's gone");
                Party.SetField("m_pendingParty", null); // so that the game says so
                return false;
            }
            if (accept && !Party.IsInParty())
            {
                s_joining = theirs;
                s_joiningSince = Time.realtimeSinceStartup;
            }
            return false;
        }

        private static bool IsMakingParty => s_invited != null && !s_partyMade && Time.realtimeSinceStartup - s_invitedAt < 5f;

        // The game counts you in their party as soon as you accept, and nothing tells it when that failed (they had just
        // taken the invite back, say)
        private static void CheckJoined(float now)
        {
            if (Party.GetCurrentPartyId() != s_joining || BnetParty.IsInParty(s_joining))
            {
                s_joining = null;
                return;
            }
            if (now - s_joiningSince < 15f)
            {
                return;
            }
            ModLog.Info("party invite: accepted, but you never got into the party: it's left again");
            s_joining = null;
            Reflect.Call(Party, "ClearPartyData");
            FriendChallengeMgr.Get().UpdateMyAvailability();
            DialogManager.Get().ShowPopup(new AlertPopup.PopupInfo
            {
                m_headerText = GameStrings.Get("GLUE_BACON_EXPIRED_INVITE_HEADER"),
                m_text = GameStrings.Get("GLUE_BACON_EXPIRD_INVITE_BODY"),
                m_responseDisplay = AlertPopup.ResponseDisplay.OK,
                m_showAlertIcon = false,
            });
            // The party's screen is still waiting for its members, and the lobby would break up the next party you make
            var mode = SceneMgr.Get().GetMode();
            if (mode == SceneMgr.Mode.BACON || mode == SceneMgr.Mode.LETTUCE_FRIENDLY || mode == SceneMgr.Mode.LETTUCE_COOP)
            {
                SceneMgr.Get().SetNextMode(SceneMgr.Mode.HUB);
            }
        }

        // ---- Your own party

        private static bool IsAlone => Party.IsInBattlegroundsParty() && Party.IsPartyLeader() && Party.GetCurrentPartySize() == 1;

        private static void Leave()
        {
            var lobby = BaconParty.Get();
            if (lobby != null)
            {
                lobby.LeaveParty(); // its party panel follows
            }
            else
            {
                Party.LeaveParty();
            }
        }
    }
}
