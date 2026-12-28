using System;
using System.Collections.Generic;
using Skyless.Assets.Code.Skyless.AI;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// Plans a route: straight when the way is clear, else over the scene grid
    /// (SceneGrid), else over the game's own navigation graph.
    /// </summary>
    internal static class Pathing
    {
        public const float Clearance = 55f;
        private const int MaxSide = 180;

        /// <summary>Waypoints from here to the goal, the goal last; empty when no route was found.
        /// Tries a tight area first and widens it when rock fills the way to its edges.</summary>
        public const string FailBarrier = "A barrier of wreckage blocks the only way. It has to be shot down, and the locomotive has no gun fitted.";

        /// <summary>Why the last plan found nothing, when the planner knows; else null.</summary>
        public static string Failure;

        public static List<Vector2> Plan(Vector2 from, Vector2 to, bool log)
        {
            Failure = null;
            if ((to - from).magnitude < 1500f && Obstacles.Clear(from, to, 22f))
            {
                if (log) Log.Info("path: straight");
                return new List<Vector2> { to };
            }
            List<Vector2> r;
            try { r = SceneGrid.Plan(from, to, log); }
            catch (Exception e) { Log.Error("grid plan", e); r = new List<Vector2>(); }
            if (r.Count > 0 || Failure != null) return r;
            return ByNodes(from, to, log);
        }

        // --- the game's navigation nodes ---

        private static MetaNodeGraph meta;

        private static MetaNodeGraph Meta
        {
            get
            {
                if (meta != null) { try { if (meta.gameObject != null) return meta; } catch { } meta = null; }
                try { var p = World.Player; if (p != null) meta = p._metaNodeGraph; } catch { }
                if (meta == null) { try { meta = U.FindOne<MetaNodeGraph>(); } catch { } }
                return meta;
            }
        }

        /// <summary>
        /// A* over the scene's node graph, joined to the locomotive and the goal
        /// by whichever nearby nodes have a clear line to them.
        /// </summary>
        private static List<Vector2> ByNodes(Vector2 from, Vector2 to, bool log)
        {
            var result = new List<Vector2>();
            try
            {
                var m = Meta;
                if (m == null) return result;
                var g1 = m.GetGraphForPoint(from);
                var g2 = m.GetGraphForPoint(to);
                if (g1 == null || g2 == null) { if (log) Log.Info("path: point outside the node graphs"); return result; }
                if (g1.Pointer != g2.Pointer)
                {
                    var n1 = g1.GetClosestNodeLOS(from) ?? g1.GetClosestNode(from);
                    var n2 = g2.GetClosestNodeLOS(to) ?? g2.GetClosestNode(to);
                    var lp = m.LongDistancePathFind(n1, n2);
                    if (lp == null || lp.Count == 0) { if (log) Log.Info("path: no long-distance route"); return result; }
                    var pts0 = new List<Vector2>();
                    for (int i = 0; i < lp.Count; i++) if (lp[i] != null) pts0.Add(lp[i].GetPosition());
                    pts0.Add(to);
                    result = Pull(from, pts0);
                    if (log) Log.Info("path: long-distance " + lp.Count + " nodes -> " + result.Count + " points");
                    return result;
                }

                var nodes = g1.Nodes;
                int count = nodes.Count;
                bool armed = World.Gun != null;
                var linkOk = new Dictionary<long, bool>();
                var pos = new Vector2[count];
                for (int i = 0; i < count; i++) pos[i] = nodes[i].GetPosition();
                var starts = Joinable(pos, from, true);
                var ends = Joinable(pos, to, false);
                if (starts.Count == 0 || ends.Count == 0) { if (log) Log.Info("path: no node in clear view of the " + (starts.Count == 0 ? "locomotive" : "goal")); return result; }

                var gs = new float[count];
                var came = new int[count];
                var closed = new bool[count];
                for (int i = 0; i < count; i++) { gs[i] = float.MaxValue; came[i] = -1; }
                var endCost = new Dictionary<int, float>();
                foreach (int e in ends) endCost[e] = (pos[e] - to).magnitude;
                var open = new SortedSet<(float f, int i)>();
                foreach (int s in starts)
                {
                    gs[s] = (pos[s] - from).magnitude;
                    open.Add((gs[s] + (pos[s] - to).magnitude, s));
                }
                int best = -1;
                float bestTotal = float.MaxValue;
                while (open.Count > 0)
                {
                    var top = open.Min;
                    open.Remove(top);
                    int cur = top.i;
                    if (top.f >= bestTotal) break;
                    if (closed[cur]) continue;
                    closed[cur] = true;
                    float ec;
                    if (endCost.TryGetValue(cur, out ec) && gs[cur] + ec < bestTotal) { bestTotal = gs[cur] + ec; best = cur; }
                    var links = nodes[cur].ConnectedNodes;
                    if (links == null) continue;
                    for (int j = 0; j < links.Count; j++)
                    {
                        int nb = links[j];
                        if (nb < 0 || nb >= count || closed[nb]) continue;
                        if (!armed && !LinkOk(pos, cur, nb, linkOk)) continue;
                        if (!Flyable(g1.Pointer, pos, cur, nb)) continue;
                        float tg = gs[cur] + (pos[cur] - pos[nb]).magnitude;
                        if (tg < gs[nb])
                        {
                            if (gs[nb] < float.MaxValue) open.Remove((gs[nb] + (pos[nb] - to).magnitude, nb));
                            gs[nb] = tg;
                            came[nb] = cur;
                            open.Add((tg + (pos[nb] - to).magnitude, nb));
                        }
                    }
                }
                if (best < 0) { if (log) Log.Info("path: nodes do not connect"); return result; }
                var chain = new List<int>();
                for (int c = best; c >= 0; c = came[c]) chain.Add(c);
                chain.Reverse();
                var pts = new List<Vector2>();
                foreach (int c in chain) pts.Add(pos[c]);
                pts.Add(to);
                result = Pull(from, pts);
                if (log) Log.Info("path: " + chain.Count + " nodes -> " + result.Count + " points, " + bestTotal.ToString("0") + " long");
            }
            catch (Exception e) { Log.Error("path by nodes", e); result.Clear(); }
            return result;
        }

        /// <summary>
        /// False when a breakable barrier lies across the link. Ships with guns
        /// shoot through them; an unarmed locomotive has to go round.
        /// </summary>
        private static bool LinkOk(Vector2[] pos, int a, int b, Dictionary<long, bool> cache)
        {
            long key = a < b ? (long)a * 100000 + b : (long)b * 100000 + a;
            bool ok;
            if (cache.TryGetValue(key, out ok)) return ok;
            ok = true;
            Vector2 d = pos[b] - pos[a];
            float len = d.magnitude;
            if (len > 1f)
            {
                foreach (var h in Physics2D.CircleCastAll(pos[a], 20f, d / len, len, Obstacles.Mask))
                {
                    var c = h.collider;
                    if (c == null || c.isTrigger) continue;
                    if (U.InParent<Skyless.Assets.Code.Skyless.Art.Interactions.DestructableTerrain>(c) != null) { ok = false; break; }
                }
            }
            cache[key] = ok;
            return ok;
        }

        /// <summary>Graph node positions within r of a point (for the dev map).</summary>
        public static List<Vector2> NodePositions(Vector2 at, float r)
        {
            var list = new List<Vector2>();
            try
            {
                var g = Meta != null ? Meta.GetGraphForPoint(at) : null;
                if (g == null) return list;
                var nodes = g.Nodes;
                for (int i = 0; i < nodes.Count; i++)
                {
                    Vector2 p = nodes[i].GetPosition();
                    if (Mathf.Abs(p.x - at.x) <= r && Mathf.Abs(p.y - at.y) <= r) list.Add(p);
                }
            }
            catch (Exception e) { Log.Error("node positions", e); }
            return list;
        }

        private static IntPtr flyableGraph;
        private static readonly Dictionary<long, bool> flyable = new Dictionary<long, bool>();

        /// <summary>
        /// False when solid rock fills more than a short stretch of the link. Some
        /// walls were added after the game's graph was made; small rocks on a link
        /// are left to the autopilot's own avoidance.
        /// </summary>
        private static bool Flyable(IntPtr graph, Vector2[] pos, int a, int b)
        {
            if (graph != flyableGraph) { flyable.Clear(); flyableGraph = graph; }
            long key = a < b ? (long)a * 100000 + b : (long)b * 100000 + a;
            bool ok;
            if (flyable.TryGetValue(key, out ok)) return ok;
            ok = true;
            bool trig = Physics2D.queriesHitTriggers;
            Physics2D.queriesHitTriggers = false;
            try
            {
                Vector2 d = pos[b] - pos[a];
                float len = d.magnitude;
                const float step = 15f;
                int run = 0;
                for (float t = 0f; t <= len; t += step)
                {
                    var c = Physics2D.OverlapPoint(pos[a] + d * (t / Mathf.Max(len, 0.01f)), Obstacles.Mask);
                    bool solid = c != null && U.InParent<Skyless.Assets.Code.Skyless.Art.Interactions.DestructableTerrain>(c) == null;
                    run = solid ? run + 1 : 0;
                    if (run * step > 45f) { ok = false; break; }
                }
            }
            finally { Physics2D.queriesHitTriggers = trig; }
            flyable[key] = ok;
            return ok;
        }

        /// <summary>Up to eight nearest nodes with a clear line to p.</summary>
        private static List<int> Joinable(Vector2[] pos, Vector2 p, bool fromP)
        {
            var near = new List<int>();
            for (int i = 0; i < pos.Length; i++)
                if ((pos[i] - p).sqrMagnitude < 1200f * 1200f) near.Add(i);
            near.Sort((a, b) => (pos[a] - p).sqrMagnitude.CompareTo((pos[b] - p).sqrMagnitude));
            var ok = new List<int>();
            for (int k = 0; k < near.Count && k < 24 && ok.Count < 8; k++)
            {
                int i = near[k];
                bool clear = fromP ? Obstacles.Clear(p, pos[i], Clearance * 0.65f) : Obstacles.Clear(pos[i], p, Clearance * 0.65f);
                if (clear) ok.Add(i);
            }
            return ok;
        }

        private static List<Vector2> Pull(Vector2 from, List<Vector2> pts)
        {
            var outList = new List<Vector2>();
            Vector2 at = from;
            int i = 0;
            while (i < pts.Count)
            {
                int far = i;
                for (int j = pts.Count - 1; j > i; j--)
                    if (Obstacles.Clear(at, pts[j], Clearance * 0.75f)) { far = j; break; }
                outList.Add(pts[far]);
                at = pts[far];
                i = far + 1;
            }
            return outList;
        }

        /// <summary>dev: plan to the scanner's selection and log the points.</summary>
        public static void Probe()
        {
            var t = Flight.Selected;
            if (t == null) { Log.Write("CMD ", "path: nothing selected"); return; }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var pts = Plan(World.Pos, Docks.ApproachGoal(t), true);
            var sb = new System.Text.StringBuilder("path to " + t.Name + " (" + sw.ElapsedMilliseconds + " ms):");
            foreach (var p in pts) sb.Append(' ').Append(p.x.ToString("0")).Append(',').Append(p.y.ToString("0"));
            Log.Write("CMD ", sb.ToString());
            SceneGrid.Dump(System.IO.Path.Combine(Log.GameRoot, "DarkestSkies.dump.grid.txt"), pts);
        }
    }
}
