using Blizzard.GameService.SDK.Client.Integration;
using Hearthstone.Core.Streaming;
using Hearthstone.Streaming;
using HearthstoneAccess.Core;
using PegasusShared;

namespace HearthstoneAccess
{
    // What you can do with a friend: challenge them, invite them to a Tavern Brawl, a Battlegrounds party or a
    // Mercenaries match, watch them or let them watch you, and chat. The game offers the same in the menu that opens
    // on a friend's row (FriendListFlyoutMenu), and asks the same managers what's possible.
    internal static class FriendActions
    {
        internal static void AddTo(UiMenu menu, FriendsPopup popup, BnetPlayer friend, bool isFriend)
        {
            if (GameUtils.IsTraditionalTutorialComplete())
            {
                if (isFriend || InBattlegroundsParty() || BnetNearbyPlayerMgr.Get().IsNearbyStranger(friend))
                    AddChallenges(menu, popup, friend);
                else
                    AddWatching(menu, popup, friend);
            }
            if (!isFriend) return;
            menu.AddOption(Words.Get(WordKey.UI_SOCIAL_CHAT_SEND_MESSAGE), () => OpenChat(friend));
            if (SpectatorManager.Get().IsSpectatingPlayer(friend.GetHearthstoneGameAccountId()))
            {
                menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_FRIENDS_STOP_SPECTATING", "Stop spectating"), () => ConfirmStopSpectating(popup));
            }
        }

        private static void AddChallenges(UiMenu menu, FriendsPopup popup, BnetPlayer friend)
        {
            var offer = Offer.For(friend);
            menu.AddOption(offer.Label(friend), () => Use(offer, popup, friend));
            // Being in a party does not prevent watching someone's match.
            if (offer.PartyId != null) AddWatching(menu, popup, friend);

            if (!InBattlegroundsParty() && FriendChallengeMgr.Get().CanChallenge(friend) && !BnetRecentPlayerMgr.Get().IsCurrentOpponent(friend))
            {
                if (CanBrawl(friend, out var reason) || reason != null)
                {
                    menu.AddOption(WithReason(Words.Get(WordKey.UI_SOCIAL_INVITE_TO_BRAWL), reason, friend), () => InviteToBrawl(popup, friend));
                }
                if (!PartyManager.Get().IsInBattlegroundsParty())
                {
                    menu.AddOption(WithReason(Words.Get(WordKey.UI_SOCIAL_INVITE_FRIEND_TO_BG), BattlegroundsReason(friend, false), friend),
                        () => InviteToBattlegrounds(popup, friend));
                }
                if (MercenariesWords.IsSupportEnabled())
                {
                    string label = Text.Get("ACCESSIBILITY_REWRITE_FRIENDS_CHALLENGE_MERCENARIES", "Challenge to a Mercenaries match");
                    menu.AddOption(WithReason(label, MercenariesReason(friend), friend), () =>
                    {
                        var why = MercenariesReason(friend);
                        if (why != null)
                        {
                            Ui.Output(popup, GameStrings.Format(why, friend.GetBestName()));
                            return;
                        }
                        PartyManager.Get().StartMercenariesFriendlyChallengeEntry(friend);
                        ChatMgr.Get().CloseFriendsList();
                    });
                }
            }
        }

        private static void AddWatching(UiMenu menu, FriendsPopup popup, BnetPlayer player)
        {
            var watching = Offer.Watching(player);
            if (watching != null) menu.AddOption(watching.Label(player), () => Use(watching, popup, player));
        }

        private static string WithReason(string title, string reason, BnetPlayer player) => reason == null
            ? title : SpokenText.CombineSentences(title, GameStrings.Format(reason, player.GetBestName()));

        private const string ModeUnavailable = "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_MODE_UNAVAILABLE";
        private const string NotAvailable = "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_UNAVAILABLE";
        private const string Busy = "GLOBAL_FRIENDLIST_CHALLENGE_CHALLENGEE_USER_IS_BUSY";

