using System;
using System.Collections.Generic;
using System.Linq;
using Call911.GameLogic;
using Call911.General;
using Call911.Managers;
using Call911.Police;
using Call911.Report;
using UnityEngine;

namespace AccessibleOperator
{
    /// <summary>
    /// The shift itself: incidents, units, the open report window and a
    /// dispatch chooser, switched with Tab. Calls are answered with Space and
    /// options picked with number keys from anywhere.
    /// </summary>
    internal class DutyScreen : Screen, IHelp
    {
        private enum Pane { Incidents, Units, Report, Dispatch, Radio, Move, SendUnit }

        private Pane pane = Pane.Incidents;
        /// <summary>
        /// The pane a send-unit or move list was opened from, and goes back to.
        /// Going back to "the report if one is open" put players who sent a unit
        /// from the incidents list on whatever report they had opened last.
        /// </summary>
        private Pane returnPane = Pane.Incidents;
        private ReportBase dispatchFor;
        private PoliceBase unitFor;
        private ReportInstance lastDisplayed;
        /// <summary>The call being taken, until it ends: its report then closes.</summary>
        private ReportInstance liveCall;
        private float lastTimeWarn = -1f;

        public override string Id { get { return "duty"; } }

        public override bool IsActive()
        {
            var g = GameInfo.Gm;
            return g != null && g.dutyUI != null && g.dutyUI.gameObject.activeInHierarchy && (g.dutyMode || g.deploymentMode);
        }

        public override string Title()
        {
            return GameInfo.InDeployment ? "Deployment. Place your units, then Enter on Start duty to begin." : "On duty. " + PaneName();
        }

        private string PaneName()
        {
            switch (pane)
            {
                case Pane.Incidents: return GameInfo.InDeployment ? "Deployment" : "Incidents";
                case Pane.Units: return "Units";
                case Pane.Report: return "Report";
                case Pane.Dispatch: return "Send unit to " + (dispatchFor != null ? GameInfo.ReportType(dispatchFor.reportInstance) : "incident");
                case Pane.Radio: return "Radio log";
                case Pane.Move: return "Move " + (unitFor != null ? GameInfo.UnitCode(unitFor.squad) : "unit") + " to";
                case Pane.SendUnit: return "Send " + (unitFor != null ? GameInfo.UnitCode(unitFor.squad) : "unit") + " to incident";
            }
            return "";
        }

        public string Help()
        {
            return "Tab switches between incidents, units, the open report and the radio log; tabbing away from a report closes it, unless a call is going. A report also closes when its call ends or when you send a unit from it, and you land on that incident. Up and Down move, Enter opens or acts. "
                + "Space answers an incoming call. Number keys pick what to say on a call. D sends a unit to the incident; on a unit, D picks an incident and M moves it, or to a search sector. A unit marked can't go now is needed where it is. "
                + "N opens the newest incident. B goes to the newest support request and its send-unit list; press B again for older ones; Shift B repeats the request. "
                + "T tells time left and score. R repeats the caller, Shift R reads the whole call, O repeats your options. "
                + "Escape closes the report. P pauses and resumes, Z slower, X faster. Ctrl V toggles reading recorded lines, Ctrl M toggles radio messages.";
        }

        public override void Enter()
        {
            // The call ended while a popup was up: its report closes as it would have here.
            if (liveCall != null && !GameInfo.CallInProgress(liveCall))
            {
                if (GameInfo.Displayed() == liveCall) GameInfo.Gm.hideDisplayed();
                liveCall = null;
            }
            // Coming back from a tutorial message or popup mid-call: stay on the open report.
            lastDisplayed = GameInfo.Displayed();
            pane = lastDisplayed != null ? Pane.Report : Pane.Incidents;
            FirstLetterNav = false;
            base.Enter();
            var p = Conversations.Active();
            if (p != null)
            {
                string opts = Conversations.OptionsText(p);
                if (opts.Length > 0) Speech.Queue(opts);
            }
        }

        public override void Leave()
        {
            KeyGate.ModMenuOpen = false;
        }

