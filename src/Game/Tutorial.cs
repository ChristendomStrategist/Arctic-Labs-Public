using UnityEngine;

namespace AccessibleOperator
{
    /// <summary>Tutorial text with the mod's keys in place of the mouse instructions.</summary>
    internal static class Tutorial
    {
        private static string spoken = "";
        private static string lastQueued = "";
        private static float lastQueuedAt = -10f;

        private static TutorialManager M { get { return TutorialManager.instance; } }

        public static bool Running
        {
            get { var m = M; return m != null && m.gameObject.activeInHierarchy && m.state != TutorialManager.TUTORIAL_PHASE.OFF; }
        }

        public static string Raw()
        {
            var m = M;
            var t = m != null ? Priv.TutorialText(m) : null;
            if (t == null) return "";
            string s = Speech.Clean(t.text);
            // Between steps the panel briefly shows its untranslated key ("tutorial.PREPARE").
            if (s.StartsWith("tutorial.") && s.IndexOf(' ') < 0) return "";
            return s;
        }

        public static string Text()
        {
            string t = Raw();
            string h = Hint();
            // Game texts often stop without a full stop ("click Start Duty").
            return h.Length > 0 ? Speech.EndSentence(t) + " Mod keys: " + h : t;
        }

        public static void MarkSpoken() { spoken = Raw(); }

        /// <summary>True when the text differs from what was last spoken.</summary>
        public static bool Changed { get { string t = Raw(); return t.Length > 0 && t != spoken; } }

        /// <summary>A step with an OK button: TutorialScreen reads it, with the button.</summary>
        public static bool WaitsForOk
        {
            get { var m = M; return m != null && Ui.Visible(Priv.TutorialOk(m)); }
        }

        /// <summary>Called every frame: speak new tutorial text that does not wait for OK.</summary>
        public static void Tick()
        {
            if (!Running) { spoken = ""; return; }
            string t = Raw();
            if (t.Length == 0 || t == spoken) return;
            if (WaitsForOk || ScreenManager.Current is TutorialScreen) return; // TutorialScreen reads it
            spoken = t;
            lastQueued = "Tutorial: " + Text();
            lastQueuedAt = Time.realtimeSinceStartup;
            Speech.Queue(lastQueued);
        }

        /// <summary>
        /// A step often appears a moment before the screen it talks about, whose
        /// announcement interrupts it; say the step again after that announcement.
        /// </summary>
        public static void AfterScreenChange()
        {
            if (Time.realtimeSinceStartup - lastQueuedAt < 1.5f) Speech.Queue(lastQueued);
            lastQueuedAt = -10f;
        }

        private static string Hint()
        {
            var m = M;
            if (m == null) return "";
            switch (m.state)
            {
                case TutorialManager.TUTORIAL_PHASE.INFO_2: return "choose Start deployment in the Overview list.";
                case TutorialManager.TUTORIAL_PHASE.SELECT: return "Tab to the Units list, then Enter on a unit to select it.";
                case TutorialManager.TUTORIAL_PHASE.SEND: return "in the Units list press M on a unit to move it to another part of the city.";
                case TutorialManager.TUTORIAL_PHASE.BASES: return "stations and hospitals are in the Units list under M, Move.";
                case TutorialManager.TUTORIAL_PHASE.DEPLOY: return "Start duty is the first item of the Deployment list.";
                case TutorialManager.TUTORIAL_PHASE.REPORT: return "press N to open the new incident.";
                case TutorialManager.TUTORIAL_PHASE.ADDRESS:
                case TutorialManager.TUTORIAL_PHASE.SENDUNIT:
                case TutorialManager.TUTORIAL_PHASE.SENTWRONG: return "press D in the report and choose a police unit.";
                case TutorialManager.TUTORIAL_PHASE.SHOWONSITE:
                case TutorialManager.TUTORIAL_PHASE.SHOWONSITE2: return "the report lists units and what is on scene.";
                case TutorialManager.TUTORIAL_PHASE.CALL: return "press Space to answer.";
                case TutorialManager.TUTORIAL_PHASE.CONVERSATION: return "press a number key to choose what to say, O repeats the options.";
                case TutorialManager.TUTORIAL_PHASE.DECISION: return "press D to send a unit, or choose Ignore incident in the report.";
                // Search and Rescue: the game wants a unit selected, then right-clicked onto a sector.
                case TutorialManager.TUTORIAL_PHASE.SELECT_UNIT_TO_SEARCH: return "Tab to the Units list and press Enter on a unit to select it.";
                case TutorialManager.TUTORIAL_PHASE.SEND_UNIT_TO_SEARCH:
                case TutorialManager.TUTORIAL_PHASE.NOTFOUND: return "press M on the selected unit and choose a search sector at the top of the list.";
                case TutorialManager.TUTORIAL_PHASE.SEND_UNIT_TO_MARKER: return "press D in the report and choose a unit.";
            }
            return "";
        }
    }
}
