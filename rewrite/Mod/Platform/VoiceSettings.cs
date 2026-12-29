using System;
using System.Globalization;
using System.IO;
using HearthstoneAccess.Core;

namespace HearthstoneAccess.Platform
{
    // How the mod's own voice sounds: the Mac's system voice, or the Windows voice, which talk when no screen reader
    // does. The player sets it in the mod options (Speech; Screens/Options/SpeechSection). Each setting is a small file
    // in the Accessibility folder, "macos-voice.txt" for the voice and "macos-voice-volume.txt" and so on for the rest.
    // The app and the background helper read them too, for what they say themselves (app/src/speak.sh,
    // windows/hsa-windows.ps1). What was never changed, or was put back, has no file.
    internal sealed class VoiceSettings
    {
        private const int Own = 50; // percent: the voice's own speed or pitch
        private const int FullVolume = 100, LeastVolume = 10; // never silent

        private readonly string m_name;
        private readonly bool m_withSpeed;

        // withSpeed: the speed is one of these settings. The Mac's isn't: it's in words per minute (MacSpeech, which
        // Shift+F11 and Shift+F12 change too).
        internal VoiceSettings(string name, bool withSpeed)
        {
            m_name = name;
            m_withSpeed = withSpeed;
        }

        internal string VoiceId { get; private set; } // null: the default voice
        internal int Speed { get; private set; } = Own;
        internal int Volume { get; private set; } = FullVolume;
        internal int Pitch { get; private set; } = Own;

        internal bool AnyChanged => VoiceId != null || Speed != Own || Volume != FullVolume || Pitch != Own;

        internal bool PitchChanged => Pitch != Own;

        internal void Load()
        {
            VoiceId = Read("");
            Speed = m_withSpeed ? ReadPercent("-rate", 0, Own) : Own;
            Volume = ReadPercent("-volume", LeastVolume, FullVolume);
            Pitch = ReadPercent("-pitch", 0, Own);
        }

        internal void SetVoice(string id)
        {
            VoiceId = string.IsNullOrEmpty(id) ? null : id;
            Save("", VoiceId);
        }

        // ---- So many steps up or down: saved, and what to say about it

        internal string ChangeSpeed(int steps)
        {
            int before = Speed;
            Speed = VoiceList.Step(before, steps, 5, 0, 100);
            Save("-rate", Speed, Own);
            return DescribeSpeed(Percent(Speed), steps, Speed == before);
        }

        internal string DescribeSpeed() => DescribeSpeed(Percent(Speed), 0, false);

        // "Speed 325" words per minute on the Mac, "Speed 60 percent" on Windows
        internal static string DescribeSpeed(string speed, int steps, bool asFarAsItGoes) => !asFarAsItGoes ? Text.Get("ACCESSIBILITY_REWRITE_SPEECH_SPEED", "Speed {0}", speed)
            : steps > 0 ? Text.Get("ACCESSIBILITY_REWRITE_SPEECH_FASTEST", "Fastest, {0}", speed)
            : Text.Get("ACCESSIBILITY_REWRITE_SPEECH_SLOWEST", "Slowest, {0}", speed);

        internal string ChangeVolume(int steps)
        {
            int before = Volume;
            Volume = VoiceList.Step(before, steps, 10, LeastVolume, FullVolume);
            Save("-volume", Volume, FullVolume);
            return Volume != before ? DescribeVolume()
                : steps > 0 ? Text.Get("ACCESSIBILITY_REWRITE_SPEECH_LOUDEST", "Loudest, {0}", Percent(Volume))
                : Text.Get("ACCESSIBILITY_REWRITE_SPEECH_QUIETEST", "Quietest, {0}", Percent(Volume));
        }

        internal string DescribeVolume() => Text.Get("ACCESSIBILITY_REWRITE_SPEECH_VOLUME", "Volume {0}", Percent(Volume));

        internal string ChangePitch(int steps)
        {
            int before = Pitch;
            Pitch = VoiceList.Step(before, steps, 10, 0, 100);
            Save("-pitch", Pitch, Own);
            return Pitch != before ? DescribePitch()
                : steps > 0 ? Text.Get("ACCESSIBILITY_REWRITE_SPEECH_HIGHEST", "Highest, {0}", Percent(Pitch))
                : Text.Get("ACCESSIBILITY_REWRITE_SPEECH_LOWEST", "Lowest, {0}", Percent(Pitch));
        }

        internal string DescribePitch() => Text.Get("ACCESSIBILITY_REWRITE_SPEECH_PITCH", "Pitch {0}", Percent(Pitch));

        // Everything but the voice, back to the voice's own
        internal string Reset()
        {
            Speed = Pitch = Own;
            Volume = FullVolume;
            if (m_withSpeed)
            {
                Save("-rate", null);
            }
            Save("-volume", null);
            Save("-pitch", null);
            return Text.Get("ACCESSIBILITY_REWRITE_SPEECH_RESET", "Speed, volume and pitch reset");
        }

        // ---- What both systems say about a voice

        internal static string DescribeDefault(string name) => name == null
            ? Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_DEFAULT_VOICE", "Default voice")
            : Text.Get("ACCESSIBILITY_REWRITE_SPEECH_DEFAULT_VOICE", "Default voice, {0}", name);

        internal static string DescribeFailure(string name) => Text.Get("ACCESSIBILITY_REWRITE_SPEECH_VOICE_FAILED", "{0} doesn't work here, so the voice hasn't changed", name);

        private static string Percent(int value) => Text.Get("ACCESSIBILITY_REWRITE_SPEECH_PERCENT", "{0} percent", value);

        // ---- The files

        private string PathOf(string setting) => Paths.Setting(m_name + setting + ".txt");

        private string Read(string setting)
        {
            try
            {
                var path = PathOf(setting);
                var text = File.Exists(path) ? File.ReadAllText(path).Trim() : "";
                return text.Length > 0 ? text : null;
            }
            catch (Exception e)
            {
                ModLog.Error($"voice settings: couldn't read {m_name}{setting}: {e.Message}");
                return null;
            }
        }

        private int ReadPercent(string setting, int least, int own)
        {
            return int.TryParse(Read(setting), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? Math.Max(least, Math.Min(100, value)) : own;
        }

        private void Save(string setting, int value, int own)
        {
            Save(setting, value == own ? null : value.ToString(CultureInfo.InvariantCulture));
        }

        private void Save(string setting, string value)
        {
            try
            {
                var path = PathOf(setting);
                if (value != null)
                {
                    File.WriteAllText(path, value);
                }
                else if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception e)
            {
                ModLog.Error($"voice settings: couldn't save {m_name}{setting}: {e.Message}");
            }
        }
    }
}
