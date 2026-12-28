using System.Collections.Generic;

namespace VI_Millionaire
{
    /// <summary>
    /// The in-game key list.
    /// </summary>
    /// <remarks>
    /// The old mod documented its hotkeys only in a README next to the DLL. A blind player who
    /// installs a mod and starts the game has no way to reach that file mid-session, and no way
    /// to discover that R repeats the question — so most of the mod's features were, in practice,
    /// invisible. F6 reads this out loud, and the section for the screen you are on comes first
    /// so the most relevant keys arrive before the player's patience runs out.
    /// </remarks>
    public static class HelpText
    {
        public static void Speak()
        {
            Speech.Say(Loc.Get(Str.HelpTitle), SpeechPriority.High);

            AccessScreen top = ScreenStack.Top;
            if (top != null)
            {
                Speech.Say(top.Name);
                foreach (string line in top.ExtraKeyHelp)
                {
                    if (!string.IsNullOrEmpty(line)) Speech.Say(line);
                }
            }

            Speech.Say(Loc.Get(Str.HelpNavigation));
            Speech.Say(Loc.Get(Str.HelpGlobal));
            Speech.Say(Loc.Get(Str.HelpGameplay));
            Speech.Say(Loc.Get(Str.HelpOnline));
            Speech.Say(Loc.Get(Str.HelpEnd));
        }

        /// <summary>The same list as text, for the diagnostic dump.</summary>
        public static IEnumerable<string> Lines()
        {
            yield return Loc.Get(Str.HelpTitle);
            yield return Loc.Get(Str.HelpNavigation);
            yield return Loc.Get(Str.HelpGlobal);
            yield return Loc.Get(Str.HelpGameplay);
            yield return Loc.Get(Str.HelpOnline);
        }
    }
}
