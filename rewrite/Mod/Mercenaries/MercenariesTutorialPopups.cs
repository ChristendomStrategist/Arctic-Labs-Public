using System;
using System.Linq;
using Assets;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The popups of Mercenaries' tutorial: its dialogs in the first fights, and one about treasures (on the map) and
    // one about tasks (on the task board). Enter presses their button (TutorialDialogPopup). Also the Boss Rush and
    // Renown Treasures help (MercenariesHelpPopup).
    internal static class MercenariesTutorialPopups
    {
        internal static void Register()
        {
            // LettuceMissionEntity.CreateTutorialDialog is given the keys of the title, the text and the button's word
            Hooks.After("merc-tutorial-dialog", (i, a, r) => Read(i.Field<Notification>("m_popupTutorialNotification"), (string)a[1], (string)a[2], (string)a[3]));
            // LettuceTutorialUtils.FireEvent: true when the event was new, and its popup has just been made then
            Hooks.After("merc-tutorial-event", (i, a, r) =>
            {
                if (!(r is true))
                {
                    return;
                }
                switch ((LettuceTutorialVo.LettuceTutorialEvent)a[0])
                {
                    case LettuceTutorialVo.LettuceTutorialEvent.MAP_PRE_TREASURE_SELECTION:
                        Read(Live.Newest<TutorialNotification>(), "GLUE_LETTUCE_TUTORIAL_TREASURE_TITLE", "GLUE_LETTUCE_TUTORIAL_TREASURE_BODY");
                        break;
                    case LettuceTutorialVo.LettuceTutorialEvent.VILLAGE_TUTORIAL_TASK_COLLECTION_POPUP:
                        Read(Live.Newest<TutorialNotification>(), "GLUE_MERCENARIES_VILLAGE_TUTORIAL_TASK_COLLECTION_HEADER", "GLUE_MERCENARIES_VILLAGE_TUTORIAL_TASK_COLLECTION_BODY");
                        break;
                }
            });
            // The Boss Rush help on the bounty board (LettuceBountyBoardDisplay.BountyBoardEventListener): from the
            // board's button, or by itself the first time a Boss Rush board opens (VILLAGE_TUTORIAL_BOSS_RUSH_POPUP)
            Hooks.After("merc-board-event", (i, a, r) =>
            {
                if (i is LettuceBountyBoardDisplay board)
                {
                    OnEvent(board, a[0] as string, "OPEN_BOSS_RUSH_TUTORIAL", () => CloseBossRush(board),
                        "GLUE_LETTUCE_MERCENARY_TUTORIAL_BOSS_RUSH_TITLE", "GLUE_LETTUCE_MERCENARY_TUTORIAL_BOSS_RUSH_DESCRIPTION");
                }
            });
            // The Renown Treasures help in a mercenary's details (MercenaryDetailDisplay.MercDetailsEventListener, and
            // the collection's own): from its button, or by itself in the tutorial. Its two pages are read as one.
            Hooks.After("merc-details-event", (i, a, r) => OnDetailsEvent(i as MercenaryDetailDisplay, a[0] as string));
            Hooks.After("merc-collection-details-event", (i, a, r) => OnDetailsEvent(i as MercenaryDetailDisplay, a[0] as string));
        }

        private static void OnDetailsEvent(MercenaryDetailDisplay details, string eventName)
        {
            if (details != null)
            {
                OnEvent(details, eventName, "OPEN_MYTHIC_TREASURE_INFO_POPUP", () => CloseRenownTreasures(details),
                    "GLUE_LETTUCE_MERCENARY_TUTORIAL_MYTHIC_TREASURE_TITLE", "GLUE_LETTUCE_MERCENARY_TUTORIAL_MYTHIC_TREASURE_DESCRIPTION_01",
                    "GLUE_LETTUCE_MERCENARY_TUTORIAL_MYTHIC_TREASURE_DESCRIPTION_02");
            }
        }

        // The popup opens on its event and has closed on HIDE_COMPLETE, after which the game dismisses it
        private static void OnEvent(object owner, string eventName, string openEvent, Action close, params string[] keys)
        {
            if (eventName == openEvent && Ui.IsAccessibilityEnabled() && MercenariesWords.IsSupportEnabled())
            {
                MercenariesHelpPopup.Get().Show(owner, close, keys.Select(key => GameStrings.Get(key)).ToArray());
            }
            else if (eventName == "HIDE_COMPLETE")
            {
                MercenariesHelpPopup.Get().Closed(owner);
            }
        }

        // As the board closes its other popup (the mythic level's, after SET_MYTHIC_LEVEL); if the board doesn't, then
        // what its HIDE_COMPLETE does
        private static void CloseBossRush(LettuceBountyBoardDisplay board)
        {
            if (MercenariesHelpPopup.Get().CloseTries == 0)
            {
                GameUi.Send(board.m_widgetTemplate, "HIDE_ALL");
            }
            else
            {
                Reflect.Call(board, "BountyBoardEventListener", "HIDE_COMPLETE");
            }
        }

        // What the details do when the popup has been seen and has closed (their SEEN_MYTHIC_TREASURE_INFO_POPUP and
        // HIDE_COMPLETE): the tutorial step ends, the popup is dismissed and the currencies come back
        private static void CloseRenownTreasures(MercenaryDetailDisplay details)
        {
            Reflect.Call(details, "MercDetailsEventListener", "SEEN_MYTHIC_TREASURE_INFO_POPUP");
            Reflect.Call(details, "MercDetailsEventListener", "HIDE_COMPLETE");
        }

        private static void Read(Notification popup, params string[] keys)
        {
            if (popup is TutorialNotification dialog && Ui.IsAccessibilityEnabled() && MercenariesWords.IsSupportEnabled())
            {
                TutorialDialogPopup.Read(dialog, keys.Select(key => GameStrings.Get(key)).ToArray());
            }
        }
    }

    // A help popup of Mercenaries' (the Boss Rush and Renown Treasures help): its title and text, then how to go on.
    // Enter closes it as its button does.
    internal class MercenariesHelpPopup : IUiPopup
    {
        private static readonly MercenariesHelpPopup s_instance = new MercenariesHelpPopup();

        internal static MercenariesHelpPopup Get() => s_instance;

        private object m_owner;
        private Action m_close;
        private UiTextLines m_lines;

        // How many times Enter has been pressed while it's still up
        internal int CloseTries { get; private set; }

        internal void Show(object owner, Action close, string[] texts)
        {
            m_owner = owner;
            m_close = close;
            CloseTries = 0;
            var lines = texts.SelectMany(text => (text ?? "").Split('\n')).Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
            lines.Add(GetPopupHelp());
            m_lines = new UiTextLines(this, lines);
            Ui.ShowUI(this);
            Ui.Output(this, CommonWords.UI_POPUP);
            m_lines.ReadAllLines();
        }

        internal void Closed(object owner)
        {
            if (owner == m_owner)
            {
                m_owner = null;
                Ui.HideUI(this);
            }
        }

        public void HandlePopupInput()
        {
            if (KeyBinding.CONFIRM.IsPressed())
            {
                var owner = m_owner;
                m_close?.Invoke();
                CloseTries++;
                // The game says when it has closed (HIDE_COMPLETE); when it already has, or its page has gone, this
                // isn't left up
                if (owner == null || m_owner == null || (owner is UnityEngine.Object page && page == null))
                {
                    Closed(owner);
                    Ui.HideUI(this);
                }
            }
            else
            {
                m_lines?.HandlePopupInput();
            }
        }

        public string GetPopupHelp() => Words.Format(WordKey.PRESS_KEY_TO_CONTINUE, KeyBinding.CONFIRM);
    }
}
