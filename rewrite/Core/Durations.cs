using System;

namespace HearthstoneAccess.Core
{
    // A time in words, as exact as the game's own timers ("8d 5h", "3h 20m"): its two biggest units
    public static class Durations
    {
        public static string Say(TimeSpan time)
        {
            if (time.Days > 0)
            {
                return With(Days(time.Days), time.Hours, Hours);
            }
            if (time.Hours > 0)
            {
                return With(Hours(time.Hours), time.Minutes, Minutes);
            }
            return time.Minutes > 0 ? Minutes(time.Minutes) : Text.Get("ACCESSIBILITY_REWRITE_TIME_UNDER_A_MINUTE", "less than a minute");
        }

        private static string With(string first, int count, Func<int, string> unit) => count == 0 ? first
            : Text.Get("ACCESSIBILITY_REWRITE_TIME_BOTH", "{0} and {1}", first, unit(count));

        private static string Days(int count) => Text.Get("ACCESSIBILITY_REWRITE_TIME_DAYS", "{0} |4(day,days)", count);

        private static string Hours(int count) => Text.Get("ACCESSIBILITY_REWRITE_TIME_HOURS", "{0} |4(hour,hours)", count);

        private static string Minutes(int count) => Text.Get("ACCESSIBILITY_REWRITE_TIME_MINUTES", "{0} |4(minute,minutes)", count);

        // "8 days and 5 hours left", or null when it's over or has no end the player will see
        public static string Left(TimeSpan time) => time <= TimeSpan.Zero || time.TotalDays > 3650 ? null
            : Text.Get("ACCESSIBILITY_REWRITE_TIME_LEFT", "{0} left", Say(time));
    }
}
