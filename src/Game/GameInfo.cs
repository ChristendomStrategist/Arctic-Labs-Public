using System;
using System.Collections.Generic;
using System.Linq;
using Call911.GameLogic;
using Call911.General;
using Call911.Managers;
using Call911.Police;
using Call911.Report;
using LocalizationEditor;
using UnityEngine;

namespace AccessibleOperator
{
    /// <summary>Spoken descriptions of the game's units and incidents.</summary>
    internal static class GameInfo
    {
        public static GameManager Gm { get { return Singleton<GameManager>.instance; } }

        /// <summary>
        /// The incident whose report window is open. The game's DisplayedReport
        /// field can keep a stale instance with no window (seen at deployment).
        /// </summary>
        public static ReportInstance Displayed()
        {
            var g = Gm;
            var d = g != null ? g.DisplayedReport : null;
            if (d == null || d.reportWindow == null || !d.reportWindow.gameObject.activeInHierarchy) return null;
            return d;
        }

        public static bool InDuty { get { var g = Gm; return g != null && g.dutyMode; } }
        public static bool InDeployment { get { var g = Gm; return g != null && g.deploymentMode; } }

        public static string L(string key)
        {
            try { return Speech.Clean(LEManager.Get(key)); } catch { return key; }
        }

        // ---------- units ----------

        public static string UnitType(PoliceBase pb)
        {
            try { return pb.squad.vehicles[0].ofType.type; } catch { return ""; }
        }

        public static string UnitTypeName(string type)
        {
            switch (type)
            {
                case "police": return "police";
                case "medical": return "ambulance";
                case "fire": return "fire";
                default: return type;
            }
        }

        public static string UnitCode(Squad s)
        {
            if (s == null) return "unit";
            return !string.IsNullOrEmpty(s.code) ? s.code : "Unit " + s.squadNo;
        }

        public static string VehicleName(PoliceBase pb)
        {
            try { return Speech.Clean(pb.squad.vehicles[0].ofType.name); } catch { return ""; }
        }

        public static string State(PoliceBase pb)
        {
            try { return L("unitstatus." + pb.behaviour.getStateName()); } catch { return ""; }
        }

        public static string StateId(PoliceBase pb)
        {
            try { return pb.behaviour.getStateName(); } catch { return ""; }
        }

        public static bool Available(PoliceBase pb)
        {
            string s = StateId(pb);
            return s == "PATROL";
        }

        public static string Cargo(PoliceBase pb)
        {
            try
            {
                if (UnitType(pb) == "police")
                {
                    int max = pb.squad.getMaxCriminals();
                    return max > 0 && pb.criminalsInCar.Count > 0 ? pb.criminalsInCar.Count + " of " + max + " suspects aboard" : "";
                }
                int m = pb.squad.getMaxInjuried();
                return m > 0 && pb.injuriedInCar.Count > 0 ? pb.injuriedInCar.Count + " of " + m + " injured aboard" : "";
            }
            catch { return ""; }
        }

        public static ReportBase Target(PoliceBase pb)
        {
            try { return pb.behaviour.targetReport; } catch { return null; }
        }

        /// <summary>The incident a unit is standing at and working (on site), or null.</summary>
        public static ReportBase AtScene(PoliceBase pb)
        {
            try
            {
                if (StateId(pb) != "ONSITE") return null;
                var at = pb.behaviour.stateOnsite.atReport;
                return at != null && at.reportInstance != null ? at : null;
            }
            catch { return null; }
        }

        /// <summary>
        /// Where a unit without an incident is driving: a station or hospital (taking
        /// suspects or injured in, going back to base), the game's own 1-unit test.
        /// </summary>
        private static string Heading(PoliceBase pb)
        {
            try
            {
                if (StateId(pb) != "ONWAY" || pb.behaviour.currentOrder == null) return "";
                Vector3 to = pb.behaviour.currentOrder.getTargetPlace();
                var g = Gm;
                foreach (var o in g.infastructureList)
                {
                    if (o == null || o.infrastructure == null || o.infrastructure.ofType == null) continue;
                    if (Vector3.Distance(to, o.transform.position) < 1f) return "to " + Speech.Clean(o.infrastructure.ofType.name);
                }
            }
            catch { }
            return "";
        }

