using System;
using System.Collections.Generic;
using System.Linq;

namespace VoiceOfTheFrontiers.Access
{
    internal struct Box
    {
        public float L, R, T, B;
        public Box(float l, float r, float t, float b) { L = l; R = r; T = t; B = b; }
    }

    /// <summary>
    /// Reading order by recursive XY-cut: split a set of boxes at the widest
    /// empty horizontal or vertical gap and recurse, so side-by-side panels (and
    /// the two columns of a list row) are read one column at a time instead of
    /// interleaved line by line. Where boxes overlap and no cut exists, plain
    /// top-to-bottom, left-to-right order is used.
    /// </summary>
    internal static class Layout
    {
        /// <summary>Order <paramref name="items"/>; <paramref name="region"/> receives a column/panel number per item.</summary>
        public static List<T> Order<T>(IList<T> items, Func<T, Box> box, Action<T, int> region = null)
        {
            var result = new List<T>(items.Count);
            int next = 0;
            Cut(items.Select(i => (item: i, box: box(i))).ToList(), 0, ref next, result, region);
            return result;
        }

        private static void Cut<T>(List<(T item, Box box)> set, int reg, ref int next, List<T> into, Action<T, int> region)
        {
            if (set.Count == 0) return;
            if (set.Count == 1) { region?.Invoke(set[0].item, reg); into.Add(set[0].item); return; }

            var byTop = set.OrderByDescending(s => s.box.T).ToList();
            float hGap = -1; int hAt = -1;
            float lowest = byTop[0].box.B;
            for (int i = 1; i < byTop.Count; i++)
            {
                float gap = lowest - byTop[i].box.T;
                if (gap > hGap && gap > 0) { hGap = gap; hAt = i; }
                lowest = Math.Min(lowest, byTop[i].box.B);
            }
            var byLeft = set.OrderBy(s => s.box.L).ToList();
            float vGap = -1; int vAt = -1;
            float rightmost = byLeft[0].box.R;
            for (int i = 1; i < byLeft.Count; i++)
            {
                float gap = byLeft[i].box.L - rightmost;
                if (gap > vGap && gap > 0) { vGap = gap; vAt = i; }
                rightmost = Math.Max(rightmost, byLeft[i].box.R);
            }

            // Text reads top to bottom first: split into rows unless a column gap
            // clearly dominates (side-by-side panels, a grid of columns), or the gap
            // parts two wide blocks of several items each (two columns of attributes
            // with their descriptions), which read one column at a time however tight the gap.
            bool columns = vAt > 0 && (hAt <= 0 || vGap > 3 * hGap && vGap > 40 || vGap >= 20 && WideSides(byLeft, vAt));
            if (hAt > 0 && !columns)
            {
                Cut(byTop.Take(hAt).ToList(), reg, ref next, into, region);
                Cut(byTop.Skip(hAt).ToList(), reg, ref next, into, region);
            }
            else if (vAt > 0)
            {
                int left = ++next;
                Cut(byLeft.Take(vAt).ToList(), left, ref next, into, region);
                int right = ++next;
                Cut(byLeft.Skip(vAt).ToList(), right, ref next, into, region);
            }
            else
            {
                set.Sort((a, b) =>
                {
                    int dy = ((int)Math.Round(b.box.T / 12.0)).CompareTo((int)Math.Round(a.box.T / 12.0));
                    return dy != 0 ? dy : a.box.L.CompareTo(b.box.L);
                });
                foreach (var s in set) { region?.Invoke(s.item, reg); into.Add(s.item); }
            }
        }

        private static bool WideSides<T>(List<(T item, Box box)> byLeft, int at)
        {
            var left = byLeft.Take(at).ToList();
            var right = byLeft.Skip(at).ToList();
            if (left.Count < 3 || right.Count < 3) return false;
            float lw = left.Max(s => s.box.R) - left.Min(s => s.box.L);
            float rw = right.Max(s => s.box.R) - right.Min(s => s.box.L);
            return lw >= 350 && rw >= 350;
        }

        public static Box Of(Game.UiNode n)
        {
            float w = Math.Max(Math.Abs(n.WorldW), 1), h = Math.Max(Math.Abs(n.WorldH), 1);
            return new Box(n.WorldX - w / 2, n.WorldX + w / 2, n.WorldY + h / 2, n.WorldY - h / 2);
        }
    }
}
