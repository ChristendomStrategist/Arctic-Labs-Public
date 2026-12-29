using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The Battlegrounds tutorial. Its popups and two of its dialogs say what to do with the mouse ("drag a minion..."):
    // they're read, and shown, with the keys instead. F1 repeats the popup that's up. TutorialHooks.cs drives it.
    internal static class BattlegroundsTutorial
    {
        private static Notification s_popup; // the last one, which the game destroys when it's done
        private static string s_text;

        private static bool InTutorial => GameState.Get()?.GetGameEntity() is TB_BaconShop_Tutorial;

        // The game's popups that get the keys instead
        private static readonly string[] s_reworded =
        {
            "GAMEPLAY_BACON_DRAGBUY_TUTORIAL", "GAMEPLAY_BACON_RECRUIT_REMINDER_TUTORIAL", "GAMEPLAY_BACON_REFRESH_TUTORIAL", "GAMEPLAY_BACON_REFRESH_UPGRADE_TUTORIAL",
            "GAMEPLAY_BACON_MINION_UPGRADE_TAVERN_TUTORIAL", "GAMEPLAY_BACON_MINION_MOVE_TUTORIAL", "GAMEPLAY_BACON_DRAGSELL_TUTORIAL", "GAMEPLAY_BACON_FREEZE_TUTORIAL"
        };

        // The words for one of those, or for the text of one of the two dialogs; null for the game's own
        private static string WithKeys(string key)
        {
            switch (key)
            {
                case "GAMEPLAY_BACON_DRAGBUY_TUTORIAL":
                case "GAMEPLAY_BACON_RECRUIT_REMINDER_TUTORIAL":
                    return Words.Format(WordKey.BATTLEGROUNDS_TUTORIAL_DRAGBUY_TUTORIAL_OVERRIDE, KeyBinding.SEE_OPPONENT_MINIONS, KeyBinding.CONFIRM);
                case "GAMEPLAY_BACON_REFRESH_TUTORIAL":
                case "GAMEPLAY_BACON_REFRESH_UPGRADE_TUTORIAL":
                    return Words.Format(WordKey.BATTLEGROUNDS_TUTORIAL_REFRESH_TUTORIAL_OVERRIDE, KeyBinding.REFRESH_TAVERN, KeyBinding.CONFIRM);
                case "GAMEPLAY_BACON_MINION_UPGRADE_TAVERN_TUTORIAL":
                    return Words.Format(WordKey.BATTLEGROUNDS_TUTORIAL_MINION_UPGRADE_TAVERN_TUTORIAL_OVERRIDE, KeyBinding.UPGRADE_TAVERN, KeyBinding.CONFIRM);
                case "GAMEPLAY_BACON_MINION_MOVE_TUTORIAL":
                    return Words.Format(WordKey.BATTLEGROUNDS_TUTORIAL_MINION_MOVE_TUTORIAL_OVERRIDE, KeyBinding.SEE_PLAYER_MINIONS, KeyBinding.SPACE);
                case "GAMEPLAY_BACON_DRAGSELL_TUTORIAL":
                    return Words.Format(WordKey.BATTLEGROUNDS_TUTORIAL_DRAGSELL_TUTORIAL_OVERRIDE, KeyBinding.SEE_PLAYER_MINIONS, KeyBinding.CONFIRM);
                case "GAMEPLAY_BACON_FREEZE_TUTORIAL":
                    return Words.Format(WordKey.BATTLEGROUNDS_TUTORIAL_FREEZE_TUTORIAL_OVERRIDE, KeyBinding.FREEZE_TAVERN, KeyBinding.CONFIRM);
                case "GAMEPLAY_BACON_DRAGBUY_BODY_TUTORIAL":
                    return Words.Format(WordKey.BATTLEGROUNDS_TUTORIAL_DRAGBUY_BODY_TUTORIAL_OVERRIDE, KeyBinding.SEE_OPPONENT_MINIONS, KeyBinding.CONFIRM);
                case "GAMEPLAY_BACON_DRAGSELL_BODY_TUTORIAL":
                    return Words.Format(WordKey.BATTLEGROUNDS_TUTORIAL_DRAGSELL_BODY_TUTORIAL_OVERRIDE, KeyBinding.SEE_PLAYER_MINIONS, KeyBinding.CONFIRM);
                default:
                    return null;
            }
        }

        // Any of the game's popups: what to say for it
        internal static string OnPopup(Notification popup, string text)
        {
            if (!InTutorial)
            {
                // The lobby's own tip, once, for the leader of a party of three in Duos: "Drag party members to arrange them..."
                return text != GameStrings.Get("GLUE_BACON_LOBBY_DRAG_TUTORIAL") ? text
                    : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_PARTY_SWAP_TIP", "To arrange the party into different teams, choose {0}, then press {1} on a player", Words.Get(WordKey.SCREEN_BATTLEGROUNDS_SEE_PARTY), KeyBinding.SPACE);
            }
            var reworded = s_reworded.FirstOrDefault(key => GameStrings.Get(key) == text);
            if (reworded != null)
            {
                text = WithKeys(reworded);
                popup.ChangeText(text);
            }
            s_popup = popup;
            s_text = text;
            return text;
        }

        // F1 in the tutorial
        internal static string GetHelp(this TB_BaconShop_Tutorial tutorial)
        {
            if (s_popup != null)
            {
                return s_text;
            }
            return tutorial.Field<bool>("m_shouldShowHandBounceArrow")
                ? Words.Format(WordKey.BATTLEGROUNDS_TUTORIAL_SUMMON_MINION_HELP, KeyBinding.SEE_PLAYER_HAND, KeyBinding.CONFIRM) : "";
        }

        // TB_BaconShop_Tutorial.CreateTutorialDialog, with its title's and text's keys
        internal static void OnDialog(TutorialNotification dialog, string title, string text)
        {
            if (dialog == null)
            {
                return;
            }
            var reworded = WithKeys(text);
            if (reworded != null)
            {
                dialog.ChangeText(reworded);
            }
            TutorialDialogPopup.Read(dialog, GameStrings.Get(title), reworded ?? GameStrings.Get(text));
        }

        // Mission event 70 (after a combat): how to hear the time left
        internal static void SayTimeHelp() => Ui.OutputNotification(Words.Format(WordKey.BATTLEGROUNDS_TUTORIAL_READ_TIME_REMAINING, KeyBinding.READ_TURN_TIME));
    }
}
