using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using HearthstoneAccess.Core;

namespace HearthstoneAccess.Platform
{
    // The Windows voice as the player set it: which voice, how fast, how loud and how high. Tolk speaks with the
    // Windows voice too, but only ever the default one, so this talks to Windows' own speech system (SAPI 5) directly.
    // Nothing here runs until the player opens the Speech section of the mod options without a screen reader, or has
    // changed something there: until then Tolk does the talking, as it always has (WindowsSpeech).
    //
    // SAPI's objects are called through their tables of functions, by number: the order Microsoft publishes (sapi.h, and
    // the same in its win32metadata), which never changes. So the game's Mono only has to call plain function pointers.
    // All of it is on the game's main thread. A failure comes back as a negative number, never as an exception.
    internal static class WindowsVoice
    {
        // Each function's place in its object's table
        private const int Release = 2;                                          // IUnknown
        private const int GetStringValue = 6, OpenKey = 9;                      // ISpDataKey, the start of the next two
        private const int CategorySetId = 15, CategoryEnumTokens = 18;          // ISpObjectTokenCategory
        private const int TokenSetId = 15, TokenGetId = 16;                     // ISpObjectToken
        private const int EnumItem = 7, EnumGetCount = 8;                       // IEnumSpObjectTokens
        private const int SetVoice = 18, GetVoice = 19, SpeakText = 20, GetStatus = 22, SetRate = 28, GetRate = 29, SetVolume = 30; // ISpVoice

        private const uint Async = 1, PurgeBeforeSpeak = 2, IsXml = 8, IsNotXml = 16; // SPEAKFLAGS
        private const int Done = 1;                                                     // SPRUNSTATE
        private const int ChangedMode = unchecked((int)0x80010106);                     // RPC_E_CHANGED_MODE

        private static readonly Guid s_voiceClass = new Guid("96749377-3391-11d2-9ee3-00c04f797396");
        private static readonly Guid s_voiceInterface = new Guid("6c44df74-72b9-4992-a1ec-ef996e0422d4");
        private static readonly Guid s_categoryClass = new Guid("a910187f-0c7a-45ac-92cc-59edafb77b53");
        private static readonly Guid s_categoryInterface = new Guid("2d3d3845-39af-4850-bbf9-40b49780011d");
        private static readonly Guid s_tokenClass = new Guid("ef411752-3736-4cb4-9c8c-8ef4ccb58efe");
        private static readonly Guid s_tokenInterface = new Guid("14056589-e16c-11d2-bb90-00c04f8ee6c0");

        // Where Windows keeps its voices: the ones every program sees, and the newer ones of Windows 10 and 11, which
        // work here too when they're asked for from their own place
        private static readonly string[] s_places =
        {
            @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech\Voices",
            @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech_OneCore\Voices",
        };

        [DllImport("ole32.dll")]
        private static extern int CoInitializeEx(IntPtr reserved, uint model);

        [DllImport("ole32.dll")]
        private static extern int CoCreateInstance(ref Guid classId, IntPtr outer, uint context, ref Guid interfaceId, out IntPtr instance);

        [DllImport("ole32.dll")]
        private static extern void CoTaskMemFree(IntPtr memory);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int NoArguments(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int TextIn(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string text, out IntPtr result);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int CategoryId(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string id, int create);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int TokenId(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string category, [MarshalAs(UnmanagedType.LPWStr)] string id, int create);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int TokensIn(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string required, [MarshalAs(UnmanagedType.LPWStr)] string optional, out IntPtr tokens);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int CountOut(IntPtr self, out uint count);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ItemOut(IntPtr self, uint index, out IntPtr item);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int PointerOut(IntPtr self, out IntPtr result);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int PointerIn(IntPtr self, IntPtr argument);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SpeakIn(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string text, uint flags, IntPtr streamNumber);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int StatusOut(IntPtr self, out Status status, IntPtr bookmark);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int NumberIn(IntPtr self, int number);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int NumberOut(IntPtr self, out int number);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ShortIn(IntPtr self, ushort number);

        [StructLayout(LayoutKind.Sequential)]
        private struct Status // SPVOICESTATUS
        {
            internal uint CurrentStream, LastStreamQueued;
            internal int LastResult;
            internal int RunningState;
            internal uint WordPosition, WordLength, SentencePosition, SentenceLength;
            internal int BookmarkId;
            internal ushort PhonemeId;
            internal int VisemeId;
            internal uint Reserved1, Reserved2;
        }

        private static bool s_ready;
        private static IntPtr s_voice;
        private static string s_voiceId; // of the voice s_voice has, null for the default one
        private static int s_ownRate;    // the speed the player set in Windows' own Speech settings: 0 unless they did
        private static int s_rate, s_volume;

        private static T Function<T>(IntPtr instance, int place) where T : class
        {
            var entry = new IntPtr(Marshal.ReadIntPtr(instance).ToInt64() + place * IntPtr.Size);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(entry), typeof(T));
        }

