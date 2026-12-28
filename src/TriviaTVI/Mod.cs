using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TriviaTVI.Game;
using TriviaTVI.Input;
using TriviaTVI.UE;
using TriviaTVI.Ui;

namespace TriviaTVI
{
    /// <summary>Top level of the mod: everything here runs on the game thread.</summary>
    internal static class Mod
    {
        public static void Init()
        {
            Log.Info("Mod.Init on game thread " + Native.GetCurrentThreadId());
            Speech.Say("Trivia TVI loaded.");
            Subtitles.Init();
        }

        private static UObj _world;

        public static void Tick()
        {
            var world = Player.World;
            if (world != _world)
            {
                Log.Info($"World: {(world.IsNull ? "none" : world.PathName)}");
                _world = world;
                Widgets.Invalidate();
                Objects.ForgetInstances();
                Focus.ForgetInstances();
                Screens.Reset();
                Pages.Reset();
                Displays.Reset();
                Overlays.Reset();
                Question.Reset();
                Score.Reset();
                NumberLine.Reset();
                MapPicker.Reset();
                Solution.Reset();
                Bindings.Reset();
            }
            Commands.Poll();
            TestMode.Tick();
            if ((DateTime.Now - _lastRead).TotalMilliseconds < 90) return;
            _lastRead = DateTime.Now;
            Guard("screens", Screens.Tick);
            Guard("subtitles", Subtitles.Tick);
            Guard("question", Question.Tick);
            Guard("score", Score.Tick);
            Guard("numberline", NumberLine.Tick);
            Guard("map", MapPicker.Tick);
            Guard("solution", Solution.Tick);
            Guard("displays", Displays.Tick);
            Guard("held keys", () => HeldKeys.Want(!MapPicker.Active().IsNull || !NumberLine.Active().IsNull));
            if (++_slowTick % 2 == 0) Guard("overlays", Overlays.Tick);
        }

        private static DateTime _lastRead = DateTime.MinValue;
        private static int _slowTick;
        private static readonly HashSet<string> Failures = new HashSet<string>();

        /// <summary>One reader failing (a widget half torn down) must not stop the others.</summary>
        private static void Guard(string what, Action a)
        {
            try { a(); }
            catch (Exception ex) { if (Failures.Add(what + ex.GetType().Name + ex.Message)) Log.Exception(what, ex); }
        }

        public static void OnFocusGained() { }

        public static bool OnKey(KeyEvent ev)
        {
            if (ev.Down && !ev.Repeat)
                Log.Key((ev.Injected ? "inject " : "") + (Keys.CtrlDown ? "ctrl+" : "") + (Keys.ShiftDown ? "shift+" : "") + Keys.Name(ev.Vk));

            // Shift and an arrow on a map: one small step of the pin.
            if (MapPicker.OnKey(ev)) return true;

            switch (ev.Vk)
            {
                case Keys.F1: if (Press(ev)) Speech.Say(Help()); return true;
                case Keys.F2: if (Press(ev)) Speech.Say(Speech.Last); return true;
                case Keys.F3:
                    if (Press(ev)) Speech.Say(Keys.ShiftDown ? WholeScreen() : Screens.Current() ?? OnQuestion() ?? "Nothing selected.");
                    return true;
                case Keys.F4: if (Press(ev)) Speech.Say(Question.ReadAll()); return true;
                case Keys.F5: if (Press(ev)) Speech.Say(Score.Status()); return true;
                case Keys.F6: if (Press(ev)) Subtitles.Toggle(); return true;
                case Keys.F7: if (Press(ev)) Subtitles.Review(-1); return true;
                case Keys.F8: if (Press(ev)) Subtitles.Review(1); return true;
                case Keys.PageDown: if (ev.Down) Reader.Next(); return true;
                case Keys.PageUp: if (ev.Down) Reader.Previous(); return true;
                case Keys.Home: if (Press(ev)) Reader.First(); return true;
                case Keys.End: if (Press(ev)) Reader.Last(); return true;
            }
            if (ev.Vk == Keys.Return && Press(ev)) Screens.OnEnter();
            // A key the game handles (Enter on a classmate) can change a detail panel.
            if (Press(ev)) Screens.WatchDetails();
            return false;
        }

        private static bool Press(KeyEvent ev) => ev.Down && !ev.Repeat;

        private static string OnQuestion()
        {
            var lines = Question.Lines();
            return lines.Count == 0 ? null : TextUtil.Sentences(lines);
        }

        private static string WholeScreen()
        {
            var lines = Screens.AllLines();
            if (lines.Count == 0) lines = Question.Lines();
            if (lines.Count == 0) lines = Displays.Lines();
            return lines.Count == 0 ? "Nothing to read." : TextUtil.Sentences(lines);
        }

        /// <summary>The keys of the screen that is up, then the mod's own.</summary>
        private static string Help()
        {
            var here = Screens.ActiveRoot;
            string now = !here.IsNull ? Screens.Hints(here, false) : null;
            if (now == null)
            {
                var asked = Question.KeyedScreen();
                if (asked.IsNull) asked = MapPicker.Active();
                if (asked.IsNull) asked = NumberLine.Active();
                if (!asked.IsNull) now = Prompts.Extra(asked);
            }
            return (now == null ? "" : "On this screen: " + now + ". ") + Keyboard;
        }

