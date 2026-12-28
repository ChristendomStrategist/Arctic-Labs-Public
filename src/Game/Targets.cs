using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Skyless.Assets.Code.Skyless.Game.Procedural_Generation.SceneBehaviourScripts;
using UnityEngine;

namespace DarkestSkies
{
    internal enum Kind { Port, Place, Discovery, Ship }

    /// <summary>Something in the sky the scanner can name and the autopilot can fly to.</summary>
    internal class Target
    {
        public string Name;
        public Kind Kind;
        public Transform T;
        public Vector2 Fixed;
        public bool Discovered;
        public bool Hostile;
        public string Note;
        public Component Source;
        public float Distance;

        public IntPtr Key { get { try { return T != null ? T.Pointer : IntPtr.Zero; } catch { return IntPtr.Zero; } } }

        public bool Alive
        {
            get { try { return T != null && T.gameObject != null && T.gameObject.activeInHierarchy; } catch { return false; } }
        }

        public Vector2 Pos { get { if (Alive) { try { Fixed = T.position; } catch { } } return Fixed; } }
    }

    /// <summary>
    /// Gathers the scanner's list. Ports are always listed (they are what the
    /// chart is for); places, discoveries and ships only once within sight
    /// range, roughly what a sighted player sees on screen, or once found.
    /// </summary>
    internal static class Targets
    {
        public static string KindName(Kind k)
        {
            switch (k)
            {
                case Kind.Port: return "port";
                case Kind.Place: return "place";
                case Kind.Discovery: return "discovery";
                default: return "ship";
            }
        }

        public static string KindPlural(Kind? k)
        {
            if (k == null) return "Everything";
            switch (k.Value)
            {
                case Kind.Port: return "Ports";
                case Kind.Place: return "Places";
                case Kind.Discovery: return "Discoveries";
                default: return "Ships";
            }
        }

        public static List<Target> Gather(Kind? only)
        {
            var list = new List<Target>();
            var player = World.Player;
            if (player == null) return list;
            Vector2 me = World.Pos;
            float sight = Settings.SightRange.Value;
            var portNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // A place's name is written in the sky some way off from the thing itself. When that thing
            // is a discovery, the discovery stands for both: flying to the words ends at nothing.
            var signs = new Dictionary<IntPtr, bool>();    // discovery -> its sign has been found
            var signed = new HashSet<IntPtr>();            // signs a discovery stands for
            if (only != Kind.Port && only != Kind.Ship)
            {
                var labels = U.Find<LabelBehavior>();
                foreach (var d in U.Find<DiscoveryBehaviour>())
                    foreach (var l in labels)
                        if (SameName(d.LandmarkName, l.LandmarkName) && ((Vector2)(d.transform.position - l.transform.position)).magnitude < 1000f)
                        {
                            signs[d.Pointer] = World.SafeDiscovered(l);
                            signed.Add(l.Pointer);
                        }
            }

            if (only == null || only == Kind.Port || only == Kind.Place)
            {
                foreach (var p in U.Find<PortBehaviour>())
                {
                    string n = p.LandmarkName;
                    if (string.IsNullOrEmpty(n)) n = Clean(p.gameObject.name);
                    portNames.Add(n);
                    if (only != null && only != Kind.Port) continue;
                    list.Add(new Target { Name = n, Kind = Kind.Port, T = p.transform, Source = p, Discovered = World.SafeDiscovered(p) });
                }
            }

            if (only == null || only == Kind.Place)
            {
                foreach (var l in U.Find<LabelBehavior>())
                {
                    string n = l.LandmarkName;
                    if (string.IsNullOrEmpty(n)) { try { n = l.textmeshPro != null ? l.textmeshPro.text : null; } catch { } }
                    if (string.IsNullOrEmpty(n) || portNames.Contains(n) || signed.Contains(l.Pointer)) continue;
                    bool found = World.SafeDiscovered(l);
                    var t = new Target { Name = Speech.Clean(n), Kind = Kind.Place, T = l.transform, Source = l, Discovered = found };
                    if (found || Dist(me, t) <= sight) list.Add(t);
                }
                foreach (var s in U.Find<SpectacleBehaviour>())
                {
                    string n = s.LandmarkName;
                    if (string.IsNullOrEmpty(n)) n = Clean(s.gameObject.name);
                    var t = new Target { Name = n, Kind = Kind.Place, T = s.transform, Source = s, Discovered = World.SafeDiscovered(s) };
                    if (Dist(me, t) <= sight) list.Add(t);
                }
            }

            if (only == null || only == Kind.Discovery)
            {
                foreach (var d in U.Find<DiscoveryBehaviour>())
                {
                    bool signFound;
                    if (((Vector2)d.transform.position - me).magnitude > sight && !Detour.Named(d) && !(signs.TryGetValue(d.Pointer, out signFound) && signFound)) continue;
                    list.Add(Of(d));
                }
            }

            if (only == null || only == Kind.Ship)
            {
                IntPtr playerGo = player.gameObject.Pointer;
                foreach (var a in U.Find<AgentController>())
                {
                    var t = new Target { Kind = Kind.Ship, T = a.transform, Source = a };
                    if (Dist(me, t) > sight) continue;
                    t.Name = ShipName(a);
                    t.Hostile = IsHostile(a, playerGo);
                    list.Add(t);
                }
            }

            foreach (var t in list) t.Distance = (t.Pos - me).magnitude;
            list.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            return list;
        }

