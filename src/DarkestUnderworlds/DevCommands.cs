using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Godot;

namespace DarkestUnderworlds
{
    /// <summary>
    /// Test channel: lines written to DarkestUnderworlds.cmd in the mod folder are run once,
    /// in order, and the file is deleted. Lets a developer drive the game and read what the
    /// mod would say without focusing the game window. Commands:
    ///   key &lt;spec&gt; [n]      press a key through Godot's input (e.g. key Down, key ctrl+shift+F1)
    ///   type &lt;text&gt;         type characters
    ///   wait &lt;ms&gt;           pause before the next command
    ///   dump [name] [path]  scene tree (from path, default the root) to .dump.&lt;name&gt;.txt
    ///   items [name]        what the mod offers on this screen, in order, to .items.&lt;name&gt;.txt
    ///   press &lt;path&gt;       emit pressed on a button
    ///   call &lt;path&gt; &lt;method&gt; [args]   call a method (ints, floats, true/false, strings)
    ///   get &lt;path&gt; &lt;property&gt;          log a property
    ///   focus               log the focused control
    ///   say &lt;text&gt;          speak
    /// </summary>
    internal static class DevCommands
    {
        private static readonly Queue<string> Pending = new Queue<string>();
        private static double _pollTimer;
        private static double _waitUntil;
        private static double _clock;

        private static string CmdPath => Path.Combine(Entry.ModDir, "DarkestUnderworlds.cmd");

        public static void Tick(Node owner, double delta)
        {
            _clock += delta;
            _pollTimer -= delta;
            if (_pollTimer <= 0)
            {
                _pollTimer = 0.25;
                Poll();
            }
            while (Pending.Count > 0 && _clock >= _waitUntil)
            {
                string line = Pending.Dequeue();
                try { Run(owner, line); }
                catch (Exception ex) { Log.Exception("cmd " + line, ex); }
            }
        }

        private static void Poll()
        {
            try
            {
                if (!File.Exists(CmdPath)) return;
                string[] lines = File.ReadAllLines(CmdPath);
                File.Delete(CmdPath);
                foreach (string l in lines)
                    if (!string.IsNullOrWhiteSpace(l)) Pending.Enqueue(l.Trim());
            }
            catch (IOException) { /* still being written; next poll */ }
        }

        private static void Run(Node owner, string line)
        {
            Log.Info("cmd: " + line);
            string[] parts = line.Split(new[] { ' ' }, 2);
            string cmd = parts[0].ToLowerInvariant();
            string rest = parts.Length > 1 ? parts[1].Trim() : "";
            switch (cmd)
            {
                case "wait":
                    _waitUntil = _clock + int.Parse(rest, CultureInfo.InvariantCulture) / 1000.0;
                    break;
                case "key":
                {
                    string[] kp = rest.Split(' ');
                    int n = kp.Length > 1 ? int.Parse(kp[1], CultureInfo.InvariantCulture) : 1;
                    for (int i = 0; i < n; i++) KeyInjector.Press(kp[0]);
                    break;
                }
                case "type":
                    KeyInjector.Type(rest);
                    break;
                case "dump":
                {
                    string[] dp = rest.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
                    string name = dp.Length > 0 ? dp[0] : "tree";
                    Node from = dp.Length > 1 ? owner.GetNodeOrNull(dp[1]) : owner.GetTree().Root;
                    WriteFile("dump." + name, from == null ? "no node " + (dp.Length > 1 ? dp[1] : "") : Dump(from));
                    break;
                }
                case "items":
                    WriteFile("items." + (rest.Length > 0 ? rest : "screen"), Controller.DescribeItems());
                    break;
                case "audit":
                    WriteFile("audit." + (rest.Length > 0 ? rest : "screen"), Audit(owner.GetTree().Root));
                    break;
                case "press":
                {
                    Node n = owner.GetNodeOrNull(rest);
                    if (n is BaseButton b) { b.EmitSignal(BaseButton.SignalName.Pressed); Log.Info("pressed " + rest); }
                    else Log.Warn("press: not a button: " + rest);
                    break;
                }
                case "call":
                {
                    string[] cp = SplitArgs(rest);
                    Node n = owner.GetNodeOrNull(cp[0]);
                    if (n == null) { Log.Warn("call: no node " + cp[0]); break; }
                    Variant[] args = cp.Skip(2).Select(ParseArg).ToArray();
                    Variant r = n.Call(cp[1], args);
                    Log.Info("call result: " + r.ToString());
                    break;
                }
                case "get":
                {
                    string[] gp = SplitArgs(rest);
                    Node n = owner.GetNodeOrNull(gp[0]);
                    Log.Info(n == null ? "get: no node" : "get " + gp[1] + " = " + n.Get(gp[1]).ToString());
                    break;
                }
                case "focus":
                {
                    Control f = owner.GetViewport().GuiGetFocusOwner();
                    Log.Info("focus: " + (f == null ? "none" : f.GetPath().ToString()));
                    break;
                }
                case "say":
                    Speech.Say(rest);
                    break;
                case "verbose":
                    Log.Verbose = rest != "off";
                    break;
                default:
                    Log.Warn("unknown command: " + line);
                    break;
            }
        }

        private static string[] SplitArgs(string s)
        {
            var result = new List<string>();
            var sb = new StringBuilder();
            bool quoted = false;
            foreach (char c in s)
            {
                if (c == '"') { quoted = !quoted; continue; }
                if (c == ' ' && !quoted)
                {
                    if (sb.Length > 0) { result.Add(sb.ToString()); sb.Clear(); }
                    continue;
                }
                sb.Append(c);
            }
            if (sb.Length > 0) result.Add(sb.ToString());
            return result.ToArray();
        }