        public override void Tick()
        {
            var g = GameInfo.Gm;
            if (liveCall != null && !GameInfo.CallInProgress(liveCall))
            {
                var ended = liveCall;
                liveCall = null;
                CallEnded(ended);
            }
            var shown = GameInfo.Displayed();
            if (shown != null && GameInfo.CallInProgress(shown)) liveCall = shown;
            // Follow the game's report window: answering a call or opening an incident shows it.
            var disp = GameInfo.Displayed();
            if (disp != lastDisplayed)
            {
                lastDisplayed = disp;
                if (disp != null && pane != Pane.Dispatch)
                {
                    pane = Pane.Report;
                    Index = 0;
                    Refresh();
                    // Enter on the incidents list left a "did the item vanish?" check pending,
                    // which would read the report header a second time.
                    CancelSettle();
                    if (!GameInfo.CallInProgress(disp)) Speech.Queue(ReportHeader(disp));
                }
                // A call answered or a report opened while a list is up: the list ends on that report.
                else if (disp != null) returnPane = Pane.Report;
                else if (disp == null && (pane == Pane.Report))
                {
                    pane = Pane.Incidents;
                    Index = 0;
                }
            }
            if (pane == Pane.Dispatch && (dispatchFor == null || dispatchFor.reportInstance == null || !g.reportList.Contains(dispatchFor)))
            {
                BackFromSubmenu();
                Speech.Say("Incident is gone. " + PaneName());
            }
            KeyGate.ModMenuOpen = IsSubmenu || GameInfo.Displayed() != null;
            TimeWarnings(g);
            if (g.getTimeMultiplexer() > 0f) pauseReminded = false;
            FollowCallOptions();
            base.Tick();
        }

        /// <summary>
        /// A finished call leaves its report open, and players pressed Escape after every
        /// call to get back to the incidents. Close it and land on the call's incident.
        /// </summary>
        private void CallEnded(ReportInstance ri)
        {
            // Hung up or ignored: the game closed the report itself.
            if (GameInfo.Displayed() != ri) return;
            GameInfo.Gm.hideDisplayed();
            // In a send-unit list opened during the call: it goes back to the incidents when done.
            if (pane != Pane.Report) return;
            pane = Pane.Incidents;
            Items.Clear();
            Index = 0;
            Refresh();
            var rb = ri.eventScene != null ? ri.eventScene.reportBase : null;
            int i = rb != null ? Items.FindIndex(x => Equals(x.Key, rb)) : -1;
            if (i >= 0) Index = i;
            CancelSettle();
            Speech.Queue(Speech.Join("Incidents", Current != null ? Current.Text() : ""));
        }

        private string lastOptions = "";

        /// <summary>
        /// New call options: put focus on the report heading, so Down reads option 1
        /// (the options themselves are spoken as they appear).
        /// </summary>
        private void FollowCallOptions()
        {
            var talk = Conversations.Active();
            string sig = talk != null ? Conversations.OptionsText(talk) : "";
            if (sig == lastOptions) return;
            lastOptions = sig;
            if (sig.Length > 0 && pane == Pane.Report)
            {
                Refresh();
                Index = 0;
            }
        }

        private void TimeWarnings(GameManager g)
        {
            if (!g.dutyMode) return;
            float t = g.timeLeft;
            foreach (float mark in new[] { 300f, 120f, 60f })
            {
                if (t <= mark && lastTimeWarn > mark)
                    Speech.Queue(GameInfo.Clock(mark) + " of the shift left.");
            }
            if (t <= 0f && lastTimeWarn > 0f) Speech.Queue("Shift time is up. Finish the open incidents.");
            lastTimeWarn = t;
        }

        // ---------------- items ----------------

        protected override void Build(List<Item> items)
        {
            switch (pane)
            {
                case Pane.Incidents: BuildIncidents(items); break;
                case Pane.Units: BuildUnits(items, null); break;
                case Pane.Report: BuildReport(items); break;
                case Pane.Dispatch: BuildDispatch(items); break;
                case Pane.Radio: BuildRadio(items); break;
                case Pane.Move: BuildMove(items); break;
                case Pane.SendUnit: BuildSendUnit(items); break;
            }
        }

        private void BuildIncidents(List<Item> items)
        {
            var g = GameInfo.Gm;
            if (g.deploymentMode && g.finishDeployment != null && g.finishDeployment.gameObject.activeInHierarchy)
            {
                var b = g.finishDeployment;
                items.Add(new Item(b, () => "Start duty", () => Ui.Click(b)));
            }
            foreach (var rb in GameInfo.Reports())
            {
                var r = rb;
                items.Add(new Item(r, () => GameInfo.Report(r), () => OpenReport(r))
                {
                    Detail = () => GameInfo.Report(r, true)
                });
            }
            if (items.Count == 0) items.Add(new Item("none", () => g.deploymentMode ? "No incidents during deployment." : "No open incidents."));
        }

        private void BuildUnits(List<Item> items, ReportBase relativeTo)
        {
            foreach (var pb in GameInfo.Units())
            {
                var p = pb;
                items.Add(new Item(p, () => GameInfo.Unit(p, relativeTo), () => UnitAction(p))
                {
                    Detail = () => UnitDetail(p)
                });
            }
            if (items.Count == 0) items.Add(new Item("none", () => "No units."));
        }

        private void BuildRadio(List<Item> items)
        {
            for (int i = 0; i < RadioLog.Lines.Count; i++)
            {
                string s = RadioLog.Lines[i];
                items.Add(new Item(i + s, () => s));
            }
            if (items.Count == 0) items.Add(new Item("none", () => "No radio messages yet."));
        }

