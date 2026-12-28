using System.Collections.Generic;
using Call911.General;
using Call911.Managers;
using UnityEngine;
using UnityEngine.UI;

namespace AccessibleOperator
{
    /// <summary>
    /// The duty summary: shown when a shift ends, and from Statistics in the management overview.
    /// The game shows the last duty and the general statistics as two tabs; here they are one list.
    /// </summary>
    internal class SummaryScreen : Screen, IHelp
    {
        public override string Id { get { return "summary"; } }

        private static DutySummary S
        {
            get { var g = Singleton<GameManager>.instance; return g != null ? g.dutySummary : null; }
        }

        public override bool IsActive()
        {
            var s = S;
            return s != null && s.gameObject.activeInHierarchy;
        }

        public override string Title() { return "Duty summary"; }

        public string Help()
        {
            return "Up and Down read the summary. Tab and Shift Tab jump between the last duty, its incidents and the totals for all duties. Enter on an incident reads its report and the call. Escape or Back returns to management.";
        }

        protected override void Build(List<Item> items)
        {
            var s = S;
            items.Add(new Item("h-last", () => "Last duty"));
            AddText(items, "last-total", s.lastResolvedReports);
            AddLines(items, "last-stats", s.lastReportsSummary);
            AddLines(items, "last-money", s.lastEconomySummary, "Finances: ");

            var reports = s.reportsParent != null ? s.reportsParent.GetComponentsInChildren<ReportSummary>(false) : new ReportSummary[0];
            // The list is kept only until the game is closed.
            items.Add(new Item("h-reports", () => reports.Length == 0 ? "No incident list; it is kept only until the game is closed."
                : reports.Length == 1 ? "1 incident" : reports.Length + " incidents"));
            foreach (var rs in reports)
            {
                var r = rs;
                items.Add(new Item(r, () => Speech.Join(Speech.TitleCase(Speech.Clean(r.title.text)), Outcome(r)), () => Speech.Say(Details(r))));
            }

            if (s.teamMembersParent != null && s.teamMembersParent.gameObject.activeInHierarchy)
            {
                foreach (Transform t in s.teamMembersParent)
                {
                    var info = t.Find("information");
                    var tx = info != null ? info.GetComponent<Text>() : null;
                    if (tx != null) items.Add(new Item(tx, () => Speech.Clean(tx.text)));
                }
            }

            // The totals repeat the last duty's labels ("Reputation: 391" beside "Reputation: 46");
            // jumping by first letter, the player could not tell which was which.
            items.Add(new Item("h-general", () => "All duties"));
            AddText(items, "gen-total", s.genResolvedReports, AllDuties);
            AddLines(items, "gen-stats", s.genReportsSummary, "", AllDuties);
            AddLines(items, "gen-money", s.genEconomySummary, "", AllDuties);

            if (s.backButton != null && s.backButton.gameObject.activeInHierarchy)
                items.Add(new Item(s.backButton, () => "Back to management", () => Ui.Click(s.backButton)));
        }

        protected override void Announce(bool withTitle)
        {
            // Start on the totals rather than the heading.
            Index = Items.Count > 1 ? 1 : 0;
            Speech.Say(Speech.Join(Title(), Current != null ? Current.Text() : ""));
        }

        // Escape is left to the game, which closes the summary itself; doing it here as
        // well would run its end-of-duty checks (saving, unlocking) twice.

        private const string AllDuties = ", all duties";

        /// <summary>Section starts: Tab and Shift Tab jump between them, as between lists on duty.</summary>
        private static readonly string[] Sections = { "h-last", "h-reports", "h-general" };

        protected override bool HandleKeys()
        {
            bool back = Keys.Take(KeyCode.Tab, Mod.Shift);
            if (back || Keys.Take(KeyCode.Tab))
            {
                Refresh();
                var starts = new List<int>();
                foreach (var k in Sections)
                {
                    int i = Items.FindIndex(x => Equals(x.Key, k));
                    if (i >= 0) starts.Add(i);
                }
                if (starts.Count == 0) return true;
                // The section the cursor is in, then the next or previous one, wrapping;
                // Shift Tab inside a section goes to its own heading first, as headings do.
                int cur = 0;
                for (int i = 0; i < starts.Count; i++) if (starts[i] <= Index) cur = i;
                int to = back && Index > starts[cur] ? cur : (cur + (back ? -1 : 1) + starts.Count) % starts.Count;
                MoveTo(starts[to]);
                return true;
            }
            return base.HandleKeys();
        }

        private static void AddText(List<Item> items, string key, Text t, string suffix = "")
        {
            if (t == null) return;
            items.Add(new Item(key, () => { string s = Speech.Clean(t.text); return s.Length > 0 ? s + suffix : ""; }));
        }

        /// <summary>One item per line of a multi-line statistics text.</summary>
        private static void AddLines(List<Item> items, string key, Text t, string firstPrefix = "", string suffix = "")
        {
            if (t == null || string.IsNullOrEmpty(t.text)) return;
            var lines = t.text.Split('\n');
            int n = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = Speech.Clean(lines[i]);
                if (line.Length == 0) continue;
                int idx = i;
                items.Add(new Item(key + idx, () =>
                {
                    var now = t.text.Split('\n');
                    string l = idx < now.Length ? Speech.Clean(now[idx]) : "";
                    return l.Length > 0 ? (idx == 0 ? firstPrefix : "") + l + suffix : "";
                }));
                n++;
            }
        }

        private static string Outcome(ReportSummary r)
        {
            // "NO REACTION (-6)" -> "No reaction, -6 reputation"
            string s = Speech.Clean(r.resolveType.text);
            int p = s.LastIndexOf('(');
            if (p > 0 && s.EndsWith(")"))
            {
                string pts = s.Substring(p + 1, s.Length - p - 2);
                s = s.Substring(0, p).Trim() + ", " + pts + " reputation";
            }
            return s;
        }

        private static string Details(ReportSummary r)
        {
            string rep = r.report != null ? Speech.Clean(r.report.text) : "";
            string talk = r.wholeText != null ? Speech.Clean(r.wholeText.text) : "";
            return Speech.Join(rep.Length > 0 ? rep : "No report.", talk.Length > 0 ? "Call: " + talk : "");
        }
    }
}
