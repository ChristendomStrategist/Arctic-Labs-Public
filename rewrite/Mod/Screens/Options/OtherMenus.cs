using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The game's small button menus under its options: Other (MiscellaneousMenu: Credits) and Privacy (PrivacyMenu:
    // privacy rights, the privacy policy, privacy settings). Their buttons in the game's order, with the game's labels;
    // Enter presses one, Backspace goes back as the game's Escape does. Driven by the menu-list-* hooks
    // (MenuHooks.cs).
    internal class ButtonListPopup : IUiPopup
    {
        private static readonly ButtonListPopup s_instance = new ButtonListPopup();

        internal static ButtonListPopup Get() => s_instance;

        private ButtonListMenu m_game;
        private UiMenu m_menu;

        // The menus read here, with the game's word for each title (their Awake)
        internal static string TitleOf(ButtonListMenu menu)
        {
            switch (menu)
            {
                case MiscellaneousMenu _:
                    return GameStrings.Get("GLOBAL_OPTIONS_MISCELLANEOUS_LABEL");
                case PrivacyMenu _:
                    return GameStrings.Get("GLOBAL_AADC_BUTTON_PRIVACY");
                default:
                    return null;
            }
        }

        internal void OnShown(ButtonListMenu menu)
        {
            m_game = menu;
            m_menu = new UiMenu(this, TitleOf(menu), GoBack, true);
            var buttons = Reflect.Call(menu, "GetButtons") as List<UIBButton> ?? new List<UIBButton>();
            foreach (var button in buttons)
            {
                if (button != null)
                {
                    var pressed = button;
                    m_menu.AddOption(pressed.GetText(), pressed.TriggerRelease);
                }
            }
            Ui.ShowUI(this);
            m_menu.StartReading();
        }

        internal void OnHidden(ButtonListMenu menu)
        {
            if (menu == m_game)
            {
                Ui.HideUI(this);
            }
        }

        // What the game's Escape does here (BnetBar.HandleEscapeKey): Privacy goes back to the options, Other just
        // closes
        private void GoBack()
        {
            m_game.Hide();
            if (m_game is PrivacyMenu)
            {
                OptionsMenu.Get()?.Show();
            }
        }

        public void HandlePopupInput() => m_menu?.HandlePopupInput();

        public string GetPopupHelp() => m_menu?.GetHelp();
    }

    // The game's privacy settings (PrivacySettingsMenu): its check boxes, each as the game has it (PrivacyGate), and
    // Done. A check box asks first in a popup of its own (PrivacyFeaturesPopup, DialogPopup.cs), and this reads its
    // place again when that closes. Driven by the menu-privacy-settings-* hooks (MenuHooks.cs).
    internal class PrivacySettingsPopup : IUiRefocusable
    {
        private static readonly PrivacySettingsPopup s_instance = new PrivacySettingsPopup();

        internal static PrivacySettingsPopup Get() => s_instance;

        private PrivacySettingsMenu m_game;
        private UiMenu m_menu;

        internal void OnShown(PrivacySettingsMenu menu)
        {
            m_game = menu;
            m_menu = new UiMenu(this, GameStrings.Get("GLOBAL_AADC_BUTTON_PRIVACYSETTINGS"), GoBack, true);
            // The check boxes the game shows here (PrivacySettingsMenu.UpdateCheckboxes and InitializeOptIn)
            AddFeature(menu.m_chatCheckbox, PrivacyFeatures.CHAT, "GLOBAL_AADC_PRIVACYSETTINGSPOPUP_SOCIAL_CHATMESSAGES");
            if (Hearthstone.Util.RegionUtils.IsCNLegalRegion)
            {
                AddFeature(menu.m_personalizedShopOffersCheckbox, PrivacyFeatures.PERSONALIZED_STORE_ITEMS, "GLOBAL_AADC_PRIVACYSETTINGSPOPUP_SOCIAL_SPECIALOFFERS");
            }
            AddFeature(menu.m_nearbyFriendsCheckbox, PrivacyFeatures.NEARBY_FRIENDS, "GLOBAL_AADC_PRIVACYSETTINGSPOPUP_SOCIAL_NEARBYFRIENDS");
            if (PlatformSettings.IsMobile())
            {
                AddFeature(menu.m_pushNotificationsCheckbox, PrivacyFeatures.PUSH_NOTIFICATIONS, "GLOBAL_AADC_PRIVACYSETTINGSPOPUP_DEVICE_PUSHNOTIFICATIONS");
            }
            AddButton(menu.m_personalizedShopRulesButton, "GLUE_RULES_FOR_PERSONALIZED_SHOP_OFFERS");
            AddButton(menu.m_doneButton, "GLOBAL_DONE");
            Ui.ShowUI(this);
            m_menu.StartReading();
        }

        internal void OnHidden(PrivacySettingsMenu menu)
        {
            if (menu == m_game)
            {
                Ui.HideUI(this);
            }
        }

        // What the game's Escape does here (BnetBar.HandleEscapeKey): back to the Privacy menu, when there is one
        private void GoBack()
        {
            m_game.Hide();
            PrivacyMenu.Get()?.Show();
        }

        // The game asks in a popup before it changes one, so Enter only presses the box: the popup says the rest
        private void AddFeature(CheckBox box, PrivacyFeatures feature, string labelKey)
        {
            if (box == null)
            {
                return;
            }
            var control = new CheckBoxControl(this, GameStrings.Get(labelKey), box.TriggerRelease, () => PrivacyGate.Get().FeatureEnabled(feature));
            m_menu.AddOption(control.GetText, box.TriggerRelease);
        }

        // One of its buttons, with the label the game gave it (or the game's word for it)
        private void AddButton(UIBButton button, string fallbackKey)
        {
            if (button != null)
            {
                var label = button.GetText();
                m_menu.AddOption(string.IsNullOrEmpty(label) ? GameStrings.Get(fallbackKey) : label, button.TriggerRelease);
            }
        }

        public void OnGainedFocus() => m_menu?.ReadCurrentOption();

        public void HandlePopupInput() => m_menu?.HandlePopupInput();

        public string GetPopupHelp() => m_menu?.GetHelp();
    }
}