        private string ReportHeader(ReportInstance ri)
        {
            return Speech.Join(GameInfo.SearchWord(ri), GameInfo.ReportType(ri), GameInfo.Address(ri), GameInfo.TimeLeft(ri));
        }

        private void BuildReport(List<Item> items)
        {
            var g = GameInfo.Gm;
            var ri = GameInfo.Displayed();
            if (ri == null) { items.Add(new Item("none", () => "No report open.")); return; }
            var rb = ri.eventScene != null ? ri.eventScene.reportBase : null;

            items.Add(new Item("head", () => ReportHeader(ri)) { Detail = () => Speech.Clean(ri.ofType.description) });

            if (rb != null && Support.Tag(rb).Length > 0)
                items.Add(new Item("support", () => Speech.Join("Support", Support.Tag(rb)), () => OpenDispatch(rb))
                {
                    Detail = () => string.Join(" ", Support.Open().Where(r => r.Report == rb).Select(Support.Describe).ToArray())
                });

            var talk = Conversations.Active();
            if (talk != null && talk.conversation.rolling)
            {
                var opts = Conversations.Options(talk);
                for (int i = 0; i < opts.Count; i++)
                {
                    int n = i + 1;
                    var tb = opts[i];
                    items.Add(new Item(tb, () => n + ": " + Conversations.OptionText(tb), () => Conversations.Choose(n)));
                }
                if (opts.Count == 0) items.Add(new Item("wait", () => "Listening to the caller."));
                items.Add(new Item("transcript", () => "Call transcript", () => Speech.Say(Conversations.Transcript(talk))));
            }

            string needs = GameInfo.Needs(ri);
            if (needs.Length > 0) items.Add(new Item("needs", () => "Needs: " + GameInfo.Needs(ri)));

            if (rb != null && !rb.hided)
            {
                items.Add(new Item("send", () => "Send a unit", () => OpenDispatch(rb)));
                foreach (var pb in GameInfo.OnScene(rb))
                {
                    var p = pb;
                    items.Add(new Item(p, () => "Arrived: " + GameInfo.Unit(p), () => Speech.Say(UnitDetail(p))));
                }
                foreach (var pb in GameInfo.Assigned(rb))
                {
                    var p = pb;
                    items.Add(new Item(p, () => "On the way: " + GameInfo.Unit(p, rb), () => Speech.Say(UnitDetail(p))));
                }
                foreach (var el in ri.eventScene.getElements().Values)
                {
                    if (!el.isActive || el is EventTimer) continue;
                    var e = el;
                    items.Add(new Item(e, () => "On scene: " + Speech.Clean(e.getText())));
                }
            }

            var w = ri.reportWindow;
            if (w != null)
            {
                AddButton(items, w.btCallAll, "Call all units");
                AddButton(items, w.btWait, "Wait");
                AddButton(items, w.btIgnore, talk != null && talk.conversation.rolling ? "Hang up" : "Ignore incident");
                AddButton(items, w.btClose, "Close report");
            }
            if (ri.afterActionReport != null && Speech.Clean(ri.afterActionReport).Length > 0)
                items.Add(new Item("aar", () => "Scene log", () => Speech.Say(Speech.Sentences(ri.afterActionReport.Split('\n')))));
        }

        private static void AddButton(List<Item> items, UnityEngine.UI.Button b, string label)
        {
            if (b == null || !b.gameObject.activeInHierarchy) return;
            items.Add(new Item(b, () => label + (b.IsInteractable() ? "" : ", unavailable"), () =>
            {
                if (!b.IsInteractable()) { Speech.Say("unavailable"); return; }
                Ui.Click(b);
            }));
        }

        /// <summary>
        /// Order of the send-unit list, fixed when it opens. Re-sorting live
        /// moved units under the cursor while the player was choosing.
        /// </summary>
        private List<PoliceBase> dispatchOrder = new List<PoliceBase>();
        private List<ReportBase> sendOrder = new List<ReportBase>();

        private static List<T> Stable<T>(List<T> order, List<T> live) where T : class
        {
            var r = order.Where(x => live.Contains(x)).ToList();
            r.AddRange(live.Where(x => !r.Contains(x)));
            return r;
        }

