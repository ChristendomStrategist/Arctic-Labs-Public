using System.Collections.Generic;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace AccessibleOperatorII
{
    /// <summary>Screen reader output through Tolk (NVDA, JAWS, others, SAPI fallback).</summary>
    internal static class Speech
    {
        // Unity 5.4's Mono does not find a DllImport'd library in the plugin
        // folder (DllNotFoundException), so Tolk is loaded by path and its
        // functions bound through GetProcAddress.
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetDllDirectory(string path);

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string path);

        [DllImport("kernel32", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr module, string name);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void VoidFn();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void BoolArgFn([MarshalAs(UnmanagedType.I1)] bool value);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.I1)]
        private delegate bool OutputFn([MarshalAs(UnmanagedType.LPWStr)] string text, [MarshalAs(UnmanagedType.I1)] bool interrupt);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        private delegate bool BoolFn();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr PtrFn();

        private static VoidFn Tolk_Load;
        private static BoolArgFn Tolk_TrySAPI;
        private static OutputFn Tolk_Output;
        private static BoolFn Tolk_Silence;
        private static PtrFn Tolk_DetectScreenReader;

        private static T Bind<T>(IntPtr module, string name) where T : class
        {
            IntPtr p = GetProcAddress(module, name);
            if (p == IntPtr.Zero) throw new EntryPointNotFoundException(name);
            return Marshal.GetDelegateForFunctionPointer(p, typeof(T)) as T;
        }

        private static bool loaded;
        public static string Last = "";
        /// <summary>Set by the dev channel to keep test runs from talking over the user.</summary>
        public static bool Muted;

        private static readonly Regex Tags = new Regex("<[^>]+>", RegexOptions.Compiled);
        private static readonly Regex Spaces = new Regex("\\s+", RegexOptions.Compiled);
        private static readonly Regex LineEnd = new Regex(@"(?<=[\p{L}\p{N}\)])([ \t]*(\r?\n\s*)+|[ \t]{3,})(?=\S)", RegexOptions.Compiled);

        public static void Init(string pluginDir)
        {
            try
            {
                SetDllDirectory(pluginDir);
                string path = Path.Combine(pluginDir, "Tolk.dll");
                IntPtr h = LoadLibrary(path);
                if (h == IntPtr.Zero)
                {
                    Log.Error("LoadLibrary " + path + " failed, error " + Marshal.GetLastWin32Error());
                    return;
                }
                Tolk_Load = Bind<VoidFn>(h, "Tolk_Load");
                Tolk_TrySAPI = Bind<BoolArgFn>(h, "Tolk_TrySAPI");
                Tolk_Output = Bind<OutputFn>(h, "Tolk_Output");
                Tolk_Silence = Bind<BoolFn>(h, "Tolk_Silence");
                Tolk_DetectScreenReader = Bind<PtrFn>(h, "Tolk_DetectScreenReader");
                Tolk_TrySAPI(true);
                Tolk_Load();
                loaded = true;
                IntPtr sr = Tolk_DetectScreenReader();
                string name = sr == IntPtr.Zero ? "none (SAPI)" : Marshal.PtrToStringUni(sr);
                Log.Info("Tolk loaded; screen reader: " + name);
            }
            catch (Exception e)
            {
                Log.Error("Tolk load failed", e);
            }
        }

        // Pauses written as ". . . ." or "......" read as a string of dots.
        private static readonly Regex DotRun = new Regex(@"(\s*\.){3,}", RegexOptions.Compiled);
        // Lines that start with a ">" or a bullet, which screen readers read as "greater" or "bullet".
        private static readonly Regex Bullet = new Regex(@"(?m)^[ \t]*[>\u2022][ \t]*", RegexOptions.Compiled);

        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = Tags.Replace(text, "");
            text = Bullet.Replace(text, "");
            // A line break (or a wide gap) after a word ends a phrase ("City: Albuquerque", "Duties: 0" on two lines).
            text = LineEnd.Replace(text.Trim(), ", ");
            text = Spaces.Replace(text, " ").Trim();
            text = DotRun.Replace(text, "...");
            text = Uncap(text);
            // Capitalised words inside mixed text ("Spotted LOUD PARTY", "click START DUTY").
            return CapsWord.Replace(text, m => KeepRoman(m.Value));
        }

        // A valid roman numeral ("XIII", "LXXXVI"): district names use them, and title case spoils them.
        private static readonly Regex Roman = new Regex(@"^M{0,3}(CM|CD|D?C{0,3})(XC|XL|L?X{0,3})(IX|IV|V?I{0,3})$", RegexOptions.Compiled);

        private static readonly HashSet<string> Acronyms = new HashSet<string> { "ATM", "VIP", "UFO", "GPS", "CPR", "TV", "USA", "UK", "EU", "ID", "LPG", "SUV", "DJ", "DLC" };

        /// <summary>A word that stays in capitals: a roman numeral or a known acronym.</summary>
        private static bool Keep(string word)
        {
            string w = word.Trim(',', '.', '!', '?', ':', ';', '(', ')');
            return w.Length > 1 && (Roman.IsMatch(w) || Acronyms.Contains(w));
        }

        private static string KeepRoman(string run)
        {
            var words = run.Split(' ');
            for (int i = 0; i < words.Length; i++)
                if (!Keep(words[i])) words[i] = TitleCase(words[i]);
            return string.Join(" ", words);
        }

        // A run of capitalised words ("RED LIGHT OFFENSE"), or one long one; short lone ones may be acronyms.
        private static readonly Regex CapsWord = new Regex(@"\b[A-Z]{2,}(\s+[A-Z]{2,})+\b|\b[A-Z]{4,}\b", RegexOptions.Compiled);

        /// <summary>"QUINN ADAMS" -> "Quinn Adams", for names the game writes in capitals.</summary>
        private static readonly HashSet<string> SmallWords = new HashSet<string> { "a", "an", "and", "the", "of", "in", "on", "at", "to", "for", "by", "de", "da", "do", "del", "la", "le", "van", "von" };

        public static string TitleCase(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder(text.ToLowerInvariant());
            bool start = true;
            for (int i = 0; i < sb.Length; i++)
            {
                char c = sb[i];
                if (start && char.IsLetter(c))
                {
                    // Small words stay small inside a title ("Somewhere in the North", "Rio de Janeiro").
                    int j = i;
                    while (j < sb.Length && char.IsLetter(sb[j])) j++;
                    string w = sb.ToString(i, j - i);
                    if (i == 0 || !SmallWords.Contains(w)) sb[i] = char.ToUpperInvariant(c);
                    start = false;
                }
                else if (c == ' ' || c == '-') start = true;
            }
            return sb.ToString();
        }

        /// <summary>The game writes most labels in capitals; synthesizers may spell those out.</summary>
        public static string Uncap(string text)
        {
            int upper = 0;
            foreach (char c in text)
            {
                if (char.IsLower(c)) return text;
                if (char.IsUpper(c)) upper++;
                // Scripts without capitals (Japanese, Chinese...): the Latin letters are not shouting.
                else if (char.IsLetter(c)) return text;
            }
            if (upper < 2) return text;
            var sb = new StringBuilder(text.ToLowerInvariant());
            bool start = true;
            for (int i = 0; i < sb.Length; i++)
            {
                char c = sb[i];
                if (start && char.IsLetter(c)) { sb[i] = char.ToUpperInvariant(c); start = false; }
                else if (c == '.' || c == '!' || c == '?' || c == ':') start = true;
            }
            // Roman numerals stay ("ROVANIEMI LIII" -> "Rovaniemi LIII").
            var was = text.Split(' ');
            var now = sb.ToString().Split(' ');
            if (was.Length == now.Length)
                for (int i = 0; i < was.Length; i++)
                    if (Keep(was[i])) now[i] = was[i];
            return string.Join(" ", now);
        }

        /// <summary>Capitals undone, first letter upper: "UNITS" and "choose a vehicle" -> "Units", "Choose a vehicle".</summary>
        public static string Cap(string text)
        {
            text = Uncap(Clean(text));
            return text.Length > 0 ? char.ToUpperInvariant(text[0]) + text.Substring(1) : text;
        }

        /// <summary>Speak, interrupting whatever is being said.</summary>
        public static void Say(string text) { Output(text, true); }

        /// <summary>Speak after whatever is being said.</summary>
        public static void Queue(string text) { Output(text, false); }

        public static void Output(string text, bool interrupt)
        {
            text = Clean(text);
            if (text.Length == 0) return;
            Last = text;
            Log.Write(interrupt ? "SPEAK" : "SPEAK+", text);
            if (!loaded || Muted) return;
            try { Tolk_Output(text, interrupt); }
            catch (Exception e) { Log.Error("Tolk_Output", e); loaded = false; }
        }

        public static void Silence()
        {
            if (!loaded) return;
            try { Tolk_Silence(); } catch { }
        }

        /// <summary>Ends a sentence with a full stop unless it already has closing punctuation.</summary>
        public static string EndSentence(string text)
        {
            text = Clean(text);
            if (text.Length == 0) return "";
            char last = text[text.Length - 1];
            if (last == ':') return text;
            if (last == ',' || last == ';') text = text.Substring(0, text.Length - 1);
            return last == '.' || last == '!' || last == '?' ? text : text + ".";
        }

        /// <summary>Lines as sentences: "A. B." even when some lines already end in a full stop.</summary>
        public static string Sentences(System.Collections.Generic.IEnumerable<string> lines)
        {
            var sb = new StringBuilder();
            foreach (var l in lines)
            {
                string s = EndSentence(l);
                if (s.Length == 0) continue;
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(s);
            }
            return sb.ToString();
        }

        /// <summary>Text written as "- line" per line (reports, call transcripts) as sentences.</summary>
        public static string Bullets(string text)
        {
            var lines = new System.Collections.Generic.List<string>();
            foreach (var raw in (text ?? "").Split('\n'))
            {
                string l = Clean(raw).TrimStart('-', '\u2022', ' ').Trim();
                if (l.Length > 0) lines.Add(l);
            }
            return Sentences(lines);
        }

        /// <summary>Heading and body, without the heading twice when the body opens with it.</summary>
        public static string HeadAndBody(string head, string body)
        {
            string h = Clean(head), b = Clean(body);
            if (h.Length > 0 && b.StartsWith(h, StringComparison.OrdinalIgnoreCase)) return b;
            return Join(h, b);
        }

        public static string Join(params string[] parts)
        {
            var sb = new StringBuilder();
            foreach (var p in parts)
            {
                string c = Clean(p);
                if (c.Length == 0) continue;
                if (sb.Length > 0)
                {
                    char last = sb[sb.Length - 1];
                    sb.Append(last == '.' || last == ',' || last == ':' || last == '!' || last == '?' ? " " : ", ");
                }
                sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
