using System;
using System.Collections.Generic;
using System.Linq;
using com.jutsugames.operator112.gamelogic;
using com.jutsugames.operator112.gamelogic.incidents;
using com.jutsugames.operator112.gamelogic.onsite;
using com.jutsugames.operator112.units;
using UnityEngine;

namespace AccessibleOperatorII
{
    /// <summary>
    /// A unit's call for help at a scene: another service, transport for suspects or
    /// patients, more firefighters, backup in a fight, a hurt crew member. The game shows
    /// only a short bubble on the map ("Pol. transport needed!"); here each becomes one
    /// spoken report of where, what is needed, what is already coming and the nearest
    /// unit that can help. B takes the player to the newest open request.
    /// </summary>
    internal static class Support
    {
        public enum Kind { Police, Medics, Fire, PoliceTransport, MedicalTransport, Backup, CrewDown }

        internal class Request
        {
            public Scene Scene;
            public Unit Unit;
            public Kind Kind;
            public string Who = "";
            public bool Shots;
            /// <summary>Fire units at the scene when this was asked: one more arriving answers it.</summary>
            public int FireUnits;
            public float At;
        }

        /// <summary>Newest first.</summary>
        private static readonly List<Request> requests = new List<Request>();
        private static readonly Dictionary<string, float> spokenAt = new Dictionary<string, float>();

        /// <summary>
        /// The game repeats a request while it stands (a growing fire every 30 seconds, transport
        /// whenever another suspect is cuffed with no room). Within this time, or while the help
        /// is already on its way, a repeat is logged and not spoken.
        /// </summary>
        private const float RepeatAfter = 60f;

        public static void Clear() { requests.Clear(); spokenAt.Clear(); }

        /// <summary>True when the radio message was a call for help and was spoken here.</summary>
        public static bool Handle(Unit unit, string id)
        {
            Kind kind;
            switch (id)
            {
                case "polreq": kind = Kind.Police; break;
                case "medreq":
                case "doctorNeeded": kind = Kind.Medics; break;
                // Both "send the fire brigade" and "this fire is growing, send more".
                case "fire": kind = Kind.Fire; break;
                case "poltransreq": kind = Kind.PoliceTransport; break;
                case "medtranreq": kind = Kind.MedicalTransport; break;
                case "underfire":
                case "attacked": kind = Kind.Backup; break;
                case "officerdown": kind = Kind.CrewDown; break;
                default: return false;
            }
            if (unit == null || unit.Squad == null) return false;
            var s = GameInfo.AtScene(unit);
            if (s == null || s.Ended || s.IncidentScene == null) return false; // the plain radio line still goes out

            var req = new Request
            {
                Scene = s, Unit = unit, Kind = kind, At = Time.realtimeSinceStartup,
                Shots = id == "underfire",
                FireUnits = Present(s, ManagementObject.ObjectType.FIRE).Count,
                // The hurt member is still in the crew list now, and gone a frame later.
                Who = kind == Kind.CrewDown ? HurtMember(unit) : "",
            };
            requests.RemoveAll(r => r.Scene == s && r.Kind == kind && r.Who == req.Who);
            requests.Insert(0, req);
            if (requests.Count > 30) requests.RemoveAt(requests.Count - 1);

            string key = s.GetInstanceID() + "|" + kind + "|" + req.Who;
            float now = Time.realtimeSinceStartup, at;
            bool repeat = spokenAt.TryGetValue(key, out at);
            if (repeat && (now - at < RepeatAfter || OnTheWay(req).Count > 0))
            {
                Later.Run(() => Log.Write("QUIET", Describe(req)), 3, "support quiet");
                return true;
            }
            spokenAt[key] = now;
            // The game radios first and only then updates the scene (the cuffed suspect, the hurt
            // crew member lying on the ground): count a moment later.
            Later.Run(() =>
            {
                string text = Describe(req);
                RadioLog.Add(text);
                Speech.Queue(text);
            }, 3, "support");
            return true;
        }

        private static string HurtMember(Unit unit)
        {
            try
            {
                var m = unit.Squad.members.Where(x => x != null && x.appearance != null).OrderBy(x => x.hp).FirstOrDefault();
                return m != null ? Speech.Clean(m.appearance.FullName) : "";
            }
            catch { return ""; }
        }

        // ---------------- what is still open ----------------