        /// <summary>
        /// Best help first: a needed service nobody has sent yet, then needed but
        /// already coming, then the rest. Arrested suspects and treated injured
        /// need a vehicle with room. Units already on this incident go last
        /// (backup for a unit under fire used to start on that very unit, 0 meters away).
        /// </summary>
        private List<PoliceBase> DispatchCandidates(ReportBase rb)
        {
            var ri = rb.reportInstance;
            bool jail = GameInfo.Chained(ri) > 0, hosp = GameInfo.ToHospital(ri) > 0;
            var helping = GameInfo.Units().Where(p => GameInfo.OnIncident(p, rb)).ToList();
            var gaps = SupportGaps(rb, helping);
            var need = GameInfo.NeededTypes(ri).Union(gaps).ToList();
            Func<string, bool> covered = t => !gaps.Contains(t) && helping.Any(p => GameInfo.UnitType(p) == t && Fits(p, jail, hosp));
            // Units the game would not let go (fighting, the only help for injured people) sit
            // just before the ones already here: listed, so the player knows why, but not first.
            return GameInfo.Units()
                .Where(p => GameInfo.StateId(p) != "OFF")
                .OrderBy(p => GameInfo.OnIncident(p, rb) ? 2 : GameInfo.CantGo(p).Length > 0 ? 1 : 0)
                .ThenBy(p =>
                {
                    string t = GameInfo.UnitType(p);
                    if (need.Count == 0) return 0;
                    if (!need.Contains(t)) return 2;
                    return covered(t) ? 1 : 0;
                })
                .ThenBy(p => Fits(p, jail, hosp) ? 0 : 1)
                .ThenBy(p => GameInfo.Available(p) ? 0 : 1)
                .ThenBy(p => GameInfo.Meters(p.transform, rb.transform))
                .ToList();
        }

        /// <summary>
        /// Services an open support request still lacks, which the scene alone does not show:
        /// police besides the unit under fire, an ambulance for a downed officer.
        /// </summary>
        private static HashSet<string> SupportGaps(ReportBase rb, List<PoliceBase> helping)
        {
            var gaps = new HashSet<string>();
            foreach (var r in Support.Open().Where(x => x.Report == rb))
            {
                if (r.Kind == Support.Kind.Backup && !helping.Any(p => p != r.Unit && GameInfo.UnitType(p) == "police")) gaps.Add("police");
                if (r.Kind == Support.Kind.OfficerDown && !helping.Any(p => GameInfo.UnitType(p) == "medical")) gaps.Add("medical");
            }
            return gaps;
        }

        /// <summary>Has room for what is waiting at the scene, if anything is.</summary>
        private static bool Fits(PoliceBase p, bool jail, bool hosp)
        {
            string t = GameInfo.UnitType(p);
            if (t == "police" && jail) return GameInfo.Room(p, false) > 0;
            if (t == "medical" && hosp) return GameInfo.Room(p, true) > 0;
            return true;
        }

        private static string DispatchText(PoliceBase p, ReportBase rb)
        {
            var ri = rb.reportInstance;
            string t = GameInfo.UnitType(p);
            string room = t == "police" && GameInfo.Chained(ri) > 0 ? "room for " + GameInfo.Room(p, false)
                : t == "medical" && GameInfo.ToHospital(ri) > 0 ? "room for " + GameInfo.Room(p, true) : "";
            bool here = GameInfo.OnIncident(p, rb);
            string cant = here ? "" : GameInfo.CantGo(p);
            return Speech.Join(here ? "already on this incident" : "", GameInfo.Unit(p, rb), room, cant.Length > 0 ? "can't go now" : "");
        }

        private void BuildDispatch(List<Item> items)
        {
            var rb = dispatchFor;
            if (rb == null) return;
            var units = Stable(dispatchOrder, DispatchCandidates(rb));
            foreach (var pb in units)
            {
                var p = pb;
                items.Add(new Item(p, () => DispatchText(p, rb), () => Dispatch(p, rb)) { Detail = () => UnitDetail(p) });
            }
            if (items.Count == 0) items.Add(new Item("none", () => "No units available."));
        }

        private bool IsSubmenu { get { return pane == Pane.Dispatch || pane == Pane.Move || pane == Pane.SendUnit; } }

        private void BuildMove(List<Item> items)
        {
            var p = unitFor;
            if (p == null) return;
            // Open search areas first: parking a unit in a sector searches it, which a sighted
            // player does with a right click on the sector (and the search tutorial asks for).
            foreach (var s in GameInfo.SearchSectors(p))
            {
                var sec = s;
                items.Add(new Item(sec.Area, () => Speech.Join(sec.Name, GameInfo.Distance(p.transform.position, sec.World)), () =>
                {
                    if (!CanMove(p)) return;
                    // What the game's right click on a sector records for the tutorial's search steps.
                    var t = TutorialManager.instance;
                    if (t != null && (t.state == TutorialManager.TUTORIAL_PHASE.SEND_UNIT_TO_SEARCH || t.state == TutorialManager.TUTORIAL_PHASE.NOTFOUND)
                        && GameInfo.Gm.SelectedPoliceTeam != null && sec.Area != null)
                        sec.Area.clickedInTutorial = true;
                    Speech.Say(GameInfo.UnitCode(p.squad) + " going to " + sec.Name.Substring(0, 1).ToLowerInvariant() + sec.Name.Substring(1) + LeavingWords(p));
                    p.GoToPoint(sec.World);
                    BackFromSubmenu();
                }));
            }
            foreach (var d in Destinations.For(p))
            {
                var dest = d;
                items.Add(new Item(dest.Name + "|" + Mathf.RoundToInt(dest.World.x) + "," + Mathf.RoundToInt(dest.World.z), () => Speech.Join(dest.Name, GameInfo.Distance(p.transform.position, dest.World)), () =>
                {
                    if (!CanMove(p)) return;
                    Speech.Say(GameInfo.UnitCode(p.squad) + " moving to " + dest.Name + LeavingWords(p));
                    p.GoToPoint(dest.World);
                    BackFromSubmenu();
                }));
            }
        }

