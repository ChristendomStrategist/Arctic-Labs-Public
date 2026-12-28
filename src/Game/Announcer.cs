using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Skyless.Assets.Code.Skyless.Game.BehaviourScripts;
using Skyless.Assets.Code.Skyless.Game.Enums;
using Skyless.Assets.Code.Skyless.Game.Procedural_Generation.SceneBehaviourScripts;
using Skyless.Assets.Code.Skyless.UI.Presenters.ControllerSpecific;
using Skyless.Assets.Code.Skyless.UI.Presenters.Generic.InteractionPrompt;
using Skyless.Assets.Code.Skyless.UI.Presenters.HUD;
using TMPro;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// Speaks what a sighted player notices while flying: the interaction
    /// prompt (dock, explore), messages written across the sky, tutorial signs
    /// as the locomotive passes them, places found, ships turning hostile,
    /// docking, and hull, terror and supply changes.
    /// </summary>
    internal static class Announcer
    {
        private static float next;
        private static string lastPrompt;
        private static readonly HashSet<string> spokenTexts = new HashSet<string>();
        private static readonly HashSet<IntPtr> foundLabels = new HashSet<IntPtr>();
        private static readonly HashSet<IntPtr> hostiles = new HashSet<IntPtr>();
        private static readonly Dictionary<IntPtr, float> hostileSaid = new Dictionary<IntPtr, float>();
        private static bool labelsPrimed;
        private static DockingState lastDock = DockingState.Undocked;
        private static bool lastOverheated, heatWarned;
        private static float lastTopHeatAt = -10f;
        private static int lastHeat;
        private static int lastHull = -1, lastTerrorBand = -1, lastNightmares = -1, lastFuel = -1, lastSupplies = -1;
        private static List<TextMeshPro> worldTexts = new List<TextMeshPro>();
        private static List<InWorldTutorialPrompts> tutorialPrompts = new List<InWorldTutorialPrompts>();
        private static float nextTextScan;
        private static InteractionPromptPresenter prompt;
        private static SurvivalHudPresenter hud;

        public static SurvivalHudPresenter Hud
        {
            get
            {
                if (hud != null) { try { if (hud.gameObject != null) return hud; } catch { } hud = null; }
                try { hud = U.FindOne<SurvivalHudPresenter>(); } catch { }
                return hud;
            }
        }

        /// <summary>Resets what has been said, for a new game or a loaded one.</summary>
        private static float worldSince = -1f;
        private static IntPtr lastPlayer;
        private static bool quiet;

        public static void Reset()
        {
            spokenTexts.Clear();
            foundLabels.Clear();
            hostiles.Clear();
            hostileSaid.Clear();
            labelsPrimed = false;
            lastHull = lastTerrorBand = lastNightmares = lastFuel = lastSupplies = -1;
            lastPrompt = null;
            nextTextScan = 0;
        }

        public static void Tick()
        {
            var p = World.Player;
            if (p == null) { if (labelsPrimed) Reset(); worldSince = -1f; return; }
            float now = Time.realtimeSinceStartup;
            if (now < next) return;
            next = now + 0.25f;
            // Behind the loading screen nothing is seen yet, so nothing is said.
            if (World.Loading) { worldSince = -1f; return; }
            // The first moments of a loaded scene flicker (a docked game shows "Dock" and
            // "Undocked" before settling): note the state then, but say nothing.
            if (worldSince < 0f || (lastPlayer != p.Pointer)) { worldSince = now; lastPlayer = p.Pointer; }
            quiet = now - worldSince < 3f;
            try { Docking(); } catch (Exception e) { Log.Error("announce docking", e); }
            try { Prompt(); } catch (Exception e) { Log.Error("announce prompt", e); }
            if (World.Docking != DockingState.Undocked) return;
            try { Messages(); } catch (Exception e) { Log.Error("announce messages", e); }
            try { WorldTexts(now); } catch (Exception e) { Log.Error("announce texts", e); }
            try { Labels(); } catch (Exception e) { Log.Error("announce labels", e); }
            try { Hostiles(p); } catch (Exception e) { Log.Error("announce hostiles", e); }
            try { Survival(); } catch (Exception e) { Log.Error("announce survival", e); }
        }

        // --- interaction prompt ---

        private static readonly Regex KeyTag = new Regex(@"^\s*\[([^\]]*)\]\s*(.*)$");

        /// <summary>The visible interaction prompt, as "Dock, R", or null.</summary>
        public static string PromptText()
        {
            if (prompt == null) { try { prompt = U.FindOne<InteractionPromptPresenter>(); } catch { } }
            if (prompt == null) return null;
            try
            {
                if (!prompt.gameObject.activeInHierarchy || !Ui.Visible(prompt.gameObject)) return null;
            }
            catch { prompt = null; return null; }
            var parts = new List<string>();
            foreach (var t in U.InChildren<TMP_Text>(prompt, false))
            {
                if (!t.gameObject.activeInHierarchy) continue;
                string raw = Speech.Clean(t.text);
                if (string.IsNullOrEmpty(raw)) continue;
                var m = KeyTag.Match(raw);
                if (m.Success)
                {
                    string key = m.Groups[1].Value.Trim(), what = m.Groups[2].Value.Trim();
                    if (what.Length == 0) continue;
                    raw = what + (key.Length > 0 ? ", " + key : "");
                }
                parts.Add(raw);
            }
            return parts.Count == 0 ? null : string.Join(". ", parts);
        }

        private static void Prompt()
        {
            // Behind a story or a shop it can wait: said when that closes, it tells that the locomotive is still docked.
            if (ScreenManager.Navigating) { lastPrompt = null; return; }
            string t = PromptText();
            if (t == lastPrompt || quiet) return;   // after the quiet start, whatever prompt stands is read
            lastPrompt = t;
            if (t != null && !Autopilot.Active) Speech.Queue(t);
        }

        // --- docking ---

        private static void Docking()
        {
            var d = World.Docking;
            if (d == lastDock) return;
            var was = lastDock;
            lastDock = d;
            if (quiet) return;
            if (d == DockingState.Docking) Speech.Say("Docking.");
            else if (d == DockingState.Undocked && was != DockingState.Undocked) Speech.Queue("Undocked.");
        }

        // --- words in the sky ---

        private static readonly Dictionary<IntPtr, string> shownMessages = new Dictionary<IntPtr, string>();

        /// <summary>Messages the game writes beside the locomotive; pooled objects, so keyed by object and text.</summary>
        private static void Messages()
        {
            var live = new HashSet<IntPtr>();
            foreach (var m in U.Find<TransientMessage>())
            {
                TextMeshPro t = null;
                try { t = m.Text; } catch { }
                if (t == null) continue;
                // Messages placed in the world wait invisible until the locomotive flies into them.
                if (t.alpha < 0.3f || t.color.a < 0.3f) continue;
                string txt = t.text;
                live.Add(m.Pointer);
                string old;
                if (shownMessages.TryGetValue(m.Pointer, out old) && old == txt) continue;
                shownMessages[m.Pointer] = txt;
                string s = Speech.Clean(txt);
                if (s.Length > 0) Speech.Queue(s);
            }
            var gone = new List<IntPtr>();
            foreach (var k in shownMessages.Keys) if (!live.Contains(k)) gone.Add(k);
            foreach (var k in gone) shownMessages.Remove(k);
        }

        private static void WorldTexts(float now)
        {
            if (now >= nextTextScan)
            {
                nextTextScan = now + 3f;
                worldTexts = new List<TextMeshPro>();
                foreach (var t in U.Find<TextMeshPro>())
                {
                    if (U.Get<BlitScaleUpText>(t.gameObject) == null) continue;
                    // Sky-writing that belongs to a message is read when the message fires, not when it is merely nearby.
                    if (U.InParentAny<VesselNameBehaviour>(t) || U.InParentAny<LabelBehavior>(t) || U.InParentAny<TransientMessage>(t)) continue;
                    worldTexts.Add(t);
                }
                tutorialPrompts = U.Find<InWorldTutorialPrompts>();
            }
            Vector2 me = World.Pos;
            float range = Settings.ReadRange.Value;
            foreach (var t in worldTexts)
            {
                try
                {
                    if (t == null || !t.gameObject.activeInHierarchy) continue;
                    if (((Vector2)t.transform.position - me).magnitude > range) continue;
                    SpeakOnce("w:" + t.text, t.text);
                }
                catch { }
            }
            foreach (var tp in tutorialPrompts)
            {
                try
                {
                    if (tp == null || !tp.gameObject.activeInHierarchy) continue;
                    if (((Vector2)tp.transform.position - me).magnitude > range) continue;
                    string s = TutorialPromptText(tp);
                    if (s != null) SpeakOnce("p:" + s, s);
                }
                catch { }
            }
        }

        /// <summary>
        /// A flying-lesson sign: the keyboard version shows key pictures beside
        /// each line ("Thrust:", "Brake:"), so the lines are paired with the
        /// keys the game binds to them.
        /// </summary>
        public static string TutorialPromptText(InWorldTutorialPrompts tp)
        {
            GameObject root = null;
            try { root = tp._rootKeyboardMouse; } catch { }
            Component from = root != null ? (Component)root.transform : tp;
            var lines = new List<string>();
            foreach (var t in U.InChildren<TMP_Text>(from, false))
                foreach (var l in t.text.Split('\n'))
                {
                    string s = Speech.Clean(l).Trim();
                    if (s.Length == 0) continue;
                    s = KeyFor(s);
                    // "(costs Supplies)" is its own line under the scout sign, already folded into it.
                    if (lines.Count > 0 && lines[lines.Count - 1].IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    lines.Add(s);
                }
            return lines.Count == 0 ? null : Speech.Sentences(lines);
        }

        private static string KeyFor(string line)
        {
            string l = line.ToLowerInvariant();
            string key = null;
            if (l.StartsWith("thrust")) key = "W";
            else if (l.StartsWith("brake")) key = "S";
            else if (l.StartsWith("turn left")) key = "A";
            else if (l.StartsWith("turn right")) key = "D";
            else if (l.StartsWith("dodge left")) key = "Q";
            else if (l.StartsWith("dodge right")) key = "E";
            else if (l.StartsWith("toggle cruise")) key = "C";
            else if (l.StartsWith("primary fire")) key = "left mouse button";
            else if (l.StartsWith("secondary fire")) key = "right mouse button";
            else if (l.StartsWith("press") && l.Contains("scout")) return "Press F to send out your scout (costs Supplies)";
            if (key == null) return line;
            return line.TrimEnd(':', ' ') + ": " + key;
        }

        private static void SpeakOnce(string key, string text)
        {
            if (string.IsNullOrEmpty(text) || spokenTexts.Contains(key)) return;
            spokenTexts.Add(key);
            string s = Speech.Clean(text);
            if (s.Length == 0 || s.IndexOf("Test", StringComparison.Ordinal) == 0) return;
            Speech.Queue(s);
        }

        // --- places found ---

        private static void Labels()
        {
            foreach (var l in U.Find<LabelBehavior>())
            {
                IntPtr k = l.Pointer;
                bool found = World.SafeDiscovered(l);
                if (!found || foundLabels.Contains(k)) continue;
                foundLabels.Add(k);
                if (!labelsPrimed) continue;
                string n = l.LandmarkName;
                if (string.IsNullOrEmpty(n)) { try { n = l.textmeshPro.text; } catch { } }
                if (!string.IsNullOrEmpty(n)) Speech.Queue("Found " + Speech.Clean(n) + ".");
            }
            labelsPrimed = true;
        }

        // --- ships ---

        private static void Hostiles(PlayerController p)
        {
            IntPtr playerGo = p.gameObject.Pointer;
            Vector2 me = World.Pos;
            var now = new HashSet<IntPtr>();
            foreach (var a in U.Find<AgentController>())
            {
                if (((Vector2)a.transform.position - me).magnitude > Settings.SightRange.Value) continue;
                if (!Targets.IsHostile(a, playerGo)) continue;
                now.Add(a.Pointer);
                if (hostiles.Contains(a.Pointer)) continue;
                // Ships drop in and out of the game's aggro list while they circle: one warning per ship in 30 seconds.
                float said;
                if (hostileSaid.TryGetValue(a.Pointer, out said) && Time.unscaledTime - said < 30f) continue;
                hostileSaid[a.Pointer] = Time.unscaledTime;
                var t = new Target { Name = Targets.ShipName(a), Kind = Kind.Ship, T = a.transform, Hostile = true };
                Speech.Queue("Hostile: " + Targets.Describe(t, false));
            }
            hostiles.Clear();
            foreach (var k in now) hostiles.Add(k);
        }

        // --- the survival bars ---

        private static void Survival()
        {
            if (!Settings.FlightAlerts.Value) return;
            var h = Hud;
            if (h == null) return;
            int heat; bool over;
            bool hasHeat = Flight.HeatState(out heat, out over);
            if (hasHeat)
            {
                if (over && !lastOverheated) Speech.Queue("Overheated! The hull burns until the engine cools. Stop firing.");
                else if (!over && lastOverheated) Speech.Queue("Cooled.");
                else if (!over && heat >= 70 && !heatWarned) { heatWarned = true; Speech.Queue("Heat " + heat + " percent."); }
                if (heat < 45) heatWarned = false;
                // Reaching the top vents the heat at once and costs hull: a sudden drop is the sign.
                if (over || (lastHeat >= 85 && heat <= lastHeat - 40)) lastTopHeatAt = Time.unscaledTime;
                lastHeat = heat;
                lastOverheated = over;
            }

            int hull = h.Hull, max = h.MaxHull;
            if (lastHull >= 0 && hull < lastHull)
            {
                string from = over || Time.unscaledTime - lastTopHeatAt < 1f ? ", overheated" : "";
                Speech.Queue("Hull " + hull + " of " + max + from + ".");
            }
            else if (lastHull >= 0 && hull > lastHull && hull == max) Speech.Queue("Hull repaired.");
            lastHull = hull;

            int band = h._terrorPercent / 25;
            if (lastTerrorBand >= 0 && band != lastTerrorBand) Speech.Queue("Terror " + h._terrorPercent + " percent.");
            lastTerrorBand = band;

            int nm = h.Nightmares;
            if (lastNightmares >= 0 && nm > lastNightmares) Speech.Queue("Nightmare. " + nm + " of 4.");
            lastNightmares = nm;

            int fuel = h.Fuel;
            if (lastFuel >= 0 && fuel < lastFuel && fuel <= 3) Speech.Queue(fuel == 0 ? "Out of fuel!" : "Fuel low: " + fuel + ".");
            lastFuel = fuel;

            int sup = h.Supplies;
            if (lastSupplies >= 0 && sup < lastSupplies && sup <= 3) Speech.Queue(sup == 0 ? "Out of supplies!" : "Supplies low: " + sup + ".");
            lastSupplies = sup;
        }
    }
}
