using System.Collections.Generic;
using AccessDragonPass.Game;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access
{
    /// <summary>
    /// ListFilter: the sliding strip of categories above many lists ("Known
    /// Clans, Alliances, Favors Due..." or "Active, Known, All"). The game
    /// keeps the selected index on the ListFilter; tapping a segment goes
    /// through ListFilterSegments::SegmentTapped, which refilters the list.
    /// </summary>
    internal static class ListFilterWidget
    {
        public static List<UiNode> Segments(UiNode filter)
        {
            var list = new List<UiNode>();
            foreach (var n in filter.Descendants())
                if (n.Class == "ListFilterSegment" && !string.IsNullOrWhiteSpace(n.Caption)) list.Add(n);
            return list;
        }

        private static string Describe(UiNode filter, List<UiNode> segments)
        {
            int sel = filter.Index;
            return sel >= 0 && sel < segments.Count ? Loc.Get("filter_value", segments[sel].Text, sel + 1, segments.Count) : "";
        }

        public static Item ToItem(UiNode filter)
        {
            var segments = Segments(filter);
            if (segments.Count == 0) return null;
            return new Item
            {
                Node = filter,
                Kind = ItemKind.Slider,
                Label = Loc.Get("filter"),
                Value = Describe(filter, segments),
                Key = ItemBuilder.Key(filter),
                Adjust = dir => Step(filter.Addr, dir),
                Activate = () => Step(filter.Addr, +1),
            };
        }

        /// <summary>Select the next or previous segment and say the new filter.</summary>
        public static void Step(uint filterAddr, int dir)
        {
            var filter = ModThread.Screen?.Find(n => n.Addr == filterAddr);
            if (filter == null) return;
            var segments = Segments(filter);
            int next = filter.Index + dir;
            if (next < 0 || next >= segments.Count)
            {
                Speech.Say(TextUtil.Join(Loc.Get(dir > 0 ? "bottom" : "top"), Describe(filter, segments)));
                return;
            }
            GameCalls.TapFilterSegment(segments[next].Addr);
            var now = ModThread.SnapshotNow()?.Find(n => n.Addr == filterAddr);
            Speech.Say(now != null ? Describe(now, Segments(now)) : segments[next].Text);
        }
    }
}
