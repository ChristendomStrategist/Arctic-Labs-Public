using System.Collections.Generic;
using Skyless.Assets.Code.Skyless.Game.PlayerInput;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// Dev only ("blind 90"): flies by the steering sounds alone, the way a
    /// player would, to check that they are enough. It knows nothing of the
    /// sky: it hears which side the tone is on, the chime and the rumble, acts
    /// on each a quarter of a second late, and has keys, not a stick: full turn
    /// or none, thrust, brake or neither.
    /// </summary>
    internal static class BlindPilot
    {
        private const float Reaction = 0.25f;

        private static float until, nextTrace, started, rockUntil, hullAt;
        private static int turn, rockTurn;
        private static float thrust, shootUntil;
        private static float heardAt, heardRockAt;

        private struct Cue { public float At, Off; public bool On, Rock; public int Side; }
        private static readonly Queue<Cue> ears = new Queue<Cue>();    // heard, not yet acted on

        public static bool Thrusting { get { return until > 0f && thrust > 0f; } }

        public static void Start(string arg)
        {
            float s;
            if (!float.TryParse(arg, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out s)) s = 60f;
            started = Time.realtimeSinceStartup;
            until = s <= 0f ? 0f : started + s;
            turn = rockTurn = 0;
            thrust = 0f;
            rockUntil = 0f;
            ears.Clear();
            heardAt = heardRockAt = started;
            hullAt = Hull();
            Log.Write("CMD ", "blind pilot for " + s + " s");
        }

        private static float Hull() { try { return Announcer.Hud.Hull; } catch { return 0f; } }

        public static void Tick()
        {
            if (until <= 0f) return;
            float now = Time.realtimeSinceStartup;
            var p = World.Player;
            if (now - started < 0.6f) return;       // the guide is still taking up the new target
            if (p == null || !World.Flying || now >= until || Guide.Arrived)
            {
                float speed0 = World.Velocity.magnitude;
                if (p != null && World.Flying && Guide.Arrived && speed0 > 8f && now < until)
                {
                    // "Dock, R" or "reached": brake to a stop.
                    float fwd = Vector2.Dot(World.Velocity, World.Forward(p.transform));
                    thrust = 0f;
                    World.Drive(ControlOption.Vertical, fwd > 0f ? -1f : 1f);
                    return;
                }
                Log.Write("CMD ", "blind pilot done after " + (now - started).ToString("0") + " s: " + (Guide.Arrived ? "ARRIVED" : "not there") + ", hull lost " + (hullAt - Hull()).ToString("0") + " | " + Guide.Trace());
                until = 0f;
                thrust = 0f;
                return;
            }
            if (ScreenManager.Navigating || Time.timeScale <= 0.01f) return;

            if (Guide.CueAt > heardAt) { heardAt = Guide.CueAt; ears.Enqueue(new Cue { At = now, Off = Guide.CueOff, On = Guide.CueOnCourse }); }
            if (Guide.RockCueAt > heardRockAt) { heardRockAt = Guide.RockCueAt; ears.Enqueue(new Cue { At = now, Rock = true, Side = Guide.RockSide }); }
            while (ears.Count > 0 && now - ears.Peek().At >= Reaction)
            {
                var c = ears.Dequeue();
                if (c.Rock) { rockUntil = now + 0.6f; rockTurn = c.Side; continue; }
                turn = c.On ? 0 : c.Off < 0f ? -1 : 1;
                thrust = c.On || Mathf.Abs(c.Off) < 35f ? 1f : 0f;
            }
            // Nothing heard for a while: at rest and silent. Nudge the nose, as anyone would.
            if (now - Mathf.Max(heardAt, heardRockAt) > 3f) { turn = 1; thrust = 0f; }
            bool rock = now < rockUntil;
            int h = rock && rockTurn != 0 ? rockTurn : turn;
            float v = rock ? -1f : thrust;
            float speed = World.Velocity.magnitude;
            // "Wreckage ahead. Brake and shoot it."
            if (Guide.ShootCue || now < shootUntil)
            {
                if (Guide.ShootCue) shootUntil = now + 4f;
                h = turn;
                v = speed > 15f ? -1f : 0f;
                if (World.Gun != null && turn == 0) World.Fire(World.Gun.Value);
            }
            // "280, brake": slow from there on.
            if (Guide.BrakeCueAt > started && now - Guide.BrakeCueAt > Reaction && now - Guide.BrakeCueAt < 12f && speed > 35f) v = speed > 55f ? -1f : 0f;
            // "Back up, 120".
            if (Guide.BackUp) { h = 0; v = -1f; World.Drive(ControlOption.Vertical, -1f); }
            if (h != 0) World.Drive(ControlOption.Horizontal, h);
            if (v != 0f && !Guide.BackUp && !(v < 0f && speed < 15f)) World.Drive(ControlOption.Vertical, v);

            if (now >= nextTrace)
            {
                nextTrace = now + 1f;
                Log.Write("PILT", "turn=" + h + " thrust=" + v + (rock ? " ROCK" : "") + " | " + Guide.Trace());
            }
        }
    }
}
