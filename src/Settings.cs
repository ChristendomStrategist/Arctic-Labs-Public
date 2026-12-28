using BepInEx.Configuration;

namespace DarkestSkies
{
    /// <summary>Player settings in BepInEx\config\com.tbgstudios.darkestskies.cfg.</summary>
    internal static class Settings
    {
        public static ConfigEntry<bool> ReadTooltips;
        public static ConfigEntry<bool> FlightAlerts;
        public static ConfigEntry<float> SightRange;
        public static ConfigEntry<float> ReadRange;
        public static ConfigEntry<bool> SteeringTone;
        public static ConfigEntry<bool> SteeringSpeech;
        public static ConfigEntry<bool> RockWarnings;
        public static ConfigEntry<float> ToneVolume;
        public static ConfigEntry<bool> SpeechWhileHolding;

        public static void Init(ConfigFile cfg)
        {
            ReadTooltips = cfg.Bind("Speech", "ReadTooltips", true, "Read a control's tooltip text after its label.");
            FlightAlerts = cfg.Bind("Flight", "Alerts", true, "Announce hull, fuel, supplies and terror thresholds while flying.");
            SightRange = cfg.Bind("Flight", "SightRange", 1500f, "How far away (world units) places, discoveries and ships are listed by the scanner. Ports are always listed.");
            ReadRange = cfg.Bind("Flight", "ReadRange", 700f, "How close the locomotive must pass a sign or message written in the sky before it is read.");
            SteeringTone = cfg.Bind("Steering", "Tone", true, "While you fly by hand, play a tone on the side the selected target lies (B in flight).");
            SteeringSpeech = cfg.Bind("Steering", "Speech", true, "While you fly by hand, say how far to turn as the heading changes (Shift+B in flight).");
            RockWarnings = cfg.Bind("Steering", "RockWarnings", true, "While you fly by hand, warn of rock in the way and say which side is clear.");
            ToneVolume = cfg.Bind("Steering", "ToneVolume", 0.5f, "How loud the steering and rock tones are, 0.1 to 1 (Minus and Equals in flight).");
            SpeechWhileHolding = cfg.Bind("Steering", "SpeechWhileHolding", true, "While flying, keep the repeats of a held key from the screen reader. NVDA stops talking at every one, so holding W, A or D would silence everything.");
        }

        public static string Toggle(ConfigEntry<bool> e, string name)
        {
            e.Value = !e.Value;
            return name + (e.Value ? " on." : " off.");
        }
    }
}
