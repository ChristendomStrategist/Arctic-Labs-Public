using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using AccessDragonPass.Game;
using AccessDragonPass.Input;
using AccessDragonPass.Ui;

namespace AccessDragonPass
{
    /// <summary>
    /// The mod's own thread. Each tick parks the game at a frame boundary,
    /// snapshots the UI tree, handles queued keys and announces changes.
    /// </summary>
    internal static class ModThread
    {
        private const int TickMs = 100;

        /// <summary>The latest UI snapshot (root element of the UI view).</summary>
        public static UiNode Screen { get; private set; }

        /// <summary>Root element size: the coordinate space clicks are given in.</summary>
        public static int RootW => Screen != null && Screen.W > 0 ? Screen.W : 1024;
        public static int RootH => Screen != null && Screen.H > 0 ? Screen.H : 768;

        private static string _cmdPath;

        public static void Run()
        {
            try
            {
                _cmdPath = Path.Combine(Entry.GameDir, "AccessDragonPass.cmd");
                UiNames.Load(Entry.GameDir);
                TextureVariants.Load(Entry.GameDir);
                Access.ExploreDestinations.Load(Entry.GameDir);
                WaitForGame();
                var access = new Access.AccessController();
                var sw = Stopwatch.StartNew();
                long lastTick = -TickMs;
                while (true)
                {
                    WindowHook.KeyArrived.WaitOne(TickMs);
                    if (WindowHook.MainWindow == IntPtr.Zero) WindowHook.Install();

                    UiNode snap = null;
                    bool parked = GameThread.RunParked(() =>
                        Mem.Guard("snapshot", () => snap = UiReader.ReadScreen()));
                    if (parked && snap != null) Screen = snap;

                    access.Tick(Screen);
                    while (WindowHook.TryDequeue(out var key))
                    {
                        Log.Key(key.ToString());
                        access.HandleKey(key);
                    }
                    PollCommands(access);
                    lastTick = sw.ElapsedMilliseconds;
                }
            }
            catch (Exception ex)
            {
                Log.Exception("ModThread", ex);
                Speech.Say("Access Dragon Pass stopped because of an error. See AccessDragonPass.log.");
            }
        }

        private static void WaitForGame()
        {
            for (int i = 0; ; i++)
            {
                if (!GameImage.Ready && GameImage.Locate())
                    Log.Info($"s86 found at {GameImage.Base:X8}");
                if (GameImage.Ready && Mem.U32(GameImage.Rva(GameOffsets.S3e_DeviceYield) + 8) != 0)
                    break;
                if (i == 100)
                {
                    Log.Error("King of Dragon Pass.s86 v2.4.0 not found; this game version is not supported.");
                    Speech.Say("Access Dragon Pass does not recognise this version of the game and is turned off.");
                    Thread.Sleep(Timeout.Infinite);
                }
                Thread.Sleep(200);
            }
            if (!GameThread.Install())
            {
                Speech.Say("Access Dragon Pass could not attach to the game and is turned off.");
                Thread.Sleep(Timeout.Infinite);
            }
            for (int i = 0; i < 100 && !WindowHook.Install(); i++) Thread.Sleep(200);
            GameThread.RunParked(() => Mem.Guard("WebViewHook", () => WebViewHook.Install()));
        }

