using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Choosing a hero in adventures and brawls that use guest heroes (GuestHeroPickerTrayDisplay), then starting.
    // Driven by PopupHooks.cs.
    internal class GuestHeroScreen : IUiScreen, IUiPopup
    {
        private static readonly GuestHeroScreen s_instance = new GuestHeroScreen();

        internal static GuestHeroScreen For(GuestHeroPickerTrayDisplay tray)
        {
            if (tray != s_instance.m_tray)
            {
                s_instance.m_tray = tray;
                s_instance.m_heroes = null;
            }
            return s_instance;
        }

        private GuestHeroPickerTrayDisplay m_tray;

        // Null until the game's heroes are there
        private HorizontalMenu<HeroPickerItem> m_heroes;
        private bool m_chosen;

        internal void Read()
        {
            m_heroes = null;
            m_chosen = false;
            if (SceneMgr.Get().GetMode() == SceneMgr.Mode.TAVERN_BRAWL)
            {
                Ui.ShowUI(this);
                OnGainedFocus();
            }
            else
            {
                Ui.SetScreen(this);
            }
            m_heroes = new HorizontalMenu<HeroPickerItem>(this, Words.Get(WordKey.SCREEN_ADVENTURE_SCREEN_CHOOSE_ADVENTURER_TITLE), GoBack);
            foreach (var hero in m_tray.Field<List<HeroPickerButton>>("m_heroButtons"))
            {
                m_heroes.AddOption(new HeroPickerItem(this, hero), hero.TriggerRelease);
            }
            m_heroes.StartReading();
        }

        internal void OnChosenHero()
        {
            m_chosen = true;
            Ui.Output(this, Sayings.PRESS_ENTER_TO_START);
        }

        private void GoBack() => m_tray.m_backButton.TriggerRelease();

        public void HandleInput()
        {
            if (m_heroes == null)
            {
                return;
            }
            if (!m_chosen)
            {
                m_heroes.HandlePopupInput();
            }
            else if (KeyBinding.CONFIRM.IsPressed())
            {
                m_tray.Field<PlayButton>("m_playButton").TriggerRelease();
            }
            else if (KeyBinding.BACK.IsPressed())
            {
                GoBack();
            }
        }

        public string GetHelp() =>
            m_heroes == null ? ""
            : m_chosen ? Words.Format(WordKey.SCREEN_CHOOSE_ADVENTURER_SCREEN_HERO_CHOSEN_HELP, KeyBinding.CONFIRM, KeyBinding.BACK)
            : m_heroes.GetHelp();

        // Also when a message over it closes: where you were is read again
        public void OnGainedFocus()
        {
            Ui.Output(this, Words.Get(WordKey.SCREEN_CHOOSE_ADVENTURER_SCREEN_TITLE));
            if (m_chosen)
            {
                Ui.Output(this, Sayings.PRESS_ENTER_TO_START);
            }
            else
            {
                m_heroes?.ReadCurrentOption();
            }
        }

        public void HandlePopupInput() => HandleInput();

        public string GetPopupHelp() => GetHelp();
    }
}
