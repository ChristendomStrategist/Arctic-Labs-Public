using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TriviaTVI.UE;
using TriviaTVI.Ui;

namespace TriviaTVI
{
    /// <summary>
    /// Developer command channel: lines written to &lt;mod dir&gt;\TriviaTVI.cmd
    /// run once on the game thread, then the file is deleted. Output goes to the
    /// log and, for dumps, to &lt;mod dir&gt;\dump\*.txt.
    ///
    ///   key &lt;VK name&gt;         inject a key into the mod (as if pressed in game)
    ///   wait &lt;ms&gt;             pause before the next line
    ///   say &lt;text&gt;            speak
    ///   sdk [filter]            dump reflected types (default "game")
    ///   ui [all]                dump viewport widget trees
    ///   objects &lt;Class&gt; [n]    list live instances
    ///   find &lt;substring&gt; [n]  objects whose name contains the text
    ///   props &lt;ref&gt;           every property value of an object
    ///   call &lt;ref&gt; &lt;fn&gt; [args...]
    /// A &lt;ref&gt; is #index, a full path, ClassName (first instance) or ClassName[n].
    /// </summary>
    internal static class Commands
    {
        private static string _path;
        private static readonly Queue<string> Pending = new Queue<string>();
        private static DateTime _resumeAt = DateTime.MinValue;
        private static DateTime _lastCheck = DateTime.MinValue;

        public static string DumpDir => Path.Combine(Entry.ModDir, "dump");

        public static void Poll()
        {
            if (_path == null) _path = Path.Combine(Entry.ModDir, "TriviaTVI.cmd");
            if (Pending.Count == 0 && (DateTime.Now - _lastCheck).TotalMilliseconds > 200)
            {
                _lastCheck = DateTime.Now;
                if (File.Exists(_path))
                {
                    try
                    {
                        foreach (var l in File.ReadAllLines(_path))
                            if (!string.IsNullOrWhiteSpace(l)) Pending.Enqueue(l.Trim());
                        File.Delete(_path);
                    }
                    catch (IOException) { return; } // still being written
                }
            }
            while (Pending.Count > 0 && DateTime.Now >= _resumeAt)
            {
                string line = Pending.Dequeue();
                Log.Info("cmd: " + line);
                try { Run(line); }
                catch (Exception ex) { Log.Exception("cmd " + line, ex); }
            }
        }

