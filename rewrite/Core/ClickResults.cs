using System.Collections.Generic;
using System.Linq;

namespace HearthstoneAccess.Core
{
    // What a click on a thing of the game board did to it, for the few times that's worth a word: a door that opens, a
    // window that breaks. The game shows it with an animation, and the animation's name says it ("STW_InnDoorOpen").
    public enum ClickResult
    {
        None, Opens, Closes, Breaks, Falls, TurnsOn, TurnsOff, Launches, Bursts, Shakes, Glows
    }

    public static class ClickResults
    {
        private static readonly Dictionary<string, ClickResult> s_words = new Dictionary<string, ClickResult>
        {
            { "open", ClickResult.Opens }, { "opens", ClickResult.Opens }, { "opening", ClickResult.Opens }, { "reopen", ClickResult.Opens }, { "raise", ClickResult.Opens },
            { "close", ClickResult.Closes }, { "closes", ClickResult.Closes }, { "closing", ClickResult.Closes }, { "shut", ClickResult.Closes },
            { "break", ClickResult.Breaks }, { "breaks", ClickResult.Breaks }, { "shatter", ClickResult.Breaks }, { "destroy", ClickResult.Breaks }, { "destroyed", ClickResult.Breaks },
            { "fall", ClickResult.Falls }, { "falls", ClickResult.Falls }, { "falling", ClickResult.Falls }, { "drop", ClickResult.Falls },
            { "on", ClickResult.TurnsOn }, { "off", ClickResult.TurnsOff },
            { "launch", ClickResult.Launches }, { "burst", ClickResult.Bursts }, { "pop", ClickResult.Bursts },
        };

        // Only said when the game makes no sound at all
        private static readonly Dictionary<string, ClickResult> s_quiet = new Dictionary<string, ClickResult>
        {
            { "wiggle", ClickResult.Shakes }, { "shake", ClickResult.Shakes }, { "swing", ClickResult.Shakes }, { "wobble", ClickResult.Shakes }, { "jiggle", ClickResult.Shakes }, { "rustle", ClickResult.Shakes },
            { "glow", ClickResult.Glows }, { "flicker", ClickResult.Glows }, { "shine", ClickResult.Glows },
        };

        // Names of these say how a thing is while something else happens to it: "Door_Closed", "Machine_Off_Poke"
        private static readonly HashSet<string> s_standing = new HashSet<string> { "click", "clicked", "poke", "poked", "idle", "hit", "loop" };

        // "ScrewShootOff" and "BroomTakeOff" turn nothing off
        private static readonly HashSet<string> s_goingOff = new HashSet<string> { "shoot", "take", "fly", "pop", "blow", "knock", "lift" };

        // From the names of the animations a click started, in their order; thing is all that's known of what was clicked
        // (its name, its objects'), so that what happens to something else isn't taken for its own
        public static ClickResult Of(IEnumerable<string> clips, string thing, bool silent)
        {
            var own = new HashSet<string>(ObjectNames.PlainWords(thing));
            var quiet = ClickResult.None;
            foreach (string clip in clips)
            {
                var words = ObjectNames.PlainWords(clip);
                if (quiet == ClickResult.None)
                {
                    quiet = Find(words, s_quiet, out _);
                }
                if (words.Any(s_standing.Contains))
                {
                    continue;
                }
                var result = Find(words, s_words, out int at);
                if (result != ClickResult.None && IsAbout(result, words, at, own))
                {
                    return result;
                }
            }
            return silent ? quiet : ClickResult.None;
        }

        private static ClickResult Find(List<string> words, Dictionary<string, ClickResult> table, out int at)
        {
            for (at = 0; at < words.Count; at++)
            {
                if (table.TryGetValue(words[at], out var result) && !(result == ClickResult.TurnsOff && at > 0 && s_goingOff.Contains(words[at - 1])))
                {
                    return result;
                }
            }
            return ClickResult.None;
        }

        // Whether the animation is of the thing: it names it, or names nothing ("Break1"). A lever turns something else
        // on, so that's always its own; and what falls is what's named last ("WellStoneFall" isn't the well falling).
        private static bool IsAbout(ClickResult result, List<string> words, int at, HashSet<string> own)
        {
            if (result == ClickResult.TurnsOn || result == ClickResult.TurnsOff)
            {
                return true;
            }
            var others = words.Take(at).Where(word => !s_words.ContainsKey(word) && !ObjectNames.IsForMakers(word)).ToList();
            return others.Count == 0 || (result == ClickResult.Falls ? own.Contains(others[others.Count - 1]) : others.Any(own.Contains));
        }
    }
}
