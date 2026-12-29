using Hearthstone.DataModels;
using System;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    class GameModesScreen : IUiScreen
    {
        private enum State { LOADING, MAIN_MENU };

        private State m_curState = State.LOADING;

        private UiMenu m_mainMenu;

        private GameModeSceneDataModel m_gameModeSceneDataModel;

        private static GameModesScreen s_instance = new GameModesScreen();

        internal static GameModesScreen Get()
        {
            return s_instance;
        }

        public void OnDisplayReady(GameModeSceneDataModel gameModeSceneDataModel)
        {
            try
            {
                m_gameModeSceneDataModel = gameModeSceneDataModel;

                SetupMainMenu();

                Ui.SetScreen(this);
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
        }

        private void SetupMainMenu()
        {
            m_mainMenu = new UiMenu(this, Words.Get(WordKey.GLOBAL_CHOOSE_MODE), OnClickBackButton);
            m_mainMenu.AddOption(KeyBinding.MODES_SOLO_ADVENTURES, () => HubScreen.WithBadge(GameStrings.Get("GLUE_ADVENTURE"), GetSoloAdventuresButton()?.IsNew == true), OnClickSoloAdventures);
            m_mainMenu.AddOption(KeyBinding.MODES_TAVERN_BRAWL, () => HubScreen.WithBadge(CommonWords.HUB_TAVERN_BRAWL_OPTION, GetTavernBrawlButton()?.IsNew == true), OnClickTavernBrawl);
            var mercenariesButton = MercenariesWords.IsSupportEnabled() ? GetMercenariesButton() : null;
            if (mercenariesButton != null)
            {
                string name = string.IsNullOrEmpty(mercenariesButton.Name) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MODE_NAME", "Mercenaries") : mercenariesButton.Name;
                m_mainMenu.AddOption(KeyBinding.MODES_MERCENARIES, () => HubScreen.WithBadge(name, mercenariesButton.IsNew), OnClickMercenaries);
            }
            m_mainMenu.AddOption(CommonWords.SCREEN_GO_BACK, OnClickBackButton);

            m_curState = State.MAIN_MENU;
        }

        private void OnClickBackButton()
        {
            GameModeDisplay.Get().Field<UIBButton>("m_backButton").TriggerRelease();
        }

        private void OnClickSoloAdventures()
        {
            var soloAdventuresButton = GetSoloAdventuresButton();

            if (soloAdventuresButton == null)
            {
                ModLog.Error(new Exception("Could not find solo adventures button"));
                Ui.Output(this, Words.Get(WordKey.GLOBAL_CANNOT_DO_THAT));
                return;
            }

            GameModeDisplay.Get().SelectMode(soloAdventuresButton);
            if (!GameModeDisplay.Get().CanEnterMode(out var reason, out _))
            {
                Ui.Output(this, reason);
                return;
            }
            GameModeDisplay.Get().Field<PlayButton>("m_playButton").TriggerRelease();
        }

        private void OnClickTavernBrawl()
        {
            var tavernBrawlButton = GetTavernBrawlButton();
            if (tavernBrawlButton == null)
            {
                ModLog.Error(new Exception("Could not find tavern brawl button"));
                Ui.Output(this, Words.Get(WordKey.GLOBAL_CANNOT_DO_THAT));
                return;
            }

            GameModeDisplay.Get().SelectMode(tavernBrawlButton);
            if (!GameModeDisplay.Get().CanEnterMode(out var reason, out _))
            {
                Ui.Output(this, reason);
                return;
            }
            GameModeDisplay.Get().Field<PlayButton>("m_playButton").TriggerRelease();
        }

        // The player has been told that Mercenaries needs a download; the next Enter starts it
        private bool m_mercenariesDownloadOffered;

        private void OnClickMercenaries()
        {
            var button = GetMercenariesButton();
            if (button == null)
            {
                ModLog.Error(new Exception("Could not find mercenaries button"));
                Ui.Output(this, Words.Get(WordKey.GLOBAL_CANNOT_DO_THAT));
                return;
            }

            var display = GameModeDisplay.Get();
            display.SelectMode(button);
            if (!display.CanEnterMode(out var reason, out var lockedStatus))
            {
                ModLog.Detail($"Mercenaries locked: {lockedStatus} {reason}");
                if (lockedStatus == GameModeDisplay.ModeLockedStatus.DownloadRequired)
                {
                    if (!m_mercenariesDownloadOffered)
                    {
                        m_mercenariesDownloadOffered = true;
                        Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_DOWNLOAD_NEEDED", "Mercenaries needs extra game data to be downloaded first. Press Enter again to start the download."));
                        return;
                    }
                    if (display.StartModuleDownload())
                    {
                        Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_DOWNLOAD_STARTED", "Download started. Come back to this menu in a few minutes and choose Mercenaries again."));
                    }
                    else
                    {
                        Ui.Output(this, reason);
                    }
                    return;
                }
                if (lockedStatus == GameModeDisplay.ModeLockedStatus.Downloading)
                {
                    Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_STILL_DOWNLOADING", "Mercenaries is still downloading. Try again in a few minutes."));
                    return;
                }
                Ui.Output(this, reason);
                return;
            }
            ModLog.Detail("Entering Mercenaries");
            display.Field<PlayButton>("m_playButton").TriggerRelease();
        }

        private GameModeButtonDataModel GetMercenariesButton()
        {
            foreach (var button in m_gameModeSceneDataModel.GameModeButtons)
            {
                var record = GameDbf.GameMode.GetRecord(button.GameModeRecordId);
                if (record != null && record.LinkedScene == "LETTUCE_VILLAGE")
                {
                    return button;
                }
            }

            return null;
        }

        private GameModeButtonDataModel GetSoloAdventuresButton()
        {
            foreach (var button in m_gameModeSceneDataModel.GameModeButtons)
            {
                if (button.GameModeRecordId == 6)
                {
                    return button;
                }
            }

            return null;
        }

        private GameModeButtonDataModel GetTavernBrawlButton()
        {
            foreach (var button in m_gameModeSceneDataModel.GameModeButtons)
            {
                if (button.GameModeRecordId == 8)
                {
                    return button;
                }
            }

            return null;
        }

        public void HandleInput()
        {
            if (m_curState == State.MAIN_MENU)
            {
                m_mainMenu?.HandlePopupInput();
            }
        }

        public string GetHelp()
        {
            switch (m_curState)
            {
                case State.MAIN_MENU:
                    return m_mainMenu?.GetHelp();
                default:
                    break;
            }

            return "";
        }

        public void OnGainedFocus()
        {
            if (m_curState == State.MAIN_MENU)
            {
                m_mainMenu.StartReading();
            }
        }
    }
}