        /// <summary>Says why the game would ignore an order for this unit, and returns false then.</summary>
        private static bool CanMove(PoliceBase p)
        {
            string cant = GameInfo.CantGo(p);
            if (cant.Length == 0) return true;
            Speech.Say(GameInfo.UnitCode(p.squad) + " " + cant + ".");
            return false;
        }

        /// <summary>". It leaves Car collision." for a unit pulled off a scene it was working.</summary>
        private static string LeavingWords(PoliceBase p)
        {
            var at = GameInfo.AtScene(p);
            return at != null ? ". It leaves " + GameInfo.ReportType(at.reportInstance) : "";
        }

        private void BuildSendUnit(List<Item> items)
        {
            var p = unitFor;
            if (p == null) return;
            foreach (var rb in Stable(sendOrder, SendCandidates(p)))
            {
                var r = rb;
                items.Add(new Item(r, () => Speech.Join(GameInfo.Report(r), GameInfo.Distance(p.transform, r.transform)), () => Dispatch(p, r)));
            }
            if (items.Count == 0) items.Add(new Item("none", () => "No incidents with a location."));
        }

        private static List<ReportBase> SendCandidates(PoliceBase p)
        {
            return GameInfo.Reports().Where(r => r.reportInstance.eventScene.reportBase != null)
                .OrderBy(r => GameInfo.Meters(p.transform, r.transform)).ToList();
        }

        private void OpenUnitMenu(PoliceBase p, Pane which)
        {
            if (p == null) return;
            unitFor = p;
            sendOrder = which == Pane.SendUnit ? SendCandidates(p) : new List<ReportBase>();
            if (!IsSubmenu) returnPane = pane;
            pane = which;
            Index = 0;
            Refresh();
            Speech.Say(Speech.Join(PaneName(), Current != null ? Current.Text() : ""));
        }

        /// <summary>
        /// Back to the pane the list was opened from, on the incident or unit it was for.
        /// A unit sent from a report closes the report (players pressed Escape after every
        /// dispatch), unless a call is going on in it.
        /// </summary>
        private void BackFromSubmenu(bool sent = false)
        {
            var to = returnPane;
            var shown = GameInfo.Displayed();
            if (to == Pane.Report && sent && shown != null && !GameInfo.CallInProgress(shown))
            {
                GameInfo.Gm.hideDisplayed();
                shown = null;
            }
            if (to == Pane.Report && shown == null) to = Pane.Incidents;
            object focus = to == Pane.Incidents ? (object)dispatchFor : to == Pane.Units ? unitFor : null;
            pane = to;
            // Rebuild from scratch: Refresh keeps focus by key, and the list just left is not this pane's.
            Items.Clear();
            Index = 0;
            Refresh();
            if (focus != null)
            {
                int i = Items.FindIndex(x => Equals(x.Key, focus));
                if (i >= 0) Index = i;
            }
        }

        private string UnitDetail(PoliceBase p)
        {
            var parts = new List<string> { GameInfo.Unit(p), GameInfo.VehicleName(p) };
            foreach (var m in p.squad.members)
                parts.Add(Speech.Clean(m.appearance.name) + ", health " + Mathf.RoundToInt(m.fighter.healthPoints));
            return Speech.Join(parts.ToArray());
        }

        // ---------------- actions ----------------

        private void OpenReport(ReportBase rb)
        {
            var g = GameInfo.Gm;
            rb.showAndFollow();
            g.showReportPanel(rb.reportInstance);
            lastDisplayed = null; // let Tick announce it
        }

        private void OpenDispatch(ReportBase rb, string intro = "")
        {
            if (rb == null || rb.hided) { Speech.Say("The incident has no location yet."); return; }
            dispatchFor = rb;
            dispatchOrder = DispatchCandidates(rb);
            if (!IsSubmenu) returnPane = pane;
            pane = Pane.Dispatch;
            Index = 0;
            Refresh();
            Speech.Say(Speech.Join(intro, Speech.EndSentence(PaneName()), NeedsWords(rb), Current != null ? Current.Text() : ""));
        }

