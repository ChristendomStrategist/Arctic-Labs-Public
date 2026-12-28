using System;
using System.Runtime.InteropServices;

namespace DarkestUnderworlds
{
    /// <summary>Screen reader output through Tolk (NVDA, JAWS, others, SAPI fallback).</summary>
    internal static class Speech
    {
        private static bool _loaded;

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

        public static void Init(string modDir)
        {
            try
            {
                // Tolk and its screen reader clients live in the mod folder, not next to the game
                // exe, so load them by full path first; Tolk's own LoadLibrary calls by bare name
                // then find the already-loaded modules.
                foreach (string dll in new[] { "nvdaControllerClient64.dll", "SAAPI64.dll" })
                {
                    string path = System.IO.Path.Combine(modDir, dll);
                    if (System.IO.File.Exists(path)) NativeLibrary.TryLoad(path, out _);
                }
                if (!NativeLibrary.TryLoad(System.IO.Path.Combine(modDir, "Tolk.dll"), out _))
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
        }

        /// <summary>Speak, interrupting whatever is being said.</summary>
        public static void Say(string text) => Output(text, true);

        /// <summary>Speak after whatever is being said.</summary>
        public static void Queue(string text) => Output(text, false);

        /// <summary>Speak without keeping it in the history (typing echo).</summary>
        public static void Echo(string text) => Output(text, true, false);

        public static void Output(string text, bool interrupt) => Output(text, interrupt, true);

        private static void Output(string text, bool interrupt, bool record)
        {
            text = TextUtil.ForSpeech(text);
            if (string.IsNullOrEmpty(text)) return;
            // The first thing said after a key press cuts off what was being said before it;
            // everything after that (the sidebar, then the story line) queues in order.
            if (Controller.TakeInterrupt()) interrupt = true;
            Last = text;
            if (record) Record(text);
            Log.Speak(text, interrupt);
            if (!_loaded) return;
            try { Tolk_Output(text, interrupt); }
            catch (Exception ex) { Log.Exception("Tolk_Output", ex); }
        }

        private const int HistorySize = 200;
        private static readonly System.Collections.Generic.List<string> History = new System.Collections.Generic.List<string>();
        private static int _historyPos = -1;

        private static void Record(string text)
        {
            _historyPos = -1;
            if (History.Count > 0 && History[History.Count - 1] == text) return;
            History.Add(text);
            if (History.Count > HistorySize) History.RemoveAt(0);
        }

        /// <summary>
        /// Step through what was said: -1 goes back (the first press repeats the latest), +1 forward.
        /// Anything new said starts again from the latest.
        /// </summary>
        public static void Review(int direction)
        {
            if (History.Count == 0)
            {
                Output("Nothing said yet.", true, false);
                return;
            }
            int pos = _historyPos < 0 ? History.Count : _historyPos;
            pos += direction;
            string edge = "";
            if (pos < 0)
            {
                pos = 0;
                edge = "Oldest. ";
            }
            else if (pos >= History.Count)
            {
                pos = History.Count - 1;
                edge = "Latest. ";
            }
            _historyPos = pos;
            Output(edge + History[pos], true, false);
        }

        public static void Silence()
        {
            if (!_loaded) return;
            try { Tolk_Silence(); } catch { }
        }

        public static void Shutdown()
        {
            if (!_loaded) return;
            try { Tolk_Unload(); } catch { }
            _loaded = false;
        }
    }
}
