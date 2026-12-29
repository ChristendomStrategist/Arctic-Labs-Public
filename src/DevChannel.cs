using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace TypeToContinueAccess
{
    /// <summary>
    /// Test channel, off for players: lines written to TypeToContinueAccess.cmd next to the exe run
    /// in order on the game thread. Needs TypeToContinueAccess.dev.flag beside the exe.
    /// </summary>
    internal static class DevChannel
    {
        private static string cmdPath;
        private static float nextCheck, waitUntil;
        private static readonly Queue<string> pending = new Queue<string>();
        private static int afterFrame, untilBlock, typeFrame = -1;
        private static bool? dev;

        public static bool DevMode
        {
            get
            {
                if (dev == null) try { dev = File.Exists(Path.Combine(Log.GameRoot, "TypeToContinueAccess.dev.flag")); } catch { dev = false; }
                return dev.Value;
            }
        }

        public static void Init() { if (DevMode) cmdPath = Path.Combine(Log.GameRoot, "TypeToContinueAccess.cmd"); }

        private static KeyCode Key(string k)
        {
            switch (k.ToLowerInvariant())
            {
                case "up": k = "UpArrow"; break;
                case "down": k = "DownArrow"; break;
                case "left": k = "LeftArrow"; break;
                case "right": k = "RightArrow"; break;
                case "enter": k = "Return"; break;
                case "esc": k = "Escape"; break;
            }
            if (k.Length == 1 && char.IsDigit(k[0])) k = "Alpha" + k;
            return (KeyCode)Enum.Parse(typeof(KeyCode), k, true);
        }

        public static void Tick()
        {
            if (cmdPath == null) return;
            if (Time.frameCount == typeFrame) Corridor.P.PassHintCharacter();
            float now = Time.realtimeSinceStartup;
            if (now >= nextCheck)
            {
                nextCheck = now + 0.1f;
                try
                {
                    if (File.Exists(cmdPath))
                    {
                        string[] lines = File.ReadAllLines(cmdPath);
                        File.Delete(cmdPath);
                        foreach (var l in lines) if (l.Trim().Length > 0) pending.Enqueue(l.Trim());
                    }
                }
                catch (Exception e) { Log.Error("cmd read", e); }
            }
            if (untilBlock > 0) { if (Corridor.P == null || Corridor.P.manager.GetCurrentSection() < untilBlock) return; untilBlock = 0; }
            while (pending.Count > 0 && untilBlock == 0 && now >= waitUntil && !Keys.HasInjected && Time.frameCount > afterFrame)
            {
                string line = pending.Dequeue();
                Log.Write("CMD ", line);
                try { Run(line); } catch (Exception e) { Log.Error("cmd " + line, e); }
            }
        }

        private static void Run(string line)
        {
            string[] a = line.Split(new[] { ' ' }, 2);
            string arg = a.Length > 1 ? a[1].Trim() : "";
            switch (a[0].ToLowerInvariant())
            {
                case "mark": break;
                case "mute": Speech.Muted = true; AudioListener.volume = 0f; break;
                case "unmute": Speech.Muted = false; AudioListener.volume = 1f; break;
                case "key": Keys.Inject(Key(arg), Mod.None); afterFrame = Time.frameCount + 1; break;
                // A right key as the game takes it: the text has moved on by the time the mod sees the key.
                case "type": Keys.Inject(Key(arg), Mod.None); typeFrame = Time.frameCount + 1; afterFrame = Time.frameCount + 2; break;
                case "helper": HeldKeys.ExePath = arg; break;
                case "front": HeldKeys.PretendFront = arg != "off"; break;
                case "wait": waitUntil = Time.realtimeSinceStartup + int.Parse(arg) / 1000f; break;
                case "hold": DevKeys.Held.Add(Key(arg)); break;
                case "release": DevKeys.Held.Remove(Key(arg)); break;
                case "tap": DevKeys.Tap = Key(arg); DevKeys.TapFrame = Time.frameCount + 1; afterFrame = Time.frameCount + 2; break;
                case "pass": for (int i = arg == "" ? 1 : int.Parse(arg); i > 0 && Corridor.P.hintTextLeft > 0; i--) Corridor.P.PassHintCharacter(); afterFrame = Time.frameCount + 1; break;
                case "auto": Corridor.AutoType = arg != "off"; break;
                case "pilot": Corridor.Pilot = arg != "off"; DevKeys.Held.Clear(); if (arg == "off") Time.timeScale = 1f; break;
                case "shot": ScreenCapture.CaptureScreenshot(Path.Combine(Log.GameRoot, "TypeToContinueAccess.shot." + arg + ".png")); break;
                case "plague": Corridor.Plague(); break;
                case "door": Corridor.P.manager.corridor.SetDoorAtSection(19, arg != "close"); break;
                case "untilblock": untilBlock = int.Parse(arg); break;
                case "speed": Time.timeScale = float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture); break;
                case "god": Corridor.P.godMode = arg != "off"; break;
                case "hint": { var p = arg.Split('|'); Corridor.P.SetHintText(p[0], p.Length > 1 ? p[1] : ""); break; }
                case "state": Log.Write("CMD ", Corridor.State()); break;
                case "dump": Dump(arg == "" ? "all" : arg); break;
                default: Log.Write("CMD ", "unknown"); break;
            }
        }

        private static void Dump(string name)
        {
            var sb = new StringBuilder();
            var roots = new Dictionary<IntPtr, Transform>();
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<Transform>()))
            {
                var r = o.TryCast<Transform>().root;
                roots[r.Pointer] = r;
            }
            foreach (var r in roots.Values.OrderBy(t => t.name)) Node(sb, r, 0);
            File.WriteAllText(Path.Combine(Log.GameRoot, "TypeToContinueAccess.dump." + name + ".txt"), sb.ToString(), new UTF8Encoding(false));
        }

        private static void Node(StringBuilder sb, Transform t, int depth)
        {
            var go = t.gameObject;
            sb.Append(' ', depth * 2).Append(go.activeSelf ? "" : "[off] ").Append(t.name);
            if (!go.scene.IsValid()) sb.Append(depth == 0 ? " (asset)" : "");
            sb.Append(" tag=" + go.tag + " z=" + t.position.z.ToString("0.0") + " x=" + t.position.x.ToString("0.0") + " y=" + t.position.y.ToString("0.0") + " {");
            foreach (var c in go.GetComponents(Il2CppInterop.Runtime.Il2CppType.Of<Component>()))
            {
                if (c == null) continue;
                string n = c.GetIl2CppType().Name;
                if (n == "Transform") continue;
                sb.Append(n);
                var tx = c.TryCast<TMPro.TMP_Text>();
                if (tx != null) sb.Append(" \"" + tx.text + "\" a=" + tx.alpha);
                var au = c.TryCast<AudioSource>();
                if (au != null) sb.Append(" clip=" + (au.clip == null ? "none" : au.clip.name) + " vol=" + au.volume + " loop=" + au.loop);
                sb.Append("; ");
            }
            sb.AppendLine("}");
            for (int i = 0; i < t.childCount; i++) Node(sb, t.GetChild(i), depth + 1);
        }
    }

    /// <summary>Pretend key presses for the game itself, in dev mode only.</summary>
    internal static class DevKeys
    {
        public static readonly HashSet<KeyCode> Held = new HashSet<KeyCode>();
        public static KeyCode Tap;
        public static int TapFrame = -1;

        public static void Apply(Harmony h)
        {
            Patches.Try(h, typeof(Input), "GetKey", null, nameof(GetKey), new[] { typeof(KeyCode) }, typeof(DevKeys));
            Patches.Try(h, typeof(Input), "GetKeyDown", null, nameof(GetKeyDown), new[] { typeof(KeyCode) }, typeof(DevKeys));
        }

        private static void GetKey(KeyCode key, ref bool __result) { if (Held.Contains(key)) __result = true; }
        private static void GetKeyDown(KeyCode key, ref bool __result) { if (Time.frameCount == TapFrame && key == Tap) __result = true; }
    }
}
