using System;
using System.IO;
using HearthstoneAccess.Core;
using UnityEngine;

namespace HearthstoneAccess
{
    // Hearthstone Access's sound cues, from Accessibility/Sounds: a minion in Bob's Tavern that would make a pair or a
    // triple (or your teammate's), and the Duos pings
    internal sealed class SoundCue
    {
        internal static readonly SoundCue BATTLEGROUNDS_HOVER_PAIR_CANDIDATE = new SoundCue("BATTLEGROUNDS_HOVER_PAIR_CANDIDATE.wav");
        internal static readonly SoundCue BATTLEGROUNDS_HOVER_TRIPLE_CANDIDATE = new SoundCue("BATTLEGROUNDS_HOVER_TRIPLE_CANDIDATE.wav");
        internal static readonly SoundCue BATTLEGROUNDS_HOVER_TEAMMATES_PAIR_CANDIDATE = new SoundCue("BATTLEGROUNDS_HOVER_TEAMMATES_PAIR_CANDIDATE.wav");
        internal static readonly SoundCue BATTLEGROUNDS_HOVER_TEAMMATES_TRIPLE_CANDIDATE = new SoundCue("BATTLEGROUNDS_HOVER_TEAMMATES_TRIPLE_CANDIDATE.wav");
        internal static readonly SoundCue BATTLEGROUNDS_DUOS_PING_CHECK = new SoundCue("BATTLEGROUNDS_DUOS_PING_CHECK.wav");
        internal static readonly SoundCue BATTLEGROUNDS_DUOS_PING_CROSS = new SoundCue("BATTLEGROUNDS_DUOS_PING_CROSS.wav");
        internal static readonly SoundCue BATTLEGROUNDS_DUOS_PING_WARP = new SoundCue("BATTLEGROUNDS_DUOS_PING_WARP.wav");
        internal static readonly SoundCue BATTLEGROUNDS_DUOS_PING_QUESTION = new SoundCue("BATTLEGROUNDS_DUOS_PING_QUESTION.wav");

        internal static readonly SoundCue[] All =
        {
            BATTLEGROUNDS_HOVER_PAIR_CANDIDATE, BATTLEGROUNDS_HOVER_TRIPLE_CANDIDATE,
            BATTLEGROUNDS_HOVER_TEAMMATES_PAIR_CANDIDATE, BATTLEGROUNDS_HOVER_TEAMMATES_TRIPLE_CANDIDATE,
            BATTLEGROUNDS_DUOS_PING_CHECK, BATTLEGROUNDS_DUOS_PING_CROSS, BATTLEGROUNDS_DUOS_PING_WARP, BATTLEGROUNDS_DUOS_PING_QUESTION,
        };

        internal readonly string FileName;
        internal AudioClip Clip;

        private SoundCue(string fileName)
        {
            FileName = fileName;
        }
    }

    internal sealed class Sounds : MonoBehaviour
    {
        private static Sounds s_instance;
        private AudioSource m_source;

        private void Awake()
        {
            s_instance = this;
            m_source = gameObject.AddComponent<AudioSource>();
            LoadAll();
            AudioSettings.OnAudioConfigurationChanged += OnAudioConfigurationChanged;
        }

        private void OnDestroy()
        {
            AudioSettings.OnAudioConfigurationChanged -= OnAudioConfigurationChanged;
        }

        internal static void Play(SoundCue cue)
        {
            if (s_instance == null || cue == null)
            {
                return;
            }
            ModLog.Detail("sound: " + cue.FileName);
            if (cue.Clip == null)
            {
                Load(cue);
            }
            if (cue.Clip != null)
            {
                s_instance.m_source.PlayOneShot(cue.Clip);
            }
        }

        // Unity drops clips made by a program when the sound output changes (headphones plugged in, say)
        private void OnAudioConfigurationChanged(bool deviceChanged)
        {
            LoadAll();
        }

        private static void LoadAll()
        {
            int loaded = 0;
            foreach (var cue in SoundCue.All)
            {
                Load(cue);
                if (cue.Clip != null)
                {
                    loaded++;
                }
            }
            ModLog.Debug($"sounds: {loaded} of {SoundCue.All.Length} loaded");
        }

        private static void Load(SoundCue cue)
        {
            try
            {
                var wav = WavFile.Load(Path.Combine(Path.Combine(Paths.Accessibility, "Sounds"), cue.FileName));
                var clip = AudioClip.Create(cue.FileName, wav.Samples.Length / wav.Channels, wav.Channels, wav.SampleRate, false);
                // Called by reflection: the reference libraries can't pick between SetData(float[]) and the
                // ReadOnlySpan overload
                typeof(AudioClip).GetMethod("SetData", new[] { typeof(float[]), typeof(int) }).Invoke(clip, new object[] { wav.Samples, 0 });
                cue.Clip = clip;
            }
            catch (Exception e)
            {
                ModLog.Error($"sounds: couldn't load {cue.FileName}: {e}");
            }
        }
    }
}
