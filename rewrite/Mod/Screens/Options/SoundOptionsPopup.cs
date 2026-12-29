using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The game's sound options (SoundOptionsMenu). Driven by the menu-sound-options-* hooks.
    internal class SoundOptionsPopup : IUiPopup
    {
        private static readonly SoundOptionsPopup s_instance = new SoundOptionsPopup();

        internal static SoundOptionsPopup Get() => s_instance;

        private SoundOptionsMenu m_game;
        private UiMenu m_menu;

        internal void OnShown(SoundOptionsMenu game)
        {
            m_game = game;
            Ui.ShowUI(this);

            m_menu = new UiMenu(this, Words.Get(WordKey.SOUND_OPTIONS_MENU_TITLE), m_game.Field<UIBButton>("m_backButton").TriggerRelease, true);
            AddVolume(WordKey.SOUND_OPTIONS_MENU_MASTER_VOLUME_OPTION, m_game.Field<ScrollbarControl>("m_masterVolume"));
            AddVolume(WordKey.SOUND_OPTIONS_MENU_MUSIC_VOLUME_OPTION, m_game.Field<ScrollbarControl>("m_musicVolume"));
            AddVolume(WordKey.SOUND_OPTIONS_MENU_DIALOG_VOLUME_OPTION, m_game.Field<ScrollbarControl>("m_dialogVolume"));
            AddVolume(WordKey.SOUND_OPTIONS_AMBIENT_SOUNDS_VOLUME_OPTION, m_game.Field<ScrollbarControl>("m_ambienceVolume"));
            AddVolume(WordKey.SOUND_OPTIONS_MENU_SOUND_EFFECT_VOLUME_OPTION, m_game.Field<ScrollbarControl>("m_soundEffectVolume"));
            // Some layouts don't have these check boxes, and the game hides the first on phones
            // (SoundOptionsMenu.Awake)
            AddCheckBox(WordKey.SOUND_OPTIONS_MENU_SOUND_IN_BACKGROUND_OPTION, PlatformSettings.IsMobile() ? null : m_game.Field<CheckBox>("m_backgroundSound"));
            AddCheckBox(WordKey.SOUND_OPTIONS_SOUND_MONO_OPTION, m_game.Field<CheckBox>("m_monoSound"));
            m_menu.AddOption(Words.Get(WordKey.SOUND_OPTIONS_MENU_RESET_DEFAULTS_OPTION), m_game.Field<UIBButton>("m_resetDefaultsButton").TriggerRelease);
            m_menu.StartReading();
        }

        internal void OnHidden()
        {
            Ui.HideUI(this);
        }

        private void AddVolume(WordKey label, ScrollbarControl volume)
        {
            var name = Words.Get(label);
            m_menu.AddSlider(() => $"{name} {StateOf(volume)}", CommonWords.OPTIONS_MENU_ADJUST_VOLUME, steps =>
            {
                volume.SetValue(volume.GetValue() + steps * 0.1f);
                // What the game does as a slider is dragged and let go
                Reflect.Call(volume, "FireUpdateEvent");
                Reflect.Call(volume, "FireFinishEvent");
                Ui.Output(this, StateOf(volume));
            });
        }

        private static string StateOf(ScrollbarControl volume) => Sayings.OPTIONS_SCROLLBAR_STATE(volume.GetValue());

        private void AddCheckBox(WordKey label, CheckBox box)
        {
            if (box != null)
            {
                var control = new CheckBoxControl(this, Words.Get(label), box);
                m_menu.AddOption(control.GetText, control.Toggle);
            }
        }

        public void HandlePopupInput()
        {
            m_menu?.HandlePopupInput();
        }

        public string GetPopupHelp() => m_menu?.GetHelp();
    }
}
