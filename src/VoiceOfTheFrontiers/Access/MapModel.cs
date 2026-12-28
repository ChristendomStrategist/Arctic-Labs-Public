using System;
using System.Collections.Generic;
using System.Linq;
using VoiceOfTheFrontiers.Game;

namespace VoiceOfTheFrontiers.Access
{
    /// <summary>
    /// The quadrant map as a list: where the ship is, then every system and
    /// hyperwarp gate on the map with its distance and direction from the ship
    /// and what the map shows there (zone types, faction, services, contacts,
    /// missions). The map is a 40x40 tile grid; the ship's tile comes from the
    /// game's STMapShipSprite, the systems' tiles from their map-mark sprites.
    /// Enter on a place travels there, as a right-click on the map does.
    /// </summary>
    internal static class MapModel
    {
        public static bool IsMapScreen(ScreenModel m) =>
            m.Screen != null && m.Screen.ShipCol >= 0 && !m.IsModal && !m.IsPanel;

        private sealed class Place
        {
            public UiNode Mark;
            public int Col, Row;
            public string Name;
            public bool Gate;
            public readonly List<string> Marks = new List<string>();
        }

        private static readonly Dictionary<string, string> NamesByTile = new Dictionary<string, string>();

        public static List<AccessItem> Build(ScreenModel m)
        {
            var result = new List<AccessItem>();
            var map = m.Screen;
            var tmx = map?.Find(n => n.Class == "cocos2d::CCTMXTiledMap");
            if (tmx == null || tmx.TmxCols <= 0 || tmx.TmxRows <= 0) return result;
            float tile = tmx.WorldW / tmx.TmxCols;
            if (tile <= 0) return result;
            float left = tmx.Left, top = tmx.Top;
            int Col(UiNode n) => (int)Math.Floor((n.WorldX - left) / tile);
            int Row(UiNode n) => (int)Math.Floor((top - n.WorldY) / tile);

            var nodes = tmx.Descendants().Where(n => n.VisibleChain).ToList();
            var places = new List<Place>();
            foreach (var n in nodes)
            {
                if (n.Frame == "mapmark_system.png") places.Add(new Place { Mark = n, Col = Col(n), Row = Row(n) });
                else if (n.Frame != null && n.Frame.StartsWith("frame_hyperwarp", StringComparison.Ordinal))
                    places.Add(new Place { Mark = n, Col = Col(n), Row = Row(n), Gate = true, Name = "Hyperwarp gate" });
            }
            if (places.Count == 0) return result;

            // Names: the label drawn just above each system mark.
            foreach (var label in nodes.Where(n => n.Kind == NodeKind.Label && !string.IsNullOrWhiteSpace(n.Text)))
            {
                var p = places.Where(s => !s.Gate && Math.Abs(s.Mark.WorldX - label.WorldX) < tile * 1.5f
                                          && label.WorldY - s.Mark.WorldY > 0 && label.WorldY - s.Mark.WorldY < tile * 2f)
                              .OrderBy(s => Math.Abs(s.Mark.WorldY - label.WorldY)).FirstOrDefault();
                if (p != null && p.Name == null) p.Name = TextUtil.ForSpeech(label.Text);
            }
            // The game hides the names of the systems a course runs between: remember them.
            string mapKey = (m.Title ?? "") + "|";   // per quadrant
            foreach (var p in places.Where(p => !p.Gate))
            {
                string key = mapKey + p.Col + "," + p.Row;
                if (p.Name != null) NamesByTile[key] = p.Name;
                else if (NamesByTile.TryGetValue(key, out string known)) p.Name = known;
            }

            // What the map shows around each system: zone types, faction banners, services, contacts, missions.
            foreach (var n in nodes)
            {
                if (n.Kind != NodeKind.Sprite || n.Frame == null || n.Frame == "mapmark_system.png") continue;
                if (n.Frame.StartsWith("frame_hyperwarp", StringComparison.Ordinal)) continue;
                string w = Icons.Describe(n.Frame);
                if (w == null) continue;
                var p = places.Where(s => !s.Gate).OrderBy(s => Dist2(s.Mark, n)).FirstOrDefault();
                if (p == null || Dist2(p.Mark, n) > tile * tile * 2.2f) continue;
                if (!p.Marks.Contains(w)) p.Marks.Add(w);
            }

            // Where the ship and the waypoint are.
            int sc = map.ShipCol, sr = map.ShipRow;
            var waypointNode = tmx.Children.FirstOrDefault(c => c.Class != null && c.Class.StartsWith("spine::", StringComparison.Ordinal)
                                                               && c.Addr != map.ShipNode);
            int wc = waypointNode == null ? -1 : Col(waypointNode), wr = waypointNode == null ? -1 : Row(waypointNode);

            // The ship's tile is only updated when it arrives; its sprite moves the whole
            // way, and stands on its system's mark when parked.
            var shipNode = m.Scene.Find(n => n.Addr == map.ShipNode);
            m.ShipTravelling = shipNode != null && (Col(shipNode) != sc || Row(shipNode) != sr);
            var here = places.FirstOrDefault(p => !p.Gate && p.Col == sc && p.Row == sr);
            string where;
            if (m.ShipTravelling)
            {
                var to = places.FirstOrDefault(p => p.Col == wc && p.Row == wr);
                result.Add(new AccessItem { Node = shipNode, Kind = ItemKind.Text, Label = "Ship travelling" + (to?.Name != null ? " to " + to.Name : "") });
                shipNode = null;
                where = null;
            }
            else if (here != null) where = "Ship at " + (here.Name ?? "a system");
            else
            {
                var near = places.Where(p => !p.Gate).OrderBy(p => Steps(p.Col - sc, p.Row - sr)).FirstOrDefault();
                where = near == null ? "Ship in deep space"
                    : $"Ship in deep space, {Steps(near.Col - sc, near.Row - sr)} AU {Compass(sc - near.Col, sr - near.Row)} of {near.Name ?? "a system"}";
            }
            if (where != null)
                result.Add(new AccessItem { Node = shipNode ?? tmx, Kind = ItemKind.Text, Label = where + $", tile {sc + 1}, {sr + 1}" });

            foreach (var p in places.OrderBy(p => Steps(p.Col - sc, p.Row - sr)).ThenBy(p => p.Name))
            {
                int d = Steps(p.Col - sc, p.Row - sr);
                string pos = d == 0 ? "here" : $"{d} AU {Compass(p.Col - sc, p.Row - sr)}";
                string label = TextUtil.Join((p.Name ?? (p.Gate ? "Hyperwarp gate" : "Unnamed system")) + ", " + pos,
                                             p.Marks.Count > 0 ? string.Join(", ", p.Marks) : null,
                                             p.Col == wc && p.Row == wr && d > 0 ? "Waypoint" : null);
                result.Add(new AccessItem
                {
                    Node = p.Mark, Kind = ItemKind.Place, Label = label,
                    Description = d == 0 ? "The ship is here. Enter goes into orbit." : "Enter travels here, like right-clicking it on the map. Travel uses fuel and time.",
                    TileCol = p.Col, TileRow = p.Row,
                });
            }
            return result;
        }

        private static float Dist2(UiNode a, UiNode b)
        {
            float dx = a.WorldX - b.WorldX, dy = a.WorldY - b.WorldY;
            return dx * dx + dy * dy;
        }

        /// <summary>Travel distance in tiles (one tile is one AU): the ship moves diagonally as cheaply as straight.</summary>
        public static int Steps(int dc, int dr) => Math.Max(Math.Abs(dc), Math.Abs(dr));

        /// <summary>Compass direction of a tile offset (rows count down from the top: +row is south).</summary>
        public static string Compass(int dc, int dr)
        {
            if (dc == 0 && dr == 0) return "here";
            double a = Math.Atan2(-dr, dc) * 180 / Math.PI;   // 0 = east, 90 = north
            string[] names = { "east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east" };
            int i = (int)Math.Round(((a % 360) + 360) % 360 / 45.0) % 8;
            return names[i];
        }
    }
}
