using System;
using System.Collections.Generic;
using Skyless.Assets.Code.Skyless.Game.Procedural_Generation.SceneBehaviourScripts;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// Where to go first when the way to a place is shut by wreckage and there
    /// is no gun to clear it. A new captain starts unarmed behind such barriers,
    /// and the one open way leads to the wreck a gun can be taken from; a sighted
    /// player sees that way on the screen. The wreck is listed by the scanner
    /// once it has been named.
    /// </summary>
    internal static class Detour
    {
        private const float Range = 8000f;

        private static readonly HashSet<IntPtr> named = new HashSet<IntPtr>();

        /// <summary>The scanner lists it though it is out of sight: the player has been told of it.</summary>
        public static bool Named(DiscoveryBehaviour d) { return named.Contains(d.transform.Pointer); }

        /// <summary>The nearest unsearched wreck that can be flown to from here, or null. length is how far that is to fly.</summary>
        public static Target Find(Vector2 me, out float length)
        {
            length = 0f;
            if (World.Gun != null) return null;
            string why = Pathing.Failure;
            var list = new List<Target>();
            foreach (var d in U.Find<DiscoveryBehaviour>())
            {
                try
                {
                    if (d.BeenUsed || d.IsDockableDiscovery) continue;
                    if (d.gameObject.name.IndexOf("wreck", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    var t = Targets.Of(d);
                    t.Distance = (t.Pos - me).magnitude;
                    if (t.Distance < Range) list.Add(t);
                }
                catch { }
            }
            list.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            Target best = null;
            for (int i = 0; i < list.Count && i < 4; i++)
            {
                if (best != null && list[i].Distance >= length) break;
                var way = Pathing.Plan(me, list[i].Pos, false);
                if (way.Count == 0) continue;
                float l = (way[0] - me).magnitude;
                for (int k = 0; k + 1 < way.Count; k++) l += (way[k + 1] - way[k]).magnitude;
                if (best == null || l < length) { best = list[i]; length = l; }
            }
            Pathing.Failure = why;
            if (best == null) { Log.Info("detour: none of " + list.Count + " wrecks can be reached"); return null; }
            named.Add(best.Key);
            Log.Info("detour: " + best.Name + " at " + best.Pos + ", " + length.ToString("0") + " to fly");
            return best;
        }

        /// <summary>The detour has done its work: a gun is fitted, or the wreck has been searched or is gone.</summary>
        public static bool Done(Target t)
        {
            if (World.Gun != null || t == null || !t.Alive) return true;
            try { var d = t.Source != null ? t.Source.TryCast<DiscoveryBehaviour>() : null; return d != null && d.BeenUsed; } catch { return true; }
        }

        private static float toldAt = -1000f;

        /// <summary>Why the way is shut and where it leads instead. The whole story once; a short form when it was told a moment ago.</summary>
        public static string Words(Target asked, Target first, float length, string leading)
        {
            float now = Time.realtimeSinceStartup;
            bool again = now - toldAt < 180f;
            toldAt = now;
            string to = leading + " to the " + first.Name.ToLowerInvariant() + " first, " + Targets.DistanceWord(length) + ".";
            if (again) return asked.Name + " is shut off by wreckage. " + to;
            return "Wreckage shuts off " + asked.Name + ", and you have no gun to clear it. A wreck can be searched for one. " + to;
        }
    }
}
