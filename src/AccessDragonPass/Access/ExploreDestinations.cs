using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using AccessDragonPass.Game;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access
{
    /// <summary>
    /// Choosing where an exploration party goes. The game wants a tap on the
    /// map; the mod offers the named places from the game's own map file
    /// (KoDp\Map.opalmap: regions and tribal lands, each with a label point)
    /// and "taps" the chosen one through MapView::Tapped, which moves the
    /// exploration cross exactly as a real tap does.
    /// </summary>
    internal static class ExploreDestinations
    {
        internal sealed class Place
        {
            public string Name;
            public int X, Y;        // label point, in map coordinates
            public int Area;
            public bool Frontier;   // "the nearest unexplored land to the north": its name already says where
        }

        private const uint Fn_MapViewTapped = 0x16EC80;    // void __thiscall MapView::Tapped(const CIwVec2* mapPoint)

        public static readonly List<Place> Places = new List<Place>();
        private static int _index = -1;
        private static IntPtr _point;

        /// <summary>
        /// Map.opalmap: records of { short w, h, x, y, labelX, labelY; pascal name; mask }.
        /// The mask is not needed; records are found by their plausible header before a name.
        /// </summary>
        public static void Load(string gameDir)
        {
            string path = Path.Combine(gameDir, "KoDp", "Map.opalmap");
            if (!File.Exists(path)) return;
            byte[] d = File.ReadAllBytes(path);
            var best = new Dictionary<string, Place>();
            for (int i = 12; i < d.Length - 3; i++)
            {
                int n = d[i];
                if (n < 3 || n > 30 || i + 1 + n > d.Length) continue;
                bool ok = true;
                for (int k = 0; k < n && ok; k++)
                {
                    byte c = d[i + 1 + k];
                    ok = c == ' ' || c == '\'' || c == '-' || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
                }
                if (!ok || !(d[i + 1] >= 'A' && d[i + 1] <= 'Z')) continue;
                short w = BitConverter.ToInt16(d, i - 12), h = BitConverter.ToInt16(d, i - 10);
                short x = BitConverter.ToInt16(d, i - 8), y = BitConverter.ToInt16(d, i - 6);
                short lx = BitConverter.ToInt16(d, i - 4), ly = BitConverter.ToInt16(d, i - 2);
                if (!(w > 0 && w < 800 && h > 0 && h < 900 && x >= 0 && x < 800 && y >= 0 && y < 900 && lx >= 0 && lx <= w && ly >= 0 && ly <= h)) continue;
                string name = System.Text.Encoding.ASCII.GetString(d, i + 1, n);
                if (name.StartsWith("not", StringComparison.Ordinal) || name == "unnamed") continue;
                var p = new Place { Name = name, X = x + lx, Y = y + ly, Area = w * h };
                if (!best.TryGetValue(name, out var had) || had.Area < p.Area) best[name] = p;
                i += n;
            }
            // Landmarks painted on the map picture rather than listed in the file.
            // Kero Fin, Orlanth's mother and the classic pilgrimage, sits just north-east of "Wintertop".
            if (!best.ContainsKey("Kero Fin")) best["Kero Fin"] = new Place { Name = "Kero Fin", X = 230, Y = 440 };
            Places.AddRange(best.Values);
            Places.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            Log.Info($"ExploreDestinations: {Places.Count} places from Map.opalmap");
        }

        public static void Reset() { _index = -1; _current = null; }

        private static Place _current;          // the place last chosen with Left / Right, or the spot the cursor moved to

        /// <summary>Where the cross is: its name, distance and direction, and whether it is explored.</summary>
        public static string Current => _current == null ? null : Spoken(_current);

        /// <summary>
        /// "Kero Fin, 45 miles west, unexplored"; a spot reached with the cursor has no
        /// name and says what it is near instead; a frontier entry's name says it all.
        /// </summary>
        private static string Spoken(Place p) =>
            p.Frontier ? p.Name
            : TextUtil.Join(p.Name, ClanMap.Describe(p.X, p.Y), Status(p.X, p.Y), p.Name == null ? Near(p.X, p.Y) : null).Replace(". ", ", ");

        private static string Status(int x, int y)
        {
            bool? explored = ExploreGrid.ExploredAt(x, y);
            return explored == null ? null : Loc.Get(explored.Value ? "explore_explored" : "explore_unexplored");
        }

        /// <summary>
        /// First the nearest unexplored land in each compass direction, then the named
        /// places and the lands of every clan we know of, in alphabetical order.
        /// </summary>
        private static List<Place> Choices()
        {
            var list = new List<Place>(Places);
            foreach (var c in ClanMap.Known)
                list.Add(new Place { Name = Loc.Get("explore_clan_lands", c.Name), X = c.X, Y = c.Y });
            list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            var self = ClanMap.Self;
            if (self != null)
            {
                var frontier = new List<Place>();
                foreach (var (sector, x, y) in ExploreGrid.Frontier(self.X, self.Y))
                {
                    int miles = (int)Math.Round(Math.Sqrt((x - self.X) * (x - self.X) + (y - self.Y) * (y - self.Y)) / ClanMap.PixelsPerMile);
                    frontier.Add(new Place { Name = Loc.Get("explore_frontier", ClanMap.DirectionName(sector), miles), X = x, Y = y, Frontier = true });
                }
                list.InsertRange(0, frontier);
            }
            return list;
        }

        public static Item ToItem(UiNode mapView)
        {
            uint addr = mapView.Addr;
            return new Item
            {
                Node = mapView,
                Kind = ItemKind.Slider,
                Label = Loc.Get("explore_destination"),
                Value = Current ?? Loc.Get("explore_home"),
                Key = "explore-destination",
                Adjust = dir => Step(addr, dir),
                Activate = () => Speech.Say(Loc.Get("explore_places", Choices().Count)),
            };
        }

        private static void Step(uint mapView, int dir)
        {
            var places = Choices();
            if (places.Count == 0) { Speech.Say(Loc.Get("nothing")); return; }
            // The list can grow while the panel is open; keep our place in it by name.
            if (_current != null) _index = places.FindIndex(p => p.Name == _current.Name);
            int step = dir == int.MinValue || dir == int.MaxValue ? 0 : Math.Sign(dir) * (Math.Abs(dir) >= 10 ? 5 : 1);
            if (dir == int.MinValue) _index = 0;
            else if (dir == int.MaxValue) _index = places.Count - 1;
            else _index = _index < 0 ? (dir > 0 ? 0 : places.Count - 1) : ((_index + step) % places.Count + places.Count) % places.Count;
            var place = places[_index];
            _current = place;
            Tap(mapView, place.X, place.Y);
            Speech.Say(Spoken(place));
        }

        /// <summary>
        /// Shift+arrows: move the cross one hex of the map's exploration grid, from
        /// wherever it is (our tula at first). Up and Down go to the next row, keeping
        /// as close to the same longitude as the staggered rows allow.
        /// </summary>
        public static void MoveCursor(uint mapView, int dRow, int dCol)
        {
            var self = ClanMap.Self;
            int x = _current?.X ?? self?.X ?? 390, y = _current?.Y ?? self?.Y ?? 413;
            var (r, c) = ExploreGrid.HexAt(x, y);
            int nr = r + dRow, nc = c + dCol;
            if (dRow != 0 && nr >= 0 && nr < ExploreGrid.Rows)
                nc = ExploreGrid.HexAt(ExploreGrid.CentreX(r, c), ExploreGrid.CentreY(nr)).C;
            if (!ExploreGrid.OnMap(nr, nc)) { Speech.Say(Loc.Get("explore_map_edge")); return; }
            int nx = ExploreGrid.CentreX(nr, nc), ny = ExploreGrid.CentreY(nr);
            _current = new Place { X = nx, Y = ny };
            _index = -1;
            Tap(mapView, nx, ny);
            Speech.Say(Spoken(_current));
        }

        /// <summary>A landmark within a few miles of a spot: a known clan, else a named place.</summary>
        private static string Near(int x, int y)
        {
            const double miles = 4;
            var clan = ClanMap.NearestKnown(x, y, miles);
            if (clan != null) return Loc.Get("explore_near", Loc.Get("explore_clan_lands", clan.Name));
            Place best = null;
            double bestD = miles * ClanMap.PixelsPerMile;
            foreach (var p in Places)
            {
                double d = Math.Sqrt((p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y));
                if (d <= bestD) { bestD = d; best = p; }
            }
            return best == null ? null : Loc.Get("explore_near", best.Name);
        }

        private static void Tap(uint mapView, int x, int y)
        {
            if (_point == IntPtr.Zero) _point = Marshal.AllocHGlobal(8);
            Marshal.WriteInt32(_point, 0, x);
            Marshal.WriteInt32(_point, 4, y);
            GameThread.Call(GameImage.Rva(Fn_MapViewTapped), mapView, (uint)_point);
        }
    }
}
