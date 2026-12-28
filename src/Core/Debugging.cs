using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Skyless.Assets.Code.Skyless.Game.Enums;
using Skyless.Assets.Code.Skyless.Game.PlayerInput;
using Skyless.Assets.Code.Skyless.Game.Procedural_Generation.SceneBehaviourScripts;
using Skyless.Assets.Code.Skyless.Game.Spawning;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>Dev-channel inspection commands that read game objects through IL2CPP reflection.</summary>
    internal static class Debugging
    {
        public static bool Run(string cmd, string arg)
        {
            switch (cmd)
            {
                case "find": Find(arg); return true;
                case "props": Props(arg); return true;
                case "ship": World.Probe(); return true;
                case "things": World.DumpThings(); return true;
                case "drive": World.StartDrive(arg); return true;
                case "colliders": World.DumpColliders(arg); return true;
                case "path": Pathing.Probe(); return true;
                case "blind": BlindPilot.Start(arg); return true;
                case "warm":
                    {
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        Log.Write("CMD ", "scenery: " + SceneGrid.Count() + " solid colliders, " + sw.Elapsed.TotalMilliseconds.ToString("0.0") + " ms to look");
                        return true;
                    }
                case "branches": Story.Dump(); return true;
                case "gamestate":
                    {
                        // gamestate <name>: the player's and the game state's fields, to compare two moments.
                        var sb = new StringBuilder();
                        var pl = World.Player;
                        if (pl == null) { Log.Write("CMD ", "gamestate: no player"); return true; }
                        DumpMembers(sb, pl, pl.GetIl2CppType(), "", 0);
                        var gs = pl._gameState.TryCast<Skyless.Assets.Code.Skyless.Game.Services.GameState>();
                        if (gs != null) DumpMembers(sb, gs, gs.GetIl2CppType(), "", 0);
                        string file = Path.Combine(Log.GameRoot, "DarkestSkies.dump.state." + arg + ".txt");
                        File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
                        Log.Write("CMD ", "gamestate -> " + file);
                        return true;
                    }
                case "guide": Log.Write("CMD ", "guide: " + Guide.Trace()); return true;
                case "held":
                    if (arg == "on" || arg == "off") Settings.SpeechWhileHolding.Value = arg == "on";
                    Log.Write("CMD ", "held keys: " + HeldKeys.State + " focused=" + Application.isFocused);
                    return true;
                case "turnlog": TurnLog(arg); return true;
                case "tonecheck": Tones.Check(); return true;
                case "select":
                    {
                        // select <name>: the scanner target whose name starts with the text.
                        foreach (var t in Targets.Gather(null))
                            if (t.Name.StartsWith(arg, StringComparison.OrdinalIgnoreCase)) { Flight.Select(t); Log.Write("CMD ", "selected " + Targets.Describe(t, true)); return true; }
                        Log.Write("CMD ", "nothing named " + arg);
                        return true;
                    }
                case "ports": World.DumpPorts(); return true;
                case "tree": Tree(arg); return true;
                case "tp": Teleport(arg); return true;
                case "spawners": Spawners(); return true;
                case "spawn": Spawn(arg); return true;
                case "map": Map(arg); return true;
                case "fire":
                    {
                        var pl = World.Player;
                        if (pl != null)
                        {
                            if (arg == "down") pl.OnKeyDown(new ControlVelocity(ControlOption.Fire1, 1f, Time.deltaTime));
                            else if (arg == "up") pl.OnKeyUp(new ControlVelocity(ControlOption.Fire1, 0f, Time.deltaTime));
                            else if (arg == "held") pl.OnWeaponFireKeyHeld();
                            else if (arg == "primary") pl.FirePrimary();
                            else World.Fire(arg != "2");
                        }
                        Log.Write("CMD ", "fire " + arg);
                        return true;
                    }
                case "binds":
                    {
                        // binds: the game's keyboard bindings (action = key), for the keys document.
                        var sb = new StringBuilder();
                        var player = Rewired.ReInput.players.GetPlayer(0);
                        var maps = new Il2CppSystem.Collections.Generic.List<Rewired.ControllerMap>();
                        player.controllers.maps.GetAllMaps(Rewired.ControllerType.Keyboard, maps);
                        for (int i = 0; i < maps.Count; i++)
                            foreach (var em in maps[i].GetElementMaps(false))
                            {
                                var act = Rewired.ReInput.mapping.GetAction(em.actionId);
                                sb.AppendLine((act != null ? act.name : "?") + " = " + em.elementIdentifierName + (em.axisContribution == Rewired.Pole.Negative ? " (-)" : "") + (em.enabled ? "" : " [off]"));
                            }
                        string file = Path.Combine(Log.GameRoot, "DarkestSkies.dump.binds.txt");
                        File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
                        Log.Write("CMD ", "binds -> " + file);
                        return true;
                    }
                case "press":
                    {
                        // press <ControlOption>: the game's key-down then key-up for one of its actions (Interact = R).
                        ControlOption opt;
                        var pl = World.Player;
                        string how = "";
                        if (pl != null && Enum.TryParse(arg, true, out opt))
                        {
                            // Through the game's input object, as Rewired would: every listener hears it.
                            var ri = pl._playerInput != null ? pl._playerInput.TryCast<RewiredPlayerInput>() : null;
                            if (ri != null)
                            {
                                ri._whenKeyDown.OnNext(new ControlVelocity(opt, 1f, Time.deltaTime));
                                Later.Run(() => { try { ri._whenKeyUp.OnNext(new ControlVelocity(opt, 0f, Time.deltaTime)); } catch { } }, 2, "press");
                                how = " via input";
                            }
                            else
                            {
                                pl.OnKeyDown(new ControlVelocity(opt, 1f, Time.deltaTime));
                                Later.Run(() => { var p2 = World.Player; if (p2 != null) p2.OnKeyUp(new ControlVelocity(opt, 0f, Time.deltaTime)); }, 2, "press");
                                how = " via player";
                            }
                        }
                        Log.Write("CMD ", "press " + arg + how);
                        return true;

                    }
                case "interact":
                    {
                        if (arg == "port")
                        {
                            PortBehaviour best = null; float bd = 1e9f;
                            foreach (var pb in U.Find<PortBehaviour>())
                            {
                                if (pb == null) continue;
                                float dd = ((Vector2)pb.transform.position - World.Pos).magnitude;
                                if (dd < bd) { bd = dd; best = pb; }
                            }
                            if (best != null)
                            {
                                if (World.Docking == DockingState.Docked) { if (best._dockingService != null) best._dockingService.UndockPlayer(best, best.IsMajorPort); else best.Undock(); }
                                else best.InteractPressed();
                            }
                            Log.Write("CMD ", "interact port " + (best != null ? best.name + " d=" + bd.ToString("0") : "none"));
                            return true;
                        }
                        var pl = World.Player; if (pl != null) pl.TryingToInteract(); Log.Write("CMD ", "interact"); return true;
                    }
                default: return false;
            }
        }

        /// <summary>turnlog [ms]: heading and turn rate every 50 ms for a while, to measure how a turn starts and runs on.</summary>
        private static void TurnLog(string arg)
        {
            int ms;
            if (!int.TryParse(arg, out ms)) ms = 3000;
            float t0 = Time.realtimeSinceStartup;
            for (int i = 0; i <= ms; i += 50)
                Later.After(i / 1000f, () => Log.Write("TURN", (Time.realtimeSinceStartup - t0).ToString("0.00") + " hd=" + World.Heading.ToString("0.0") + " rate=" + World.TurnRate.ToString("0") + " spd=" + World.Velocity.magnitude.ToString("0") + (Input.GetKey(KeyCode.D) ? " D held" : "")), "turnlog");
        }

        /// <summary>find TypeName: every live object carrying a component of that IL2CPP class name.</summary>
        private static void Find(string typeName)
        {
            var sb = new StringBuilder();
            int n = 0;
            foreach (var b in U.Find<MonoBehaviour>())
            {
                if (b == null) continue;
                string tn = Ui.TypeName(b);
                if (tn.IndexOf(typeName, StringComparison.OrdinalIgnoreCase) < 0) continue;
                sb.AppendLine(tn + " active=" + b.isActiveAndEnabled + " " + Ui.Path(b.transform) + " at " + (Vector2)b.transform.position);
                n++;
            }
            string path = Path.Combine(Log.GameRoot, "DarkestSkies.dump.find.txt");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            Log.Write("CMD ", "find " + typeName + ": " + n + " -> " + path);
        }

        /// <summary>
        /// map [radius] [cell]: obstacles around the locomotive as text, north up.
        /// @ the locomotive, ^ its nose, o autopilot route points, # solid, b breakable.
        /// </summary>
        private static void Map(string arg)
        {
            var a = arg.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            float r = a.Length > 0 ? float.Parse(a[0]) : 400f, cell = a.Length > 1 ? float.Parse(a[1]) : 12f;
            Vector2 me = a.Length > 3 ? new Vector2(float.Parse(a[2]), float.Parse(a[3])) : World.Pos;
            var nodes = Pathing.NodePositions(me, r);
            int n = Mathf.CeilToInt(r / cell);
            var route = Autopilot.Route;
            bool trig = Physics2D.queriesHitTriggers;
            Physics2D.queriesHitTriggers = false;
            var sb = new StringBuilder("map at " + me + " heading " + World.Heading.ToString("0") + "\n");
            try
            {
                Vector2 nose = me + (World.Player != null ? World.Forward(World.Player.transform) : Vector2.up) * 50f;
                for (int y = n; y >= -n; y--)
                {
                    for (int x = -n; x <= n; x++)
                    {
                        var c = me + new Vector2(x * cell, y * cell);
                        char ch = '.';
                        var hit = Physics2D.OverlapCircle(c, cell * 0.5f, Obstacles.Mask);
                        if (hit != null) ch = U.InParent<Skyless.Assets.Code.Skyless.Art.Interactions.DestructableTerrain>(hit) != null ? 'b' : '#';
                        if (World.Player != null && hit != null && hit.transform.IsChildOf(World.Player.transform)) ch = '.';
                        foreach (var pt in nodes) if ((pt - c).magnitude <= cell * 0.6f) ch = hit != null ? 'N' : 'n';
                        foreach (var pt in route) if ((pt - c).magnitude <= cell * 0.6f) ch = 'o';
                        if ((nose - c).magnitude <= cell * 0.6f) ch = '^';
                        if ((World.Pos - c).magnitude <= cell * 0.6f) ch = '@';
                        sb.Append(ch);
                    }
                    sb.AppendLine();
                }
            }
            finally { Physics2D.queriesHitTriggers = trig; }
            string file = Path.Combine(Log.GameRoot, "DarkestSkies.dump.map.txt");
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
            Log.Write("CMD ", "map -> " + file);
        }

        /// <summary>tp x y [heading]: move the locomotive there (testing only).</summary>
        /// <summary>spawners: every node-zone spawner in the loaded scenes and what each can spawn, to a dump file.</summary>
        private static void Spawners()
        {
            var sb = new StringBuilder();
            var p = World.Player;
            Vector2 at = p != null ? (Vector2)p.transform.position : Vector2.zero;
            foreach (var sp in U.Find<NodeZoneSpawner>())
            {
                Vector2 pos = sp.transform.position;
                sb.AppendLine(sp.GetType().Name + " " + sp.name + " at " + pos + " d=" + (int)Vector2.Distance(at, pos) + " active=" + sp.isActiveAndEnabled + " scene=" + (sp.sceneBehaviour != null ? sp.sceneBehaviour.name : "?"));
                var groups = sp.SpawnGroups;
                if (groups == null) continue;
                for (int i = 0; i < groups.Count; i++)
                {
                    var g = groups[i];
                    var names = new List<string>();
                    if (g.ToSpawn != null) for (int j = 0; j < g.ToSpawn.Count; j++) names.Add(g.ToSpawn[j] != null ? g.ToSpawn[j].name : "null");
                    sb.AppendLine("  group w=" + g.Weighting + " reqs=" + (g.QualitiesRequired != null ? g.QualitiesRequired.Count : 0) + " transient=" + g.Transient + ": " + string.Join(", ", names));
                }
            }
            string file = Path.Combine(Log.GameRoot, "DarkestSkies.dump.spawners.txt");
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
            Log.Write("CMD ", "spawners -> " + file);
        }

        /// <summary>spawn name [distance]: spawns the first spawner prefab whose name contains name, ahead of the locomotive.</summary>
        private static void Spawn(string arg)
        {
            var a = (arg ?? "").Split(' ');
            var p = World.Player;
            if (p == null || a[0].Length == 0) { Log.Write("CMD ", "spawn: no player or no name"); return; }
            float dist = a.Length > 1 ? float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture) : 500f;
            foreach (var sp in U.Find<NodeZoneSpawner>())
            {
                var groups = sp.SpawnGroups;
                if (groups == null) continue;
                for (int i = 0; i < groups.Count; i++)
                {
                    var g = groups[i];
                    if (g.ToSpawn == null) continue;
                    for (int j = 0; j < g.ToSpawn.Count; j++)
                    {
                        var prefab = g.ToSpawn[j];
                        if (prefab == null || prefab.name.IndexOf(a[0], StringComparison.OrdinalIgnoreCase) < 0) continue;
                        Vector3 pos = p.transform.position + p.transform.up * dist;
                        var data = sp.SpawnAgentObject(prefab, pos);
                        Log.Write("CMD ", "spawn " + prefab.name + " from " + sp.name + " at " + (Vector2)pos + (data == null ? " (no data)" : ""));
                        return;
                    }
                }
            }
            Log.Write("CMD ", "spawn: no spawner has " + a[0]);
        }

        private static void Teleport(string arg)
        {
            var a = arg.Split(' ');
            var p = World.Player;
            if (p == null || a.Length < 2) { Log.Write("CMD ", "tp: no player or bad args"); return; }
            var at = new Vector2(float.Parse(a[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture));
            var rb = p.ActorRb;
            if (rb != null) { rb.velocity = Vector2.zero; rb.angularVelocity = 0f; rb.position = at; }
            p.transform.position = new Vector3(at.x, at.y, p.transform.position.z);
            if (a.Length > 2)
            {
                float hd = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture);
                if (rb != null) rb.rotation = -hd;
                p.transform.rotation = Quaternion.Euler(0f, 0f, -hd);
            }
            Log.Write("CMD ", "tp -> " + at);
        }

        /// <summary>tree path: the object's hierarchy, active or not, with component type names.</summary>
        private static void Tree(string path)
        {
            var go = DevChannel.FindPath(path);
            if (go == null) { Log.Write("CMD ", "no object " + path); return; }
            var sb = new StringBuilder();
            TreeOf(go.transform, 0, sb);
            string file = Path.Combine(Log.GameRoot, "DarkestSkies.dump.tree.txt");
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
            Log.Write("CMD ", "tree -> " + file);
        }

        private static void TreeOf(Transform t, int depth, StringBuilder sb)
        {
            if (depth > 12) return;
            sb.Append(' ', depth * 2).Append(t.name).Append(t.gameObject.activeSelf ? "" : " [off]").Append(" :");
            foreach (var c in U.All<Component>(t.gameObject))
                if (c != null) sb.Append(' ').Append(c.GetIl2CppType().Name);
            sb.AppendLine();
            for (int i = 0; i < t.childCount; i++) TreeOf(t.GetChild(i), depth + 1, sb);
        }

        /// <summary>props path [ComponentType]: fields and properties of the components on an object.</summary>
        private static void Props(string arg)
        {
            string path = arg, only = null;
            int sp = arg.LastIndexOf(' ');
            if (sp > 0 && DevChannel.FindPath(arg) == null) { path = arg.Substring(0, sp); only = arg.Substring(sp + 1); }
            var go = DevChannel.FindPath(path);
            if (go == null) { Log.Write("CMD ", "no object " + path); return; }
            var sb = new StringBuilder();
            foreach (var c in U.All<Component>(go))
            {
                var t = c.GetIl2CppType();
                if (only != null && t.Name.IndexOf(only, StringComparison.OrdinalIgnoreCase) < 0) continue;
                sb.AppendLine("== " + t.FullName);
                DumpMembers(sb, c, t, "  ", 0);
            }
            string file = Path.Combine(Log.GameRoot, "DarkestSkies.dump.props.txt");
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
            Log.Write("CMD ", "props -> " + file);
        }

        private const Il2CppSystem.Reflection.BindingFlags All =
            Il2CppSystem.Reflection.BindingFlags.Instance | Il2CppSystem.Reflection.BindingFlags.Public |
            Il2CppSystem.Reflection.BindingFlags.NonPublic;

        public static void DumpMembers(StringBuilder sb, Il2CppSystem.Object obj, Il2CppSystem.Type t, string indent, int depth)
        {
            for (var cur = t; cur != null && cur.Name != "MonoBehaviour" && cur.Name != "Object"; cur = cur.BaseType)
            {
                foreach (var f in cur.GetFields(All | Il2CppSystem.Reflection.BindingFlags.DeclaredOnly))
                {
                    string v;
                    try
                    {
                        var val = f.GetValue(obj);
                        v = val == null ? "null" : Describe(val);
                    }
                    catch (Exception e) { v = "<" + e.GetType().Name + ">"; }
                    sb.AppendLine(indent + cur.Name + "." + f.Name + " : " + f.FieldType.Name + " = " + v);
                }
            }
        }

        private static string Describe(Il2CppSystem.Object val)
        {
            string s;
            try { s = val.ToString(); } catch { s = "?"; }
            var uo = val.TryCast<UnityEngine.Object>();
            if (uo != null)
            {
                var comp = uo.TryCast<Component>();
                if (comp != null) return s + " @" + Ui.Path(comp.transform);
                var go = uo.TryCast<GameObject>();
                if (go != null) return "GameObject @" + Ui.Path(go.transform);
            }
            if (s != null && s.Length > 200) s = s.Substring(0, 200) + "...";
            return s;
        }
    }
}