        private static string BattlegroundsReason(BnetPlayer player, bool inParty)
        {
            var service = FriendChallengeMgr.Get();
            if (BnetRecentPlayerMgr.Get().IsCurrentOpponent(player)) return NotAvailable;
            if ((!inParty || PartyManager.Get().CanInvite(player.GetBestGameAccountId()))
                && service.IsBattlegroundsFriendlyChallengeAvailable(player, requireLocalGameData: inParty)) return null;
            var features = NetCache.Get().GetNetObject<NetCache.NetCacheFeatures>();
            if (features?.Games?.BattlegroundsFriendlyChallenge != true) return ModeUnavailable;
            if (!GameUtils.IsBattleGroundsTutorialComplete()) return "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_BATTLEGROUNDS_LOCKED";
            if (!service.AllowBGInviteWhileInNPPGEnabled() && player.GetHearthstoneGameAccount()?.GetBattlegroundsTutorialComplete() == false)
                return "GLOBAL_FRIENDLIST_CHALLENGE_CHALLENGEE_NO_BATTLEGROUNDS_TUTORIAL_COMPLETE";
            if (inParty)
            {
                var party = PartyManager.Get();
                if (party.GetCurrentPartySize() >= party.GetMaxPartySizeByPartyType(PartyType.BATTLEGROUNDS_PARTY))
                    return "GLOBAL_FRIENDLIST_BATTLEGROUNDS_TOOLTIP_INVITE_FULL_PARTY_BODY";
            }
            return service.IsOpponentAvailable(player) ? NotAvailable : Busy;
        }

        private static string MercenariesReason(BnetPlayer player)
        {
            if (NetCache.Get().GetNetObject<NetCache.NetCacheFeatures>()?.Games?.MercenariesFriendly != true) return ModeUnavailable;
            if (!GameUtils.IsMercenariesVillageTutorialComplete() || !GameUtils.IsMercenariesPrologueBountyComplete(NetCache.Get().GetNetObject<NetCache.NetCacheMercenariesPlayerInfo>()))
                return "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_MERCS_LOCKED";
            if (player.GetHearthstoneGameAccount()?.GetMercenariesTutorialComplete() == false)
                return "GLOBAL_FRIENDLIST_CHALLENGE_CHALLENGEE_NO_MERCS_TUTORIAL_COMPLETE";
            return !BnetRecentPlayerMgr.Get().IsCurrentOpponent(player) && FriendChallengeMgr.Get().IsMercenariesFriendlyChallengeAvailable(player) ? null : NotAvailable;
        }

        internal static void OpenChat(BnetPlayer friend)
        {
            FriendMgr.Get().SetSelectedFriend(friend);
            GameUi.ClickSound();
            ChatMgr.Get().OnFriendListFriendSelected(friend);
        }

        private enum Kind
        {
            Challenge,
            PartyInvite,
            SuggestPartyInvite,
            RemoveFromParty,
            RevokeInvite,
            Spectate,
            RemoveSpectator,
            InviteToWatch, // or to see both hands, for someone watching your opponent
            InvitedToWatch,
            Nothing,
        }

        // The first thing in the menu: what makes most sense with this friend right now, with the game's own words for
        // it, and whether it's possible
        private class Offer
        {
            internal readonly Kind Kind;
            internal readonly BnetPartyId PartyId;
            internal BnetGameAccountId Target { get; private set; }
            internal bool WatchOnly { get; private set; }
            internal readonly bool Possible;
            private readonly string m_title; // GameStrings keys
            private readonly string m_description;

            private Offer(Kind kind, bool possible, string title, string description, BnetPartyId partyId = null)
            {
                Kind = kind;
                PartyId = partyId;
                Possible = possible;
                m_title = title;
                m_description = description;
            }

            internal string Label(BnetPlayer friend)
            {
                switch (Kind)
                {
                    case Kind.Challenge:
                    case Kind.PartyInvite:
                    case Kind.SuggestPartyInvite:
                        return Possible ? Format(m_title, friend) : SpokenText.CombineSentences(Format(m_title, friend), Description(friend));
                    case Kind.RemoveFromParty:
                        return GameStrings.Get("GLOBAL_FRIENDLIST_BATTLEGROUNDS_PARTY_KICK");
                    case Kind.RevokeInvite:
                        return Text.Get("ACCESSIBILITY_REWRITE_FRIENDS_CANCEL_INVITE", "Cancel party invitation");
                    case Kind.Spectate:
                    case Kind.InvitedToWatch:
                        return GameStrings.Get("GLOBAL_SPECTATE");
                    case Kind.RemoveSpectator:
                    case Kind.InviteToWatch:
                        return Description(friend);
                    default:
                        return Words.Format(WordKey.UI_SOCIAL_FRIEND_NO_CHALLENGE, FriendUtils.GetFriendListName(friend, addColorTags: false));
                }
            }

