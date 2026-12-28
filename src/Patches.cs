using System;
using HarmonyLib;
using com.jutsugames.operator112.managers_;
using UnityEngine;

namespace AccessibleOperatorII
{
    /// <summary>
    /// Decides which keys the game may still see. All of the game's own hotkeys
    /// go through the static InputManager; a prefix there runs the mod's frame
    /// first and then hides keys the mod took.
    /// </summary>
    internal static class KeyGate
    {
        /// <summary>Keys the game never gets while the mod is on a screen that uses them.</summary>
        public static Func<KeyCode, bool> Blocked = k => false;

        public static bool Allow(KeyCode k)
        {
            Driver.Frame();
            if (TextEntry.Active) return true;
            if (Keys.WasTaken(k)) return false;
            if (Blocked(k)) return false;
            return true;
        }

        public static bool AllowName(string name)
        {
            try
            {
                var k = (KeyCode)Enum.Parse(typeof(KeyCode), name, true);
                return Allow(k);
            }
            catch { return true; }
        }
    }

    internal static class Patches
    {
        public static void Apply(Harmony h)
        {
            Prefix(h, typeof(InputManager), "GetKeyDown", new[] { typeof(KeyCode) }, nameof(KeyDownPrefix));
            Prefix(h, typeof(InputManager), "GetKey", new[] { typeof(KeyCode) }, nameof(KeyPrefix));
            Prefix(h, typeof(InputManager), "GetKeyDown", new[] { typeof(string) }, nameof(KeyDownNamePrefix));
            Prefix(h, typeof(InputManager), "GetKey", new[] { typeof(string) }, nameof(KeyNamePrefix));
            GameHooks.Apply(h);
        }

        public static void Prefix(Harmony h, Type t, string method, Type[] args, string prefix)
        {
            try
            {
                var m = AccessTools.Method(t, method, args);
                if (m == null) { Log.Error("no method " + t.Name + "." + method); return; }
                h.Patch(m, prefix: new HarmonyMethod(typeof(Patches), prefix));
                Log.Info("patched " + t.Name + "." + method);
            }
            catch (Exception e) { Log.Error("patch " + t.Name + "." + method, e); }
        }

        public static void Postfix(Harmony h, Type t, string method, Type[] args, Type patchType, string postfix)
        {
            try
            {
                var m = args == null ? AccessTools.Method(t, method) : AccessTools.Method(t, method, args);
                if (m == null) { Log.Error("no method " + t.Name + "." + method); return; }
                h.Patch(m, postfix: new HarmonyMethod(patchType, postfix));
                Log.Info("hooked " + t.Name + "." + method);
            }
            catch (Exception e) { Log.Error("hook " + t.Name + "." + method, e); }
        }

        public static void PrefixOn(Harmony h, Type t, string method, Type[] args, Type patchType, string prefix)
        {
            try
            {
                var m = args == null ? AccessTools.Method(t, method) : AccessTools.Method(t, method, args);
                if (m == null) { Log.Error("no method " + t.Name + "." + method); return; }
                h.Patch(m, prefix: new HarmonyMethod(patchType, prefix));
                Log.Info("hooked " + t.Name + "." + method + " (prefix)");
            }
            catch (Exception e) { Log.Error("hook " + t.Name + "." + method, e); }
        }

        // GetKeyDown: the game sees a dev-injected key as a real one, and never a key the mod took.
        private static bool KeyDownPrefix(KeyCode key, ref bool __result)
        {
            if (!KeyGate.Allow(key)) { __result = false; return false; }
            if (Keys.InjectedNow(key) && !InputManager.BlockKeyInput) { __result = true; return false; }
            return true;
        }

        private static bool KeyPrefix(KeyCode key, ref bool __result)
        {
            if (TextEntry.Active) return true;
            if (KeyGate.Blocked(key)) { __result = false; return false; }
            return true;
        }

        private static bool KeyDownNamePrefix(string name, ref bool __result)
        {
            if (!KeyGate.AllowName(name)) { __result = false; return false; }
            return true;
        }

        private static bool KeyNamePrefix(string name, ref bool __result)
        {
            return true;
        }
    }
}
