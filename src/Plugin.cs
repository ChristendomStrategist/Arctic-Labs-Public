using System;
using System.IO;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// BepInEx 6 (IL2CPP, x86) entry point. Load() brings up the log and speech
    /// first, so a failure further on is spoken rather than silent, then attaches
    /// the per-frame driver. Everything that names a game type waits for the
    /// first frame (Boot.Run), when the game's scene has started.
    /// </summary>
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BasePlugin
    {
        public const string Guid = "com.tbgstudios.darkestskies";
        public const string Name = "Darkest Skies";
        public const string Version = "0.2.1";

        internal static string Dir;
        internal static Plugin Instance;

        public override void Load()
        {
            Instance = this;
            Dir = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
            DarkestSkies.Log.Init();
            DarkestSkies.Log.Info(Name + " " + Version + " starting; Unity " + Application.unityVersion);
            Speech.Init(Dir);
            KeepOldSettings();
            Settings.Init(Config);
            try
            {
                AddComponent<Driver>();
                DarkestSkies.Log.Info("driver attached");
            }
            catch (Exception e)
            {
                DarkestSkies.Log.Error("could not attach the driver", e);
                Speech.Say(Name + " could not start. Nothing will be read out. Please send the file DarkestSkies.log from the game folder.");
            }
        }

        /// <summary>The mod was called Sunless Skies Access until 0.1.0: carry its settings over once.</summary>
        private void KeepOldSettings()
        {
            try
            {
                string old = Path.Combine(Path.GetDirectoryName(Config.ConfigFilePath), "com.tbgstudios.sunlessskiesaccess.cfg");
                if (File.Exists(Config.ConfigFilePath) || !File.Exists(old)) return;
                File.Copy(old, Config.ConfigFilePath);
                Config.Reload();
                DarkestSkies.Log.Info("settings copied from " + old);
            }
            catch (Exception e) { DarkestSkies.Log.Error("old settings", e); }
        }

        /// <summary>A copy installed under the old name loads beside this one, and both would speak.</summary>
        internal static bool OldCopyInstalled()
        {
            try { return Directory.Exists(Path.Combine(Paths.PluginPath, "SunlessSkiesAccess")); }
            catch { return false; }
        }
    }

    internal static class Boot
    {
        /// <summary>First-frame setup.</summary>
        public static void Run()
        {
            DevChannel.Init();
            try
            {
                var h = new Harmony(Plugin.Guid);
                Patches.Apply(h);
            }
            catch (Exception e) { Log.Error("harmony", e); }
            Screens.RegisterAll();
        }
    }

    /// <summary>
    /// Per-frame entry point. Runs once a frame from Update, or earlier when a
    /// Harmony prefix on the game's input asks first (Driver.Frame is idempotent
    /// per frame), so a key the mod takes is known before the game reads it.
    /// </summary>
    public class Driver : MonoBehaviour
    {
        public Driver(IntPtr ptr) : base(ptr) { }

        private static bool booted;
        private static int lastFrame = -1;
        private static bool inTick;

        private void Update() { Frame(); }

        public static void Frame()
        {
            if (lastFrame == Time.frameCount || inTick) return;
            lastFrame = Time.frameCount;
            inTick = true;
            try
            {
                if (!booted)
                {
                    booted = true;
                    DarkestSkies.Log.Info("first tick");
                    if (DevChannel.DevMode) Application.runInBackground = true;
                    try { Boot.Run(); } catch (Exception e) { Log.Error("boot", e); }
                    DevChannel.Tick();   // a waiting "mute" applies before the first word
                    Speech.Say(Plugin.Name + " loaded.");
                    if (Plugin.OldCopyInstalled())
                        Speech.Queue("The old Sunless Skies Access is still installed, so everything will be said twice. Delete the folder SunlessSkiesAccess in BepInEx, plugins.");
                }
                Keys.Poll();
                DevChannel.Tick();
                Later.Tick();
                GameKeys.Tick();
                World.Tick();
                Loading.Tick();
                ScreenManager.Tick();
                Flight.Tick();
            }
            catch (Exception e) { Log.Error("tick", e); }
            finally { inTick = false; }
        }

        public static bool Booted { get { return booted; } }
    }
}
