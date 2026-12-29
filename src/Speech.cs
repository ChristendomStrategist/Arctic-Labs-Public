using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace TypeToContinueAccess
{
    /// <summary>
    /// Screen reader output through Tolk (NVDA, JAWS, others, SAPI fallback).
    /// The game is 32-bit, so this is the x86 Tolk with nvdaControllerClient32,
    /// both shipped beside the plugin and loaded by full path: the process's
    /// DLL search starts at the game exe, not at BepInEx\plugins.
    /// </summary>
    internal static class Speech
    {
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

        public static void Init(string pluginDir)
        {
            try
            {
                SetDllDirectory(pluginDir);
                // Loaded first by path, so Tolk's own LoadLibrary by name finds it in memory.
                LoadLibrary(Path.Combine(pluginDir, "nvdaControllerClient32.dll"));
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

        private static readonly Regex Breaks = new Regex(@"<br\s*/?>|</(?:p|div|li|tr|h\d)>|\r?\n", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex Tags = new Regex("<[^>]*>", RegexOptions.Compiled);
        private static readonly Regex Spaces = new Regex("\\s+", RegexOptions.Compiled);
        private static readonly Regex SpaceBeforePunct = new Regex(@"\s+([,.;:!?])", RegexOptions.Compiled);

        /// <summary>Markup out, line breaks into sentence or phrase breaks, whitespace collapsed.</summary>
        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = text.Replace(' ', ' ').Replace("​", "");
            // A break after a word with no punctuation ends a phrase ("Hull: 30" then "Fuel: 12" on two lines).
            text = Breaks.Replace(text, "\u0001");
            text = Tags.Replace(text, "");
            var parts = text.Split('\u0001');
            var sb = new StringBuilder();
            foreach (var raw in parts)
            {
                string p = Spaces.Replace(raw, " ").Trim();
                if (p.Length == 0) continue;
                if (sb.Length > 0)
                {
                    char last = sb[sb.Length - 1];
                    sb.Append(char.IsLetterOrDigit(last) || last == ')' || last == '"' || last == '”' ? ", " : " ");
                }
                sb.Append(p);
            }
            text = SpaceBeforePunct.Replace(sb.ToString(), "$1");
            return Uncap(text.Trim());
        }

        /// <summary>Paragraphs of a long text, each cleaned; for reading story text line by line.</summary>
        public static List<string> Paragraphs(string text)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(text)) return result;
            foreach (var raw in Breaks.Replace(text, "\u0001").Split('\u0001'))
            {
                string p = Clean(raw);
                if (p.Length > 0) result.Add(p);
            }
            return result;
        }

        private static readonly HashSet<string> Acronyms = new HashSet<string> { "HUD", "OK", "UI", "DLC", "FPS", "XP", "ID" };
        private static readonly Regex Roman = new Regex(@"^M{0,3}(CM|CD|D?C{0,3})(XC|XL|L?X{0,3})(IX|IV|V?I{0,3})$", RegexOptions.Compiled);

        private static bool Keep(string word)
        {
            string w = word.Trim(',', '.', '!', '?', ':', ';', '(', ')');
            return w.Length > 1 && (Roman.IsMatch(w) || Acronyms.Contains(w));
        }

        /// <summary>All-capital labels ("NEW GAME") read as words, not letters.</summary>
        public static string Uncap(string text)
        {
            int upper = 0;
            foreach (char c in text)
            {
                if (char.IsLower(c)) return text;
                if (char.IsUpper(c)) upper++;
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
            var was = text.Split(' ');
            var now = sb.ToString().Split(' ');
            if (was.Length == now.Length)
                for (int i = 0; i < was.Length; i++)
                    if (Keep(was[i])) now[i] = was[i];
            return string.Join(" ", now);
        }

        /// <summary>Speak, interrupting whatever is being said.</summary>
        public static void Say(string text) { Output(text, true); }

        /// <summary>Speak after whatever is being said.</summary>
        public static void Queue(string text) { Output(text, false); }

        private static float busyUntil;

        /// <summary>
        /// A steering update. It replaces an older steering update at once, but never
        /// cuts off anything else: false when something else is probably still being said.
        /// </summary>
        public static bool Brief(string text)
        {
            if (UnityEngine.Time.realtimeSinceStartup < busyUntil) return false;
            float was = busyUntil;
            Output(text, true);
            busyUntil = was;
            return true;
        }

        /// <summary>Roughly when the line will have been said, at a brisk screen reader rate; long texts do not hold steering up for good.</summary>
        private static void Occupy(string text, bool interrupt)
        {
            float now = UnityEngine.Time.realtimeSinceStartup;
            float from = interrupt ? now : Math.Max(now, busyUntil);
            busyUntil = Math.Min(from + 0.3f + text.Length * 0.045f, now + 8f);
        }

        public static void Output(string text, bool interrupt)
        {
            text = Clean(text);
            if (text.Length == 0) return;
            Last = text;
            Occupy(text, interrupt);
            Log.Write(interrupt ? "SPEAK" : "SPEAK+", text);
            if (!loaded || Muted) return;
            try { Tolk_Output(text, interrupt); }
            catch (Exception e) { Log.Error("Tolk_Output", e); loaded = false; }
        }

        public static void Silence()
        {
            if (!loaded || Muted) return;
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
            return last == '.' || last == '!' || last == '?' || last == '”' || last == '"' || last == '…' ? text : text + ".";
        }

        /// <summary>Lines as sentences: "A. B." even when some lines already end in a full stop.</summary>
        public static string Sentences(IEnumerable<string> lines)
        {
            var sb = new StringBuilder();
            foreach (var l in lines)
            {
                string s = EndSentence(l);
                if (s.Length == 0) continue;
                if (char.IsLower(s[0])) s = char.ToUpperInvariant(s[0]) + s.Substring(1);
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(s);
            }
            return sb.ToString();
        }

        /// <summary>Parts joined by commas, empty ones skipped.</summary>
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
