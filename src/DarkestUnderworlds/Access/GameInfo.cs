using System;
using System.Collections.Generic;
using System.Text;
using Godot;
using gih;

namespace DarkestUnderworlds.Access
{
    /// <summary>Reads the game's own model (gih.Game) for things the screen only shows as pictures.</summary>
    internal static class GameInfo
    {
        public static Game Current => Game.current;

        public static GameGlue Glue => Controller.Owner?.GetNodeOrNull<GameGlue>("/root/Game");

        /// <summary>Closes the popup on top the way a click outside it does (the game's Canceller).</summary>
        public static void CancelPopup()
        {
            Node ui = Controller.Owner?.GetNodeOrNull("/root/UI");
            ui?.EmitSignal("popupCancelled", default(Variant));
        }

        /// <summary>
        /// Help opened from Options hides Options instead of closing it (OptionsDialog.gd
        /// onHelpButtonPressed), so the game's static OptionsDialog.isShowing stays true and the
        /// Underworld button ignores every press until Options is opened and closed again. The
        /// hidden dialog never comes back; free it and clear the flag, as its own close would.
        /// </summary>
        public static void ReleaseHiddenOptions()
        {
            Node director = Controller.Owner?.GetNodeOrNull("/root/Director");
            if (director == null) return;
            var candidates = new List<Node>(director.GetChildren());
            Node menu = director.GetNodeOrNull("MainMenu");
            if (menu != null) candidates.AddRange(menu.GetChildren());
            GodotObject script = null;
            bool anyShowing = false;
            foreach (Node n in candidates)
            {
                if (!NodeUtil.HasScript(n, "OptionsDialog") || n.IsQueuedForDeletion() || n is not CanvasItem ci) continue;
                if (ci.Visible)
                {
                    anyShowing = true;
                    continue;
                }
                script = n.GetScript().AsGodotObject();
                n.QueueFree();
                Log.Info("freed the Options dialog Help left hidden");
            }
            if (script == null || anyShowing) return;
            try
            {
                script.Set("isShowing", false);
                Log.Info("OptionsDialog.isShowing now " + script.Get("isShowing"));
            }
            catch (Exception ex) { Log.Exception("reset OptionsDialog.isShowing", ex); }
        }

        /// <summary>The story's Solo phase (32): your hero is on their own and the team's portraits are hidden.</summary>
        public static bool Solo
        {
            get
            {
                try { return Current != null && ((int)Current.phase & 32) != 0; }
                catch { return false; }
            }
        }

        public static string Tr(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            try { return TranslationServer.Translate(key).ToString(); }
            catch { return key; }
        }

        /// <summary>Team slot 1 (you) to 4, 5 = escort; null when empty.</summary>
        public static Person TeamMember(int slot)
        {
            try { return Current?.Team(slot); } catch { return null; }
        }

        public static string PersonName(Person p)
        {
            if (p == null || string.IsNullOrEmpty(p.name)) return "";
            string n = p.name;
            return TextUtil.ForSpeech(char.ToUpperInvariant(n[0]) + n.Substring(1));
        }

        /// <summary>Name, profession and the warning states the team portraits show.</summary>
        public static string PersonSummary(Person p, bool withProfession = true)
        {
            if (p == null) return "";
            var parts = new List<string> { PersonName(p) };
            try
            {
                Godot.Collections.Dictionary d = p.Dict();
                if (withProfession && d.ContainsKey("profession")) parts.Add(d["profession"].AsString());
                parts.Add(PersonStates(d));
            }
            catch (Exception ex) { Log.Exception("PersonSummary", ex); }
            return TextUtil.Join(parts.ToArray());
        }

        public static string PersonStates(Godot.Collections.Dictionary d)
        {
            var parts = new List<string>();
            if (d.ContainsKey("dead")) parts.Add("dead");
            else if (d.ContainsKey("absent")) parts.Add("absent");
            if (d.ContainsKey("health")) parts.Add("close to death");
            if (d.ContainsKey("hope")) parts.Add("near despair");
            // The warning sign without injury or despair means a requirement they set is not met
            // ("As long as someone can sneak around undetected").
            if (d.ContainsKey("warning") && !d.ContainsKey("health") && !d.ContainsKey("hope")) parts.Add("requirement not met");
            if (d.ContainsKey("hero")) parts.Add("hero of this challenge");
            if (d.ContainsKey("actor")) parts.Add("acting");
            return string.Join(", ", parts);
        }

        /// <summary>The same profile the person popup shows: pronouns, profession, traits, consequences.</summary>
        public static string PersonProfile(Person p, bool withName = true)
        {
            if (p == null) return "";
            try
            {
                string body = p.TextFor(Info.Gender | Info.Profession | Info.Traits | Info.Consequences, "", "", null);
                return TextUtil.Join(withName ? PersonName(p) : "", TextUtil.ForSpeech(body));
            }
            catch (Exception ex)
            {
                Log.Exception("PersonProfile", ex);
                return PersonName(p);
            }
        }

        /// <summary>Everyone on the team, one line each.</summary>
        public static string TeamSummary()
        {
            Game g = Current;
            if (g == null) return "No game in progress.";
            var sb = new StringBuilder();
            bool solo = Solo;
            for (int slot = 1; slot <= 5; slot++)
            {
                // Alone, only your own portrait is shown.
                if (solo && slot > 1) continue;
                Person p = TeamMember(slot);
                if (p == null) continue;
                if (sb.Length > 0) sb.Append(". ");
                sb.Append(slot == 5 ? "Escort: " : "").Append(PersonSummary(p));
            }
            if (solo) sb.Append(sb.Length > 0 ? ". " : "").Append("Your team is not with you now.");
            return sb.Length == 0 ? "No team yet." : sb.ToString();
        }

        /// <summary>The counters on the top bar, only those the game currently shows.</summary>
        public static string Resources()
        {
            Game g = Current;
            if (g == null) return "No game in progress.";
            var parts = new List<string>();
            int phase = (int)g.phase;
            try
            {
                if ((phase & 4) != 0) parts.Add(TextUtil.Count(g.connections, "connection"));
                else if ((phase & 8) != 0) parts.Add(TextUtil.Count(g.flashbacksRemaining, "flashback"));
                if ((phase & 2) != 0) parts.Add(TextUtil.Count(g.itemsRemaining, "inventory item"));
                if (g.insightsVisible) parts.Add(InsightText());
            }
            catch (Exception ex) { Log.Exception("Resources", ex); }
            return parts.Count == 0 ? "Nothing to report yet." : string.Join(", ", parts);
        }

        public static string InsightText()
        {
            Game g = Current;
            if (g == null) return "";
            string text = Glue?.InsightText();
            return string.IsNullOrEmpty(text) ? TextUtil.Count(g.insights, "insight") : TextUtil.ForSpeech(text);
        }
    }
}
