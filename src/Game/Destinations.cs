using System.Collections.Generic;
using System.Linq;
using Call911.Police;
using UnityEngine;

namespace AccessibleOperator
{
    /// <summary>Places a unit can be moved to without a mouse: the city's areas, stations and hospitals.</summary>
    internal static class Destinations
    {
        public class Dest
        {
            public string Name;
            public Vector3 World;
        }

        public static List<Dest> For(PoliceBase unit)
        {
            var l = new List<Dest>();
            var g = GameInfo.Gm;
            if (g == null || g.cityData == null || unit == null) return l;
            var cd = g.cityData;
            var map = Priv.Map(g);
            if (map == null) return l;
            var space = map.PoliceNode;
            double cx = (cd.xmin + cd.xmax) / 2, cy = (cd.ymin + cd.ymax) / 2;
            double hx = (cd.xmax - cd.xmin) / 2 * 0.6, hy = (cd.ymax - cd.ymin) / 2 * 0.6;
            var areas = new[]
            {
                new { n = "city center", dx = 0.0, dy = 0.0 },
                new { n = "north", dx = 0.0, dy = 1.0 },
                new { n = "north east", dx = 0.7, dy = 0.7 },
                new { n = "east", dx = 1.0, dy = 0.0 },
                new { n = "south east", dx = 0.7, dy = -0.7 },
                new { n = "south", dx = 0.0, dy = -1.0 },
                new { n = "south west", dx = -0.7, dy = -0.7 },
                new { n = "west", dx = -1.0, dy = 0.0 },
                new { n = "north west", dx = -0.7, dy = 0.7 },
            };
            foreach (var a in areas)
            {
                Vector3 local = g.latLonToVect(cy + a.dy * hy, cx + a.dx * hx);
                l.Add(new Dest { Name = a.n, World = space.TransformPoint(local) });
            }
            var infra = g.infastructureList.Where(o => o != null && o.infrastructure != null && o.infrastructure.ofType != null)
                .OrderBy(o => GameInfo.Meters(unit.transform, o.transform));
            foreach (var o in infra)
            {
                string name = Speech.Clean(o.infrastructure.ofType.name);
                l.Add(new Dest { Name = name, World = o.transform.position });
            }
            return l;
        }
    }
}