        /// <summary>
        /// Debug channel: lines written to &lt;game&gt;\AccessDragonPass.cmd are run
        /// once and the file is deleted. Lets a test drive the mod without
        /// focusing the game or synthesising keystrokes.
        /// </summary>
        private static void PollCommands(Access.AccessController access)
        {
            if (!File.Exists(_cmdPath)) return;
            string[] lines;
            try
            {
                lines = File.ReadAllLines(_cmdPath);
                File.Delete(_cmdPath);
            }
            catch { return; }
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                Log.Info("CMD " + line);
                int sp = line.IndexOf(' ');
                string cmd = (sp < 0 ? line : line.Substring(0, sp)).ToLowerInvariant();
                string arg = sp < 0 ? "" : line.Substring(sp + 1).Trim();
                try
                {
                    switch (cmd)
                    {
                        case "dump":
                            // "dump name": the focus order and tree to AccessDragonPass.dump.name.txt
                            access.DumpScreen(arg.Length > 0 ? "AccessDragonPass.dump." + arg + ".txt" : "AccessDragonPass.dump.txt");
                            break;
                        case "key":
                            foreach (string k in arg.Split(' '))
                            {
                                if (KeyPress.TryParse(k, out var kp)) { Log.Key(kp + " (cmd)"); access.HandleKey(kp); }
                                else Log.Warn("bad key " + k);
                                RefreshAfterInput(access);
                            }
                            break;
                        case "click":
                        {
                            var n = Screen?.Find(x => x.Shown && string.Equals(x.Name, arg, StringComparison.OrdinalIgnoreCase));
                            if (n == null) Log.Warn("no shown element " + arg);
                            else WindowHook.Click(n.CenterX, n.CenterY, RootW, RootH);
                            break;
                        }
                        case "wait":
                            Thread.Sleep(int.TryParse(arg, out int ms) ? ms : 500);
                            RefreshAfterInput(access);
                            break;
                        case "clickmode":
                            WindowHook.ClickMode = int.Parse(arg);
                            break;
                        case "clickat":
                        {
                            string[] a = arg.Split(' ');
                            WindowHook.Click(int.Parse(a[0]), int.Parse(a[1]), RootW, RootH);
                            break;
                        }
                        case "cursor":
                        {
                            string[] a = arg.Split(' ');
                            WindowHook.MoveCursor(int.Parse(a[0]), int.Parse(a[1]), RootW, RootH);
                            break;
                        }
                        case "windows":
                        {
                            uint pid = Native.GetCurrentProcessId();
                            Native.EnumWindows((h, lp) =>
                            {
                                Native.GetWindowThreadProcessId(h, out uint wpid);
                                if (wpid != pid) return true;
                                Log.Info($"window {h.ToInt32():X} '{Native.ClassName(h)}' '{Native.WindowText(h)}' visible={Native.IsWindowVisible(h)}");
                                Native.EnumChildWindows(h, (c, lp2) =>
                                {
                                    Log.Info($"  child {c.ToInt32():X} '{Native.ClassName(c)}' '{Native.WindowText(c)}' visible={Native.IsWindowVisible(c)} parent={Native.GetParent(c).ToInt32():X}");
                                    return true;
                                }, IntPtr.Zero);
                                return true;
                            }, IntPtr.Zero);
                            break;
                        }
                        case "type":
                            foreach (char ch in arg)
                            {
                                int vk = char.ToUpperInvariant(ch);
                                if (ch == ' ') vk = 0x20;
                                WindowHook.PostKey(vk, ch);
                                Thread.Sleep(80);
                            }
                            break;
                        case "sendkey":
                            foreach (char ch in arg) { WindowHook.SendKey(char.ToUpperInvariant(ch)); Thread.Sleep(80); }
                            break;
                        case "postchar":
                            // A bare WM_CHAR, with no key message (typing experiments).
                            foreach (char ch in arg) { WindowHook.PostChar(ch); Thread.Sleep(80); }
                            break;
                        case "postkey":
                            if (KeyPress.TryParse(arg, out var pk)) WindowHook.PostKey(pk.Vk, pk.Vk == 0x0D ? '\r' : '\0');
                            break;
                        case "activate":
                        {
                            // Activate the first focus item whose spoken label starts with the argument.
                            var it = access.Items.Find(i => i.Actionable && string.Equals(i.Label, arg, StringComparison.OrdinalIgnoreCase))
                                  ?? access.Items.Find(i => string.Equals(i.Label, arg, StringComparison.OrdinalIgnoreCase))
                                  ?? access.Items.Find(i => i.Actionable && i.Label != null && i.Label.StartsWith(arg, StringComparison.OrdinalIgnoreCase))
                                  ?? access.Items.Find(i => i.Label != null && i.Label.StartsWith(arg, StringComparison.OrdinalIgnoreCase));
                            if (it == null) Log.Warn("no item " + arg);
                            else { access.FocusNode(it.Node, speak: false); access.Activate(it); }
                            RefreshAfterInput(access);
                            break;
                        }
                        case "say":
                            Speech.Say(arg);
                            break;
                        case "press":
                        {
                            // Press a button by name even when hidden or disabled (reaches the developers' scene picker).
                            var n = Screen?.Find(x => string.Equals(x.Name, arg, StringComparison.OrdinalIgnoreCase));
                            if (n == null) Log.Warn("no element " + arg);
                            else
                            {
                                GameThread.Call(GameImage.Rva(IwUi.Fn_ButtonSetEnabled), n.Addr, 1);
                                GameCalls.PressButton(n.Addr);
                            }
                            RefreshAfterInput(access);
                            break;
                        }
                        case "scene":
                        {
                            // "scene 0713": set the developers' scene picker digits (open it first with "press CntCDebugInfoBut").
                            string want = arg.PadLeft(4, '0');
                            for (int d = 1; d <= 4; d++)
                            {
                                for (int guard = 0; guard < 12; guard++)
                                {
                                    var label = ModThread.SnapshotNow()?.Find(x => x.Name == "Digit" + d + "Label");
                                    if (label == null || label.Caption == want[d - 1].ToString()) break;
                                    var btn = Screen.Find(x => x.Name == "Digit" + d + "Plus");
                                    GameCalls.PressButton(btn.Addr);
                                }
                            }
                            RefreshAfterInput(access);
                            break;
                        }
                        case "rootcall":
                        {
                            // "rootcall 1B1100 3": call a RootController method with one argument (end-game screens for testing).
                            string[] a = arg.Split(' ');
                            uint root = 0;
                            GameThread.RunParked(() => root = Mem.U32(GameImage.Rva(IwUi.G_RootController)));
                            uint fn = GameImage.Rva(Convert.ToUInt32(a[0], 16));
                            uint p = a.Length > 1 ? (uint)int.Parse(a[1]) : 0;
                            Log.Info($"rootcall {a[0]} root={root:X8} arg={p}: {GameThread.Call(fn, root, p)?.ToString("X") ?? "no answer"}");
                            RefreshAfterInput(access);
                            break;
                        }
                        case "maptap":
                        {
                            // "maptap x y": MapView::Tapped at a map-image point.
                            string[] a = arg.Split(' ');
                            var mv = Screen?.Find(x => x.Class == "MapView");
                            if (mv == null) { Log.Warn("no MapView"); break; }
                            IntPtr pt = System.Runtime.InteropServices.Marshal.AllocHGlobal(8);
                            System.Runtime.InteropServices.Marshal.WriteInt32(pt, 0, int.Parse(a[0]));
                            System.Runtime.InteropServices.Marshal.WriteInt32(pt, 4, int.Parse(a[1]));
                            GameThread.Call(GameImage.Rva(0x16EC80), mv.Addr, (uint)pt);
                            RefreshAfterInput(access);
                            break;
                        }
                        case "texprobe":
                        {
                            // For shown images without a texture property, find fields that lead to a known texture name.
                            GameThread.RunParked(() => Mem.Guard("texprobe", () =>
                            {
                                Screen?.Find(n =>
                                {
                                    if (n.Class != "CIwUIImage" || n.Texture != 0 || !n.Shown) return false;
                                    var hits = new StringBuilder();
                                    for (uint o = 0; o < 0x140; o += 4)
                                    {
                                        uint p = Mem.U32(n.Addr + o);
                                        if (!Mem.Readable(p) || !Mem.Readable(p + 0x40)) continue;
                                        string name1 = TextureVariants.Name(Mem.U32(p + 4));
                                        if (name1 != null) hits.Append($" +{o:X}->{name1}");
                                        for (uint o2 = 0; o2 < 0x40; o2 += 4)
                                        {
                                            uint q = Mem.U32(p + o2);
                                            if (!Mem.Readable(q)) continue;
                                            string name2 = TextureVariants.Name(Mem.U32(q + 4));
                                            if (name2 != null) hits.Append($" +{o:X}+{o2:X}->{name2}");
                                        }
                                    }
                                    Log.Info($"texprobe {n.Addr:X8} [{n.AbsX},{n.AbsY} {n.W}x{n.H}]{hits}");
                                    return false;
                                });
                            }));
                            break;
                        }
                        case "boxes":
                        {
                            // CCheckBox state bytes, for working out what the game marks on each box.
                            GameThread.RunParked(() => Mem.Guard("boxes", () =>
                                Screen?.Find(n =>
                                {
                                    if (n.Class == "CCheckBox" && n.Shown)
                                    {
                                        var sb = new StringBuilder();
                                        for (uint o = 0xF0; o < 0x108; o++) sb.Append($" {Mem.U8(n.Addr + o):X2}");
                                        Log.Info($"box '{n.Name}' \"{n.Caption}\" checked={n.Checked} F0..107:{sb}");
                                    }
                                    return false;
                                })));
                            break;
                        }
                        case "hexes":
                        {
                            // The explored-hex grid as text: '#' explored, '.' unexplored, ' ' off the map, '@' our tula.
                            var self = Access.ClanMap.Self;
                            var home = self == null ? (-1, -1) : Access.ExploreGrid.HexAt(self.X, self.Y);
                            for (int r = 0; r < Access.ExploreGrid.Rows; r++)
                            {
                                var sb = new StringBuilder(r % 2 == 0 ? " " : "");
                                for (int c = 0; c < Access.ExploreGrid.Cols; c++)
                                {
                                    char ch = !Access.ExploreGrid.OnMap(r, c) ? ' ' : (r, c) == home ? '@' : Access.ExploreGrid.Explored(r, c) == true ? '#' : '.';
                                    sb.Append(ch).Append(' ');
                                }
                                Log.Info("hex " + r.ToString("D2") + " " + sb);
                            }
                            break;
                        }
                        case "cells":
                        {
                            // Inspect the map cells (explore-anywhere experiment).
                            GameThread.RunParked(() => Mem.Guard("cells", () =>
                            {
                                uint b = Mem.U32(GameImage.Rva(0x4B2438)), e = Mem.U32(GameImage.Rva(0x4B243C));
                                int n = (int)((e - b) / 4);
                                Log.Info($"cells: {n}");
                                for (int i = 0; i < n && i < 400; i++)
                                {
                                    uint c = Mem.U32(b + 4 * (uint)i);
                                    var sb = new StringBuilder();
                                    for (uint o = 0x04; o < 0x60; o += 2) sb.Append($" {(ushort)Mem.I16(c + o):X4}");
                                    Log.Info($"  cell {i} at ({Mem.I16(c + 0x1A)},{Mem.I16(c + 0x1C)}) raw{sb}");
                                }
                            }));
                            break;
                        }
                        case "clans":
                        {
                            // Inspect the clan table (map positions experiment).
                            GameThread.RunParked(() => Mem.Guard("clans", () =>
                            {
                                uint self = Mem.U32(GameImage.Rva(0x4B1278));
                                uint table = Mem.U32(GameImage.Rva(0x4B1280));
                                int count = Mem.I16(GameImage.Rva(0x4B1270));
                                uint cells = Mem.U32(GameImage.Rva(0x4B2438));
                                string Describe(uint c)
                                {
                                    uint b = Mem.U32(c + 0x100), e = Mem.U32(c + 0x104);
                                    long sx = 0, sy = 0; int n = 0;
                                    for (uint p = b; p < e && n < 64; p += 2, n++)
                                    {
                                        uint cell = Mem.U32(cells + 4 * (uint)Mem.I16(p));
                                        sx += Mem.I16(cell + 0x1A); sy += Mem.I16(cell + 0x1C);
                                    }
                                    uint nb = Mem.U32(c + 0x114), ne = Mem.U32(c + 0x118);
                                    string name = nb != 0 && ne > nb && ne - nb < 64 ? Mem.Utf8(nb, (int)(ne - nb)) : "?";
                                    return $"t36={Mem.I16(c + 0x36)} t38={Mem.I16(c + 0x38)} cells={n} at=({(n > 0 ? sx / n : -1)},{(n > 0 ? sy / n : -1)}) name='{name}' raw114={Mem.U32(c + 0x114):X8} {Mem.U32(c + 0x118):X8} {Mem.U32(c + 0x11C):X8} {Mem.U32(c + 0x120):X8} {Mem.U32(c + 0x124):X8} {Mem.U32(c + 0x128):X8}";
                                }
                                Log.Info($"clans: self {self:X8} {Describe(self)}; table {table:X8} count {count}");
                                uint header = Mem.U32(self + 0x170);
                                void Walk(uint node, int depth)
                                {
                                    if (node == 0 || node == header || depth > 40) return;
                                    Walk(Mem.U32(node + 8), depth + 1);
                                    var sb = new StringBuilder();
                                    for (uint o = 0x10; o < 0x40; o += 4) sb.Append($" {Mem.U32(node + o):X8}");
                                    Log.Info($"  known: id {Mem.I16(node + 0x10)} flag24 {Mem.I32(node + 0x24)} raw{sb}");
                                    Walk(Mem.U32(node + 0xC), depth + 1);
                                }
                                Log.Info($"  set header {header:X8} parent {Mem.U32(header + 4):X8} +8 {Mem.U32(header + 8):X8} +C {Mem.U32(header + 0xC):X8}");
                                Walk(Mem.U32(header + 4), 0);
                                for (int i = 0; i < count && i < 200; i++)
                                {
                                    uint c = Mem.U32(table + 4 * (uint)i);
                                    if (c != 0) Log.Info($"  clan {i + 1}: {Describe(c)}");
                                }
                            }));
                            break;
                        }
                        case "check":
                        {
                            // "check name 1|0": set a checkbox by element name.
                            string[] a = arg.Split(' ');
                            var n = Screen?.Find(x => string.Equals(x.Name, a[0], StringComparison.OrdinalIgnoreCase));
                            if (n == null) Log.Warn("no element " + a[0]);
                            else GameCalls.SetChecked(n.Addr, a.Length < 2 || a[1] != "0");
                            RefreshAfterInput(access);
                            break;
                        }
                        default:
                            Log.Warn("unknown command " + cmd);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Log.Exception("command " + line, ex);
                }
            }
            Log.Info("CMD done");
        }

        /// <summary>Snapshot the UI now (outside the normal tick), for reading the result of an action.</summary>
        public static UiNode SnapshotNow()
        {
            UiNode snap = null;
            if (GameThread.RunParked(() => Mem.Guard("snapshot", () => snap = UiReader.ReadScreen())) && snap != null)
                Screen = snap;
            return Screen;
        }

        /// <summary>Take a fresh snapshot and let the access layer react, between scripted keys.</summary>
        private static void RefreshAfterInput(Access.AccessController access)
        {
            Thread.Sleep(150);
            UiNode snap = null;
            if (GameThread.RunParked(() => Mem.Guard("snapshot", () => snap = UiReader.ReadScreen())) && snap != null)
                Screen = snap;
            access.Tick(Screen);
        }
    }
}