            internal string Description(BnetPlayer friend) => Format(m_description, friend);

            private static string Format(string key, BnetPlayer friend)
            {
                if (UniversalInputManager.Get().IsTouchMode() && GameStrings.HasKey(key + "_TOUCH"))
                {
                    key += "_TOUCH";
                }
                return GameStrings.Format(key, friend.GetBestName());
            }

            internal static Offer For(BnetPlayer friend)
            {
                var id = friend.GetBestGameAccountId();
                var offer = Choose(friend, id);
                offer.Target = id;
                return offer;
            }

            private static Offer Choose(BnetPlayer friend, BnetGameAccountId id)
            {
                var party = PartyManager.Get();
                if (InBattlegroundsParty() && id != null && id != BattleNet.GetMyGameAccountId())
                {
                    if (party.CanKick(id))
                    {
                        var kind = party.IsPlayerPendingInCurrentParty(id) ? Kind.RevokeInvite : Kind.RemoveFromParty;
                        return new Offer(kind, true, "GLOBAL_FRIENDLIST_BATTLEGROUNDS_TOOLTIP_KICK_HEADER",
                            "GLOBAL_FRIENDLIST_BATTLEGROUNDS_TOOLTIP_KICK_BODY", party.GetCurrentPartyId());
                    }
                    if (!party.IsPlayerInCurrentPartyOrPending(id))
                    {
                        var kind = party.IsPartyLeader() ? Kind.PartyInvite : Kind.SuggestPartyInvite;
                        var why = BattlegroundsReason(friend, true);
                        return new Offer(kind, why == null, "GLOBAL_FRIENDLIST_BATTLEGROUNDS_TOOLTIP_INVITE_HEADER",
                            why ?? "GLOBAL_FRIENDLIST_BATTLEGROUNDS_TOOLTIP_INVITE_BODY", party.GetCurrentPartyId());
                    }
                    if (!party.IsPartyLeader())
                    {
                        return new Offer(Kind.Nothing, false, "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_HEADER", "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_BATTLEGROUNDS_PARTY_MEMBER");
                    }
                }
                return ForWatching(friend, friend.GetHearthstoneGameAccountId()) ?? ForChallenge(friend);
            }

            private static Offer ForWatching(BnetPlayer friend, BnetGameAccountId id)
            {
                if (id == null) return null;
                var spectators = SpectatorManager.Get();
                if (spectators.HasInvitedMeToSpectate(id))
                {
                    return new Offer(Kind.Spectate, true, "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_AVAILABLE_HEADER", "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_RECEIVED_INVITE_TEXT");
                }
                if (spectators.CanSpectate(friend))
                {
                    return new Offer(Kind.Spectate, true, "", "");
                }
                if (spectators.IsSpectatingMe(id))
                {
                    return new Offer(Kind.RemoveSpectator, true, "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_KICK_HEADER", "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_KICK_TEXT");
                }
                if (spectators.CanInviteToSpectateMyGame(id))
                {
                    return spectators.IsPlayerSpectatingMyGamesOpposingSide(id)
                        ? new Offer(Kind.InviteToWatch, true, "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_INVITE_OTHER_SIDE_HEADER", "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_INVITE_OTHER_SIDE_TEXT")
                        : new Offer(Kind.InviteToWatch, true, "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_INVITE_HEADER", "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_INVITE_TEXT");
                }
                if (spectators.IsInvitedToSpectateMyGame(id))
                {
                    return new Offer(Kind.InvitedToWatch, false, "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_INVITED_HEADER", "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_INVITED_TEXT");
                }
                if (spectators.IsSpectatingPlayer(id))
                {
                    return new Offer(Kind.Nothing, false, "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_SPECTATING_HEADER", "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_SPECTATING_TEXT");
                }
                if (spectators.HasPreviouslyKickedMeFromGame(id, SpectatorManager.GetSpectatorGameHandleFromPlayer(friend)))
                {
                    return new Offer(Kind.Spectate, false, "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_PREVIOUSLY_KICKED_HEADER", "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_PREVIOUSLY_KICKED_TEXT");
                }
                return null;
            }