        private static List<Unit> Present(Scene s, ManagementObject.ObjectType t)
        {
            return s.Onsite == null ? new List<Unit>() : s.Onsite.units.Where(u => u != null && u.Squad != null && u.Squad.Type == t).ToList();
        }

        /// <summary>The service that answers a request.</summary>
        private static ManagementObject.ObjectType Service(Kind k)
        {
            switch (k)
            {
                case Kind.Medics:
                case Kind.MedicalTransport:
                case Kind.CrewDown: return ManagementObject.ObjectType.MEDICAL;
                case Kind.Fire: return ManagementObject.ObjectType.FIRE;
            }
            return ManagementObject.ObjectType.POLICE;
        }

        /// <summary>Would sending this unit answer the request?</summary>
        private static bool Fits(Request r, Unit u)
        {
            if (u == null || u.Squad == null || u.Squad.Type != Service(r.Kind)) return false;
            return r.Kind != Kind.PoliceTransport && r.Kind != Kind.MedicalTransport || GameInfo.Room(u) > 0;
        }

        /// <summary>Units that answer the request and are driving to it.</summary>
        private static List<Unit> OnTheWay(Request r)
        {
            return r.Scene.unitsOnWay.Where(u => u != r.Unit && Fits(r, u)).Distinct().ToList();
        }

        private static bool Still(Request r)
        {
            var s = r.Scene;
            if (s == null || s.Ended || s.Onsite == null || s.IncidentScene == null) return false;
            // Just raised: the scene may not show the need yet (see Handle).
            if (Time.realtimeSinceStartup - r.At < 3f) return true;
            try
            {
                switch (r.Kind)
                {
                    // The tests the game uses to keep its own bubble up.
                    case Kind.Police: return Present(s, ManagementObject.ObjectType.POLICE).Count == 0 && OnsiteLogic.RequiresPolice(s.Onsite);
                    case Kind.Medics: return Present(s, ManagementObject.ObjectType.MEDICAL).Count == 0 && OnsiteLogic.RequiresMedical(s.Onsite);
                    case Kind.PoliceTransport:
                        return GameInfo.Arrested(s) > 0 && !Present(s, ManagementObject.ObjectType.POLICE).Any(u => GameInfo.Room(u) > 0);
                    case Kind.MedicalTransport:
                        return GameInfo.Injured(s) + GameInfo.ToHospital(s) > 0 && !Present(s, ManagementObject.ObjectType.MEDICAL).Any(u => GameInfo.Room(u) > 0);
                    case Kind.Fire:
                        return GameInfo.Count(s, OnsiteItemType.FIRE, OnsiteItemType.TECH) > 0 && Present(s, ManagementObject.ObjectType.FIRE).Count <= r.FireUnits;
                    case Kind.Backup: return GameInfo.Fighting(s) || s.Onsite.units.Any(u => u != null && GameInfo.Status(u) == com.jutsugames.operator112.units.unitStates.UnitStatusType.FIGHTING);
                    case Kind.CrewDown: return GameInfo.Fighting(s) || GameInfo.Injured(s) + GameInfo.ToHospital(s) > 0;
                }
            }
            catch (Exception e) { Log.Error("support still", e); }
            return false;
        }

        /// <summary>Open requests, newest first; settled ones are dropped.</summary>
        public static List<Request> Open()
        {
            if (requests.Count == 0) return new List<Request>();
            requests.RemoveAll(r => !Still(r));
            return requests.ToList();
        }

        public static List<Request> For(Scene s) { return Open().Where(r => r.Scene == s).ToList(); }

        /// <summary>
        /// Services an open request still lacks, which the scene alone does not show: police
        /// besides the crew being shot at, an ambulance for a hurt officer, another fire unit.
        /// </summary>
        public static List<ManagementObject.ObjectType> Gaps(Scene s)
        {
            var gaps = new List<ManagementObject.ObjectType>();
            foreach (var r in For(s))
            {
                var t = Service(r.Kind);
                if (gaps.Contains(t) || OnTheWay(r).Count > 0) continue;
                if (r.Kind == Kind.Backup && Present(s, t).Any(u => u != r.Unit)) continue;
                if (r.Kind == Kind.CrewDown && Present(s, t).Count > 0) continue;
                gaps.Add(t);
            }
            return gaps;
        }

        // ---------------- wording ----------------

