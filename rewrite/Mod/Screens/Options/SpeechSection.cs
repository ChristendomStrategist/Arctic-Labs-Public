using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;
using HearthstoneAccess.Platform;

namespace HearthstoneAccess
{
    // Speech, a section of the mod options: who does the talking, and how it sounds.
    //   Your screen reader, or the mod's own voice: Enter switches
    //   With the mod's own voice (the Mac's system voice, the Windows voice): which voice, sliders for its speed, volume
    //   and pitch, and all three back to how they came
    //   With VoiceOver: a slider for how long to wait for it. A screen reader has its own settings for the rest.
    internal sealed class SpeechSection
    {
        private readonly ModOptionsPopup m_popup;
        private readonly UiMenu m_menu;
        private bool m_forOwnVoice;

        private SpeechSection(ModOptionsPopup popup)
        {
            m_popup = popup;
            m_menu = popup.CreateSubMenu(Name);
        }

        internal static string Name => Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_SPEECH", "Speech");

        internal static void Open(ModOptionsPopup popup)
        {
            var section = new SpeechSection(popup);
            section.AddItems();
            popup.ShowSubMenu(section.m_menu, section.Refresh);
        }

        private void AddItems()
        {
            m_forOwnVoice = MacSpeech.UsesOwnVoice;
            m_menu.AddOption(() => MacSpeech.DescribeSpeech(), () =>
            {
                MacSpeech.SwitchVoice();
                Refresh();
            });
            if (m_forOwnVoice)
            {
                m_menu.AddOption(DescribeVoice, OpenVoices);
                m_menu.AddSlider(MacSpeech.DescribeSpeed, Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_ADJUST_SPEED", "Use the left and right arrow keys to adjust the speed"), MacSpeech.ChangeSpeechSpeed);
                m_menu.AddSlider(MacSpeech.DescribeVolume, CommonWords.OPTIONS_MENU_ADJUST_VOLUME, MacSpeech.ChangeVolume);
                m_menu.AddSlider(MacSpeech.DescribePitch, Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_ADJUST_PITCH", "Use the left and right arrow keys to adjust the pitch"), MacSpeech.ChangePitch);
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_RESET_VOICE", "Reset speed, volume and pitch"), MacSpeech.ResetVoice);
            }
            else if (!OS.IsWindows)
            {
                m_menu.AddSlider(MacSpeech.DescribeWait, Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_ADJUST_WAIT", "Use the left arrow key for shorter pauses, and the right arrow key for fewer cut-offs"), MacSpeech.ChangeSpeechSpeed);
            }
            m_menu.AddOption(GameStrings.Get("GLOBAL_BACK"), m_popup.GoBack);
        }

        // Before a key: someone else may be talking by now, after the first item, Shift+F9, or a screen reader that was
        // started or quit. The items are then the ones for it.
        private void Refresh()
        {
            if (m_forOwnVoice == MacSpeech.UsesOwnVoice)
            {
                return;
            }
            int index = m_menu.GetIndex();
            m_menu.Clear();
            AddItems();
            m_menu.SetIndex(Math.Min(index, m_menu.GetNumItems() - 1));
            m_menu.ContinueSilently();
        }

        private static string DescribeVoice()
        {
            var voice = MacSpeech.VoiceInUse();
            return voice == null ? Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_VOICES", "Voices") : Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_VOICE", "Voice: {0}", voice.Name);
        }

        // The voices of the game's language, and the other languages in a list of their own. Enter uses a voice at once
        // and stays in the list, to try the next one.
        private void OpenVoices()
        {
            var homeLocale = VoiceList.LocaleOf(Localization.GetLocale().ToString());
            var others = VoiceList.ByLanguage(MacSpeech.Voices(), homeLocale);
            var home = others.Find(group => group.Language == new Voice("", "", homeLocale).Language);
            others.Remove(home);
            var menu = CreateList(Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_VOICES", "Voices"));
            menu.AddOption(VoiceSettings.DescribeDefault(null), () => MacSpeech.ChooseVoice(null));
            AddVoices(menu, home, homeLocale);
            if (others.Count > 0)
            {
                if (others.Exists(HasVoiceInUse))
                {
                    menu.SetIndex(menu.GetNumItems());
                }
                menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_OTHER_LANGUAGES", "Other languages"), () => OpenLanguages(others, homeLocale));
            }
            Show(menu);
        }

        private void OpenLanguages(List<VoiceGroup> languages, string homeLocale)
        {
            var menu = CreateList(Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_OTHER_LANGUAGES", "Other languages"));
            foreach (var language in languages)
            {
                if (HasVoiceInUse(language))
                {
                    menu.SetIndex(menu.GetNumItems());
                }
                menu.AddOption(language.Name, () =>
                {
                    var voices = CreateList(language.Name);
                    AddVoices(voices, language, homeLocale);
                    Show(voices);
                });
            }
            Show(menu);
        }

        private static bool HasVoiceInUse(VoiceGroup group)
        {
            var current = MacSpeech.VoiceInUse();
            return current != null && group.Voices.Exists(voice => voice.Id == current.Id);
        }

        private UiMenu CreateList(string name)
        {
            var menu = m_popup.CreateSubMenu(name);
            menu.LettersFindItems = true;
            return menu;
        }

        // Each list starts at the voice in use, when it's in there
        private static void AddVoices(UiMenu menu, VoiceGroup group, string homeLocale)
        {
            if (group == null)
            {
                return;
            }
            var current = MacSpeech.VoiceInUse();
            foreach (var voice in group.Voices)
            {
                if (voice.Id == current?.Id)
                {
                    menu.SetIndex(menu.GetNumItems());
                }
                menu.AddOption(group.NameOf(voice, homeLocale), () => MacSpeech.ChooseVoice(voice));
            }
        }

        private void Show(UiMenu menu)
        {
            menu.AddOption(GameStrings.Get("GLOBAL_BACK"), m_popup.GoBack);
            m_popup.ShowSubMenu(menu);
        }
    }
}
