using System;
using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess.Tests
{
    // The voices to choose from in the mod options, and the sums behind their settings (Core/VoiceList)
    internal static class VoiceTests
    {
        private static void Eq<T>(T expected, T actual, string what = "")
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new Exception($"{what} expected <{expected}> got <{actual}>");
            }
        }

        internal static void Names()
        {
            Eq("Eddy", VoiceList.ShortName("Eddy (English (UK))"));
            Eq("Flo", VoiceList.ShortName("Flo (Chinese (China mainland))"));
            Eq("Samantha (Enhanced)", VoiceList.ShortName("Samantha (Enhanced)"), "what kind it is stays");
            Eq("Alex (Lion) \u2014 port", VoiceList.ShortName("Alex (Lion) \u2014 port"));
            Eq("David Desktop", VoiceList.ShortName("Microsoft David Desktop - English (United States)"));
            Eq("Ava Online (Natural)", VoiceList.ShortName("Microsoft Ava Online (Natural) - English (United States)"));
            Eq("Zira", VoiceList.ShortName("Microsoft Zira"));
            Eq("IVONA 2 Brian - British English male voice [22kHz]", VoiceList.ShortName("IVONA 2 Brian - British English male voice [22kHz]"));
            Eq("Microsoft", VoiceList.ShortName(" Microsoft "));
            Eq("", VoiceList.ShortName(null));

            Eq("en-US", VoiceList.LocaleOf("en_US"));
            Eq("en-US", VoiceList.LocaleOf("enUS"), "the game's");
            Eq("ar-001", VoiceList.LocaleOf("ar_001"));
            Eq("en", VoiceList.LocaleOf("en"));
            Eq("", VoiceList.LocaleOf(null));
            Eq("en-US", VoiceList.LocaleOfWindows("409"));
            Eq("en-GB", VoiceList.LocaleOfWindows("809;9"));
            Eq("es-ES", VoiceList.LocaleOfWindows("C0A"));
            foreach (var nothing in new[] { null, "", ";", "xyz", "0", "FFFFF", "-1" })
            {
                Eq("", VoiceList.LocaleOfWindows(nothing), nothing);
            }

            Eq("English", VoiceList.LanguageName("en"));
            Eq("Spanish", VoiceList.LanguageName("es"));
            Eq("Australia", VoiceList.CountryName("en-AU"));
            Eq(null, VoiceList.CountryName("en"));
            Eq(null, VoiceList.CountryName(""));
            Eq(null, VoiceList.CountryName("not a locale"));
        }

        internal static void Groups()
        {
            var voices = new[]
            {
                new Voice("1", "Samantha", "en-US"), new Voice("2", "Thomas", "fr-FR"), new Voice("3", "Daniel", "en-GB"),
                new Voice("4", "Amelie", "fr-CA"), new Voice("5", "alex", "en-US"), new Voice("6", "Anna", "de-DE"),
                new Voice("7", "Mystery", null), new Voice("8", "Samantha", "en-US"),
            };
            var groups = VoiceList.ByLanguage(voices, "en-US");
            Eq("English,French,German", string.Join(",", groups.Select(g => g.Name)));
            Eq("5,3,7,1,8", string.Join(",", groups[0].Voices.Select(v => v.Id)), "by name; those that don't say their language are with the player's own; the same name stays in order");
            Eq("alex,Daniel (United Kingdom),Mystery,Samantha,Samantha", string.Join(",", groups[0].Voices.Select(v => groups[0].NameOf(v, "en-US"))), "the country of a voice from elsewhere");
            Eq("Amelie (Canada),Thomas (France)", string.Join(",", groups[1].Voices.Select(v => groups[1].NameOf(v, "en-US"))), "every country in another language");
            Eq("Anna", groups[2].NameOf(groups[2].Voices[0], "en-US"), "no country when they're all from one");
            Eq(0, VoiceList.ByLanguage(new Voice[0], "en-US").Count);
        }

        internal static void Settings()
        {
            Eq(60, VoiceList.Step(50, 1, 10, 0, 100));
            Eq(40, VoiceList.Step(50, -1, 10, 0, 100));
            Eq(60, VoiceList.Step(55, 1, 10, 0, 100), "from a number of someone's own to the next step");
            Eq(50, VoiceList.Step(55, -1, 10, 0, 100));
            Eq(100, VoiceList.Step(100, 1, 10, 10, 100));
            Eq(10, VoiceList.Step(10, -1, 10, 10, 100), "never silent");
            Eq(0, VoiceList.Step(5, -1, 5, 0, 100));
            Eq(80, VoiceList.Step(55, 3, 10, 0, 100), "more than one");
            Eq(30, VoiceList.Step(55, -3, 10, 0, 100));
            Eq(100, VoiceList.Step(55, UiMenu.AllTheWay, 10, 0, 100));
            Eq(10, VoiceList.Step(55, -UiMenu.AllTheWay, 10, 10, 100));

            var rates = new[] { 100, 125, 150, 200 };
            foreach (var (from, steps, to) in new[]
            {
                (100, 1, 125), (125, -1, 100), (130, 1, 150), (130, -1, 125), (200, 1, 200), (100, -1, 100), (90, 1, 100), (90, -1, 100),
                (250, 1, 200), (250, -1, 200), (100, 2, 150), (200, -2, 125), (125, UiMenu.AllTheWay, 200), (150, -UiMenu.AllTheWay, 100),
            })
            {
                Eq(to, VoiceList.Step(rates, from, steps), $"{steps} from {from}:");
            }
            Eq(-50, VoiceList.Step(new[] { int.MinValue, -50, 0, 10 }, int.MinValue, 1), "from off");
            Eq(int.MinValue, VoiceList.Step(new[] { int.MinValue, -50, 0, 10 }, -50, -1), "to off");

            Eq(0.0, VoiceList.MacPitch(50));
            Eq(-4.0, VoiceList.MacPitch(0));
            Eq(15.0, VoiceList.MacPitch(100));
            Eq(0, VoiceList.WindowsStep(50));
            Eq(-10, VoiceList.WindowsStep(0));
            Eq(10, VoiceList.WindowsStep(100));
            Eq(1, VoiceList.WindowsStep(55));
            Eq("<pitch absmiddle=\"4\">Rock &amp; Roll &lt;b&gt;</pitch>", VoiceList.WithWindowsPitch("Rock & Roll <b>", 70));
            Eq("<pitch absmiddle=\"-10\">a b\U0001F600 c</pitch>", VoiceList.WithWindowsPitch("a\u0001b\U0001F600\uD83Dc", 0));
        }
    }
}
