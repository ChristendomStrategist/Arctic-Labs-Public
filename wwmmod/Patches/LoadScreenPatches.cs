using System;

namespace VI_Millionaire
{
    /// <summary>
    /// Hooks for the loading screen, which had none at all.
    /// </summary>
    /// <remarks>
    /// Two hooks are enough because everything else worth saying here happens on the game's own
    /// timers rather than at a call: the tips are cycled by a coroutine and the "ready to
    /// continue" state is a flag that simply becomes true. Those are watched from the screen's
    /// own per-frame tick. These two just bracket it.
    /// </remarks>
    internal static class LoadScreenPatches
    {
        public static void RegisterHooks(HookInstaller install)
        {
            // Takes an eLoadScreenType, so the argument count is pinned rather than left to
            // resolve by name alone.
            install.Postfix("LoadScreen", "DisplayLoadScreen", typeof(LoadScreenPatches), nameof(OnLoadScreenShown), 1);
            install.Postfix("LoadScreen", "HideLoadScreen", typeof(LoadScreenPatches), nameof(OnLoadScreenHidden));
        }

        private static void OnLoadScreenShown(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "LoadScreen")) return;

            try { LoadScreenReader.Instance.OpenOrRefresh(__instance); }
            catch (Exception ex) { Log.Exception("LoadScreenPatches.OnLoadScreenShown", ex); }
        }

        private static void OnLoadScreenHidden(object __instance)
        {
            if (!GameReflect.IsInstanceOf(__instance, "LoadScreen")) return;

            try { LoadScreenReader.Instance.CloseFromGame(); }
            catch (Exception ex) { Log.Exception("LoadScreenPatches.OnLoadScreenHidden", ex); }
        }
    }
}
