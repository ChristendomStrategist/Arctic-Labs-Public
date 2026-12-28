using System;
using System.Collections.Generic;
using Skyless.Assets.Code.Skyless.Game.Enums;
using Skyless.Assets.Code.Skyless.UI.Presenters.HUD;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// Keys while flying (no menu open): K ship status, N navigation, Page
    /// Up/Down the scanner, Shift+Page Up/Down its category, Home the selected
    /// target again, End autopilot, B the steering tone, Shift+B the spoken
    /// steering, Minus and Equals the tone's volume, T threats, V lock on,
    /// Space fire, I the prompt and what is near, question mark the key list.
    /// </summary>
    internal static class Flight
    {
        private static readonly Kind?[] Categories = { null, Kind.Port, Kind.Discovery, Kind.Ship, Kind.Place };
        private static int category;
        private static Target selected;

        public static Target Selected { get { return selected; } }
        public static void Select(Target t) { selected = t; }

        public static void Tick()
        {
            if (World.Player == null)
            {
                if (Autopilot.Active) Autopilot.Stop(null);
                Guide.Leave();
                return;
            }
            try { Autopilot.Tick(); } catch (Exception e) { Log.Error("autopilot", e); Autopilot.Stop("Autopilot failed."); }
            try { Announcer.Tick(); } catch (Exception e) { Log.Error("announcer", e); }
            try { Combat.Tick(); } catch (Exception e) { Log.Error("combat", e); Combat.Locked = null; }
            try { Guide.Tick(); } catch (Exception e) { Log.Error("guide", e); }
            if (TextEntry.Active || World.Loading) return;

            // Status keys also work over port menus.
            if (Keys.Take(KeyCode.K)) Speak(Status());
            if (ScreenManager.Navigating) return;
            Docked();

            Combat.Fire();
            if (Keys.Take(KeyCode.N)) Speak(Navigation());
            else if (Keys.Take(KeyCode.PageDown)) Step(1);
            else if (Keys.Take(KeyCode.PageUp)) Step(-1);
            else if (Keys.Take(KeyCode.PageDown, Mod.Shift)) Category(1);
            else if (Keys.Take(KeyCode.PageUp, Mod.Shift)) Category(-1);
            else if (Keys.Take(KeyCode.Home)) Again();
            else if (Keys.Take(KeyCode.End)) ToggleAutopilot();
            else if (Keys.Take(KeyCode.B)) Speak(Settings.Toggle(Settings.SteeringTone, "Steering tone"));
            else if (Keys.Take(KeyCode.B, Mod.Shift)) Speak(Settings.Toggle(Settings.SteeringSpeech, "Spoken steering"));
            else if (Keys.Take(KeyCode.Minus)) Volume(-0.1f);
            else if (Keys.Take(KeyCode.Equals)) Volume(0.1f);
            else if (Keys.Take(KeyCode.T)) Speak(Threats());
            else if (Keys.Take(KeyCode.V)) Combat.Toggle(selected);
            else if (Keys.Take(KeyCode.I)) Speak(Here());
            else if (Keys.Take(KeyCode.Slash, Mod.Shift) || Keys.Take(KeyCode.Slash)) Speak(Help());
        }

        private static void Speak(string s) { if (!string.IsNullOrEmpty(s)) Speech.Say(s); }

        private static float dockedSaidAt;

        /// <summary>Docked with the story or shop closed: turning and braking do nothing, so say why.</summary>
        private static void Docked()
        {
            if (World.Docking != DockingState.Docked) return;
            float now = Time.realtimeSinceStartup;
            if (now - dockedSaidAt < 2f || !(Keys.Pressed(KeyCode.A) || Keys.Pressed(KeyCode.D) || Keys.Pressed(KeyCode.S))) return;
            dockedSaidAt = now;
            Speech.Say(DockedWords);
        }

        public const string DockedWords = "You are docked. W or R undocks.";

        // --- scanner ---

        private static void Step(int dir)
        {
            var list = Targets.Gather(Categories[category]);
            if (list.Count == 0)
            {
                Speech.Say("No " + Targets.KindPlural(Categories[category]).ToLowerInvariant() + " in sight.");
                return;
            }
            int i = selected == null ? -1 : list.FindIndex(t => t.Key == selected.Key);
            if (i < 0) i = dir > 0 ? 0 : list.Count - 1;
            else i = (i + dir + list.Count) % list.Count;
            selected = list[i];
            Speech.Say(Targets.Describe(selected, Categories[category] == null || selected.Hostile) + ". " + (i + 1) + " of " + list.Count);
        }

        private static void Category(int dir)
        {
            category = (category + dir + Categories.Length) % Categories.Length;
            var list = Targets.Gather(Categories[category]);
            selected = list.Count > 0 ? list[0] : null;
            string s = Targets.KindPlural(Categories[category]) + ", " + list.Count + ".";
            if (selected != null) s += " " + Targets.Describe(selected, Categories[category] == null || selected.Hostile);
            Speech.Say(s);
        }

        private static void Again()
        {
            if (selected == null) { Speech.Say("Nothing selected. Page Down picks a target."); return; }
            string s = Targets.Describe(selected, true), way = Guide.Toward(selected);
            if (Autopilot.Asked != null && Autopilot.Asked.Key == selected.Key && Autopilot.Goal != null)
                way = "Shut off by wreckage, so flying to the " + Autopilot.Goal.Name.ToLowerInvariant() + " first, " + Targets.DistanceWord((Autopilot.Goal.Pos - World.Pos).magnitude);
            if (way == null && World.Docking == DockingState.Docked) way = "You are docked; W or R undocks";
            Speech.Say(way == null ? s : s + ". " + way + ".");
        }

        private static void Volume(float by)
        {
            float v = Mathf.Clamp(Mathf.Round((Settings.ToneVolume.Value + by) * 10f) / 10f, 0.1f, 1f);
            Settings.ToneVolume.Value = v;
            Tones.Chime();
            Speech.Say("Tone volume " + Mathf.RoundToInt(v * 100f) + " percent.");
        }

        private static void ToggleAutopilot()
        {
            // On course for something else: change course to the selection instead of stopping.
            var goal = Autopilot.Asked ?? Autopilot.Goal;
            if (Autopilot.Active && (selected == null || Autopilot.Goal.Key == selected.Key || (goal.Key != IntPtr.Zero ? goal.Key == selected.Key : goal.Name == selected.Name)))
            {
                Autopilot.Stop("Autopilot off.");
                return;
            }
            Autopilot.Engage(selected);
        }

        // --- readouts ---

        /// <summary>Hull, fuel, supplies, terror, heat, crew, hold, date.</summary>
        public static string Status()
        {
            var h = Announcer.Hud;
            if (h == null) return "No ship status yet.";
            var parts = new List<string>();
            parts.Add("Hull " + h.Hull + " of " + h.MaxHull);
            parts.Add("Fuel " + h.Fuel);
            parts.Add("Supplies " + h.Supplies);
            parts.Add("Terror " + h._terrorPercent + " percent");
            int nm = h.Nightmares;
            if (nm > 0) parts.Add(nm + (nm == 1 ? " nightmare" : " nightmares"));
            string heat = Heat();
            if (heat != null) parts.Add(heat);
            parts.Add("Crew " + h.Crew + " of " + h.Quarters);
            parts.Add("Hold " + h.OccupiedHold + " of " + h.Hold);
            string money = Sovereigns();
            if (money != null) parts.Add(money);
            try { if (h.Date != null) parts.Add(Speech.Clean(h.Date.text)); } catch { }
            return Speech.Sentences(parts);
        }

        private static HeatPresenter heatP;

        /// <summary>The engine heat bar: percent of the maximum, and whether the game shows it overheated. False when there is no bar.</summary>
        public static bool HeatState(out int pct, out bool overheated)
        {
            int max;
            return HeatState(out pct, out overheated, out max);
        }

        public static bool HeatState(out int pct, out bool overheated, out int max)
        {
            pct = 0; overheated = false; max = 0;
            try
            {
                if (heatP == null) heatP = U.FindOne<HeatPresenter>();
                if (heatP == null) return false;
                max = heatP._maxHeat;
                if (max <= 0) return false;
                pct = Mathf.RoundToInt(heatP._actualHeat * 100f / max);
                var ind = heatP.OverheatedIndicator;
                overheated = ind != null && ind.activeInHierarchy;
                return true;
            }
            catch { heatP = null; return false; }
        }

        private static string Heat()
        {
            int pct; bool over;
            if (!HeatState(out pct, out over)) return null;
            return over ? "Overheated" : "Heat " + pct + " percent";
        }

        private static string Sovereigns()
        {
            try
            {
                var p = World.Player;
                var cs = p._characterService;
                var q = p._wellKnownQualityProvider.Sovereigns();
                var pp = cs.GetQuality(q);
                if (pp == null) return null;
                return pp.Level + " sovereigns";
            }
            catch (Exception e)
            {
                // The character holds no such quality at all: none yet.
                if (e.Message.Contains("KeyNotFound")) return "no sovereigns";
                Log.Error("sovereigns", e);
                return null;
            }
        }

        /// <summary>Heading, speed, docking, cruise, lights, autopilot.</summary>
        public static string Navigation()
        {
            var p = World.Player;
            if (p == null) return null;
            var parts = new List<string>();
            float hd = World.Heading;
            parts.Add("Heading " + Targets.CompassWord(hd) + ", " + Mathf.RoundToInt(hd) + " degrees");
            float sp = World.Velocity.magnitude;
            parts.Add(sp < 3f ? "stopped" : "speed " + Mathf.RoundToInt(sp));
            var d = World.Docking;
            if (d != DockingState.Undocked) parts.Add(d.ToString().ToLowerInvariant());
            try { if (p._cruiseControlEnabled) parts.Add("cruise on"); } catch { }
            try { if (!p._lightsOn) parts.Add("lights off"); } catch { }
            if (Autopilot.Active) parts.Add("autopilot to " + Targets.Describe(Autopilot.Goal, false));
            else
            {
                var ports = Targets.Gather(Kind.Port);
                if (ports.Count > 0) parts.Add("nearest port " + Targets.Describe(ports[0], false));
            }
            return Speech.Sentences(parts);
        }

        /// <summary>Hostile ships in sight, nearest first.</summary>
        public static string Threats()
        {
            var ships = Targets.Gather(Kind.Ship);
            var hostile = ships.FindAll(s => s.Hostile);
            if (hostile.Count == 0)
                return ships.Count == 0 ? "No ships in sight." : "No hostiles. " + ships.Count + (ships.Count == 1 ? " ship" : " ships") + " in sight, nearest " + Targets.Describe(ships[0], false) + ".";
            var parts = new List<string> { hostile.Count + (hostile.Count == 1 ? " hostile" : " hostiles") };
            for (int i = 0; i < hostile.Count && i < 3; i++) parts.Add(Targets.Describe(hostile[i], false));
            return Speech.Sentences(parts);
        }

        /// <summary>The interaction prompt if there is one, then the nearest thing of each kind.</summary>
        public static string Here()
        {
            var parts = new List<string>();
            string pr = Announcer.PromptText();
            if (pr != null) parts.Add(pr);
            var all = Targets.Gather(null);
            var said = new HashSet<Kind>();
            foreach (var t in all)
            {
                if (said.Contains(t.Kind)) continue;
                said.Add(t.Kind);
                parts.Add(Targets.Describe(t, true));
                if (said.Count >= 3) break;
            }
            if (parts.Count == 0) parts.Add("Open sky.");
            return Speech.Sentences(parts);
        }

        public static string Help()
        {
            return Speech.Sentences(new[]
            {
                "Flying keys",
                "The game's keys: W thrust, S brake, A and D turn, Q and E dodge, C cruise, R dock or interact, F scout, L lights, X horn, Tab chart, H hold, O officers, J journal, P profile, Escape menu. In port, G explores and R undocks",
                "K ship status",
                "N heading, speed and nearest port",
                "Page Down and Page Up step through what is in sight, Shift with them changes between everything, ports, discoveries, ships and places",
                "Home repeats the selected target and which way to turn",
                "While you fly by hand, a tone sits on the side to turn to and becomes a chime when you are on course; let go of the turn when you hear it. You also hear how many degrees are left to turn and how far it is. They lead you round rock and down the middle of a dock. A rumble means rock ahead, on the side it lies. At Brake, hold S until you are slow; Back up means you are just past the dock",
                "When wreckage shuts the way and you have no gun, steering and autopilot lead to a wreck first, where you can find one",
                "B turns the steering tone on or off, Shift B the spoken steering. Minus and Equals change the tone's volume",
                "With nothing selected, you hear the compass point as you turn",
                "End flies to it with the autopilot; any movement key takes control back",
                "T hostile ships",
                "V locks on to the selected ship or the nearest hostile and keeps you aimed where it is going, saying when it comes in or out of range, each hit and the kill; A, D or V again lets go",
                "Hold Space to fire the forward weapon, Shift and Space the other; firing holds back before the engine overheats, which would cost hull",
                "I the current prompt and what is nearest",
                "In menus: arrows move, Enter activates, Left and Right change values, Space reads the tooltip, Backspace goes back, I reads the screen again",
            });
        }
    }
}
