using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;

namespace FtlAccessPlus
{
    /// <summary>
    /// Test mode, on only when dev.flag exists beside the add-on. Every
    /// announcement goes to FtlAccessPlus-speech.log and, unless dev.flag
    /// contains "loud", is not spoken. Commands written to dev.cmd run on the
    /// game thread, one per frame, so tests need neither focus nor real keys:
    ///   key down | key 0x112 | key a     CApp::OnKeyDown, through every hook
    ///   important 1 | important -1        StarMapHandler::MoveImportant
    ///   state                             log Ship Review fields
    ///   say text                          speak through FtlAccess
    ///   wait 30                           skip frames
    /// </summary>
    internal static class Dev
    {
        public static bool Enabled { get; private set; }
        public static bool Quiet { get; private set; }

        private static string _dir, _speechLog, _cmdFile;
        private static readonly object Gate = new object();
        private static readonly Queue<string> Pending = new Queue<string>();
        private static int _frame, _wait;
        private static Ftl.ThisPtrFn _afterLoopOriginal;
        private static readonly Ftl.ThisPtrFn AfterLoopDetour = OnAfterLoop;
        private static Ftl.ThisIntFn _onKeyDown;
        private static string _gameDir;

        public static void Init(string dir)
        {
            _dir = dir;
            string flag = Path.Combine(dir, "dev.flag");
            Enabled = File.Exists(flag);
            if (!Enabled) return;
            string content = "";
            try { content = File.ReadAllText(flag); } catch { }
            Quiet = content.IndexOf("loud", StringComparison.OrdinalIgnoreCase) < 0;
            _speechLog = Path.Combine(dir, "FtlAccessPlus-speech.log");
            _cmdFile = Path.Combine(dir, "dev.cmd");
            try { File.WriteAllText(_speechLog, "", Encoding.UTF8); } catch { }
            Log.Info("test mode on" + (Quiet ? " (speech logged, not spoken)" : " (speech logged and spoken)"));
        }

        public static void Speech(string kind, string text, bool interrupt)
        {
            if (!Enabled) return;
            Append(kind + (interrupt ? "!" : " ") + " " + text);
        }

        public static void Note(string text)
        {
            if (!Enabled) return;
            Append("NOTE  " + text);
            Log.Info(text);
        }

        private static void Append(string line)
        {
            lock (Gate)
            {
                try { File.AppendAllText(_speechLog, DateTime.Now.ToString("HH:mm:ss.fff") + " " + line + Environment.NewLine, Encoding.UTF8); }
                catch { }
            }
        }

        public static void Install(string gameDir)
        {
            if (!Enabled) return;
            _gameDir = gameDir;
            Sound.Install();
            _afterLoopOriginal = Targets.HudAfterLoop.Prepare(AfterLoopDetour);
            Targets.HudAfterLoop.Activate();
        }

        /// <summary>FTL's CApp::OnKeyDown, as FtlAccess's ZHL loader logged it this run.</summary>
        private static Ftl.ThisIntFn FindOnKeyDown(string gameDir)
        {
            try
            {
                // FtlAccess keeps the log open for writing; share it back.
                string log;
                using (var fs = new FileStream(Path.Combine(gameDir, "FtlAccess-zhl.log"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var r = new StreamReader(fs)) log = r.ReadToEnd();
                var m = Regex.Match(log, @"Found address for CApp::OnKeyDown: 0x([0-9a-fA-F]+)");
                if (!m.Success) { Log.Warn("dev: CApp::OnKeyDown not in FtlAccess-zhl.log"); return null; }
                IntPtr at = (IntPtr)int.Parse(m.Groups[1].Value, NumberStyles.HexNumber);
                Log.Info("dev: CApp::OnKeyDown at " + Mem.Hex(at) + ", starts " + Mem.Bytes(at, 5));
                return (Ftl.ThisIntFn)Marshal.GetDelegateForFunctionPointer(at, typeof(Ftl.ThisIntFn));
            }
            catch (Exception ex)
            {
                Log.Error("dev: CApp::OnKeyDown", ex);
                return null;
            }
        }

        [HandleProcessCorruptedStateExceptions, SecurityCritical]
        private static void OnAfterLoop(IntPtr self, IntPtr app)
        {
            _afterLoopOriginal(self, app);
            try
            {
                if (++_frame % 10 == 0) ReadCommands();
                if (_wait > 0) { _wait--; return; }
                if (Pending.Count > 0) Run(app, Pending.Dequeue());
            }
            catch (Exception ex)
            {
                Log.Error("dev command", ex);
            }
        }

        private static void ReadCommands()
        {
            if (!File.Exists(_cmdFile)) return;
            string[] lines;
            try
            {
                lines = File.ReadAllLines(_cmdFile);
                File.Delete(_cmdFile);
            }
            catch { return; }
            foreach (var raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                if (line.StartsWith("key ", StringComparison.OrdinalIgnoreCase))
                {
                    // one key per frame
                    foreach (var k in line.Substring(4).Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries))
                        Pending.Enqueue("key " + k);
                }
                else Pending.Enqueue(line);
            }
        }

        private static void Run(IntPtr app, string cmd)
        {
            Append("CMD   " + cmd);
            string[] p = cmd.Split(new[] { ' ' }, 2);
            string arg = p.Length > 1 ? p[1].Trim() : "";
            switch (p[0].ToLowerInvariant())
            {
                case "key":
                    int key = ParseKey(arg);
                    if (_onKeyDown == null) _onKeyDown = FindOnKeyDown(_gameDir);
                    if (_onKeyDown == null || app == IntPtr.Zero || key == 0) { Append("NOTE  cannot send key " + arg); return; }
                    _onKeyDown(app, key);
                    break;
                case "important":
                    Ftl.StarMapMoveImportant(Ftl.StarMapGetInstance(), int.Parse(arg, CultureInfo.InvariantCulture));
                    break;
                case "say":
                    FtlAccessPlus.Speech.Speak(arg, true);
                    break;
                case "wait":
                    _wait = int.Parse(arg, CultureInfo.InvariantCulture);
                    break;
                case "state":
                    IntPtr h = Ftl.HudGetInstance();
                    Append(string.Format("NOTE  hud open={0} view={1} focus={2} weapons={3} visibility={4} enemy={5}",
                        Mem.U8(h + Hud.Open), Mem.I32(h + Hud.View), Mem.I32(h + Hud.Focus),
                        (Mem.I32(h + Hud.WeaponsEnd) - Mem.I32(h + Hud.WeaponsBegin)) / Hud.WeaponViewSize,
                        app == IntPtr.Zero ? -1 : Ftl.GetVisibility(app),
                        app != IntPtr.Zero && WeaponHotkeys.EnemyPresent(app)));
                    break;
                default:
                    Append("NOTE  unknown command");
                    break;
            }
        }

        private static readonly Dictionary<string, int> KeyNames = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "up", 0x111 }, { "down", 0x112 }, { "right", 0x113 }, { "left", 0x114 },
            { "home", 0x116 }, { "end", 0x117 }, { "enter", 0x0D }, { "esc", 0x1B }, { "escape", 0x1B },
            { "tab", 0x09 }, { "space", 0x20 }, { "backspace", 0x08 }, { "f12", 0x125 },
        };

        private static int ParseKey(string s)
        {
            if (KeyNames.TryGetValue(s, out int k)) return k;
            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) return int.Parse(s.Substring(2), NumberStyles.HexNumber);
            if (s.Length == 1) return char.ToLowerInvariant(s[0]);
            return int.TryParse(s, out k) ? k : 0;
        }
    }
}