        private static void Free(IntPtr instance)
        {
            if (instance != IntPtr.Zero)
            {
                Function<NoArguments>(instance, Release)(instance);
            }
        }

        private static void Check(int result, string what)
        {
            if (result < 0)
            {
                throw new InvalidOperationException($"{what} failed (0x{result:X8})");
            }
        }

        // Windows gave the text, so it's freed here
        private static string TakeText(IntPtr text)
        {
            if (text == IntPtr.Zero)
            {
                return null;
            }
            try
            {
                return Marshal.PtrToStringUni(text);
            }
            finally
            {
                CoTaskMemFree(text);
            }
        }

        private static IntPtr Create(Guid classId, Guid interfaceId, string what)
        {
            if (!s_ready)
            {
                // Kept for the whole session: Tolk gives its own up each time it's unloaded
                int result = CoInitializeEx(IntPtr.Zero, 2); // COINIT_APARTMENTTHREADED, as the game's window needs
                if (result != ChangedMode)
                {
                    Check(result, "CoInitializeEx");
                }
                s_ready = true;
            }
            Check(CoCreateInstance(ref classId, IntPtr.Zero, 23 /* CLSCTX_ALL */, ref interfaceId, out var instance), what);
            return instance;
        }

        // ---- The voices there are

        internal static List<Voice> Voices()
        {
            var voices = new List<Voice>();
            foreach (var place in s_places)
            {
                try
                {
                    AddVoices(place, voices);
                }
                catch (Exception e)
                {
                    ModLog.Info($"WindowsVoice: no voices from {place}: {e.Message}"); // an older Windows has no second place
                }
            }
            return voices;
        }

        private static void AddVoices(string place, List<Voice> voices)
        {
            IntPtr category = IntPtr.Zero, tokens = IntPtr.Zero;
            try
            {
                category = Create(s_categoryClass, s_categoryInterface, "making a list of voices");
                Check(Function<CategoryId>(category, CategorySetId)(category, place, 0), "opening it");
                Check(Function<TokensIn>(category, CategoryEnumTokens)(category, null, null, out tokens), "listing it");
                Check(Function<CountOut>(tokens, EnumGetCount)(tokens, out uint count), "counting them");
                for (uint i = 0; i < count; i++)
                {
                    var token = IntPtr.Zero;
                    try
                    {
                        Check(Function<ItemOut>(tokens, EnumItem)(tokens, i, out token), "reading one");
                        var voice = Read(token);
                        // Some have the newer voices copied into the first place
                        if (voice != null && !voices.Exists(other => other.Name == voice.Name && other.Locale == voice.Locale))
                        {
                            voices.Add(voice);
                        }
                    }
                    finally
                    {
                        Free(token);
                    }
                }
            }
            finally
            {
                Free(tokens);
                Free(category);
            }
        }

        private static Voice Read(IntPtr token)
        {
            if (token == IntPtr.Zero || Function<PointerOut>(token, TokenGetId)(token, out var idText) < 0)
            {
                return null;
            }
            var id = TakeText(idText);
            string name = null, language = null;
            var attributes = IntPtr.Zero;
            try
            {
                if (Function<TextIn>(token, OpenKey)(token, "Attributes", out attributes) >= 0)
                {
                    name = Value(attributes, "Name");
                    language = Value(attributes, "Language");
                }
            }
            finally
            {
                Free(attributes);
            }
            name = name ?? Value(token, null); // what Windows shows for it: "Microsoft David Desktop - English (United States)"
            return string.IsNullOrEmpty(id) || string.IsNullOrEmpty(name) ? null : new Voice(id, name, VoiceList.LocaleOfWindows(language));
        }

