using System;
using System.Collections.Generic;
using System.Text;

namespace FtlAccessPlus
{
    internal struct Utterance
    {
        public string Text;
        public bool Interrupt;
    }

    /// <summary>
    /// Every FtlAccess announcement ends in ScreenReaderService::Output. The add-on
    /// hooks it so it can run FtlAccess's own key handling silently (letter
    /// navigation presses Down until a name matches) and then speak only the
    /// result. Captures nest; Output adds to the innermost one.
    /// </summary>
    internal static class Speech
    {
        private static Ftl.OutputFn _original;
        private static readonly Ftl.OutputFn Detour = OnOutput;
        private static readonly Stack<List<Utterance>> Captures = new Stack<List<Utterance>>();

        // AccessibilityService: +0 ready flag, +4 last announcement (std::wstring), +0x1C ScreenReaderService.
        private const int LastAnnouncement = 0x04;
        private const int ScreenReader = 0x1C;

        public static void Install()
        {
            _original = Targets.Output.Prepare(Detour);
            Targets.Output.Activate();
        }

        private static byte OnOutput(IntPtr self, IntPtr wstr, int interrupt)
        {
            try
            {
                bool intr = (interrupt & 0xFF) != 0;
                if (Captures.Count > 0)
                {
                    string text = Mem.ReadWString(wstr);
                    Captures.Peek().Add(new Utterance { Text = text, Interrupt = intr });
                    Dev.Speech("held", text, intr);
                    return 1;
                }
                if (Dev.Enabled)
                {
                    Dev.Speech("SPEAK", Mem.ReadWString(wstr), intr);
                    if (Dev.Quiet) return 1;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Speech.OnOutput", ex);
            }
            return _original(self, wstr, interrupt);
        }

        public static void Begin() => Captures.Push(new List<Utterance>());

        public static List<Utterance> End() => Captures.Count > 0 ? Captures.Pop() : new List<Utterance>();

        public static string Join(List<Utterance> list)
        {
            var sb = new StringBuilder();
            foreach (var u in list)
            {
                if (string.IsNullOrWhiteSpace(u.Text)) continue;
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(u.Text.Trim());
            }
            return sb.ToString();
        }

        /// <summary>Speaks new text through FtlAccess, so it is logged and can be repeated.</summary>
        public static void Speak(string text, bool interrupt)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            IntPtr service = Ftl.ServiceGetInstance();
            if (service == IntPtr.Zero) return;
            using (var w = new NativeWString(text))
                Ftl.Announce(service, w.Ptr, interrupt ? 1 : 0);
        }

        /// <summary>Lets held announcements through, in order, as FtlAccess made them.</summary>
        public static void Replay(List<Utterance> list)
        {
            IntPtr service = Ftl.ServiceGetInstance();
            if (service == IntPtr.Zero) return;
            foreach (var u in list)
            {
                if (string.IsNullOrEmpty(u.Text)) continue;
                using (var w = new NativeWString(u.Text))
                    OnOutput(service + ScreenReader, w.Ptr, u.Interrupt ? 1 : 0);
            }
        }

        /// <summary>The last text FtlAccess actually spoke (what Repeat reads).</summary>
        public static string Last()
        {
            IntPtr service = Ftl.ServiceGetInstance();
            return service == IntPtr.Zero ? "" : Mem.ReadWString(service + LastAnnouncement);
        }
    }
}
