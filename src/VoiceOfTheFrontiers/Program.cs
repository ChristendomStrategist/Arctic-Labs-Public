using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using VoiceOfTheFrontiers.Access;
using VoiceOfTheFrontiers.Game;
using VoiceOfTheFrontiers.Input;

namespace VoiceOfTheFrontiers
{
    internal static class Program
    {
        public const string Version = "0.5.0";
        private const int ReadEveryMs = 200;   // scene re-read cadence (turn-based game; navigation uses the cached tree)

        public static string AppDir { get; private set; }
        public static GameProcess Game { get; private set; }
        public static Rtti Rtti { get; private set; }
        public static SceneReader Reader { get; private set; }
        public static GameWindow Window { get; private set; }
        public static AccessController Controller { get; private set; }

        private static readonly InputHook Hook = new InputHook();
        private static Mutex _single;
        private static string _cmdPath;
        private static UiNode _scene;

        [STAThread]
        private static int Main(string[] args)
        {
            AppDir = AppContext.BaseDirectory;
            if (args.Length >= 2 && args[0] == "--selftest") return SelfTest.Run(args[1]);

            // One companion at a time: two would both speak every line and both claim the keys.
            _single = new Mutex(true, "VoiceOfTheFrontiers.SingleInstance", out bool first);
            if (!first)
            {
                Speech.Init(AppDir);
                Speech.Say("Voice of the Frontiers is already running.");
                Thread.Sleep(2500);
                return 1;
            }

            Log.Init(AppDir);
            Log.Info($"=== Voice of the Frontiers {Version} starting ===");
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                Log.Error("fatal: " + e.ExceptionObject);
                Speech.Say("Voice of the Frontiers stopped because of an error. Please restart it.");
            };
            Speech.Init(AppDir);
            GameNames.Load();
            Settings.Load();
            _cmdPath = Path.Combine(AppDir, "VoiceOfTheFrontiers.cmd");

            Hook.GameForeground = () => Window != null && Window.IsForeground;
            Hook.ShouldCapture = k => Controller != null && Controller.ShouldCapture(k);
            Hook.Install();

            Speech.Say("Voice of the Frontiers starting. Waiting for the game.");
            Run();
            return 0;
        }

        private static void Run()
        {
            var sw = Stopwatch.StartNew();
            long lastRead = -ReadEveryMs;
            while (true)
            {
                if (Game == null || !Game.Attached)
                {
                    if (!TryAttach()) { Native.PumpWait(null, 500); PollCommands(); continue; }
                }

                Native.PumpWait(Hook.Arrived, ReadEveryMs);

                // Detach if the game exited (its image can no longer be read).
                if (!Game.CanRead(Game.Base)) { Detach(); continue; }

                Window.Find();

                // Keys first: they act on the last snapshot, so a key never waits for a scene read.
                while (Hook.TryDequeue(out var key))
                {
                    Log.Key(key.ToString());
                    Guard("key " + key, () => Controller.HandleKey(key));
                }

                // Re-read the scene on a cadence (screen-change detection); navigation
                // between reads uses the cached tree, which is stable for this game.
                if (sw.ElapsedMilliseconds - lastRead >= ReadEveryMs)
                {
                    long t0 = sw.ElapsedMilliseconds;
                    long t1 = t0;
                    Guard("tick", () =>
                    {
                        _scene = Reader.ReadScene();
                        t1 = sw.ElapsedMilliseconds;
                        Controller.Tick(_scene);
                    });
                    long t2 = sw.ElapsedMilliseconds;
                    if (t2 - t0 > 120) Log.Debug($"slow tick: read {t1 - t0} ms ({Reader.LastNodeCount} nodes), model {t2 - t1} ms");
                    lastRead = sw.ElapsedMilliseconds;
                }

                PollCommands();
            }
        }

        // An error while reading the game (it can change a node while we read it)
        // or handling a key must never end the companion: log it, speak it at most
        // once a minute, and carry on with the next snapshot.
        private static long _lastErrorSpoken = -60000;
        private static readonly Stopwatch Uptime = Stopwatch.StartNew();

        private static void Guard(string what, Action action)
        {
            try { action(); }
            catch (Exception ex)
            {
                Log.Exception(what, ex);
                if (Uptime.ElapsedMilliseconds - _lastErrorSpoken > 60000)
                {
                    _lastErrorSpoken = Uptime.ElapsedMilliseconds;
                    Speech.Queue("Voice of the Frontiers hit an error and carried on. It is in the log.");
                }
            }
        }

        private static int _imageFailures;

        private static bool TryAttach()
        {
            Game = GameProcess.Find();
            if (Game == null) return false;
            // The class map and the singletons come from the running game itself, so
            // any game version works. (Right after launch the image may not be readable yet.)
            if (!Game.LoadImage())
            {
                Game.Dispose();
                Game = null;
                if (++_imageFailures == 10) Speech.Say("Voice of the Frontiers cannot read this version of the game. Details are in the log.");
                return false;
            }
            _imageFailures = 0;
            Rtti = Game.Rtti;
            Reader = new SceneReader(Game, Rtti);
            Window = new GameWindow(Game.Pid);
            Controller = new AccessController(Game, Rtti, Reader, Window);
            Speech.Say("Connected to Star Traders Frontiers.");
            Log.Info("connected");
            return true;
        }

        private static void Detach()
        {
            Log.Info("game exited; detaching");
            Game?.Dispose();
            Game = null; Reader = null; Window = null; Controller = null; _scene = null;
            Speech.Say("Star Traders Frontiers closed.");
        }