        private static Variant ParseArg(string s)
        {
            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i)) return i;
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) return d;
            if (s == "true") return true;
            if (s == "false") return false;
            return s;
        }

        private static void WriteFile(string suffix, string content)
        {
            string path = Path.Combine(Entry.ModDir, "DarkestUnderworlds." + suffix + ".txt");
            File.WriteAllText(path, content, new UTF8Encoding(false));
            Log.Info("wrote " + path);
        }

        // ----- audit -----

        /// <summary>
        /// Everything visible that a keyboard player might miss: buttons the keyboard cannot reach,
        /// shown controls the item list leaves out, links, text boxes, tooltips, input handlers.
        /// </summary>
        public static string Audit(Node root)
        {
            var sb = new StringBuilder();
            var listed = new HashSet<Node>();
            foreach (var it in Controller.CurrentItemsForAudit())
            {
                if (it.Source != null) listed.Add(it.Source);
                if (it.Target != null) listed.Add(it.Target);
            }
            sb.Append("# screen: ").Append(Controller.CurrentScreen?.GetType().Name).Append('\n');
            foreach (Node n in NodeUtil.Descendants(root))
            {
                if (n is AccessNode || n is not Control c || !NodeUtil.IsShown(c)) continue;
                var notes = new List<string>();
                bool inItems = false;
                for (Node p = n; p != null && !inItems; p = p.GetParent()) inItems = listed.Contains(p);
                if (c is BaseButton b)
                {
                    if (!Access.ItemCollector.IsReachable(b)) notes.Add("button not keyboard-reachable (focus " + b.FocusMode + ")");
                    if (!inItems) notes.Add("button not in item list");
                }
                if (c is LineEdit || c is TextEdit) notes.Add(c.GetClass() + (inItems ? "" : " not in item list"));
                if (c is RichTextLabel r && (r.Text ?? "").Contains("[url")) notes.Add("has link");
                if (!string.IsNullOrEmpty(c.TooltipText)) notes.Add("tooltip \"" + Short(c.TooltipText) + "\"" + (inItems ? "" : " (not in items)"));
                if (c.HasMethod("_make_custom_tooltip")) notes.Add("custom tooltip");
                if ((c is Label || c is RichTextLabel) && !inItems && !string.IsNullOrWhiteSpace(NodeUtil.RawText(c)))
                    notes.Add("text not in items: \"" + Short(NodeUtil.RawText(c)) + "\"");
                if (notes.Count == 0) continue;
                sb.Append(n.GetPath()).Append(" <").Append(n.GetClass()).Append(">: ").Append(string.Join("; ", notes)).Append('\n');
            }
            return sb.ToString();
        }

        // ----- tree dump -----

        public static string Dump(Node root)
        {
            var sb = new StringBuilder();
            DumpNode(sb, root, 0);
            return sb.ToString();
        }

        private static void DumpNode(StringBuilder sb, Node n, int depth)
        {
            if (n is AccessNode) return;
            sb.Append(' ', depth * 2).Append("- ").Append(n.Name).Append(" <").Append(n.GetClass()).Append('>');
            string script = NodeUtil.ScriptPath(n);
            if (!string.IsNullOrEmpty(script)) sb.Append(" [").Append(script).Append(']');
            if (n is CanvasItem ci)
            {
                if (!ci.Visible) sb.Append(" HIDDEN");
                float a = NodeUtil.EffectiveAlpha(ci);
                if (a < 0.999f) sb.Append(" a=").Append(a.ToString("0.00", CultureInfo.InvariantCulture));
            }
            if (n is Control c)
            {
                sb.Append(" @").Append((int)c.GlobalPosition.X).Append(',').Append((int)c.GlobalPosition.Y)
                  .Append(' ').Append((int)c.Size.X).Append('x').Append((int)c.Size.Y);
                if (c.FocusMode != Control.FocusModeEnum.None) sb.Append(" focus=").Append(c.FocusMode);
                if (c.FocusBehaviorRecursive != Control.FocusBehaviorRecursiveEnum.Inherited)
                    sb.Append(" fbr=").Append(c.FocusBehaviorRecursive);
                if (c.HasFocus()) sb.Append(" FOCUSED");
                if (c.MouseFilter == Control.MouseFilterEnum.Ignore) sb.Append(" mouse=ignore");
                if (!string.IsNullOrEmpty(c.TooltipText)) sb.Append(" tip=\"").Append(Short(c.TooltipText)).Append('"');
            }
            if (n is BaseButton bb)
            {
                if (bb.Disabled) sb.Append(" DISABLED");
                if (bb.ToggleMode) sb.Append(bb.ButtonPressed ? " ON" : " off");
                if (bb.Shortcut != null) sb.Append(" shortcut=").Append(bb.Shortcut.GetAsText());
            }
            if (n is Godot.Range r) sb.Append(" value=").Append(r.Value).Append('/').Append(r.MaxValue);
            if (n is OptionButton ob) sb.Append(" selected=").Append(ob.Selected);
            string text = NodeUtil.RawText(n);
            if (!string.IsNullOrEmpty(text)) sb.Append(" text=\"").Append(Short(text)).Append('"');
            sb.Append('\n');
            int count = n.GetChildCount();
            for (int i = 0; i < count; i++) DumpNode(sb, n.GetChild(i), depth + 1);
        }

        private static string Short(string s)
        {
            s = s.Replace("\n", "\\n").Replace("\r", "");
            return s.Length > 300 ? s.Substring(0, 300) + "…" : s;
        }
    }
}
