using System;
using System.Collections.Generic;
using Skyless.Assets.Code.Skyless.Art.Interactions;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// One grid over everything solid that is loaded, built the first time a
    /// route is wanted and kept until the loaded scenery changes. A cell is
    /// blocked when rock or station lies within the locomotive's half-width of
    /// its centre; cells close to rock cost more, so routes keep to the middle
    /// of channels but still thread narrow ones. Breakable barriers are kept
    /// apart: an armed locomotive may plan through them (and shoots them), an
    /// unarmed one must go round.
    /// </summary>
    internal static class SceneGrid
    {
        private const byte Free = 0, Rock = 1, Barrier = 2;
        private const float ShipRadius = 20f;
        private const int MaxCells = 450000;

        private static byte[] cells;
        private static byte[] near;          // distance to rock in cells, capped at 4
        private static float minX, minY, cell;
        private static int w, h;
        private static int builtColliders = -1, builtBarriers = -1;

        public static bool Ready { get { return cells != null; } }

        /// <summary>Waypoints from here to the goal (the goal last), or an empty list.</summary>
        public static List<Vector2> Plan(Vector2 from, Vector2 to, bool log)
        {
            var result = new List<Vector2>();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            EnsureBuilt(from, to, log);
            if (cells == null) return result;
            int s = Nearest(Index(from), 8), e = Nearest(Index(to), 24);
            if (s < 0 || e < 0) { if (log) Log.Info("grid: start or goal shut in"); return result; }
            bool armed = World.Gun != null;
            var path = AStar(s, e, armed);
            if (path == null)
            {
                if (log) Log.Info("grid: no way (" + w + "x" + h + " cell " + cell.ToString("0") + ", " + sw.ElapsedMilliseconds + " ms)");
                // Would guns open a way? Then say so rather than "no route".
                if (!armed && AStar(s, e, true) != null) Pathing.Failure = Pathing.FailBarrier;
                return result;
            }
            var pts = new List<Vector2>(path.Count);
            foreach (int c in path) pts.Add(Center(c));
            // The goal itself when it is open sky; else stop at the open cell nearest it (a wreck's middle is solid).
            if (cells[Index(to)] != Rock) pts[pts.Count - 1] = to;
            result = Pull(from, pts);
            if (log) Log.Info("grid: " + path.Count + " cells -> " + result.Count + " points, " + (path.Count * cell).ToString("0") + " long, " + sw.ElapsedMilliseconds + " ms");
            return result;
        }

        // --- building ---

        /// <summary>A grid being filled, apart from the one in use until it is done.</summary>
        private sealed class Job
        {
            public byte[] Cells;
            public float MinX, MinY, Cell;
            public int W, H, Row, Colliders, Barriers, Frames;
            public double Ms;

            public bool Contains(Vector2 p)
            {
                return p.x >= MinX && p.y >= MinY && p.x < MinX + W * Cell && p.y < MinY + H * Cell;
            }
        }

        private static Job job;

        /// <summary>The solid scenery loaded now; barriers are the breakable ones among it.</summary>
        private static List<Collider2D> Survey(out int barriers)
        {
            var solid = new List<Collider2D>();
            barriers = 0;
            foreach (var c in U.Find<Collider2D>())
            {
                if (c == null || c.isTrigger || ((1 << c.gameObject.layer) & Obstacles.Mask) == 0) continue;
                if (Obstacles.IsSelf(c)) continue;
                solid.Add(c);
                if (U.InParent<DestructableTerrain>(c) != null) barriers++;
            }
            return solid;
        }

        /// <summary>dev: how many solid colliders are loaded.</summary>
        public static int Count() { int b; return Survey(out b).Count; }

        private static bool Current(Vector2 from, Vector2 to, int colliders, int barriers)
        {
            return cells != null && Contains(from) && Contains(to) && colliders == builtColliders && barriers == builtBarriers;
        }

        private static void EnsureBuilt(Vector2 from, Vector2 to, bool log)
        {
            int barriers;
            var solid = Survey(out barriers);
            if (Current(from, to, solid.Count, barriers)) return;
            if (job == null || job.Colliders != solid.Count || job.Barriers != barriers || !job.Contains(from) || !job.Contains(to))
                job = Begin(from, to, solid, barriers);
            Fill(job, double.MaxValue, log);
        }

        /// <summary>
        /// True when a route between the two points can be planned without a wait.
        /// Otherwise starts building the grid in the background (Step does the work).
        /// </summary>
        public static bool Prepare(Vector2 from, Vector2 to)
        {
            if (job != null) return false;
            int barriers;
            var solid = Survey(out barriers);
            if (Current(from, to, solid.Count, barriers)) return true;
            job = Begin(from, to, solid, barriers);
            return false;
        }

        private static float nextWarm;
        private static int warmCount = -1;

        /// <summary>
        /// Keeps the grid ready while flying, so no route has to wait for it. Right
        /// after a scene loads, scenery far off still comes and goes: it waits
        /// until two looks in a row find the same.
        /// </summary>
        public static void Warm(Vector2 me, float now)
        {
            if (job != null || now < nextWarm) return;
            nextWarm = now + 2f;
            int barriers;
            var solid = Survey(out barriers);
            if (Current(me, me, solid.Count, barriers)) nextWarm = now + 10f;
            else if (solid.Count == warmCount) job = Begin(me, me, solid, barriers);
            warmCount = solid.Count;
        }

        /// <summary>Once a frame: a few milliseconds of a background build, so flying never stutters for it.</summary>
        public static void Step(double ms) { if (job != null) Fill(job, ms, true); }

        /// <summary>Leaving the sky: drop a build under way, its scenery is gone. A finished grid is checked again before use.</summary>
        public static void Cancel() { job = null; warmCount = -1; }

        private static Job Begin(Vector2 from, Vector2 to, List<Collider2D> solid, int barriers)
        {
            float x0 = Mathf.Min(from.x, to.x), y0 = Mathf.Min(from.y, to.y), x1 = Mathf.Max(from.x, to.x), y1 = Mathf.Max(from.y, to.y);
            foreach (var c in solid)
            {
                var b = c.bounds;
                x0 = Mathf.Min(x0, b.min.x); y0 = Mathf.Min(y0, b.min.y);
                x1 = Mathf.Max(x1, b.max.x); y1 = Mathf.Max(y1, b.max.y);
            }
            x0 -= 400f; y0 -= 400f; x1 += 400f; y1 += 400f;
            float area = (x1 - x0) * (y1 - y0);
            var j = new Job { Cell = Mathf.Max(25f, Mathf.Sqrt(area / MaxCells)), MinX = x0, MinY = y0, Colliders = solid.Count, Barriers = barriers };
            j.W = Mathf.CeilToInt((x1 - x0) / j.Cell);
            j.H = Mathf.CeilToInt((y1 - y0) / j.Cell);
            j.Cells = new byte[j.W * j.H];
            return j;
        }

        /// <summary>Fills rows until the time is used up; the finished grid replaces the one in use.</summary>
        private static void Fill(Job j, double ms, bool log)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            bool trig = Physics2D.queriesHitTriggers;
            Physics2D.queriesHitTriggers = false;
            try
            {
                float r = Mathf.Max(ShipRadius, j.Cell * 0.5f);
                int mask = Obstacles.Mask;
                while (j.Row < j.H && sw.Elapsed.TotalMilliseconds < ms)
                {
                    int y = j.Row++;
                    for (int x = 0; x < j.W; x++)
                    {
                        var c = new Vector2(j.MinX + (x + 0.5f) * j.Cell, j.MinY + (y + 0.5f) * j.Cell);
                        var hit = Physics2D.OverlapCircle(c, r, mask);
                        if (hit == null || Obstacles.IsSelf(hit)) continue;
                        j.Cells[y * j.W + x] = Classify(c, r, mask, hit);
                    }
                }
            }
            finally { Physics2D.queriesHitTriggers = trig; }
            j.Frames++;
            j.Ms += sw.Elapsed.TotalMilliseconds;
            if (j.Row < j.H) return;
            job = null;
            cells = j.Cells; minX = j.MinX; minY = j.MinY; cell = j.Cell; w = j.W; h = j.H;
            BuildNear();
            builtColliders = j.Colliders;
            builtBarriers = j.Barriers;
            if (log) Log.Info("grid built: " + w + "x" + h + " cell " + cell.ToString("0") + " from " + j.Colliders + " colliders, " + j.Barriers + " barriers, " + j.Ms.ToString("0") + " ms over " + j.Frames + (j.Frames == 1 ? " frame" : " frames"));
        }

        /// <summary>Rock, or barrier when every solid thing there is breakable.</summary>
        private static byte Classify(Vector2 c, float r, int mask, Collider2D first)
        {
            if (U.InParent<DestructableTerrain>(first) == null) return Rock;
            foreach (var other in Physics2D.OverlapCircleAll(c, r, mask))
            {
                if (other == null || other.isTrigger || Obstacles.IsSelf(other)) continue;
                if (U.InParent<DestructableTerrain>(other) == null) return Rock;
            }
            return Barrier;
        }

        /// <summary>Breadth-first distance (in cells, up to 4) from every cell to the nearest rock.</summary>
        private static void BuildNear()
        {
            int n = w * h;
            near = new byte[n];
            var q = new Queue<int>();
            for (int i = 0; i < n; i++)
            {
                if (cells[i] == Rock) { near[i] = 0; q.Enqueue(i); }
                else near[i] = 4;
            }
            while (q.Count > 0)
            {
                int i = q.Dequeue();
                int d = near[i] + 1;
                if (d >= 4) continue;
                int x = i % w, y = i / w;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int j = ny * w + nx;
                    if (near[j] > d) { near[j] = (byte)d; q.Enqueue(j); }
                }
            }
        }

        // --- search ---

        private static bool Contains(Vector2 p)
        {
            return p.x >= minX && p.y >= minY && p.x < minX + w * cell && p.y < minY + h * cell;
        }

        private static int Index(Vector2 p)
        {
            int x = Mathf.Clamp((int)((p.x - minX) / cell), 0, w - 1);
            int y = Mathf.Clamp((int)((p.y - minY) / cell), 0, h - 1);
            return y * w + x;
        }

        private static Vector2 Center(int i)
        {
            return new Vector2(minX + (i % w + 0.5f) * cell, minY + (i / w + 0.5f) * cell);
        }

        /// <summary>The cell itself if open, else the nearest open cell within a few cells.</summary>
        private static int Nearest(int i, int maxR)
        {
            if (cells[i] != Rock) return i;
            int x0 = i % w, y0 = i / w;
            for (int r = 1; r <= maxR; r++)
            {
                int best = -1;
                float bestD = float.MaxValue;
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        int x = x0 + dx, y = y0 + dy;
                        if (x < 0 || y < 0 || x >= w || y >= h) continue;
                        int j = y * w + x;
                        if (cells[j] == Rock) continue;
                        float d = dx * dx + dy * dy;
                        if (d < bestD) { bestD = d; best = j; }
                    }
                if (best >= 0) return best;
            }
            return -1;
        }

        private static readonly float[] NearCost = { 0f, 2.5f, 1.0f, 0.3f, 0f };

        private static bool[] lastClosed;

        private static List<int> AStar(int s, int e, bool armed)
        {
            int n = w * h;
            var g = new float[n];
            var came = new int[n];
            var closed = new bool[n];
            lastClosed = closed;
            for (int i = 0; i < n; i++) { g[i] = float.MaxValue; came[i] = -1; }
            var heap = new Heap(4096);
            int ex = e % w, ey = e / w;
            g[s] = 0f;
            heap.Push(s, Heur(s, ex, ey));
            int expanded = 0;
            while (heap.Count > 0)
            {
                int cur = heap.Pop();
                if (closed[cur]) continue;
                if (cur == e) break;
                closed[cur] = true;
                if (++expanded > n) break;
                int x = cur % w, y = cur / w;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        int j = ny * w + nx;
                        if (closed[j]) continue;
                        byte kind = cells[j];
                        if (kind == Rock || (kind == Barrier && !armed)) continue;
                        // No cutting a corner between two rock cells.
                        if (dx != 0 && dy != 0 && (cells[y * w + nx] == Rock || cells[ny * w + x] == Rock)) continue;
                        float step = (dx != 0 && dy != 0 ? 1.4142f : 1f) + NearCost[near[j]] + (kind == Barrier ? 15f : 0f);
                        float tg = g[cur] + step;
                        if (tg < g[j])
                        {
                            g[j] = tg;
                            came[j] = cur;
                            heap.Push(j, tg + Heur(j, ex, ey));
                        }
                    }
            }
            if (came[e] < 0 && e != s) return null;
            var path = new List<int>();
            for (int c = e; c >= 0; c = came[c]) { path.Add(c); if (c == s) break; }
            path.Reverse();
            return path;
        }

        private static float Heur(int i, int ex, int ey)
        {
            int dx = Math.Abs(i % w - ex), dy = Math.Abs(i / w - ey);
            return (dx + dy) + (1.4142f - 2f) * Math.Min(dx, dy);
        }

        /// <summary>Drop every point the locomotive can skip by flying straight; one long cast per kept point.</summary>
        private static List<Vector2> Pull(Vector2 from, List<Vector2> pts)
        {
            var outList = new List<Vector2>();
            Vector2 at = from;
            int i = 0;
            while (i < pts.Count)
            {
                int j = i;
                // At full speed corners want room; only a channel too narrow for that is cut close.
                while (j + 1 < pts.Count && Obstacles.Clear(at, pts[j + 1], 34f)) j++;
                if (j == i) while (j + 1 < pts.Count && Obstacles.Clear(at, pts[j + 1], 18f)) j++;
                if (j == i && !Obstacles.Clear(at, pts[i], 18f) && i + 1 < pts.Count)
                {
                    // Not even the next cell is in clear view (a barrier, or a squeeze): keep cells as they are.
                    outList.Add(pts[i]);
                    at = pts[i];
                    i++;
                    continue;
                }
                outList.Add(pts[j]);
                at = pts[j];
                i = j + 1;
            }
            return outList;
        }

        // --- dev ---

        public static void Dump(string file, List<Vector2> route)
        {
            if (cells == null) return;
            int step = Math.Max(1, Math.Max(w, h) / 400);
            var onRoute = new HashSet<int>();
            if (route != null) foreach (var p in route) onRoute.Add(Index(p) / w / step * 100000 + Index(p) % w / step);
            int me = Index(World.Pos);
            var sb = new System.Text.StringBuilder("grid " + w + "x" + h + " cell " + cell.ToString("0") + " from (" + minX.ToString("0") + "," + minY.ToString("0") + ") shown every " + step + " cells\n");
            for (int y = h - 1; y >= 0; y -= step)
            {
                for (int x = 0; x < w; x += step)
                {
                    int i = y * w + x;
                    char ch = cells[i] == Rock ? '#' : cells[i] == Barrier ? 'b' : (lastClosed != null && lastClosed[i] ? ',' : '.');
                    if (onRoute.Contains(y / step * 100000 + x / step)) ch = 'o';
                    if (me / w / step == y / step && me % w / step == x / step) ch = '@';
                    sb.Append(ch);
                }
                sb.AppendLine();
            }
            System.IO.File.WriteAllText(file, sb.ToString());
        }

        /// <summary>A small binary min-heap of cell indices by priority.</summary>
        private sealed class Heap
        {
            private int[] items;
            private float[] keys;
            public int Count;

            public Heap(int capacity) { items = new int[capacity]; keys = new float[capacity]; }

            public void Push(int item, float key)
            {
                if (Count == items.Length) { Array.Resize(ref items, Count * 2); Array.Resize(ref keys, Count * 2); }
                int i = Count++;
                while (i > 0)
                {
                    int p = (i - 1) / 2;
                    if (keys[p] <= key) break;
                    items[i] = items[p]; keys[i] = keys[p];
                    i = p;
                }
                items[i] = item; keys[i] = key;
            }

            public int Pop()
            {
                int top = items[0];
                int last = items[--Count];
                float lk = keys[Count];
                int i = 0;
                while (true)
                {
                    int c = i * 2 + 1;
                    if (c >= Count) break;
                    if (c + 1 < Count && keys[c + 1] < keys[c]) c++;
                    if (keys[c] >= lk) break;
                    items[i] = items[c]; keys[i] = keys[c];
                    i = c;
                }
                items[i] = last; keys[i] = lk;
                return top;
            }
        }
    }
}
