using System;
using Hearthstone.Util;
using UnityEngine;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Rename and Copy for the party that's open in the Tavern: what the game's own menu for it does
    // (TeamOptionsMenu), in its words and order
    internal static class MercenariesPartyOptions
    {
        // After the party's mercenaries. readParty reads the party again, from its name.
        internal static void AddTo(MercenariesMenu menu, IUiScreen screen, GameObject textBoxOwner, LettuceTeam party, Action readParty)
        {
            if (party.Locked)
            {
                return; // (as in the game's menu)
            }
            menu.AddOption(GameStrings.Get("GLUE_COLLECTION_DECK_RENAME"), () => Rename(screen, textBoxOwner, party, readParty));
            menu.AddOption(GameStrings.Get("GLUE_COLLECTION_DECK_COPY"), () => Copy(party));
        }

        // A text box, as for a deck's name. Enter takes the new name; Escape, or Enter with nothing typed, leaves the old
        // one.
        private static void Rename(IUiScreen screen, GameObject textBoxOwner, LettuceTeam party, Action readParty)
        {
            Ui.Output(screen, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_RENAME_PROMPT", "Type in a new name for your party"));
            UniversalInputManager.Get().UseTextInput(new UniversalInputManager.TextInputParams
            {
                m_owner = textBoxOwner,
                m_rect = new Rect(0.3f, 0.45f, 0.4f, 0.06f),
                m_showBackground = true,
                m_maxCharacters = LettuceTeam.DefaultMaxTeamNameCharacters,
                m_completedCallback = name =>
                {
                    SetName(party, name);
                    readParty();
                },
                m_canceledCallback = (byPlayer, by) => readParty(),
            });
            Ui.AllowTextInput();
        }

        // What the game does with a name typed on the party's box (DeckTrayTeamListContent.FinishRenamingEditingTeam). It's
        // saved with the rest of the party, when that's closed.
        private static void SetName(LettuceTeam party, string typed)
        {
            string name = TextUtils.StripHTMLTags(typed ?? "").Trim();
            if (name.Length == 0)
            {
                return;
            }
            party.Name = name;
            var collection = CollectionManager.Get();
            if (RegionUtils.IsCNLegalRegion)
            {
                party.SendTeamRenameChange();
                collection.SendTeamNameChangedEvent();
            }
            if (!collection.IsInEditTeamMode())
            {
                party.SendChanges(); // it was closed while the box was open
            }
            CollectionDeckTray.Get()?.GetTeamsContent()?.UpdateTeamName(); // on the box
        }

        // To the clipboard. "Create a new party" offers it then (the game's own question).
        private static void Copy(LettuceTeam party)
        {
            ClipboardUtils.CopyToClipboard(new ShareableMercenariesTeam(party).Serialize());
            var message = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PARTY_COPIED", "Your party has been copied!");
            if (!string.IsNullOrWhiteSpace(message))
            {
                UIStatus.Get().AddInfo(message);
            }
        }

        // The question the game asks at a party's delete button
        internal static void AskToDelete(LettuceTeam party, Action onDeleted)
        {
            DialogManager.Get().ShowPopup(new AlertPopup.PopupInfo
            {
                m_headerText = GameStrings.Get("GLUE_COLLECTION_DELETE_CONFIRM_HEADER"),
                m_text = GameStrings.Get("GLUE_COLLECTION_DELETE_TEAM_CONFIRM_DESC"),
                m_showAlertIcon = false,
                m_alertTextAlignment = UberText.AlignmentOptions.Center,
                m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL,
                m_responseCallback = (response, userData) =>
                {
                    if (response == AlertPopup.Response.CONFIRM)
                    {
                        Delete(party, onDeleted);
                    }
                },
            });
        }

        private static void Delete(LettuceTeam party, Action onDeleted)
        {
            var parties = CollectionDeckTray.Get()?.GetTeamsContent();
            if (parties == null || party.Locked || party.IsBeingDeleted() || CollectionManager.Get()?.GetTeam(party.ID) != party)
            {
                return;
            }
            ModLog.Detail($"Mercenaries delete party {party.ID}");
            parties.DeleteTeam(party.ID);
            CloseDeleted();
            onDeleted();
            Ui.Output(null, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_DELETED", "Deleted {0}", party.Name)); // (the question still has the keys)
        }

        // The game sends the deletion once the party is closed and the list is back. Its tray may still be busy, and then
        // it doesn't close: the screen tries again.
        internal static void CloseDeleted()
        {
            var collection = CollectionManager.Get();
            if (collection != null && collection.IsInEditTeamMode() && collection.GetEditingTeam()?.IsBeingDeleted() == true)
            {
                Navigation.GoBack();
            }
        }
    }
}