        private static string Value(IntPtr key, string name)
        {
            return key != IntPtr.Zero && Function<TextIn>(key, GetStringValue)(key, name, out var text) >= 0 ? TakeText(text) : null;
        }

        // ---- Speaking

        private static void Start()
        {
            if (s_voice == IntPtr.Zero)
            {
                // A fresh one has the default voice, at full volume, at the speed set in Windows
                s_voice = Create(s_voiceClass, s_voiceInterface, "starting the Windows voice");
                s_voiceId = null;
                s_volume = 100;
                if (Function<NumberOut>(s_voice, GetRate)(s_voice, out s_ownRate) < 0)
                {
                    s_ownRate = 0;
                }
                s_rate = s_ownRate;
            }
        }

        // The voice with this id (null: the default one). An exception when it isn't there or can't be used; the voice
        // it was stays then.
        internal static void Use(string id)
        {
            if (id == null && s_voiceId != null)
            {
                Stop();
            }
            Start();
            if (id == s_voiceId)
            {
                return;
            }
            var token = IntPtr.Zero;
            try
            {
                token = Create(s_tokenClass, s_tokenInterface, "making a voice");
                Check(Function<TokenId>(token, TokenSetId)(token, null, id, 0), "finding the voice");
                Check(Function<PointerIn>(s_voice, SetVoice)(s_voice, token), "changing to the voice");
                s_voiceId = id;
            }
            finally
            {
                Free(token);
            }
        }

        // The voice it talks with, or null
        internal static Voice InUse()
        {
            Start();
            Check(Function<PointerOut>(s_voice, GetVoice)(s_voice, out var token), "asking which voice it is");
            try
            {
                return Read(token);
            }
            finally
            {
                Free(token);
            }
        }

        // Windows keeps the queue: a message waits for the ones before it, or with interrupt takes their place
        internal static void Speak(string text, bool interrupt, string voiceId, VoiceSettings settings)
        {
            Use(voiceId);
            int rate = Math.Max(-10, Math.Min(10, s_ownRate + VoiceList.WindowsStep(settings.Speed)));
            if (rate != s_rate)
            {
                Check(Function<NumberIn>(s_voice, SetRate)(s_voice, rate), "setting the speed");
                s_rate = rate;
            }
            if (settings.Volume != s_volume)
            {
                Check(Function<ShortIn>(s_voice, SetVolume)(s_voice, (ushort)settings.Volume), "setting the volume");
                s_volume = settings.Volume;
            }
            uint flags = Async | (interrupt ? PurgeBeforeSpeak : 0);
            var speak = Function<SpeakIn>(s_voice, SpeakText);
            // With its pitch it goes as a tagged text; as it is when that isn't taken
            if (!settings.PitchChanged || speak(s_voice, VoiceList.WithWindowsPitch(text, settings.Pitch), flags | IsXml, IntPtr.Zero) < 0)
            {
                Check(speak(s_voice, text, flags | IsNotXml, IntPtr.Zero), "speaking");
            }
        }

        internal static void Silence()
        {
            if (s_voice != IntPtr.Zero)
            {
                Function<SpeakIn>(s_voice, SpeakText)(s_voice, null, Async | PurgeBeforeSpeak, IntPtr.Zero);
            }
        }

        // Whether everything it was given has been said, and whether the last one went wrong (a voice that can't be
        // loaded only shows then). problem: what Windows answered, 0 when it's fine
        internal static bool IsDone(out int problem)
        {
            problem = 0;
            if (s_voice == IntPtr.Zero)
            {
                return true;
            }
            Check(Function<StatusOut>(s_voice, GetStatus)(s_voice, out var status, IntPtr.Zero), "asking how it's going");
            if ((status.RunningState & Done) == 0)
            {
                return false;
            }
            problem = status.LastResult < 0 ? status.LastResult : 0;
            return true;
        }

        // The next message starts a new one, with everything set on it again
        internal static void Stop()
        {
            var voice = s_voice;
            s_voice = IntPtr.Zero;
            s_voiceId = null;
            try
            {
                if (voice != IntPtr.Zero)
                {
                    Function<SpeakIn>(voice, SpeakText)(voice, null, Async | PurgeBeforeSpeak, IntPtr.Zero);
                    Free(voice);
                }
            }
            catch (Exception e)
            {
                ModLog.Info("WindowsVoice: stopping the voice failed: " + e.Message);
            }
        }
    }
}
