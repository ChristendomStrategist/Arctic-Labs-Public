using System.Collections.Generic;
using System.Text.RegularExpressions;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access
{
    /// <summary>
    /// KoDP lays tables out as loose labels: "Wildlands" and "130" are two
    /// elements that merely share a line. Read one at a time they lose their
    /// meaning, so labels that sit on the same line, next to each other, are
    /// joined into one stop ("Wildlands 130"). A label beside a checkbox or
    /// button becomes part of that control's name.
    /// </summary>
    internal static class RowMerger
    {
        private const int SameLine = 8;      // px between centres
        private const int MaxGap = 160;      // px between the end of one and the start of the next

        private static readonly Regex Number = new Regex(@"^[+\-−]?[\d.,]+%?( [+\-−]?[\d.,]+%?)*$", RegexOptions.Compiled);

        public static List<Item> Merge(List<Item> items)
        {
            var result = new List<Item>();
            foreach (var it in items)
            {
                var prev = result.Count > 0 ? result[result.Count - 1] : null;
                if (prev != null && CanJoin(prev, it))
                {
                    if (prev.Kind == ItemKind.Text && it.Kind == ItemKind.Text)
                    {
                        prev.Label = Order(prev.Label, it.Label);
                        prev.Right = it.Node.AbsX + it.Node.W;
                        continue;
                    }
                    if (prev.Actionable && it.Kind == ItemKind.Text && !AccessController.IsParagraph(it.Label))
                    {
                        prev.Label = TextUtil.Join(prev.Label, it.Label);
                        prev.Right = it.Node.AbsX + it.Node.W;
                        continue;
                    }
                }
                if (it.Node != null) it.Right = it.Node.AbsX + it.Node.W;
                result.Add(it);
            }
            return result;
        }

        // CDeltaLabels are the floating gains and losses ("Mood +"): they drift across each
        // other while they animate, and each one is a message of its own, so they never join.
        private static bool IsPlainLabel(UiNode n) => n.Class == "CIwUILabel";

        private static bool CanJoin(Item a, Item b)
        {
            var na = a.Node; var nb = b.Node;
            if (na == null || nb == null || na == nb) return false;
            // Only single labels join; composite lines (stats, advice) stay whole.
            if (!IsPlainLabel(nb)) return false;
            if (a.Kind == ItemKind.Text && !IsPlainLabel(na)) return false;
            if (a.Actionable && a.Label != null && a.Label.IndexOf(b.Label, System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (a.Kind != ItemKind.Text && !(a.Actionable && a.Kind != ItemKind.Slider)) return false;
            if (b.Kind != ItemKind.Text) return false;
            if (a.Kind == ItemKind.Text && AccessController.IsParagraph(a.Label)) return false;
            if (AccessController.IsParagraph(b.Label)) return false;
            if (na.H <= 0 || nb.H <= 0 || na.H > 60 || nb.H > 60) return false;
            int ca = na.AbsY + na.H / 2, cb = nb.AbsY + nb.H / 2;
            if (System.Math.Abs(ca - cb) > SameLine) return false;
            // Horizontally adjacent, in either order (tree order is not always left to right).
            int aLeft = na.AbsX, aRight = a.Right > 0 ? a.Right : na.AbsX + na.W;
            int bLeft = nb.AbsX, bRight = nb.AbsX + nb.W;
            int gap = bLeft >= aRight ? bLeft - aRight : aLeft >= bRight ? aLeft - bRight : 0;
            // Two words side by side are usually two headings; a word and a number are a pair.
            bool numeric = Number.IsMatch(a.Label.Trim()) || Number.IsMatch(b.Label.Trim());
            if (a.Kind == ItemKind.Text && !numeric && gap > 30) return false;
            return gap <= MaxGap;
        }

        /// <summary>A bare number reads better after its label: "Wildlands 130", not "130 Wildlands".</summary>
        private static string Order(string first, string second)
        {
            bool n1 = Number.IsMatch(first.Trim()), n2 = Number.IsMatch(second.Trim());
            if (n1 && !n2) return (second.TrimEnd(':') + " " + first).Trim();
            return (first.TrimEnd(':') + " " + second).Trim();
        }
    }
}

namespace AccessDragonPass.Access
{
    /// <summary>
    /// Headings drawn above a list ("Trading Partners", "Fortifications")
    /// often come after the list in the element tree. Move each one to just
    /// before the first row of the list it sits on top of.
    /// </summary>
    internal static class HeaderAdopter
    {
        private static UiNode ListOf(UiNode row) =>
            row.Ancestor("PickListView", "CCommonScrollView", "CIwUIScrollableView", "CPersonListView");

        public static List<Item> Adopt(List<Item> items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                var first = items[i];
                if (first.Kind != ItemKind.Row || first.Node == null) continue;
                var list = ListOf(first.Node);
                if (list == null) continue;
                // Only at the start of a list's run of rows.
                if (i > 0 && items[i - 1].Kind == ItemKind.Row && items[i - 1].Node != null && ListOf(items[i - 1].Node) == list) continue;

                int best = -1, bestBottom = int.MinValue;
                for (int j = 0; j < items.Count; j++)
                {
                    var h = items[j];
                    if (h.Kind != ItemKind.Text || h.Node == null || AccessController.IsParagraph(h.Label)) continue;
                    int bottom = h.Node.AbsY + h.Node.H;
                    if (bottom > list.AbsY + 8 || list.AbsY - bottom > 50) continue;
                    bool overlaps = h.Node.AbsX < list.AbsX + list.W && list.AbsX < h.Node.AbsX + System.Math.Max(h.Node.W, 1);
                    if (!overlaps) continue;
                    if (bottom > bestBottom) { bestBottom = bottom; best = j; }
                }
                if (best < 0 || best == i - 1) continue;
                var header = items[best];
                items.RemoveAt(best);
                int at = best < i ? i - 1 : i;
                items.Insert(at, header);
                if (best > i) i++;   // the rows moved one down
            }
            return items;
        }
    }
}
