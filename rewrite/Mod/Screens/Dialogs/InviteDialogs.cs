using Blizzard.GameService.SDK.Client.Integration;
using Hearthstone.DataModels;
using Hearthstone.UI;
using HearthstoneAccess.Core;
using PegasusShared;

namespace HearthstoneAccess
{
    // Invitations from other players: who, to what, and Accept or Decline
    internal abstract class InviteReader : DialogPopup
    {
        private readonly DialogBase m_dialog;

        protected InviteReader(DialogBase dialog)
        {
            m_dialog = dialog;
        }

        protected abstract string Message { get; }

        internal override void Read()
        {
            var message = Message;
            Open();
            Say(message);
            Menu = new UiMenu(this, CommonWords.GLOBAL_OPTIONS, null);
            AddButton(Menu, m_dialog.Field<UIBButton>("m_acceptButton"));
            AddButton(Menu, m_dialog.Field<UIBButton>("m_denyButton"));
            Menu.StartReading();
        }
    }

    // "You've been challenged...": to a game in a format, to the Tavern Brawl or to Battlegrounds
    internal sealed class FriendlyChallengeReader : InviteReader
    {
        private readonly FriendlyChallengeDialog m_dialog;

        internal FriendlyChallengeReader(FriendlyChallengeDialog dialog) : base(dialog)
        {
            m_dialog = dialog;
        }

        protected override string Message
        {
            get
            {
                var info = DataOf<FriendlyChallengeDialog.Info>(m_dialog);
                string message = $"{GameStrings.Get(MessageKey(info))} {FriendUtils.GetUniqueName(info.m_challenger)}";
                if (BnetNearbyPlayerMgr.Get()?.IsNearbyStranger(info.m_challenger) == true)
                    message = SpokenText.CombineSentences(message, GameStrings.Get("GLOBAL_FRIEND_CHALLENGE_NEARBY_PLAYER_NOTE"));
                if (info.m_partyType != PartyType.BATTLEGROUNDS_PARTY && info.m_questInfo?.QuestIds?.Count > 0)
                    message = SpokenText.CombineSentences(message, QuestDetails());
                return message;
            }
        }

        // The invitation uses its own quest tile. The reward limit replaces the tile altogether.
        private string QuestDetails()
        {
            var tile = m_dialog.Field<Widget>("m_questTileWidget");
            if (tile != null)
            {
                var quest = tile.GetDataModel<QuestDataModel>();
                return quest == null ? "" : SpokenText.CombineLines(new QuestItem(this, quest).GetLines());
            }
            var frame = m_dialog.Field<FriendlyChallengeQuestFrame>("m_friendlyQuestFrame");
            return frame != null && frame.m_questTileBone != null
                ? GameStrings.Get("GLOBAL_FRIENDLYCHALLENGE_QUEST_REWARD_AT_LIMIT") : "";
        }

        // As FriendlyChallengeDialog.SetInfo chooses it
        private static string MessageKey(FriendlyChallengeDialog.Info info)
        {
            var challenges = FriendChallengeMgr.Get();
            if (challenges.IsChallengeTavernBrawl())
            {
                return GameUtils.Is2v2Scenario(challenges.GetScenarioID()) ? "GLOBAL_FRIEND_CHALLENGE_TAVERN_BRAWL_BODY2" : "GLOBAL_FRIEND_CHALLENGE_TAVERN_BRAWL_BODY1";
            }
            if (challenges.IsChallengeBacon() || info.m_partyType == PartyType.BATTLEGROUNDS_PARTY)
            {
                return "GLOBAL_FRIEND_CHALLENGE_BODY_BACON";
            }
            if (CollectionManager.Get().ShouldAccountSeeStandardWild())
            {
                if (info.m_formatType == FormatType.FT_STANDARD)
                {
                    return "GLOBAL_FRIEND_CHALLENGE_BODY1_STANDARD";
                }
                if (info.m_formatType == FormatType.FT_WILD)
                {
                    return "GLOBAL_FRIEND_CHALLENGE_BODY1_WILD";
                }
            }
            return "GLOBAL_FRIEND_CHALLENGE_BODY1";
        }
    }

    // An invitation to a Battlegrounds party
    internal sealed class BattlegroundsInviteReader : InviteReader
    {
        private readonly BattlegroundsInviteDialog m_dialog;

        internal BattlegroundsInviteReader(BattlegroundsInviteDialog dialog) : base(dialog)
        {
            m_dialog = dialog;
        }

        protected override string Message =>
            $"{GameStrings.Get("GLOBAL_FRIEND_CHALLENGE_BODY_BACON")} {FriendUtils.GetUniqueName(DataOf<FriendlyChallengeDialog.Info>(m_dialog).m_challenger)}";
    }

    // Someone in your Battlegrounds party suggests inviting another player
    internal sealed class BattlegroundsSuggestReader : InviteReader
    {
        private readonly BattlegroundsSuggestDialog m_dialog;

        internal BattlegroundsSuggestReader(BattlegroundsSuggestDialog dialog) : base(dialog)
        {
            m_dialog = dialog;
        }

        protected override string Message
        {
            get
            {
                var info = DataOf<BattlegroundsSuggestDialog.Info>(m_dialog);
                var player = BnetPresenceMgr.Get().GetPlayer(info.SuggesterGameAccountId);
                var suggester = player != null ? FriendUtils.GetUniqueNameWithColor(player) : info.SuggesterName;
                return $"{GameStrings.Format("GLOBAL_FRIEND_CHALLENGE_BODY_BATTLEGROUNDS_SUGGESTION", suggester)} {info.PlayerToInviteName}";
            }
        }
    }
}
