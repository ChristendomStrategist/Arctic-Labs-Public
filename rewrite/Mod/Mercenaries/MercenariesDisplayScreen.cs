using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The bounty board, and the screens where you pick a party (before a bounty, in the Fighting Pit, for a friendly
    // challenge): one of the game's displays read as a menu, which is made again each time the screen gets the keys. The
    // display's own Play, Back and Edit buttons do the rest, so its checks and its confirmation popups (read by the dialog
    // reader) still apply. MercenariesHooks.cs makes these the screen when the game has loaded their display.
    internal abstract class MercenariesDisplayScreen<TDisplay> : IUiScreen where TDisplay : UnityEngine.Object
    {
        protected TDisplay m_display;
        protected MercenariesMenu m_menu;

        // The game makes another display each time you go there
        internal IUiScreen Attach(TDisplay display)
        {
            if (display != m_display)
            {
                m_display = display;
                m_menu = null;
            }
            return this;
        }

        protected abstract void BuildMenu();

        protected void BuildMenuAndRead()
        {
            BuildMenu();
            m_menu.StartReading();
        }

        protected void Play() => GameUi.PressOnce(this, () => Reflect.Call(m_display, "OnPlayButtonRelease", new object[] { null }));

        protected void GoBack() => GameUi.PressOnce(this, () => Reflect.Call(m_display, "OnBackButtonRelease", new object[] { null }));

        // False: the display shows something else now than the menu was made from
        protected virtual bool IsUpToDate => true;

        public void HandleInput()
        {
            if (m_display != null && (m_menu == null || !IsUpToDate))
            {
                BuildMenuAndRead();
            }
            m_menu?.HandlePopupInput();
        }

        public string GetHelp() => m_menu?.GetHelp() ?? "";

        public void OnGainedFocus()
        {
            if (m_display != null)
            {
                BuildMenuAndRead();
            }
        }
    }

    // Picking a party: Enter selects it, as the display's own list does, and Enter again goes on with it
    internal abstract class MercenariesPartyScreen<TDisplay> : MercenariesDisplayScreen<TDisplay> where TDisplay : UnityEngine.Object
    {
        private LettuceTeam m_pending;

        // "Press Enter again to ..."
        protected abstract string ConfirmText { get; }

        // A display can retain its original list after a party was removed or replaced.
        // IsValid only checks that the old object still has mercenaries.
        protected virtual LettuceTeam CurrentParty(LettuceTeam listed) => CollectionManager.Get()?.GetTeam(listed.ID);
        protected virtual bool StillListed(LettuceTeam party) => true;

        // Left and right, each party's name, then its mercenaries
        protected void AddParties(List<LettuceTeam> parties, LettuceTeam selected)
        {
            m_pending = null;
            m_menu.OnLeaveItem = () => m_pending = null;
            bool any = false;
            foreach (var listed in parties ?? new List<LettuceTeam>())
            {
                if (listed == null) continue;
                var party = CurrentParty(listed);
                if (party == null || party.IsBeingDeleted()) continue;
                any = true;
                m_menu.AddOption(MercenariesTravel.TeamLines(party, party == selected), () => Choose(party), name: party.Name);
            }
            if (!any)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_TEAMS", "No parties yet"), () => { });
            }
        }

        protected void AddEditParties()
        {
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EDIT_TEAMS", "Edit parties"), () =>
                GameUi.PressOnce(this, () => Reflect.Call(m_display, "OnCollectionButtonRelease", new object[] { null })));
        }

        private void Choose(LettuceTeam party)
        {
            if (CurrentParty(party) != party || party.IsBeingDeleted() || !StillListed(party))
            {
                BuildMenuAndRead();
                return;
            }
            bool canPlay = party.IsValid() && !party.DoesContainDisabledMerc();
            if (m_pending == party && canPlay && m_display.Field<LettuceTeam>("m_selectedTeam") == party)
            {
                m_pending = null;
                ModLog.Detail($"Mercenaries: goes on with party {party.ID}");
                Play();
                return;
            }
            // What the display's OnTeamSelected does with the chosen party
            m_display.SetField("m_selectedTeam", party);
            OnSelected(party);
            Reflect.Call(m_display, "PopulateTeamPreviewData", party);
            m_pending = canPlay ? party : null;
            Ui.Output(this, canPlay ? ConfirmText : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TEAM_CANT_PLAY", "This party can't play. Edit it in your parties first."));
        }

        protected virtual void OnSelected(LettuceTeam party) => Remember(party);

        // The party the game selects by itself next time
        protected static void Remember(LettuceTeam party) =>
            GameSaveDataManager.Get().SaveSubkey(new GameSaveDataManager.SubkeySaveRequest(GameSaveKeyId.MERCENARIES, GameSaveKeySubkeyId.MERCENARIES_LAST_SELECTED_PVP_TEAM, party.ID));
    }
}
