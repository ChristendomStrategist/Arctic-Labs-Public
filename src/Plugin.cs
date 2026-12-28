using System;
using System.IO;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace AccessibleOperator
{
    [BepInPlugin("com.tbgstudios.accessibleoperator", "Accessible Operator", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Version = "0.3.0";
        internal static string Dir;

        // BepInEx starts plugins while Unity is still loading the game's
        // assemblies. Touching a game type here loads Assembly-CSharp and
        // UnityEngine.UI early, and Unity then fails to bind the game's own
        // scripts ("referenced script is missing", dead UI). So Awake only
        // sets up logging, speech and the driver; everything that names a
        // game type waits for the first frame (Boot.Run).
        private void Awake()
        {
            Log.Init();
            Log.Info("Accessible Operator " + Version + " starting; Unity " + Application.unityVersion);
            Dir = Path.GetDirectoryName(Info.Location);
            Speech.Init(Dir);
            Settings.Init(Config);
            var go = new GameObject("AccessibleOperator");
            go.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(go);
            go.AddComponent<Driver>();
            Log.Info("driver created");
        }
    }

    /// <summary>First-frame setup: by now Unity has loaded every game assembly.</summary>
    internal static class Boot
    {
        public static void Run()
        {
            DevChannel.Init();
            try
            {
                var h = new Harmony("com.tbgstudios.accessibleoperator");
                Patches.Apply(h);
            }
            catch (Exception e) { Log.Error("harmony", e); }
            Screens.RegisterAll();
        }
    }

    /// <summary>Per-frame entry point, on its own persistent object.</summary>
    internal class Driver : MonoBehaviour
    {
        private bool ticked;

        private void Update()
        {
            if (!ticked)
            {
                ticked = true;
                Log.Info("first tick");
                try { Boot.Run(); } catch (Exception e) { Log.Error("boot", e); }
                Speech.Say("Accessible Operator loaded. F1 for help.");
            }
            try
            {
                Keys.Poll();
                DevChannel.Tick();
                Later.Tick();
                Game.Tick();
                ScreenManager.Tick();
            }
            catch (Exception e) { Log.Error("tick", e); }
        }
    }
}
