using System;
using System.Linq;
using System.Threading;
using VoiceOfTheFrontiers.Game;

namespace VoiceOfTheFrontiers.Access
{
    /// <summary>
    /// Scrolls the game's lists the way a player does, by dragging them. A
    /// CCTableView only builds the rows that are on screen, so reaching row 20
    /// of a list means scrolling it there first. Row positions come from the
    /// table's own m_vCellsPositions, so the target row's place is known exactly
    /// even before it exists; each drag is checked against a fresh read.
    /// </summary>
    internal sealed class ListScroller
    {
        private readonly SceneReader _reader;
        private readonly GameWindow _window;

        public ListScroller(SceneReader reader, GameWindow window) { _reader = reader; _window = window; }

        private static UiNode ContainerOf(UiNode view) =>
            view.Children.FirstOrDefault(c => c.Addr == view.Container);

        private static bool Vertical(UiNode view) => view.Direction != 0;

        /// <summary>World coordinate (y for vertical lists, x for horizontal) of the centre of row <paramref name="idx"/>.</summary>
        public static float? RowCenter(UiNode table, int idx)
        {
            var pos = table.CellPositions;
            if (pos == null || idx < 0 || idx + 1 >= pos.Length) return null;
            var c = ContainerOf(table);
            if (c == null) return null;
            float mid = (pos[idx] + pos[idx + 1]) / 2f;
            if (!Vertical(table))
                return c.Left + mid * c.ScaleX;
            float h = c.ScaleY != 0 ? c.WorldH / c.ScaleY : 0;
            float local = table.FillOrder == 0 ? h - mid : mid;
            return c.Bottom + local * c.ScaleY;
        }

        public static float RowSize(UiNode table, int idx)
        {
            var pos = table.CellPositions;
            if (pos == null || idx < 0 || idx + 1 >= pos.Length) return 0;
            var c = ContainerOf(table);
            float s = c == null ? 1 : (Vertical(table) ? c.ScaleY : c.ScaleX);
            return (pos[idx + 1] - pos[idx]) * s;
        }

        /// <summary>Is the list longer than its view (so rows not built yet are further along)?</summary>
        public static bool CanScroll(UiNode view)
        {
            var c = ContainerOf(view);
            if (c == null) return false;
            return Vertical(view) ? c.WorldH > view.WorldH + 2 : c.WorldW > view.WorldW + 2;
        }

        /// <summary>Is a world coordinate along the list's axis comfortably inside the visible part of the view?</summary>
        public static bool InView(UiNode view, float at, float margin)
        {
            if (Vertical(view)) return at >= view.Bottom + margin && at <= view.Top - margin;
            return at >= view.Left + margin && at <= view.Right - margin;
        }

        /// <summary>
        /// Scroll so that <paramref name="at"/> (a world coordinate along the axis,
        /// computed by <paramref name="locate"/> from a fresh read) sits in the
        /// middle of the view. Returns the freshly read view, or null if it vanished.
        /// </summary>
        public UiNode ScrollTo(UiNode view, Func<UiNode, float?> locate, float margin)
        {
            uint addr = view.Addr;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                float? at = locate(view);
                if (at == null) return view;
                if (InView(view, at.Value, margin)) return view;

                bool vertical = Vertical(view);
                float center = vertical ? view.WorldY : view.WorldX;
                float span = vertical ? view.WorldH : view.WorldW;
                float delta = center - at.Value;                     // content must move by this much
                float limit = span * 0.8f;
                delta = Math.Max(-limit, Math.Min(limit, delta));
                // The first few pixels of a drag are swallowed; overshoot a little.
                float extra = Math.Sign(delta) * Math.Min(12f, span * 0.05f);
                float d0 = -(delta + extra) / 2f, d1 = (delta + extra) / 2f;
                if (vertical)
                    _window.DragWorld(view.WorldX, center + d0, view.WorldX, center + d1, _reader.DesignW, _reader.DesignH);
                else
                    _window.DragWorld(center + d0, view.WorldY, center + d1, view.WorldY, _reader.DesignW, _reader.DesignH);
                Thread.Sleep(220);

                var scene = _reader.ReadScene();
                view = scene?.Find(n => n.Addr == addr);
                if (view == null) return null;
            }
            return view;
        }

        /// <summary>Bring table row <paramref name="idx"/> fully into view.</summary>
        public UiNode ScrollToRow(UiNode table, int idx)
        {
            float size = RowSize(table, idx);
            float margin = Math.Max(2f, size / 2f - 2f);
            float span = Vertical(table) ? table.WorldH : table.WorldW;
            if (margin * 2 > span * 0.9f) margin = 2f;
            return ScrollTo(table, t => RowCenter(t, idx), margin);
        }
    }
}
