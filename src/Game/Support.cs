using System;
using System.Collections.Generic;
using System.Linq;
using Call911.GameLogic;
using Call911.Managers;
using Call911.Police;
using Call911.Report;
using UnityEngine;

namespace AccessibleOperator
{
    /// <summary>
    /// A unit's call for help at a scene: police or medical transport, backup
    /// under fire, officer down. The game shows only a radio bubble on the map
    /// ("Police transport needed!"); here each becomes one spoken report of
    /// where, what is needed, what is already coming and the nearest unit
    /// that can help. B takes the player to the newest open request.
    /// </summary>
    internal static class Support
    {
        public enum Kind { PoliceTransport, MedicalTransport, Backup, OfficerDown }

        internal class Request
        {
            public ReportBase Report;
            public PoliceBase Unit;
            public Kind Kind;
            public string Who = "";
            public float At;
        }

        /// <summary>Newest first.</summary>
        private static readonly List<Request> requests = new List<Request>();
        private static readonly Dictionary<string, float> spokenAt = new Dictionary<string, float>();

        /// <summary>
        /// The game repeats a request while it stands (transport: each time
        /// another suspect is cuffed with no room; backup: each time the
        /// player tries to pull the unit out). Within this time a repeat is
        /// logged, not spoken.
        /// </summary>
        private const float RepeatAfter = 45f;

        public static void Clear() { requests.Clear(); spokenAt.Clear(); }

        /// <summary>True when the radio message was a call for help and was spoken here.</summary>
        public static bool Handle(PoliceBase unit, string textid, bool registered)
        {
            Kind kind;
            switch (textid)
            {
                case "poltransreq": kind = Kind.PoliceTransport; break;
                case "medical": kind = Kind.MedicalTransport; break;
                case "officerdown": kind = Kind.OfficerDown; break;
                case "underfire": kind = Kind.Backup; break;
                default: return false;
            }
            if (unit == null || unit.squad == null) return false;
            var rb = GameInfo.IncidentOf(unit);
            if (rb == null || rb.reportInstance == null) return false; // the plain radio line still goes out

            if (kind == Kind.Backup && !registered)
            {
                // The game's answer to an order to leave while fighting: the unit stays put.
                Remember(rb, unit, kind, "");
                Speak("refuse|" + unit.GetInstanceID(), () => GameInfo.UnitCode(unit.squad) + " can't leave " + Place(rb) + ": it is under fire. B sends backup.");
                return true;
            }

            // Who fell: still in the crew list now, gone a frame later.
            string who = kind == Kind.OfficerDown ? HurtMember(unit) : "";
            var req = Remember(rb, unit, kind, who);
            // The game radios first and only then moves the cuffed suspect or
            // treated injured into the scene's waiting list: count a moment later.
            Speak(Key(req), () => Describe(req));
            return true;
        }

        private static string Key(Request r) { return r.Report.GetInstanceID() + "|" + r.Kind + "|" + r.Who; }

        private static void Speak(string key, Func<string> text)
        {
            float now = Time.realtimeSinceStartup, at;
            if (spokenAt.TryGetValue(key, out at) && now - at < RepeatAfter)
            {
                Later.Run(() => Log.Write("QUIET", text()), 3, "support quiet");
                return;
            }
            spokenAt[key] = now;
            Later.Run(() =>
            {
                string s = text();
                RadioLog.Add(s);
                Speech.Queue(s);
            }, 3, "support");
        }

        private static Request Remember(ReportBase rb, PoliceBase unit, Kind kind, string who)
        {
            requests.RemoveAll(r => r.Report == rb && r.Kind == kind && r.Who == who);
            var req = new Request { Report = rb, Unit = unit, Kind = kind, Who = who, At = Time.realtimeSinceStartup };
            requests.Insert(0, req);
            if (requests.Count > 30) requests.RemoveAt(requests.Count - 1);
            return req;
        }

        private static string HurtMember(PoliceBase unit)
        {
            try
            {
                var m = unit.squad.members.Where(x => x != null && x.fighter != null).OrderBy(x => x.fighter.healthPoints).FirstOrDefault();
                return m != null ? Speech.Clean(m.appearance.name) : "";
            }
            catch { return ""; }
        }

