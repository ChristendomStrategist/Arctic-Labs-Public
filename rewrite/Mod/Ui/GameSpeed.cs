using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // How long the game waits for match narration (F11 slower, F12 faster; on a Mac Option+F11 and Option+F12 too): ten
    // speeds in words a minute, the last one full speed, where the game never waits. Against people and in Battlegrounds
    // it's always full speed, as the turn timer runs there.
    internal static class GameSpeed
    {
        private const int FullSpeedWpm = 10000;
        private static readonly int[] s_wpm = { 100, 125, 150, 175, 200, 225, 250, 275, 300, FullSpeedWpm };

        // New players start at full speed (10: the game never waits for speech): at 3 (150 words a minute) there are
        // about 4 seconds of waiting after each line while the computer plays. A speed already chosen with F11 and F12
        // (or carried over from the official mod's options) is kept.
        private static int s_speed = s_wpm.Length; // 1 to 10
        private static bool s_loaded;

        private static int CharsPerSecondAt(int wpm) => wpm * 6 / 60;

        internal static int CharsPerSecond()
        {
            if (!CanChange())
            {
                return CharsPerSecondAt(FullSpeedWpm);
            }
            Load();
            return CharsPerSecondAt(s_wpm[s_speed - 1]);
        }

        internal static void Change(int step)
        {
            if (!CanChange())
            {
                Ui.OutputNotification(Words.Get(WordKey.GLOBAL_GAME_SPEED_CANNOT_ADJUST_VS_PLAYERS));
                return;
            }
            Load();
            int target = s_speed + step;
            if (target < 1 || target > s_wpm.Length)
            {
                // Without a word, it would sound like a key that doesn't work
                Say(step > 0
                    ? Text.Get("ACCESSIBILITY_REWRITE_GAME_SPEED_FASTEST", "Game speed {0}, the fastest", s_speed)
                    : Text.Get("ACCESSIBILITY_REWRITE_GAME_SPEED_SLOWEST", "Game speed {0}, the slowest", s_speed));
                return;
            }
            s_speed = target;
            Save();
            Say(Words.Format(WordKey.GLOBAL_GAME_SPEED, s_speed));
            Ui.Speech.UpdateSpeed();
        }

        // Straight to the voice: the game doesn't wait for this, whatever the speed
        private static void Say(string text)
        {
            ModLog.Info($"game speed {s_speed} of {s_wpm.Length}");
            Platform.Speech.Instance.Output(Ui.Curate(text), false);
        }

        private static bool CanChange()
        {
            return !GameUi.IsInPvPGame() && !MatchGame.IsPlayingBattlegrounds() && !GameUi.IsMercenariesVsPlayer();
        }

        private static void Save()
        {
            StoredOptions.Set("ACCESSIBILITY_GAME_SPEED", s_speed);
        }

        private static void Load()
        {
            if (s_loaded)
            {
                return;
            }
            s_loaded = true;
            int stored = StoredOptions.GetInt("ACCESSIBILITY_GAME_SPEED", s_speed);
            if (stored < 1 || stored > s_wpm.Length)
            {
                Save();
                return;
            }
            s_speed = stored;
        }
    }
}
