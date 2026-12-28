using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DarkestSkies
{
    /// <summary>
    /// Test channel: lines written to DarkestSkies.cmd next to the exe are
    /// run in order on the game thread (key, wait, dump, items, click, mute,
    /// unmute, say, screen, rewired, find). Lets tests drive the mod without
    /// focusing the game window. Dev mode (DarkestSkies.dev.flag beside the
    /// exe) also keeps the game running while it is in the background.
    /// </summary>
    internal static class DevChannel
    {
        private static string cmdPath;
        private static float nextCheck;
        private static readonly Queue<string> pending = new Queue<string>();
        private static float waitUntil;
        /// <summary>"waitscreen main 60000": hold the queue until that screen is on top (or the time runs out).</summary>
        private static string waitScreen;
        private static int afterKeyFrame;

        public static bool DevMode
        {
            get
            {
                try { return File.Exists(Path.Combine(Log.GameRoot, "DarkestSkies.dev.flag")); }
                catch { return false; }
            }
        }

        private static string KeyAlias(string k)
        {
            switch (k.ToLowerInvariant())
            {
                case "up": return "UpArrow";
                case "down": return "DownArrow";
                case "left": return "LeftArrow";
                case "right": return "RightArrow";
                case "enter": return "Return";
                case "esc": return "Escape";
                case "pgup": return "PageUp";
                case "pgdn": return "PageDown";
                case "?": return "Slash";
            }
            if (k.Length == 1 && char.IsDigit(k[0])) return "Alpha" + k;
            return k;
        }

        public static void Init()
        {
            cmdPath = Path.Combine(Log.GameRoot, "DarkestSkies.cmd");
        }

        public static void Tick()
        {
            if (cmdPath == null) return;
            float now = Time.realtimeSinceStartup;
            if (now >= nextCheck)
            {
                nextCheck = now + 0.15f;
                try
                {
                    if (File.Exists(cmdPath))
                    {
                        string[] lines = File.ReadAllLines(cmdPath);
                        File.Delete(cmdPath);
                        foreach (var l in lines)
                            if (l.Trim().Length > 0) pending.Enqueue(l.Trim());
                    }
                }
                catch (Exception e) { Log.Error("cmd read", e); }
            }
            // A command after a key waits until the frame after the key was handled.
            if (waitScreen != null && (ScreenManager.CurrentName == waitScreen || now >= waitUntil))
            {
                Log.Write("CMD ", "waitscreen " + waitScreen + (ScreenManager.CurrentName == waitScreen ? " reached" : " timed out"));
                waitScreen = null;
                waitUntil = now + 0.6f;
            }
            while (pending.Count > 0 && waitScreen == null && now >= waitUntil && !Keys.HasInjected && Time.frameCount > afterKeyFrame)
            {
                string line = pending.Dequeue();
                Log.Write("CMD ", line);
                try { Run(line); }
                catch (Exception e) { Log.Error("cmd " + line, e); }
            }
        }

        private static void Run(string line)
        {
            string[] a = line.Split(new[] { ' ' }, 2);
            string cmd = a[0].ToLowerInvariant();
            string arg = a.Length > 1 ? a[1].Trim() : "";
            switch (cmd)
            {
                case "key":
                    {
                        var parts = arg.Split(' ');
                        var k = (KeyCode)Enum.Parse(typeof(KeyCode), KeyAlias(parts[0]), true);
                        Mod m = Mod.None;
                        for (int i = 1; i < parts.Length; i++)
                            m |= (Mod)Enum.Parse(typeof(Mod), parts[i], true);
                        Keys.Inject(k, m);
                        afterKeyFrame = Time.frameCount + 1;
                        break;
                    }
                case "wait":
                    waitUntil = Time.realtimeSinceStartup + int.Parse(arg) / 1000f;
                    break;
                case "waitscreen":
                    {
                        var w = arg.Split(' ');
                        waitScreen = w[0];
                        waitUntil = Time.realtimeSinceStartup + (w.Length > 1 ? int.Parse(w[1]) : 30000) / 1000f;
                        break;
                    }
                case "mark": break; // dev.ps1 watches for its own mark to know the queue is done
                case "mute": Speech.Muted = true; AudioListener.volume = 0f; break;   // tones and music too
                case "level": AudioListener.volume = float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture); break;   // the game's loudness only, speech stays muted
                case "unmute": Speech.Muted = false; AudioListener.volume = 1f; break;
                case "say": Speech.Say(arg); break;
                case "dump": Dump(arg.Length > 0 ? arg : "ui", false); break;
                case "dumpall": Dump(arg.Length > 0 ? arg : "all", true); break;
                case "items": ScreenManager.DumpItems(arg.Length > 0 ? arg : "cur"); break;
                case "click":
                    {
                        var go = FindPath(arg);
                        if (go == null) Log.Write("CMD ", "no object " + arg);
                        else Ui.Click(go);
                        break;
                    }
                case "clicktext":
                    {
                        // The usable control whose label is (or starts with) the text.
                        Selectable hit = null;
                        foreach (var s in U.Find<Selectable>())
                        {
                            if (!Ui.Usable(s)) continue;
                            string label = Ui.Label(s);
                            if (label.Equals(arg, StringComparison.OrdinalIgnoreCase)) { hit = s; break; }
                            if (hit == null && label.StartsWith(arg, StringComparison.OrdinalIgnoreCase)) hit = s;
                        }
                        if (hit == null) Log.Write("CMD ", "no control labelled " + arg);
                        else Ui.Click(hit.gameObject);
                        break;
                    }
                case "controls":
                    {
                        var sb = new StringBuilder();
                        foreach (var s in U.Find<Selectable>())
                        {
                            string st;
                            string role = Ui.Role(s, out st);
                            sb.AppendLine((Ui.Usable(s) ? "  " : "x ") + Ui.Label(s) + " | " + role + " " + st + " | " + Ui.Path(s.transform));
                        }
                        File.WriteAllText(Path.Combine(Log.GameRoot, "DarkestSkies.dump.controls.txt"), sb.ToString(), new UTF8Encoding(false));
                        Log.Write("CMD ", "controls dumped");
                        break;
                    }
                case "hover":
                    {
                        var go = FindPath(arg);
                        if (go == null) Log.Write("CMD ", "no object " + arg);
                        else Ui.Hover(go);
                        break;
                    }
                case "screen":
                    Log.Write("SCRN", ScreenManager.CurrentName);
                    break;
                case "selected":
                    {
                        var go = Ui.Selected();
                        Log.Write("CMD ", "selected: " + (go == null ? "none" : Ui.Path(go.transform)));
                        break;
                    }
                case "rewired": DumpRewired(); break;
                case "scenes":
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                    {
                        var s = SceneManager.GetSceneAt(i);
                        Log.Write("CMD ", "scene " + i + ": " + s.name + " loaded=" + s.isLoaded);
                    }
                    break;
                default:
                    if (!Debugging.Run(cmd, arg)) Log.Write("CMD ", "unknown " + cmd);
                    break;
            }
        }

        public static GameObject FindPath(string path)
        {
            string[] parts = path.Split(new[] { '/' }, 2);
            foreach (var root in Roots())
            {
                if (root.name != parts[0]) continue;
                if (parts.Length == 1) return root.gameObject;
                var t = root.Find(parts[1]);
                if (t != null) return t.gameObject;
            }
            return null;
        }

        /// <summary>Every root transform, including DontDestroyOnLoad ones, by name.</summary>
        public static List<Transform> Roots()
        {
            var set = new Dictionary<IntPtr, Transform>();
            foreach (var t in U.Find<Transform>())
            {
                var r = t.root;
                if (!set.ContainsKey(r.Pointer)) set[r.Pointer] = r;
            }
            return set.Values.OrderBy(t => t.name).ToList();
        }

        private static void Dump(string name, bool all)
        {
            var sb = new StringBuilder();
            sb.AppendLine("screen=" + ScreenManager.CurrentName + " size=" + UnityEngine.Screen.width + "x" + UnityEngine.Screen.height
                + " selected=" + (Ui.Selected() == null ? "none" : Ui.Path(Ui.Selected().transform)));
            foreach (var root in Roots())
            {
                // The flight world holds thousands of sprites; only UI is wanted unless asked for all.
                if (!all && U.FirstInChildren<RectTransform>(root, true) == null) { sb.AppendLine(root.name + " (no UI)"); continue; }
                DumpNode(sb, root, 0, all);
            }
            string path = Path.Combine(Log.GameRoot, "DarkestSkies.dump." + name + ".txt");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            Log.Write("CMD ", "dumped " + path);
        }

        private static void DumpNode(StringBuilder sb, Transform t, int depth, bool all)
        {
            var go = t.gameObject;
            sb.Append(' ', depth * 2);
            if (!go.activeSelf) sb.Append("[off] ");
            sb.Append(t.name);
            var names = new List<string>();
            foreach (var c in U.All<Component>(go))
            {
                if (c == null) continue;
                string n = Ui.TypeName(c);
                if (n == "Transform" || n == "RectTransform" || n == "CanvasRenderer") continue;
                var sel = c.TryCast<Selectable>();
                if (sel != null && !sel.interactable) n += "(x)";
                var b = c.TryCast<Behaviour>();
                if (b != null && !b.enabled) n += "(dis)";
                var cg = c.TryCast<CanvasGroup>();
                if (cg != null) n += "(a=" + cg.alpha.ToString("0.##") + ")";
                var tg = c.TryCast<Toggle>();
                if (tg != null) n += "(on=" + tg.isOn + ")";
                names.Add(n);
            }
            if (names.Count > 0) sb.Append(" {" + string.Join(",", names) + "}");
            string raw = Ui.Raw(go);
            if (!string.IsNullOrEmpty(raw))
            {
                if (raw.Length > 300) raw = raw.Substring(0, 300) + "...";
                sb.Append(" \"" + raw.Replace("\n", "\\n") + "\"");
            }
            var rt = U.Get<RectTransform>(go);
            if (rt != null && go.activeInHierarchy)
            {
                try
                {
                    var r = Ui.ScreenRect(rt);
                    sb.Append(string.Format(" @{0:0},{1:0} {2:0}x{3:0}", r.xMin, r.yMax, r.width, r.height));
                }
                catch { }
            }
            sb.AppendLine();
            if (!go.activeSelf && !all)
            {
                if (t.childCount > 0) { sb.Append(' ', depth * 2 + 2); sb.AppendLine("(" + t.childCount + " children)"); }
                return;
            }
            for (int i = 0; i < t.childCount; i++)
                DumpNode(sb, t.GetChild(i), depth + 1, all);
        }

        private static void DumpRewired()
        {
            var sb = new StringBuilder();
            try
            {
                if (!Rewired.ReInput.isReady) { Log.Write("CMD ", "rewired not ready"); return; }
                for (int pid = 0; pid < 2; pid++)
                {
                    var player = Rewired.ReInput.players.GetPlayer(pid);
                    if (player == null) continue;
                    sb.AppendLine("player " + pid + " " + player.name);
                    foreach (var type in new[] { Rewired.ControllerType.Keyboard, Rewired.ControllerType.Mouse, Rewired.ControllerType.Joystick })
                    {
                        var maps = new Il2CppSystem.Collections.Generic.List<Rewired.ControllerMap>();
                        player.controllers.maps.GetAllMaps(type, maps);
                        for (int i = 0; i < maps.Count; i++)
                        {
                            var m = maps[i];
                            sb.AppendLine("  " + type + " map '" + m.name + "' category " + m.categoryId + " enabled=" + m.enabled);
                            foreach (var em in m.GetElementMaps(false))
                            {
                                var act = Rewired.ReInput.mapping.GetAction(em.actionId);
                                sb.AppendLine("    " + (act != null ? act.name : em.actionId.ToString()) + " (" + em.axisContribution + ") <- "
                                    + em.elementIdentifierName + (em.modifierKey1 != Rewired.ModifierKey.None ? " +" + em.modifierKey1 : "")
                                    + (em.enabled ? "" : " [disabled]"));
                            }
                        }
                    }
                }
            }
            catch (Exception e) { sb.AppendLine("error: " + e); }
            string path = Path.Combine(Log.GameRoot, "DarkestSkies.dump.rewired.txt");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            Log.Write("CMD ", "dumped " + path);
        }
    }
}
