using System.Collections.Generic;
using HearthstoneAccess.Core;

// The game menu (Escape: concede, options, quit...), with the mod options after Options. Driven by the menu-game-menu-*
// hooks (MenuHooks.cs).
namespace HearthstoneAccess
{
    internal class GameMenuPopup : IUiPopup
    {
        private static readonly GameMenuPopup s_instance = new GameMenuPopup();

        internal static GameMenuPopup Get() => s_instance;

        private GameMenu m_gameMenu;

        private UiMenu m_menu;

        private List<UIBButton> m_allButtons => m_gameMenu.Field<List<UIBButton>>("m_allButtons");
        private UIBButton m_quitButton => m_gameMenu.Field<UIBButton>("m_quitButton");
        private UIBButton m_optionsButton => m_gameMenu.Field<UIBButton>("m_optionsButton");

        internal void OnShown(GameMenu gameMenu)
        {
            m_gameMenu = gameMenu;
            ReadMenu();
        }

        internal void OnHidden()
        {
            Ui.HideUI(this);
        }

        private void ReadMenu()
        {
            m_menu = new UiMenu(this, CommonWords.GAME_MENU_TITLE, CloseMainMenu, true);

            bool addedModOptions = false;
            // The buttons the game puts in its menu now, in the order they're always in here (Quit comes last)
            var shown = Reflect.Call(m_gameMenu, "GetButtons") as List<UIBButton> ?? new List<UIBButton>();
            var buttons = new List<UIBButton>(m_allButtons);
            if (m_quitButton != null && buttons.Remove(m_quitButton))
            {
                buttons.Add(m_quitButton);
            }
            foreach (var btn in buttons)
            {
                if (shown.Contains(btn))
                {
                    if (!addedModOptions && btn == m_quitButton)
                    {
                        AddModOptions();
                        addedModOptions = true;
                    }
                    m_menu.AddOption(btn.GetText(), () => btn.TriggerRelease());
                    if (!addedModOptions && btn == m_optionsButton)
                    {
                        AddModOptions();
                        addedModOptions = true;
                    }
                }
            }
            if (!addedModOptions)
            {
                AddModOptions();
            }

            Ui.ShowUI(this);
            m_menu.StartReading();
        }

        // The mod's own options, after Options
        private void AddModOptions()
        {
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_MOD_OPTIONS", "Mod options"), () => ModOptionsPopup.Open(() =>
            {
                if (m_gameMenu != null && m_menu != null)
                {
                    m_menu.StartReading();
                }
            }));
        }

        public void HandlePopupInput()
        {
            m_menu?.HandlePopupInput();
        }

        private void CloseMainMenu()
        {
            BnetBar.Get().HideGameMenu();
        }

        public string GetPopupHelp()
        {
            return m_menu?.GetHelp();
        }
    }
}