            internal static Offer Watching(BnetPlayer player)
            {
                var id = player.GetHearthstoneGameAccountId();
                var result = ForWatching(player, id);
                if (result == null) return null;
                result.Target = id;
                result.WatchOnly = true;
                return result;
            }

            private static Offer ForChallenge(BnetPlayer friend)
            {
                string why = null;
                if (!FriendChallengeMgr.Get().AmIAvailable())
                {
                    why = BnetPresenceMgr.Get().GetMyPlayer().IsAppearingOffline()
                        ? "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_IM_APPEARING_OFFLINE"
                        : "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_IM_UNAVAILABLE";
                }
                else if (!FriendChallengeMgr.Get().CanChallenge(friend))
                {
                    why = "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_THEYRE_UNAVAILABLE";
                }
                else if (BnetRecentPlayerMgr.Get().IsCurrentOpponent(friend))
                {
                    why = NotAvailable;
                }
                else if (NetCache.Get().GetNetObject<NetCache.NetCacheFeatures>()?.Games?.Friendly != true)
                {
                    why = ModeUnavailable;
                }
                else if (friend.GetHearthstoneGameAccount()?.GetTutorialBeaten() < 1)
                {
                    why = "GLOBAL_FRIENDLIST_CHALLENGE_CHALLENGEE_NO_HEARTHSTONE_TUTORIAL_COMPLETE";
                }
                else if (!FriendChallengeMgr.Get().IsHearthstoneFriendlyChallengeAvailable(friend))
                {
                    why = NotAvailable;
                }
                return new Offer(Kind.Challenge, why == null, "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_HEADER", why ?? "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_AVAILABLE");
            }
        }

        // A new party or a change of leader can change what Enter sends, even when the label still says Invite.
        private static bool CanUse(Offer selected, FriendsPopup popup, BnetPlayer friend)
        {
            var offer = selected.WatchOnly ? Offer.Watching(friend) : Offer.For(friend);
            if (offer == null)
            {
                popup.ReadFriendMenu(friend);
                return false;
            }
            ModLog.Detail($"friend menu: {selected.Kind}, now {offer.Kind}, {(offer.Possible ? "possible" : "not possible")}");
            if (offer.Kind != selected.Kind || offer.PartyId != selected.PartyId || offer.Target != selected.Target || offer.Possible != selected.Possible)
            {
                // Things have changed since the menu was read (they started a game, say): it's read again
                if (selected.Kind == Kind.RemoveSpectator)
                {
                    Ui.Output(popup, Text.Get("ACCESSIBILITY_REWRITE_FRIENDS_NOT_WATCHING", "{0} isn't watching you any more", friend.GetBestName()));
                }
                popup.ReadFriendMenu(friend);
                return false;
            }
            if (!offer.Possible)
            {
                Ui.Output(popup, offer.Description(friend));
                return false;
            }
            return true;
        }

        private static void Use(Offer offer, FriendsPopup popup, BnetPlayer friend)
        {
            if (!CanUse(offer, popup, friend))
            {
                return;
            }
            switch (offer.Kind)
            {
                case Kind.Challenge:
                    ShowChallengeMenu(offer, popup, friend);
                    break;
                case Kind.PartyInvite:
                case Kind.SuggestPartyInvite:
                    InviteToParty(offer, popup, friend);
                    break;
                case Kind.RemoveFromParty:
                case Kind.RevokeInvite:
                    PartyManager.Get().KickPlayerFromParty(offer.Target);
                    popup.ReadFriendsAgain();
                    break;
                case Kind.Spectate:
                    SpectatorManager.Get().SpectatePlayer(friend);
                    ChatMgr.Get().CloseFriendsList();
                    break;
                case Kind.RemoveSpectator:
                    ConfirmRemoveSpectator(popup, friend);
                    break;
                case Kind.InviteToWatch:
                    SpectatorManager.Get().InviteToSpectateMe(friend);
                    Ui.Output(popup, Text.Get("ACCESSIBILITY_REWRITE_FRIENDS_INVITED_TO_WATCH", "Invited {0} to watch your games", friend.GetBestName()));
                    break;
            }
        }

