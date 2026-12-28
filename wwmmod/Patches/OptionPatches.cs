using System;

namespace VI_Millionaire
{
    /// <summary>
    /// Hooks for the options menu.
    /// </summary>
    /// <remarks>
    /// Each page gets two hooks: one for the cursor moving between settings, one for a setting's
    /// value changing. Keeping those separate is what lets the mod phrase them differently — a
    /// focus move reads the row and its current value, a value change re-reads the same row so
    /// the player hears the new number in a form they already recognise.
    ///
    /// The old code had the same two hooks but no model behind them, so it hand-wrote an English
    /// switch over the setting's enum name for every page. That switch is why an unrecognised
    /// setting announced "Unknown", and why the announcements were English regardless of the
    /// language the game was running in.
    /// </remarks>
    internal static class OptionPatches
    {
        public static void RegisterHooks(HookInstaller install)
        {
            // The category strip. CurrentInit is the game's own "show this page" call.
            install.Postfix("MenuOption", "CurrentInit", typeof(OptionPatches), nameof(OnCategoryChanged), 0);

            install.Postfix("OptionAudio", "MoveInMenuSimple", typeof(OptionPatches), nameof(OnAudioMoved));
            install.Postfix("OptionAudio", "AddRemove", typeof(OptionPatches), nameof(OnAudioChanged));

            install.Postfix("OptionVideo", "MoveInMenuSimple", typeof(OptionPatches), nameof(OnVideoMoved));
            install.Postfix("OptionVideo", "UpdateValue", typeof(OptionPatches), nameof(OnVideoChanged));

            install.Postfix("OptionLanguage", "MoveInMenuSimple", typeof(OptionPatches), nameof(OnLanguageMoved));
            install.Postfix("OptionLanguage", "UpdateValue", typeof(OptionPatches), nameof(OnLanguageChanged));

            // Moving between settings on the key press instead of waiting out the game's input
            // buffer, which is what made this menu feel a beat behind. Only the vertical half is
            // declined — see OptionsPageScreen.OwnsCursor — because the same method also carries
            // the arrows that change a setting's value.
            install.Prefix("OptionAudio", "MoveInMenuSimple", typeof(OptionPatches), nameof(LinearAudioMove));
            install.Prefix("OptionVideo", "MoveInMenuSimple", typeof(OptionPatches), nameof(LinearVideoMove));
            install.Prefix("OptionLanguage", "MoveInMenuSimple", typeof(OptionPatches), nameof(LinearLanguageMove));
        }

        private static void OnCategoryChanged(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "MenuOption")) return;
            if (!GameReflect.IsLive(__instance)) return;

            try { OptionsCategoryScreen.Instance.OnCategoryChanged(__instance); }
            catch (Exception ex) { Log.Exception("OptionPatches.OnCategoryChanged", ex); }
        }

        private static void OnAudioMoved(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "OptionAudio")) return;

            Moved(OptionsPageScreen.Audio, __instance, "OnAudioMoved");
        }

        private static void OnAudioChanged(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "OptionAudio")) return;

            Changed(OptionsPageScreen.Audio, __instance, "OnAudioChanged");
        }

        private static void OnVideoMoved(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "OptionVideo")) return;

            Moved(OptionsPageScreen.Video, __instance, "OnVideoMoved");
        }

        private static void OnVideoChanged(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "OptionVideo")) return;

            Changed(OptionsPageScreen.Video, __instance, "OnVideoChanged");
        }

        private static void OnLanguageMoved(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "OptionLanguage")) return;

            Moved(OptionsPageScreen.Language, __instance, "OnLanguageMoved");
        }

        private static void OnLanguageChanged(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "OptionLanguage")) return;

            Changed(OptionsPageScreen.Language, __instance, "OnLanguageChanged");
        }

        private static bool LinearAudioMove(object __instance)
        {
            return !Suppress(OptionsPageScreen.Audio, __instance, "OptionAudio", "LinearAudioMove");
        }

        private static bool LinearVideoMove(object __instance)
        {
            return !Suppress(OptionsPageScreen.Video, __instance, "OptionVideo", "LinearVideoMove");
        }

        private static bool LinearLanguageMove(object __instance)
        {
            return !Suppress(OptionsPageScreen.Language, __instance, "OptionLanguage", "LinearLanguageMove");
        }

        /// <summary>
        /// Whether the game's own move along this page should be declined this frame.
        /// </summary>
        /// <remarks>
        /// Any doubt resolves in favour of letting the game move: a throw here would take the
        /// options menu's navigation down with it for sighted players too.
        /// </remarks>
        private static bool Suppress(OptionsPageScreen screen, object instance, string gameType, string where)
        {
            try
            {
                if (!GameReflect.IsInstanceOf(instance, gameType)) return false;

                return GridNavigation.ShouldSuppressVertical(screen);
            }
            catch (Exception ex)
            {
                Log.Exception("OptionPatches." + where, ex);
                return false;
            }
        }

        /// <summary>
        /// A move callback doubles as the page's open path, so the first arrow press on a page the
        /// mod has not seen brings the screen up rather than being swallowed.
        /// </summary>
        private static void Moved(OptionsPageScreen screen, object instance, string where)
        {
            try
            {
                if (!ScreenStack.IsOpen(screen)) { screen.OpenOrRefresh(instance); return; }
                screen.OnGameMoved(instance);
            }
            catch (Exception ex)
            {
                Log.Exception("OptionPatches." + where, ex);
            }
        }

        private static void Changed(OptionsPageScreen screen, object instance, string where)
        {
            try
            {
                if (!ScreenStack.IsOpen(screen)) { screen.OpenOrRefresh(instance); return; }
                screen.OnValueChanged(instance);
            }
            catch (Exception ex)
            {
                Log.Exception("OptionPatches." + where, ex);
            }
        }
    }
}
