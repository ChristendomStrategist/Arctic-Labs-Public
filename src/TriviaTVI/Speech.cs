using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading;

namespace TriviaTVI
{
    /// <summary>
    /// Screen reader output through Tolk (NVDA, JAWS, SAPI fallback). Calls come
    /// from the game thread, so the actual Tolk call happens on a speech thread:
    /// a slow screen reader must never stall a frame.
    /// </summary>
    internal static class Speech
    {
        private static bool _loaded;
        private static readonly BlockingCollection<(string text, bool interrupt)> Queue =
            new BlockingCollection<(string, bool)>();

        [DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void Tolk_Load();

        [DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void Tolk_Unload();

        [DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void Tolk_TrySAPI([MarshalAs(UnmanagedType.I1)] bool trySapi);

        [DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool Tolk_Output([MarshalAs(UnmanagedType.LPWStr)] string str, [MarshalAs(UnmanagedType.I1)] bool interrupt);

        [DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool Tolk_Silence();

        [DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr Tolk_DetectScreenReader();

        /// <summary>The last thing spoken, for the repeat key.</summary>
        public static string Last { get; private set; } = "";

        /// <summary>
        /// Test runs only: speech goes to the log and not to the screen reader, so a
        /// test does not talk over whoever is at the computer. Read from the
        /// environment, which only tools\dev.ps1 sets for the copy it starts itself:
        /// nothing is left behind that could silence a game started from Steam.
        /// </summary>
        public static bool Quiet { get; private set; }

        public static void Init(string modDir)
        {
            Quiet = Environment.GetEnvironmentVariable("TRIVIATVI_QUIET") == "1";
            if (Quiet) { Log.Info("Test mode: speech goes to this log only."); return; }
            try
            {
                // Tolk and the screen reader clients live in the mod folder. Loading
                // them by full path first means Tolk's own LoadLibrary-by-name finds
                // the already-loaded modules instead of searching.
                Native.LoadLibraryW(System.IO.Path.Combine(modDir, "nvdaControllerClient64.dll"));
                Native.LoadLibraryW(System.IO.Path.Combine(modDir, "SAAPI64.dll"));
                if (Native.LoadLibraryW(System.IO.Path.Combine(modDir, "Tolk.dll")) == IntPtr.Zero)
                {
                    Log.Error("Tolk.dll could not be loaded from " + modDir);
                    return;
                }
                Tolk_TrySAPI(true);
                Tolk_Load();
                _loaded = true;
                IntPtr sr = Tolk_DetectScreenReader();
                Log.Info("Tolk loaded, screen reader: " + (sr == IntPtr.Zero ? "none (SAPI)" : Marshal.PtrToStringUni(sr)));
            }
            catch (Exception ex)
            {
                Log.Exception("Speech.Init", ex);
            }
            var t = new Thread(Pump) { IsBackground = true, Name = "TVI speech" };
            t.Start();
        }

        private static void Pump()
        {
            foreach (var (text, interrupt) in Queue.GetConsumingEnumerable())
            {
                if (!_loaded) continue;
                try
                {
                    if (text == null) Tolk_Silence();
                    else Tolk_Output(text, interrupt);
                }
                catch (Exception ex) { Log.Exception("Tolk_Output", ex); }
            }
        }

        /// <summary>Speak, interrupting whatever is being said.</summary>
        public static void Say(string text) => Output(text, true);

        /// <summary>Speak after whatever is being said.</summary>
        public static void Add(string text) => Output(text, false);

        private static DateTime _protectUntil = DateTime.MinValue;

        /// <summary>
        /// Speak, interrupting, and keep routine updates (Background) from cutting
        /// this off for a moment: "Arrived at the till" must not be swallowed by
        /// the till's prompt coming up a frame later.
        /// </summary>
        public static void Announce(string text, int protectMs = 2500)
        {
            Output(text, true);
            _protectUntil = DateTime.Now.AddMilliseconds(protectMs);
        }

        /// <summary>A routine update: interrupts, unless an announcement is still being read.</summary>
        public static void Background(string text) => Output(text, DateTime.Now >= _protectUntil);

        public static void Output(string text, bool interrupt)
        {
            text = TextUtil.ForSpeech(text);
            if (string.IsNullOrEmpty(text)) return;
            Last = text;
            Log.Speak(text, interrupt);
            if (!Quiet) Queue.Add((text, interrupt));
        }

        public static void Silence()
        {
            if (!Quiet) Queue.Add((null, true));
        }

        public static void Shutdown()
        {
            if (!_loaded) return;
            try { Tolk_Unload(); } catch { }
            _loaded = false;
        }
    }
}
