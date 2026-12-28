using System.Collections.Generic;
using com.jutsugames.operator112.tutorials;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AccessibleOperatorII
{
    /// <summary>Tutorial helpers: the advisor's message panel and its OK button.</summary>
    internal static class Tutorial
    {
        public static TutorialManager M { get { return MonoBehaviourSingleton<TutorialManager>.instance; } }

        public static bool PanelShown
        {
            get
            {
                var m = M;
                if (m == null || m.Panel == null || !m.Panel.gameObject.activeInHierarchy) return false;
                if (m.Panel.transform.localScale.x < 0.01f) return false;
                var cg = m.Panel.GetComponent<CanvasGroup>();
                return cg == null || cg.alpha > 0.05f;
            }
        }

        public static string Text
        {
            get
            {
                var m = M;
                if (m == null || m.Panel == null) return "";
                return Ui.Text(Priv.Field<TMP_Text>(m.Panel, "Text"));
            }
        }

        public static bool ConfirmShown
        {
            get
            {
                var m = M;
                return m != null && m.confirmButton != null && m.confirmButton.gameObject.activeInHierarchy;
            }
        }

        /// <summary>What to press here, for the steps the game explains with the mouse or the map.</summary>
        private static readonly Dictionary<string, string> Hints = new Dictionary<string, string>
        {
            { "tutorial_v2_new_incident", "N opens the newest incident." },
            { "tutorial_v2_incident_panel", "D in the report lists the units to send, best fit first." },
            { "tutorial_v2_unit_selected", "in the units list D sends a unit to an incident and M moves it to a place." },
            { "tutorial_v2_onsite", "the open report lists the units and people at the scene." },
            { "tutorial_v2_new_call", "Space answers, number keys choose what to say and O repeats the choices." },
            { "tutorial_v2_end_call", "D sends a unit; the report also has Ignore incident, the services and the notes." },
            { "tutorial_v2_end_duty", "Tab jumps between the statistics and the incidents; Enter on an incident reads its report." },
            { "tutorial_v2_management", "Enter on a panel in the overview opens it; Tab moves between the open lists." },
            { "tutorial_v2_create_unit", "I reads the details of an item in the shop." },
            { "tutorial_v2_deploy_tip", "M on a unit in the units list chooses where it starts the duty." },
            { "tutotial_v2_stations", "stations and hospitals are in a unit's M list." },
            { "tutorial_v2_fire_start", "D on the fire lists the units with water." },
            { "tutorial_v2_select_search", "M on a unit lists the search sectors first; D in the report sends a unit to search the whole area." },
            { "tutorial_v2_shootout_start", "D in the report sends a unit; repeat it for more units." },
            { "tutorial_v2_shootout_help", "B goes to a unit that calls for help." },
            { "tutorial_v2_radio", "Tab to the radio log." },
            { "tutorial_v2_vip", "incidents on the route say how far away the VIP is." },
        };

        private static string hintFor = "", hint = "";

        private static string Hint(string text)
        {
            if (text == hintFor) return hint;
            hintFor = text;
            hint = "";
            if (text.Length > 0)
                foreach (var h in Hints)
                    if (Speech.Clean(GameInfo.L("text.descriptions." + h.Key)) == text) { hint = h.Value; break; }
            return hint;
        }

        /// <summary>A tutorial message, with the mod's keys for it.</summary>
        public static string WithKeys(string text)
        {
            string h = Hint(text);
            return h.Length > 0 ? Speech.EndSentence(text) + " Mod keys: " + h : text;
        }

        private static string lastText = "";
        private static string pendingText = "";
        private static float pendingSince;

        /// <summary>
        /// Tutorial text that comes while the player is meant to act (no OK
        /// button) is read where the player is, without taking over the keys.
        /// </summary>
        public static void Tick()
        {
            if (!PanelShown) { lastText = ""; pendingText = ""; return; }
            string t = Text;
            if (t == lastText || t.Length == 0 || ConfirmShown) return;
            // The OK button comes a moment after the text; with it, the tutorial screen reads the message.
            float now = Time.realtimeSinceStartup;
            if (t != pendingText) { pendingText = t; pendingSince = now; return; }
            if (now - pendingSince < 0.6f) return;
            lastText = t;
            Speech.Queue("Tip: " + WithKeys(t));
        }

        public static void MarkRead() { lastText = Text; }

        /// <summary>
        /// The button a "click on ..." step waits for. The game ends such a step on a
        /// mouse click inside the highlighted rectangle; its OK button only skips it.
        /// </summary>
        public static Button FocusButton
        {
            get
            {
                var m = M;
                var task = m != null && m.TaskExecuter != null ? m.TaskExecuter.CurrentTask as FocusOnRect : null;
                var b = task != null ? Priv.Field<Button>(task, "button") : null;
                return b != null && b.gameObject.activeInHierarchy ? b : null;
            }
        }

        /// <summary>Do what the step asks, the way the game's own click handler does.</summary>
        public static bool DoStep()
        {
            var b = FocusButton;
            if (b == null) return false;
            M.SkipCurrentTutorialState();
            b.onClick.Invoke();
            return true;
        }
    }

    /// <summary>A tutorial message waiting for OK (the game is paused under it).</summary>
    internal class TutorialScreen : Screen, IHelp
    {
        private string shown = "";

        public override string Id { get { return "tutorial"; } }

        /// <summary>
        /// After OK the panel shrinks away and the next message grows in; keep the keys
        /// here for that moment so the duty screen does not cut in between messages.
        /// </summary>
        private static float holdUntil;

        public override bool IsActive()
        {
            if (Tutorial.PanelShown && Tutorial.ConfirmShown) return true;
            return Time.realtimeSinceStartup < holdUntil && Tutorial.M != null && Tutorial.M.Panel != null && Tutorial.M.Panel.gameObject.activeInHierarchy;
        }

        public string Help() { return "A tutorial message. Enter or Space continues; when the tutorial asks you to click something, Enter does it. Up and Down read the message and the buttons. F2 repeats."; }

        protected override void Build(List<Item> items)
        {
            var m = Tutorial.M;
            if (m == null) return;
            items.Add(new Item("text", () => Tutorial.WithKeys(Tutorial.Text), Act) { Quiet = true });
            if (Tutorial.FocusButton != null)
            {
                items.Add(new Item("do", () => "Do it", Act) { Quiet = true });
                items.Add(new Item("ok", () => "Skip this step", Ok) { Quiet = true });
            }
            else items.Add(new Item("ok", () => "OK", Ok) { Quiet = true });
            if (m.SkipTutorialButton != null && Ui.Visible(m.SkipTutorialButton.gameObject))
                items.Add(new Item("skip", () => "Skip tutorial", () => Ui.Click(m.SkipTutorialButton.gameObject)) { Quiet = true });
        }

        private void Act()
        {
            if (Tutorial.DoStep()) { holdUntil = Time.realtimeSinceStartup + 0.8f; return; }
            Ok();
        }

        private void Ok()
        {
            holdUntil = Time.realtimeSinceStartup + 0.8f;
            var m = Tutorial.M;
            if (m != null && m.confirmButton != null) Ui.Click(m.confirmButton.gameObject);
        }

        public override void Enter()
        {
            ResetPending();
            Index = 0;
            Refresh();
            shown = Tutorial.Text;
            Tutorial.MarkRead();
            Speech.Say(Said(shown));
        }

        private static string Said(string text)
        {
            text = Tutorial.WithKeys(text);
            return Tutorial.FocusButton != null ? Speech.Join(Speech.EndSentence(text), "Enter does it.") : text;
        }

        public override void Tick()
        {
            base.Tick();
            string t = Tutorial.Text;
            if (t != shown && t.Length > 0)
            {
                shown = t;
                Tutorial.MarkRead();
                Index = 0;
                Refresh();
                Speech.Say(Said(t));
            }
        }
    }
}
