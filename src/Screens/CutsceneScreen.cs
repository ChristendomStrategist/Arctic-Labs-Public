using System.Collections.Generic;
using com.jutsugames.operator112.animation;
using UnityEngine;

namespace AccessibleOperatorII
{
    /// <summary>Story cutscenes: subtitles are read as they appear; Escape (the game's own key) skips.</summary>
    internal class CutsceneScreen : Screen, IHelp
    {
        private readonly Dictionary<int, string> shown = new Dictionary<int, string>();

        public override string Id { get { return "cutscene"; } }

        public override bool IsActive()
        {
            var c = MonoBehaviourSingleton<Cutscenes>.instance;
            return c != null && c.IsCutsceneRunning();
        }

        // Cutscenes without subtitles still need a word on what is happening.
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            { "cutscene_earthquake", "Earthquake" },
            { "cutscene_planecrash", "Plane crash" },
            { "cutscene_blackout", "Blackout" },
        };

        public override string Title()
        {
            string what, name = Cutscenes.RunningCutsceneName ?? "";
            return Names.TryGetValue(name, out what) ? "Cutscene, " + what + ". Escape skips." : "Cutscene. Escape skips.";
        }

        public string Help() { return "A cutscene is playing. Subtitles are read as they appear. Escape skips it. F2 repeats the last line."; }

        protected override void Build(List<Item> items)
        {
            items.Add(new Item("sub", () => Speech.Last));
        }

        // Subtitles type themselves out letter by letter: speak a text once it has
        // stopped changing, and only the part not spoken yet.
        private readonly Dictionary<int, string> seen = new Dictionary<int, string>();
        private readonly Dictionary<int, float> changed = new Dictionary<int, float>();
        private const float SettleTime = 0.5f;

        public override void Enter()
        {
            ResetPending();
            shown.Clear();
            seen.Clear();
            changed.Clear();
            Speech.Say(Title());
        }

        public override void Tick()
        {
            var c = MonoBehaviourSingleton<Cutscenes>.instance;
            if (c == null) return;
            float now = Time.realtimeSinceStartup;
            foreach (var t in Ui.TextComps(c.gameObject))
            {
                if (!t.enabled || !Ui.Visible(t.gameObject)) continue;
                string s = Ui.Text(t);
                int id = t.GetInstanceID();
                string last;
                seen.TryGetValue(id, out last);
                if (s != last) { seen[id] = s; changed[id] = now; continue; }
                float at;
                if (!changed.TryGetValue(id, out at) || now - at < SettleTime) continue;
                string old;
                shown.TryGetValue(id, out old);
                if (s == old) continue;
                shown[id] = s;
                if (s.Length == 0) continue;
                if (!string.IsNullOrEmpty(old) && s.StartsWith(old)) s = s.Substring(old.Length).TrimStart(',', ' ');
                if (s.Length > 0) Speech.Queue(s);
            }
        }
    }
}
