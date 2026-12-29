using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using HearthstoneAccess.Core;

namespace HearthstoneAccess.Platform
{
    // The choice of voice, and its speed, volume and pitch: for the mod options (Speech), on both systems. They're for
    // the voice that talks without a screen reader, which has settings of its own. Here is the Mac's part; Windows' is
    // in WindowsSpeech and WindowsVoice.
    internal static partial class MacSpeech
    {
        [DllImport(LibObjC, EntryPoint = "objc_msgSend")]
        private static extern IntPtr MsgWithDouble(IntPtr receiver, IntPtr selector, double value);

        [DllImport(LibObjC, EntryPoint = "objc_msgSend")]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool MsgBool(IntPtr receiver, IntPtr selector, IntPtr arg1, IntPtr arg2, IntPtr arg3);

        private static readonly VoiceSettings s_voice = new VoiceSettings("macos-voice", withSpeed: false);

        // What the synthesizer in use was given; a fresh one starts at full volume and its own pitch
        private static int s_synthesizerVolume, s_synthesizerPitch;
        private static double s_ownPitch;
        private static IntPtr s_pitchProperty;

        // A chosen voice that keeps failing would leave the game silent every time it starts: after two failures in a
        // row, the default voice talks for the rest of the session
        private static int s_failuresInARow;
        private static bool s_chosenVoiceFailed;
        private static string s_foundVoiceId, s_missingVoiceId; // the chosen voice, once looked up on this Mac

        // True when the mod's own voice is talking, so its settings are the ones to change
        internal static bool UsesOwnVoice => OS.IsWindows ? WindowsSpeech.UsesOwnVoice : ResolveBackend() == Backend.SystemVoice;

        internal static List<Voice> Voices()
        {
            if (OS.IsWindows)
            {
                return WindowsSpeech.Voices();
            }
            var voices = new List<Voice>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var ids = Msg(Class("NSSpeechSynthesizer"), Sel("availableVoices"));
                long count = ids == IntPtr.Zero ? 0 : (long)Msg(ids, Sel("count"));
                for (long i = 0; i < count; i++)
                {
                    var voice = ReadVoice(Msg(ids, Sel("objectAtIndex:"), (IntPtr)i));
                    if (voice != null)
                    {
                        voices.Add(voice);
                    }
                }
            }
            catch (Exception e)
            {
                LogError($"MacSpeech: couldn't list the voices: {e}");
            }
            LogInfo($"MacSpeech: {voices.Count} voices listed in {watch.ElapsedMilliseconds} ms");
            return voices;
        }

        private static Voice ReadVoice(IntPtr id)
        {
            if (id == IntPtr.Zero)
            {
                return null;
            }
            var attributes = Msg(Class("NSSpeechSynthesizer"), Sel("attributesForVoice:"), id);
            var name = attributes == IntPtr.Zero ? null : StringForKey(attributes, "VoiceName");
            // For a voice that isn't there, macOS answers with one that is (which is also the one that would speak)
            return name == null ? null : new Voice(StringForKey(attributes, "VoiceIdentifier") ?? TextOf(id), name, VoiceList.LocaleOf(StringForKey(attributes, "VoiceLocaleIdentifier")));
        }

        // A voice the player chose may have been removed from the Mac since, or not be ready yet: looked up again for
        // each message until it's there
        private static bool IsOnThisMac(string voiceId)
        {
            if (voiceId == s_foundVoiceId)
            {
                return true;
            }
            var id = NewString(voiceId);
            try
            {
                if (ReadVoice(id)?.Id == voiceId)
                {
                    s_foundVoiceId = voiceId;
                    return true;
                }
            }
            finally
            {
                Release(id);
            }
            if (voiceId != s_missingVoiceId)
            {
                s_missingVoiceId = voiceId;
                LogInfo($"[speech] the chosen voice ({voiceId}) isn't on this Mac, so the default voice is used");
            }
            return false;
        }

        // The voice that's talking now, or null when it can't be told
        internal static Voice VoiceInUse()
        {
            if (OS.IsWindows)
            {
                return WindowsSpeech.VoiceInUse();
            }
            try
            {
                ConfigureSystemVoice();
                return ReadVoice(Msg(s_synthesizer, Sel("voice")));
            }
            catch (Exception e)
            {
                LogError($"MacSpeech: couldn't tell which voice is in use: {e.Message}");
                return null;
            }
        }

