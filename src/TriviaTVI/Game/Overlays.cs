using System;
using System.Collections.Generic;
using System.Linq;
using TriviaTVI.UE;
using TriviaTVI.Ui;

namespace TriviaTVI.Game
{
    /// <summary>
    /// Screens with nothing to focus ("Press any button", the seizure warning,
    /// loading) and pop-ups drawn over the game (toasts): their text is spoken when
    /// it appears or changes. Every viewport widget's text change is logged, so
    /// new screens show up in the log while the mod is being developed.
    /// </summary>
    internal static class Overlays
    {
        private static readonly Dictionary<IntPtr, string> Seen = new Dictionary<IntPtr, string>();

        /// <summary>Viewport widgets read by other parts of the mod, or never worth reading.</summary>
        private static readonly HashSet<string> Skip = new HashSet<string>
        {
            "WBP_ButtonPromptBarView_C", "WBP_Subtitle_C", "WBP_SkipUI_C", "WBP_SystemView_C",
        };

        /// <summary>Widgets whose text is spoken as it appears.</summary>
        private static readonly HashSet<string> Speak = new HashSet<string>
        {
            "WBP_StartScreen_C", "WBP_LogoFades_C", "WBP_Loading_C",
        };

        public static void Reset()
        {
            Seen.Clear();
            Toasts.Clear();
        }

        // Notices that slide in over the game ("Achievement unlocked", "Progress saved"):
        // they sit in a view that is always there, and are gone after a few seconds.
        private static readonly Dictionary<IntPtr, string> Toasts = new Dictionary<IntPtr, string>();

        private static void Notices()
        {
            var live = new HashSet<IntPtr>();
            foreach (var view in Focus.InstancesOf("ToastView"))
                foreach (var t in view.ObjArray("Toasts"))
                {
                    if (t.IsNull || !t.IsLive || !Widgets.IsShown(t)) continue;
                    live.Add(t.P);
                    string text = string.Join(", ", Focus.Strings(t));
                    if (string.IsNullOrEmpty(text) || Toasts.TryGetValue(t.P, out var was) && was == text) continue;
                    Toasts[t.P] = text;
                    // An achievement's notice has its picture and its name, no more.
                    foreach (var a in Objects.InstancesOf(Objects.FindClass("LocalAchievement")))
                        if (!a.IsDefault && a.IsLive && TextUtil.ForSpeech(a.Str("Title")) == text)
                        {
                            string what = TextUtil.ForSpeech(a.Str("DescriptionUnLocked"))?.TrimEnd('.');
                            text = "Achievement unlocked: " + text + (string.IsNullOrEmpty(what) ? "" : ". " + what);
                            break;
                        }
                    Log.Info($"toast {t.ClassName}: {text}");
                    Speech.Add(text + ".");
                }
            foreach (var k in Toasts.Keys.Where(k => !live.Contains(k)).ToList()) Toasts.Remove(k);
        }

        public static void Tick()
        {
            Notices();
            var live = new HashSet<IntPtr>();
            foreach (var w in Widgets.InViewport())
            {
                if (Skip.Contains(w.ClassName)) continue;
                live.Add(w.P);
                string text = Widgets.IsShown(w) ? TextUtil.Sentences(Focus.Strings(w, true)) : "";
                if (Seen.TryGetValue(w.P, out var was) && was == text) continue;
                Seen[w.P] = text;
                if (string.IsNullOrEmpty(text)) continue;
                // The screen that has the focus is read by Screens.
                if (w == Screens.Root) continue;
                Log.Info($"overlay {w.ClassName}: {Clip(text)}");
                if (!Speak.Contains(w.ClassName)) continue;
                // Only the part that is new: a toast list grows by one line.
                string say = was != null && text.StartsWith(was) ? text.Substring(was.Length).TrimStart('.', ' ') : text;
                if (!string.IsNullOrEmpty(say)) Speech.Add(say);
            }
            foreach (var k in Seen.Keys.Where(k => !live.Contains(k)).ToList()) Seen.Remove(k);
        }

        private static string Clip(string s) => s.Length > 300 ? s.Substring(0, 300) + "..." : s;
    }
}