        /// <summary>For the incidents list: "requests police transport".</summary>
        public static string Tag(Scene s)
        {
            return string.Join(", ", For(s).Select(KindWords).Distinct().ToArray());
        }

        private static string KindWords(Request r)
        {
            switch (r.Kind)
            {
                case Kind.Police: return "requests police";
                case Kind.Medics: return "requests medics";
                case Kind.Fire: return r.FireUnits > 0 ? "requests more firefighters" : "requests firefighters";
                case Kind.PoliceTransport: return "requests police transport";
                case Kind.MedicalTransport: return "requests medical transport";
                case Kind.Backup: return (r.Shots ? "under fire" : "under attack") + ", requests backup";
                case Kind.CrewDown: return Down(r).ToLowerInvariant();
            }
            return "";
        }

        private static string Down(Request r)
        {
            return r.Unit != null && r.Unit.Squad != null && r.Unit.Squad.Type == ManagementObject.ObjectType.POLICE ? "Officer down" : "Crew member down";
        }

        private static string Name(Request r) { return r.Unit != null && r.Unit.Squad != null ? GameInfo.UnitName(r.Unit) : "A unit"; }

        private static string Place(Scene s) { return Speech.Join(GameInfo.Title(s), GameInfo.Address(s)); }

        /// <summary>One line for the B key: "Unit #3 requests police transport at Vandals, 12 Main Street".</summary>
        public static string Short(Request r)
        {
            if (r.Kind == Kind.Backup) return Name(r) + (r.Shots ? " is under fire at " : " is under attack at ") + Place(r.Scene);
            if (r.Kind == Kind.CrewDown) return Down(r) + ", " + (r.Who.Length > 0 ? r.Who + " of " + Name(r) : Name(r)) + ", at " + Place(r.Scene);
            return Name(r) + " " + KindWords(r) + " at " + Place(r.Scene);
        }

        public static string Describe(Request r)
        {
            var s = r.Scene;
            if (s == null || s.IncidentScene == null) return "";
            string unit = Name(r), place = Place(s);
            var l = new List<string>();
            switch (r.Kind)
            {
                case Kind.Police:
                    l.Add("Support request. " + unit + " needs police at " + place + ".");
                    l.Add(There(s, ManagementObject.ObjectType.POLICE));
                    l.Add(Coming(r, "police unit"));
                    l.Add(Nearest(r, null));
                    break;
                case Kind.Medics:
                    l.Add("Support request. " + unit + " needs medics at " + place + ".");
                    l.Add(There(s, ManagementObject.ObjectType.MEDICAL));
                    l.Add(Coming(r, "ambulance"));
                    l.Add(Nearest(r, RoomWords));
                    break;
                case Kind.Fire:
                    l.Add("Support request. " + unit + (r.FireUnits > 0 ? " needs more firefighters at " + place + ": the fire is growing." : " needs firefighters at " + place + "."));
                    l.Add(Coming(r, r.FireUnits > 0 ? "other fire unit" : "fire unit"));
                    l.Add(Nearest(r, GameInfo.Water));
                    break;
                case Kind.PoliceTransport:
                    l.Add("Support request. " + unit + " needs police transport at " + place + ".");
                    l.Add(Count(Math.Max(1, GameInfo.Arrested(s)), "arrested suspect", "arrested suspects") + " waiting for a police car, and no unit there has room.");
                    l.Add(Coming(r, "police unit with room"));
                    l.Add(Nearest(r, RoomWords));
                    break;
                case Kind.MedicalTransport:
                    l.Add("Support request. " + unit + " needs medical transport at " + place + ".");
                    l.Add(Count(Math.Max(1, GameInfo.Injured(s) + GameInfo.ToHospital(s)), "injured person", "injured people") + " still there, and no ambulance there has room.");
                    l.Add(Coming(r, "ambulance with room"));
                    l.Add(Nearest(r, RoomWords));
                    break;
                case Kind.Backup:
                    l.Add("Support request. " + unit + (r.Shots ? " is under fire at " : " is under attack at ") + place + ".");
                    l.Add(There(s, ManagementObject.ObjectType.POLICE));
                    l.Add(CrewHealth(s));
                    l.Add(Coming(r, "police backup"));
                    l.Add(Nearest(r, null));
                    break;
                case Kind.CrewDown:
                    l.Add(Down(r) + " at " + place + ": " + (r.Who.Length > 0 ? r.Who + " of " + unit : unit) + " is hurt.");
                    int left = 0;
                    try { left = r.Unit.Squad.members.Count(m => m != null && !m.injured && Speech.Clean(m.appearance.FullName) != r.Who); } catch { }
                    l.Add(unit + " has " + left + " crew left" + (GameInfo.Fighting(s) ? " and is still under attack." : "."));
                    l.Add(Coming(r, "ambulance"));
                    l.Add(Nearest(r, RoomWords));
                    break;
            }
            l.Add("B to respond.");
            return string.Join(" ", l.Where(x => !string.IsNullOrEmpty(x)).ToArray());
        }

