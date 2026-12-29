using System;
using System.IO;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

namespace TypeToContinueAccess
{
    /// <summary>
    /// BepInEx 6 (IL2CPP, x86) entry point. Load() brings up the log and speech first, so a
    /// failure further on is spoken rather than silent, then attaches the per-frame driver.
    /// </summary>
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BasePlugin
    {
        public const string Guid = "com.tbgstudios.typetocontinueaccess";
        public const string Name = "Type To Continue Access";
        public const string Version = "0.1.2";

        internal static Plugin Instance;

        public override void Load()
        {
            Instance = this;
            string dir = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
            TypeToContinueAccess.Log.Init();
            TypeToContinueAccess.Log.Info(Name + " " + Version + " starting; Unity " + Application.unityVersion);
            Speech.Init(dir);
            Settings.Init(Config);
            try
            {
                AddComponent<Driver>();
                TypeToContinueAccess.Log.Info("driver attached");
            }
            catch (Exception e)
            {
                TypeToContinueAccess.Log.Error("could not attach the driver", e);
                Speech.Say(Name + " could not start. Nothing will be read out. Please send the file TypeToContinueAccess.log from the game folder.");
            }
        }
    }

    public class Driver : MonoBehaviour
    {
        public Driver(IntPtr ptr) : base(ptr) { }

        private static bool booted;

        private void Update()
        {
            try
            {
                if (!booted)
                {
                    booted = true;
                    Log.Info("first tick");
                    if (DevChannel.DevMode) Application.runInBackground = true;
                    DevChannel.Init();
                    try { Patches.Apply(new Harmony(Plugin.Guid)); } catch (Exception e) { Log.Error("harmony", e); }
                    DevChannel.Tick();   // a waiting "mute" applies before the first word
                }
                Keys.Poll();
                DevChannel.Tick();
                Later.Tick();
                Corridor.Tick();
            }
            catch (Exception e) { Log.Error("tick", e); }
        }
    }
}
