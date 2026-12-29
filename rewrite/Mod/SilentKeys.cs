using System;
using HearthstoneAccess.Core;
using HearthstoneAccess.Platform;

namespace HearthstoneAccess
{
    // Keys that get no answer: when Up, Down, Tab or Enter are pressed three times in a row outside a match and the mod
    // says nothing at all, nothing is reading the screen (a screen or popup without a reader, or a reader that
    // stopped). Warn once and record the active reader for a bug report.
    internal static class SilentKeys
    {
        private const int Presses = 3;
        private static readonly long s_wait = TimeSpan.FromSeconds(1.5).Ticks;
        // The screens answer keys inside the game's own input update, which can run before AccessBehaviour's in the
        // same frame: what was said just before the key was seen counts as its answer
        private static readonly long s_sameFrame = TimeSpan.FromSeconds(0.25).Ticks;
        private static int s_count;      // watched keys since the mod last said something
        private static long s_lastPress; // DateTime ticks
        private static bool s_warned;
        // A key that reached the end of a list or menu is answered as well, though nothing is said there: pressing on
        // at the bottom of a menu doesn't mean that nothing reads the screen
        private static long s_lastEdge;

        internal static void AtEdge()
        {
            System.Threading.Interlocked.Exchange(ref s_lastEdge, DateTime.UtcNow.Ticks);
        }

        private static long LastAnswer => Math.Max(MacSpeech.LastOutputTicks, System.Threading.Interlocked.Read(ref s_lastEdge));

        private static bool Watched(KeyPress key) => key.NoModifiers && (key.Code == "Up" || key.Code == "Down" || key.Code == "Tab" || key.Code == "Enter");

        internal static void Pressed(KeyPress key)
        {
            if (!Watched(key))
            {
                return;
            }
            if (s_count > 0 && LastAnswer > s_lastPress)
            {
                s_count = 0; // the ones before were answered
                s_warned = false;
            }
            s_count++;
            s_lastPress = DateTime.UtcNow.Ticks - s_sameFrame;
        }

        // Every frame. eligible: outside a match, not loading or typing, the mod switched on.
        // Gives the warning to say, once.
        internal static string Frame(Func<bool> eligible)
        {
            if (s_count == 0)
            {
                return null;
            }
            if (LastAnswer > s_lastPress)
            {
                s_count = 0; // answered
                s_warned = false;
                return null;
            }
            if (!eligible())
            {
                s_count = 0;
                return null;
            }
            if (s_count < Presses || DateTime.UtcNow.Ticks - s_lastPress < s_wait || s_warned)
            {
                return null;
            }
            s_warned = true;
            s_count = 0;
            ModLog.Info("silent keys: " + Presses + " keys in a row with no answer");
            return Text.Get("ACCESSIBILITY_REWRITE_SILENT_SCREEN", "Hearthstone Maccess isn't reading this screen.");
        }
    }
}