        private static void Run(string line)
        {
            var parts = Split(line);
            if (parts.Count == 0) return;
            string verb = parts[0].ToLowerInvariant();
            switch (verb)
            {
                case "wait":
                    _resumeAt = DateTime.Now.AddMilliseconds(int.Parse(parts[1]));
                    return;
                case "say":
                    Speech.Say(line.Substring(4));
                    return;
                case "unpause":
                    {
                        // The game pauses itself when its window loses focus; test runs
                        // in the background need it running.
                        var gs = Objects.DefaultOf(Objects.FindClass("GameplayStatics"));
                        var ctx = Game.Player.Pawn.IsNull ? Game.Player.Controller : Game.Player.Pawn;
                        if (gs.IsNull || ctx.IsNull) { Log.Info("unpause: no world"); return; }
                        bool was = gs.Call("IsGamePaused", ctx) is bool b && b;
                        if (was) gs.Call("SetGamePaused", ctx, false);
                        Log.Info("unpause: " + (was ? "was paused, resumed" : "not paused"));
                        return;
                    }
                case "key":
                    foreach (var k in parts.Skip(1)) Mod.InjectKey(k);
                    return;
                case "sdk":
                    {
                        Directory.CreateDirectory(DumpDir);
                        string filter = parts.Count > 1 ? parts[1] : "game";
                        string safe = new string(filter.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
                        Log.Info(Dumper.DumpSdk(filter, Path.Combine(DumpDir, "sdk." + safe + ".txt")));
                        return;
                    }
                case "ui":
                    {
                        bool all = parts.Count > 1 && parts[1] == "all";
                        Directory.CreateDirectory(DumpDir);
                        var sb = new StringBuilder();
                        foreach (var w in Widgets.InViewport())
                        {
                            sb.AppendLine($"=== {w.ClassName} {w.Name} #{w.Index}");
                            sb.Append(Widgets.DumpTree(w, all));
                        }
                        string name = parts.Count > 2 ? parts[2] : (parts.Count > 1 && !all ? parts[1] : "ui");
                        File.WriteAllText(Path.Combine(DumpDir, name + ".txt"), sb.ToString());
                        Log.Info($"ui dump -> {name}.txt");
                        return;
                    }
                case "uiof":
                    {
                        // uiof <ref> [all]: tree of any widget, in viewport or not
                        var o = Resolve(parts[1]);
                        Directory.CreateDirectory(DumpDir);
                        File.WriteAllText(Path.Combine(DumpDir, "uiof.txt"), Widgets.DumpTree(o, parts.Count > 2));
                        Log.Info("uiof -> uiof.txt");
                        return;
                    }
                case "objects":
                    {
                        var cls = Objects.FindClass(parts[1]);
                        if (cls.IsNull) { Log.Info("no class " + parts[1]); return; }
                        int max = parts.Count > 2 ? int.Parse(parts[2]) : 50;
                        var list = Objects.InstancesOf(cls);
                        var sb = new StringBuilder();
                        sb.AppendLine($"{list.Count} instances of {cls.PathName}");
                        foreach (var o in list.Take(max)) sb.AppendLine($"  #{o.Index} {o.FullName}");
                        Log.Info(sb.ToString().TrimEnd());
                        return;
                    }
                case "find":
                    {
                        int max = parts.Count > 2 ? int.Parse(parts[2]) : 100;
                        var sb = new StringBuilder();
                        int n = 0;
                        foreach (var o in Objects.All())
                        {
                            if (o.Name.IndexOf(parts[1], StringComparison.OrdinalIgnoreCase) < 0) continue;
                            sb.AppendLine($"  #{o.Index} {o.FullName}");
                            if (++n >= max) break;
                        }
                        Directory.CreateDirectory(DumpDir);
                        File.WriteAllText(Path.Combine(DumpDir, "find.txt"), sb.ToString());
                        Log.Info($"find '{parts[1]}': {n} -> find.txt");
                        return;
                    }
                case "props":
                    {
                        var o = Resolve(parts[1]);
                        Directory.CreateDirectory(DumpDir);
                        string text = Dumper.DescribeObject(o);
                        string file = parts.Count > 2 ? parts[2] : "props";
                        File.WriteAllText(Path.Combine(DumpDir, file + ".txt"), text);
                        Log.Info($"props {o.FullName} -> {file}.txt");
                        return;
                    }
                case "call":
                    {
                        var o = Resolve(parts[1]);
                        var args = parts.Skip(3).Select(ParseArg).ToArray();
                        object r = o.Call(parts[2], args);
                        Log.Info($"call {o.Name}.{parts[2]} -> {Format(r)}; out: {string.Join(", ", args.Select(Format))}");
                        return;
                    }
                case "poke":
                    {
                        // poke <object> <prop> <float>...: writes floats over a property (an FVector2D, a float).
                        var o = Resolve(parts[1]);
                        var p = o.Prop(parts[2]);
                        if (p == null) { Log.Warn("no property " + parts[2]); return; }
                        var vals = parts.Skip(3).Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                        unsafe
                        {
                            float* at = (float*)((byte*)o.P + p.Offset);
                            for (int i = 0; i < vals.Length && i * 4 < p.ElementSize; i++) at[i] = vals[i];
                        }
                        Log.Info($"poke {o.Name}.{parts[2]} = {string.Join(", ", vals)}");
                        return;
                    }
                case "fnames":
                    {
                        // fnames <object> <hex offset>...: what is there, read as a name (fields the game does not reflect).
                        var o = Resolve(parts[1]);
                        unsafe
                        {
                            foreach (var x in parts.Skip(2))
                            {
                                int* at = (int*)((byte*)o.P + Convert.ToInt32(x, 16));
                                string s;
                                try { s = at[0] < 0 ? "?" : Names.Get(at[0], 0); } catch { s = "?"; }
                                Log.Info($"fname {o.Name}+{x}: {at[0]:X8} {at[1]:X8} {s}");
                            }
                        }
                        return;
                    }
                default:
                    if (!Mod.Command(parts)) Log.Warn("unknown command: " + line);
                    return;
            }
        }

        public static UObj Resolve(string r)
        {
            if (r.StartsWith("#")) return Objects.At(int.Parse(r.Substring(1)));
            if (r.StartsWith("Default__")) return Objects.DefaultOf(Objects.FindClass(r.Substring(9)));
            if (r.StartsWith("/")) return Objects.FindPath(r);
            int br = r.IndexOf('[');
            int idx = 0;
            if (br > 0) { idx = int.Parse(r.Substring(br + 1, r.Length - br - 2)); r = r.Substring(0, br); }
            var cls = Objects.FindClass(r);
            if (cls.IsNull) throw new ArgumentException("no class " + r);
            var list = Objects.InstancesOf(cls);
            if (idx >= list.Count) throw new ArgumentException($"{r} has {list.Count} instances");
            return list[idx];
        }

        private static object ParseArg(string a)
        {
            if (a == "true") return true;
            if (a == "false") return false;
            if (a.StartsWith("#") || a.StartsWith("/") || System.Text.RegularExpressions.Regex.IsMatch(a, @"^\w+\[\d+\]$")) return Resolve(a);
            if (a.StartsWith("\"") && a.EndsWith("\"")) return a.Substring(1, a.Length - 2);
            if (a.StartsWith("(") && a.EndsWith(")"))
            {
                var v3 = a.Substring(1, a.Length - 2).Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                return new Vec3(v3[0], v3[1], v3[2]);
            }
            if (a.StartsWith("r(") && a.EndsWith(")"))
            {
                var r3 = a.Substring(2, a.Length - 3).Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                return new Rot3(r3[0], r3[1], r3[2]);
            }
            if (a == "null") return UObj.Null;
            if (int.TryParse(a, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i)) return i;
            if (float.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out float f)) return f;
            return a;
        }

        private static string Format(object o)
        {
            if (o == null) return "null";
            if (o is System.Collections.IList l) return "[" + string.Join(", ", l.Cast<object>().Select(Format)) + "]";
            if (o is UObj u) return u.IsNull ? "None" : u.FullName;
            if (o is byte[] b) return BitConverter.ToString(b);
            return o.ToString();
        }

        private static List<string> Split(string line)
        {
            var parts = new List<string>();
            var sb = new StringBuilder();
            bool q = false;
            foreach (char c in line)
            {
                if (c == '"') { q = !q; sb.Append(c); continue; }
                if (c == ' ' && !q) { if (sb.Length > 0) { parts.Add(sb.ToString()); sb.Clear(); } continue; }
                sb.Append(c);
            }
            if (sb.Length > 0) parts.Add(sb.ToString());
            return parts;
        }
    }
}