        // ---- diagnostics: a command file drives the app without focusing the game ----
        // Lines written to <appdir>\VoiceOfTheFrontiers.cmd run once, then the file is deleted.
        //   dump [name]      write the current scene tree to VoiceOfTheFrontiers.dump[.name].txt
        //   say <text>       speak text (check the speech path)
        private static void PollCommands()
        {
            if (!File.Exists(_cmdPath)) return;
            string[] lines;
            try { lines = File.ReadAllLines(_cmdPath); File.Delete(_cmdPath); }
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
                        case "dump": DumpScene(arg); break;
                        case "rtti": Rtti?.Dump(Path.Combine(AppDir, "VoiceOfTheFrontiers.rtti.txt")); break;
                        case "items": DumpItems(arg); break;
                        case "say": Speech.Say(arg); break;
                        case "key":
                            foreach (string part in arg.Split(' '))
                                if (Vks.TryParse(part, out var kp)) { Log.Key(kp + " (injected)"); Controller?.HandleKey(kp); }
                                else Log.Warn("bad key " + part);
                            break;
                        case "click":
                            {
                                var a = arg.Split(' ');
                                Window.ClickClient(int.Parse(a[0]), int.Parse(a[1]));
                                break;
                            }
                        case "focus":
                            // Move the controller's focus to the first item whose label contains the text (test driver).
                            if (Controller != null && !Controller.FocusByLabel(arg)) Log.Warn("focus: no item matching " + arg);
                            break;
                        case "press":
                            // focus + Enter in one step.
                            if (Controller != null && Controller.FocusByLabel(arg)) Controller.HandleKey(new KeyPress(Vks.Enter));
                            else Log.Warn("press: no item matching " + arg);
                            break;
                        case "gamekey":
                            if (Vks.TryParse(arg, out var gk)) { Log.Info("post game key " + gk); Window.PressKey(gk.Vk); }
                            break;
                        case "gametype":
                            // "gametype spice\r": \r finishes the entry, \b deletes.
                            Window.TypeChars(arg.Replace("\\r", "\r").Replace("\\b", "\b"));
                            break;
                        case "tapworld":
                            {
                                var a = arg.Split(' ');
                                Reader.ReadScene(); // refresh design size
                                Window.ClickWorld(float.Parse(a[0]), float.Parse(a[1]), Reader.DesignW, Reader.DesignH, out int cx, out int cy);
                                Log.Info($"tapworld ({a[0]},{a[1]}) -> client ({cx},{cy})");
                                break;
                            }
                        default: Log.Warn("unknown command " + cmd); break;
                    }
                }
                catch (Exception ex) { Log.Exception("cmd " + line, ex); }
            }
            Log.Info("CMD done");
        }

        private static void DumpScene(string name)
        {
            var root = Reader.ReadScene();
            _scene = root;
            string file = Path.Combine(AppDir, "VoiceOfTheFrontiers.dump" + (name.Length > 0 ? "." + name : "") + ".txt");
            var sb = new StringBuilder();
            if (root == null) sb.AppendLine("(no running scene found)");
            else
            {
                Window.ClientSize(out int cw, out int ch);
                sb.AppendLine($"# scene {root.Class} @{root.Addr:X8}  client {cw}x{ch}  base {Game.Base:X8}");
                Walk(root, 0, sb);
            }
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
            Log.Info($"dumped {file}");
            Speech.Say("Dumped.");
        }

        private static void Walk(UiNode n, int depth, StringBuilder sb)
        {
            sb.Append(new string(' ', depth * 2)).AppendLine(n.ToString());
            foreach (var c in n.Children) Walk(c, depth + 1, sb);
        }

        /// <summary>Write what the reader presents on this screen, in order: the ground truth for "what does a player hear".</summary>
        private static void DumpItems(string name)
        {
            var root = Reader.ReadScene();
            _scene = root;
            var m = ScreenModel.Build(root, Rtti, Reader.DesignW, Reader.DesignH);
            string file = Path.Combine(AppDir, "VoiceOfTheFrontiers.items" + (name.Length > 0 ? "." + name : "") + ".txt");
            var sb = new StringBuilder();
            sb.AppendLine($"# screen {m.ScreenClass} ({ScreenNames.For(m)})  root {m.Root?.Class} {m.Root?.Addr:X8}  modal={m.IsModal}  title={m.Title}");
            var swm = Stopwatch.StartNew();
            for (int i = 0; i < 5; i++) ScreenModel.Build(root, Rtti, Reader.DesignW, Reader.DesignH);
            sb.AppendLine($"# {Reader.LastNodeCount} nodes, {Reader.Frames.Count} frames, model build {swm.ElapsedMilliseconds / 5.0:0.0} ms");
            for (int i = 0; i < m.Items.Count; i++)
            {
                var it = m.Items[i];
                sb.AppendLine($"{i,3} r{it.Region,-2} {it.Kind,-8} {it.Speak()}" +
                              (it.Description != null ? "  // " + it.Description : "") +
                              $"   <{Rtti.Short(it.Node.Class)} {it.Node.Addr:X8} @({it.Node.WorldX:0},{it.Node.WorldY:0}) [{it.Node.Frame}]>");
            }
            if (!m.TreeIsFlat)
            {
                sb.AppendLine("# tree");
                foreach (var it in m.TreeItems)
                {
                    string label = it.Kind == ItemKind.Group
                        ? $"[{it.Label}] ({it.Children.Count}){(it.StartOpen ? " open" : "")}"
                        : $"{it.Kind,-8} {it.Label}{(it.HasChildren ? $"  (+{it.Children.Count})" : "")}  <{it.Node?.Addr:X8}>";
                    sb.AppendLine(new string(' ', 2 * it.Depth + 2) + label);
                }
            }
            else sb.AppendLine("# tree: flat");
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
            Log.Info($"items written {file}");
        }
    }
}