        // ---------------- what is still open ----------------

        private static bool Still(Request r)
        {
            // Just raised: the scene may not show the need yet (see Handle).
            if (Time.realtimeSinceStartup - r.At < 3f) return true;
            var g = GameInfo.Gm;
            if (r.Report == null || r.Report.reportInstance == null || g == null || !g.reportList.Contains(r.Report)) return false;
            var ri = r.Report.reportInstance;
            switch (r.Kind)
            {
                case Kind.PoliceTransport: return GameInfo.Chained(ri) > 0;
                case Kind.MedicalTransport: return GameInfo.ToHospital(ri) > 0;
                case Kind.Backup: return GameInfo.Fighting(ri);
                case Kind.OfficerDown: return GameInfo.Fighting(ri) || GameInfo.Injured(ri) + GameInfo.ToHospital(ri) > 0;
            }
            return false;
        }

        /// <summary>Open requests, newest first; settled ones are dropped.</summary>
        public static List<Request> Open()
        {
            requests.RemoveAll(r => !Still(r));
            return requests.ToList();
        }

        /// <summary>For the incidents list: "requests police transport".</summary>
        public static string Tag(ReportBase rb)
        {
            var kinds = Open().Where(r => r.Report == rb).Select(r => r.Kind).Distinct().ToList();
            if (kinds.Count == 0) return "";
            return string.Join(", ", kinds.Select(KindWords).ToArray());
        }

        private static string KindWords(Kind k)
        {
            switch (k)
            {
                case Kind.PoliceTransport: return "requests police transport";
                case Kind.MedicalTransport: return "requests medical transport";
                case Kind.Backup: return "under fire, requests backup";
                case Kind.OfficerDown: return "officer down";
            }
            return "";
        }

        /// <summary>One line for the B key: "Unit 1 requests police transport at Vandals, 283 Pan American Freeway".</summary>
        public static string Short(Request r)
        {
            string unit = GameInfo.UnitCode(r.Unit != null ? r.Unit.squad : null);
            switch (r.Kind)
            {
                case Kind.PoliceTransport: return unit + " requests police transport at " + Place(r.Report);
                case Kind.MedicalTransport: return unit + " requests medical transport at " + Place(r.Report);
                case Kind.Backup: return unit + " is under fire at " + Place(r.Report);
                case Kind.OfficerDown: return "Officer down" + (r.Who.Length > 0 ? ", " + r.Who + " of " + unit : ", " + unit) + ", at " + Place(r.Report);
            }
            return "";
        }

        private static string Place(ReportBase rb)
        {
            var ri = rb.reportInstance;
            return Speech.Join(GameInfo.ReportType(ri), GameInfo.Address(ri));
        }

        // ---------------- the spoken report ----------------

        private static bool Police(PoliceBase p) { return GameInfo.UnitType(p) == "police"; }
        private static bool Ambulance(PoliceBase p) { return GameInfo.UnitType(p) == "medical"; }

