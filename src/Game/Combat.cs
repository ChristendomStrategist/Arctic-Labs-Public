using System;
using Skyless.Assets.Code.Skyless.Game.PlayerInput;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// Fighting without sight. V locks on: the locomotive keeps turning to face
    /// the selected ship, or else the nearest hostile, while you thrust and fire.
    /// A or D (steering by hand) or V again lets go. Space fires the forward
    /// weapons like the left mouse button, Shift+Space the other weapons like
    /// the right one.
    /// </summary>
    internal static class Combat
    {
        public static Target Locked;
        private static float nextReport, lastReportDist;
        private static AgentController agent;
        private static float lastHull = -1f, nextHitSay;
        private static int hits;
        private static bool inRange;

        /// <summary>Reach of the longer of the fitted guns, or 0 with none.</summary>
        public static float GunRange()
        {
            float r = 0f;
            try
            {
                var p = World.Player;
                if (p == null) return 0f;
                var w1 = p.PrimaryWeapon; var w2 = p.SecondaryWeapon;
                if (w1 != null) r = Mathf.Max(r, w1.MaximumRange);
                if (w2 != null) r = Mathf.Max(r, w2.MaximumRange);
            }
            catch { }
            return r;
        }

        private static float Hull(out float max)
        {
            max = 0f;
            try { if (agent != null) { max = agent.MaxHull; return agent.CurrentHull; } } catch { }
            return -1f;
        }

        public static void Tick()
        {
            if (Locked == null) return;
            if (!World.Flying) { Locked = null; return; }
            float max;
            float hull = Hull(out max);
            if (!Locked.Alive || (lastHull > 0f && hull <= 0f && max > 0f))
            {
                Release(Locked.Name + (lastHull >= 0f && lastHull < max || hull == 0f ? " destroyed. Lock off." : " is gone. Lock off."));
                return;
            }
            Hits(hull, max);
            Trace(hull);
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.D)) { Release("Lock off."); return; }
            if (Time.timeScale <= 0.01f || ScreenManager.Navigating) return;

            var p = World.Player;
            Vector2 to = Locked.Pos - World.Pos;
            Vector2 aim = Lead(to);
            float err = Mathf.DeltaAngle(World.Heading, World.Compass(aim));
            float turnRate = 0f;
            try { var rb = p.ActorRb; if (rb != null) turnRate = -rb.angularVelocity; } catch { }
            float h = Mathf.Clamp(err / 20f - turnRate / 120f, -1f, 1f);
            if (Mathf.Abs(h) > 0.05f) World.Drive(ControlOption.Horizontal, h);

            // Crossing the guns' reach is said at once; otherwise now and then how far and whether they bear.
            float now = Time.realtimeSinceStartup;
            float d = to.magnitude;
            float range = GunRange();
            if (range > 0f)
            {
                bool was = inRange;
                if (!inRange && d < range * 0.97f) inRange = true;
                else if (inRange && d > range * 1.03f) inRange = false;
                if (inRange != was)
                {
                    Speech.Queue(inRange ? "In range" + (Mathf.Abs(err) < 12f ? ", ahead." : ".") : "Out of range.");
                    nextReport = now + 4f;
                    lastReportDist = d;
                    return;
                }
            }
            if (now >= nextReport && Mathf.Abs(d - lastReportDist) > 80f)
            {
                nextReport = now + 4f;
                lastReportDist = d;
                Speech.Queue(Targets.DistanceWord(d) + (Mathf.Abs(err) < 12f ? ", ahead" : "") + (range > 0f && inRange ? ", in range" : ""));
            }
        }

        private static float nextTrace;
        private static int traceShots;

        /// <summary>Dev only: once a second, the geometry of the fight, to judge the aim help by.</summary>
        private static void Trace(float hull)
        {
            if (!DevChannel.DevMode || Time.unscaledTime < nextTrace) return;
            nextTrace = Time.unscaledTime + 1f;
            try
            {
                Vector2 to = Locked.Pos - World.Pos;
                float err = Mathf.DeltaAngle(World.Heading, World.Compass(to));
                Vector2 tv = Vector2.zero;
                try { if (agent != null && agent.ActorRb != null) tv = agent.ActorRb.velocity; } catch { }
                Vector2 mv = Vector2.zero;
                try { mv = World.Player.ActorRb.velocity; } catch { }
                int heat; bool over;
                Flight.HeatState(out heat, out over);
                Log.Write("CMB ", "d=" + (int)to.magnitude + " err=" + (int)err + " my=" + (int)mv.magnitude + " their=" + (int)tv.magnitude
                    + " hull=" + hull + " shots=" + (World.ShotsFired - traceShots) + " heat=" + heat + (over ? " OVER" : ""));
                traceShots = World.ShotsFired;
            }
            catch { }
        }

        /// <summary>
        /// Where to point so a shell meets the target: its position plus its motion
        /// (relative to the locomotive) over the shell's flight time. A sighted player leads by eye.
        /// </summary>
        private static Vector2 Lead(Vector2 to)
        {
            try
            {
                var p = World.Player;
                var w = p.PrimaryWeapon ?? p.SecondaryWeapon;
                float speed = w != null ? w.Speed : 0f;
                if (speed <= 1f || agent == null || agent.ActorRb == null) return to;
                Vector2 rel = agent.ActorRb.velocity - p.ActorRb.velocity;
                Vector2 aim = to;
                for (int i = 0; i < 3; i++) aim = to + rel * (aim.magnitude / speed);
                return aim;
            }
            catch { return to; }
        }

        /// <summary>Shots that land, gathered so a volley is one line: "Hit, 52 of 70".</summary>
        private static void Hits(float hull, float max)
        {
            if (hull < 0f) return;
            if (lastHull >= 0f && hull < lastHull - 0.01f) hits++;
            lastHull = hull;
            if (hits > 0 && Time.unscaledTime >= nextHitSay)
            {
                nextHitSay = Time.unscaledTime + 1.5f;
                Speech.Queue((hits > 1 ? hits + " hits, " : "Hit, ") + Mathf.CeilToInt(hull) + " of " + Mathf.CeilToInt(max));
                hits = 0;
            }
        }

        /// <summary>Space and Shift+Space: hold to fire. Called only while flying with no menu up.</summary>
        private static float nextNoGun;

        public static void Fire()
        {
            if (!Input.GetKey(KeyCode.Space)) { saidTooHot = false; return; }
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            var p = World.Player;
            if (p == null) return;
            bool primary = !shift;
            if ((primary ? p.PrimaryWeapon : p.SecondaryWeapon) == null)
            {
                if (Time.unscaledTime >= nextNoGun) { nextNoGun = Time.unscaledTime + 3f; Speech.Say(primary ? "No forward weapon fitted." : "No second weapon fitted."); }
                return;
            }
            World.Fire(primary);
            // Once per hold: after that the gun simply fires as fast as the heat allows.
            if (World.TooHot && !saidTooHot) { saidTooHot = true; Speech.Say("Holding fire, too hot."); }
        }

        private static bool saidTooHot;

        public static void Toggle(Target selected)
        {
            if (Locked != null) { Release("Lock off."); return; }
            Target t = selected != null && selected.Kind == Kind.Ship && selected.Alive ? selected : null;
            if (t == null)
            {
                var ships = Targets.Gather(Kind.Ship);
                foreach (var s in ships) if (s.Hostile) { t = s; break; }
                if (t == null && ships.Count > 0) t = ships[0];
            }
            if (t == null) { Speech.Say("No ships in sight to lock on to."); return; }
            if (Autopilot.Active) Autopilot.Stop(null);
            Locked = t;
            agent = t.Source != null ? t.Source.TryCast<AgentController>() : null;
            float max;
            lastHull = Hull(out max);
            hits = 0;
            float range = GunRange();
            inRange = range > 0f && (t.Pos - World.Pos).magnitude < range;
            lastReportDist = (t.Pos - World.Pos).magnitude;
            nextReport = Time.realtimeSinceStartup + 4f;
            string health = lastHull >= 0f && max > 0f && lastHull < max ? ", hull " + Mathf.CeilToInt(lastHull) + " of " + Mathf.CeilToInt(max) : "";
            Speech.Say("Locked on " + Targets.Describe(t, true) + health + (inRange ? ", in range." : range > 0f ? ", out of range." : "."));
        }

        private static void Release(string why)
        {
            Locked = null;
            agent = null;
            lastHull = -1f;
            hits = 0;
            if (why != null) Speech.Say(why);
        }
    }
}
