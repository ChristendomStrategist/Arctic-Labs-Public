using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace AccessibleOperatorII
{
    [BepInPlugin("com.tbgstudios.accessibleoperatorii", "Accessible Operator II", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Version = "0.2.0";
        public const string HarmonyId = "com.tbgstudios.accessibleoperatorii";
        internal static string Dir;

        // Awake only sets up logging, speech and the driver; everything that
        // names a game type waits for the first frame (Boot.Run), when Unity
        // has loaded and bound every game assembly.
        private void Awake()
        {
            Log.Init();
            Log.Info("Accessible Operator II " + Version + " starting; Unity " + Application.unityVersion);
            KeepOldSettings();
            Boot.Start(Path.GetDirectoryName(Info.Location), Config);
        }

        /// <summary>The mod was called Accessible Operator 112: carry its settings over once.</summary>
        private void KeepOldSettings()
        {
            try
            {
                string old = Path.Combine(Path.GetDirectoryName(Config.ConfigFilePath), "com.tbgstudios.accessibleoperator112.cfg");
                if (File.Exists(Config.ConfigFilePath) || !File.Exists(old)) return;
                File.Copy(old, Config.ConfigFilePath);
                Config.Reload();
                Log.Info("settings copied from " + old);
            }
            catch (Exception e) { Log.Error("old settings", e); }
        }

        /// <summary>A copy installed under the old name loads beside this one, and both would speak.</summary>
        internal static bool OldCopyInstalled()
        {
            try { return Directory.Exists(Path.Combine(Paths.PluginPath, "AccessibleOperator112")); }
            catch { return false; }
        }
    }

    internal static class Boot
    {
        public static void Start(string dir, ConfigFile cfg)
        {
            Plugin.Dir = dir;
            Speech.Init(dir);
            Settings.Init(cfg);
            var go = new GameObject("AccessibleOperatorII");
            go.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(go);
            Driver.Instance = go.AddComponent<Driver>();
            Log.Info("driver created");
        }

        /// <summary>First-frame setup: by now Unity has loaded every game assembly.</summary>
        public static void Run()
        {
            DevChannel.Init();
            try
            {
                var h = new Harmony(Plugin.HarmonyId);
                Patches.Apply(h);
            }
            catch (Exception e) { Log.Error("harmony", e); }
            Screens.RegisterAll();
        }

        // ---- Dev hot reload: a new build loads into the running game. ----

        /// <summary>Entry point of a hot-loaded copy (called by reflection from the old one).</summary>
        public static void HotStart(string dir, bool muted)
        {
            Log.Init(append: true);
            Log.Info("hot reload: now running " + typeof(Boot).Assembly.GetName().Name);
            Speech.Muted = muted;
            Start(dir, new ConfigFile(Path.Combine(Paths.ConfigPath, Plugin.HarmonyId + ".cfg"), true));
            Driver.Hot = true;
        }

        /// <summary>Stops this copy and starts the DLL at path in its place.</summary>
        public static void Reload(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            // Mono hands back the loaded assembly for a known name, so each copy gets its own.
            using (var input = new MemoryStream(bytes))
            using (var asmDef = Mono.Cecil.AssemblyDefinition.ReadAssembly(input))
            using (var output = new MemoryStream())
            {
                asmDef.Name.Name = "AccessibleOperatorII-" + DateTime.Now.Ticks;
                asmDef.Write(output);
                bytes = output.ToArray();
            }
            Log.Info("reloading from " + path + " (" + bytes.Length + " bytes)");
            bool muted = Speech.Muted;
            Shutdown();
            var asm = Assembly.Load(bytes);
            var boot = asm.GetType("AccessibleOperatorII.Boot");
            boot.GetMethod("HotStart", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { Plugin.Dir, muted });
        }

        public static void Shutdown()
        {
            try { new Harmony(Plugin.HarmonyId).UnpatchSelf(); } catch (Exception e) { Log.Error("unpatch", e); }
            try { ScreenManager.Shutdown(); } catch (Exception e) { Log.Error("screens shutdown", e); }
            Driver.Dead = true;
            if (Driver.Instance != null) UnityEngine.Object.Destroy(Driver.Instance.gameObject);
        }
    }

    /// <summary>
    /// Per-frame entry point. It runs once a frame, from the driver's Update or
    /// earlier: the first time the game asks InputManager about a key in a
    /// frame, the mod handles that frame's keys first, so a key the mod takes
    /// never also reaches the game.
    /// </summary>
    internal class Driver : MonoBehaviour
    {
        public static Driver Instance;
        public static bool Dead;
        public static bool Hot;
        private static bool booted;
        private static int lastFrame = -1;
        private static bool inTick;

        private void Update() { Frame(); }

        public static void Frame()
        {
            if (Dead || lastFrame == Time.frameCount || inTick) return;
            lastFrame = Time.frameCount;
            inTick = true;
            try
            {
                if (!booted)
                {
                    booted = true;
                    Log.Info("first tick");
                    try { Boot.Run(); } catch (Exception e) { Log.Error("boot", e); }
                    DevChannel.Tick();   // a waiting "mute" applies before the first word
                    if (!Hot) Speech.Say(Plugin.OldCopyInstalled()
                        ? "Accessible Operator II loaded. The old Accessible Operator 112 is still installed and will talk over it: delete the folder BepInEx, plugins, AccessibleOperator112."
                        : "Accessible Operator II loaded. F1 for help.");
                }
                Keys.Poll();
                DevChannel.Tick();
                if (Dead) return;
                Later.Tick();
                Game.Tick();
                ScreenManager.Tick();
            }
            catch (Exception e) { Log.Error("tick", e); }
            finally { inTick = false; }
        }

        public static bool Booted { get { return booted; } }
    }
}
