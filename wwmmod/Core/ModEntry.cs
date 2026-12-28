using System;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using VI_Millionaire;

// The game's display name contains an en dash. MelonLoader compares this string exactly against
// Application.productName, and a build that ships a plain hyphen would be rejected as
// "Game Incompatible" with no further explanation — so both spellings are declared.
[assembly: MelonInfo(typeof(ModEntry), "VI Millionaire", "2.3.0", "Atlan")]
[assembly: MelonGame("Microids", "Who Wants to Be a Millionaire? – New Edition")]
[assembly: MelonGame("Microids", "Who Wants to Be a Millionaire? - New Edition")]

namespace VI_Millionaire
{
    /// <summary>
    /// Mod lifecycle and the per-frame pump.
    /// </summary>
    /// <remarks>
    /// The previous entry point overrode <c>OnApplicationStart</c>, which MelonLoader removed
    /// after 0.5 — against the 0.7 runtime the README asks for, that method is simply never
    /// called, so Tolk was never initialised and every announcement in the mod threw. The
    /// current names are <c>OnInitializeMelon</c> and <c>OnDeinitializeMelon</c>.
    /// </remarks>
    public class ModEntry : MelonMod
    {
        private const string HarmonyId = "com.atlan.vimillionaire";

        private HarmonyLib.Harmony harmony;

        public override void OnInitializeMelon()
        {
            Log.Info("Starting up.");

            AccessSettings.Initialize();
            ConsoleWindow.ApplyPreference();
            TolkHelper.Initialize();

            if (!TolkHelper.IsActive)
            {
                // Without a speech channel the mod has nothing to offer and every key it
                // swallowed would be a key the player lost. Stay loaded but inert.
                Log.Error("No speech output available. The mod will stay inactive so the game keeps working normally.");
                Log.Error("Check that Tolk.dll sits next to the game executable and that your screen reader is running.");
                return;
            }

            harmony = new HarmonyLib.Harmony(HarmonyId);

            try
            {
                GameHooks.InstallAll(harmony);
            }
            catch (Exception ex)
            {
                Log.Exception("ModEntry.InstallAll", ex);
            }

            AccessRouter.Enabled = true;

            Speech.Say(Loc.Get(Str.ModReady), SpeechPriority.High);

            string status = GameHooks.StatusLine();
            if (!string.IsNullOrEmpty(status)) Speech.Say(status);

            Speech.Flush();
        }

        public override void OnDeinitializeMelon()
        {
            AccessRouter.Enabled = false;

            try { ScreenStack.ResetAll(); }
            catch (Exception ex) { Log.Exception("ModEntry.ResetAll", ex); }

            try { if (harmony != null) harmony.UnpatchSelf(); }
            catch (Exception ex) { Log.Exception("ModEntry.UnpatchSelf", ex); }

            Log.FlushSuppressed();
            TolkHelper.Shutdown();
        }

        /// <summary>
        /// The mod's only input pump. Everything the player presses is resolved here, once.
        /// </summary>
        public override void OnUpdate()
        {
            AccessRouter.EnsureTick();
        }

        /// <summary>
        /// Speech goes out after the game's own scripts have run, so an announcement queued by a
        /// Harmony patch during the frame is merged with the one the router queued rather than
        /// cutting it off.
        /// </summary>
        public override void OnLateUpdate()
        {
            AccessRouter.FlushSpeech();
        }

        /// <summary>
        /// Wipes every screen's cached state.
        /// </summary>
        /// <remarks>
        /// Almost every "the mod went silent" bug in the previous version traced back to a static
        /// "last announced index" that survived a scene change: re-entering the shop at the same
        /// index it was left at announced nothing, because the mod still believed it had already
        /// read that item out. Clearing everything on a scene load removes the whole class of bug
        /// rather than each instance of it.
        /// </remarks>
        public override void OnSceneWasInitialized(int buildIndex, string sceneName)
        {
            // The mod's own share of the time since the previous scene, so "the mod slowed the
            // load down" is answerable with a number instead of a correlation.
            Log.Debug("Scene initialised: " + sceneName + " (" + buildIndex + "). " +
                      AccessRouter.ConsumeTimingReport());
            ScreenStack.ResetAll();
            GameState.Reset();
            GameplayWatcher.Reset();
            AccessRouter.ResetRepeat();
            MenuFlow.Reset();

            // After the wipe, not before. The loading screen is the one screen that outlives a
            // scene load, so it is the one screen the wipe must not take with it.
            try { LoadScreenReader.Instance.ReopenIfShowing(); }
            catch (Exception ex) { Log.Exception("ModEntry.ReopenLoadScreen", ex); }
            Gameplay.Reset();
        }

        public override void OnPreferencesSaved()
        {
            AccessSettings.Reload();
        }

        public override void OnGUI()
        {
            if (!AccessSettings.ShowOverlay) return;
            if (!AccessRouter.Enabled) return;

            AccessScreen top = ScreenStack.Top;
            if (top == null) return;

            // A small banner so anyone watching the screen can tell the mod is driving the menu
            // rather than the game. Purely for sighted company; it carries no information the
            // player needs.
            try
            {
                Color previous = GUI.color;
                Rect box = new Rect(10f, 10f, 360f, 24f);
                GUI.color = new Color(0f, 0f, 0f, 0.75f);
                GUI.Box(box, "");
                GUI.color = Color.white;
                GUI.Label(new Rect(box.x + 6f, box.y + 4f, box.width - 12f, box.height), "Access: " + top.Name);
                GUI.color = previous;
            }
            catch
            {
                // A failed overlay must never take the frame down with it.
            }
        }
    }
}
