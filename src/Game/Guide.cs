using System;
using System.Collections.Generic;
using Skyless.Assets.Code.Skyless.Art.Interactions;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// Steering feedback while the player flies by hand: what a sighted player
    /// reads off the screen all the time, which way the target lies and when
    /// the nose is on it. A tone sits on the side to turn to and becomes a
    /// chime on course; short spoken updates say how many degrees are left to
    /// turn and how far it is. Both lead round rock along a planned way, and a
    /// rumble warns of rock in the path. With no target selected, the compass
    /// points are said as the nose passes them. Silent on autopilot, at rest
    /// and in menus.
    /// </summary>
    internal static class Guide
    {
        /// <summary>
        /// A turn runs on after the key is let go: the nose swings on by the turn
        /// rate times this many seconds, 30 degrees after a one-second turn
        /// (measured). Everything here is judged by where the nose will come to
        /// rest, not by where it is, or letting go "on course" would always overshoot.
        /// </summary>
        private const float RunOn = 0.41f;

        /// <summary>The moment a player needs to let go of the key after hearing the chime.</summary>
        private const float Reaction = 0.2f;

        /// <summary>Where the nose comes to rest if the key is let go now, and how fast that is moving (0 once it is let go).</summary>
        private static float rest, restRate, restMark, restMarkAt;

        private static void Settle(float heading, float rate, float now)
        {
            rest = heading + rate * RunOn;
            float dt = now - restMarkAt;
            if (dt > 0.5f) restRate = 0f;
            else if (dt < 0.08f) return;
            else restRate = Mathf.DeltaAngle(restMark, rest) / dt;
            restMark = rest;
            restMarkAt = now;
        }

        // --- the way to the target ---
        private static Target target;           // steered to
        private static Target asked;            // selected by the player; the same, unless the way there is shut
        private static IntPtr targetKey;        // the selected one's
        private static bool shut;               // no open way and nowhere to go first: nothing to steer by
        private static float checkedAt, doneSince;
        private static Docks.Slot slot;
        private static readonly List<Vector2> None = new List<Vector2>();
        private static List<Vector2> way = None;
        private static int at;                  // the point of the way steered for now
        private static bool lined;              // in line with the dock: steer for its middle, not its open end
        private static bool inside;             // in the dock's slot
        private static bool arrived, noWay;
        private static float nextLook, plannedAt, hiddenSince;

        // --- what was said last ---
        private const int Unsaid = 9999;
        private static int saidTurn = Unsaid;
        private static float saidAt, saidLeft;
        private static bool turned, saidRound;
        private static bool dockNews;           // just came in line with the dock, not said yet
        private static bool saidBrake;
        /// <summary>When "brake" was last said, for the test pilot.</summary>
        public static float BrakeCueAt;
        private static int saidPoint = -1;
        private static float steadySince, activeUntil, hereSince;

        // --- tone ---
        private static bool onCourse;
        private static float nextTone;

        // --- what the player was last told, for the test pilot and the log ---
        public static float CueOff;
        public static bool CueOnCourse;
        public static float CueAt;
        public static int RockSide;             // the clear side of the last rock warning: -1 left, 1 right, 0 neither
        public static float RockCueAt;
        public static bool Arrived { get { return arrived; } }

        public static void Tick()
        {
            float now = Time.realtimeSinceStartup;
            bool flying = World.Flying && !ScreenManager.Navigating && !TextEntry.Active && Time.timeScale > 0.01f;
            HeldKeys.Want(flying);
            Vector2 me = World.Pos, vel = World.Velocity;
            // The map of rock is made ahead of time, in port too, so neither this nor the autopilot has to wait for it later.
            if (World.Player == null || World.Loading) hereSince = 0f;
            else
            {
                if (hereSince == 0f) hereSince = now;
                SceneGrid.Step(rough ? 8.0 : 3.0);      // quicker while the player is waiting for the way
                if (now - hereSince > 2f) SceneGrid.Warm(me, now);
            }
            if (!flying) { doneSince = 0f; Rest(); return; }
            if (Autopilot.Active) { Rest(); return; }

            float speed = vel.magnitude, rate = World.TurnRate;
            Settle(World.Heading, rate, now);
            if (speed > 8f || Mathf.Abs(rate) > 8f) activeUntil = now + 2f;
            bool active = now < activeUntil;

            var t = Combat.Locked == null ? Flight.Selected : null;
            if (t != null && t.T != null && !t.Alive) t = null;
            if (t == null) target = asked = null;
            else if (target == null || targetKey != t.Key) Take(t);
            else if (target != asked && now - checkedAt > 1f)
            {
                checkedAt = now;
                // The wreck has been searched, or a gun is fitted: on to what was picked. It counts as
                // searched from the moment its story opens, so wait until that has been played and closed.
                if (!Detour.Done(target)) doneSince = 0f;
                else if (doneSince == 0f) doneSince = now;
                else if (now - doneSince > 2.5f)
                {
                    doneSince = 0f;
                    if (World.Gun != null) Speech.Queue("Steering to " + t.Name + " again. Your gun can clear the wreckage.");
                    Take(t);
                }
            }

            if (target != null) Look(me, now);
            Rocks(me, vel, speed, now);
            if (Combat.Locked != null || !active) return;
            if (rough)
            {
                // Which way is not known yet. A guess would lead into the rock, or away from the only way there is.
                if (!saidFinding && now - roughSince > 1f) { saidFinding = true; Speech.Queue("Finding the way."); }
                return;
            }
            if (target != null && !shut) Steer(me, now);
            else Compass(now);
        }

        /// <summary>Leaving the sky for a menu screen or another region.</summary>
        public static void Leave()
        {
            HeldKeys.Want(false);
            SceneGrid.Cancel();
            hereSince = 0f;
            target = asked = null;
            Rest();
        }

        /// <summary>Not steering by hand now: the next time starts with a fresh report.</summary>
        private static void Rest()
        {
            saidTurn = Unsaid;
            saidPoint = -1;
            turned = false;
            activeUntil = 0f;
            barrier = null;
            stuckSince = 0f;
            rockHeard = false;
        }

        private static void Take(Target t)
        {
            asked = t;
            targetKey = t.Key;
            SteerTo(t);
        }

        private static void SteerTo(Target t)
        {
            target = t;
            shut = false;
            slot = Docks.For(t);
            way = None;
            at = 0;
            lined = inside = arrived = noWay = saidRound = saidBrake = dockNews = false;
            nextLook = plannedAt = hiddenSince = 0f;
            rough = false;
            saidTurn = Unsaid;
            nextTone = 0f;
            // Picked at rest: the tone points to it for a moment, then waits for the locomotive to move.
            activeUntil = Mathf.Max(activeUntil, Time.realtimeSinceStartup + 3f);
        }

        // --- the way ---

        /// <summary>Four times a second: where to steer for next, and whether the target is reached.</summary>
        private static void Look(Vector2 me, float now)
        {
            if (now < nextLook) return;
            nextLook = now + 0.25f;

            if (target.Kind == Kind.Ship) { way = new List<Vector2> { target.Pos }; at = 0; return; }
            float straight = (target.Pos - me).magnitude;
            Reached(me, straight);
            if (arrived) return;

            if (slot != null)
            {
                Vector2 c = slot.Center - me;
                float tilt = Vector2.Angle(c, slot.Axis);
                if (tilt > 90f) tilt = 180f - tilt;
                inside = Docks.Inside(slot, me);
                bool was = lined;
                if (Obstacles.Clear(me, Final(me), 12f)) finalClear = now;
                // Once lined up it stays so through a wobble: being sent all the way back to the start
                // of the approach for one costs far more than steering it out.
                if (was)
                {
                    float u = Mathf.Abs(Vector2.Dot(c, slot.Axis)), w = (c - slot.Axis * Vector2.Dot(c, slot.Axis)).magnitude;
                    lined = inside || (u < slot.HalfLength + 700f && w < Mathf.Max(90f, u * 0.75f) && now - finalClear < 1.5f);
                }
                else lined = inside || (c.magnitude < slot.HalfLength + 600f && tilt < 20f && Obstacles.Clear(me, slot.Center, 12f));
                if (lined && !was) { saidTurn = Unsaid; dockNews = true; Log.Info("guide: in line with the dock, " + c.magnitude.ToString("0") + " out"); }
                if (lined) { way = new List<Vector2> { slot.Center }; at = 0; hiddenSince = 0f; rough = false; return; }
                if (was) way = None;
            }

            bool hidden = hiddenSince > 0f && now - hiddenSince > 1.2f;
            bool plan = way.Count == 0 || now - plannedAt > 40f || (hidden && now - plannedAt > 3f) || (noWay && now - plannedAt > 6f);
            Vector2 end = way.Count > 0 && !plan ? way[way.Count - 1] : slot != null ? Docks.Entry(slot, me) : target.Pos;
            float gap = (end - me).magnitude;
            if (gap < 1500f && Obstacles.Clear(me, end, 18f))
            {
                if (way.Count - at > 1) saidTurn = Unsaid;
                way = new List<Vector2> { end };
                at = 0;
                plannedAt = now;
                noWay = rough = false;
            }
            else if (plan)
            {
                if (SceneGrid.Prepare(me, end))
                {
                    plannedAt = now;
                    hiddenSince = 0f;
                    rough = false;
                    var r = Pathing.Plan(me, end, true);
                    bool first = !noWay;
                    noWay = r.Count == 0;
                    at = 0;
                    if (!noWay)
                    {
                        way = r;
                        saidTurn = Unsaid;
                        if (shut) { shut = false; Speech.Queue("There is an open way to " + target.Name + " now."); }
                    }
                    else
                    {
                        way = new List<Vector2> { target.Pos };
                        string why = Pathing.Failure;
                        float far = 0f;
                        var wreck = target == asked && why != null ? Detour.Find(me, out far) : null;
                        if (wreck != null)
                        {
                            Speech.Queue(Detour.Words(asked, wreck, far, "Steering"));
                            SteerTo(wreck);
                            return;
                        }
                        // A tone that points at a wall only leads into it: better none.
                        shut = true;
                        if (first) Speech.Queue("No open way to " + target.Name + ". " + (why ?? "Rock shuts it off.") + " No steering until there is one.");
                    }
                }
                else if (way.Count == 0)
                {
                    // Still being worked out.
                    if (!rough) { rough = true; roughSince = now; saidFinding = false; }
                }
            }
            if (rough) return;

            int from = at;
            while (at + 1 < way.Count && ((way[at] - me).magnitude < 80f || Obstacles.Clear(me, way[at + 1], 38f))) at++;
            if (at != from) { saidTurn = Unsaid; hiddenSince = 0f; }
            if (noWay || Obstacles.Clear(me, way[at], 12f)) hiddenSince = 0f;
            else if (hiddenSince == 0f) hiddenSince = now;
        }

        private static bool rough;              // the way is still being worked out
        private static bool saidFinding;
        private static float roughSince;

        private static void Reached(Vector2 me, float straight)
        {
            float near = Autopilot.ArriveRadius(target);
            bool prompt = straight < 500f && Announcer.PromptText() != null;
            if (arrived)
            {
                if (prompt || straight < near * 1.6f) return;
                arrived = false;
                saidTurn = Unsaid;
                return;
            }
            // A dock is reached when the game offers to dock: in its slot and facing along it.
            if (!prompt && (slot != null || straight > near)) return;
            arrived = true;
            Log.Info("guide: reached " + target.Name + (prompt ? ", prompt up" : ""));
            if (!prompt) Speech.Queue(target.Name + " reached.");
        }

        private static float finalClear;

        /// <summary>
        /// On the final approach: a point on the dock's centre line a little way on, so drift to the
        /// side is steered out early instead of ending against the dock's arm.
        /// </summary>
        private static Vector2 Final(Vector2 me)
        {
            float u = Vector2.Dot(me - slot.Center, slot.Axis), a = Mathf.Abs(u);
            return slot.Center + slot.Axis * (u < 0f ? -1f : 1f) * (a - Mathf.Clamp(a * 0.5f, 100f, 260f));
        }

        /// <summary>Just past the dock with the nose still along it: backing up is far quicker than going round.</summary>
        public static bool BackUp { get; private set; }

        private static bool Overshot(Vector2 me)
        {
            if (slot == null || !lined || inside || arrived) return false;
            Vector2 c = slot.Center - me;
            float u = Vector2.Dot(c, slot.Axis);
            if (Mathf.Abs(u) > slot.HalfLength + 250f || (c - slot.Axis * u).magnitude > 60f) return false;
            return Vector2.Angle(World.Forward(World.Player.transform), slot.Axis * -Mathf.Sign(u)) < 35f;
        }

        /// <summary>The point to turn the nose to.</summary>
        private static Vector2 Aim(Vector2 me)
        {
            if (inside && slot != null)
            {
                // In the dock: along it, whichever way the nose is nearer to already.
                Vector2 nose = World.Forward(World.Player.transform);
                return me + slot.Axis * (Vector2.Dot(nose, slot.Axis) >= 0f ? 100f : -100f);
            }
            if (target.Kind == Kind.Ship) return target.Pos;
            if (lined && slot != null) return Final(me);
            return at < way.Count ? way[at] : target.Pos;
        }

        /// <summary>Distance left along the way.</summary>
        private static float Left(Vector2 me)
        {
            if (at >= way.Count) return (target.Pos - me).magnitude;
            float d = (way[at] - me).magnitude;
            for (int i = at; i + 1 < way.Count; i++) d += (way[i + 1] - way[i]).magnitude;
            if (slot != null && !lined) d += (slot.Center - way[way.Count - 1]).magnitude;
            return d;
        }

        // --- steering ---

        private static void Steer(Vector2 me, float now)
        {
            BackUp = Overshot(me);
            if (arrived) return;
            float bearing = World.Compass(Aim(me) - me);
            bool turning = Mathf.Abs(restRate) > 12f;
            float off = Mathf.DeltaAngle(rest + (turning ? restRate * Reaction : 0f), bearing);
            // Nearly behind, keep to the side already being turned to.
            if (Mathf.Abs(off) > 165f && CueAt > now - 1f && Mathf.Sign(off) != Mathf.Sign(CueOff)) off = Mathf.Sign(CueOff) * 180f;
            if (turning) steadySince = 0f;
            else if (steadySince == 0f) steadySince = now;
            Tone(off, turning, now);
            float left = Left(me);
            if (!BackUp) { Words(off, left, turning, now); return; }
            if (!Settings.SteeringSpeech.Value || now - saidAt < (saidBack ? 2.5f : 0.3f)) return;
            if (Speech.Brief("Back up, " + Targets.DistanceWord(left))) { saidBack = true; Said(Unsaid, left, now); }
        }

        private static bool saidBack;

        private static void Tone(float off, bool turning, float now)
        {
            bool was = onCourse;
            // Between the arms of a dock a few degrees matter.
            onCourse = Mathf.Abs(off) < (lined ? (onCourse ? 8f : 5f) : onCourse ? 12f : 7f);
            if (onCourse != was) nextTone = 0f;     // the change is heard at once
            if (now < nextTone) return;
            CueOff = off;
            CueOnCourse = onCourse;
            CueAt = now;
            // Quick while turning, when each tick is news; slower the longer nothing changes.
            float still = steadySince == 0f ? 0f : now - steadySince;
            nextTone = now + (onCourse ? (still < 1f ? 0.8f : 2f) : turning ? 0.16f : Mathf.Lerp(0.35f, 1.2f, still / 8f));
            if (!Settings.SteeringTone.Value) return;
            if (onCourse) Tones.Chime(); else Tones.Tick(off);
        }

        /// <summary>Degrees to turn, to the nearest ten; 0 is on course.</summary>
        private static int Turn(float off)
        {
            float a = Mathf.Abs(off);
            if (a < (saidTurn == 0 ? 12f : 8f) - (lined ? 3f : 0f)) return 0;
            return (int)Mathf.Sign(off) * Mathf.Max(10, Mathf.RoundToInt(a / 10f) * 10);
        }

        private static string TurnWords(int n)
        {
            if (n == 0) return "ahead";
            if (Math.Abs(n) >= 170) return "behind";
            return (n < 0 ? "left " : "right ") + Math.Abs(n);
        }

        private static void Words(float off, float left, bool turning, float now)
        {
            if (!Settings.SteeringSpeech.Value) return;
            saidBack = false;
            int n = Turn(off);
            float since = now - saidAt;
            // Thrust let go at full speed carries the locomotive some 250 on: the word to brake comes while there is room.
            float speed = World.Velocity.magnitude;
            // Slowed down, or still too fast three seconds on: it can be said again.
            if (left > 700f || speed < 50f || now - BrakeCueAt > 3f) saidBrake = false;
            if (!saidBrake && target.Kind != Kind.Ship && speed > 60f && left < speed * 2.6f && Mathf.Abs(off) < 60f)
            {
                if (Speech.Brief(Targets.DistanceWord(left) + ", brake"))
                {
                    saidBrake = true;
                    BrakeCueAt = now;
                    saidAt = now;
                    saidLeft = left;
                    return;
                }
            }
            bool fresh = saidTurn == Unsaid;
            int change = fresh ? 360 : Mathf.RoundToInt(Mathf.Abs(Mathf.DeltaAngle(saidTurn, n)));
            if (turning)
            {
                turned = true;
                if (since >= 0.5f && (change >= 30 || (n == 0 && saidTurn != 0)) && Speech.Brief(TurnWords(n))) Said(n, left, now);
                return;
            }
            // At rest the scanner has just said where it is; speech starts with the first move.
            if (now - steadySince < 0.15f || (World.Velocity.sqrMagnitude < 64f && !turned)) return;
            string far = Targets.DistanceWord(left);
            if (fresh || turned)
            {
                // The turn is over, or the way ahead has changed: the whole picture.
                if (!fresh && n == saidTurn && since < 2f) { turned = false; return; }
                bool round = way.Count - at > 1 && !saidRound;
                string s = (dockNews && !inside ? "Dock, " : "") + TurnWords(n) + ", " + far + (round ? ", round rock" : "");
                if (!Speech.Brief(s)) return;
                if (round) saidRound = true;
                dockNews = false;
                turned = false;
                Said(n, left, now);
                return;
            }
            float step = left > 1000f ? 500f : left > 300f ? 200f : 100f;
            if (since >= 3f && (change >= 20 || (n != 0 && saidTurn == 0 && Mathf.Abs(off) > 14f)))
            {
                if (Speech.Brief(TurnWords(n))) { saidTurn = n; saidAt = now; }
            }
            else if (since >= 3f && saidLeft - left >= step)
            {
                if (Speech.Brief(far + ", " + TurnWords(n))) Said(n, left, now);
            }
            else if (since >= 3f && left - saidLeft >= 300f)
            {
                if (Speech.Brief("Farther, " + far + ", " + TurnWords(n))) Said(n, left, now);
            }
        }

        private static void Said(int n, float left, float now) { saidTurn = n; saidLeft = left; saidAt = now; }

        /// <summary>For the Home key: "steer left 40, round rock"; null when there is nothing to steer.</summary>
        public static string Toward(Target t)
        {
            if (t == null || target == null || targetKey != t.Key || Autopilot.Active || !World.Flying) return null;
            if (shut) return "No open way to it";
            string first = target == asked ? "" : "Shut off by wreckage, so first the " + target.Name.ToLowerInvariant() + ", " + Targets.DistanceWord(Left(World.Pos)) + ". ";
            if (rough) return "Finding the way";
            if (arrived) return first.Length > 0 ? first + "It is here" : null;
            Vector2 me = World.Pos;
            int n = Turn(Mathf.DeltaAngle(rest, World.Compass(Aim(me) - me)));
            if (Overshot(me)) return "Back up";
            return first + (n == 0 ? "On course" : Math.Abs(n) >= 170 ? "Turn round" : "Turn " + TurnWords(n)) + (way.Count - at > 1 ? ", round rock" : "");
        }

        /// <summary>Nothing selected: the compass points as the nose passes them.</summary>
        private static void Compass(float now)
        {
            if (!Settings.SteeringSpeech.Value) return;
            float h = Mathf.Repeat(rest, 360f);
            if (saidPoint >= 0 && Mathf.Abs(Mathf.DeltaAngle(saidPoint * 45f, h)) < 28f) return;
            int p = Mathf.RoundToInt(h / 45f) % 8;
            // The heading at the start of the flight is nobody's news.
            if (saidPoint < 0) { saidPoint = p; return; }
            if (now - saidAt < 0.4f || !Speech.Brief(Targets.CompassWord(p * 45f))) return;
            saidPoint = p;
            saidAt = now;
        }

        // --- rock ---

        private static float nextCast, nextRumble, rockSaidAt, clearSince, stuckSince, stuckSaidAt;
        private static bool rockHeard;
        private static float rockIn = -1f;      // seconds to impact, or -1
        private static bool rockIsBarrier;
        private static Collider2D barrier;      // wreckage the way leads through, until it is shot down

        /// <summary>The last warning was of wreckage the fitted gun can clear.</summary>
        public static bool ShootCue { get { return rockIsBarrier && rockIn >= 0f && World.Gun != null; } }

        private static void Rocks(Vector2 me, Vector2 vel, float speed, float now)
        {
            if (!Settings.RockWarnings.Value) return;
            Stuck(me, speed, now);
            Cleared();
            if (now >= nextCast)
            {
                nextCast = now + 0.1f;
                rockIn = -1f;
                // Coming in to a dock has its walls close by on purpose.
                if (speed > 20f && !(target != null && lined))
                {
                    float hit = Obstacles.Hit(me, vel / speed, Mathf.Clamp(speed * 2f, 80f, 420f), 15f);
                    if (hit >= 0f)
                    {
                        rockIn = hit / speed;
                        // The thing flown to is often solid itself.
                        if (target != null && target.Kind != Kind.Ship && (Obstacles.LastPoint - target.Pos).magnitude < 130f) rockIn = Mathf.Max(rockIn, 0.8f);
                        rockIsBarrier = false;
                        try { rockIsBarrier = U.InParent<DestructableTerrain>(Obstacles.LastHit) != null; } catch { }
                        if (rockIsBarrier && World.Gun != null) { barrier = Obstacles.LastHit; RockSide = 0; }
                        else RockSide = ClearSide(me, World.Compass(vel), Mathf.Clamp(speed * 1.6f, 100f, 300f));
                    }
                }
            }
            if (rockIn < 0f)
            {
                if (clearSince == 0f) clearSince = now;
                if (now - clearSince > 1.5f) rockHeard = false;
                return;
            }
            clearSince = 0f;
            if (now >= nextRumble)
            {
                nextRumble = now + Mathf.Clamp(rockIn * 0.3f, 0.14f, 0.6f);
                RockCueAt = now;
                Tones.Rock(-0.6f * RockSide);
            }
            if ((!rockHeard || now - rockSaidAt > 4f) && rockIn < 1.6f)
            {
                string s = rockIsBarrier && World.Gun != null ? "Wreckage ahead. Brake and shoot it."
                    : (rockIsBarrier ? "Wreckage" : "Rock") + " ahead, " + (RockSide < 0 ? "turn left" : RockSide > 0 ? "turn right" : "brake");
                if (!Speech.Brief(s))
                {
                    if (rockIn > 1f) return;    // a moment left: let the other line finish
                    Speech.Say(s);
                }
                rockHeard = true;
                rockSaidAt = now;
                saidAt = now;
            }
        }

        /// <summary>Wreckage in the way has been shot to pieces: worth knowing, since nothing else says so.</summary>
        private static void Cleared()
        {
            if (ReferenceEquals(barrier, null)) return;
            bool gone;
            try { gone = barrier == null || !barrier.enabled || !barrier.gameObject.activeInHierarchy; } catch { gone = true; }
            if (!gone) return;
            barrier = null;
            rockHeard = false;
            if (!Autopilot.Active) Speech.Queue("Wreckage cleared.");
        }

        /// <summary>Which way off the course is open soonest: -1 left, 1 right, 0 when neither is.</summary>
        private static int ClearSide(Vector2 me, float course, float dist)
        {
            // With a way round worked out, the warning must never argue with the steering sound:
            // turn the way it leads, or brake when the nose is already on it and only drift is left.
            if (target != null && !noWay)
            {
                Vector2 to = Aim(me) - me;
                float aim = World.Compass(to);
                if (Obstacles.Hit(me, Autopilot.Dir(aim), Mathf.Min(dist, to.magnitude), 12f) < 0f)
                {
                    float turn = Mathf.DeltaAngle(World.Heading, aim);
                    return Mathf.Abs(turn) < 12f ? 0 : turn < 0f ? -1 : 1;
                }
            }
            for (float a = 20f; a <= 100f; a += 20f)
            {
                bool l = Obstacles.Hit(me, Autopilot.Dir(course - a), dist, 18f) < 0f;
                bool r = Obstacles.Hit(me, Autopilot.Dir(course + a), dist, 18f) < 0f;
                if (l && r)
                {
                    if (target == null) return -1;
                    return Mathf.DeltaAngle(course, World.Compass(Aim(me) - me)) < 0f ? -1 : 1;
                }
                if (l) return -1;
                if (r) return 1;
            }
            return 0;
        }

        /// <summary>Thrust on and going nowhere: up against something. Says where it is.</summary>
        private static void Stuck(Vector2 me, float speed, float now)
        {
            if (!World.Thrusting || speed > 8f) { stuckSince = 0f; return; }
            if (stuckSince == 0f) { stuckSince = now; return; }
            if (now - stuckSince < 1.2f || now - stuckSaidAt < 5f) return;
            // Rock behind is not what holds a locomotive that is trying to go forward.
            bool any = false;
            float bestD = 60f, side = float.NaN;
            foreach (var c in Physics2D.OverlapCircleAll(me, 60f, Obstacles.Mask))
            {
                if (c == null || c.isTrigger || Obstacles.IsSelf(c)) continue;
                any = true;
                Vector2 to = c.ClosestPoint(me) - me;
                if (to.magnitude >= bestD || to.magnitude < 1f) continue;
                float a = Mathf.DeltaAngle(World.Heading, World.Compass(to));
                if (Mathf.Abs(a) > 125f) continue;
                bestD = to.magnitude;
                side = a;
            }
            if (!any) return;
            stuckSaidAt = now;
            string s = float.IsNaN(side) ? "" : Mathf.Abs(side) < 35f ? " ahead" : side < 0f ? " on the left" : " on the right";
            Speech.Queue("Stopped by rock" + s + ". S backs away.");
        }

        /// <summary>One line for the test log.</summary>
        public static string Trace()
        {
            return (target == null ? "no target" : target.Name) + " off=" + CueOff.ToString("0") + (CueOnCourse ? " ON" : "") + " rate=" + World.TurnRate.ToString("0")
                + " hd=" + World.Heading.ToString("0") + " spd=" + World.Velocity.magnitude.ToString("0") + " wp=" + at + "/" + way.Count + (lined ? " lined" : "") + (BackUp ? " BACK" : "") + (rough ? " rough" : "") + (inside ? " inside" : "") + (arrived ? " arrived" : "")
                + (target == null ? "" : " left=" + Left(World.Pos).ToString("0")) + (rockIn >= 0f ? " ROCK in " + rockIn.ToString("0.0") + "s side " + RockSide : "") + " tones=" + Tones.Played + " last: " + Tones.LastPlayed;
        }
    }
}
