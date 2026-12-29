using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The social menu (F4): friend requests, recent players, friends, your profile, adding and removing friends, and
    // last the order of the friends list.
    // It works from the game's own lists of your friends and requests (BnetFriendMgr, BnetRecentPlayerMgr), not from
    // the rows the game draws: those exist only for the friends on the screen.
    internal class FriendsPopup : IUiPopup
    {
        private static readonly FriendsPopup s_instance = new FriendsPopup();

        internal static FriendsPopup Get() => s_instance;

        private enum State
        {
            MainMenu,
            Friends,
            RemovingFriends,
            FriendMenu, // and what opens from it
            Requests,
            RequestMenu,
            RecentPlayers,
            Nearby,
            Profile,
        }

        private FriendListFrame m_frame;
        private State m_state;
        private UiMenu m_menu; // the one being read, whichever it is
        // Counts and even the rows can change while a list or a friend's menu is open.
        private enum Section { Requests, Recent, Nearby, Friends, Profile, Add, Recruit, Remove, Order }
        private readonly List<Section> m_sections = new List<Section>();
        private UiMenu m_mainMenu;
        private UiList<FriendItem> m_friends;
        private UiList<FriendRequestItem> m_requests;
        private BnetInvitation[] m_requestSnapshot;
        private UiList<RecentPlayerItem> m_recentPlayers;
        private State m_origin;
        private BnetPlayer m_selectedPlayer;
        private bool m_selectedFriend;
        private ProfileItem m_profile;

        internal void Open(FriendListFrame frame)
        {
            m_frame = frame;
            m_mainMenu = null;
            ReadFriendsMenu();
        }

        private void ReadFriendsMenu()
        {
            if (m_frame.IsFlyoutOpen)
            {
                m_frame.CloseFlyoutMenu();
            }
            Ui.ShowUI(this);

            int oldIndex = m_mainMenu?.GetIndex() ?? -1;
            Section? previous = oldIndex >= 0 && oldIndex < m_sections.Count ? m_sections[oldIndex] : (Section?)null;
            m_sections.Clear();
            var menu = new UiMenu(this, Words.Get(WordKey.UI_SOCIAL_MENU_NAME), BnetBar.Get().m_friendButton.TriggerRelease);
            void Add(Section section, string label, Action choose)
            {
                m_sections.Add(section);
                menu.AddOption(label, choose);
            }
            int requests = Requests.Count;
            if (requests > 0)
            {
                Add(Section.Requests, GameStrings.Format("GLOBAL_FRIENDLIST_REQUESTS_HEADER", requests), ReadRequests);
            }
            int recent = BnetRecentPlayerMgr.Get().GetRecentPlayers().Count;
            if (recent > 0)
            {
                Add(Section.Recent, GameStrings.Format("GLOBAL_FRIENDLIST_RECENT_PLAYERS_HEADER", recent), () => ReadPlayers(State.RecentPlayers));
            }
            int nearby = Players(State.Nearby).Count;
            if (nearby > 0)
                Add(Section.Nearby, GameStrings.Format("GLOBAL_FRIENDLIST_NEARBY_PLAYERS_HEADER", nearby), () => ReadPlayers(State.Nearby));
            bool haveFriends = BnetFriendMgr.Get().GetFriendCount() > 0;
            if (haveFriends)
            {
                m_sections.Add(Section.Friends);
                menu.AddOption(FriendsHeading, ReadFriends);
            }
            Add(Section.Profile, GameStrings.Get("GLUE_PROGRESSION_PROFILE_TITLE"), ReadProfile);
            if (CanAddFriends())
            {
                Add(Section.Add, GameStrings.Get("GLUE_FRIEND_LIST_ADD_FRIENDS"), m_frame.addFriendButton.TriggerRelease);
            }
            // Recruit A Friend, when the game has its button on (FriendListFrame.UpdateRAFState: not in the tutorial, a
            // temporary account or China). The game opens it once it has the data, and closes the friends list.
            if (!Hearthstone.Util.RegionUtils.IsCNLegalRegion && m_frame.Field<bool>("m_isRAFButtonEnabled"))
            {
                Add(Section.Recruit, GameStrings.Get("GLUE_RAF_TOOLTIP_HEADLINE"), () =>
                {
                    if (!RAFManager.Get().Field<bool>("m_hasRAFData"))
                    {
                        Ui.Output(this, CommonWords.GLOBAL_LOADING);
                    }
                    m_frame.rafButton.TriggerRelease();
                });
            }
            if (haveFriends)
            {
                Add(Section.Remove, GameStrings.Get("GLUE_FRIEND_LIST_REMOVE_FRIENDS"), ReadFriendsToRemove);
                // Enter goes to the next order: in Hearthstone first, alphabetical, recently played or chatted with first
                m_sections.Add(Section.Order);
                menu.AddOption(FriendsOrderLabel, () =>
                {
                    FriendsOrder = FriendsOrder == FriendsOrderKind.Game ? FriendsOrderKind.Name
                        : FriendsOrder == FriendsOrderKind.Name ? FriendsOrderKind.Recent : FriendsOrderKind.Game;
                    Ui.Output(this, FriendsOrderLabel());
                });
            }
            if (previous.HasValue)
            {
                int restored = m_sections.IndexOf(previous.Value);
                // If the section vanished, StartReading clamps the old position to the nearest surviving row.
                menu.SetIndex(restored >= 0 ? restored : oldIndex);
            }
            m_mainMenu = menu;
            Read(menu, State.MainMenu);
        }

        private void Read(UiMenu menu, State state)
        {
            m_menu = menu;
            m_state = state;
            menu.StartReading();
        }

        // The limits come from Battle.net and the game never reads them. One that isn't known is 0, so only a limit
        // that's known and reached hides the option.
        private static bool CanAddFriends()
        {
            var friends = BnetFriendMgr.Get();
            int limit = friends.Field<int>("m_maxFriends");
            int sentLimit = friends.Field<int>("m_maxSentInvites");
            int sent = friends.Field<List<BnetInvitation>>("m_sentInvites")?.Count ?? 0;
            ModLog.Detail($"friends menu: {friends.GetFriendCount()} friends (limit {limit}), {sent} sent invites (limit {sentLimit})");
            return (limit <= 0 || friends.GetFriendCount() < limit) && (sentLimit <= 0 || sent < sentLimit);
        }

        // BnetFriendMgr reports each change. It must not close a menu about one friend, nor take the focus from a
        // dialog.
        internal void OnFriendsChanged(FriendListFrame frame, bool requestsChanged, bool friendsChanged)
        {
            if (frame != m_frame || !Ui.IsCurrentlyFocused(this))
            {
                return;
            }
            if (m_state == State.MainMenu && (requestsChanged || friendsChanged)
                || requestsChanged && (m_state == State.Requests || m_state == State.RequestMenu))
            {
                ReadFriendsMenu();
            }
        }

        internal void OnAddFriendClosed(FriendListFrame frame)
        {
            if (frame == m_frame && Ui.IsCurrentlyFocused(this))
            {
                ReadFriendsMenu();
            }
        }

        // ---- Friends, and removing them

        private static string FriendsHeading()
        {
            var friends = BnetFriendMgr.Get();
            int unread = friends.GetFriends().Count(FriendItem.HasUnread);
            string heading = GameStrings.Format("GLOBAL_FRIENDLIST_FRIENDS_HEADER_ALL_ONLINE", friends.GetOnlineFriendCount());
            return unread == 0 ? heading : Text.Get("ACCESSIBILITY_REWRITE_FRIENDS_NEW_CHATS", "{0}, {1} unread |4(conversation,conversations)", heading, unread);
        }

        private void ReadFriends()
        {
            ReadFriendsFromTop(State.Friends);
        }

        private void ReadFriendsToRemove()
        {
            ReadFriendsFromTop(State.RemovingFriends);
        }

        private void ReadFriendsFromTop(State state)
        {
            m_state = state;
            m_friends = new UiList<FriendItem>(this, SortedFriends().ConvertAll(friend => new FriendItem(this, friend)));
            m_friends.NameOf = friend => SortName(friend.Player);
            m_friends.onReadItem = ScrollTo;
            m_friends.StartReading();
        }

        // The game's list follows along, for people who can see some of the screen
        private void ScrollTo(FriendItem friend)
        {
            var list = m_frame.items;
            var rows = m_frame.Field<List<FriendListFrame.FriendListItem>>("m_allItems");
            int row = rows == null ? -1 : rows.FindIndex(r => !r.IsHeader && r.GetFriend() == friend.Player);
            if (row >= 0 && rows.Count > 1 && list.ScrollableAmount > 0f)
            {
                list.ScrollValue = row / (rows.Count - 1f);
            }
        }

        // Saved in Accessibility/macos-friends-order.txt: "game", "name" or "recent". Game (the default): the game's
        // own order, friends in Hearthstone first, then other games, then online, then offline. Name: alphabetical.
        // Recent: the friends you last played with, spectated or chatted with first, then alphabetical.
        private enum FriendsOrderKind { Game, Name, Recent }

        private static FriendsOrderKind? s_friendsOrder;

        private static FriendsOrderKind FriendsOrder
        {
            get
            {
                if (!s_friendsOrder.HasValue)
                {
                    s_friendsOrder = FriendsOrderKind.Game;
                    try
                    {
                        var path = FriendsOrderPath();
                        var saved = File.Exists(path) ? File.ReadAllText(path).Trim().ToLowerInvariant() : "";
                        if (saved == "name") s_friendsOrder = FriendsOrderKind.Name;
                        else if (saved == "recent") s_friendsOrder = FriendsOrderKind.Recent;
                    }
                    catch (Exception)
                    {
                    }
                }
                return s_friendsOrder.Value;
            }
            set
            {
                s_friendsOrder = value;
                try
                {
                    File.WriteAllText(FriendsOrderPath(), value == FriendsOrderKind.Name ? "name" : value == FriendsOrderKind.Recent ? "recent" : "game");
                }
                catch (Exception e)
                {
                    ModLog.Detail($"friends menu: couldn't save the friends order setting: {e.Message}");
                }
            }
        }

        private static string FriendsOrderLabel()
        {
            switch (FriendsOrder)
            {
                case FriendsOrderKind.Name:
                    return Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_FRIENDS_BY_NAME", "Friends list order: alphabetical");
                case FriendsOrderKind.Recent:
                    return Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_FRIENDS_BY_RECENT", "Friends list order: recently played or chatted with first");
                default:
                    return Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_FRIENDS_BY_GAME", "Friends list order: in Hearthstone first");
            }
        }

        private static string FriendsOrderPath()
        {
            return Paths.Setting("macos-friends-order.txt");
        }

        // The order is the player's choice, the social menu's last item: the game's own (friends in Hearthstone first,
        // then in other games, then online, then offline), alphabetical, or whoever you last played, watched or
        // chatted with
        private static List<BnetPlayer> SortedFriends()
        {
            var friends = new List<BnetPlayer>(BnetFriendMgr.Get().GetFriends());
            switch (FriendsOrder)
            {
                case FriendsOrderKind.Name:
                    friends.Sort(CompareNames);
                    break;
                case FriendsOrderKind.Recent:
                    friends.Sort((a, b) =>
                    {
                        int recent = b.TimeLastAddedToRecentPlayers.CompareTo(a.TimeLastAddedToRecentPlayers);
                        return recent != 0 ? recent : CompareNames(a, b);
                    });
                    break;
                default:
                    friends.Sort(FriendUtils.FriendSortCompare);
                    break;
            }
            return friends;
        }

        private static int CompareNames(BnetPlayer a, BnetPlayer b)
        {
            int names = string.Compare(SortName(a), SortName(b), StringComparison.CurrentCultureIgnoreCase);
            return names != 0 ? names : string.CompareOrdinal(a.GetBattleTag()?.GetString() ?? "", b.GetBattleTag()?.GetString() ?? "");
        }

        private static string SortName(BnetPlayer player)
        {
            return FriendUtils.GetFriendListName(player, addColorTags: false) ?? player.GetBestName() ?? "";
        }

        // Friends come, go and change place while you read. The one being read stays, on the same line.
        private void UpdateFriends()
        {
            var friends = SortedFriends();
            if (!friends.SequenceEqual(m_friends.Items.Select(item => item.Player)))
            {
                var existing = new Dictionary<BnetPlayer, FriendItem>();
                foreach (var item in m_friends.Items)
                {
                    existing[item.Player] = item;
                }
                m_friends.UpdateItems(friends.ConvertAll(friend => existing.TryGetValue(friend, out var item) ? item : new FriendItem(this, friend)),
                    preserveFocus: true);
            }
        }

        internal void ReadFriendsAgain()
        {
            if (m_origin == State.RecentPlayers || m_origin == State.Nearby) ReadPlayers(m_origin, true);
            else ReadListAgain(State.Friends);
        }

        internal void OnRemovingCanceled(FriendListFrame frame)
        {
            if (frame != m_frame) return;
            if (m_state == State.FriendMenu && m_selectedPlayer != null)
            {
                ReadFriendMenu(m_selectedPlayer);
            }
            else if (m_friends != null)
            {
                ReadListAgain(State.RemovingFriends);
            }
        }

        private void ReadListAgain(State state)
        {
            UpdateFriends();
            if (m_friends.Count == 0)
            {
                ReadFriendsMenu();
                return;
            }
            m_state = state;
            m_friends.StartReading();
        }

        internal void ReadFriendMenu(BnetPlayer friend)
        {
            if (m_state == State.Friends || m_state == State.RecentPlayers || m_state == State.Nearby) m_origin = m_state;
            m_selectedPlayer = friend;
            m_selectedFriend = BnetFriendMgr.Get().IsFriend(friend);
            var menu = new UiMenu(this, "", ReadFriendsAgain);
            FriendActions.AddTo(menu, this, friend, m_selectedFriend);
            if (m_selectedFriend)
            {
                menu.AddOption(GameStrings.Get("GLOBAL_FRIENDLIST_CHALLENGE_MENU_REMOVE_BUTTON"), () =>
                {
                    if (BnetFriendMgr.Get().IsFriend(friend)) m_frame.ShowRemoveFriendPopup(friend);
                    else ReadFriendsAgain();
                });
            }
            else if (!BnetRecentPlayerMgr.Get().IsCurrentOpponent(friend))
            {
                menu.AddOption(GameStrings.Get("GLOBAL_ADDFRIEND_BUTTON"), () => AddPlayer(friend));
            }
            string report = GameStrings.Get("GLOBAL_FRIENDLIST_CHALLENGE_MENU_REPORT_BUTTON");
            string disabled = GameStrings.Get("GLOBAL_FRIENDLIST_REPORT_TOOLTIP_CURRENTLY_UNAVAILABLE_TEXT");
            menu.AddOption(() => ReportPlayerPopup.Enabled ? report : SpokenText.CombineSentences(report, disabled), () =>
            {
                if (ReportPlayerPopup.Enabled) ReportPlayerPopup.Show(friend, ReadFriendsAgain, () => ReadFriendMenu(friend));
                else Ui.Output(this, disabled);
            });
            ShowFriendMenu(menu);
        }

        private void AddPlayer(BnetPlayer player)
        {
            string tag = player.GetBattleTag()?.GetString();
            if (string.IsNullOrEmpty(tag) || BnetRecentPlayerMgr.Get().IsCurrentOpponent(player)
                || BnetFriendMgr.Get().IsFriend(player) || !CanAddFriends())
            {
                Ui.Output(this, Words.Get(WordKey.GLOBAL_CANNOT_DO_THAT));
                return;
            }
            BnetFriendMgr.Get().SendInviteByBattleTag(tag);
            ReadFriendsAgain();
        }

        // Another menu about a friend, in place of the list
        internal void ShowFriendMenu(UiMenu menu)
        {
            Read(menu, State.FriendMenu);
        }

        // ---- Friend requests

        // The game has no list at all while Battle.net doesn't let this account get friend requests (its privacy settings,
        // and until they've arrived after the start)
        private static List<BnetInvitation> Requests => BnetFriendMgr.Get().GetReceivedInvites() ?? new List<BnetInvitation>();

        private void ReadRequests()
        {
            m_requestSnapshot = Requests.ToArray();
            if (m_requestSnapshot.Length == 0)
            {
                ReadFriendsMenu();
                return;
            }
            m_state = State.Requests;
            var requests = m_requestSnapshot.OrderBy(invite => invite.GetTargetName(), StringComparer.CurrentCultureIgnoreCase);
            m_requests = new UiList<FriendRequestItem>(this, requests.Select(invite => new FriendRequestItem(this, invite)).ToList());
            m_requests.NameOf = item => item.Invite.GetTargetName();
            m_requests.StartReading();
        }

        // A dialog can have focus when the game reports a withdrawal. Check the invitations
        // themselves before using the list or an action, even if the replacement has the same name.
        private bool RequestsChanged()
        {
            var current = Requests;
            if (current.Count != m_requestSnapshot.Length) return true;
            for (int i = 0; i < current.Count; i++)
            {
                if (!ReferenceEquals(current[i], m_requestSnapshot[i])) return true;
            }
            return false;
        }

        private void ReadRequestsAgain()
        {
            m_state = State.Requests;
            m_requests.StartReading();
        }

        // What the request's two buttons do (FriendListRequestFrame). Either one changes the requests, and the social
        // menu is read again then.
        private void ReadRequestMenu(BnetInvitation invite)
        {
            var menu = new UiMenu(this, "", ReadRequestsAgain);
            menu.AddOption(GameStrings.Get("GLOBAL_FRIEND_CHALLENGE_ACCEPT"), () =>
            {
                BnetFriendMgr.Get().AcceptInvite(invite);
                GameUi.ClickSound();
            });
            menu.AddOption(GameStrings.Get("GLOBAL_FRIEND_CHALLENGE_DECLINE"), () =>
            {
                BnetFriendMgr.Get().IgnoreInvite(invite.GetId());
                GameUi.ClickSound();
            });
            Read(menu, State.RequestMenu);
        }

        // ---- Recent and nearby players. Both lists can change while open.

        private static List<BnetPlayer> Players(State state)
        {
            var players = state == State.Nearby ? BnetNearbyPlayerMgr.Get()?.GetNearbyPlayers() : BnetRecentPlayerMgr.Get().GetRecentPlayers();
            return players?.Where(player => player != null).ToList() ?? new List<BnetPlayer>();
        }

        private void ReadPlayers(State state, bool resume = false)
        {
            var players = Players(state);
            if (players.Count == 0)
            {
                ReadFriendsMenu();
                return;
            }
            int at = 0;
            if (resume && m_recentPlayers != null)
            {
                at = players.IndexOf(m_recentPlayers.GetItemBeingRead()?.Player);
                if (at < 0) at = m_recentPlayers.GetItemBeingReadIndex();
            }
            m_state = state;
            m_recentPlayers = new UiList<RecentPlayerItem>(this, players.ConvertAll(player => new RecentPlayerItem(this, player, state == State.Nearby)));
            m_recentPlayers.NameOf = item => item.Player.GetBestName();
            m_recentPlayers.StartReadingFromIndex(at);
        }

        // ---- Your profile

        private void ReadProfile()
        {
            m_state = State.Profile;
            m_profile = new ProfileItem(this);
            m_profile.ReadLine();
        }

        // ---- Keys

        public void HandlePopupInput()
        {
            switch (m_state)
            {
                case State.Friends:
                case State.RemovingFriends:
                    if (KeyContext.AnyKeyDown)
                    {
                        var before = m_friends.GetItemBeingRead();
                        UpdateFriends();
                        if (m_friends.Count == 0 || KeyBinding.BACK.IsPressed())
                        {
                            ReadFriendsMenu();
                            return;
                        }
                        if (before != m_friends.GetItemBeingRead())
                        {
                            // Even an unmatched letter can trigger a refresh. If the friend vanished,
                            // read the replacement's name before any action or detail can target them.
                            m_friends.StartReading();
                            return;
                        }
                    }
                    HandleList(m_friends, item =>
                    {
                        if (m_state == State.Friends)
                        {
                            ReadFriendMenu(item.Player);
                        }
                        else
                        {
                            m_frame.ShowRemoveFriendPopup(item.Player);
                        }
                    });
                    break;
                case State.Requests:
                case State.RequestMenu:
                    if (KeyContext.AnyKeyDown && RequestsChanged())
                    {
                        ReadFriendsMenu();
                        return;
                    }
                    if (m_state == State.Requests) HandleList(m_requests, item => ReadRequestMenu(item.Invite));
                    else m_menu?.HandlePopupInput();
                    break;
                case State.RecentPlayers:
                case State.Nearby:
                    if (KeyContext.AnyKeyDown && !KeyBinding.BACK.IsPressed()
                        && !Players(m_state).SequenceEqual(m_recentPlayers.Items.Select(item => item.Player)))
                    {
                        ReadPlayers(m_state, true);
                        return;
                    }
                    HandleList(m_recentPlayers, item => ReadFriendMenu(item.Player));
                    break;
                case State.FriendMenu:
                    if (KeyContext.AnyKeyDown && m_selectedPlayer != null &&
                        (BnetFriendMgr.Get().IsFriend(m_selectedPlayer) != m_selectedFriend ||
                        ((m_origin == State.RecentPlayers || m_origin == State.Nearby) && !Players(m_origin).Contains(m_selectedPlayer))))
                    {
                        ReadFriendsAgain();
                        return;
                    }
                    m_menu?.HandlePopupInput();
                    break;
                case State.Profile:
                    if (KeyBinding.CONFIRM.IsPressed())
                    {
                        m_profile.CopyBattleTagToClipboard();
                    }
                    else if (KeyBinding.BACK.IsPressed())
                    {
                        ReadFriendsMenu();
                    }
                    else
                    {
                        m_profile.HandlePopupInput();
                    }
                    break;
                default:
                    m_menu?.HandlePopupInput();
                    break;
            }
        }

        private void HandleList<T>(UiList<T> list, Action<T> choose) where T : UiItem
        {
            if (KeyBinding.CONFIRM.IsPressed())
            {
                var item = list.GetItemBeingRead();
                if (item != null)
                {
                    choose(item);
                }
                else
                {
                    list.StartReading();
                }
            }
            else if (KeyBinding.BACK.IsPressed())
            {
                ReadFriendsMenu();
            }
            else
            {
                list.HandlePopupInput();
            }
        }

        public string GetPopupHelp()
        {
            switch (m_state)
            {
                case State.Friends:
                case State.RemovingFriends:
                    return m_friends.GetHelp(true);
                case State.Requests:
                    return m_requests.GetHelp(true);
                case State.RecentPlayers:
                case State.Nearby:
                    return m_recentPlayers.GetHelp(true);
                case State.Profile:
                    return Sayings.PRESS_BACK_TO_GO_BACK;
                default:
                    return m_menu?.GetHelp() ?? "";
            }
        }
    }
}
