using System;
using HarmonyLib;

namespace TypeToContinueAccess
{
    internal static class Patches
    {
        /// <summary>The two rows of the current prompt; the game keeps only the joined text.</summary>
        public static string First = "", Second = "";
        public static int Made;

        public static void Apply(Harmony h)
        {
            Try(h, typeof(Player), nameof(Player.CreateHintText), null, nameof(HintMade), new[] { typeof(string), typeof(string) });
            Try(h, typeof(CorridorManager), nameof(CorridorManager.SetDoorAtSection), null, nameof(DoorMoved), new[] { typeof(int), typeof(bool) });
            if (DevChannel.DevMode) DevKeys.Apply(h);
            Log.Info("patches applied");
        }

        private static void HintMade(string hint, string secondHint)
        {
            First = hint ?? ""; Second = secondHint ?? ""; Made++;
        }

        private static void DoorMoved(bool open) { Speech.Queue(open ? "The door swings open." : "The door closes."); }

        internal static void Try(Harmony h, Type type, string method, string prefix, string postfix, Type[] args, Type from = null)
        {
            try
            {
                var m = AccessTools.Method(type, method, args);
                if (m == null) { Log.Error("patch target missing: " + type.Name + "." + method); return; }
                from = from ?? typeof(Patches);
                h.Patch(m, prefix: prefix == null ? null : new HarmonyMethod(from, prefix), postfix: postfix == null ? null : new HarmonyMethod(from, postfix));
            }
            catch (Exception e) { Log.Error("patch " + type.Name + "." + method, e); }
        }
    }
}
