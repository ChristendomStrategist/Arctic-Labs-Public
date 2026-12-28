using System;

namespace VI_Millionaire
{
    /// <summary>Hooks for the shop, the pack picker and the candidate carousel.</summary>
    internal static class ShopPatches
    {
        public static void RegisterHooks(HookInstaller install)
        {
            // Shop.
            install.Postfix("MenuShop", "StartStep", typeof(ShopPatches), nameof(OnShopStart));
            install.Postfix("MenuShop", "HighlightSelected", typeof(ShopPatches), nameof(OnShopMoved));
            install.Postfix("MenuShop", "HighlightBuy", typeof(ShopPatches), nameof(OnShopBuyPrompt));

            // Question packs.
            install.Postfix("PackSelection", "StartStep", typeof(ShopPatches), nameof(OnPacksStart));
            install.Postfix("PackSelection", "HighlightSelected", typeof(ShopPatches), nameof(OnPacksMoved));

            // The pack buy prompt. Buying a pack costs money and the prompt is two buttons, so
            // the same rule applies as in the shop: it is described, and its buttons are labelled
            // from the slots they activate.
            // Linear navigation for the pack grid. Twenty-nine packs laid out in rows means the
            // game's down arrow skips most of them; MoveInMenuPack is the single method it moves
            // in, so the mod steps one pack along the list in place of it.
            install.Prefix("PackSelection", "MoveInMenuPack", typeof(ShopPatches), nameof(LinearPackMove));

            install.Postfix("PackSelection", "HighlightBuy", typeof(ShopPatches), nameof(OnPacksBuyPrompt));
            install.Postfix("PackSelection", "ResetHighlightBuy", typeof(ShopPatches), nameof(OnPacksBuyClosed));

            // A pack changing state. These are what make the screen re-read itself after a
            // purchase, which the old version never did — it confirmed nothing and never said the
            // new balance.
            install.Postfix("SimplePackHandler", "Activate", typeof(ShopPatches), nameof(OnPackActivated));
            install.Postfix("SimplePackHandler", "DeActivate", typeof(ShopPatches), nameof(OnPackDeactivated));
            install.Postfix("SimplePackHandler", "Buy", typeof(ShopPatches), nameof(OnPackBought));

        }

        // ------------------------------------------------------------ shop

        private static void OnShopStart(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "MenuShop")) return;
            if (!GameReflect.IsLive(__instance)) return;

            try { ShopScreen.Instance.Open(__instance); }
            catch (Exception ex) { Log.Exception("ShopPatches.OnShopStart", ex); }
        }

        private static void OnShopMoved(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "MenuShop")) return;

            try { ShopScreen.Instance.OnHighlightSelected(__instance); }
            catch (Exception ex) { Log.Exception("ShopPatches.OnShopMoved", ex); }
        }

        private static void OnShopBuyPrompt(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "MenuShop")) return;

            try { ShopScreen.Instance.OnHighlightBuy(__instance); }
            catch (Exception ex) { Log.Exception("ShopPatches.OnShopBuyPrompt", ex); }
        }

        // ------------------------------------------------------------ packs

        private static void OnPacksStart(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "PackSelection")) return;
            if (!GameReflect.IsLive(__instance)) return;
            if (MenuFlow.IsLoading) return;
            if (!MenuFlow.IsShowingSubStep(__instance)) return;

            try { PackSelectionScreen.Instance.OpenOrRefresh(__instance); }
            catch (Exception ex) { Log.Exception("ShopPatches.OnPacksStart", ex); }
        }

        private static void OnPacksMoved(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "PackSelection")) return;

            try
            {
                if (!ScreenStack.IsOpen(PackSelectionScreen.Instance))
                {
                    // Checked here as well as in the start hook. The game paints this screen's
                    // highlight while building it during the loading scene, and this branch —
                    // "a move on a screen the mod has not seen, so open it" — had no check at all,
                    // which is how the pack list came to be open before the player could possibly
                    // have reached it.
                    if (!GameReflect.IsLive(__instance)) return;
                    if (MenuFlow.IsLoading) return;
                    if (!MenuFlow.IsShowingSubStep(__instance)) return;

                    PackSelectionScreen.Instance.OpenOrRefresh(__instance);
                    return;
                }

                PackSelectionScreen.Instance.OnGameMoved(__instance);
            }
            catch (Exception ex)
            {
                Log.Exception("ShopPatches.OnPacksMoved", ex);
            }
        }

        /// <summary>
        /// Declines the game's grid move while the mod is driving the pack list.
        /// </summary>
        /// <remarks>
        /// Only while an arrow is actually held. This method takes no direction and is polled
        /// every frame, so it is not only a move — declining it outright left the player able to
        /// walk the pack list and never commit it, which looped the difficulty screen back to the
        /// packs and made it impossible to start a game at all.
        /// </remarks>
        /// <returns>False to skip the original method.</returns>
        private static bool LinearPackMove(object __instance)
        {
            try
            {
                if (!GameReflect.IsInstanceOf(__instance, "PackSelection")) return true;

                return !GridNavigation.ShouldSuppressWhileArrowHeld(PackSelectionScreen.Instance);
            }
            catch (Exception ex)
            {
                // A throw here would take the game's own navigation down with it, so any doubt
                // resolves in favour of letting the game move.
                Log.Exception("ShopPatches.LinearPackMove", ex);
                return true;
            }
        }

        private static void OnPacksBuyPrompt(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "PackSelection")) return;

            try
            {
                AccessItem focused = PackSelectionScreen.Instance.Current;
                PackBuyPromptScreen.Instance.OpenOrFollow(__instance, focused == null ? "" : focused.Label);
            }
            catch (Exception ex) { Log.Exception("ShopPatches.OnPacksBuyPrompt", ex); }
        }

        private static void OnPacksBuyClosed(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "PackSelection")) return;

            try { PackBuyPromptScreen.Instance.CloseFromGame(); }
            catch (Exception ex) { Log.Exception("ShopPatches.OnPacksBuyClosed", ex); }
        }

        private static void OnPackActivated(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "SimplePackHandler")) return;

            try { PackSelectionScreen.Instance.OnPackActivated(__instance); }
            catch (Exception ex) { Log.Exception("ShopPatches.OnPackActivated", ex); }
        }

        private static void OnPackDeactivated(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "SimplePackHandler")) return;

            try { PackSelectionScreen.Instance.OnPackDeactivated(__instance); }
            catch (Exception ex) { Log.Exception("ShopPatches.OnPackDeactivated", ex); }
        }

        private static void OnPackBought(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "SimplePackHandler")) return;

            try { PackSelectionScreen.Instance.OnPackBought(__instance); }
            catch (Exception ex) { Log.Exception("ShopPatches.OnPackBought", ex); }
        }
    }
}
