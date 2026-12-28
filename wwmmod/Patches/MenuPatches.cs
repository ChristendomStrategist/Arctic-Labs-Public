using System;

namespace VI_Millionaire
{
    /// <summary>
    /// Hooks for the menus outside a round: the main menu, the mode and option lists, and the
    /// first-launch language picker.
    /// </summary>
    /// <remarks>
    /// Every screen is opened from the game's own "this screen started" callback and followed
    /// through its own "the highlight moved" callback. That pairing is what removes the whole
    /// family of silent-on-re-entry bugs the old version had: there is no cached index to go
    /// stale, because opening a screen always rebuilds and always announces.
    /// </remarks>
    internal static class MenuPatches
    {
        public static void RegisterHooks(HookInstaller install)
        {
            // Main menu. HighlightSelected covers the mouse; MoveInMenu covers the keyboard and
            // the controller. MainMenu has no OnEnable, so there is nothing else to hook.
            install.Postfix("MainMenu", "StartStep", typeof(MenuPatches), nameof(OnMainMenuStart));
            install.Postfix("MainMenu", "MoveInMenu", typeof(MenuPatches), nameof(OnMainMenuMoved));
            install.Postfix("MainMenu", "HighlightSelected", typeof(MenuPatches), nameof(OnMainMenuMoved));

            install.Postfix("SimpleChoice", "StartStep", typeof(MenuPatches), nameof(OnSimpleChoiceStart));
            install.Postfix("SimpleChoice", "MoveInMenuSimple", typeof(MenuPatches), nameof(OnSimpleChoiceMoved));
            install.Postfix("SimpleChoice", "HighlightSelected", typeof(MenuPatches), nameof(OnSimpleChoiceMoved));

            install.Postfix("SimpleOption", "StartStep", typeof(MenuPatches), nameof(OnSimpleOptionStart));
            install.Postfix("SimpleOption", "MoveInMenuSimple", typeof(MenuPatches), nameof(OnSimpleOptionMoved));
            install.Postfix("SimpleOption", "HighlightSelected", typeof(MenuPatches), nameof(OnSimpleOptionMoved));

            // Credits. Found by auditing the main menu against what the mod models: it sits one
            // keypress from the top level and had no coverage at all. PopulateCredits matters as
            // well as StartStep, because the text arrives after the screen does.
            install.Postfix("MenuCredit", "StartStep", typeof(MenuPatches), nameof(OnCreditsStart));
            install.Postfix("MenuCredit", "PopulateCredits", typeof(MenuPatches), nameof(OnCreditsPopulated));

            install.Postfix("LanguageStep", "StartStep", typeof(MenuPatches), nameof(OnLanguageStart));
            install.Postfix("LanguageStep", "ShowHideOrange", typeof(MenuPatches), nameof(OnLanguageShown));
            install.Postfix("LanguageStep", "FinishStep", typeof(MenuPatches), nameof(OnLanguageConfirmed));
        }

        // ------------------------------------------------------------ main menu

        private static void OnMainMenuStart(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "MainMenu")) return;
            if (!GameReflect.IsLive(__instance)) return;

