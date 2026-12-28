using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Godot;
using gih;

namespace DarkestUnderworlds.Access
{
    /// <summary>The quest map (Underworld popup, Map tab) as a list of places along the route.</summary>
    internal static class MapText
    {
        private static readonly Regex CamelSplit = new Regex("(?<=[a-z])(?=[A-Z])", RegexOptions.Compiled);

        public static List<string> Route(Node questMap)
        {
            var stops = new List<string>();
            var glue = questMap.GetNodeOrNull<MapGlue>("Glue");
            if (glue == null) return stops;
            Beat here = null;
            try { here = Game.current?.currentBeat; } catch { }

            Godot.Collections.Array<Godot.Collections.Dictionary> beats;
            try { beats = glue.KnownBeatsForQuest(); }
            catch (Exception ex)
            {
                Log.Exception("KnownBeatsForQuest", ex);
                return stops;
            }

            string previous = null;
            foreach (var d in beats)
            {
                string name = "";
                if (d.ContainsKey("label")) name = d["label"].AsString().Replace("\n", " ");
                else if (d.ContainsKey("symbol")) name = SymbolName(d["symbol"].AsString());
                name = TextUtil.ForSpeech(name);
                if (name.Length == 0 || name == previous) continue;
                previous = name;

                bool isHere = here != null && d.ContainsKey("x") && d.ContainsKey("y") &&
                              Math.Abs(d["x"].AsSingle() - here.location.x) < 0.01f &&
                              Math.Abs(d["y"].AsSingle() - here.location.y) < 0.01f;
                stops.Add(TextUtil.Join(name,
                    d.ContainsKey("visited") ? "visited" : "",
                    isHere ? "you are here" : "",
                    d.ContainsKey("fork") ? "the road forks" : ""));
            }
            if (stops.Count > 0) stops[0] = "Route: " + stops[0];
            return stops;
        }

        /// <summary>
        /// The map's name for where the story is now: the named place there, or else the nearest
        /// named place ("near Hungry Sea"); "" when nothing is known yet.
        /// </summary>
        public static string CurrentPlace()
        {
            try
            {
                Game g = Game.current;
                Beat here = g?.currentBeat;
                if (here == null) return "";
                string nearest = "";
                double best = double.MaxValue;
                foreach (Beat b in g.quest.knownBeats)
                {
                    var d = b.Dict(0);
                    string name = d.ContainsKey("label") ? TextUtil.ForSpeech(d["label"].AsString().Replace("\n", " "))
                        : d.ContainsKey("symbol") ? SymbolName(d["symbol"].AsString()) : "";
                    if (name.Length == 0) continue;
                    double dx = b.location.x - here.location.x, dy = b.location.y - here.location.y;
                    double dist = Math.Sqrt(dx * dx + dy * dy);
                    if (dist < 0.01) return name;
                    if (dist < best)
                    {
                        best = dist;
                        nearest = name;
                    }
                }
                return nearest.Length > 0 ? "near " + nearest : "";
            }
            catch (Exception ex) { Log.Exception("CurrentPlace", ex); }
            return "";
        }

        /// <summary>"GateOfDawn" as "Gate of Dawn"; map decorations (names starting with _) are not places.</summary>
        private static string SymbolName(string symbol)
        {
            if (string.IsNullOrEmpty(symbol) || symbol.StartsWith("_")) return "";
            string s = CamelSplit.Replace(symbol, " ");
            return s.Replace(" Of ", " of ").Replace(" The ", " the ");
        }
    }
}