        /// <summary>
        /// Why the game would ignore an order to drive somewhere now, or "" when the
        /// unit would go. The game's own rules (PoliceBehaviourStateOnsite.canLeaveReport,
        /// the off-duty state): a refused order is only a radio "We can't do that!",
        /// after the mod had already said the unit was sent.
        /// </summary>
        public static string CantGo(PoliceBase pb)
        {
            if (pb == null) return "is gone";
            string st = StateId(pb);
            if (st == "OFF") return "is off duty";
            try { if (pb.squad.isFighting()) return "is in a fight and can't leave"; } catch { }
            var at = AtScene(pb);
            if (at == null) return "";
            try
            {
                var site = at.getTeamsOnSite();
                if (site == null) return "";
                var ri = at.reportInstance;
                if (site.Count == 1 && Count<Injuried>(ri.eventScene) > 0)
                    return "can't leave " + ReportType(ri) + ": it is the only unit there and the injured still need it";
                if (ri.ofType.id == "rep_squadblock" && site.Count > 0 && site[0] == pb.squad)
                    return "can't leave " + ReportType(ri) + ": it is holding the roadblock";
            }
            catch { }
            return "";
        }

        /// <summary>"P-12, police, on way to Robbery, 1.2 km, Main Street".</summary>
        public static string Unit(PoliceBase pb, ReportBase relativeTo = null)
        {
            if (pb == null) return "";
            var target = Target(pb);
            var at = AtScene(pb);
            // A unit on site works there; "to Car collision" sounded like it was still driving.
            string where = at != null ? "at " + ReportType(at.reportInstance)
                : target != null && target.reportInstance != null ? "to " + ReportType(target.reportInstance)
                : Heading(pb);
            string dist = relativeTo != null ? Distance(pb.transform, relativeTo.transform) : "";
            return Speech.Join(UnitCode(pb.squad), UnitTypeName(UnitType(pb)), State(pb), where, dist,
                Speech.Clean(pb.atPlaceName), Cargo(pb), pb.squad.members.Count + " crew");
        }

        public static List<PoliceBase> Units()
        {
            var g = Gm;
            if (g == null) return new List<PoliceBase>();
            return g.policeList.Where(p => p != null && p.gameObject.activeInHierarchy).ToList();
        }

        // ---------- incidents ----------

        public static bool CallInProgress(ReportInstance ri)
        {
            return ri.conversation != null && ri.isRollingConversation();
        }

        public static string ReportType(ReportInstance ri)
        {
            if (ri == null) return "";
            if (CallInProgress(ri)) return "Call in progress";
            return Speech.Clean(ri.ofType.name);
        }

        public static string Address(ReportInstance ri)
        {
            if (ri == null) return "";
            if (ri.conversation != null && ri.conversation.timeLeftToLocalize > 0f && ri.eventScene.reportBase == null)
                return "location unknown, tracing " + Mathf.RoundToInt(ri.conversation.getLocalizingProgres() * 100f) + " percent";
            return Speech.Clean(ri.address);
        }

