using System;
using System.Collections.Generic;
using AccessDragonPass.Game;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access
{
    /// <summary>
    /// Where the clans of Dragon Pass live, for the Map screen. The map is a
    /// picture with the known clans' names painted at their tulas; the game
    /// keeps the same facts as data:
    ///
    ///   our clan record      [RVA 0x4B1278]
    ///   clan records         [RVA 0x4B1280] -> Clan*[count], id N at index N-1; count: short at RVA 0x4B1270
    ///   map cells            [RVA 0x4B2438] -> Cell*[]; a cell's centre is short x at +0x1A, y at +0x1C
    ///   Clan +0x36 / +0x38   kind (2: another people, e.g. elves) / people id (31, 32: the duck clans, shown on the map)
    ///   Clan +0x100 / +0x104 short[] of the tula's cells (begin / end); the name sits at their average
    ///   Clan +0x114 / +0x118 name (begin / end)
    ///   our record +0x170    red-black tree of what we know about each clan: node children at +8 / +0xC,
    ///                        clan id (short) at +0x10, how well we know them at +0x24 (0: unknown, not on the map)
    ///
    /// This is what MapView's own hit test reads (RVA 0x170BA0). Positions are in
    /// map-image pixels, the same space as MapView::Tapped; the map's scale bar is
    /// 63 pixels for 10 miles.
    /// </summary>
    internal static class ClanMap
    {
        internal sealed class Clan
        {
            public int Id;
            public string Name;
            public int X, Y;
        }

        private const uint G_OurClan = 0x4B1278, G_Clans = 0x4B1280, G_ClanCount = 0x4B1270, G_Cells = 0x4B2438;
        private const uint Clan_Kind = 0x36, Clan_People = 0x38, Clan_CellsBegin = 0x100, Clan_CellsEnd = 0x104;
        private const uint Clan_NameBegin = 0x114, Clan_NameEnd = 0x118, Clan_Knowledge = 0x170;
        private const uint Cell_X = 0x1A, Cell_Y = 0x1C;
        private const uint Node_Left = 0x8, Node_Right = 0xC, Node_Id = 0x10, Node_Known = 0x24;

        public const double PixelsPerMile = 6.3;

        private static Clan _self;
        private static List<Clan> _known = new List<Clan>();
        private static DateTime _readAt = DateTime.MinValue;

        /// <summary>Our own tula, or null if the game data could not be read.</summary>
        public static Clan Self { get { Refresh(); return _self; } }

        /// <summary>The clans we know of that have lands on the map, nearest first.</summary>
        public static List<Clan> Known { get { Refresh(); return _known; } }

        /// <summary>Re-read at most every two seconds: the list only changes between seasons.</summary>
        private static void Refresh()
        {
            if ((DateTime.Now - _readAt).TotalSeconds < 2) return;
            _readAt = DateTime.Now;
            Clan self = null;
            var known = new List<Clan>();
            GameThread.RunParked(() => Mem.Guard("clan map", () =>
            {
                uint ours = Mem.U32(GameImage.Rva(G_OurClan));
                uint table = Mem.U32(GameImage.Rva(G_Clans));
                int count = Mem.I16(GameImage.Rva(G_ClanCount));
                uint cells = Mem.U32(GameImage.Rva(G_Cells));
                if (ours == 0 || table == 0 || cells == 0 || count <= 0 || count > 500) return;
                self = ReadClan(ours, 0, cells);

                uint header = Mem.U32(ours + Clan_Knowledge);
                var ids = new List<int>();
                Walk(Mem.U32(header + 4), header, ids, 0);
                foreach (int id in ids)
                {
                    if (id < 1 || id > count) continue;
                    uint c = Mem.U32(table + 4 * (uint)(id - 1));
                    if (c == 0 || c == ours) continue;
                    int kind = Mem.I16(c + Clan_Kind), people = Mem.I16(c + Clan_People);
                    if (kind == 2 && people != 31 && people != 32) continue;   // elves, trolls...: not painted on the map
                    var clan = ReadClan(c, id, cells);
                    if (clan != null) known.Add(clan);
                }
            }));
            if (self == null) return;
            known.Sort((a, b) => Distance(self, a).CompareTo(Distance(self, b)));
            _self = self;
            _known = known;
        }

        /// <summary>In-order walk of the knowledge tree, collecting the clans we know of.</summary>
        private static void Walk(uint node, uint header, List<int> ids, int depth)
        {
            if (node == 0 || node == header || depth > 64) return;
            Walk(Mem.U32(node + Node_Left), header, ids, depth + 1);
            if (Mem.I32(node + Node_Known) != 0) ids.Add(Mem.I16(node + Node_Id));
            Walk(Mem.U32(node + Node_Right), header, ids, depth + 1);
        }

        private static Clan ReadClan(uint c, int id, uint cells)
        {
            uint b = Mem.U32(c + Clan_CellsBegin), e = Mem.U32(c + Clan_CellsEnd);
            long sx = 0, sy = 0;
            int n = 0;
            for (uint p = b; p < e && n < 256; p += 2, n++)
            {
                uint cell = Mem.U32(cells + 4 * (uint)Mem.I16(p));
                sx += Mem.I16(cell + Cell_X);
                sy += Mem.I16(cell + Cell_Y);
            }
            if (n == 0) return null;
            uint nb = Mem.U32(c + Clan_NameBegin), ne = Mem.U32(c + Clan_NameEnd);
            if (nb == 0 || ne <= nb || ne - nb > 64) return null;
            return new Clan { Id = id, Name = Mem.Utf8(nb, (int)(ne - nb)), X = (int)(sx / n), Y = (int)(sy / n) };
        }

        public static double Distance(Clan from, Clan to) => Math.Sqrt(Sq(to.X - from.X) + Sq(to.Y - from.Y));
        private static double Sq(double v) => v * v;

        private static readonly string[] Directions = { "dir_e", "dir_ne", "dir_n", "dir_nw", "dir_w", "dir_sw", "dir_s", "dir_se" };

        /// <summary>Compass sector of a map offset: 0 east, 1 north-east, 2 north ... 7 south-east (the map has north up).</summary>
        public static int Sector(int dx, int dy)
        {
            double angle = Math.Atan2(-dy, dx) * 180 / Math.PI;
            return (int)Math.Round((angle + 360) % 360 / 45) % 8;
        }

        public static string DirectionName(int sector) => Loc.Get(Directions[sector]);

        /// <summary>"10 miles north-east" from our tula to a map point; "our own lands" when it is our tula.</summary>
        public static string Describe(int x, int y)
        {
            var self = Self;
            if (self == null) return "";
            int dx = x - self.X, dy = y - self.Y;
            double miles = Math.Sqrt(Sq(dx) + Sq(dy)) / PixelsPerMile;
            if (miles < 1.5) return Loc.Get("map_here");
            return Loc.Get("map_distance", (int)Math.Round(miles), DirectionName(Sector(dx, dy)));
        }

        /// <summary>The known clan whose tula is nearest a map point, if within <paramref name="miles"/>.</summary>
        public static Clan NearestKnown(int x, int y, double miles)
        {
            Clan best = null;
            double bestD = miles * PixelsPerMile;
            foreach (var c in Known)
            {
                double d = Math.Sqrt(Sq(c.X - x) + Sq(c.Y - y));
                if (d <= bestD) { bestD = d; best = c; }
            }
            return best;
        }

        /// <summary>The Map screen's list: a heading, then each known clan with its distance and direction.</summary>
        public static List<Item> Items(UiNode anchor)
        {
            var items = new List<Item>();
            var known = Known;
            if (Self == null || known.Count == 0) return items;
            items.Add(new Item { Kind = ItemKind.Heading, Label = Loc.Get("map_clans_heading", known.Count), Key = "clanmap", Node = anchor });
            foreach (var c in known)
                items.Add(new Item { Kind = ItemKind.Text, Label = Loc.Get("map_clan", c.Name, Describe(c.X, c.Y)), Key = "clanmap" + c.Id, Node = anchor });
            return items;
        }
    }
}
