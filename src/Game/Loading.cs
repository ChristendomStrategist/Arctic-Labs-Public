using Skyless.Assets.Code.Skyless.UI.Presenters.Loading;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// The loading screen: its tip is read, and its end is said. Behind it the
    /// sky is there long before it can be flown (close to a minute in a new
    /// game), so without this the controls seem dead.
    /// </summary>
    internal static class Loading
    {
        private static BasicLoadingScreenPresenter panel;
        private static float next, shownAt, saidAt;
        private static bool told;

        public static bool Shown { get { return shownAt > 0f; } }

        public static void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (now >= next)
            {
                next = now + 0.3f;
                bool up = false;
                try
                {
                    if (panel == null && (World.Player == null || World.Loading)) panel = U.FindOne<BasicLoadingScreenPresenter>();
                    up = panel != null && Ui.Visible(panel.gameObject);
                }
                catch { panel = null; }
                if (up)
                {
                    if (shownAt == 0f) { shownAt = now; told = false; }
                    string tip = "";
                    try { if (panel.Tip != null) tip = Speech.Clean(panel.Tip.text); } catch { }
                    if (!told && (tip.Length > 0 || now - shownAt > 1f))
                    {
                        told = true;
                        Speech.Queue(tip.Length > 0 ? "Loading. Tip: " + tip : "Loading.");
                    }
                }
                else if (shownAt > 0f && !World.Loading)
                {
                    // In a port or a story the screen that opens speaks for itself.
                    if (World.Flying && !ScreenManager.Navigating && now - shownAt > 2f) Speech.Queue("Loaded. Ready to fly.");
                    Log.Info("loading screen up for " + (now - shownAt).ToString("0") + " s");
                    shownAt = 0f;
                    panel = null;
                }
            }
            if (!World.Loading || ScreenManager.Navigating || now - saidAt < 1.5f) return;
            foreach (var k in FlightKeys)
                if (Keys.Pressed(k, Mod.Any)) { saidAt = now; Speech.Say("Still loading."); return; }
        }

        private static readonly KeyCode[] FlightKeys =
        {
            KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D, KeyCode.R, KeyCode.K, KeyCode.N, KeyCode.I, KeyCode.T, KeyCode.Home, KeyCode.End,
            KeyCode.PageUp, KeyCode.PageDown, KeyCode.Return, KeyCode.KeypadEnter, KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.Tab, KeyCode.Space,
        };
    }
}
