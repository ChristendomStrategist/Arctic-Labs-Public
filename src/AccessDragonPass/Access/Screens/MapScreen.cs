using System.Collections.Generic;
using AccessDragonPass.Input;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access.Screens
{
    /// <summary>
    /// The Map screen. The map itself is a picture, so the mod adds two things:
    /// the known clans with their distance and direction from our tula (the
    /// names the map paints), and, while the Explore panel is open, a
    /// Destination control (Left / Right) that moves the exploration cross
    /// between the named places and known clans of Dragon Pass. The cross
    /// starts on the clan's own lands.
    /// </summary>
    internal sealed class MapScreen : ManagementScreen
    {
        private static bool Exploring(ScreenContext ctx) => ctx.Find("ExploreController") != null;

        protected override List<Item> ContentItems(ScreenContext ctx)
        {
            var items = base.ContentItems(ctx);
            var map = ctx.Active?.Find(n => n.Shown && n.Class == "MapView");
            if (!Exploring(ctx))
            {
                ExploreDestinations.Reset();
                if (map != null) items.AddRange(ClanMap.Items(map));
                return items;
            }
            if (map == null) return items;
            // The destination goes first in the explore panel, before the leader and escort.
            int at = items.FindIndex(i => i.Node != null && i.Node.Ancestor("CIwUIElement") != null && IsInExplorePanel(i.Node));
            var dest = ExploreDestinations.ToItem(map);
            if (at < 0) items.Add(dest); else items.Insert(at, dest);
            return items;
        }

        private static bool IsInExplorePanel(UiNode n)
        {
            for (var p = n; p != null; p = p.Parent) if (p.NameIs("ExploreController")) return true;
            return false;
        }

        private bool _wasExploring;

        public override string Title(ScreenContext ctx) => Exploring(ctx) ? Loc.Get("title_explore") : base.Title(ctx);

        /// <summary>The Explore panel opens inside the Map screen: announce it like a screen of its own.</summary>
        public override void Tick(ScreenContext ctx, AccessController ac)
        {
            base.Tick(ctx, ac);
            bool now = Exploring(ctx);
            if (now != _wasExploring)
            {
                _wasExploring = now;
                ac.RequestAnnounce();
            }
        }

        /// <summary>Shift+arrows while exploring: move the exploration cross one hex, anywhere on the map.</summary>
        public override bool HandleKey(ScreenContext ctx, AccessController ac, KeyPress key)
        {
            if (Exploring(ctx) && key.Shift && !key.Ctrl && !key.Alt)
            {
                int dr = 0, dc = 0;
                switch (key.Vk)
                {
                    case 0x25: dc = -1; break;     // Left: west
                    case 0x27: dc = +1; break;     // Right: east
                    case 0x26: dr = -1; break;     // Up: north
                    case 0x28: dr = +1; break;     // Down: south
                }
                var map = ctx.Active?.Find(n => n.Shown && n.Class == "MapView");
                if ((dr != 0 || dc != 0) && map != null)
                {
                    ExploreDestinations.MoveCursor(map.Addr, dr, dc);
                    ac.AfterGameAction();
                    return true;
                }
            }
            return base.HandleKey(ctx, ac, key);
        }

        public override int InitialFocus(ScreenContext ctx, List<Item> items) =>
            Exploring(ctx) ? items.FindIndex(i => i.Key == "explore-destination") : base.InitialFocus(ctx, items);

        public override string Help(ScreenContext ctx) =>
            TextUtil.Join(Loc.Get("help_map"), base.Help(ctx));
    }
}