        private const string Keyboard =
            "Trivia TVI keys. The game's own keys move and choose: arrows, Enter, Escape. " +
            "F2 repeats. F3 says what is selected, Shift F3 reads the whole screen. " +
            "Page Down and Page Up read the screen line by line, Home and End go to its first and last line. " +
            "F4 reads the question and its answers. F5 says the scores and the cheats you have left. " +
            "On a map question, Shift and an arrow move the pin one small step. " +
            "F6 turns reading subtitles on or off. F7 and F8 go back and forward through past subtitles.";

        public static void InjectKey(string name)
        {
            bool shift = false, ctrl = false, alt = false;
            while (name.Contains("+"))
            {
                int p = name.IndexOf('+');
                string m = name.Substring(0, p).ToLowerInvariant();
                if (m == "shift") shift = true; else if (m == "ctrl") ctrl = true; else if (m == "alt") alt = true;
                name = name.Substring(p + 1);
            }
            int vk = Keys.Parse(name);
            if (vk < 0) { Log.Warn("unknown key " + name); return; }
            Keys.FakeShift = shift; Keys.FakeCtrl = ctrl; Keys.FakeAlt = alt;
            try
            {
                GameThread.InjectKey(vk, true);
                GameThread.InjectKey(vk, false);
            }
            finally { Keys.FakeShift = Keys.FakeCtrl = Keys.FakeAlt = false; }
        }

        private static readonly List<System.Threading.Timer> HeldTimers = new List<System.Threading.Timer>();

        public static bool Command(List<string> parts)
        {
            switch (parts[0].ToLowerInvariant())
            {
                case "hold":
                    {
                        // hold <key> <ms>: the key goes to the game window, held down for ms.
                        int vk = Keys.Parse(parts[1]);
                        int ms = int.Parse(parts[2]);
                        Native.PostMessageW(GameThread.Hwnd, Native.WM_KEYDOWN, (IntPtr)vk, (IntPtr)1);
                        var t = new System.Threading.Timer(_ => Native.PostMessageW(GameThread.Hwnd, Native.WM_KEYUP, (IntPtr)vk, unchecked((IntPtr)(long)0xC0000001)), null, ms, System.Threading.Timeout.Infinite);
                        HeldTimers.Add(t);
                        return true;
                    }
                case "findtext":
                    {
                        // findtext <substring>: every text widget showing it, with its owner chain.
                        var sb = new StringBuilder();
                        string want = string.Join(" ", parts.GetRange(1, parts.Count - 1));
                        foreach (var o in Objects.All())
                        {
                            if (o.IsDefault || !(o.IsA("TextBlock") || o.IsA("RichTextBlock")) || Objects.IsTemplate(o)) continue;
                            string t = Widgets.OwnText(o);
                            if (t == null || t.IndexOf(want, StringComparison.OrdinalIgnoreCase) < 0) continue;
                            sb.AppendLine($"#{o.Index} shown={Widgets.IsShown(o)} {o.PathName} \"{t}\"");
                        }
                        Directory.CreateDirectory(Commands.DumpDir);
                        File.WriteAllText(Path.Combine(Commands.DumpDir, "findtext.txt"), sb.ToString());
                        Log.Info("findtext -> findtext.txt");
                        return true;
                    }
                case "subparts":
                    {
                        var sys = Objects.Instance("SubtitleSystem");
                        var p = sys.Prop("SubtitleParts");
                        unsafe
                        {
                            var arr = new TArray((IntPtr)((byte*)sys.P + p.Offset));
                            for (int i = 0; i < arr.Num; i++)
                                Log.Info($"subpart {i}: {Values.FText(arr.ElemAddr(i, 0x18))}");
                        }
                        return true;
                    }
                case "prompts":
                    {
                        // Every screen's key prompts, and the ones on the bar.
                        foreach (var w in Focus.InstancesOf("NavRootWidget"))
                        {
                            if (!Widgets.IsShown(w)) continue;
                            bool input = false;
                            try { input = w.Call("HasInput") is bool b && b; } catch { }
                            if (input) Log.Info($"prompts {w.ClassName}: {string.Join("; ", Prompts.Of(w).ConvertAll(p => $"{p.Key} [{p.Action}] {p.Text}"))} => {Prompts.Extra(w)}");
                        }
                        foreach (var bar in Focus.InstancesOf("WBP_ButtonPromptBarView_C"))
                            Log.Info("prompt bar: " + string.Join(", ", Focus.Strings(bar, true)));
                        return true;
                    }
                case "pad":
                    {
                        // pad <n>: the device the game names keys for (0 keyboard, 1 Xbox, 3 PS5), until the next key.
                        var dev = Objects.Instance("InputDeviceDetection");
                        unsafe { *(byte*)dev.Addr("CurrentDeviceType") = byte.Parse(parts[1]); }
                        return true;
                    }
                case "mapscan":
                    MapPicker.Scan();
                    return true;
                case "mapsurvey":
                    MapPicker.Survey();
                    return true;
                case "rightanswer":
                    if (Speech.Quiet) Question.RightAnswer();
                    return true;
                case "mapspots":
                    MapPicker.Spots();
                    return true;
                case "mappin":
                    MapPicker.PutPin(string.Join(" ", parts.GetRange(1, parts.Count - 1)));
                    return true;
                case "gamekey":
                    {
                        // Posts the key to the game window as if typed (the mod does not see it).
                        int vk = Keys.Parse(parts[1]);
                        Native.PostMessageW(GameThread.Hwnd, Native.WM_KEYDOWN, (IntPtr)vk, (IntPtr)1);
                        Native.PostMessageW(GameThread.Hwnd, Native.WM_KEYUP, (IntPtr)vk, unchecked((IntPtr)(long)0xC0000001));
                        return true;
                    }
            }
            return false;
        }
    }
}
