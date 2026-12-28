using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// The game shows its tooltips on a (long) mouse hover and builds their text
    /// on the spot, so the mod hovers the control, waits for the game's tooltip
    /// panel to show, reads it, and moves the pointer away again.
    /// </summary>
    internal static class Tooltips
    {
        private const string PanelPath = "UI Director(Clone)/Canvas-modal/Tooltip-container";
        private static int request;

        public static void Read(GameObject go, string fallback)
        {
            if (go == null) { Speech.Say(fallback ?? "No more detail."); return; }
            int my = ++request;
            Ui.Hover(go);
            float start = Time.realtimeSinceStartup;
            Poll(go, fallback, my, start);
        }

        private static void Poll(GameObject go, string fallback, int my, float start)
        {
            Later.After(0.15f, () =>
            {
                if (my != request) { Ui.Unhover(go); return; }
                string text = Current();
                if (text.Length > 0 || Time.realtimeSinceStartup - start > 1.6f)
                {
                    Ui.Unhover(go);
                    Speech.Say(text.Length > 0 ? text : (string.IsNullOrEmpty(fallback) ? "No more detail." : fallback));
                    return;
                }
                Poll(go, fallback, my, start);
            }, "tooltip");
        }

        /// <summary>The text of the tooltip panel while it is showing, else "".</summary>
        public static string Current()
        {
            var c = Find.Path(PanelPath);
            if (c == null) return "";
            for (int i = 0; i < c.childCount; i++)
            {
                var t = c.GetChild(i);
                if (!t.gameObject.activeInHierarchy) continue;
                var cg = U.Get<CanvasGroup>(t);
                if (cg != null && cg.alpha < 0.5f) continue;
                return Ui.JoinedTexts(t);
            }
            return "";
        }
    }
}