        private static bool InBattlegroundsParty()
        {
            return PartyManager.Get().IsInBattlegroundsParty() && !SceneMgr.Get().IsInGame() && !GameMgr.Get().IsFindingGame();
        }

        // ---- Hearthstone

        private static void ShowChallengeMenu(Offer offer, FriendsPopup popup, BnetPlayer friend)
        {
            void Choose(FormatType format)
            {
                if (CanUse(offer, popup, friend))
                {
                    Challenge(friend, format);
                }
            }
            var menu = new UiMenu(popup, "", popup.ReadFriendsAgain);
            menu.AddOption(Words.Get(WordKey.GLOBAL_STANDARD), () => Choose(FormatType.FT_STANDARD));
            if (CollectionManager.Get().ShouldAccountSeeStandardWild())
            {
                menu.AddOption(Words.Get(WordKey.GLOBAL_WILD), () => Choose(FormatType.FT_WILD));
            }
            popup.ShowFriendMenu(menu);
        }

        private static void Challenge(BnetPlayer friend, FormatType format)
        {
            if (CollectionManager.Get().AccountHasValidDeck(format))
            {
                FriendChallengeMgr.Get().SetChallengeMethod(FriendChallengeMgr.ChallengeMethod.FROM_FRIEND_LIST);
                FriendChallengeMgr.Get().SendChallenge(friend, format, enableDeckShare: true);
            }
            else
            {
                DialogManager.Get().ShowPopup(new AlertPopup.PopupInfo
                {
                    m_headerText = GameStrings.Get("GLOBAL_FRIEND_CHALLENGE_HEADER"),
                    m_text = GameStrings.Get(format == FormatType.FT_STANDARD
                        ? "GLOBAL_FRIENDLIST_CHALLENGE_CHALLENGER_NO_STANDARD_DECK"
                        : "GLOBAL_FRIENDLIST_CHALLENGE_CHALLENGER_NO_DECK"),
                    m_showAlertIcon = true,
                    m_responseDisplay = AlertPopup.ResponseDisplay.OK,
                });
            }
            ChatMgr.Get().CloseFriendsList();
        }

        // ---- Tavern Brawl

        // Without a reason when brawls can't be offered at all
        private static bool CanBrawl(BnetPlayer friend, out string reason)
        {
            const BrawlType brawl = BrawlType.BRAWL_TYPE_TAVERN_BRAWL;
            var brawls = TavernBrawlManager.Get();
            var mission = brawls.GetMission(brawl);
            reason = null;
            // (No friendly challenges to a Heroic Brawl)
            if (mission?.tavernBrawlSpec?.GameContentSeason?.Scenarios == null || mission.brawlMode == TavernBrawlMode.TB_MODE_HEROIC || BnetRecentPlayerMgr.Get().IsCurrentOpponent(friend)
                || !FriendChallengeMgr.Get().IsHearthstoneFriendlyChallengeAvailable(friend))
            {
                return false;
            }
            if (!brawls.HasUnlockedTavernBrawl(brawl))
            {
                reason = "GLOBAL_FRIENDLIST_CHALLENGE_CHALLENGER_TAVERN_BRAWL_LOCKED";
            }
            else if (!brawls.IsTavernBrawlActive(brawl))
            {
                reason = "GLOBAL_FRIENDLIST_CHALLENGE_TOOLTIP_NO_TAVERN_BRAWL";
            }
            else if (!brawls.CanChallengeToTavernBrawl(brawl))
            {
                reason = "GLOBAL_FRIENDLIST_CHALLENGE_TOOLTIP_TAVERN_BRAWL_NOT_CHALLENGEABLE";
            }
            else if (mission.canCreateDeck && !brawls.HasValidDeck(brawl))
            {
                reason = "GLOBAL_FRIENDLIST_CHALLENGE_CHALLENGER_NO_TAVERN_BRAWL_DECK";
            }
            return reason == null;
        }

        private static void InviteToBrawl(FriendsPopup popup, BnetPlayer friend)
        {
            if (!CanBrawl(friend, out var reason))
            {
                Ui.Output(popup, GameStrings.Format(reason ?? NotAvailable, friend.GetBestName()));
                return;
            }
            TavernBrawlManager.Get().CurrentBrawlType = BrawlType.BRAWL_TYPE_TAVERN_BRAWL;
            var mission = TavernBrawlManager.Get().CurrentMission();
            FriendChallengeMgr.Get().SendTavernBrawlChallenge(friend, BrawlType.BRAWL_TYPE_TAVERN_BRAWL, mission.seasonId, mission.SelectedBrawlLibraryItemId);
            ChatMgr.Get().CloseFriendsList();
            FollowBrawlInvite(mission);
        }

