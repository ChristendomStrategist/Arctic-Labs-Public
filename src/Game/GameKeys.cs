using System;
using System.Collections.Generic;
using Rewired;

namespace DarkestSkies
{
    /// <summary>
    /// Keeps the game's keyboard bindings out of the mod's way. The game binds
    /// the arrows, Return, Backspace, Right Control and Page Up/Down to its own
    /// menu navigation (Rewired actions "UI ..."); the mod's navigator drives
    /// menus instead, so those keyboard bindings are switched off (gamepad ones
    /// stay). Tab (the chart) is switched off only while a menu is open, where
    /// the mod uses it to move between controls. Rewired reads the keyboard
    /// itself, so disabling the binding is the only way to stop a key.
    /// </summary>
    internal static class GameKeys
    {
        private static readonly HashSet<string> MenuActions = new HashSet<string>
        {
            "UI Navigation Vertical", "UI Navigation Horizontal", "UI Select", "UI Cancel", "UI Submit", "UI Scroll",
        };

        private static float nextCheck;
        private static bool reported;

        /// <summary>Set by screens that need a game key of their own back (the chart keeps Tab).</summary>
        public static bool TabToGame;

        public static void Tick()
        {
            float now = UnityEngine.Time.realtimeSinceStartup;
            if (now < nextCheck) return;
            nextCheck = now + 0.2f;
            try
            {
                if (!ReInput.isReady) return;
                var player = ReInput.players.GetPlayer(0);
                if (player == null) return;
                bool chartOn = !ScreenManager.Navigating || TabToGame;
                var maps = new Il2CppSystem.Collections.Generic.List<ControllerMap>();
                player.controllers.maps.GetAllMaps(ControllerType.Keyboard, maps);
                int changed = 0;
                for (int i = 0; i < maps.Count; i++)
                {
                    foreach (var em in maps[i].GetElementMaps(false))
                    {
                        var act = ReInput.mapping.GetAction(em.actionId);
                        if (act == null) continue;
                        bool want;
                        if (MenuActions.Contains(act.name)) want = false;
                        else if (act.name == "Chart") want = chartOn;
                        else continue;
                        if (em.enabled != want) { em.enabled = want; changed++; }
                    }
                }
                if (changed > 0 && (!reported || changed > 1))
                {
                    reported = true;
                    Log.Info("game keyboard bindings updated (" + changed + "), chart key " + (chartOn ? "on" : "off"));
                }
            }
            catch (Exception e) { Log.Error("game keys", e); }
        }
    }
}