        /// <summary>"needs police and fire; already sent: Unit 7 fire".</summary>
        private static string NeedsWords(ReportBase rb)
        {
            var ri = rb.reportInstance;
            var helping = GameInfo.Units().Where(p => GameInfo.OnIncident(p, rb)).ToList();
            Func<string, Func<PoliceBase, bool>, bool> sentFor = (t, ok) => helping.Any(p => GameInfo.UnitType(p) == t && ok(p));
            // Each need, and whether a unit that can meet it is already sent.
            var needs = new List<KeyValuePair<string, bool>>();
            if (GameInfo.Criminals(ri) > 0) needs.Add(new KeyValuePair<string, bool>("police", sentFor("police", p => true)));
            if (GameInfo.Chained(ri) > 0) needs.Add(new KeyValuePair<string, bool>("police transport", sentFor("police", p => GameInfo.Room(p, false) > 0)));
            if (GameInfo.Injured(ri) > 0) needs.Add(new KeyValuePair<string, bool>("ambulance", sentFor("medical", p => true)));
            if (GameInfo.ToHospital(ri) > 0) needs.Add(new KeyValuePair<string, bool>("medical transport", sentFor("medical", p => GameInfo.Room(p, true) > 0)));
            if (GameInfo.Dead(ri) > 0)
                needs.Add(new KeyValuePair<string, bool>("police or an ambulance for the body", helping.Any(p => GameInfo.UnitType(p) == "police" || GameInfo.UnitType(p) == "medical")));
            if (GameInfo.Count<FireJob>(ri.eventScene) > 0) needs.Add(new KeyValuePair<string, bool>("fire", sentFor("fire", p => true)));
            if (GameInfo.Searching(ri)) needs.Add(new KeyValuePair<string, bool>("units to search the area, fire crews fastest", helping.Count > 0));
            var reqs = Support.Open().Where(x => x.Report == rb).ToList();
            var backup = reqs.FirstOrDefault(x => x.Kind == Support.Kind.Backup);
            if (backup != null)
                needs.Add(new KeyValuePair<string, bool>("police backup", helping.Any(p => p != backup.Unit && GameInfo.UnitType(p) == "police")));
            if (reqs.Any(x => x.Kind == Support.Kind.OfficerDown) && !needs.Any(n => n.Key == "ambulance"))
                needs.Add(new KeyValuePair<string, bool>("an ambulance for the officer", sentFor("medical", p => true)));
            if (needs.Count == 0) return "Needs unknown until a unit gets there.";

            string s = "Needs " + And(needs.Select(n => n.Key)) + ".";
            var open = needs.Where(n => !n.Value).Select(n => n.Key).ToList();
            if (helping.Count > 0)
            {
                // The tester sent a fire truck to a fire with suspects and the list still led with fire trucks.
                s += open.Count == 0 ? " All sent: " : " Still to send: " + And(open) + ". Sent: ";
                s += string.Join("; ", helping.Select(p => GameInfo.UnitCode(p.squad) + " " + GameInfo.UnitTypeName(GameInfo.UnitType(p))
                    + (GameInfo.OnScene(rb).Contains(p) ? ", at the scene" : ", on the way")).ToArray()) + ".";
            }
            return s;
        }

        private static string And(IEnumerable<string> items)
        {
            var l = items.ToList();
            if (l.Count <= 1) return l.Count == 1 ? l[0] : "";
            return string.Join(", ", l.Take(l.Count - 1).ToArray()) + " and " + l[l.Count - 1];
        }

        private bool pauseReminded;

        private void Dispatch(PoliceBase p, ReportBase rb)
        {
            string code = GameInfo.UnitCode(p.squad);
            if (GameInfo.OnScene(rb).Contains(p)) { Speech.Say(code + " is already at this incident."); return; }
            if (GameInfo.Target(p) == rb) { Speech.Say(code + " is already on the way here."); return; }
            // The game ignores the order and only answers "We can't do that!" or "under fire" on the
            // radio: a unit in a fight, the only one tending injured people, holding a roadblock.
            string cant = GameInfo.CantGo(p);
            if (cant.Length > 0) { Speech.Say(code + " " + cant + ". Pick another unit."); return; }
            // Speak first: the unit answers over the radio, and that reply should not be cut off.
            string msg = code + " sent to " + GameInfo.ReportType(rb.reportInstance) + ", " + GameInfo.Distance(p.transform, rb.transform) + LeavingWords(p);
            if (GameInfo.Gm.getTimeMultiplexer() <= 0f && !pauseReminded)
            {
                msg += ". The game is paused; P resumes.";
                pauseReminded = true;
            }
            Speech.Say(msg);
            p.GoToReport(rb);
            BackFromSubmenu(sent: true);
        }

