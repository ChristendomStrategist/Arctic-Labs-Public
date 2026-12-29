using BepInEx.Configuration;

namespace TypeToContinueAccess
{
    internal enum Guide { Letters, Words, Mistakes }

    /// <summary>Player settings in BepInEx\config\com.tbgstudios.typetocontinueaccess.cfg.</summary>
    internal static class Settings
    {
        public static ConfigEntry<Guide> TypingGuide;
        public static ConfigEntry<int> BlockCallouts;

        public static void Init(ConfigFile cfg)
        {
            TypingGuide = cfg.Bind("Typing", "Guide", Guide.Letters, "What is said while you type (F4 in the game). Letters: the next character after each right key. Words: the next word as you reach it. Mistakes: only the character you need after a wrong key.");
            BlockCallouts = cfg.Bind("Walking", "BlockCallouts", 5, "Say the block number every so many blocks: 1, 5, or 0 for never (F5 in the game).");
        }
    }
}
