using System;
using System.Collections.Generic;
using HarmonyLib;
using Failbetter.Presentation.PresentationData;
using Skyless.Assets.Code.Skyless.UI.Presenters.Generic;

namespace DarkestSkies
{
    /// <summary>Harmony patches on game code. Each is applied on its own so one missing method cannot stop the rest.</summary>
    internal static class Patches
    {
        public static void Apply(Harmony h)
        {
            Try(h, typeof(QualityPreviewPresenter), "Init", postfix: nameof(QualityPreviewInit),
                args: new[] { typeof(PossessionPresentation), typeof(bool) });
            Log.Info("patches applied");
        }

        /// <summary>Quality icons (the Status panel) keep no name once drawn: remember it per icon.</summary>
        public static readonly Dictionary<IntPtr, string> QualityNames = new Dictionary<IntPtr, string>();

        private static void QualityPreviewInit(QualityPreviewPresenter __instance, PossessionPresentation presentation)
        {
            try
            {
                if (__instance == null || presentation == null) return;
                string n = presentation.Name;
                if (string.IsNullOrEmpty(n)) n = presentation.BaseName;
                if (!string.IsNullOrEmpty(n)) QualityNames[__instance.Pointer] = n;
            }
            catch { }
        }

        private static void Try(Harmony h, Type type, string method, string prefix = null, string postfix = null, Type[] args = null)
        {
            try
            {
                var m = args == null ? AccessTools.Method(type, method) : AccessTools.Method(type, method, args);
                if (m == null) { Log.Error("patch target missing: " + type.Name + "." + method); return; }
                h.Patch(m,
                    prefix: prefix == null ? null : new HarmonyMethod(typeof(Patches), prefix),
                    postfix: postfix == null ? null : new HarmonyMethod(typeof(Patches), postfix));
            }
            catch (Exception e) { Log.Error("patch " + type.Name + "." + method, e); }
        }
    }
}
