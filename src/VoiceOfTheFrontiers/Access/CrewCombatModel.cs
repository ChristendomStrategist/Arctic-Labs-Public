using System;
using System.Collections.Generic;
using System.Linq;
using VoiceOfTheFrontiers.Game;

namespace VoiceOfTheFrontiers.Access
{
    /// <summary>A fighter's name and bars, so changes between reads can be announced.</summary>
    internal sealed class FighterState
    {
        public string Name;
        public bool Ours;
        public int Slot;
        public int Health, Morale;
    }

    /// <summary>
    /// Crew combat as a list of the eight fighting positions. On screen each
    /// position is an invisible touch area over an animated fighter with a small
    /// stat box (health and morale bars, initiative, deflection, piercing, job
    /// icon); names are only in the positions' tooltips. Each position becomes one
    /// line — "Enemy slot 1: Wilma Aisemhern, swordsman, HP 66, morale 83,
    /// initiative 11" — and Enter clicks it (choosing a target or a move).
    /// Slot 1 is the front rank, nearest the other side.
    /// </summary>
    internal static class CrewCombatModel
    {
        public static bool IsCrewCombat(ScreenModel m) =>
            Rtti.Short(m.Screen?.Class) == "STCombatCrew" && !m.IsModal;

        /// <summary>The fighters' skeleton nodes: their stat boxes are read here, not as loose text.</summary>
        public static IEnumerable<UiNode> Fighters(ScreenModel m) =>
            m.Screen.Descendants().Where(n => n.CrewName != null && n.VisibleChain);

        public static List<AccessItem> Build(ScreenModel m)
        {
            var result = new List<AccessItem>();
            var fighters = Fighters(m).ToList();
            if (fighters.Count == 0) return result;
            var positions = m.Screen.Descendants()
                .Where(n => n.Kind == NodeKind.MenuItem && n.VisibleChain && n.WorldW > 150 && n.WorldW < 260 && n.WorldH > 250)
                .ToList();

            float mid = m.DesignW / 2f;
            foreach (var f in fighters.OrderBy(f => f.WorldX < mid ? 0 : 1).ThenBy(f => f.CrewSlot))
            {
                bool ours = f.WorldX < mid;
                // What changes in a fight first (health, morale, effects), then who the fighter is, then the fixed numbers.
                var parts = new List<string>();
                int health = f.CrewHp, morale = f.CrewMorale;   // exact values from the character model (the bars only draw them)
                if (health == 0) parts.Add("down");
                else
                {
                    if (health > 0) parts.Add($"HP {health}");
                    if (morale >= 0) parts.Add($"morale {morale}");
                }

                // Anything else pictured on the fighter: effects, talents in play.
                foreach (var d in f.Descendants())
                {
                    if (d.Kind != NodeKind.Sprite || !d.Shown || d.Frame == null) continue;
                    if (d.Frame.StartsWith("icon_job_", StringComparison.Ordinal) || d.Frame.StartsWith("icon_prop_", StringComparison.Ordinal)) continue;
                    string w = Icons.Describe(d.Frame);
                    if (w != null && !parts.Contains(w)) parts.Add(w);
                }

                string job = f.CrewJob;
                if (string.IsNullOrWhiteSpace(job))
                {
                    var jobIcon = f.Descendants().FirstOrDefault(d => d.Frame != null && d.Frame.StartsWith("icon_job_", StringComparison.Ordinal) && d.Shown);
                    job = jobIcon == null ? null : Icons.Describe(jobIcon.Frame);
                }
                if (!string.IsNullOrWhiteSpace(job)) parts.Add(job.ToLowerInvariant());
                if (f.Descendants().Any(d => d.Frame == "icon_prop_officer.png" && d.Shown)) parts.Add("officer");

                foreach (var (frame, word) in new[] { ("icon_prop_init.png", "initiative"), ("icon_prop_deflect.png", "deflection"), ("icon_prop_pierce.png", "piercing") })
                {
                    var icon = f.Descendants().FirstOrDefault(d => d.Frame == frame && d.Shown);
                    if (icon == null) continue;
                    var value = f.Descendants().Where(d => d.Kind == NodeKind.Label && d.Shown && !string.IsNullOrWhiteSpace(d.Text)
                                                          && Math.Abs(d.WorldY - icon.WorldY) < 14 && d.WorldX > icon.WorldX)
                                               .OrderBy(d => d.WorldX - icon.WorldX).FirstOrDefault();
                    if (value != null) parts.Add($"{word} {TextUtil.ForSpeech(value.Text)}");
                }

                var pos = positions.OrderBy(p => Math.Abs(p.WorldX - f.WorldX)).FirstOrDefault(p => Math.Abs(p.WorldX - f.WorldX) < 80);
                string who = $"{(ours ? "Our" : "Enemy")} slot {f.CrewSlot}: {TextUtil.ForSpeech(f.CrewName)}";
                result.Add(new AccessItem
                {
                    Fighter = new FighterState { Name = TextUtil.ForSpeech(f.CrewName), Ours = ours, Slot = f.CrewSlot, Health = health, Morale = morale },
                    Node = pos ?? f,
                    Kind = pos != null ? ItemKind.Button : ItemKind.Text,
                    Label = parts.Count == 0 ? who : who + ", " + string.Join(", ", parts),
                    Description = ours ? "Your crew. Enter selects this position (to move, or as a target for a support talent)."
                                       : "Enemy crew. Enter targets this position with the chosen talent.",
                });
            }
            return result;
        }

    }
}
