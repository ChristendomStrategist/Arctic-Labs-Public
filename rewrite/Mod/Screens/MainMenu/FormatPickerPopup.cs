using PegasusShared;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The game's "choose a format" popup in the deck picker: Left and Right go through the formats the game offers,
    // Enter chooses one (which also closes the popup).
    class FormatPickerPopup : IUiPopup
    {
        private static FormatPickerPopup s_instance;

        private readonly DeckPickerTrayDisplay m_tray;
        private HorizontalMenu<UiTextLines> m_formats;

        private FormatPickerPopup(DeckPickerTrayDisplay tray)
        {
            m_tray = tray;
        }

        internal static void Show(DeckPickerTrayDisplay tray)
        {
            if (s_instance != null)
            {
                Hide();
            }

            s_instance = new FormatPickerPopup(tray);
            Ui.ShowUI(s_instance);
            s_instance.ReadPopup();
        }

        internal static void Hide()
        {
            Ui.HideUI(s_instance);
            s_instance = null;
        }

        // DeckPickerTrayDisplay.UpdateAvailableFormatOptions: the popup shows two formats for someone who only has one
        // (Standard and Casual), Standard and Wild for a new deck, and all three in the play menu
        private void ReadPopup()
        {
            var offered = Reflect.Call(m_tray, "GetFormatPickerEvent") as string;
            m_formats = new HorizontalMenu<UiTextLines>(this, Words.Get(WordKey.GLOBAL_CHOOSE_FORMAT), null);
            Add(VisualsFormatType.VFT_STANDARD, GameStrings.GetFormatName(FormatType.FT_STANDARD), "GLUE_TOURNAMENT_DESCRIPTION_STANDARD");
            if (offered != "2BUTTONS")
            {
                Add(VisualsFormatType.VFT_WILD, GameStrings.GetFormatName(FormatType.FT_WILD), "GLUE_TOURNAMENT_DESCRIPTION_WILD");
            }
            if (offered != "2BUTTONS_WILD")
            {
                Add(VisualsFormatType.VFT_CASUAL, GameStrings.Get("GLUE_TOURNAMENT_CASUAL"), "GLUE_TOURNAMENT_DESCRIPTION_CASUAL");
            }
            m_formats.StartReading();
        }

        private void Add(VisualsFormatType format, string name, string descriptionKey)
        {
            var tray = m_tray;
            m_formats.AddOption(new UiTextLines(this, name, GameStrings.Get(descriptionKey)), () => tray.SwitchFormatTypeAndRankedPlayMode(format));
        }

        public string GetPopupHelp()
        {
            return m_formats?.GetHelp();
        }

        public void HandlePopupInput()
        {
            m_formats?.HandlePopupInput();
        }
    }
}