        public static string Needs(ReportInstance ri)
        {
            var parts = new List<string>();
            try
            {
                var sc = ri.eventScene;
                // Arrested suspects waiting for a ride are EventCriminals too; count them once, as transport.
                int crim = Criminals(ri);
                if (crim > 0)
                {
                    string s = crim + (crim == 1 ? " suspect" : " suspects");
                    if (ri.ofType.crimanlsArmed > 0.6f) s += ", armed";
                    else if (ri.ofType.crimanlsArmed > 0.3f) s += ", possibly armed";
                    parts.Add(s);
                }
                int chained = Count<EventCriminalInChains>(sc);
                if (chained > 0) parts.Add(chained + " to transport to jail");
                int hosp = Count(sc, IsToHospital);
                int inj = Count<Injuried>(sc) - hosp;
                if (inj > 0) parts.Add(inj + " injured");
                if (hosp > 0) parts.Add(hosp + " to take to hospital");
                // The game's icon counts a body for police and ambulance alike.
                int dead = Dead(ri);
                if (dead > 0) parts.Add(dead == 1 ? "1 body" : dead + " bodies");
                if (Searching(ri)) parts.Add("area to search, any unit can search, fire crews fastest");
                int tech = 0, fire = 0;
                foreach (var fj in sc.getFirejobs())
                {
                    if (fj.isTechnical) tech += (int)fj.work; else fire += (int)fj.work;
                }
                if (fire > 100) parts.Add("large fire");
                else if (fire > 0) parts.Add("fire");
                if (tech > 100) parts.Add("large technical job");
                else if (tech > 0) parts.Add("technical job");
            }
            catch (Exception e) { Log.Error("needs", e); }
            return string.Join(", ", parts.ToArray());
        }

        /// <summary>Active, unresolved scene elements matching; the game's own countType is internal.</summary>
        private static int Count(EventScene sc, Func<EventElement, bool> match)
        {
            int n = 0;
            if (sc == null || sc.getElements() == null) return 0;
            foreach (var e in sc.getElements().Values)
                if (e != null && e.isActive && !e.isResolved() && match(e)) n++;
            return n;
        }

        public static int Count<T>(EventScene sc) { return Count(sc, e => e is T); }

        /// <summary>Suspects still to catch (not the arrested ones waiting for transport).</summary>
        public static int Criminals(ReportInstance ri) { return ri == null ? 0 : Count(ri.eventScene, e => e is EventCriminal && !(e is EventCriminalInChains)); }
        /// <summary>Arrested suspects waiting for a police vehicle with room.</summary>
        public static int Chained(ReportInstance ri) { return ri == null ? 0 : Count<EventCriminalInChains>(ri.eventScene); }
        /// <summary>Treated injured waiting for an ambulance with room.</summary>
        public static int ToHospital(ReportInstance ri) { return ri == null ? 0 : Count(ri.eventScene, IsToHospital); }
        /// <summary>Injured still to treat.</summary>
        public static int Injured(ReportInstance ri) { return ri == null ? 0 : Count(ri.eventScene, e => e is Injuried && !IsToHospital(e)); }

        public static bool Fighting(ReportInstance ri)
        {
            try { return ri != null && ri.eventScene != null && ri.eventScene.fightOnGoing && Criminals(ri) > 0; }
            catch { return false; }
        }

        /// <summary>Free seats for arrested suspects (police) or for injured (ambulance).</summary>
        public static int Room(PoliceBase pb, bool forInjured)
        {
            try
            {
                return forInjured ? pb.squad.getMaxInjuried() - pb.injuriedInCar.Count : pb.squad.getMaxCriminals() - pb.criminalsInCar.Count;
            }
            catch { return 0; }
        }

        /// <summary>Assigned to the incident or already at it.</summary>
        public static bool OnIncident(PoliceBase pb, ReportBase rb)
        {
            if (pb == null || rb == null) return false;
            return Target(pb) == rb || Assigned(rb).Contains(pb) || OnScene(rb).Contains(pb);
        }

        /// <summary>The incident a unit is heading to or working at.</summary>
        public static ReportBase IncidentOf(PoliceBase pb)
        {
            var t = Target(pb);
            if (t != null && t.reportInstance != null) return t;
            return Reports().FirstOrDefault(r => OnScene(r).Contains(pb));
        }

        /// <summary>InjuriedToHospital is an internal subclass of Injuried.</summary>
        private static bool IsToHospital(EventElement e) { return e.GetType().Name == "InjuriedToHospital"; }

        /// <summary>EventDead is internal: a body for police or an ambulance to deal with.</summary>
        private static bool IsDead(EventElement e) { return e.GetType().Name == "EventDead"; }

        public static int Dead(ReportInstance ri) { return ri == null ? 0 : Count(ri.eventScene, IsDead); }