            try
            {
                // Before the screen is built, so the menu the mod describes is the menu the game
                // is left navigating.
                MainMenuScreen.Instance.OpenOrRefresh(__instance, fromStart: true);
                MainMenuScreen.Instance.HideAdditionalContent();
                MainMenuScreen.Instance.Refresh();
            }
            catch (Exception ex) { Log.Exception("MenuPatches.OnMainMenuStart", ex); }
        }

        private static void OnMainMenuMoved(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "MainMenu")) return;

            try
            {
                // The move callback doubles as the open path: if the player reached the menu by a
                // route with no start callback, the first arrow press still brings the screen up.
                if (!ScreenStack.IsOpen(MainMenuScreen.Instance))
                {
                    MainMenuScreen.Instance.OpenOrRefresh(__instance);
                    return;
                }

                MainMenuScreen.Instance.OnGameMoved(__instance);
            }
            catch (Exception ex)
            {
                Log.Exception("MenuPatches.OnMainMenuMoved", ex);
            }
        }

        // ------------------------------------------------------------ mode and difficulty

        private static void OnSimpleChoiceStart(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "SimpleChoice")) return;
            if (!GameReflect.IsLive(__instance)) return;

            try { ChoiceScreen.SimpleChoice.OpenOrRefresh(__instance); }
            catch (Exception ex) { Log.Exception("MenuPatches.OnSimpleChoiceStart", ex); }
        }

        private static void OnSimpleChoiceMoved(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "SimpleChoice")) return;

            try
            {
                if (!ScreenStack.IsOpen(ChoiceScreen.SimpleChoice))
                {
                    ChoiceScreen.SimpleChoice.OpenOrRefresh(__instance);
                    return;
                }

                ChoiceScreen.SimpleChoice.OnGameMoved(__instance);
            }
            catch (Exception ex)
            {
                Log.Exception("MenuPatches.OnSimpleChoiceMoved", ex);
            }
        }

        // ------------------------------------------------------------ timer and gameplay options

        private static void OnSimpleOptionStart(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "SimpleOption")) return;
            if (!GameReflect.IsLive(__instance)) return;

            try { ChoiceScreen.SimpleOption.OpenOrRefresh(__instance); }
            catch (Exception ex) { Log.Exception("MenuPatches.OnSimpleOptionStart", ex); }
        }

        /// <summary>
        /// Both of the game's move callbacks land here.
        /// </summary>
        /// <remarks>
        /// The old version patched these two separately with two different change-guards, so
        /// depending on the order the game called them an entry was announced twice or not at
        /// all. Routing both into <c>FollowGameIndex</c>, which only speaks when the index really
        /// changed, makes the duplication harmless.
        /// </remarks>
        private static void OnSimpleOptionMoved(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "SimpleOption")) return;

            try
            {
                if (!ScreenStack.IsOpen(ChoiceScreen.SimpleOption))
                {
                    ChoiceScreen.SimpleOption.OpenOrRefresh(__instance);
                    return;
                }

                ChoiceScreen.SimpleOption.OnGameMoved(__instance);
            }
            catch (Exception ex)
            {
                Log.Exception("MenuPatches.OnSimpleOptionMoved", ex);
            }
        }

        // ------------------------------------------------------------ credits

        private static void OnCreditsStart(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "MenuCredit")) return;
            if (!GameReflect.IsLive(__instance)) return;

            try { CreditsScreen.Instance.OpenOrRefresh(__instance); }
            catch (Exception ex) { Log.Exception("MenuPatches.OnCreditsStart", ex); }
        }

        private static void OnCreditsPopulated(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "MenuCredit")) return;
            if (!GameReflect.IsLive(__instance)) return;

            try { CreditsScreen.Instance.OnPopulated(__instance); }
            catch (Exception ex) { Log.Exception("MenuPatches.OnCreditsPopulated", ex); }
        }

        // ------------------------------------------------------------ language picker

        private static void OnLanguageStart(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "LanguageStep")) return;
            if (!GameReflect.IsLive(__instance)) return;

            try { LanguageScreen.Instance.OpenOrRefresh(__instance); }
            catch (Exception ex) { Log.Exception("MenuPatches.OnLanguageStart", ex); }
        }

        /// <summary>
        /// The game calls this to switch a country's highlight on and off; only the "on" call
        /// tells us anything, and the screen re-reads which highlight is lit rather than trusting
        /// the argument.
        /// </summary>
        private static void OnLanguageShown(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "LanguageStep")) return;

            try
            {
                if (!ScreenStack.IsOpen(LanguageScreen.Instance))
                {
                    LanguageScreen.Instance.OpenOrRefresh(__instance);
                    return;
                }

                LanguageScreen.Instance.OnSelectionShown(__instance);
            }
            catch (Exception ex)
            {
                Log.Exception("MenuPatches.OnLanguageShown", ex);
            }
        }

        private static void OnLanguageConfirmed(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "LanguageStep")) return;

            try { LanguageScreen.Instance.OnConfirmed(__instance); }
            catch (Exception ex) { Log.Exception("MenuPatches.OnLanguageConfirmed", ex); }
        }
    }
}
