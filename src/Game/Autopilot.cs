using System;
using System.Collections.Generic;
using Skyless.Assets.Code.Skyless.Art.Interactions;
using Skyless.Assets.Code.Skyless.Game.Enums;
using Skyless.Assets.Code.Skyless.Game.PlayerInput;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// Flies the locomotive to a scanner target by feeding the game the same
    /// turn and thrust values the movement keys would. Follows a planned route
    /// around rock and stations, slows on approach, lines up with a port's dock
    /// slot and stops inside it, where the game offers to dock. Any movement
    /// key takes control back.
    /// </summary>
    internal static class Autopilot
    {
        public static Target Goal;
        /// <summary>What the player picked, when the way there is shut and the autopilot flies somewhere else first; else null.</summary>
        public static Target Asked;
        public static bool Active { get { return Goal != null; } }
        public static List<Vector2> Route { get { return route; } }

        private enum Phase { Route, Slot, Stopping, Shoot }

        private static Phase phase;
        private static Docks.Slot slot;
        private static List<Vector2> route = new List<Vector2>();
        private static int routeIdx;
        private static float lastSpoken, lastSpokenDist;
        private static float stuckCheckAt, recoverUntil, nextReplan, stopStarted, nextTrace;
        private static Vector2 stuckFrom;
        private static int recoverSide = 1, stuckCount;

        // A breakable barrier across the route (DestructableTerrain): the autopilot faces it and fires.
        private static Collider2D barrier;
        private static float shootStarted;
        private static readonly HashSet<IntPtr> unbreakable = new HashSet<IntPtr>();

        // No headway: the route left to fly has not shrunk for a long while.
        private static float bestLeft, bestLeftAt, lastTick;

        private const float MinTurn = 0.5f;

        private static readonly KeyCode[] ManualKeys = { KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D, KeyCode.Q, KeyCode.E };

        public static void Engage(Target t) { Engage(t, null); }

        private static void Engage(Target t, string words)
        {
            if (t == null) { Speech.Say("Nothing selected. Page Down picks a target."); return; }
            if (!World.Flying)
            {
                Speech.Say(World.Docking == DockingState.Docked ? Flight.DockedWords + " Then End." : World.Loading ? "Still loading." : "You cannot fly right now.");
                return;
            }
            Combat.Locked = null;
            if (words == null) Asked = null;
            Goal = t;
            slot = Docks.For(t);
            phase = Phase.Route;
            stuckCount = 0;
            barrier = null;
            float now = Time.realtimeSinceStartup;
            bestLeft = float.MaxValue;
            bestLeftAt = now;
            lastTick = now;
            float d = (t.Pos - World.Pos).magnitude;
            lastSpoken = now;
            lastSpokenDist = d;
            stuckCheckAt = now + 4f;
            stuckFrom = World.Pos;
            recoverUntil = 0;
            Replan();
            if (route.Count == 0 && t.Kind != Kind.Ship)
            {
                // Nothing found: only a short hop is worth trying blind.
                if (Pathing.Failure != null || d > 1200f)
                {
                    float far = 0f;
                    var first = words == null && Pathing.Failure != null ? Detour.Find(World.Pos, out far) : null;
                    if (first != null)
                    {
                        Asked = t;
                        Engage(first, Detour.Words(t, first, far, "Flying"));
                        return;
                    }
                    Goal = null;
                    slot = null;
                    Speech.Say("No route to " + t.Name + ". " + (Pathing.Failure ?? "The way may be shut by rock."));
                    Log.Info("autopilot refused: " + t.Name + " d=" + d.ToString("0") + " " + (Pathing.Failure ?? "no route"));
                    return;
                }
                Speech.Say("No clear route found; flying straight to " + t.Name + ", " + Targets.DistanceWord(d) + ".");
            }
            else
                Speech.Say(words ?? "Autopilot to " + t.Name + ", " + Targets.DistanceWord(d) + ".");
            Log.Info("autopilot engaged: " + t.Name + " d=" + d.ToString("0") + (slot != null ? " slot center=" + slot.Center + " axis=" + slot.Axis + " half=" + slot.HalfLength.ToString("0") : ""));
        }

        public static void Stop(string why)
        {
            if (Goal == null) return;
            Log.Info("autopilot stopped: " + why);
            Goal = null;
            Asked = null;
            slot = null;
            if (!string.IsNullOrEmpty(why)) Speech.Say(why);
        }

        private static float hiddenSince, lastReplanAt;

        private static void Replan()
        {
            lastReplanAt = Time.realtimeSinceStartup;
            routeIdx = 0;
            nextReplan = Time.realtimeSinceStartup + 20f;
            if (Goal == null || Goal.Kind == Kind.Ship) { route = new List<Vector2>(); return; }
            Vector2 to = slot != null ? Docks.Entry(slot, World.Pos) : Goal.Pos;
            route = Pathing.Plan(World.Pos, to, true);
        }

        public static void Tick()
        {
            if (Goal == null) return;
            var p = World.Player;
            if (p == null) { Stop(null); return; }
            if (World.Docking != DockingState.Undocked) { Stop(null); return; }
            foreach (var k in ManualKeys)
                if (Input.GetKeyDown(k)) { Stop("Autopilot off."); return; }
            if (Time.timeScale <= 0.01f) return;               // paused
            if (ScreenManager.Navigating) return;               // a menu is over the sky
            if (Goal.Kind == Kind.Ship && !Goal.Alive) { Stop(Goal.Name + " is gone. Autopilot off."); return; }

            float now = Time.realtimeSinceStartup;
            // Time spent paused or in a story does not count against headway.
            if (now - lastTick > 0.5f) { bestLeftAt += now - lastTick; shootStarted += now - lastTick; }
            lastTick = now;
            Vector2 me = World.Pos;
            Vector2 vel = World.Velocity;
            float speed = vel.magnitude;
            float heading = World.Heading;
            float goalDist = (Goal.Pos - me).magnitude;

            // --- where to steer, and how fast ---
            Vector2 steerAt;
            float want;
            if (phase == Phase.Stopping)
            {
                // Braking is reverse thrust: brake only while still going forward, push gently if drifting back.
                float fwd = Vector2.Dot(vel, World.Forward(p.transform));
                if (speed > 6f && now - stopStarted < 6f)
                {
                    if (fwd > 3f) World.Drive(ControlOption.Vertical, fwd > 25f ? -1f : -0.5f);
                    else if (fwd < -3f) World.Drive(ControlOption.Vertical, fwd < -25f ? 1f : 0.5f);
                    return;
                }
                string prompt = Announcer.PromptText();
                Stop("Arrived at " + Goal.Name + "." + (prompt != null ? " " + prompt : ""));
                return;
            }
            if (phase == Phase.Shoot) { ShootTick(p, me, speed, heading, now); return; }
            if (phase == Phase.Slot)
            {
                // Straight down the slot, slowly, to its middle.
                steerAt = slot.Center;
                float d = (slot.Center - me).magnitude;
                want = Mathf.Clamp(d * 0.4f, 12f, 45f);
                if (Docks.Inside(slot, me) && (d < slot.HalfLength * 0.5f || Announcer.PromptText() != null)) { BeginStop(now); return; }
                if (d < 15f) { BeginStop(now); return; }
            }
            else
            {
                if (slot != null && routeIdx >= route.Count && ((Docks.Entry(slot, me) - me).magnitude < 70f || Docks.Inside(slot, me)))
                {
                    phase = Phase.Slot;
                    Log.Info("autopilot: entering the dock slot");
                    return;
                }
                if (slot == null && goalDist < ArriveRadius(Goal)) { BeginStop(now); return; }
                // A wreck or sign is reached when the game offers to interact with it.
                if (slot == null && Goal.Kind != Kind.Ship && goalDist < 500f && Announcer.PromptText() != null) { BeginStop(now); return; }
                if (slot == null && routeIdx >= route.Count && route.Count > 0 && goalDist < 300f) { BeginStop(now); return; }
                if (route.Count == 0 && Pathing.Failure != null && Goal.Kind != Kind.Ship)
                {
                    Stop("Autopilot off. No route to " + Goal.Name + ". " + Pathing.Failure);
                    return;
                }
                if (now >= nextReplan && routeIdx < route.Count) Replan();
                steerAt = SteerPoint(me, slot != null ? Docks.Entry(slot, me) : Goal.Pos);
                // Pushed off the route: the next point is behind rock. Plan again from here.
                if (Obstacles.Clear(me, steerAt, 16f)) hiddenSince = 0f;
                else if (hiddenSince == 0f) hiddenSince = now;
                else if (now - hiddenSince > 1.5f && now - lastReplanAt > 4f)
                {
                    hiddenSince = 0f;
                    Log.Info("autopilot: route point hidden; replanning");
                    Replan();
                    steerAt = SteerPoint(me, slot != null ? Docks.Entry(slot, me) : Goal.Pos);
                }
                float left = RouteLeft(me, steerAt);
                want = Mathf.Clamp(left * 0.45f, slot != null ? 30f : 25f, 400f);
                // Ease off for a sharp bend at the next route point.
                if (routeIdx + 1 < route.Count)
                {
                    float bend = Vector2.Angle(route[routeIdx] - me, route[routeIdx + 1] - route[routeIdx]);
                    float toPt = (route[routeIdx] - me).magnitude;
                    if (bend > 50f && toPt < 250f) want = Mathf.Min(want, 55f);
                }
            }

            // Aim so the velocity, not just the nose, points at the steer point: cancel sideways drift.
            Vector2 toSteer = steerAt - me;
            float steerDist = toSteer.magnitude;
            Vector2 dir = toSteer / Mathf.Max(steerDist, 0.01f);
            Vector2 side = vel - dir * Vector2.Dot(vel, dir);
            Vector2 aim = dir * Mathf.Max(want, 40f) - side * 1.2f;
            // Drift correction never points more than 35 degrees off the way to go.
            float off = Vector2.SignedAngle(dir, aim);
            if (Mathf.Abs(off) > 35f) aim = Quaternion.Euler(0f, 0f, Mathf.Sign(off) * 35f) * dir;
            float bearing = World.Compass(aim);
            if (phase == Phase.Slot) bearing = World.Compass(dir);

            // Last-moment safety: something solid right ahead that the route missed.
            bool blocked = false;
            float look = Mathf.Min(steerDist, Mathf.Clamp(speed * 2.5f, 120f, 350f));
            if (now < recoverUntil) bearing = heading + 90f * recoverSide;
            else if (phase != Phase.Slot)
            {
                float hit = Obstacles.Hit(me, Dir(bearing), look, CastRadius(speed));
                if (hit >= 0f && hit < 300f && Breakable(Obstacles.LastHit))
                {
                    BeginShoot(Obstacles.LastHit, now);
                    return;
                }
                if (hit >= 0f)
                {
                    blocked = true;
                    float alt = ClearBearing(me, bearing, look, CastRadius(speed));
                    if (!float.IsNaN(alt)) bearing = alt;
                    if (hit < 220f) want = Mathf.Min(want, hit < 100f ? 25f : 45f);
                }
            }

            // Turn: proportional to the error, damped by the turn already under way.
            float err = Mathf.DeltaAngle(heading, bearing);
            float turnRate = 0f;
            try { var rb = p.ActorRb; if (rb != null) turnRate = -rb.angularVelocity; } catch { }
            float h = Mathf.Clamp(err / 25f - turnRate / 120f, -1f, 1f);
            // The game does not turn at all for less than about 0.4: a small error would stand for the
            // whole leg and carry the locomotive off its line.
            if (Mathf.Abs(err) > 3f && Mathf.Abs(turnRate) < 4f && Mathf.Abs(h) < MinTurn) h = Mathf.Sign(err) * MinTurn;
            if (Mathf.Abs(h) > 0.05f) World.Drive(ControlOption.Horizontal, h);

            // Thrust when roughly facing the right way; brake when too fast or facing away.
            float along = Vector2.Dot(vel, dir);
            float v = 0f;
            // On a short hop there is no room to swing round while already moving: turn first, then go.
            bool hop = goalDist < 450f && routeIdx + 1 >= route.Count;
            float tolerance = phase == Phase.Slot ? 25f : hop ? 18f : 55f;
            if (Mathf.Abs(err) < tolerance && along < want - 4f) v = 1f;
            else if (along > want + 15f || (Mathf.Abs(err) > 100f && speed > 25f)) v = -1f;
            if (now < recoverUntil) v = -1f;
            if (v != 0f) World.Drive(ControlOption.Vertical, v);

            Unstick(me, now);
            if (Goal == null) return;
            if (phase == Phase.Route)
            {
                float leftNow = RouteLeft(me, steerAt);
                if (leftNow < bestLeft - 150f) { bestLeft = leftNow; bestLeftAt = now; }
                else if (now - bestLeftAt > 45f) { Stop("Autopilot is making no headway. Take the controls."); return; }
            }
            Progress(goalDist, now);

            if (DevChannel.DevMode && now >= nextTrace)
            {
                nextTrace = now + 0.5f;
                Log.Write("AP  ", phase + " wp=" + routeIdx + "/" + route.Count + " goal=" + goalDist.ToString("0") + " steer=" + steerDist.ToString("0") + " brg=" + Mathf.Repeat(bearing, 360f).ToString("0")
                    + " hd=" + heading.ToString("0") + " err=" + err.ToString("0") + " h=" + h.ToString("0.00") + " v=" + v + " spd=" + speed.ToString("0") + " want=" + want.ToString("0")
                    + (blocked ? " BLOCKED by " + (Obstacles.LastHit != null ? Obstacles.LastHit.name : "?") : "") + (now < recoverUntil ? " RECOVER" : ""));
            }
        }

        private static bool Breakable(Collider2D c)
        {
            if (c == null || unbreakable.Contains(c.Pointer) || World.Gun == null) return false;
            try { return U.InParent<DestructableTerrain>(c) != null; } catch { return false; }
        }

        private static void BeginShoot(Collider2D c, float now)
        {
            phase = Phase.Shoot;
            barrier = c;
            shootStarted = now;
            wedgedSince = freeUntil = 0f;
            freeWay = -1f;
            Speech.Queue("Barrier ahead. Firing to clear it.");
            Log.Info("autopilot: shooting " + Ui.Path(c.transform));
        }

        private static float wedgedSince, freeUntil, freeWay;

        /// <summary>Hold still, face the barrier, fire until it breaks (or give up after a while).</summary>
        private static void ShootTick(PlayerController p, Vector2 me, float speed, float heading, float now)
        {
            bool gone;
            try { gone = barrier == null || !barrier.enabled || !barrier.gameObject.activeInHierarchy; } catch { gone = true; }
            if (gone)
            {
                Speech.Queue("Barrier cleared.");
                Log.Info("autopilot: barrier cleared");
                barrier = null;
                phase = Phase.Route;
                bestLeftAt = now;
                Replan();
                return;
            }
            if (now - shootStarted > 30f)
            {
                unbreakable.Add(barrier.Pointer);
                barrier = null;
                Stop("The barrier will not break. Autopilot off; take the controls.");
                return;
            }
            Vector2 at = barrier.ClosestPoint(me);
            Vector2 to = at - me;
            float err = Mathf.DeltaAngle(heading, World.Compass(to));
            float turnRate = 0f;
            try { var rb = p.ActorRb; if (rb != null) turnRate = -rb.angularVelocity; } catch { }
            float h = Mathf.Clamp(err / 25f - turnRate / 120f, -1f, 1f);
            if (Mathf.Abs(h) > 0.05f) World.Drive(ControlOption.Horizontal, h);
            float dist = to.magnitude;
            float v = 0f, fwd = Vector2.Dot(World.Velocity, World.Forward(p.transform));
            // Run into the wreckage at an angle, the locomotive cannot turn to face it: back off a
            // little first (or push on, if there is rock behind as well).
            if (Mathf.Abs(err) < 10f || speed > 5f || Mathf.Abs(turnRate) > 4f) wedgedSince = 0f;
            else if (wedgedSince == 0f) wedgedSince = now;
            else if (now - wedgedSince > 0.8f)
            {
                wedgedSince = 0f;
                freeUntil = now + 1.2f;
                Log.Info("autopilot: wedged against the barrier; " + (freeWay < 0f ? "backing off" : "pushing on"));
            }
            if (now < freeUntil) { v = freeWay; if (freeUntil - now < 0.05f) { freeUntil = 0f; freeWay = -freeWay; } }
            else if (fwd > 12f) v = -1f;
            else if (fwd < -12f) v = 1f;
            else if (dist > 260f && Mathf.Abs(err) < 20f) v = 1f;
            if (v != 0f) World.Drive(ControlOption.Vertical, v);
            var gun = World.Gun;
            if (gun == null) { phase = Phase.Route; Replan(); return; }
            if (Mathf.Abs(err) < 10f) World.Fire(gun.Value);
            if (DevChannel.DevMode && now >= nextTrace)
            {
                nextTrace = now + 0.5f;
                Log.Write("AP  ", "Shoot " + barrier.name + " d=" + dist.ToString("0") + " err=" + err.ToString("0") + " spd=" + speed.ToString("0"));
            }
        }

        private static void BeginStop(float now)
        {
            phase = Phase.Stopping;
            stopStarted = now;
        }

        /// <summary>
        /// The next route point. The route is already pulled straight, so points
        /// are followed in order; a corner is cut only once close to it and the
        /// point after is in clear view.
        /// </summary>
        private static Vector2 SteerPoint(Vector2 me, Vector2 end)
        {
            while (routeIdx < route.Count && (route[routeIdx] - me).magnitude < 70f) routeIdx++;
            if (routeIdx + 1 < route.Count && (route[routeIdx] - me).magnitude < 250f && Obstacles.Clear(me, route[routeIdx + 1], 38f)) routeIdx++;
            return routeIdx < route.Count ? route[routeIdx] : end;
        }

        private static float RouteLeft(Vector2 me, Vector2 steerAt)
        {
            float d = (steerAt - me).magnitude;
            for (int i = routeIdx; i + 1 < route.Count; i++) d += (route[i + 1] - route[i]).magnitude;
            return d;
        }

        private static void Unstick(Vector2 me, float now)
        {
            if (now < stuckCheckAt) return;
            float moved = (me - stuckFrom).magnitude;
            if (moved < 25f && now >= recoverUntil && phase == Phase.Route)
            {
                stuckCount++;
                recoverSide = -recoverSide;
                recoverUntil = now + 1.5f;
                Log.Info("autopilot stuck; backing off");
                if (stuckCount >= 5) { Stop("Autopilot is stuck. Take the controls."); return; }
                Replan();
            }
            stuckFrom = me;
            stuckCheckAt = now + 4f;
        }

        private static void Progress(float dist, float now)
        {
            if (now - lastSpoken > 15f || lastSpokenDist - dist > 1000f)
            {
                lastSpoken = now;
                lastSpokenDist = dist;
                Speech.Queue(Goal.Name + ", " + Targets.DistanceWord(dist));
            }
        }

        public static float ArriveRadius(Target t)
        {
            switch (t.Kind)
            {
                case Kind.Discovery: return 90f;
                case Kind.Ship: return 300f;
                case Kind.Port: return 120f;
                default: return 250f;
            }
        }

        public static Vector2 Dir(float bearing)
        {
            float r = bearing * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(r), Mathf.Cos(r));
        }

        private static int avoidSide;
        private static float avoidUntil;

        /// <summary>The bearing nearest the wanted one whose way is clear, keeping to one side for a moment.</summary>
        /// <summary>The locomotive is about 25 wide: slow, it threads asteroid fields; fast, it keeps a wider berth.</summary>
        private static float CastRadius(float speed) { return Mathf.Lerp(17f, 30f, Mathf.Clamp01(speed / 120f)); }

        private static float ClearBearing(Vector2 from, float bearing, float dist, float radius)
        {
            float now = Time.realtimeSinceStartup;
            int first = now < avoidUntil && avoidSide != 0 ? avoidSide : 0;
            for (int step = 1; step <= 7; step++)
            {
                float off = step * 20f;
                int[] sides = first != 0 ? new[] { first, -first } : new[] { 1, -1 };
                foreach (int s in sides)
                {
                    float b = bearing + off * s;
                    if (Obstacles.Hit(from, Dir(b), dist, radius) < 0f)
                    {
                        avoidSide = s;
                        avoidUntil = now + 2f;
                        return b;
                    }
                }
            }
            return float.NaN;
        }
    }

    /// <summary>What counts as something to fly around: solid, not a trigger, not the locomotive, not another ship.</summary>
    internal static class Obstacles
    {
        private static int mask = -1;

        /// <summary>
        /// Rock and station pieces sit on Default and Unlit; cables on Cable.
        /// Sky-writing colliders (OnScreenTextColliders), ships, the locomotive
        /// and agent-only blockers are left out.
        /// </summary>
        public static int Mask
        {
            get
            {
                if (mask == -1)
                {
                    mask = 0;
                    foreach (var n in new[] { "Default", "Unlit", "Cable" })
                    {
                        int l = LayerMask.NameToLayer(n);
                        if (l >= 0) mask |= 1 << l;
                    }
                }
                return mask;
            }
        }

        public static Collider2D LastHit;
        public static Vector2 LastPoint;

        /// <summary>Part of the locomotive itself.</summary>
        public static bool IsSelf(Collider2D c)
        {
            var p = World.Player;
            return p != null && c != null && (c.transform == p.transform || c.transform.IsChildOf(p.transform));
        }

        /// <summary>Distance to the first solid thing along the path, or -1.</summary>
        public static float Hit(Vector2 from, Vector2 dir, float dist, float radius)
        {
            bool touching;
            float best = Cast(from, dir, dist, radius, -1f, out touching);
            // Rock beside the locomotive already lies within the radius, and a cast that starts in it
            // says nothing about it: the way straight through it would pass for open sky. Look again
            // with less berth until it starts clear of everything.
            for (float r = radius * 0.6f; touching && r > 1.5f; r *= 0.6f)
                best = Cast(from, dir, dist, r, best, out touching);
            return best;
        }

        /// <summary>One cast; best is the nearest hit of the casts before it, or -1. touching: something already overlaps the start.</summary>
        private static float Cast(Vector2 from, Vector2 dir, float dist, float radius, float best, out bool touching)
        {
            touching = false;
            var p = World.Player;
            Transform me = p != null ? p.transform : null;
            var hits = Physics2D.CircleCastAll(from, radius, dir, dist, Mask);
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                var c = h.collider;
                if (c == null || c.isTrigger) continue;
                if (me != null && (c.transform == me || c.transform.IsChildOf(me))) continue;
                if (h.distance <= 0f) { touching = true; continue; }
                if (best < 0f || h.distance < best) { best = h.distance; LastHit = c; LastPoint = h.point; }
            }
            return best;
        }

        public static bool Clear(Vector2 from, Vector2 to, float radius)
        {
            Vector2 d = to - from;
            float len = d.magnitude;
            if (len < 1f) return true;
            return Hit(from, d / len, len, radius) < 0f;
        }
    }
}
