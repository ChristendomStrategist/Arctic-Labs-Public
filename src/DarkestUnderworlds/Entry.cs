using System;
using System.IO;
using Godot;

namespace DarkestUnderworlds
{
    /// <summary>
    /// Called once by the loader the installer adds to HellHeist.dll (from UI._Ready, while the
    /// game's autoloads are starting). Sets up the log and speech and adds the mod's node.
    /// </summary>
    public static class Entry
    {
        public const string Version = "0.3.0";

        private static bool _started;

        public static string ModDir { get; private set; }

        public static void Start(Node uiNode)
        {
            if (_started) return;
            _started = true;
            ModDir = Path.GetDirectoryName(typeof(Entry).Assembly.Location);
            Log.Init(ModDir);
            try
            {
                string godot = Engine.GetVersionInfo()["string"].AsString();
                Log.Info($"Darkest Underworlds {Version} starting (Godot {godot}, mod folder {ModDir})");
                Settings.Load();
                // 2 = Godot's own screen reader bridge off (the installer's override.cfg).
                Log.Info("accessibility_support = " + ProjectSettings.GetSetting("accessibility/general/accessibility_support", -1));
                Log.Info("user data " + OS.GetUserDataDir());
                Speech.Init(ModDir);
                var node = new AccessNode { Name = "DarkestUnderworlds", ProcessMode = Node.ProcessModeEnum.Always };
                uiNode.GetTree().Root.CallDeferred(Node.MethodName.AddChild, node);
                Speech.Say("Darkest Underworlds loaded");
            }
            catch (Exception ex)
            {
                Log.Exception("Entry.Start", ex);
            }
        }
    }
}
