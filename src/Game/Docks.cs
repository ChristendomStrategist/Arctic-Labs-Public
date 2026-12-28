using System;
using Skyless.Assets.Code.Skyless.Game.Procedural_Generation.SceneBehaviourScripts;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// Dock geometry. Every port has a trigger the locomotive must sit in,
    /// lined up with the slot between the dock arms, before the game offers
    /// to dock. The trigger's long axis is the slot; the autopilot comes in
    /// along it from whichever end is open and nearer.
    /// </summary>
    internal static class Docks
    {
        public class Slot
        {
            public Collider2D Trigger;
            public Vector2 Center;
            public Vector2 Axis;      // unit, along the slot
            public float HalfLength;  // world units, centre to slot end
        }

        public static Slot For(Target t)
        {
            if (t == null || t.Kind != Kind.Port || t.Source == null) return null;
            try
            {
                var port = t.Source.TryCast<PortBehaviour>();
                if (port == null) return null;
                foreach (var c in U.All<Collider2D>(port.gameObject))
                {
                    if (!c.isTrigger || !c.enabled) continue;
                    var tr = c.transform;
                    Vector2 size;
                    var box = c.TryCast<BoxCollider2D>();
                    var cap = c.TryCast<CapsuleCollider2D>();
                    if (box != null) size = box.size;
                    else if (cap != null) size = cap.size;
                    else continue;
                    Vector3 sc = tr.lossyScale;
                    float lx = Mathf.Abs(size.x * sc.x), ly = Mathf.Abs(size.y * sc.y);
                    Vector2 axis = lx >= ly ? (Vector2)tr.right : (Vector2)tr.up;
                    return new Slot { Trigger = c, Center = c.bounds.center, Axis = axis.normalized, HalfLength = Mathf.Max(lx, ly) / 2f };
                }
            }
            catch (Exception e) { Log.Error("dock slot", e); }
            return null;
        }

        /// <summary>The point to route to: outside the nearer open end of a dock's slot, or the target itself.</summary>
        public static Vector2 ApproachGoal(Target t)
        {
            var s = For(t);
            if (s == null) return t.Pos;
            return Entry(s, World.Pos);
        }

        public static Vector2 Entry(Slot s, Vector2 from)
        {
            float off = s.HalfLength + 220f;
            Vector2 a = s.Center + s.Axis * off, b = s.Center - s.Axis * off;
            bool aFree = Free(a), bFree = Free(b);
            if (aFree && !bFree) return a;
            if (bFree && !aFree) return b;
            return (a - from).sqrMagnitude <= (b - from).sqrMagnitude ? a : b;
        }

        private static bool Free(Vector2 p)
        {
            bool hit = Physics2D.queriesHitTriggers;
            try
            {
                Physics2D.queriesHitTriggers = false;
                return Physics2D.OverlapCircle(p, Pathing.Clearance, Obstacles.Mask) == null;
            }
            finally { Physics2D.queriesHitTriggers = hit; }
        }

        public static bool Inside(Slot s, Vector2 p)
        {
            try { return s.Trigger != null && s.Trigger.OverlapPoint(p); } catch { return false; }
        }
    }
}
