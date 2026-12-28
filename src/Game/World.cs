using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Skyless.Assets.Code.Skyless.Game.Enums;
using Skyless.Assets.Code.Skyless.Game.PlayerInput;
using Skyless.Assets.Code.Skyless.Game.Procedural_Generation.SceneBehaviourScripts;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// The player's locomotive and what flies around it. The sky is a 2D plane
    /// (x east, y north); the camera looks straight down with north up.
    /// </summary>
    internal static class World
    {
        private static PlayerController player;
        private static float nextLook;

        /// <summary>The live player controller, or null on menus and while loading.</summary>
        public static PlayerController Player
        {
            get
            {
                if (player != null)
                {
                    try { if (player.gameObject != null && player.isActiveAndEnabled) return player; }
                    catch { }
                    player = null;
                }
                float now = Time.realtimeSinceStartup;
                if (now < nextLook) return null;
                nextLook = now + 0.5f;
                try { player = U.FindOne<PlayerController>(); } catch { player = null; }
                return player;
            }
        }

        public static Vector2 Pos { get { var p = Player; return p == null ? Vector2.zero : (Vector2)p.transform.position; } }

        /// <summary>Compass heading of the locomotive's nose, 0 north, clockwise.</summary>
        public static float Heading
        {
            get
            {
                var p = Player;
                if (p == null) return 0f;
                Vector2 f = Forward(p.transform);
                return Compass(f);
            }
        }

        public static Vector2 Forward(Transform t) { return t.up; }

        /// <summary>Compass bearing of a direction vector, 0 north, clockwise.</summary>
        public static float Compass(Vector2 d)
        {
            float a = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
            return a < 0 ? a + 360f : a;
        }

        public static Vector2 Velocity
        {
            get
            {
                var p = Player;
                if (p == null) return Vector2.zero;
                try { var rb = p.ActorRb; return rb == null ? Vector2.zero : rb.velocity; } catch { return Vector2.zero; }
            }
        }

        public static DockingState Docking
        {
            get { var p = Player; try { return p == null ? DockingState.Undocked : p.DockingState; } catch { return DockingState.Undocked; } }
        }

        private static Skyless.Assets.Code.Skyless.Game.Services.GameState state;

        /// <summary>The loading screen is still up. The sky is already behind it, but the game takes no controls yet.</summary>
        public static bool Loading
        {
            get
            {
                var p = Player;
                if (p == null) return false;
                try
                {
                    if (state == null) state = p._gameState.TryCast<Skyless.Assets.Code.Skyless.Game.Services.GameState>();
                    return state != null && state.LoadingGame.Value;
                }
                catch { state = null; return false; }
            }
        }

        /// <summary>Flying freely: the locomotive exists, the game has finished loading, and it is not docked or docking.</summary>
        public static bool Flying { get { return Player != null && Docking == DockingState.Undocked && !Loading; } }

        /// <summary>Feeds a movement value to the locomotive as if the keys were held this frame.</summary>
        /// <summary>Which fire control shoots a gun or rockets (not a ram), or null when unarmed.</summary>
        /// <summary>The slot holding a gun: true primary, false secondary, null when the locomotive has none.</summary>
        public static bool? Gun
        {
            get
            {
                var p = Player;
                if (p == null) return null;
                try
                {
                    if (Shoots(p.PrimaryWeapon)) return true;
                    if (Shoots(p.SecondaryWeapon)) return false;
                }
                catch { }
                return null;
            }
        }

        /// <summary>
        /// Fires the weapon in a slot, as the game's fire button does, when it is ready.
        /// Feeding Fire1 through OnInputUpdate does not shoot; FireWeapon does.
        /// </summary>
        public static int ShotsFired;

        private static string HeatText()
        {
            int pct; bool over;
            return Flight.HeatState(out pct, out over) ? pct + "%" + (over ? " OVER" : "") : "none";
        }

        /// <summary>Set when the last Fire held back because the shot would have overheated the engine.</summary>
        public static bool TooHot;

        /// <summary>
        /// Fires one shot if the gun is ready. Holds back a shot that would push the heat
        /// to the top, which costs hull: a sighted player eases off when the bar is nearly full.
        /// </summary>
        public static bool Fire(bool primary)
        {
            var p = Player;
            if (p == null) return false;
            TooHot = false;
            try
            {
                var a = primary ? p.PrimaryWeapon : p.SecondaryWeapon;
                if (a == null || a.WeaponCoolingdown) return false;
                int pct, max; bool over;
                if (Flight.HeatState(out pct, out over, out max))
                {
                    int add = max > 0 ? Mathf.CeilToInt(a.HeatIncrease * 100f / max) : 0;
                    if (over || pct + add >= 98) { TooHot = true; return false; }
                }
                p.FireWeapon(primary);
                ShotsFired++;
                return true;
            }
            catch (Exception e) { Log.Error("fire: " + e.Message); return false; }
        }

        private static bool Shoots(Skyless.Assets.Code.Skyless.Game.Weapons.Armament a)
        {
            if (a == null) return false;
            var c = a.Category;
            return c == Skyless.Assets.Code.Skyless.Game.Weapons.ArmamentCategory.Ranged || c == Skyless.Assets.Code.Skyless.Game.Weapons.ArmamentCategory.Rocket;
        }

        public static void Drive(ControlOption option, float velocity)
        {
            var p = Player;
            if (p == null) return;
            p.OnInputUpdate(new ControlVelocity(option, velocity, Time.deltaTime));
        }

        public static void Probe()
        {
            var p = Player;
            if (p == null) { Log.Write("CMD ", "ship: none"); return; }
            var t = p.transform;
            var sb = new StringBuilder();
            sb.Append("ship pos=").Append(t.position).Append(" euler=").Append(t.eulerAngles)
              .Append(" up=").Append((Vector2)t.up).Append(" right=").Append((Vector2)t.right)
              .Append(" vel=").Append(Velocity).Append(" heading=").Append(Heading.ToString("0"))
              .Append(" dock=").Append(Docking);
            try { sb.Append(" momentum=").Append(p.CurrentMomentum).Append(" region=").Append(p._currentRegion).Append(" cruise=").Append(p._cruiseControlEnabled).Append(" lights=").Append(p._lightsOn).Append(" heat=").Append(HeatText()).Append(" terrorState=").Append(p._terrorState); }
            catch (Exception e) { sb.Append(" (" + e.Message + ")"); }
            try
            {
                var w1 = p.PrimaryWeapon; var w2 = p.SecondaryWeapon;
                sb.Append(" primary=").Append(w1 != null ? w1.name + " range=" + w1.MaximumRange + " cat=" + w1.Category + " cd=" + w1.Cooldown + " spd=" + w1.Speed + " dmg=" + w1.Damage + " n=" + w1.NumberOfProjectiles : "none")
                  .Append(" secondary=").Append(w2 != null ? w2.name + " range=" + w2.MaximumRange + " cat=" + w2.Category : "none")
                  .Append(" firing=").Append(p.FiringPrimaryWeapon).Append('/').Append(p.FiringSecondaryWeapon); }
            catch (Exception e) { sb.Append(" (" + e.Message + ")"); }
            try { var cam = Camera.main; if (cam != null) sb.Append(" cam=").Append(cam.name).Append(" ortho=").Append(cam.orthographic).Append(" size=").Append(cam.orthographicSize.ToString("0")).Append(" aspect=").Append(cam.aspect.ToString("0.00")).Append(" campos=").Append(cam.transform.position); }
            catch (Exception e) { sb.Append(" cam(" + e.Message + ")"); }
            Log.Write("CMD ", sb.ToString());
        }

        public static void DumpThings()
        {
            var sb = new StringBuilder();
            Vector2 me = Pos;
            foreach (var l in U.Find<LandmarkBehaviour>())
            {
                Vector2 at = l.transform.position;
                sb.Append(Ui.TypeName(l)).Append(" '").Append(l.LandmarkName).Append("' icon=").Append(l.IconType)
                  .Append(" found=").Append(SafeDiscovered(l)).Append(" d=").Append((at - me).magnitude.ToString("0"))
                  .Append(" brg=").Append(Compass(at - me).ToString("0")).Append(" go=").Append(Ui.Path(l.transform)).AppendLine();
                string desc = l.LandmarkDescription;
                if (!string.IsNullOrEmpty(desc)) sb.Append("    ").Append(desc.Replace("\n", " ")).AppendLine();
            }
            foreach (var a in U.Find<AgentController>())
            {
                Vector2 at = a.transform.position;
                string opp = "";
                try { opp = a.CurrentOpponent == null ? "" : a.CurrentOpponent.name; } catch { }
                sb.Append("Agent '").Append(a._vesselName).Append("' go=").Append(a.gameObject.name)
                  .Append(" hull=").Append(a.CurrentHull.ToString("0")).Append("/").Append(a.MaxHull.ToString("0"))
                  .Append(" opp=").Append(opp).Append(" tranquil=").Append(a._tranquil)
                  .Append(" d=").Append((at - me).magnitude.ToString("0")).Append(" brg=").Append(Compass(at - me).ToString("0")).AppendLine();
            }
            string path = Path.Combine(Log.GameRoot, "DarkestSkies.dump.things.txt");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            Log.Write("CMD ", "things -> " + path);
        }

        /// <summary>dev: layer names and the colliders within a radius of the ship.</summary>
        public static void DumpColliders(string arg)
        {
            float r = 800f;
            if (arg.Length > 0) float.TryParse(arg, out r);
            var sb = new StringBuilder();
            for (int i = 0; i < 32; i++)
            {
                string n = LayerMask.LayerToName(i);
                if (!string.IsNullOrEmpty(n)) sb.Append("layer ").Append(i).Append(' ').Append(n).AppendLine();
            }
            Vector2 me = Pos;
            var hits = Physics2D.OverlapCircleAll(me, r);
            var seen = new Dictionary<string, int>();
            foreach (var c in hits)
            {
                if (c == null) continue;
                string key = LayerMask.LayerToName(c.gameObject.layer) + " trig=" + c.isTrigger + " " + Ui.TypeName(c) + " " + Ui.Path(c.transform);
                Vector2 cp = c.ClosestPoint(me);
                sb.Append(key).Append(" d=").Append((cp - me).magnitude.ToString("0")).Append(" brg=").Append(Compass(cp - me).ToString("0"))
                  .Append(" bounds=").Append(c.bounds.center).Append(' ').Append(c.bounds.size);
                var poly = c.TryCast<PolygonCollider2D>();
                if (poly != null) sb.Append(" paths=").Append(poly.pathCount).Append(" points=").Append(poly.GetTotalPointCount());
                sb.Append(" overlapsMe=").Append(c.OverlapPoint(me)).AppendLine();
            }
            string path = Path.Combine(Log.GameRoot, "DarkestSkies.dump.colliders.txt");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            Log.Write("CMD ", "colliders " + hits.Length + " -> " + path);
        }

        /// <summary>dev: every port's position and colliders, and the locomotive's own collider size.</summary>
        public static void DumpPorts()
        {
            var sb = new StringBuilder();
            var p = Player;
            if (p != null)
                foreach (var c in U.InChildren<Collider2D>(p, true))
                    sb.Append("SHIP ").Append(Ui.TypeName(c)).Append(" trig=").Append(c.isTrigger).Append(" bounds=").Append(c.bounds.center).Append(' ').Append(c.bounds.size).Append(' ').Append(Ui.Path(c.transform)).AppendLine();
            foreach (var port in U.Find<PortBehaviour>())
            {
                sb.Append("PORT '").Append(port.LandmarkName).Append("' pos=").Append(port.transform.position).Append(" major=").Append(port.IsMajorPort).Append(" platform=").Append(port.IsPlatform).Append(' ').Append(Ui.Path(port.transform)).AppendLine();
                Transform root = port.transform.parent != null ? port.transform.parent : port.transform;
                foreach (var c in U.InChildren<Collider2D>(root, true))
                    sb.Append("   ").Append(Ui.TypeName(c)).Append(" ").Append(LayerMask.LayerToName(c.gameObject.layer)).Append(" trig=").Append(c.isTrigger).Append(" on=").Append(c.enabled && c.gameObject.activeInHierarchy)
                      .Append(" center=").Append(c.bounds.center).Append(" size=").Append(c.bounds.size).Append(' ').Append(Ui.Path(c.transform)).AppendLine();
            }
            string path = Path.Combine(Log.GameRoot, "DarkestSkies.dump.ports.txt");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            Log.Write("CMD ", "ports -> " + path);
        }

        public static bool SafeDiscovered(LandmarkBehaviour l)
        {
            try { var r = l.IsDiscovered; return r != null && r.Value; } catch { return false; }
        }

        // --- dev: hold a movement axis for a while ---
        private static ControlOption driveOpt;
        private static float driveVel, driveUntil;

        public static void StartDrive(string arg)
        {
            var a = arg.Split(' ');
            driveOpt = (ControlOption)Enum.Parse(typeof(ControlOption), a[0], true);
            driveVel = float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture);
            driveUntil = Time.realtimeSinceStartup + int.Parse(a[2]) / 1000f;
        }

        public static void Tick()
        {
            if (driveUntil > 0 && Time.realtimeSinceStartup < driveUntil) Drive(driveOpt, driveVel);
            else driveUntil = 0;
            BlindPilot.Tick();
        }

        /// <summary>Forward thrust is being asked for: W, cruise control, or a test drive.</summary>
        public static bool Thrusting
        {
            get
            {
                if (Input.GetKey(KeyCode.W) || BlindPilot.Thrusting) return true;
                if (driveUntil > 0 && driveOpt == ControlOption.Vertical && driveVel > 0f) return true;
                try { var p = Player; return p != null && p._cruiseControlEnabled; } catch { return false; }
            }
        }

        /// <summary>Degrees a second the nose is turning, to the right when positive.</summary>
        public static float TurnRate
        {
            get { try { var rb = Player.ActorRb; return rb == null ? 0f : -rb.angularVelocity; } catch { return 0f; } }
        }
    }
}
