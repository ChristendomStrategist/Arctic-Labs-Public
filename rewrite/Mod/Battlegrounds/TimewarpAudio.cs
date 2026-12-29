using System;
using System.Collections.Generic;
using UnityEngine;

namespace HearthstoneAccess
{
    // Correlate the game's sound sources with the two independent Duos shops. A purchase
    // can lead to another choice. Only EndShopChoice means that side has finished.
    internal sealed class TimewarpAudio
    {
        private static TimewarpAudio s_trace;
        private readonly Dictionary<int, (AudioSource Source, int Clip, int Start)> m_playing =
            new Dictionary<int, (AudioSource, int, int)>();
        private object m_local;
        private object m_partner;
        private float m_until;
        private float m_sampleAt = float.PositiveInfinity;
        private float m_secondSampleAt;
        private int m_starts;
        private int m_limit = 160;
        private int m_hover;

        internal static void Register()
        {
            Hooks.Before("bgm-timewarp-load", (i, a) => Shop(i, (bool)a[4], "load"));
            Hooks.Before("bgm-timewarp-pick", (i, a) => Shop(i, (bool)a[1], "pick"));
            Hooks.After("bgm-timewarp-end", (i, a, r) => Current?.Closed(i));
            Hooks.Before("bgm-timewarp-voice", (i, a) =>
            {
                if (Current != null)
                {
                    bool closing = (Notification.SpeechBubbleDirection)a[1] == Notification.SpeechBubbleDirection.None;
                    ModLog.Detail(closing ? "Timewarp closing voice requested" : "Timewarp guide voice requested");
                }
            });

            // PlayImpl returns the actual source, or null for a refused request. FinishSource
            // handles both natural completion and explicit stops, before the source is recycled.
            Hooks.Postfix("bgm-audio-play", (i, a, result) => Current?.Started(result as AudioSource));
            Hooks.Prefix("bgm-audio-finish", (i, a) =>
            {
                Current?.Finished(a[0] as AudioSource);
                return false;
            });
        }

        internal static void Reset()
        {
            if (s_trace == null) return;
            s_trace = null;
            ModLog.Detail("Timewarp trace ended");
        }

        private static TimewarpAudio Current
        {
            get
            {
                if (s_trace != null && (!ModLog.DebugLogging || !(Ui.CurrentScreen is BattlegroundsPlay)
                    || Time.realtimeSinceStartup >= s_trace.m_until))
                {
                    Reset();
                }
                return s_trace;
            }
        }

        private static void Shop(object shop, bool partner, string action)
        {
            if (!ModLog.DebugLogging || !(Ui.CurrentScreen is BattlegroundsPlay)
                || GameMgr.Get()?.IsBattlegroundDuoGame() != true) return;

            var trace = Current ?? (s_trace = new TimewarpAudio());
            if (partner) trace.m_partner = shop;
            else trace.m_local = shop;
            trace.m_sampleAt = float.PositiveInfinity;
            trace.m_until = Time.realtimeSinceStartup + 180f; // Safety limit if an end event is missing.
            ModLog.Detail("Timewarp " + (partner ? "partner " : "local ") + action);
        }

        private void Closed(object shop)
        {
            bool partner = ReferenceEquals(shop, m_partner);
            if (partner) m_partner = null;
            else if (ReferenceEquals(shop, m_local)) m_local = null;
            else return;

            bool both = m_local == null && m_partner == null;
            if (both)
            {
                m_limit = 256; // Reserve room for the late sounds even after a busy shop.
                float now = Time.realtimeSinceStartup;
                m_until = now + 60f;
                m_sampleAt = now + 2f;
                m_secondSampleAt = now + 20f;
            }
            ModLog.Detail("Timewarp " + (partner ? "partner" : "local") + " closed" +
                (both ? ", watching for late sounds" : ", other shop still open"));
        }

        // A looping clip can continue without a new play call. Recheck only the sources
        // already observed, two and twenty seconds after the last shop closes.
        internal static void Frame()
        {
            var trace = Current;
            if (trace == null || Time.realtimeSinceStartup < trace.m_sampleAt) return;
            trace.m_sampleAt = trace.m_secondSampleAt;
            trace.m_secondSampleAt = float.PositiveInfinity;
            Hooks.Guard("Timewarp sound sample", trace.Sample);
        }

        private void Sample()
        {
            int count = 0;
            foreach (var entry in m_playing.Values)
            {
                var source = entry.Source;
                if (source == null || !source.isPlaying || source.clip == null || source.clip.GetInstanceID() != entry.Clip) continue;
                ModLog.Detail($"Timewarp still playing {entry.Start} at ms={(int)(source.time * 1000)}");
                count++;
            }
            ModLog.Detail($"Timewarp active sources after close={count}");
        }

        internal static void Hover(Card card)
        {
            var trace = Current;
            if (trace == null) return;
            var entity = card == null ? null : card.GetEntity();
            int hovered = entity != null && (entity.HasTag(GAME_TAG.BACON_TIMEWARPED)
                || entity.GetEntityDef()?.HasTag(GAME_TAG.BACON_TIMEWARPED) == true) ? card.GetInstanceID() : 0;
            if (hovered == trace.m_hover) return;
            trace.m_hover = hovered;
            ModLog.Detail(hovered == 0 ? "Timewarp hover left" : "Timewarp hover " + entity.GetZone());
        }

        private void Started(AudioSource source)
        {
            if (source == null) return;
            int id = source.GetInstanceID();
            var clip = source.clip;
            m_playing.Remove(id); // Reusing a source can replace a clip without a finish.
            // Bound the log on a busy board even if a broken effect starts once per frame.
            if (m_starts >= m_limit || clip == null) return;
            m_playing[id] = (source, clip.GetInstanceID(), ++m_starts);
            ModLog.Detail($"Timewarp play {m_starts} source={id} clip={ClipLabel(clip)} loop={source.loop} ms={(int)(clip.length * 1000)}");
            if (m_starts == m_limit) ModLog.Detail("Timewarp sound limit reached");
        }

        private void Finished(AudioSource source)
        {
            if (source == null || m_playing.Count == 0) return;
            int id = source.GetInstanceID();
            if (!m_playing.TryGetValue(id, out var entry)) return;
            m_playing.Remove(id);
            ModLog.Detail($"Timewarp finish {entry.Start} source={id}");
        }

        // Only game asset identifiers. Never include hierarchy names, asset paths or voice text.
        private static string ClipLabel(AudioClip clip)
        {
            string name = clip.name;
            if (!string.IsNullOrEmpty(name) && name.Length <= 96 &&
                (name.StartsWith("FX_", StringComparison.OrdinalIgnoreCase) ||
                 name.StartsWith("SFX_", StringComparison.OrdinalIgnoreCase) ||
                 name.StartsWith("VO_", StringComparison.OrdinalIgnoreCase) ||
                 name.StartsWith("UI_", StringComparison.OrdinalIgnoreCase) ||
                 name.StartsWith("Bacon_", StringComparison.OrdinalIgnoreCase) ||
                 name.StartsWith("BG_", StringComparison.OrdinalIgnoreCase)))
            {
                foreach (char c in name)
                {
                    if (!(c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '_' || c == '-'))
                        return "#" + clip.GetInstanceID();
                }
                return name;
            }
            return "#" + clip.GetInstanceID();
        }
    }
}