        public static Target Of(DiscoveryBehaviour d)
        {
            var t = new Target { Kind = Kind.Discovery, T = d.transform, Source = d, Discovered = World.SafeDiscovered(d) };
            t.Name = string.IsNullOrEmpty(d.LandmarkName) ? Clean(d.gameObject.name) : d.LandmarkName;
            if (t.Name.EndsWith(" Discovery", StringComparison.OrdinalIgnoreCase)) t.Name = t.Name.Substring(0, t.Name.Length - 10);
            try { if (d.BeenUsed) t.Note = "explored"; } catch { }
            return t;
        }

        private static float Dist(Vector2 me, Target t) { return (t.Pos - me).magnitude; }

        /// <summary>"The Blue Kingdom Transit Relay" and "Blue Kingdom Transit Relay".</summary>
        private static bool SameName(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            return string.Equals(Bare(a), Bare(b), StringComparison.OrdinalIgnoreCase);
        }

        private static string Bare(string s)
        {
            s = Speech.Clean(s);
            return s.StartsWith("The ", StringComparison.OrdinalIgnoreCase) ? s.Substring(4) : s;
        }

        public static string ShipName(AgentController a)
        {
            string n = null, type = null;
            try { n = a._vesselName; } catch { }
            try { var v = a.VesselNameScript; if (v != null && v.Type != null) type = Speech.Clean(v.Type.text); } catch { }
            if (!string.IsNullOrEmpty(n) && !string.IsNullOrEmpty(type)) return n + ", " + type;
            if (!string.IsNullOrEmpty(n)) return n;
            if (!string.IsNullOrEmpty(type)) return type;
            Transform r = a.transform;
            // The controller sometimes sits on a child ("Motor") of the named ship object.
            while (r.parent != null && (r.name == "Motor" || r.name.StartsWith("Agent", StringComparison.Ordinal))) r = r.parent;
            return Clean(r.name);
        }

        public static bool IsHostile(AgentController a, IntPtr playerGo)
        {
            try
            {
                var o = a.CurrentOpponent;
                if (o != null && o.Pointer == playerGo) return true;
            }
            catch { }
            try { if (a._inAggroPool) return true; } catch { }
            return false;
        }

        private static readonly Regex Noise = new Regex(@"\(Clone\)|\([^)]*\)|\b(discovery|foresty|snowy|minor|prefab)\b|\b[A-F]\b|\b\w*_\w*\b", RegexOptions.IgnoreCase);
        private static readonly Regex Camel = new Regex(@"(?<=[a-z])(?=[A-Z])");

        /// <summary>"Fragment of the Past Foresty minor discovery(Clone)" becomes "Fragment of the Past".</summary>
        public static string Clean(string goName)
        {
            if (string.IsNullOrEmpty(goName)) return "Unknown";
            string s = Noise.Replace(goName, " ");
            s = Camel.Replace(s, " ");
            s = Regex.Replace(s, @"\s+", " ").Trim(' ', '-');
            if (s.Length == 0) return "Unknown";
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        // --- words ---

        private static readonly string[] Points = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };

        public static string CompassWord(float bearing)
        {
            int i = Mathf.RoundToInt(bearing / 45f) % 8;
            if (i < 0) i += 8;
            return Points[i];
        }

        /// <summary>Clock position relative to the locomotive's nose: 12 is dead ahead.</summary>
        public static string Clock(float bearing, float heading)
        {
            float rel = Mathf.DeltaAngle(heading, bearing);
            int h = Mathf.RoundToInt(rel / 30f);
            if (h <= 0) h += 12;
            return h + " o'clock";
        }

        public static string DistanceWord(float d)
        {
            if (d < 60f) return "here";
            int r = d < 1000f ? Mathf.RoundToInt(d / 10f) * 10 : Mathf.RoundToInt(d / 50f) * 50;
            return r.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>"New Winchester, port, 2,050, south, 6 o'clock".</summary>
        public static string Describe(Target t, bool withKind)
        {
            Vector2 me = World.Pos;
            Vector2 d = t.Pos - me;
            float dist = d.magnitude;
            var parts = new List<string> { t.Name };
            if (withKind) parts.Add(t.Hostile ? "hostile ship" : KindName(t.Kind));
            if (!string.IsNullOrEmpty(t.Note)) parts.Add(t.Note);
            if (!t.Alive && t.T != null) parts.Add("gone");
            parts.Add(DistanceWord(dist));
            if (dist >= 60f)
            {
                float b = World.Compass(d);
                parts.Add(CompassWord(b));
                parts.Add(Clock(b, World.Heading));
            }
            return string.Join(", ", parts);
        }
    }
}