        /// <summary>"There: 2 suspects and 1 body." for what this service would do at the scene.</summary>
        private static string There(Scene s, ManagementObject.ObjectType t)
        {
            var l = new List<string>();
            Action<int, string, string> add = (n, one, many) => { if (n > 0) l.Add(Count(n, one, many)); };
            if (t == ManagementObject.ObjectType.POLICE)
            {
                add(GameInfo.Count(s, OnsiteItemType.SUSPECT_FIGHTING), "suspect fighting", "suspects fighting");
                add(GameInfo.Count(s, OnsiteItemType.SUSPECT), "suspect", "suspects");
                add(GameInfo.Arrested(s), "arrested suspect", "arrested suspects");
                add(GameInfo.Count(s, OnsiteItemType.BOMB), "bomb", "bombs");
                add(GameInfo.Bodies(s), "body", "bodies");
                if (GameInfo.Count(s, OnsiteItemType.WORK_POLICE) > 0) l.Add("police work");
            }
            else
            {
                add(GameInfo.Count(s, OnsiteItemType.DYING), "person dying", "people dying");
                add(GameInfo.Injured(s) - GameInfo.Count(s, OnsiteItemType.DYING), "injured person", "injured people");
                add(GameInfo.ToHospital(s), "person waiting for hospital", "people waiting for hospital");
                add(GameInfo.Bodies(s), "body", "bodies");
                if (GameInfo.Count(s, OnsiteItemType.WORK_MEDICAL) > 0) l.Add("medical work");
            }
            return l.Count > 0 ? "There: " + And(l) + "." : "";
        }

        private static string CrewHealth(Scene s)
        {
            var parts = new List<string>();
            foreach (var u in Present(s, ManagementObject.ObjectType.POLICE))
            {
                try
                {
                    var hp = u.Squad.members.Where(m => m != null && m.hp > 0f).Select(m => Mathf.RoundToInt(m.hp).ToString()).ToList();
                    if (hp.Count > 0) parts.Add(GameInfo.UnitName(u) + " crew health " + And(hp));
                }
                catch { }
            }
            return parts.Count > 0 ? string.Join("; ", parts.ToArray()) + "." : "";
        }

        /// <summary>"On the way: Unit #4." or "No police backup on the way."</summary>
        private static string Coming(Request r, string what)
        {
            var way = OnTheWay(r).Select(u => GameInfo.UnitName(u)).ToList();
            return way.Count > 0 ? "On the way: " + And(way) + "." : "No " + what + " on the way.";
        }

        private static string RoomWords(Unit u) { return GameInfo.RoomWords(u); }

        /// <summary>"Nearest free: Unit #3, Police van, room for 4, 2.1 kilometers south west."</summary>
        private static string Nearest(Request r, Func<Unit, string> extra)
        {
            var s = r.Scene;
            var u = GameInfo.Units()
                .Where(x => Fits(r, x) && GameInfo.Usable(x) && GameInfo.Free(x) && GameInfo.CantGo(x).Length == 0 && GameInfo.CanReach(x, s) && !GameInfo.OnScene(x, s))
                .OrderBy(x => GameInfo.Meters(x.transform.position, s.transform.position))
                .FirstOrDefault();
            if (u == null) return "No free unit can help right now.";
            return "Nearest free: " + Speech.Join(GameInfo.UnitName(u), GameInfo.VehicleName(u), extra != null ? extra(u) : "",
                GameInfo.Distance(u.transform.position, s.transform.position)) + ".";
        }

        private static string Count(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }

        private static string And(List<string> l)
        {
            if (l.Count <= 1) return l.Count == 1 ? l[0] : "";
            return string.Join(", ", l.Take(l.Count - 1).ToArray()) + " and " + l[l.Count - 1];
        }
    }
}
