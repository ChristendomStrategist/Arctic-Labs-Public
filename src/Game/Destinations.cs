using System;
using System.Collections.Generic;
using System.Linq;
using com.jutsugames.operator112.gamelogic.incidents;
using com.jutsugames.operator112.gamelogic.tasks;
using com.jutsugames.operator112.managers;
using com.jutsugames.operator112.units;
using com.jutsugames.utilities.math;
using com.jutsugames.worldmaker.data;
using UnityEngine;

namespace AccessibleOperatorII
{
    /// <summary>
    /// Places a unit can be sent to without a mouse: the sectors of an open search,
    /// the districts, and the police stations, hospitals and fire stations.
    /// </summary>
    internal static class Destinations
    {
        public class Dest
        {
            /// <summary>Stays the same while the list is open, so focus can follow it.</summary>
            public string Key;
            public string Name;
            public Vector3 World;
            public Func<string> Note;
            /// <summary>Set for a station: the unit does its business there (drops suspects or patients, fills up).</summary>
            public PoiType Poi = PoiType.NONE;
        }

        /// <summary>How many stations of the unit's own service to list, and of each other one.</summary>
        private const int OwnStations = 6, OtherStations = 3;

        public static List<Dest> For(Unit u)
        {
            var l = new List<Dest>();
            var g = GameInfo.Gm;
            if (u == null || g == null || g.CityArea == null) return l;
            Vector3 from = u.transform.position;
            if (GameInfo.InDuty) AddSectors(l, u);

            // A boat stays on the water; everything else is parked by district.
            bool boat = u is WaterFollower && !((WaterFollower)u).waterRoadUnit;
            var districts = boat ? g.CityArea.WaterDistricts.Cast<District>() : g.CityArea.Districts;
            l.AddRange(districts.Where(d => d != null)
                .OrderBy(d => GameInfo.Meters(from, d.CenterPoint))
                .Select(d => new Dest { Key = "district" + d.GetInstanceID(), Name = Speech.Clean(d.DistrictName), World = d.CenterPoint, Note = () => u.District == d ? "its district now" : "" }));

            var own = u.GetPoiType();
            foreach (var t in boat ? new[] { PoiType.PORT } : new[] { own, PoiType.POLICE_STATION, PoiType.HOSPITAL, PoiType.FIRE_STATION }.Distinct())
            {
                var places = new List<IObjectOnMap>();
                foreach (var d in districts) { try { var p = d.GetPoisOfType(t); if (p != null) places.AddRange(p.Where(x => x != null)); } catch { } }
                var type = t;
                l.AddRange(places.OrderBy(p => GameInfo.Meters(from, p.GetPoint())).Take(t == own || boat ? OwnStations : OtherStations)
                    .Select(p =>
                    {
                        Vector3 at = p.GetPoint();
                        string district = GameInfo.DistrictAt(at);
                        return new Dest
                        {
                            Key = type + "|" + Mathf.RoundToInt(at.x * 10f) + "," + Mathf.RoundToInt(at.z * 10f),
                            Name = Speech.Cap(GameInfo.PoiName(type)) + (district.Length > 0 ? " in " + district : ""),
                            World = at, Poi = type,
                        };
                    }));
            }
            return l;
        }

        /// <summary>
        /// Sectors still to search, nearest first. A unit parked in a sector searches it; units
        /// sent to the incident itself search the whole area, which takes longer.
        /// </summary>
        private static void AddSectors(List<Dest> l, Unit u)
        {
            var found = new List<Dest>();
            try
            {
                var grids = GameInfo.Gm.GridsParent != null ? GameInfo.Gm.GridsParent.SearchGrids : null;
                if (grids == null) return;
                foreach (var s in GameInfo.Scenes())
                {
                    if (s.search == null || !s.search.active || s.search.SearchResolved || !GameInfo.CanReach(u, s)) continue;
                    Vector3 center = s.transform.position;
                    foreach (var cell in s.search.GetSearchGrids())
                    {
                        if (cell == null) continue;
                        var c = cell;
                        Vector3 middle = cell.transform.position, at;
                        // Aim at a road inside the sector: driving to its bare middle can end on a road next door.
                        if (grids.PositionByIndex == null || !grids.PositionByIndex.TryGetValue(Math2d.GetPlaneIndex(middle, grids.GridSize), out at)) at = middle;
                        float off = GameInfo.Meters(center, middle);
                        string dir = off < GameInfo.Meters(middle, middle + new Vector3(grids.GridSize * 0.5f, 0f, 0f)) ? "" : GameInfo.Direction(center, middle);
                        found.Add(new Dest
                        {
                            Key = "sector" + cell.GetInstanceID(),
                            Name = (dir.Length > 0 ? "Search sector " + GameInfo.MetersText(off) + " " + dir + " of " : "Middle search sector of ") + GameInfo.Title(s),
                            World = at,
                            Note = () =>
                            {
                                var there = c.UnitsInGrid.Where(x => x != null && x.Squad != null).Select(x => GameInfo.UnitName(x)).ToArray();
                                return there.Length > 0 ? "being searched by " + string.Join(", ", there) : "";
                            },
                        });
                    }
                }
            }
            catch (Exception e) { Log.Error("search sectors", e); }
            Vector3 from = u.transform.position;
            l.AddRange(found.OrderBy(d => GameInfo.Meters(from, d.World)));
        }

        public static string Text(Dest d, Unit u)
        {
            bool here = GameInfo.Meters(u.transform.position, d.World) < 30f;
            return Speech.Join(d.Name, d.Note != null && !(here && d.Key.StartsWith("district")) ? d.Note() : "", here ? "it is there now" : GameInfo.Distance(u.transform.position, d.World));
        }

        /// <summary>Sends the unit there by the game's own route, and makes the place its post for this duty.</summary>
        public static void Go(Unit u, Dest d)
        {
            var g = GameInfo.Gm;
            if (d.Poi == PoiType.NONE) g.MoveUnit(u, d.World);
            else
            {
                // What a right click on the station does (POIObject.SendUnitsToPOI).
                Action go = () => u.TryEnqueueTask(new GoToPOITask(u, d.Poi, false, d.World));
                var at = u.atOnsite;
                u.GetTaskExecuter().AbortAllTasks();
                if (at == null) go();
                else at.SquadLeave(u.Squad, go, null);
            }
            // Otherwise an idle unit drives back to where the duty started for it.
            u.SetNormalStatePosition(d.World);
        }
    }
}
