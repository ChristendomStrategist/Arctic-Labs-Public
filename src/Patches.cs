using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Call911.Managers;
using HarmonyLib;
using UnityEngine;

namespace AccessibleOperator
{
    /// <summary>
    /// Decides which game hotkeys the game may still see. The game reads keys
    /// with Input.GetKeyDown in a few Update methods; those calls are rewritten
    /// to go through here.
    /// </summary>
    internal static class KeyGate
    {
        /// <summary>Set by the duty screen while the mod has its own menu open, so Escape closes that instead.</summary>
        public static bool ModMenuOpen;

        /// <summary>The frame the player last pressed a game speed key.</summary>
        public static int SpeedKeyFrame = -1;

        public static bool GameManagerKey(KeyCode k)
        {
            switch (k)
            {
                case KeyCode.Space:   // show/hide map statuses: no use without sight, the mod uses Space
                case KeyCode.Tab:     // select next unit: the mod has its own unit list
                // The game's P only pauses; nothing but X or a mouse click resumes. The duty
                // screen makes P a spoken toggle (players sat paused for minutes not knowing).
                case KeyCode.P:
                    return false;
                case KeyCode.Z:
                case KeyCode.X:
                    // Pause, slower, faster: the speed hook announces only changes these keys made.
                    if (!Keys.GameKeyDown(k)) return false;
                    SpeedKeyFrame = Time.frameCount;
                    return true;
                case KeyCode.Escape:
                {
                    // The game's Escape (close the report, quit the duty, quit to the menu) is
                    // wanted only on the duty summary, which it closes and saves. Every other
                    // screen acts on Escape itself: on a tip, a tutorial box or a confirmation the
                    // game's Escape opened a quit prompt underneath.
                    var cur = ScreenManager.Current;
                    bool gameOwns = cur == null || cur is SummaryScreen || cur is FallbackScreen;
                    if (!gameOwns || ModMenuOpen || TextEntry.Active) return false;
                    break;
                }
            }
            return Keys.GameKeyDown(k);
        }

        // Home takes a screenshot; the mod uses Home for list navigation (Print Screen still works).
        public static bool ScreenshotKey(KeyCode k) { return k != KeyCode.Home && Keys.GameKeyDown(k); }

        // Escape stops the credits; gated only so dev-channel keys reach it like real ones.
        public static bool PlainKey(KeyCode k) { return Keys.GameKeyDown(k); }

        // F1 opens the cheat console; the mod uses F1 for help (the backquote key still opens it).
        public static bool ConsoleKey(KeyCode k) { return k != KeyCode.F1 && Keys.GameKeyDown(k); }
    }

    internal static class Patches
    {
        private static readonly MethodInfo GetKeyDown = AccessTools.Method(typeof(Input), "GetKeyDown", new[] { typeof(KeyCode) });

        public static void Apply(Harmony h)
        {
            Gate(h, typeof(GameManager), "Update", "GameManagerKey");
            Gate(h, typeof(Screenshoter), "Update", "ScreenshotKey");
            Gate(h, typeof(ConsoleManager), "Update", "ConsoleKey");
            Gate(h, typeof(CreditsManager), "Update", "PlainKey");
            GameHooks.Apply(h);
        }

        private static readonly Dictionary<MethodBase, MethodInfo> gateFor = new Dictionary<MethodBase, MethodInfo>();

        private static void Gate(Harmony h, Type type, string method, string gate)
        {
            try
            {
                var target = AccessTools.Method(type, method);
                gateFor[target] = AccessTools.Method(typeof(KeyGate), gate);
                h.Patch(target, transpiler: new HarmonyMethod(typeof(Patches), "Transpile"));
                Log.Info("key gate on " + type.Name + "." + method);
            }
            catch (Exception e) { Log.Error("gate " + type.Name, e); }
        }

        private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> ins, MethodBase original)
        {
            MethodInfo gate = gateFor[original];
            int n = 0;
            foreach (var ci in ins)
            {
                if ((ci.opcode == OpCodes.Call || ci.opcode == OpCodes.Callvirt) && ci.operand is MethodInfo mi && mi == GetKeyDown)
                {
                    ci.opcode = OpCodes.Call;
                    ci.operand = gate;
                    n++;
                }
                yield return ci;
            }
            Log.Info("  rewrote " + n + " key reads in " + original.DeclaringType.Name + "." + original.Name);
        }
    }
}
