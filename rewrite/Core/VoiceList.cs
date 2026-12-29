using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace HearthstoneAccess.Core
{
    // A voice this computer can speak with
    public sealed class Voice
    {
        public readonly string Id;     // the system's own name for it, which is what's saved
        public readonly string Name;   // as it's read
        public readonly string Locale; // "en-US", or "" when the system doesn't say

        public Voice(string id, string name, string locale)
        {
            Id = id;
            Name = VoiceList.ShortName(name);
            Locale = locale ?? "";
        }

        // "en" of "en-US"
        public string Language => Locale.Split('-')[0].ToLowerInvariant();
    }

    // The voices of one language, in the order of their names
    public sealed class VoiceGroup
    {
        public readonly string Language;
        public readonly List<Voice> Voices = new List<Voice>();

        public VoiceGroup(string language)
        {
            Language = language;
        }

        public string Name => VoiceList.LanguageName(Language);

        // How a voice is read among these: with its country when they come from more than one, but for the player's own
        // ("Karen (Australia)" next to "Samantha", in an American game)
        public string NameOf(Voice voice, string homeLocale)
        {
            if (string.Equals(voice.Locale, homeLocale, StringComparison.OrdinalIgnoreCase)
                || Voices.TrueForAll(other => string.Equals(other.Locale, voice.Locale, StringComparison.OrdinalIgnoreCase)))
            {
                return voice.Name;
            }
            var country = VoiceList.CountryName(voice.Locale);
            return country == null ? voice.Name : $"{voice.Name} ({country})";
        }
    }

    // The voices to choose from in the mod options, and the small sums behind their settings
    public static class VoiceList
    {
        // In groups by language, the groups in the order of the languages' names. Voices that don't say their language
        // are with the player's own, where they'll be found.
        public static List<VoiceGroup> ByLanguage(IEnumerable<Voice> voices, string homeLocale)
        {
            var home = new Voice("", "", homeLocale).Language;
            var groups = new List<VoiceGroup>();
            foreach (var voice in voices)
            {
                var language = voice.Language.Length > 0 ? voice.Language : home;
                var group = groups.Find(g => g.Language == language);
                if (group == null)
                {
                    group = new VoiceGroup(language);
                    groups.Add(group);
                }
                group.Voices.Add(voice);
            }
            foreach (var group in groups)
            {
                Sort(group.Voices, voice => voice.Name);
            }
            Sort(groups, group => group.Name);
            return groups;
        }

        // In the order of their names; two of the same name stay as the system lists them
        private static void Sort<T>(List<T> items, Func<T, string> name)
        {
            var places = new Dictionary<T, int>();
            foreach (var item in items)
            {
                places[item] = places.Count;
            }
            items.Sort((a, b) =>
            {
                int order = string.Compare(name(a), name(b), StringComparison.CurrentCultureIgnoreCase);
                return order != 0 ? order : places[a].CompareTo(places[b]);
            });
        }

        private static readonly Regex s_languageInName = new Regex(@"^(.+?) \([^()]+ \([^()]*\)\)$");
        private static readonly Regex s_languageAfterName = new Regex(@"^(.+?) - [^-]+ \([^()]*\)$");

        // Without the language, which the list is about already, and without the maker's name in front, which every
        // voice of Windows has: "Eddy (English (UK))", "Microsoft David Desktop - English (United States)"
        public static string ShortName(string name)
        {
            var text = (name ?? "").Trim();
            text = s_languageInName.Replace(text, "$1");
            text = s_languageAfterName.Replace(text, "$1");
            const string maker = "Microsoft ";
            return text.StartsWith(maker, StringComparison.Ordinal) && text.Length > maker.Length ? text.Substring(maker.Length) : text;
        }

        // The Mac's "en_US", and the game's "enUS"
        public static string LocaleOf(string name)
        {
            var text = (name ?? "").Trim().Replace('_', '-');
            return text.Length == 4 && text.IndexOf('-') < 0 ? text.Substring(0, 2) + "-" + text.Substring(2) : text;
        }

        // Windows': the language's number in hexadecimal, the main one first ("409;9")
        public static string LocaleOfWindows(string languages)
        {
            try
            {
                var first = (languages ?? "").Split(';')[0].Trim();
                return int.TryParse(first, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int number) && number > 0
                    ? CultureInfo.GetCultureInfo(number).Name : "";
            }
            catch (Exception)
            {
                return ""; // a language this Windows has no name for
            }
        }

        // "English" for "en"
        public static string LanguageName(string language)
        {
            try
            {
                var name = CultureInfo.GetCultureInfo(language).EnglishName;
                return name.Length > 0 && !name.StartsWith("Unknown", StringComparison.Ordinal) ? name : language;
            }
            catch (Exception)
            {
                return language;
            }
        }

        // "Australia" for "en-AU", or null
        public static string CountryName(string locale)
        {
            if (string.IsNullOrEmpty(locale))
            {
                return null;
            }
            try
            {
                var name = CultureInfo.GetCultureInfo(locale).EnglishName;
                int from = name.IndexOf('(');
                return from > 0 && name.EndsWith(")", StringComparison.Ordinal) ? name.Substring(from + 1, name.Length - from - 2) : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        // So many steps up or down for a setting, on the multiples of the step and never past its ends
        public static int Step(int value, int steps, int step, int least, int most)
        {
            int next = steps > 0 ? (value / step + steps) * step : ((value + step - 1) / step + steps) * step;
            return Math.Max(least, Math.Min(most, next));
        }

        // The same for one that goes through a list of values, the least first
        public static int Step(int[] values, int value, int steps)
        {
            int index = 0;
            while (index < values.Length && (steps > 0 ? values[index] <= value : values[index] < value))
            {
                index++;
            }
            // (now the first one above it when going up, else the first one that isn't below it)
            index += steps > 0 ? steps - 1 : steps;
            return values[Math.Max(0, Math.Min(values.Length - 1, index))];
        }

        // ---- What the systems take for a setting kept in percent, where 50 is the voice's own

        // The Mac: added to the voice's own pitch. Measured with voices of every kind on 23 December 2026: they stop
        // getting lower at 4 below their own and higher at 15 above it.
        public static double MacPitch(int percent) => percent < 50 ? (percent - 50) / 50.0 * 4 : (percent - 50) / 50.0 * 15;

        // Windows: speed and pitch go from -10 to 10
        public static int WindowsStep(int percent) => Math.Max(-10, Math.Min(10, (percent - 50) / 5));

        // Windows' voices take a pitch only as a tag around the text
        public static string WithWindowsPitch(string text, int percent)
        {
            var builder = new StringBuilder();
            builder.Append("<pitch absmiddle=\"").Append(WindowsStep(percent).ToString(CultureInfo.InvariantCulture)).Append("\">");
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '&')
                {
                    builder.Append("&amp;");
                }
                else if (c == '<')
                {
                    builder.Append("&lt;");
                }
                else if (c == '>')
                {
                    builder.Append("&gt;");
                }
                else if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    builder.Append(c).Append(text[++i]);
                }
                else
                {
                    // What a text in tags can't hold: control characters and halves of a pair
                    builder.Append(c < ' ' || c > '\uFFFD' || char.IsSurrogate(c) ? ' ' : c);
                }
            }
            return builder.Append("</pitch>").ToString();
        }
    }
}