        // null: the default voice, which is VoiceOver's while VoiceOver is running, else the Mac's. It says its name
        // itself. A voice that can't be used changes nothing.
        internal static void ChooseVoice(Voice voice)
        {
            if (OS.IsWindows)
            {
                WindowsSpeech.ChooseVoice(voice);
                return;
            }
            Interrupt();
            if (voice != null)
            {
                var works = CreateSynthesizer(voice.Id);
                if (works == IntPtr.Zero)
                {
                    LogInfo($"MacSpeech: the voice {voice.Id} can't be used");
                    Output(VoiceSettings.DescribeFailure(voice.Name), true);
                    return;
                }
                Release(works);
            }
            s_voice.SetVoice(voice?.Id);
            s_chosenVoiceFailed = false;
            s_failuresInARow = 0;
            StartAfresh();
            LogInfo($"MacSpeech: the voice is now {voice?.Id ?? "the default one"}");
            Output(voice?.Name ?? VoiceSettings.DescribeDefault(VoiceInUse()?.Name), true);
        }

        // What each is at now, and so many steps up or down (the speed: ChangeSpeechSpeed)
        internal static string DescribeSpeed() => OS.IsWindows ? WindowsSpeech.DescribeSpeed() : VoiceSettings.DescribeSpeed(VoiceRate().ToString(), 0, false);

        internal static string DescribeVolume() => OS.IsWindows ? WindowsSpeech.DescribeVolume() : s_voice.DescribeVolume();

        internal static string DescribePitch() => OS.IsWindows ? WindowsSpeech.DescribePitch() : s_voice.DescribePitch();

        internal static void ChangeVolume(int steps)
        {
            SayNow(OS.IsWindows ? WindowsSpeech.ChangeVolume(steps) : s_voice.ChangeVolume(steps));
        }

        internal static void ChangePitch(int steps)
        {
            SayNow(OS.IsWindows ? WindowsSpeech.ChangePitch(steps) : s_voice.ChangePitch(steps));
        }

        internal static void ResetVoice()
        {
            if (OS.IsWindows)
            {
                SayNow(WindowsSpeech.ResetVoice());
                return;
            }
            Interrupt();
            s_voiceRate = 0;
            try
            {
                if (File.Exists(VoiceRateSettingPath()))
                {
                    File.Delete(VoiceRateSettingPath());
                }
            }
            catch (Exception e)
            {
                LogError($"MacSpeech: could not reset the system voice speed: {e.Message}");
            }
            var message = s_voice.Reset();
            StartAfresh();
            SayNow(message);
        }

        private static void SayNow(string message)
        {
            LogInfo($"MacSpeech: {message}");
            Interrupt();
            Output(message, true);
        }

        // The next message gets a new synthesizer, with everything set on it again
        private static void StartAfresh()
        {
            ReleaseSynthesizer(ref s_synthesizer);
        }

        // The voice to make the synthesizer with: the player's own choice, else VoiceOver's while it's running, else null
        // for the Mac's default
        private static string VoiceToUse()
        {
            if (s_voice.VoiceId != null && !s_chosenVoiceFailed && IsOnThisMac(s_voice.VoiceId))
            {
                return s_voice.VoiceId;
            }
            if (!SafeIsVoiceOverRunning())
            {
                return null;
            }
            RefreshVoiceOverRateIfNeeded();
            return s_voiceOverVoiceId;
        }

        private static void ApplyVolumeAndPitch()
        {
            if (s_synthesizerVolume != s_voice.Volume)
            {
                MsgFloat(s_synthesizer, Sel("setVolume:"), s_voice.Volume / 100f);
                s_synthesizerVolume = s_voice.Volume;
            }
            if (s_synthesizerPitch == s_voice.Pitch)
            {
                return;
            }
            s_synthesizerPitch = s_voice.Pitch; // (once, whether or not the voice takes it)
            if (s_pitchProperty == IntPtr.Zero)
            {
                s_pitchProperty = ReadAppKitString("NSSpeechPitchBaseProperty", "pbas");
            }
            if (s_ownPitch <= 0)
            {
                var own = Msg(s_synthesizer, Sel("objectForProperty:error:"), s_pitchProperty, IntPtr.Zero);
                s_ownPitch = own == IntPtr.Zero ? 0 : MsgDouble(own, Sel("doubleValue"));
            }
            var number = MsgWithDouble(Msg(Class("NSNumber"), Sel("alloc")), Sel("initWithDouble:"), s_ownPitch + VoiceList.MacPitch(s_voice.Pitch));
            try
            {
                if (s_ownPitch <= 0 || !MsgBool(s_synthesizer, Sel("setObject:forProperty:error:"), number, s_pitchProperty, IntPtr.Zero))
                {
                    LogInfo("MacSpeech: this voice doesn't take a pitch");
                }
            }
            finally
            {
                Release(number);
            }
        }

        // From RestartSystemVoice: the voice has just failed
        private static void NoteVoiceFailed()
        {
            if (s_voice.VoiceId != null && !s_chosenVoiceFailed && ++s_failuresInARow >= 2)
            {
                s_chosenVoiceFailed = true;
                LogInfo($"[speech] the chosen voice ({s_voice.VoiceId}) keeps failing: the default voice talks for the rest of this session");
            }
        }
    }
}
