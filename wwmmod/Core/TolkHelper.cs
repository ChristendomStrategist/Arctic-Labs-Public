using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace VI_Millionaire
{
    /// <summary>
    /// Screen-reader output through Tolk, loaded explicitly at startup.
    /// </summary>
    /// <remarks>
    /// The previous implementation used <c>DllImport("Tolk.dll")</c>, which makes the CLR resolve
    /// the library the first time any Tolk method is touched. A missing DLL or a bitness mismatch
    /// therefore surfaced from whichever announcement happened to run first, so the mod
    /// half-worked and the log blamed the wrong code. Loading it here produces one failure, at
    /// startup, naming the paths that were searched.
    ///
    /// The direct-NVDA path exists because Tolk sometimes reports success and then routes to SAPI
    /// while NVDA is running. When NVDA answers its own controller client we prefer that.
    /// </remarks>
    public static class TolkHelper
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void TolkLoadDelegate();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void TolkUnloadDelegate();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        private delegate bool TolkIsLoadedDelegate();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.I1)]
        private delegate bool TolkOutputDelegate([MarshalAs(UnmanagedType.LPWStr)] string str, [MarshalAs(UnmanagedType.I1)] bool interrupt);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        private delegate bool TolkSilenceDelegate();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr TolkDetectScreenReaderDelegate();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        private delegate bool TolkHasSpeechDelegate();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        private delegate bool TolkHasBrailleDelegate();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void TolkTrySapiDelegate([MarshalAs(UnmanagedType.I1)] bool trySapi);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int NvdaTestIfRunningDelegate();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private delegate int NvdaSpeakTextDelegate([MarshalAs(UnmanagedType.LPWStr)] string text);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int NvdaCancelSpeechDelegate();

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string lpLibFileName);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FreeLibrary(IntPtr hLibModule);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string lpProcName);

        private static IntPtr tolkHandle = IntPtr.Zero;
        private static IntPtr nvdaHandle = IntPtr.Zero;

        private static TolkLoadDelegate tolkLoad;
        private static TolkUnloadDelegate tolkUnload;
        private static TolkIsLoadedDelegate tolkIsLoaded;
        private static TolkOutputDelegate tolkOutput;
        private static TolkSilenceDelegate tolkSilence;
        private static TolkDetectScreenReaderDelegate tolkDetectScreenReader;
        private static TolkHasSpeechDelegate tolkHasSpeech;
        private static TolkHasBrailleDelegate tolkHasBraille;
        private static TolkTrySapiDelegate tolkTrySapi;

        private static NvdaTestIfRunningDelegate nvdaTestIfRunning;
        private static NvdaSpeakTextDelegate nvdaSpeakText;
        private static NvdaCancelSpeechDelegate nvdaCancelSpeech;

        private static bool initialized;
        private static bool useDirectNvda;

        /// <summary>Name of the screen reader Tolk found, or null when nothing was detected.</summary>
        public static string DetectedScreenReader { get; private set; }

        /// <summary>True once a usable speech channel exists.</summary>
        public static bool IsActive
        {
            get
            {
                if (!initialized) return false;
                if (useDirectNvda && nvdaSpeakText != null) return true;
                try { return tolkIsLoaded != null && tolkIsLoaded(); }
                catch { return false; }
            }
        }

        public static void Initialize()
        {
            if (initialized) return;

            string tolkPath = FindNativeLibrary("Tolk.dll");
            if (tolkPath == null)
            {
                Log.Error("Tolk.dll was not found. Searched: " + string.Join("; ", SearchRoots()));
                Log.Error("Copy Tolk.dll into the game folder, next to the game executable.");
                return;
            }

            bool nvdaRunning = TryLoadNvda();

            tolkHandle = LoadLibraryW(tolkPath);
            if (tolkHandle == IntPtr.Zero)
            {
                int err = Marshal.GetLastWin32Error();
                Log.Error("Found " + tolkPath + " but could not load it (win32 error " + err + "). " +
                          "This is nearly always a bitness mismatch: the game is 64-bit, so Tolk.dll must be the 64-bit build.");
                return;
            }

            tolkLoad = Bind<TolkLoadDelegate>(tolkHandle, "Tolk_Load");
            tolkUnload = Bind<TolkUnloadDelegate>(tolkHandle, "Tolk_Unload");
            tolkIsLoaded = Bind<TolkIsLoadedDelegate>(tolkHandle, "Tolk_IsLoaded");
            tolkOutput = Bind<TolkOutputDelegate>(tolkHandle, "Tolk_Output");
            tolkSilence = Bind<TolkSilenceDelegate>(tolkHandle, "Tolk_Silence");
            tolkDetectScreenReader = Bind<TolkDetectScreenReaderDelegate>(tolkHandle, "Tolk_DetectScreenReader");
            tolkHasSpeech = Bind<TolkHasSpeechDelegate>(tolkHandle, "Tolk_HasSpeech");
            tolkHasBraille = Bind<TolkHasBrailleDelegate>(tolkHandle, "Tolk_HasBraille");
            tolkTrySapi = Bind<TolkTrySapiDelegate>(tolkHandle, "Tolk_TrySAPI");

            if (tolkLoad == null || tolkOutput == null)
            {
                Log.Error("Tolk.dll loaded but has no Tolk_Load/Tolk_Output export. It is probably not a Tolk build.");
                return;
            }

            try
            {
                tolkLoad();
            }
            catch (Exception ex)
            {
                Log.Error("Tolk_Load threw: " + ex.Message);
                return;
            }

            try { if (tolkTrySapi != null) tolkTrySapi(true); } catch { /* optional export */ }

            initialized = true;
            ReportChannel(nvdaRunning);
        }

        public static void Shutdown()
        {
            if (!initialized) return;
            initialized = false;

            try { if (tolkUnload != null) tolkUnload(); }
            catch (Exception ex) { Log.Warn("Tolk_Unload threw: " + ex.Message); }

            if (tolkHandle != IntPtr.Zero) { FreeLibrary(tolkHandle); tolkHandle = IntPtr.Zero; }
            if (nvdaHandle != IntPtr.Zero) { FreeLibrary(nvdaHandle); nvdaHandle = IntPtr.Zero; }

            tolkLoad = null; tolkUnload = null; tolkIsLoaded = null; tolkOutput = null;
            tolkSilence = null; tolkDetectScreenReader = null; tolkHasSpeech = null;
            tolkHasBraille = null; tolkTrySapi = null;
            nvdaTestIfRunning = null; nvdaSpeakText = null; nvdaCancelSpeech = null;
        }

        /// <summary>Sends one line to speech and braille. Returns false when nothing consumed it.</summary>
        public static bool Output(string text, bool interrupt)
        {
            if (string.IsNullOrEmpty(text) || !initialized) return false;

            if (useDirectNvda && nvdaSpeakText != null)
            {
                try
                {
                    if (interrupt && nvdaCancelSpeech != null) nvdaCancelSpeech();
                    return nvdaSpeakText(text) == 0;
                }
                catch (Exception ex)
                {
                    Log.Warn("Direct NVDA output failed (" + ex.Message + "); falling back to Tolk.");
                    useDirectNvda = false;
                }
            }

            try { return tolkOutput != null && tolkOutput(text, interrupt); }
            catch (Exception ex) { Log.Warn("Tolk_Output threw: " + ex.Message); return false; }
        }

        public static void Silence()
        {
            if (!initialized) return;
            try
            {
                if (useDirectNvda && nvdaCancelSpeech != null) { nvdaCancelSpeech(); return; }
                if (tolkSilence != null) tolkSilence();
            }
            catch { /* silencing is best effort */ }
        }

        private static bool TryLoadNvda()
        {
            string nvdaPath = FindNativeLibrary("nvdaControllerClient64.dll");
            if (nvdaPath == null) return false;

            nvdaHandle = LoadLibraryW(nvdaPath);
            if (nvdaHandle == IntPtr.Zero)
            {
                Log.Warn("Could not load nvdaControllerClient64.dll (win32 error " + Marshal.GetLastWin32Error() + ").");
                return false;
            }

            nvdaTestIfRunning = Bind<NvdaTestIfRunningDelegate>(nvdaHandle, "nvdaController_testIfRunning");
            nvdaSpeakText = Bind<NvdaSpeakTextDelegate>(nvdaHandle, "nvdaController_speakText");
            nvdaCancelSpeech = Bind<NvdaCancelSpeechDelegate>(nvdaHandle, "nvdaController_cancelSpeech");

            if (nvdaTestIfRunning == null) return false;
            try { return nvdaTestIfRunning() == 0; }
            catch (Exception ex) { Log.Warn("NVDA probe failed: " + ex.Message); return false; }
        }

        private static void ReportChannel(bool nvdaRunning)
        {
            bool loaded = false;
            try { loaded = tolkIsLoaded != null && tolkIsLoaded(); } catch { }

            if (loaded)
            {
                IntPtr namePtr = IntPtr.Zero;
                try { if (tolkDetectScreenReader != null) namePtr = tolkDetectScreenReader(); } catch { }
                DetectedScreenReader = namePtr != IntPtr.Zero ? Marshal.PtrToStringUni(namePtr) : null;

                bool speech = false, braille = false;
                try { speech = tolkHasSpeech != null && tolkHasSpeech(); } catch { }
                try { braille = tolkHasBraille != null && tolkHasBraille(); } catch { }

                Log.Info("Screen reader: " + (DetectedScreenReader ?? "unknown") +
                         " (speech " + speech + ", braille " + braille + ").");

                if (DetectedScreenReader == "SAPI" && nvdaRunning && nvdaSpeakText != null)
                {
                    Log.Info("Tolk fell back to SAPI while NVDA is running; switching to direct NVDA output.");
                    useDirectNvda = true;
                }
                return;
            }

            if (nvdaRunning && nvdaSpeakText != null)
            {
                Log.Info("Tolk detected no screen reader, but NVDA is running; using direct NVDA output.");
                useDirectNvda = true;
                DetectedScreenReader = "NVDA";
                return;
            }

            Log.Warn("No screen reader detected. Start NVDA or JAWS before the game, " +
                     "otherwise Tolk falls back to SAPI and speech may be silent.");
        }

        private static T Bind<T>(IntPtr library, string name) where T : class
        {
            IntPtr addr = GetProcAddress(library, name);
            if (addr == IntPtr.Zero) return null;
            return Marshal.GetDelegateForFunctionPointer(addr, typeof(T)) as T;
        }

        private static string FindNativeLibrary(string fileName)
        {
            foreach (string root in SearchRoots())
            {
                if (string.IsNullOrEmpty(root)) continue;
                try
                {
                    string candidate = Path.Combine(root, fileName);
                    if (File.Exists(candidate)) return Path.GetFullPath(candidate);
                }
                catch { /* an unreadable root is not fatal */ }
            }
            return null;
        }

        /// <summary>
        /// Where a MelonLoader user might reasonably have put the native DLLs, most likely first:
        /// the game root that the install instructions name, then MelonLoader's own UserLibs
        /// convention, then next to the mod assembly.
        /// </summary>
        private static string[] SearchRoots()
        {
            string modDir = null;
            try { modDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location); } catch { }

            string modParent = null;
            try { if (!string.IsNullOrEmpty(modDir)) modParent = Path.GetFullPath(Path.Combine(modDir, "..")); } catch { }

            string dataRoot = null;
            try
            {
                string dataPath = UnityEngine.Application.dataPath;
                if (!string.IsNullOrEmpty(dataPath)) dataRoot = Path.GetFullPath(Path.Combine(dataPath, ".."));
            }
            catch { }

            return new[]
            {
                dataRoot,
                modParent,
                dataRoot != null ? Path.Combine(dataRoot, "UserLibs") : null,
                modParent != null ? Path.Combine(modParent, "UserLibs") : null,
                modDir,
                Environment.CurrentDirectory
            };
        }
    }
}