        /// <summary>A search area (Search and Rescue): units on it search until the hidden incident is found.</summary>
        public static bool Searching(ReportInstance ri)
        {
            return ri != null && ri.ofType != null && ri.ofType.type == "marker" && Count<SearchElement>(ri.eventScene) > 0;
        }

        /// <summary>Which unit types the incident calls for: police / medical / fire, as the game's own icon has them.</summary>
        public static List<string> NeededTypes(ReportInstance ri)
        {
            var l = new List<string>();
            try
            {
                var sc = ri.eventScene;
                int dead = Count(sc, IsDead);
                if (Count<EventCriminal>(sc) > 0 || Count<EventCriminalInChains>(sc) > 0 || dead > 0) l.Add("police");
                if (Count<Injuried>(sc) > 0 || dead > 0) l.Add("medical");
                if (Count<FireJob>(sc) > 0) l.Add("fire");
                // Every service can search; fire crews are the fastest at it.
                if (l.Count == 0 && Searching(ri)) l.Add("fire");
            }
            catch { }
            return l;
        }

        public static List<PoliceBase> Assigned(ReportBase rb)
        {
            if (rb == null || rb.assignedTeams == null) return new List<PoliceBase>();
            return rb.assignedTeams.Where(p => p != null).ToList();
        }

        /// <summary>
        /// Units that have arrived. The game moves an arriving unit out of
        /// assignedTeams into the scene's own squad list.
        /// </summary>
        public static List<PoliceBase> OnScene(ReportBase rb)
        {
            try
            {
                var squads = rb != null ? rb.getTeamsOnSite() : null;
                if (squads == null) return new List<PoliceBase>();
                return squads.Where(s => s != null && s.uiElement != null).Select(s => s.uiElement).ToList();
            }
            catch { return new List<PoliceBase>(); }
        }

        /// <summary>"1 unit on the way, 2 at the scene".</summary>
        public static string AssignedSummary(ReportBase rb)
        {
            int way = Assigned(rb).Count, here = OnScene(rb).Count;
            if (way + here == 0) return "no units";
            var parts = new List<string>();
            // "1 unit on the way, 1 at the scene": the noun agrees with the first number, not the total.
            if (way > 0) parts.Add(way + (way == 1 ? " unit" : " units") + " on the way");
            if (here > 0) parts.Add(here + (way > 0 ? "" : here == 1 ? " unit" : " units") + " at the scene");
            return string.Join(", ", parts.ToArray());
        }

        public static string TimeLeft(ReportInstance ri)
        {
            if (ri.timeLeftToReact <= 0f || ri.timeLeftToReact > 100000f) return "";
            return Clock(ri.timeLeftToReact) + " left";
        }

        /// <summary>"Robbery, 12 Main Street, armed suspects, 2 units".</summary>
        public static string Report(ReportBase rb, bool full = false)
        {
            if (rb == null || rb.reportInstance == null) return "";
            var ri = rb.reportInstance;
            bool queued = Gm != null && Gm.queuedReportsList.Contains(ri);
            return Speech.Join(queued ? "new" : "", SearchWord(ri), ReportType(ri), Address(ri), Support.Tag(rb), full ? Needs(ri) : "",
                AssignedSummary(rb), full ? TimeLeft(ri) : "");
        }

        /// <summary>
        /// A search leaves two incidents of one name and address: the area being searched
        /// and, once found, the target itself (somewhere inside that area).
        /// </summary>
        public static string SearchWord(ReportInstance ri)
        {
            if (ri == null || ri.ofType == null) return "";
            if (ri.ofType.type == "marker") return Searching(ri) ? "search area" : "";
            return ri.ofType.type == "search" ? "found" : "";
        }

        public static List<ReportBase> Reports()
        {
            var g = Gm;
            if (g == null) return new List<ReportBase>();
            // A search target ("search" type) stays hidden until a unit finds it; then the
            // game lists it like any incident, and so must this list.
            return g.reportList.Where(r => r != null && r.reportInstance != null && !r.hided).ToList();
        }

        public class Sector
        {
            public string Name;
            public Vector3 World;
            public SearchArea Area;
        }

