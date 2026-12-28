using System.Collections.Generic;
using com.jutsugames.operator112.gamelogic;
using com.jutsugames.operator112.managers;
using com.jutsugames.operator112.UI.management;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AccessibleOperatorII
{
    /// <summary>
    /// The end of a duty: game over, congratulations, or the summary with the
    /// duty's incidents and statistics.
    /// </summary>
    internal class DutySummaryScreen : WindowScreen, IHelp
    {
        public override string Id { get { return "summary"; } }

        private static DutySummary S { get { return MonoBehaviourSingleton<DutySummary>.instance; } }

        protected override GameObject Root()
        {
            var s = S;
            if (s == null) return null;
            // Continue after a promotion opens the add-district map over the summary.
            if (Menus.AddPanel != null) return null;
            bool shown = s.overlay != null && s.overlay.activeInHierarchy;
            // A finished scenario shows only the congratulations panel, without the overlay.
            if (!shown && s.dutySummaryCanvas != null && s.dutySummaryCanvas.gameObject.activeInHierarchy)
                foreach (var name in new[] { "panel_congrats", "panel_gameover", "panel_summary" })
                {
                    var t = s.dutySummaryCanvas.transform.Find(name);
                    if (t != null && t.gameObject.activeInHierarchy) { shown = true; break; }
                }
            if (!shown) return null;
            return s.dutySummaryCanvas != null ? s.dutySummaryCanvas.gameObject : s.gameObject;
        }

        /// <summary>A scenario's medal, won or lost; the game shows it only as a picture.</summary>
        private static string Medal()
        {
            var s = S;
            if (s == null) return "";
            if (Ui.Visible(s.gold)) return "Gold medal";
            if (Ui.Visible(s.silver)) return "Silver medal";
            if (Ui.Visible(s.bronze)) return "Bronze medal";
            if (Ui.Visible(s.lostGold)) return "Gold medal lost";
            if (Ui.Visible(s.lostSilver)) return "Silver medal lost";
            if (Ui.Visible(s.lostBronze)) return "Bronze medal lost";
            return "";
        }

        private static GameObject SummaryPanel()
        {
            var r = S != null && S.dutySummaryCanvas != null ? S.dutySummaryCanvas.transform.Find("panel_summary") : null;
            return r != null && r.gameObject.activeInHierarchy ? r.gameObject : null;
        }

        public override string Title()
        {
            var s = S;
            if (s != null && Ui.Visible(s.gameOverExplanationText)) return "Game over";
            if (s != null && Ui.Visible(s.congratulationsText))
                return LevelDataHelper.GetLevelData() != null && LevelDataHelper.GetLevelData().isScenario ? "Scenario complete" : "Duty complete";
            return "Duty summary";
        }

        protected override void Build(List<Item> items)
        {
            var panel = SummaryPanel();
            if (panel == null)
            {
                base.Build(items);
                // The panel's heading repeats the screen title ("Game over"): start on the reason instead.
                string title = Title();
                items.RemoveAll(x => x.Activate == null && string.Equals(Speech.Clean(x.Text()), title, System.StringComparison.OrdinalIgnoreCase));
                string medal = Medal();
                if (medal.Length > 0) items.Insert(items.Count > 0 ? 1 : 0, new Item("medal", () => medal));
                return;
            }
            var s = S;

            // Statistics: one text of labels, one of values, line for line.
            if (s.detailsText != null && s.statisticsText != null && Ui.Visible(s.detailsText))
            {
                var names = Lines(s.detailsText.text);
                var values = Lines(s.statisticsText.text);
                for (int i = 0; i < names.Count; i++)
                {
                    string n = names[i], v = i < values.Count ? values[i] : "";
                    if (n.Length == 0 && v.Length == 0) continue;
                    string line = v.Length == 0 ? n : n.TrimEnd(':') + ": " + v;
                    items.Add(new Item("stat" + i, () => line));
                }
            }
            // Staff news: promotions, injuries and the like.
            foreach (var ev in panel.GetComponentsInChildren<MemberEventPanel>(false))
            {
                string t = Ui.Texts(ev.gameObject);
                if (t.Length > 0) items.Add(new Item(ev, () => "Staff: " + t));
            }

            // Incidents, each with its result; Enter shows what happened.
            if (s.incidentList != null)
                foreach (var label in s.incidentList.GetComponentsInChildren<IncidentLabelNew>(false))
                    AddIncident(items, label);

            foreach (var b in panel.GetComponentsInChildren<Button>(false))
            {
                if (!b.IsInteractable() || !Ui.Visible(b.gameObject)) continue;
                if (b.GetComponentInParent<IncidentLabelNew>() != null || b.GetComponentInParent<MemberEventPanel>() != null || b.name == "ReplayTutorial") continue;
                if (Ui.Texts(b.gameObject).Length == 0) continue;
                var it = UiItems.ForSelectable(b);
                // The game calls it "Exit game", but it only returns to the main menu.
                if (b == s.exitButton) { var go = b.gameObject; it = new Item(b, () => "Exit to main menu", () => Ui.Click(go)); }
                items.Add(it);
            }
        }

        /// <summary>Starts at the top, on the first statistic, once the panel's text is in.</summary>
        public override void Enter()
        {
            ResetPending();
            shownPanel = PanelShown();
            pendingSince = -1f;
            Index = 0;
            Refresh();
            Index = 0;
            // The end panels animate in and fill a moment later: wait rather than speak an empty screen.
            if (!Ready()) { pendingSince = Time.realtimeSinceStartup; return; }
            Announce(true);
        }

        private static bool StatsReady()
        {
            var st = S;
            return st != null && Ui.Visible(st.detailsText) && st.detailsText.text.Trim().Length > 0;
        }

        /// <summary>Which end panel is showing: game over, congratulations, the summary, or none yet.</summary>
        private static string PanelShown()
        {
            var st = S;
            if (st == null || st.dutySummaryCanvas == null) return "";
            foreach (var name in new[] { "panel_gameover", "panel_congrats", "panel_summary" })
            {
                var t = st.dutySummaryCanvas.transform.Find(name);
                if (t != null && t.gameObject.activeInHierarchy) return name;
            }
            return "";
        }

        private bool Ready()
        {
            var st = S;
            switch (shownPanel)
            {
                case "panel_summary": return StatsReady();
                case "panel_gameover": return st != null && Ui.Visible(st.gameOverExplanationText) && Ui.Text(st.gameOverExplanationText).Length > 0;
                case "panel_congrats": return st != null && Ui.Visible(st.congratulationsText) && Ui.Text(st.congratulationsText).Length > 0;
            }
            return false;
        }

        private string shownPanel = "";
        private float pendingSince = -1f;

        /// <summary>
        /// The duty's end goes through panels on this one screen (game over or congratulations,
        /// then the summary after See summary): announce each once its text is in.
        /// </summary>
        public override void Tick()
        {
            float now = Time.realtimeSinceStartup;
            string p = PanelShown();
            if (p != shownPanel)
            {
                shownPanel = p;
                pendingSince = now;
                CancelSettle();
            }
            if (pendingSince > 0f && (Ready() && now - pendingSince > 0.3f || now - pendingSince > 3f))
            {
                pendingSince = -1f;
                CancelSettle();
                Index = 0;
                Refresh();
                Index = 0;
                Announce(true);
            }
            base.Tick();
        }

        private static void AddIncident(List<Item> items, IncidentLabelNew label)
        {
            var name = Priv.Field<TextMeshProUGUI>(label, "incidentNameText");
            var rep = Priv.Field<TextMeshProUGUI>(label, "reputationText");
            var details = Priv.Field<GameObject>(label, "detailsHolder");
            var aar = Priv.Field<TextMeshProUGUI>(label, "aarText");
            var dialogue = Priv.Field<TextMeshProUGUI>(label, "dialogueText");
            var scenes = Priv.Field<Component>(label, "sceneLabelList");
            var button = label.transform.Find("Label/Button");

            string title = Ui.Text(name);
            if (title.Length == 0) title = Ui.Texts(label.gameObject);
            items.Add(new Item(label, () => Speech.Join(title, Ui.Text(rep)), () =>
            {
                if (button == null) { Speech.Say("No details"); return; }
                bool wasOpen = details != null && details.activeSelf;
                Ui.Click(button.gameObject);
                Later.Run(() =>
                {
                    if (details != null && details.activeSelf)
                    {
                        string a = Speech.Bullets(aar != null ? aar.text : "");
                        Speech.Say(a.Length > 0 ? a : "No report.");
                    }
                    else if (wasOpen) Speech.Say("Closed.");
                    else if (scenes != null && scenes.gameObject.activeSelf) Speech.Say("Parts listed below.");
                    else Speech.Say("Parts hidden.");
                }, 2, "summary-details");
            }));

            if (details != null && details.activeInHierarchy)
            {
                string a = Speech.Bullets(aar.text);
                if (a.Length > 0) items.Add(new Item(aar, () => "Report: " + a));
                string d = Speech.Bullets(dialogue != null ? dialogue.text : "");
                if (d.Length > 0) items.Add(new Item(dialogue, () => "Call: " + d));
            }
            if (scenes != null && scenes.gameObject.activeInHierarchy)
            {
                foreach (Transform row in scenes.transform)
                {
                    if (!row.gameObject.activeInHierarchy) continue;
                    string t = Ui.Texts(row.gameObject);
                    if (t.Length > 0) items.Add(new Item(row, () => "Part: " + t));
                }
            }
        }

        private static List<string> Lines(string text)
        {
            var l = new List<string>();
            foreach (var line in (text ?? "").Split('\n'))
                l.Add(Speech.Clean(line).Trim());
            return l;
        }

        /// <summary>Which part of the summary an item belongs to: statistics, staff news, incidents, buttons.</summary>
        private static int Section(Item it)
        {
            if (it.Key is Button) return 3;
            if (it.Key is string) return 0;
            return it.Key is MemberEventPanel ? 1 : 2;
        }

        /// <summary>Tab and Shift+Tab jump between the parts of the summary, as between lists on duty.</summary>
        protected override bool HandleKeys()
        {
            bool back = Keys.Take(KeyCode.Tab, Mod.Shift);
            if (!back && !Keys.Take(KeyCode.Tab)) return base.HandleKeys();
            if (SummaryPanel() == null) { Move(back ? -1 : 1); return true; }
            Refresh();
            var starts = new List<int>();
            for (int i = 0; i < Items.Count; i++)
                if (i == 0 || Section(Items[i]) != Section(Items[i - 1])) starts.Add(i);
            if (starts.Count == 0) return true;
            int cur = 0;
            for (int i = 0; i < starts.Count; i++) if (starts[i] <= Index) cur = i;
            // Shift+Tab inside a section goes to its start first, as headings do.
            int to = back && Index > starts[cur] ? cur : (cur + (back ? -1 : 1) + starts.Count) % starts.Count;
            Index = starts[to];
            int sec = Section(Items[Index]);
            int n = 0;
            for (int i = Index; i < Items.Count && Section(Items[i]) == sec; i++) if (Items[i].Key is IncidentLabelNew) n++;
            string head = sec == 0 ? "Statistics" : sec == 1 ? "Staff news" : sec == 2 ? n + (n == 1 ? " incident" : " incidents") : "Buttons";
            Speech.Say(Speech.Join(Speech.EndSentence(head), Items[Index].Text()));
            return true;
        }

        protected override bool Skip(GameObject go)
        {
            return go.name == "overlay" || go.name == "ReplayTutorial";
        }

        public string Help()
        {
            return "The end of the duty. Up and Down read the statistics, the incidents and the buttons; Tab and Shift Tab jump between them. Enter on an incident reads its report and lists the call under it; Enter again closes it.";
        }
    }
}