        public static string Describe(Request r)
        {
            var rb = r.Report;
            if (rb == null || rb.reportInstance == null) return Short(r);
            var ri = rb.reportInstance;
            string unit = GameInfo.UnitCode(r.Unit.squad);
            var s = new List<string>();
            switch (r.Kind)
            {
                case Kind.PoliceTransport:
                {
                    int n = Math.Max(1, GameInfo.Chained(ri));
                    s.Add("Support request. " + unit + " needs police transport at " + Place(rb) + ".");
                    s.Add(Count(n, "arrested suspect", "arrested suspects") + " waiting to go to jail, and " + unit + " has no room left.");
                    Func<PoliceBase, bool> fits = p => Police(p) && GameInfo.Room(p, false) > 0;
                    s.Add(Coming(rb, r.Unit, fits, "police unit with room"));
                    s.Add(Nearest(rb, fits, p => "room for " + GameInfo.Room(p, false)));
                    break;
                }
                case Kind.MedicalTransport:
                {
                    int n = Math.Max(1, GameInfo.ToHospital(ri));
                    s.Add("Support request. " + unit + " needs medical transport at " + Place(rb) + ".");
                    s.Add(Count(n, "injured person", "injured people") + " waiting to go to hospital, and " + unit + " has no room left.");
                    Func<PoliceBase, bool> fits = p => Ambulance(p) && GameInfo.Room(p, true) > 0;
                    s.Add(Coming(rb, r.Unit, fits, "ambulance with room"));
                    s.Add(Nearest(rb, fits, p => "room for " + GameInfo.Room(p, true)));
                    break;
                }
                case Kind.Backup:
                {
                    s.Add("Support request. " + unit + " is under fire at " + Place(rb) + ".");
                    int c = GameInfo.Criminals(ri);
                    string armed = Armed(ri);
                    if (c > 0) s.Add(Count(c, "suspect", "suspects") + (armed.Length > 0 ? ", " + armed : "") + ".");
                    s.Add(CrewHealth(rb));
                    s.Add(Coming(rb, r.Unit, Police, "police backup"));
                    s.Add(Nearest(rb, Police, null));
                    break;
                }
                case Kind.OfficerDown:
                {
                    s.Add("Officer down at " + Place(rb) + ": " + (r.Who.Length > 0 ? r.Who + " of " + unit : unit) + " is hurt.");
                    int left = Math.Max(0, r.Unit.squad.members.Count(m => m != null && m.appearance != null && Speech.Clean(m.appearance.name) != r.Who));
                    s.Add(unit + " has " + Count(left, "officer", "officers") + " left" + (GameInfo.Fighting(ri) ? " and is still under fire." : "."));
                    s.Add(Coming(rb, r.Unit, Ambulance, "ambulance"));
                    s.Add(Nearest(rb, Ambulance, null));
                    break;
                }
            }
            s.Add("B to respond.");
            return string.Join(" ", s.Where(x => !string.IsNullOrEmpty(x)).ToArray());
        }

        private static string Armed(ReportInstance ri)
        {
            try
            {
                if (ri.ofType.crimanlsArmed > 0.6f) return "armed";
                if (ri.ofType.crimanlsArmed > 0.3f) return "possibly armed";
            }
            catch { }
            return "";
        }

        private static string CrewHealth(ReportBase rb)
        {
            var parts = new List<string>();
            foreach (var p in GameInfo.OnScene(rb))
            {
                var hp = p.squad.members.Where(m => m != null && m.fighter != null).Select(m => Mathf.RoundToInt(m.fighter.healthPoints).ToString()).ToArray();
                if (hp.Length == 0) continue;
                parts.Add(GameInfo.UnitCode(p.squad) + " crew health " + And(hp));
            }
            return parts.Count > 0 ? string.Join("; ", parts.ToArray()) + "." : "";
        }

        /// <summary>"On the way: Unit 4." / "No police backup on the way."</summary>
        private static string Coming(ReportBase rb, PoliceBase self, Func<PoliceBase, bool> fits, string what)
        {
            var way = GameInfo.Assigned(rb).Where(p => p != self && fits(p)).Select(p => GameInfo.UnitCode(p.squad)).ToArray();
            return way.Length > 0 ? "On the way: " + And(way) + "." : "No " + what + " on the way.";
        }

        /// <summary>"Nearest free: Unit 3, police van, room for 4, 2.1 kilometers south west."</summary>
        private static string Nearest(ReportBase rb, Func<PoliceBase, bool> fits, Func<PoliceBase, string> extra)
        {
            var p = GameInfo.Units()
                .Where(u => fits(u) && GameInfo.Available(u) && !GameInfo.OnIncident(u, rb))
                .OrderBy(u => GameInfo.Meters(u.transform, rb.transform))
                .FirstOrDefault();
            if (p == null) return "No free unit can help right now.";
            return "Nearest free: " + Speech.Join(GameInfo.UnitCode(p.squad), GameInfo.VehicleName(p), extra != null ? extra(p) : "",
                GameInfo.Distance(p.transform, rb.transform)) + ".";
        }

        private static string Count(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }

        private static string And(string[] items)
        {
            if (items.Length <= 1) return items.Length == 1 ? items[0] : "";
            return string.Join(", ", items.Take(items.Length - 1).ToArray()) + " and " + items[items.Length - 1];
        }
    }
}