        /// <summary>
        /// Sectors of every open search area that are not searched yet (the game hides a
        /// cleared one), nearest to the unit first. A unit parked in a sector searches it,
        /// faster than the automatic search from the area's centre.
        /// </summary>
        public static List<Sector> SearchSectors(PoliceBase unit)
        {
            var l = new List<Sector>();
            foreach (var rb in Reports())
            {
                var ri = rb.reportInstance;
                if (!Searching(ri) || rb.searchAreaPanel == null) continue;
                var center = rb.transform.position;
                foreach (var sa in rb.searchAreaPanel.GetComponentsInChildren<SearchArea>(false))
                {
                    var box = sa.GetComponent<BoxCollider2D>();
                    Vector3 at = box != null ? box.bounds.center : sa.transform.position;
                    string dir = Meters(center, at) < 50f ? "" : Direction(center, at);
                    string name = (dir.Length > 0 ? "Search sector " + dir + " of " : "Middle search sector of ") + ReportType(ri);
                    l.Add(new Sector { Name = name, World = at, Area = sa });
                }
            }
            if (unit != null) l = l.OrderBy(s => Meters(unit.transform.position, s.World)).ToList();
            return l;
        }

        // ---------- geometry ----------

        /// <summary>Map space: the node units live under, where local position = latLonToVect.</summary>
        private static Transform MapSpace()
        {
            var g = Gm;
            var map = g != null ? Priv.Map(g) : null;
            return map != null ? map.PoliceNode : null;
        }

        public static float Meters(Transform a, Transform b)
        {
            if (a == null || b == null) return -1f;
            return Meters(a.position, b.position);
        }

        public static float Meters(Vector3 worldA, Vector3 worldB)
        {
            var g = Gm;
            var space = MapSpace();
            if (g == null || g.cityData == null || space == null) return -1f;
            Vector3 pa = space.InverseTransformPoint(worldA), pb = space.InverseTransformPoint(worldB);
            Vector2 la = g.VectToLatLon(pa.x, pa.y), lb = g.VectToLatLon(pb.x, pb.y);
            double lat = (la.y + lb.y) * 0.5 * Math.PI / 180.0;
            double dy = (la.y - lb.y) * 111320.0;
            double dx = (la.x - lb.x) * 111320.0 * Math.Cos(lat);
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        public static string Distance(Transform a, Transform b)
        {
            if (a == null || b == null) return "";
            return Distance(a.position, b.position);
        }

        public static string Distance(Vector3 worldA, Vector3 worldB)
        {
            float m = Meters(worldA, worldB);
            if (m < 0) return "";
            string d = m < 1000f ? (Mathf.Round(m / 50f) * 50f) + " meters" : (m / 1000f).ToString("0.0") + " kilometers";
            string dir = Direction(worldA, worldB);
            return dir.Length > 0 ? d + " " + dir : d;
        }

        public static string Direction(Vector3 worldFrom, Vector3 worldTo)
        {
            var space = MapSpace();
            if (space == null) return "";
            Vector3 d = space.InverseTransformPoint(worldTo) - space.InverseTransformPoint(worldFrom);
            if (d.magnitude < 0.0001f) return "";
            float ang = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
            if (ang < 0) ang += 360f;
            string[] names = { "north", "north east", "east", "south east", "south", "south west", "west", "north west" };
            return names[Mathf.RoundToInt(ang / 45f) % 8];
        }

        public static string Clock(float seconds)
        {
            if (seconds < 0) seconds = 0;
            int m = (int)(seconds / 60f), s = (int)(seconds % 60f);
            string sec = s == 1 ? "1 second" : s + " seconds";
            if (m == 0) return sec;
            string min = m == 1 ? "1 minute" : m + " minutes";
            return s == 0 ? min : min + " " + sec;
        }

        public static string Speed(float mx)
        {
            if (mx <= 0f) return "paused";
            if (mx < 0.5f) return "slow speed";
            if (mx < 1.5f) return "normal speed";
            if (mx < 3f) return "fast speed";
            return "fastest speed";
        }
    }
}
