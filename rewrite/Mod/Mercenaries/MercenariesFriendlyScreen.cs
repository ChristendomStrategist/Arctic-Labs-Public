using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A Mercenaries friendly challenge (LettuceFriendlyDisplay): pick a party, then lock it in with the screen's Play
    // button; the game waits for your friend (its popup can cancel). Back leaves the challenge. You can also ask your friend
    // to lend you theirs, as with decks: the game asks them, then the list is their parties until you go back to your own.
    internal class MercenariesFriendlyScreen : MercenariesPartyScreen<LettuceFriendlyDisplay>
    {
        private static readonly MercenariesFriendlyScreen s_instance = new MercenariesFriendlyScreen();

        internal static MercenariesFriendlyScreen Get() => s_instance;

        private List<LettuceTeam> m_shown;

        internal static bool IsReady(LettuceFriendlyDisplay display) => display.IsFinishedLoading(out _) && Listed(display) != null;

        // The screen's list: your parties, or your friend's
        private static List<LettuceTeam> Listed(LettuceFriendlyDisplay display) => display.Field<List<LettuceTeam>>("m_teamListInUse");

        private PartyManager.MercTeamShareState Sharing => m_display.Field<PartyManager.MercTeamShareState>("m_teamSharingState");

        private bool ShowsTheirs => Sharing == PartyManager.MercTeamShareState.USING_REMOTE_TEAMS;

        // Borrowed parties belong to the friend's list, even if a local party has the same ID.
        protected override LettuceTeam CurrentParty(LettuceTeam listed) => ShowsTheirs ? listed : base.CurrentParty(listed);
        protected override bool StillListed(LettuceTeam party) =>
            m_shown != null && (ShowsTheirs ? m_shown.Exists(p => ReferenceEquals(p, party)) :
                m_shown.Exists(p => p != null && p.ID == party.ID));

        // Your friend's answer changes the list
        protected override bool IsUpToDate => ReferenceEquals(m_shown, Listed(m_display));

        protected override string ConfirmText => Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONFIRM_LOCK_IN", "Press Enter again to lock in this party");

        protected override void BuildMenu()
        {
            m_shown = Listed(m_display);
            string title = ShowsTheirs
                ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_FRIENDS_PARTIES", "{0}'s parties", PartyManager.Get().GetOpponentBestName())
                : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_FRIENDLY_CHALLENGE", "Mercenaries friendly challenge");
            m_menu = MercenariesMenu.Choice(this, title, GoBack);
            AddParties(m_shown, m_display.Field<LettuceTeam>("m_selectedTeam"));
            m_menu.AddOption(SharingButton(), PressSharingButton);
        }

        // Its label in the game (UpdateSharingButtonText)
        private string SharingButton()
        {
            switch (Sharing)
            {
                case PartyManager.MercTeamShareState.USING_LOCAL_TEAMS:
                    return GameStrings.Get("GLUE_TEAM_SHARE_SHOW_OPPONENT_TEAMS");
                case PartyManager.MercTeamShareState.USING_REMOTE_TEAMS:
                    return GameStrings.Get("GLUE_TEAM_SHARE_SHOW_MY_TEAMS");
                default:
                    return GameStrings.Get("GLUE_TEAM_SHARE_BORROW_TEAMS");
            }
        }

        private void PressSharingButton()
        {
            // The game switches the button off when your friend has no party that can play
            if (m_display.Field<bool>("m_isSharingButtonDisabled"))
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_PARTIES_TO_BORROW", "{0} has no parties you can borrow", PartyManager.Get().GetOpponentBestName()));
                return;
            }
            m_display.Field<UIBButton>("m_sharingButton").TriggerRelease();
        }

        protected override void OnSelected(LettuceTeam party)
        {
            if (!ShowsTheirs)
            {
                Remember(party);
            }
            Reflect.Call(m_display, "UpdatePlayButton");
        }
    }
}
