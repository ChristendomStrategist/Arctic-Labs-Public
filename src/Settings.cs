using BepInEx.Configuration;

namespace AccessibleOperator
{
    /// <summary>Player options, saved in BepInEx\config\com.tbgstudios.accessibleoperator.cfg.</summary>
    internal static class Settings
    {
        public static ConfigEntry<bool> ReadVoicedLines;
        public static ConfigEntry<bool> RadioMessages;
        public static ConfigEntry<bool> SceneEvents;

        public static void Init(ConfigFile cfg)
        {
            ReadVoicedLines = cfg.Bind("Calls", "ReadVoicedLines", false,
                "Also read caller lines that the game plays as recorded voice. Lines without a recording are always read.");
            RadioMessages = cfg.Bind("Duty", "RadioMessages", true,
                "Announce what units report over the radio (on the way, resolved, need transport...).");
            SceneEvents = cfg.Bind("Duty", "SceneEvents", true,
                "Announce new incidents, resolved and failed incidents.");
        }

        public static string Toggle(ConfigEntry<bool> e, string name)
        {
            e.Value = !e.Value;
            return name + (e.Value ? " on" : " off");
        }
    }
}
