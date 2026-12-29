using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;

// The lines of the social menu's lists, from what the game knows about each player
namespace HearthstoneAccess
{
    // A friend: name, rank, Battlegrounds rating and what they're doing (FriendListFriendFrame.UpdateFriend and
    // UpdatePresence, which fill in the game's own row)
    internal class FriendItem : UiItem, IEquatable<FriendItem>
    {
        internal readonly BnetPlayer Player;

        internal FriendItem(IUiComponent parent, BnetPlayer player) : base(parent)
        {
            Player = player;
        }

        internal override bool RefreshOnRepeat => true;

        internal override List<string> GetLines()
        {
            var lines = new List<string>();
            var name = FriendUtils.GetFriendListName(Player, addColorTags: false);
            if (HasUnread(Player)) name = Text.Get("ACCESSIBILITY_REWRITE_UNREAD_FRIEND", "{0}, unread message", name);
            if (Player.IsOnline())
            {
                lines.Add(name);
                var account = Player.GetBestGameAccount();
                CardWords.AddLineIfExists(RankWords.GetBestRank(account == null ? null : RankMgr.Get().GetRankedMedalFromRankPresenceField(account)), lines);
                CardWords.AddLineIfExists(RankWords.GetBattlegroundsRating(Player.GetHearthstoneGameAccount()), lines);
            }
            else
            {
                lines.Add(SpokenText.CombineWordsWithComma(GameStrings.Get("GLOBAL_OFFLINE"), name));
            }
            CardWords.AddLineIfExists(Activity(), lines);
            return lines;
        }

        // Follow the chat icon, including the case where I've already replied.
        // This is a flag per conversation, not a count of individual messages.
        internal static bool HasUnread(BnetPlayer player)
        {
            if (player?.GetAccountId() == null) return false;
            var messages = BnetWhisperMgr.Get()?.GetWhispersWithPlayer(player);
            if (messages == null || messages.Count == 0) return false;
            var last = messages[messages.Count - 1];
            return WhisperUtil.IsSpeaker(player, last)
                && ChatMgr.Get()?.GetPlayerChatInfo(player)?.GetLastSeenWhisper() != last;
        }

        private string Activity()
        {
            if (!Player.IsOnline())
            {
                return FriendUtils.GetLastOnlineElapsedTimeString(Player.GetBestLastOnlineMicrosec());
            }
            var hearthstone = Player.GetHearthstoneGameAccount();
            if (hearthstone == null || !hearthstone.IsOnline())
            {
                var program = Player.GetBestProgramId();
                return program != null ? BnetUtils.GetNameForProgramId(program) : GameStrings.Get("GLOBAL_PROGRAMNAME_PHOENIX");
            }
            if (Player.IsAway())
            {
                return FriendUtils.GetAwayTimeString(Player.GetBestAwayTimeMicrosec());
            }
            return Player.IsBusy() ? GameStrings.Get("GLOBAL_FRIENDLIST_BUSYSTATUS") : PresenceMgr.Get().GetStatusText(Player);
        }

        public bool Equals(FriendItem other) => other != null && Player == other.Player;

        public override bool Equals(object other) => Equals(other as FriendItem);

        public override int GetHashCode() => Player.GetHashCode();
    }

    // Someone who'd like to be your friend, and when they asked (FriendListRequestFrame)
    internal class FriendRequestItem : UiItem
    {
        internal readonly BnetInvitation Invite;

        internal FriendRequestItem(IUiComponent parent, BnetInvitation invite) : base(parent)
        {
            Invite = invite;
        }

        internal override List<string> GetLines()
        {
            var lines = new List<string>();
            CardWords.AddLineIfExists(Invite.GetTargetName(), lines);
            lines.Add(GameStrings.Format("GLOBAL_FRIENDLIST_REQUEST_SENT_TIME", FriendUtils.GetRequestElapsedTimeString((long)Invite.GetCreationTimeS())));
            return lines;
        }
    }

    // Someone you recently played, chatted with or watched, and which of those it was
    internal class RecentPlayerItem : UiItem
    {
        internal readonly BnetPlayer Player;
        private readonly bool m_nearby;

        internal RecentPlayerItem(IUiComponent parent, BnetPlayer player, bool nearby = false) : base(parent)
        {
            Player = player;
            m_nearby = nearby;
        }

        internal override List<string> GetLines()
        {
            var lines = new List<string> { Player.GetBestName() };
            if (!m_nearby) CardWords.AddLineIfExists(BnetRecentPlayerMgr.Get().GetRecentReason(Player), lines);
            return lines;
        }
    }

    // Your name, best rank and the Battlegrounds medal shown in the friends list (FriendListFrame.UpdateMyself).
    internal class ProfileItem : UiItem
    {
        internal ProfileItem(IUiComponent parent) : base(parent)
        {
        }

        internal override bool RefreshOnRepeat => true;

        internal override List<string> GetLines()
        {
            var lines = new List<string>();
            var account = BnetPresenceMgr.Get()?.GetMyPlayer()?.GetHearthstoneGameAccount();
            var battleTag = account?.GetBattleTag();
            lines.Add(battleTag == null || Options.Get().GetBool(Option.STREAMER_MODE)
                ? GameStrings.Get("GAMEPLAY_HIDDEN_PLAYER_NAME")
                : $"{battleTag.GetName()} #{battleTag.GetNumber()}");
            CardWords.AddLineIfExists(RankWords.GetBestRank(RankMgr.Get().GetLocalPlayerMedalInfo()), lines);
            CardWords.AddLineIfExists(RankWords.GetBattlegroundsRating(account), lines);
            return lines;
        }

        internal void CopyBattleTagToClipboard()
        {
            var player = BnetPresenceMgr.Get()?.GetMyPlayer();
            var tag = player?.GetBattleTag() ?? player?.GetHearthstoneGameAccount()?.GetBattleTag();
            if (string.IsNullOrEmpty(tag?.GetString()))
            {
                Output(Words.Get(WordKey.GLOBAL_CANNOT_DO_THAT));
                return;
            }
            ClipboardUtils.CopyToClipboard(tag.GetString());
            UIStatus.Get().AddInfo(Words.Get(WordKey.UI_SOCIAL_BATTLETAG_COPIED_TO_CLIPBOARD));
        }
    }
}
