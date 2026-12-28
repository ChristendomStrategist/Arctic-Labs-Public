using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace AccessibleOperatorII
{
    /// <summary>
    /// Test channel: lines written to AccessibleOperatorII.cmd next to the exe are
    /// run in order. key/wait/dump/items/click/mute/unmute/say/screen.
    /// Lets tests drive the mod without focusing the game window.
    /// </summary>
    internal static class DevChannel
    {
        private static string cmdPath;
        private static float nextCheck;
        private static readonly Queue<string> pending = new Queue<string>();
        private static float waitUntil;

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
            }
            if (k.Length == 1 && char.IsDigit(k[0])) return "Alpha" + k;
            return k;
        }

        public static void Init()
        {
            cmdPath = Path.Combine(Log.GameRoot, "AccessibleOperatorII.cmd");
        }

        public static void Tick()
        {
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
            while (pending.Count > 0 && now >= waitUntil && !Keys.HasInjected)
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
                        break;
                    }
                case "wait":
                    waitUntil = Time.realtimeSinceStartup + int.Parse(arg) / 1000f;
                    break;
                case "mute": Speech.Muted = true; break;
                case "unmute": Speech.Muted = false; break;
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
                case "screen":
                    Log.Write("SCRN", ScreenManager.CurrentName);
                    break;
                case "reload":
                    pending.Clear();
                    Boot.Reload(arg);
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

        public static List<Transform> Roots()
        {
            var set = new HashSet<Transform>();
            foreach (var t in UnityEngine.Object.FindObjectsOfType<Transform>())
                set.Add(t.root);
            return set.OrderBy(t => t.name).ToList();
        }

        private static void Dump(string name, bool all)
        {
            var sb = new StringBuilder();
            sb.AppendLine("screen=" + ScreenManager.CurrentName + " size=" + UnityEngine.Screen.width + "x" + UnityEngine.Screen.height);
            foreach (var root in Roots())
                DumpNode(sb, root, 0, all);
            string path = Path.Combine(Log.GameRoot, "AccessibleOperatorII.dump." + name + ".txt");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            Log.Write("CMD ", "dumped " + path);
        }

        /// <summary>Inspector-wired handlers, e.g. "[-> GUIMenuManager.OpenOptions]".</summary>
        private static string Listeners(UnityEngine.Events.UnityEventBase ev)
        {
            int n = ev.GetPersistentEventCount();
            if (n == 0) return "";
            var parts = new List<string>();
            for (int i = 0; i < n; i++)
            {
                var target = ev.GetPersistentTarget(i);
                parts.Add((target != null ? target.GetType().Name : "?") + "." + ev.GetPersistentMethodName(i));
            }
            return "[-> " + string.Join(", ", parts.ToArray()) + "]";
        }

        private static void DumpNode(StringBuilder sb, Transform t, int depth, bool all)
        {
            var go = t.gameObject;
            sb.Append(' ', depth * 2);
            if (!go.activeSelf) sb.Append("[off] ");
            sb.Append(t.name);
            var comps = go.GetComponents<Component>();
            var names = new List<string>();
            foreach (var c in comps)
            {
                if (c == null || c is Transform) continue;
                string n = c.GetType().Name;
                var sel = c as Selectable;
                if (sel != null && !sel.interactable) n += "(x)";
                var b = c as Behaviour;
                if (b != null && !b.enabled) n += "(dis)";
                var cg = c as CanvasGroup;
                if (cg != null) n += "(a=" + cg.alpha.ToString("0.##") + ")";
                var tg = c as Toggle;
                if (tg != null) n += "(on=" + tg.isOn + ")";
                var btn = c as Button;
                if (btn != null) n += Listeners(btn.onClick);
                if (tg != null) n += Listeners(tg.onValueChanged);
                names.Add(n);
            }
            if (names.Count > 0) sb.Append(" {" + string.Join(",", names.ToArray()) + "}");
            var tg2 = go.GetComponent<Graphic>();
            string raw = tg2 != null ? Ui.Raw(tg2) : null;
            if (!string.IsNullOrEmpty(raw))
                sb.Append(" \"" + raw.Replace("\n", "\\n") + "\"");
            var rt = t as RectTransform;
            if (rt != null && go.activeInHierarchy)
            {
                var r = Ui.ScreenRect(rt);
                sb.Append(string.Format(" @{0:0},{1:0} {2:0}x{3:0}", r.xMin, r.yMax, r.width, r.height));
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
    }
}
