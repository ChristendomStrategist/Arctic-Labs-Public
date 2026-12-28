using System;
using System.IO;
using System.Runtime.InteropServices;

namespace VoiceOfTheFrontiers
{
    /// <summary>Screen-reader output through Tolk (NVDA, JAWS, SAPI fallback).</summary>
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
                // Tolk and the NVDA client sit next to the exe; load them by full path.
                Native.LoadLibraryW(Path.Combine(modDir, "nvdaControllerClient32.dll"));
                if (Native.LoadLibraryW(Path.Combine(modDir, "Tolk.dll")) == IntPtr.Zero)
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

        public static void Output(string text, bool interrupt)
        {
            text = TextUtil.ForSpeech(text);
            if (string.IsNullOrEmpty(text)) return;
            Last = text;
            Log.Speak(text, interrupt);
            if (!_loaded) return;
            try { Tolk_Output(text, interrupt); }
            catch (Exception ex) { Log.Exception("Tolk_Output", ex); }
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