        /// <summary>
        /// P toggles. The game's own P only pauses: nothing but X or a mouse
        /// click resumed, so players pressed P again and again in silence.
        /// </summary>
        private void TogglePause()
        {
            var g = GameInfo.Gm;
            if (!g.dutyMode) { Speech.Say("The clock starts when the duty starts."); return; }
            if (g.isRollingConversation()) { Speech.Say("A call can't be paused; the game runs slowly during calls."); return; }
            if (g.getTimeMultiplexer() > 0f)
            {
                if (g.IsExpertDifficulty) { Speech.Say("Pausing is off on expert difficulty."); return; }
                g.SetTimeSpeedMx(0f);
                pauseReminded = true;
                Speech.Say(g.getTimeMultiplexer() <= 0f ? "Paused. P resumes." : "Could not pause.");
                return;
            }
            float s = Priv.LastTimeSpeed(g);
            if (s <= 0f) s = 1f;
            // The clock's own request: sets the speed and remembers it the way the speed buttons do.
            if (g.topPanel != null && g.topPanel.clock != null) g.topPanel.clock.changeTimeRequest(s);
            if (g.getTimeMultiplexer() <= 0f) g.SetTimeSpeedMx(s);
            Speech.Say(g.getTimeMultiplexer() > 0f ? "Resumed, " + GameInfo.Speed(g.getTimeMultiplexer()) + "." : "Could not resume.");
        }

        private Support.Request supportCursor;

        /// <summary>B: the newest open support request, its report and its send-unit list. Again: the next older one.</summary>
        private void GoToSupport()
        {
            var open = Support.Open();
            if (open.Count == 0) { Speech.Say("No open support requests."); return; }
            int i = 0;
            if (pane == Pane.Dispatch && supportCursor != null && dispatchFor == supportCursor.Report)
            {
                int at = open.IndexOf(supportCursor);
                if (at >= 0) i = (at + 1) % open.Count;
            }
            var req = open[i];
            supportCursor = req;
            var rb = req.Report;
            var shown = GameInfo.Displayed();
            // A call in progress keeps its window; the send-unit list works without the report showing.
            if ((shown == null || !shown.isRollingConversation()) && shown != rb.reportInstance) OpenReport(rb);
            string which = open.Count > 1 ? "Request " + (i + 1) + " of " + open.Count + "." : "";
            OpenDispatch(rb, Speech.Join(which, Speech.EndSentence(Support.Short(req))));
            if (GameInfo.Displayed() != null) returnPane = Pane.Report;
        }

        protected override void ActivateCurrent()
        {
            bool option = Current != null && Current.Key is Call911.GUI.TalkButton;
            base.ActivateCurrent();
            // A chosen option vanishes as the call moves on; the settle check then read
            // the report heading ("Call in progress, ...") after every answer.
            if (option) CancelSettle();
        }

        private void UnitAction(PoliceBase p)
        {
            // Units list: Enter selects the unit the game's way (shows its report if it has one).
            var g = GameInfo.Gm;
            g.gameEvents.RaiseOnPoliceSelect(p);
            // A selection left standing made the game open this unit's report each time it
            // reached a scene with no report open, long after the player had moved on (Escape,
            // which clears it in the game, never reaches the game here). The tutorial's select
            // and search steps check the selection, so it stays while the tutorial runs.
            if (!Tutorial.Running) g.gameEvents.RaiseOnPoliceSelect(null);
            Speech.Say(GameInfo.UnitCode(p.squad) + " selected. " + UnitDetail(p));
        }

        private ReportBase ContextReport()
        {
            var g = GameInfo.Gm;
            if (pane == Pane.Dispatch && dispatchFor != null) return dispatchFor;
            if (pane == Pane.Incidents && Current != null && Current.Key is ReportBase) return (ReportBase)Current.Key;
            if (GameInfo.Displayed() != null) return GameInfo.Displayed().eventScene.reportBase;
            return null;
        }

        private void SwitchPane(int dir)
        {
            var g = GameInfo.Gm;
            // A send-unit or move list counts as the pane it was opened from.
            var from = IsSubmenu ? returnPane : pane;
            var shown = GameInfo.Displayed();
            // Tabbing away from a report closes it, as Escape does. Left open, it stayed a tab
            // and came back on every trip through the lists until Escape closed it. A call keeps
            // its report: the game refuses to close it and the call's options are there.
            bool closing = from == Pane.Report && shown != null && !shown.isRollingConversation();
            var order = new List<Pane> { Pane.Incidents, Pane.Units };
            if (shown != null) order.Add(Pane.Report);
            order.Add(Pane.Radio);
            int i = order.IndexOf(from);
            if (i < 0) i = 0;
            if (closing)
            {
                // Still to the report's neighbours: Tab to the radio log, Shift Tab to units.
                g.hideDisplayed();
                order.RemoveAt(i);
                if (dir > 0) i--;
            }
            pane = order[(i + dir + order.Count) % order.Count];
            Index = 0;
            Refresh();
            Speech.Say(Speech.Join(PaneName(), Current != null ? Current.Text() : ""));
        }

