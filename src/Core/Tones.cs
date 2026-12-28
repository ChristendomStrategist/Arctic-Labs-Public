using System;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// The steering sounds, made here from sums of sine waves so no sound files
    /// ship with the mod. They play through the game's own audio output but past
    /// its mixer, so the music slider does not touch them; their volume is the
    /// mod's own setting.
    /// </summary>
    internal static class Tones
    {
        private const int Rate = 44100;

        private static AudioSource steer, danger;
        private static AudioClip tick, chime, rumble;
        private static bool failed;

        /// <summary>Sounds played since the start, and the last one, for the log.</summary>
        public static int Played;
        public static string LastPlayed = "";

        private static bool Ready()
        {
            if (failed) return false;
            try { if (steer != null && danger != null && tick != null) return true; } catch { }
            try
            {
                var go = new GameObject("DarkestSkies tones");
                go.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.Object.DontDestroyOnLoad(go);
                steer = Source(go);
                danger = Source(go);
                // A soft tick while the target is off to a side: its pitch and side are set as it plays.
                tick = Clip("tick", 0.075f, t => Mathf.Sin(6.2832f * 740f * t) + 0.3f * Mathf.Sin(6.2832f * 1480f * t), 0.004f, 28f);
                // Two notes together, a fifth apart, when the nose is on course.
                chime = Clip("chime", 0.16f, t => 0.7f * Mathf.Sin(6.2832f * 988f * t) + 0.6f * Mathf.Sin(6.2832f * 1482f * t), 0.004f, 16f);
                // Low and rough for rock ahead, with enough overtones for small speakers.
                rumble = Clip("rumble", 0.12f, t =>
                {
                    float s = 0f;
                    for (int k = 1; k <= 7; k++) s += Mathf.Sin(6.2832f * 130f * k * t) / k;
                    return s * (0.6f + 0.4f * Mathf.Sin(6.2832f * 45f * t));
                }, 0.004f, 10f);
                Log.Info("steering tones ready");
                return true;
            }
            catch (Exception e)
            {
                failed = true;
                Log.Error("steering tones", e);
                return false;
            }
        }

        private static AudioSource Source(GameObject go)
        {
            var s = go.AddComponent(Il2CppType.Of<AudioSource>()).TryCast<AudioSource>();
            s.playOnAwake = false;
            s.loop = false;
            s.spatialBlend = 0f;
            s.priority = 0;
            s.bypassEffects = true;
            s.bypassListenerEffects = true;
            s.bypassReverbZones = true;
            return s;
        }

        /// <summary>A mono clip of wave(t) with a short attack and an exponential fall, scaled to full level.</summary>
        private static AudioClip Clip(string name, float seconds, Func<float, float> wave, float attack, float fall)
        {
            int n = (int)(seconds * Rate);
            var data = new float[n];
            float peak = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Min(1f, t / attack) * Mathf.Exp(-fall * t) * Mathf.Min(1f, (seconds - t) / 0.005f);
                data[i] = wave(t) * env;
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            for (int i = 0; i < n; i++) data[i] = data[i] / peak * 0.9f;
            var c = AudioClip.Create("DarkestSkies " + name, n, 1, Rate, false);
            c.hideFlags = HideFlags.HideAndDontSave;
            c.SetData(data, 0);
            return c;
        }

        private static void Play(AudioSource s, AudioClip c, float pan, float pitch, float level, string what)
        {
            s.Stop();
            s.clip = c;
            s.panStereo = Mathf.Clamp(pan, -1f, 1f);
            s.pitch = pitch;
            s.volume = Mathf.Clamp01(level * Settings.ToneVolume.Value);
            s.Play();
            Played++;
            LastPlayed = what + " pan=" + pan.ToString("0.00") + " pitch=" + pitch.ToString("0.00");
        }

        /// <summary>
        /// The steering tick for a target this many degrees to the right (left when
        /// negative): on that side, and lower the farther round it is.
        /// </summary>
        public static void Tick(float off)
        {
            if (!Ready()) return;
            float a = Mathf.Abs(off);
            float pan = Mathf.Sign(off) * Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(a / 60f));
            Play(steer, tick, pan, Mathf.Pow(2f, -a / 150f), 0.8f, "tick");
        }

        /// <summary>
        /// Dev check without listening: plays each sound ten times and logs how strongly its own
        /// note comes out of the game's finished mix in either ear, against the moment before it.
        /// </summary>
        public static void Check()
        {
            float at = 0f;
            for (int i = 0; i < 10; i++)
            {
                Measure(ref at, "tick 10 right", () => Tick(10f), 740f * Mathf.Pow(2f, -10f / 150f));
                Measure(ref at, "tick 45 left", () => Tick(-45f), 740f * Mathf.Pow(2f, -45f / 150f));
                Measure(ref at, "tick 90 right", () => Tick(90f), 740f * Mathf.Pow(2f, -90f / 150f));
                Measure(ref at, "tick 170 left", () => Tick(-170f), 740f * Mathf.Pow(2f, -170f / 150f));
                Measure(ref at, "chime", Chime, 988f);
                Measure(ref at, "rock left", () => Rock(-0.6f), 130f);
            }
        }

        private static void Measure(ref float at, string what, Action play, float note)
        {
            Later.After(at, () =>
            {
                float l0 = Note(0, note), r0 = Note(1, note);
                float t0 = Time.realtimeSinceStartup;
                play();
                float l = 0f, r = 0f, first = -1f;
                Action look = null;
                look = () =>
                {
                    float t = Time.realtimeSinceStartup - t0, a = Note(0, note), b = Note(1, note);
                    l = Mathf.Max(l, a); r = Mathf.Max(r, b);
                    if (first < 0f && Mathf.Max(a, b) > 0.05f) first = t;
                    if (t < 0.3f) { Later.Run(look); return; }
                    Log.Write("CMD ", "tonecheck " + what + ": left " + l.ToString("0.000") + " right " + r.ToString("0.000")
                        + ", before " + l0.ToString("0.000") + " " + r0.ToString("0.000") + ", heard after " + (first * 1000f).ToString("0") + " ms");
                };
                Later.Run(look);
            }, "tonecheck");
            at += 0.45f;
        }

        /// <summary>How loud one note is in the mix of an ear (Goertzel).</summary>
        private static float Note(int ear, float hz)
        {
            var buf = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<float>(1024);
            AudioListener.GetOutputData(buf, ear);
            float w = 6.2832f * hz / AudioSettings.outputSampleRate, c = 2f * Mathf.Cos(w), s1 = 0f, s2 = 0f;
            for (int i = 0; i < buf.Length; i++) { float s0 = buf[i] + c * s1 - s2; s2 = s1; s1 = s0; }
            return 2f * Mathf.Sqrt(Mathf.Max(0f, s1 * s1 + s2 * s2 - c * s1 * s2)) / buf.Length;
        }

        /// <summary>On course.</summary>
        public static void Chime() { if (Ready()) Play(steer, chime, 0f, 1f, 0.6f, "chime"); }

        /// <summary>Rock in the way, on the side it lies.</summary>
        public static void Rock(float pan) { if (Ready()) Play(danger, rumble, pan, 1f, 1f, "rock"); }
    }
}