        // A 2v2 brawl is played from the brawl screen. The game takes the friend who accepts there (AcceptChallenge),
        // but whoever sent the invite is only set up by the screen itself (TavernBrawlDisplay), so from anywhere else
        // the friend waited alone. When they accept, you're taken there too; it picks the challenge up as it loads.
        private static bool s_followingBrawlInvite;

        private static void FollowBrawlInvite(TavernBrawlMission mission)
        {
            if (GameUtils.Is2v2Scenario(mission.missionId) && SceneMgr.Get().GetMode() != SceneMgr.Mode.TAVERN_BRAWL && !s_followingBrawlInvite)
            {
                s_followingBrawlInvite = FriendChallengeMgr.Get().AddChangedListener(OnBrawlInviteChanged);
            }
        }

        private static void OnBrawlInviteChanged(FriendChallengeEvent change, BnetPlayer player, FriendlyChallengeData challenge, object userData)
        {
            switch (change)
            {
                case FriendChallengeEvent.OPPONENT_ACCEPTED_CHALLENGE:
                    StopFollowingBrawlInvite();
                    var scenes = SceneMgr.Get();
                    if (scenes.GetMode() != SceneMgr.Mode.TAVERN_BRAWL && !scenes.IsModeRequested(SceneMgr.Mode.TAVERN_BRAWL) && !scenes.IsInGame())
                    {
                        ModLog.Info("brawl invite accepted: going to the brawl screen");
                        scenes.SetNextMode(SceneMgr.Mode.TAVERN_BRAWL);
                    }
                    break;
                case FriendChallengeEvent.OPPONENT_DECLINED_CHALLENGE:
                case FriendChallengeEvent.OPPONENT_RESCINDED_CHALLENGE:
                case FriendChallengeEvent.OPPONENT_CANCELED_CHALLENGE:
                case FriendChallengeEvent.I_RESCINDED_CHALLENGE:
                case FriendChallengeEvent.QUEUE_CANCELED:
                case FriendChallengeEvent.OPPONENT_REMOVED_FROM_FRIENDS:
                    StopFollowingBrawlInvite();
                    break;
            }
        }

        private static void StopFollowingBrawlInvite()
        {
            FriendChallengeMgr.Get().RemoveChangedListener(OnBrawlInviteChanged);
            s_followingBrawlInvite = false;
        }

        // ---- Battlegrounds (FriendListFlyoutMenu.OnBattlegroundsButtonReleased and OnInviteToPartyButtonReleased)

        private static void InviteToParty(Offer offer, FriendsPopup popup, BnetPlayer friend)
        {
            const PartyType battlegrounds = PartyType.BATTLEGROUNDS_PARTY;
            var party = PartyManager.Get();
            ModLog.Info($"Battlegrounds invite: {offer.Kind}, size {party.GetCurrentPartySize()}");
            if (offer.Kind == Kind.SuggestPartyInvite)
            {
                party.SendInviteSuggestion(battlegrounds, friend.GetBestGameAccountId());
            }
            else if (party.GetCurrentPartySize() >= party.GetBattlegroundsMaxRankedPartySize() && !party.IsInPrivateBattlegroundsParty())
            {
                ConfirmPrivateParty(offer, popup, friend);
                return;
            }
            else
            {
                party.SendInvite(battlegrounds, friend.GetBestGameAccountId());
            }
            ChatMgr.Get().CloseFriendsList();
        }