        protected override bool HandleKeys()
        {
            var g = GameInfo.Gm;
            if (Keys.Take(KeyCode.Tab)) { SwitchPane(1); return true; }
            if (Keys.Take(KeyCode.Tab, Mod.Shift)) { SwitchPane(-1); return true; }

            if (Keys.Take(KeyCode.Space))
            {
                if (g.newCallButton != null && !g.newCallButton.hidden && g.newCallButton.conversation != null)
                {
                    Speech.Say("Answering.");
                    g.newCallButton.newCallAnswered();
                }
                else ActivateCurrent();
                return true;
            }

            int digit = Keys.Digit();
            if (digit > 0 && digit < 10)
            {
                if (IsSubmenu) { MoveTo(digit - 1); ActivateCurrent(); return true; }
                if (Conversations.Active() != null) { Conversations.Choose(digit); return true; }
            }

            // The game never sees Escape on this screen (KeyGate); its own steps are done here.
            if (Keys.Take(KeyCode.Escape))
            {
                if (IsSubmenu)
                {
                    BackFromSubmenu();
                    Speech.Say(Speech.Join("Cancelled", PaneName()));
                    return true;
                }
                if (GameInfo.Displayed() != null)
                {
                    if (GameInfo.Displayed().isRollingConversation()) { Speech.Say("The call is still going. Use Hang up in the report to end it."); return true; }
                    g.hideDisplayed();
                    pane = Pane.Incidents;
                    Index = 0;
                    Speech.Say("Report closed. Incidents.");
                    return true;
                }
                // The game's own Escape: clear a hidden leftover report, then the quit duty prompt.
                if (g.DisplayedReport != null) g.hideDisplayed();
                if (!g.IsGamePaused()) g.QuitDuty();
                return true;
            }

            if (pane == Pane.Units && Current != null && Current.Key is PoliceBase)
            {
                if (Keys.Take(KeyCode.D)) { OpenUnitMenu((PoliceBase)Current.Key, Pane.SendUnit); return true; }
                if (Keys.Take(KeyCode.M)) { OpenUnitMenu((PoliceBase)Current.Key, Pane.Move); return true; }
            }
            if (Keys.Take(KeyCode.D))
            {
                var rb = ContextReport();
                if (rb == null) Speech.Say("Open an incident first.");
                else OpenDispatch(rb);
                return true;
            }
            if (Keys.Take(KeyCode.N))
            {
                if (g.queuedReportsList.Count == 0) Speech.Say("No new incidents.");
                else { g.newReportGet(); lastDisplayed = null; }
                return true;
            }
            if (Keys.Take(KeyCode.P)) { TogglePause(); return true; }
            if (Keys.Take(KeyCode.B)) { GoToSupport(); return true; }
            if (Keys.Take(KeyCode.B, Mod.Shift))
            {
                var open = Support.Open();
                Speech.Say(open.Count > 0 ? Support.Describe(open[0]) : "No open support requests.");
                return true;
            }
            if (Keys.Take(KeyCode.T)) { Speech.Say(Status()); return true; }
            if (Keys.Take(KeyCode.R)) { Speech.Say(GameHooks.LastCallerLine.Length > 0 ? GameHooks.LastCallerLine : "No caller yet."); return true; }
            if (Keys.Take(KeyCode.R, Mod.Shift))
            {
                var t = Conversations.Active();
                Speech.Say(t != null ? Conversations.Transcript(t) : "No call open.");
                return true;
            }
            if (Keys.Take(KeyCode.O))
            {
                var t = Conversations.Active();
                string s = t != null ? Conversations.OptionsText(t) : "";
                Speech.Say(s.Length > 0 ? s : "No options right now.");
                return true;
            }
            if (Keys.Take(KeyCode.V, Mod.Ctrl)) { Speech.Say(Settings.Toggle(Settings.ReadVoicedLines, "Reading recorded lines")); return true; }
            if (Keys.Take(KeyCode.M, Mod.Ctrl)) { Speech.Say(Settings.Toggle(Settings.RadioMessages, "Radio messages")); return true; }
            return base.HandleKeys();
        }

        private string Status()
        {
            var g = GameInfo.Gm;
            var ld = g.levelData;
            string time = g.dutyMode ? (g.timeLeft > 0 ? GameInfo.Clock(g.timeLeft) + " left in the shift" : "overtime") : "deployment";
            int eff = 0;
            try { eff = ld.statistics.getEfficiency(ld.statistics.getMaxDutyReputation()); } catch { }
            return Speech.Join(time, GameInfo.Speed(g.getTimeMultiplexer()),
                GameInfo.Reports().Count + (GameInfo.Reports().Count == 1 ? " open incident" : " open incidents"),
                "cash " + ld.cash, "resolved " + ld.statistics.reportsDoneTotal,
                "reputation " + ld.statistics.reputation.ToString("0"), "efficiency " + eff + " percent");
        }
    }
}
