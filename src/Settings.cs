using BepInEx.Configuration;

namespace AccessibleOperatorII
{
    /// <summary>Player options, saved in BepInEx\config\com.tbgstudios.accessibleoperatorii.cfg.</summary>
    internal static class Settings
    {
        public static ConfigEntry<bool> RadioMessages;
        public static ConfigEntry<bool> SceneEvents;
        public static ConfigEntry<bool> ReadVoicedLines;

        public static void Init(ConfigFile cfg)
        {
            ReadVoicedLines = cfg.Bind("Calls", "ReadVoicedLines", false,
                "Also read caller lines that the game plays as recorded voice. Lines without a recording are always read.");
            RadioMessages = cfg.Bind("Duty", "RadioMessages", true,
                "Announce what units report over the radio.");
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