        private static void InviteToBattlegrounds(FriendsPopup popup, BnetPlayer friend)
        {
            // This separate menu row starts a new party. It can't invite someone into a party joined since.
            if (PartyManager.Get().IsInBattlegroundsParty())
            {
                popup.ReadFriendMenu(friend);
                return;
            }
            if (BattlegroundsReason(friend, false) is string reason)
            {
                ModLog.Info("Battlegrounds invite: not available for this friend");
                Ui.Output(popup, GameStrings.Format(reason, friend.GetBestName()));
                return;
            }
            // The initial invite is offered even before the mode's files are installed.
            // Only leave the current scene when the client can actually enter the lobby.
            var downloads = GameDownloadManagerProvider.Get();
            if (downloads == null || !downloads.IsModuleReadyToPlay(DownloadTags.Content.Bgs))
            {
                var box = Box.Get();
                if (downloads == null || box == null || !box.HandleBattleGroundDownloadRequired("GLUE_BACON_INVITE_NEW_PLAYER_DOWNLOAD"))
                    Ui.Output(popup, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            GameMgr.Get().SetPendingAutoConcede(pendingAutoConcede: true);
            if (CollectionManager.Get().IsInEditMode())
            {
                CollectionManager.Get().GetEditedDeck()?.SendChanges(CollectionDeck.ChangeSource.NavigateToSceneForPartyChallenge);
            }
            SceneMgr.Get().SetNextMode(SceneMgr.Mode.BACON);
            PartyInvites.SendFromLobby(friend); // once it's open
            ChatMgr.Get().CloseFriendsList();
        }

        private static void ConfirmPrivateParty(Offer offer, FriendsPopup popup, BnetPlayer friend)
        {
            DialogManager.Get().ShowPopup(new AlertPopup.PopupInfo
            {
                m_headerText = GameStrings.Get("GLUE_BACON_PRIVATE_PARTY_TITLE"),
                m_text = GameStrings.Format("GLUE_BACON_PRIVATE_PARTY_WARNING", PartyManager.Get().GetBattlegroundsMaxRankedPartySize()),
                m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL,
                m_confirmText = GameStrings.Get("GLUE_COLLECTION_DECK_COMPLETE_POPUP_CONFIRM"),
                m_cancelText = GameStrings.Get("GLUE_COLLECTION_DECK_COMPLETE_POPUP_CANCEL"),
                m_responseCallback = (response, userData) =>
                {
                    if (response == AlertPopup.Response.CONFIRM)
                    {
                        if (!CanUse(offer, popup, friend))
                        {
                            return;
                        }
                        PartyManager.Get().SetBattlegroundsPrivateParty(isPrivate: true);
                        PartyManager.Get().SendInvite(PartyType.BATTLEGROUNDS_PARTY, friend.GetBestGameAccountId());
                    }
                    popup.ReadFriendsAgain();
                },
            });
        }

        // ---- Spectating

        private static void ConfirmRemoveSpectator(FriendsPopup popup, BnetPlayer friend)
        {
            DialogManager.Get().ShowPopup(new AlertPopup.PopupInfo
            {
                m_headerText = GameStrings.Get("GLOBAL_SPECTATOR_KICK_PROMPT_HEADER"),
                m_text = GameStrings.Format("GLOBAL_SPECTATOR_KICK_PROMPT_TEXT", FriendUtils.GetUniqueName(friend)),
                m_showAlertIcon = true,
                m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL,
                m_responseCallback = (response, userData) =>
                {
                    ModLog.Info($"remove spectator prompt answered: {response}");
                    if (response == AlertPopup.Response.CONFIRM)
                    {
                        SpectatorManager.Get().KickSpectator(friend, regenerateSpectatorPassword: true);
                    }
                    popup.ReadFriendsAgain();
                },
            });
        }

        private static void ConfirmStopSpectating(FriendsPopup popup)
        {
            if (GameMgr.Get().IsFindingGame() || SceneMgr.Get().IsTransitioning() || GameMgr.Get().IsTransitionPopupShown())
            {
                return;
            }
            DialogManager.Get().ShowPopup(new AlertPopup.PopupInfo
            {
                m_headerText = GameStrings.Get("GLOBAL_SPECTATOR_LEAVE_PROMPT_HEADER"),
                m_text = GameStrings.Get("GLOBAL_SPECTATOR_LEAVE_PROMPT_TEXT"),
                m_showAlertIcon = true,
                m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL,
                m_responseCallback = (response, userData) =>
                {
                    if (response == AlertPopup.Response.CONFIRM)
                    {
                        SpectatorManager.Get().LeaveSpectatorMode();
                        ChatMgr.Get().CloseFriendsList();
                    }
                    else
                    {
                        popup.ReadFriendsAgain();
                    }
                },
            });
        }
    }
}
