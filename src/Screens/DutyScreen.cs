using System;
using System.Collections.Generic;
using System.Linq;
using com.jutsugames.operator112.gamelogic;
using com.jutsugames.operator112.gamelogic.incidents;
using com.jutsugames.operator112.managers;
using com.jutsugames.operator112.units;
using com.jutsugames.operator112.units.unitStates;
using com.jutsugames.utilities.SceneLoader;
using UnityEngine;
using UnityEngine.UI;

namespace AccessibleOperatorII
{
    /// <summary>
    /// The duty itself: incidents, units, the open report and the radio log,
    /// switched with Tab. Calls are answered with Space and options picked
    /// with number keys from anywhere on this screen.
    /// </summary>
    internal class DutyScreen : Screen, IHelp
    {
        private enum Pane { Incidents, Units, Report, Radio, Dispatch, UnitMenu, SendUnit, Move }

        private Pane pane = Pane.Incidents;
        private Pane returnPane = Pane.Incidents;
        private Scene dispatchFor;
        private Unit unitFor;
        private List<Unit> dispatchOrder = new List<Unit>();
        private List<Scene> sendOrder = new List<Scene>();
        private List<string> moveOrder = new List<string>();
        private List<Destinations.Dest> places = new List<Destinations.Dest>();
        private float placesAt = -10f;
        /// <summary>What the clock said at the last frame, for the warnings as the duty runs out.</summary>
        private float lastTimeLeft = -1f;
        private bool pauseReminded;

        /// <summary>What the game's report window shows: a scene, a call, or nothing.</summary>
        private object lastShown;

        public override string Id { get { return "duty"; } }

        public override bool IsActive()
        {
            var g = GameInfo.Gm;
            if (g == null || g.GameMode != GameMode.DUTY || g.InGameUI == null) return false;
            if (!g.InGameUI.gameObject.activeInHierarchy) return false;
            var sl = MonoBehaviourSingleton<SceneLoader>.instance;
            if (sl != null && (sl.IsLoading || sl.IsEscActive())) return false;
            return true;
        }

        public override string Title() { return PaneName(); }

        private string PaneName()
        {
            switch (pane)
            {
                case Pane.Incidents: return "Incidents";
                case Pane.Units: return "Units";
                case Pane.Report: return Calls.Live() != null ? "Call" : "Report";
                case Pane.Radio: return "Radio log";
                case Pane.Dispatch: return "Send a unit to " + (dispatchFor != null ? GameInfo.Title(dispatchFor) : "the incident");
                case Pane.UnitMenu: return unitFor != null ? GameInfo.UnitName(unitFor) + " orders" : "Unit orders";
                case Pane.SendUnit: return "Send " + (unitFor != null ? GameInfo.UnitName(unitFor) : "unit") + " to";
                case Pane.Move: return "Move " + (unitFor != null ? GameInfo.UnitName(unitFor) : "unit") + " to:";
            }
            return "";
        }

        public string Help()
        {
            return "Tab and Shift Tab switch between incidents, units, the open report and the radio log; tabbing away from a report closes it, unless a call is going. Up and Down move, Enter opens or acts, I gives details. "
                + "Space answers a ringing call; otherwise it pauses and resumes, as does P. Z slows the game down, X speeds it up. "
                + "During a call, number keys pick what to say. R repeats the caller, Shift R reads the whole call, O repeats your options, L tells the location trace. "
                + "D sends a unit to the incident you are on; the report then closes and you land on that incident. On a unit, D picks an incident for it, M moves it to a search sector, district or station, and Enter gives its orders. A unit marked can't go now is needed where it is. "
                + "B goes to the newest support request and its send-unit list; press B again for older ones; Shift B repeats the request. "
                + "N opens the newest incident you have not seen. T tells time, speed and open incidents. Escape closes a list or the report; with nothing open it brings up the game menu. "
                + "Ctrl V toggles reading recorded caller lines, Ctrl M radio messages, Ctrl N incident announcements.";
        }

        private bool IsSubmenu { get { return pane == Pane.Dispatch || pane == Pane.UnitMenu || pane == Pane.SendUnit || pane == Pane.Move; } }

        public override void Enter()
        {
            lastShown = Shown();
            if (!IsSubmenu) pane = lastShown != null ? Pane.Report : (pane == Pane.Report ? Pane.Incidents : pane);
            FirstLetterNav = false;
            KeyGate.Blocked = k => k != KeyCode.Escape;
            base.Enter();
            if (Calls.Ringing()) Speech.Queue("A call is ringing. Space answers.");
            string opts = Calls.OptionsText();
            if (opts.Length > 0) Speech.Queue(opts);
        }

        public override void Leave()
        {
            KeyGate.Blocked = k => false;
        }

        /// <summary>The scene or call the game's report window shows, or null when it is closed.</summary>
        private static object Shown()
        {
            var g = GameInfo.Gm;
            var info = g != null ? g.incidentInfo : null;
            if (info == null || !info.scrolledIn) return null;
            var live = Calls.Live();
            if (live != null) return live;
            if (info.scene != null) return info.scene;
            if (info.displayedConv != null) return info.displayedConv;
            if (info.incidentScene != null) return info.incidentScene;
            return null;
        }

        public override void Tick()
        {
            var shown = Shown();
            if (!Equals(shown, lastShown))
            {
                lastShown = shown;
                if (shown != null && !IsSubmenu)
                {
                    pane = Pane.Report;
                    Items.Clear();
                    Index = 0;
                    Refresh();
                    CancelSettle();
                    // A call's scene that was just announced as new: say only that its report is open.
                    if (Calls.Live() != null) { }
                    else if (shown is Scene && GameHooks.JustAnnounced((Scene)shown)) Speech.Queue(Speech.Join("Report open", GameInfo.TimeLeft((Scene)shown)));
                    else Speech.Queue(ReportHeader());
                }
                else if (shown != null) returnPane = Pane.Report;
                else if (pane == Pane.Report)
                {
                    pane = Pane.Incidents;
                    Items.Clear();
                    Index = 0;
                    Refresh();
                }
            }
            if (pane == Pane.Dispatch && (dispatchFor == null || dispatchFor.Ended))
            {
                BackFromSubmenu();
                Speech.Say("That incident is over. " + PaneName());
            }
            TimeWarnings();
            if (!TimeController.Paused) pauseReminded = false;
            FollowCallOptions();
            base.Tick();
        }

        /// <summary>The game shows the time left only as a shrinking bar.</summary>
        private void TimeWarnings()
        {
            if (TimeController.DutyTime <= 0f) return;
            float left = TimeController.DutyTimeLeft;
            // A longer or restarted duty (a loaded save): start counting afresh.
            if (lastTimeLeft >= 0f && left <= lastTimeLeft)
            {
                foreach (float mark in new[] { 300f, 120f, 60f })
                    if (left <= mark && left > 0f && lastTimeLeft > mark) Speech.Queue(GameInfo.Clock(mark) + " of the duty left.");
                if (left <= 0f && lastTimeLeft > 0f)
                {
                    int open = GameInfo.Scenes().Count;
                    Speech.Queue(open > 0 ? "Duty time is up. Finish the open incidents: " + open + " left." : "Duty time is up.");
                }
            }
            lastTimeLeft = left;
        }

        private string lastOptions = "";

        /// <summary>New call options: put the report on its first option.</summary>
        private void FollowCallOptions()
        {
            string sig = Calls.OptionsText();
            if (sig == lastOptions) return;
            lastOptions = sig;
            if (sig.Length > 0 && pane == Pane.Report)
            {
                Refresh();
                int i = Items.FindIndex(x => x.Key is OptionKey);
                Index = i >= 0 ? i : 0;
            }
        }

        // ---------------- items ----------------

        protected override void Build(List<Item> items)
        {
            switch (pane)
            {
                case Pane.Incidents: BuildIncidents(items); break;
                case Pane.Units: BuildUnits(items); break;
                case Pane.Report: BuildReport(items); break;
                case Pane.Radio: BuildRadio(items); break;
                case Pane.Dispatch: BuildDispatch(items); break;
                case Pane.UnitMenu: BuildUnitMenu(items); break;
                case Pane.SendUnit: BuildSendUnit(items); break;
                case Pane.Move: BuildMove(items); break;
            }
        }

        private void BuildIncidents(List<Item> items)
        {
            if (Calls.Ringing())
                items.Add(new Item("ringing", () => "Incoming call, Space or Enter answers", () => Answer()));
            foreach (var inc in GameInfo.Incidents())
            {
                var i = inc;
                var scenes = i.GetScenes();
                bool any = false;
                if (scenes != null)
                {
                    foreach (var sc in scenes)
                    {
                        if (sc == null || sc.Ended || sc.IncidentScene == null) continue;
                        var s = sc;
                        any = true;
                        items.Add(new Item(s, () => GameInfo.SceneLine(s), () => OpenScene(s)) { Detail = () => SceneDetail(s) });
                    }
                }
                if (!any && i.incidentInstance.conversation != null && !i.incidentInstance.conversation.rolling)
                    items.Add(new Item(i, () => GameInfo.CallLine(i), () => OpenCall(i)));
            }
            if (items.Count == 0) items.Add(new Item("none", () => "No open incidents."));
        }

        private void BuildUnits(List<Item> items)
        {
            foreach (var un in GameInfo.Units())
            {
                var u = un;
                items.Add(new Item(u, () => GameInfo.UnitLine(u), () => OpenUnitMenu(u)) { Detail = () => GameInfo.UnitDetail(u) });
            }
            if (items.Count == 0) items.Add(new Item("none", () => "No units."));
        }

        private void BuildRadio(List<Item> items)
        {
            for (int i = 0; i < RadioLog.Lines.Count; i++)
            {
                string s = RadioLog.Lines[i];
                items.Add(new Item(i + "|" + s, () => s));
            }
            if (items.Count == 0) items.Add(new Item("none", () => "No radio messages yet."));
        }

        private sealed class OptionKey
        {
            public readonly object Element;
            public OptionKey(object e) { Element = e; }
            public override bool Equals(object o) { var k = o as OptionKey; return k != null && Equals(k.Element, Element); }
            public override int GetHashCode() { return Element != null ? Element.GetHashCode() : 0; }
        }

        private Scene ShownScene()
        {
            var info = GameInfo.Gm.incidentInfo;
            return info != null && info.scrolledIn ? info.scene : null;
        }

        private string ReportHeader()
        {
            var live = Calls.Live();
            if (live != null) return Speech.Join("Call in progress", Calls.LocationState(live));
            var s = ShownScene();
            if (s != null) return Speech.Join(GameInfo.Title(s), GameInfo.Services(s.SceneTypeView), GameInfo.Moving(s), GameInfo.Address(s), GameInfo.VipDistance(s), GameInfo.TimeLeft(s));
            var info = GameInfo.Gm.incidentInfo;
            if (info != null && info.displayedConv != null) return Speech.Join("Call", Calls.LocationState(info.displayedConv));
            return "Report";
        }

        private void BuildReport(List<Item> items)
        {
            var g = GameInfo.Gm;
            var info = g.incidentInfo;
            if (info == null || !info.scrolledIn) { items.Add(new Item("none", () => "No report open.")); return; }
            var live = Calls.Live();
            var s = ShownScene();

            items.Add(new Item("head", () => ReportHeader()) { Detail = () => s != null ? Speech.Clean(s.Description) : "" });

            if (live != null)
            {
                var opts = Calls.Options();
                for (int i = 0; i < opts.Count; i++)
                {
                    int n = i + 1;
                    var ce = opts[i];
                    items.Add(new Item(new OptionKey(ce), () => n + ": " + Calls.OptionText(ce), () => Calls.Choose(n)) { Quiet = true });
                }
                if (opts.Count == 0) items.Add(new Item("wait", () => "Listening to the caller."));
                items.Add(new Item("transcript", () => "Call transcript", () => Speech.Say(Calls.Transcript())));
                var end = GameInfo.CallWin.endCallBtn;
                if (end != null && end.gameObject.activeInHierarchy && end.IsInteractable())
                    items.Add(new Item(end, () => "End call", () => Ui.Click(end)));
                return;
            }

            if (s != null)
            {
                if (Support.Tag(s).Length > 0)
                    items.Add(new Item("support", () => Speech.Join("Support", Support.Tag(s)), () => OpenDispatch(s))
                    {
                        Detail = () => string.Join(" ", Support.For(s).Select(Support.Describe).ToArray())
                    });
                string desc = Speech.Clean(s.Description);
                if (desc.Length > 0) items.Add(new Item("desc", () => Speech.Clean(s.Description)));
                foreach (var h in GameInfo.Hints())
                {
                    string hint = h;
                    items.Add(new Item("hint|" + hint, () => "Hint: " + hint));
                }
                if (GameInfo.Unreachable(s)) items.Add(new Item("send", () => "Units cannot be sent here"));
                else items.Add(new Item("send", () => Speech.Join("Send a unit", NeedsWords(s)), () => OpenDispatch(s)));
                var shown = new HashSet<Unit>();
                if (GameInfo.BigFire(s))
                    foreach (var un in GameInfo.Units().Where(x => GameInfo.FireFought(x) == s).ToList())
                    {
                        var u = un;
                        shown.Add(u);
                        items.Add(new Item(u, () => Speech.Join("Fighting it: " + GameInfo.UnitName(u), GameInfo.TypeName(u.Squad.Type), GameInfo.Water(u)),
                            () => Speech.Say(GameInfo.UnitDetail(u))));
                    }
                foreach (var un in s.Onsite != null ? s.Onsite.units.ToList() : new List<Unit>())
                {
                    if (un == null || shown.Contains(un)) continue;
                    var u = un;
                    items.Add(new Item(u, () => "At the scene: " + AtSceneText(u), () => Speech.Say(GameInfo.UnitDetail(u))));
                }
                foreach (var un in s.unitsOnWay.ToList())
                {
                    if (un == null) continue;
                    var u = un;
                    items.Add(new Item(u, () => "On the way: " + Speech.Join(GameInfo.UnitName(u), GameInfo.TypeName(u.Squad.Type), GameInfo.Distance(u.transform.position, s.transform.position)),
                        () => Speech.Say(GameInfo.UnitDetail(u))));
                }
                if (GameInfo.OnsiteKnown(s))
                {
                    foreach (var ob in GameInfo.OnsiteItems(s))
                    {
                        var o = ob;
                        items.Add(new Item(o, () => "On scene: " + GameInfo.ItemLine(o)));
                    }
                }
                // Only what the panel shows: a call's report text describes how it will end.
                var aarText = Priv.Field<TMPro.TMP_Text>(info, "lastAar");
                if (aarText != null && Ui.Visible(aarText) && Ui.Text(aarText).Length > 0)
                    items.Add(new Item("aar", () => "Last report: " + Ui.Text(aarText)));
            }
            var conv = s != null && s.incident != null && s.incident.incidentInstance != null ? s.incident.incidentInstance.conversation : info.displayedConv;
            if (conv != null && !string.IsNullOrEmpty(conv.text))
                items.Add(new Item("transcript", () => "Call transcript", () => Speech.Say(Speech.Bullets(conv.text))));
            AddReportForm(items, info);

            var ignore = Priv.Field<Button>(info, "ignoreButton");
            if (ignore != null && ignore.gameObject.activeInHierarchy && ignore.IsInteractable())
                items.Add(new Item(ignore, () => "Ignore incident", () => { Ui.Click(ignore); Speech.Say("Ignored."); }));
            items.Add(new Item("close", () => "Close report", () => CloseReport()));
        }

        /// <summary>
        /// After a call the game shows a report form: which services it needs, a title
        /// and notes. Filling it is optional; the services marked here guide the send-unit list.
        /// </summary>
        private static void AddReportForm(List<Item> items, com.jutsugames.operator112.UI.IncidentInfo info)
        {
            var form = info.callReport;
            if (form == null || !form.IsActive() || !Ui.Visible(form.reportForm)) return;
            AddService(items, form.policeToggle, "Police");
            AddService(items, form.medicalToggle, "Medical");
            AddService(items, form.fireToggle, "Fire");
            AddField(items, form.incidentTitle, "Title");
            AddField(items, form.incidentDescription, "Notes");
        }

        private static void AddService(List<Item> items, Toggle t, string name)
        {
            if (t == null || !t.gameObject.activeInHierarchy) return;
            items.Add(new Item(t, () => "Report: " + name + ", " + (t.isOn ? "needed" : "not marked"), () =>
            {
                t.isOn = !t.isOn;
                Speech.Say(name + (t.isOn ? " needed" : " not marked"));
            }) { Quiet = true });
        }

        private static void AddField(List<Item> items, TMPro.TMP_InputField f, string name)
        {
            if (f == null || !f.gameObject.activeInHierarchy) return;
            items.Add(new Item(f, () => "Report " + name.ToLowerInvariant() + ": " + (Speech.Clean(f.text).Length > 0 ? Speech.Clean(f.text) : "blank") + ", Enter to edit",
                () => TextEntry.Begin(f)) { Quiet = true });
        }

        // ---------------- dispatch ----------------

        /// <summary>A unit in the report of the incident it is at: no need to say where it is.</summary>
        private static string AtSceneText(Unit u)
        {
            var st = GameInfo.Status(u);
            int n = 0;
            try { n = u.Squad.TransportCount; } catch { }
            return Speech.Join(GameInfo.UnitName(u), GameInfo.TypeName(u.Squad.Type), st == UnitStatusType.FIGHTING ? "fighting" : GameInfo.Stuck(u) ? "stuck" : "",
                n > 0 ? "carrying " + n : "");
        }

        /// <summary>
        /// "needs police and medics. Still to send: medics. Sent: Unit #3 police, at the scene."
        /// or, with nothing left to send, "needs police. All sent: Unit #3 police, on the way."
        /// What the incident needs, what nobody is bringing yet, and who is already on it.
        /// </summary>
        private static string NeedsWords(Scene s)
        {
            var need = GameInfo.Needs(s);
            var helping = Helping(s);
            var asks = Support.For(s);
            if (GameInfo.BigFire(s))
                return Speech.Join("needs " + And(need.Select(GameInfo.NeedName)) + " with water", GameInfo.FireSize(s),
                    helping.Count == 0 ? "nobody fighting it yet" : helping.Count + (helping.Count == 1 ? " unit fighting it" : " units fighting it"));

            var words = need.Select(GameInfo.NeedName).ToList();
            bool body = GameInfo.BodyOnly(s, need);
            if (body) words.Add("police or an ambulance for the " + (GameInfo.Bodies(s) == 1 ? "body" : "bodies"));
            if (asks.Any(r => r.Kind == Support.Kind.Backup))
            {
                words.Remove(GameInfo.NeedName(ManagementObject.ObjectType.POLICE));
                words.Add("police backup");
            }
            if (asks.Any(r => r.Kind == Support.Kind.CrewDown) && !need.Contains(ManagementObject.ObjectType.MEDICAL)) words.Add("an ambulance for the hurt crew member");

            string r0;
            string search = GameInfo.SearchWords(s);
            if (words.Count > 0) r0 = "needs " + And(words);
            else if (search.Length > 0) r0 = search;
            else if (GameInfo.OnsiteKnown(s)) r0 = helping.Count > 0 ? "" : "no work left to see there";
            else r0 = s.IncidentScene != null && s.IncidentScene.isCallerScene ? "services not marked in the report" : "needs unknown until a unit gets there";

            var parts = new List<string>();
            if (r0.Length > 0) parts.Add(r0);
            if (helping.Count > 0)
            {
                var open = GameInfo.OpenNeeds(s, helping);
                bool all = words.Count > 0 && open.Count == 0;
                if (all) { }
                else if (body && open.Contains(ManagementObject.ObjectType.POLICE) && open.Contains(ManagementObject.ObjectType.MEDICAL))
                    parts.Add("Still to send: " + And(open.Where(x => need.Contains(x)).Select(GameInfo.NeedName).Concat(new[] { "police or an ambulance" })));
                else if (open.Count > 0) parts.Add("Still to send: " + And(open.Select(GameInfo.NeedName)));
                parts.Add((all ? "All sent: " : "Sent: ") + SentWords(s, helping));
            }
            int patients = GameInfo.Unseated(s, ManagementObject.ObjectType.MEDICAL, helping);
            int suspects = GameInfo.Unseated(s, ManagementObject.ObjectType.POLICE, helping);
            if (patients > 0 && helping.Any(u => u.Squad.Type == ManagementObject.ObjectType.MEDICAL))
                parts.Add(patients + (patients == 1 ? " patient has" : " patients have") + " no ambulance seat");
            if (suspects > 0 && helping.Any(u => u.Squad.Type == ManagementObject.ObjectType.POLICE))
                parts.Add(suspects + (suspects == 1 ? " suspect has" : " suspects have") + " no police car seat");
            return string.Join(". ", parts.ToArray());
        }

        /// <summary>"Unit #3 police, at the scene; Unit #5 ambulance, on the way"; only counts when there are many.</summary>
        private static string SentWords(Scene s, List<Unit> helping)
        {
            if (helping.Count <= 4)
                return string.Join("; ", helping.Select(u => GameInfo.UnitName(u) + " " + GameInfo.TypeName(u.Squad.Type)
                    + (GameInfo.AtScene(u) == s ? ", at the scene" : ", on the way")).ToArray());
            int at = helping.Count(u => GameInfo.AtScene(u) == s);
            return Speech.Join(at > 0 ? at + " at the scene" : "", helping.Count - at > 0 ? (helping.Count - at) + " on the way" : "");
        }

        internal static List<Unit> Helping(Scene s)
        {
            var l = new List<Unit>();
            if (s.Onsite != null) l.AddRange(s.Onsite.units.Where(u => u != null));
            l.AddRange(s.unitsOnWay.Where(u => u != null && !l.Contains(u)));
            if (GameInfo.BigFire(s)) l.AddRange(GameInfo.Units().Where(u => !l.Contains(u) && GameInfo.FireFought(u) == s));
            return l;
        }

        private static string And(IEnumerable<string> items)
        {
            var l = items.ToList();
            if (l.Count <= 1) return l.Count == 1 ? l[0] : "";
            return string.Join(", ", l.Take(l.Count - 1).ToArray()) + " and " + l[l.Count - 1];
        }

        /// <summary>
        /// Best help first: a service the scene needs that nobody sent yet, then needed but
        /// already coming, then the rest; with people waiting to be driven away, units with room
        /// before full ones; free units before busy ones; nearest first. Units the game would not
        /// let go come after those, so the player hears why, and units already on this scene last.
        /// </summary>
        internal static List<Unit> DispatchCandidates(Scene s)
        {
            var helping = Helping(s);
            var open = GameInfo.OpenNeeds(s, helping);
            var need = GameInfo.Needs(s).Union(open).ToList();
            // A major fire takes only units with water; the game ignores the others.
            bool bigFire = GameInfo.BigFire(s);
            return GameInfo.Units().Where(u => GameInfo.Usable(u) && GameInfo.CanReach(u, s) && (!bigFire || GameInfo.HasWater(u)))
                .OrderBy(u => helping.Contains(u) ? 2 : GameInfo.CantGo(u).Length > 0 ? 1 : 0)
                .ThenBy(u =>
                {
                    if (need.Count == 0) return 0;
                    if (!need.Contains(u.Squad.Type)) return 2;
                    return open.Contains(u.Squad.Type) ? 0 : 1;
                })
                .ThenBy(u => Waiting(u, s) > 0 && GameInfo.Room(u) == 0 ? 1 : 0)
                .ThenBy(u => GameInfo.Free(u) ? 0 : 1)
                .ThenBy(u => GameInfo.Meters(u.transform.position, s.transform.position))
                .ToList();
        }

        /// <summary>People at the scene this unit could drive away: patients for an ambulance, arrested suspects for police.</summary>
        private static int Waiting(Unit u, Scene s)
        {
            if (u.Squad.Type == ManagementObject.ObjectType.MEDICAL) return GameInfo.Injured(s) + GameInfo.ToHospital(s);
            if (u.Squad.Type == ManagementObject.ObjectType.POLICE) return GameInfo.Arrested(s);
            return 0;
        }

        private static string DispatchText(Unit u, Scene s)
        {
            bool here = GameInfo.OnScene(u, s);
            return Speech.Join(GameInfo.UnitLine(u, s), !here && Waiting(u, s) > 0 ? GameInfo.RoomWords(u) : "",
                !here && GameInfo.CantGo(u).Length > 0 ? "can't go now" : "");
        }

        /// <summary>". It leaves Car crash" for a unit pulled off an incident it is working.</summary>
        private static string LeavingWords(Unit u)
        {
            var at = GameInfo.AtScene(u);
            return at != null ? ". It leaves " + GameInfo.Title(at) : "";
        }

        /// <summary>Says why the game would ignore an order for this unit, and returns false then.</summary>
        private static bool CanGo(Unit u, string advice = "")
        {
            string cant = GameInfo.CantGo(u);
            if (cant.Length == 0) return true;
            Speech.Say(GameInfo.UnitName(u) + " " + cant + "." + advice);
            return false;
        }

        /// <summary>Once per pause: orders are taken while paused, but nothing moves.</summary>
        private string PauseWords()
        {
            if (!TimeController.Paused || pauseReminded) return "";
            pauseReminded = true;
            return ". The game is paused; P resumes";
        }

        private static List<T> Stable<T>(List<T> order, List<T> live) where T : class
        {
            var r = order.Where(x => live.Contains(x)).ToList();
            r.AddRange(live.Where(x => !r.Contains(x)));
            return r;
        }

        private void BuildDispatch(List<Item> items)
        {
            var s = dispatchFor;
            if (s == null) return;
            foreach (var un in Stable(dispatchOrder, DispatchCandidates(s)))
            {
                var u = un;
                items.Add(new Item(u, () => DispatchText(u, s), () => Dispatch(u, s)) { Detail = () => GameInfo.UnitDetail(u) });
            }
            if (items.Count == 0) items.Add(new Item("none", () => "No units available."));
        }

        private void OpenDispatch(Scene s, string intro = "")
        {
            if (s == null || s.Ended) { Speech.Say("That incident is over."); return; }
            if (s.tag == null || Priv.Value(s.tag, "hidden", false)) { Speech.Say("Units can't be sent there yet."); return; }
            if (GameInfo.Unreachable(s)) { Speech.Say("Units cannot be sent to " + GameInfo.Title(s) + "."); return; }
            dispatchFor = s;
            dispatchOrder = DispatchCandidates(s);
            if (!IsSubmenu) returnPane = pane;
            pane = Pane.Dispatch;
            Index = 0;
            Refresh();
            string needs = NeedsWords(s);
            Speech.Say(Speech.Join(intro, Speech.EndSentence(PaneName()), needs.Length > 0 ? Speech.EndSentence(char.ToUpper(needs[0]) + needs.Substring(1)) : "", Current != null ? Current.Text() : ""));
        }

        private void Dispatch(Unit u, Scene s)
        {
            var g = GameInfo.Gm;
            string name = GameInfo.UnitName(u);
            if (s == null || s.Ended) { Speech.Say("That incident is over."); return; }
            if (u.atOnsite != null && u.atOnsite == s.Onsite) { Speech.Say(name + " is already at this incident."); return; }
            if (s.unitsOnWay.Contains(u)) { Speech.Say(name + " is already on the way here."); return; }
            if (!GameInfo.CanReach(u, s)) { Speech.Say(name + (GameInfo.Boat(u) ? " is a boat and can't get there." : " can't get there: it is on the water.")); return; }
            // The game ignores the order and only answers "We can't do that!" over the radio.
            if (!CanGo(u, " Pick another unit.")) return;
            Speech.Say(Speech.Join(name + " sent to " + GameInfo.Title(s), GameInfo.Distance(u.transform.position, s.transform.position)) + LeavingWords(u) + PauseWords());
            // The right-click route: select the unit, then act on the scene's map tag.
            g.SelectUnit(u, null);
            s.tag.RightMouseButtonClick();
            BackFromSubmenu(sent: true);
        }

        // ---------------- unit orders ----------------

        private void OpenUnitMenu(Unit u)
        {
            if (u == null) return;
            unitFor = u;
            if (!IsSubmenu) returnPane = pane;
            pane = Pane.UnitMenu;
            Index = 0;
            Refresh();
            Speech.Say(Speech.Join(PaneName(), Current != null ? Current.Text() : ""));
        }

        private void BuildUnitMenu(List<Item> items)
        {
            var u = unitFor;
            if (u == null) return;
            items.Add(new Item("send", () => "Send to an incident", () => OpenSendUnit(u)));
            items.Add(new Item("move", () => "Move to a place", () => OpenMove(u)));
            if (u.Squad.Type == ManagementObject.ObjectType.POLICE)
                items.Add(new Item("patrol", () => "Patrol, " + (u.Squad.isPatrollingOn ? "on" : "off"), () => Order(u, "patrol")));
            items.Add(new Item("base", () => "Return to base", () => Order(u, "base")));
            if (u.Squad.AssignedToPlace != Vector3.zero)
                items.Add(new Item("post", () => "Go to assigned post", () => Order(u, "post")));
            items.Add(new Item("info", () => "Details", () => Speech.Say(GameInfo.UnitDetail(u))));
        }

        private void Order(Unit u, string what)
        {
            var g = GameInfo.Gm;
            var panel = g.InGameUI != null ? g.InGameUI.selectedUnitPanel : null;
            if (panel == null || !GameInfo.Usable(u)) { Speech.Say("Can't give orders to " + GameInfo.UnitName(u) + " now."); return; }
            if (what != "patrol" && !CanGo(u)) return;
            g.SelectUnit(u, null);
            switch (what)
            {
                case "patrol":
                    panel.ChangeStateOfPatrolForAllSelectedUnits();
                    Speech.Say("Patrol " + (u.Squad.isPatrollingOn ? "on" : "off"));
                    return;
                case "base":
                    Speech.Say(GameInfo.UnitName(u) + " returning to base" + LeavingWords(u) + PauseWords() + ".");
                    panel.InvokeGoToBaseActionForAllSelectedUnits();
                    break;
                case "post":
                    Speech.Say(GameInfo.UnitName(u) + " going to its post" + LeavingWords(u) + PauseWords() + ".");
                    panel.InvokeGoToAssignedPosActionForAllSelectedUnits();
                    break;
            }
            BackFromSubmenu();
        }

        private void OpenSendUnit(Unit u)
        {
            unitFor = u;
            sendOrder = SendCandidates(u);
            if (!IsSubmenu) returnPane = pane;
            pane = Pane.SendUnit;
            Index = 0;
            Refresh();
            Speech.Say(Speech.Join(PaneName(), Current != null ? Current.Text() : ""));
        }

        private static List<Scene> SendCandidates(Unit u)
        {
            return GameInfo.Scenes().Where(s => s.tag != null && !Priv.Value(s.tag, "hidden", false) && !GameInfo.Unreachable(s) && GameInfo.CanReach(u, s)
                    && (!GameInfo.BigFire(s) || GameInfo.HasWater(u)))
                // The incident it is already on comes last: sending it there again does nothing.
                .OrderBy(s => GameInfo.OnScene(u, s) ? 1 : 0).ThenBy(s => GameInfo.Meters(u.transform.position, s.transform.position)).ToList();
        }

        private void BuildSendUnit(List<Item> items)
        {
            var u = unitFor;
            if (u == null) return;
            foreach (var sc in Stable(sendOrder, SendCandidates(u)))
            {
                var s = sc;
                items.Add(new Item(s, () => Speech.Join(GameInfo.SceneLine(s), GameInfo.AtScene(u) == s ? "it is there now"
                    : GameInfo.OnScene(u, s) ? "it is on its way there" : GameInfo.Distance(u.transform.position, s.transform.position)), () => Dispatch(u, s)));
            }
            if (items.Count == 0) items.Add(new Item("none", () => "No incidents to send it to."));
        }

        // ---------------- moving a unit ----------------

        private void OpenMove(Unit u)
        {
            if (u == null) return;
            unitFor = u;
            places = Destinations.For(u);
            placesAt = Time.realtimeSinceStartup;
            moveOrder = places.Select(p => p.Key).ToList();
            if (!IsSubmenu) returnPane = pane;
            pane = Pane.Move;
            Items.Clear();
            Index = 0;
            Refresh();
            string cant = GameInfo.CantGo(u);
            Speech.Say(Speech.Join(cant.Length > 0 ? Speech.EndSentence(GameInfo.UnitName(u) + " " + cant) : "", Speech.EndSentence(PaneName()), Current != null ? Current.Text() : ""));
        }

        private void BuildMove(List<Item> items)
        {
            var u = unitFor;
            if (u == null) return;
            // The places do not change under the player; search sectors are cleared one by one, so look again now and then.
            if (Time.realtimeSinceStartup - placesAt > 2f) { places = Destinations.For(u); placesAt = Time.realtimeSinceStartup; }
            foreach (var d in places.OrderBy(p => { int i = moveOrder.IndexOf(p.Key); return i < 0 ? int.MaxValue : i; }).ToList())
            {
                var dest = d;
                items.Add(new Item(dest.Key, () => Destinations.Text(dest, u), () => MoveUnit(u, dest)));
            }
            if (items.Count == 0) items.Add(new Item("none", () => "No places to move it to."));
        }

        private void MoveUnit(Unit u, Destinations.Dest d)
        {
            if (!CanGo(u)) return;
            string name = d.Key.StartsWith("district") ? d.Name : "the " + char.ToLowerInvariant(d.Name[0]) + d.Name.Substring(1);
            Speech.Say(GameInfo.UnitName(u) + " moving to " + name + LeavingWords(u) + PauseWords() + ".");
            Destinations.Go(u, d);
            BackFromSubmenu();
        }

        /// <summary>
        /// Back to the pane the list was opened from, on the incident or unit it was for. A
        /// unit sent from a report closes the report, unless a call is going on in it.
        /// </summary>
        private void BackFromSubmenu(bool sent = false)
        {
            var to = returnPane;
            if (to == Pane.Report && sent && Shown() != null && Calls.Live() == null)
            {
                GameInfo.Gm.incidentInfo.ScrollOut();
                lastShown = null;
                to = Pane.Incidents;
            }
            if (to == Pane.Report && Shown() == null) to = Pane.Incidents;
            object focus = to == Pane.Incidents ? (object)dispatchFor : to == Pane.Units ? unitFor : to == Pane.Report && !sent && pane == Pane.Dispatch ? "send" : null;
            pane = to;
            Items.Clear();
            Index = 0;
            Refresh();
            if (focus != null)
            {
                int i = Items.FindIndex(x => Equals(x.Key, focus));
                if (i >= 0) Index = i;
            }
        }

        // ---------------- report ----------------

        private void OpenScene(Scene s)
        {
            if (s == null || s.Ended) { Speech.Say("That incident is over."); return; }
            s.OnClick();
            lastShown = null; // Tick announces it
        }

        private void OpenCall(com.jutsugames.operator112.gamelogic.incidents.Incident i)
        {
            var caller = i.scenesToSpawn.FirstOrDefault(x => x.isCallerScene);
            if (caller == null) { Speech.Say(GameInfo.CallLine(i)); return; }
            GameInfo.Gm.incidentInfo.ShowUnspawnedCallInfo(caller);
            lastShown = null;
        }

        private void CloseReport()
        {
            var info = GameInfo.Gm.incidentInfo;
            if (Calls.Live() != null) { Speech.Say("The call is still going."); return; }
            info.ScrollOut();
            pane = Pane.Incidents;
            Items.Clear();
            Index = 0;
            Refresh();
            lastShown = Shown();
            Speech.Say(Speech.Join("Report closed. Incidents", Current != null ? Current.Text() : ""));
        }

        private string SceneDetail(Scene s)
        {
            string needs = NeedsWords(s);
            return Speech.Join(Speech.EndSentence(GameInfo.SceneLine(s)), Speech.EndSentence(s.Description), needs.Length > 0 ? Speech.EndSentence(char.ToUpper(needs[0]) + needs.Substring(1)) : "");
        }

        // ---------------- actions ----------------

        private void Answer()
        {
            if (Calls.Answer()) Speech.Say("Answering.");
            else Speech.Say("No call is ringing.");
        }

        private void TogglePause()
        {
            bool was = TimeController.Paused;
            TimeController.TogglePause();
            if (TimeController.Paused == was)
                Speech.Say(GameInfo.CallHoldsTime() ? "The game can't be paused during a call."
                    : was ? "Could not resume."
                    : GameInfo.NoPause() ? "Pausing is off on this difficulty." : "Could not pause right now.");
            else if (TimeController.Paused) { pauseReminded = true; Speech.Say("Paused. Space resumes."); }
            else Speech.Say("Resumed, " + GameInfo.SpeedName() + ".");
        }

        private void ChangeSpeed(int dir)
        {
            var now = TimeController.Paused ? TimeController.TimeSpeeds.PAUSE : GameInfo.CurrentSpeed();
            int n = (int)now + dir;
            if (n < 1) n = 1;
            if (n > 4) n = 4;
            switch (n)
            {
                case 1: TimeController.SetTimeSpeed1(); break;
                case 2: TimeController.SetTimeSpeed2(); break;
                case 3: TimeController.SetTimeSpeed3(); break;
                case 4: TimeController.SetTimeSpeed4(); break;
            }
            // The game keeps normal speed while a call rings or is going.
            if (n > 1 && (int)GameInfo.CurrentSpeed() != n && GameInfo.CallHoldsTime()) Speech.Say(Speech.Join(GameInfo.SpeedName(), "the speed can't change during a call"));
            else Speech.Say(GameInfo.SpeedName());
        }

        private Support.Request supportCursor;

        /// <summary>B: the newest open support request, its report and its send-unit list. Again: the next older one.</summary>
        private void GoToSupport()
        {
            var open = Support.Open();
            if (open.Count == 0) { Speech.Say("No open support requests."); return; }
            int i = 0;
            if (pane == Pane.Dispatch && supportCursor != null && dispatchFor == supportCursor.Scene)
            {
                int at = open.IndexOf(supportCursor);
                if (at >= 0) i = (at + 1) % open.Count;
            }
            var req = open[i];
            supportCursor = req;
            var s = req.Scene;
            // A call keeps its window; the send-unit list works without the report showing.
            if (Calls.Live() == null && ShownScene() != s)
            {
                s.OnClick();
                lastShown = Shown();
            }
            string which = open.Count > 1 ? "Request " + (i + 1) + " of " + open.Count + "." : "";
            OpenDispatch(s, Speech.Join(which, Speech.EndSentence(Support.Short(req))));
            if (pane == Pane.Dispatch && Shown() != null) returnPane = Pane.Report;
        }

        /// <summary>The unit a key press is about: the one in focus, or the one whose orders are open.</summary>
        private Unit ContextUnit()
        {
            if (Current != null && Current.Key is Unit) return (Unit)Current.Key;
            return pane == Pane.UnitMenu || pane == Pane.SendUnit || pane == Pane.Move ? unitFor : null;
        }

        private Scene ContextScene()
        {
            if (pane == Pane.Dispatch && dispatchFor != null) return dispatchFor;
            if (pane == Pane.Incidents && Current != null && Current.Key is Scene) return (Scene)Current.Key;
            if (pane == Pane.SendUnit && Current != null && Current.Key is Scene) return (Scene)Current.Key;
            return ShownScene();
        }

        private void SwitchPane(int dir)
        {
            var from = IsSubmenu ? returnPane : pane;
            // Tabbing away from a report closes it, as Escape does; left open it stayed a tab and
            // came back on every trip through the lists. A call keeps its report.
            bool closing = from == Pane.Report && Shown() != null && Calls.Live() == null;
            var order = new List<Pane> { Pane.Incidents, Pane.Units };
            if (Shown() != null) order.Add(Pane.Report);
            order.Add(Pane.Radio);
            int i = order.IndexOf(from);
            if (i < 0) i = 0;
            if (closing)
            {
                // Still to the report's neighbours: Tab to the radio log, Shift Tab to units.
                GameInfo.Gm.incidentInfo.ScrollOut();
                lastShown = Shown();
                order.RemoveAt(i);
                if (dir > 0) i--;
            }
            pane = order[(i + dir + order.Count) % order.Count];
            Items.Clear();
            Index = 0;
            Refresh();
            Speech.Say(Speech.Join(PaneName(), Current != null ? Current.Text() : ""));
        }

        private string Status()
        {
            string time = TimeController.DutyTime > 0f
                ? (TimeController.DutyTimeLeft > 0f ? GameInfo.Clock(TimeController.DutyTimeLeft) + " left in the duty" : "Duty time is up, the duty ends when the open incidents are done")
                : "";
            int scenes = GameInfo.Scenes().Count, asks = Support.Open().Count;
            int free = GameInfo.Units().Count(u => GameInfo.Usable(u) && GameInfo.Free(u));
            return Speech.Join(time, GameInfo.SpeedName(),
                scenes + (scenes == 1 ? " open incident" : " open incidents"),
                asks > 0 ? asks + (asks == 1 ? " support request" : " support requests") : "",
                free + (free == 1 ? " unit free" : " units free"),
                TopBar());
        }

        /// <summary>The clock, money and reputation as the top bar shows them.</summary>
        private static string TopBar()
        {
            var parts = new List<string>();
            var ld = GameInfo.Gm != null ? GameInfo.Gm.levelData : null;
            // The duty clock, as the game's TimeLeftDisplayer draws it: 12 game hours across the duty.
            // (DateTimePanel's hour stays at the duty's start time.)
            try
            {
                if (ld != null)
                {
                    float since = com.jutsugames.operator112.gamelogic.TimeController.TimeSinceDutyStart, len = com.jutsugames.operator112.gamelogic.TimeController.DutyTime;
                    var t = com.jutsugames.operator112.gamelogic.DutyDateUtil.GetDutyStartTime(ld.dutyNumber, ld);
                    if (len > 0f) t = t.AddHours(12f * Mathf.Clamp01(since / len));
                    parts.Add(com.jutsugames.operator112.gamelogic.DutyDateUtil.FormatTime(t));
                }
            }
            catch (Exception e) { Log.Error("TopBar clock", e); }
            if (ld != null) parts.Add("money " + ld.Money);
            var rep = UnityEngine.Object.FindObjectOfType<com.jutsugames.operator112.UI.ingame.ReputationLayerList>();
            if (rep != null && rep.transform.parent != null) parts.Add(Speech.Uncap(Ui.Text(Named(rep.transform.parent, "ReputationText"))));
            return Speech.Join(parts.ToArray());
        }

        private static TMPro.TMP_Text Named(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<TMPro.TMP_Text>(false))
                if (t.name == name) return t;
            return null;
        }

        protected override void ActivateCurrent()
        {
            bool option = Current != null && Current.Key is OptionKey;
            base.ActivateCurrent();
            if (option) CancelSettle();
        }

        protected override bool HandleKeys()
        {
            if (Keys.Take(KeyCode.Tab)) { SwitchPane(1); return true; }
            if (Keys.Take(KeyCode.Tab, Mod.Shift)) { SwitchPane(-1); return true; }

            if (Keys.Take(KeyCode.Space))
            {
                if (Calls.Ringing()) Answer();
                else TogglePause();
                return true;
            }
            if (Keys.Take(KeyCode.P)) { TogglePause(); return true; }
            if (Keys.Take(KeyCode.Z)) { ChangeSpeed(-1); return true; }
            if (Keys.Take(KeyCode.X)) { ChangeSpeed(1); return true; }

            int digit = Keys.Digit();
            if (digit > 0 && digit < 10)
            {
                if (Calls.Live() != null) { Calls.Choose(digit); return true; }
                if (IsSubmenu) { MoveTo(digit - 1); ActivateCurrent(); return true; }
                Speech.Say("No call in progress.");
                return true;
            }

            // With nothing open, Escape is left to the game: it brings up the game menu.
            if (Keys.Pressed(KeyCode.Escape) && (IsSubmenu || Shown() != null))
            {
                Keys.Take(KeyCode.Escape);
                if (IsSubmenu)
                {
                    BackFromSubmenu();
                    Speech.Say(Speech.Join("Cancelled", PaneName(), Current != null ? Current.Text() : ""));
                }
                else CloseReport();
                return true;
            }

            if (pane == Pane.Units && Current != null && Current.Key is Unit && Keys.Take(KeyCode.D))
            {
                OpenSendUnit((Unit)Current.Key);
                return true;
            }
            if (Keys.Take(KeyCode.D))
            {
                var s = ContextScene();
                if (s == null) Speech.Say("Open an incident first.");
                else OpenDispatch(s);
                return true;
            }
            if (Keys.Take(KeyCode.M))
            {
                var u = ContextUnit();
                if (u == null) Speech.Say("Choose a unit first.");
                else OpenMove(u);
                return true;
            }
            if (Keys.Take(KeyCode.B)) { GoToSupport(); return true; }
            if (Keys.Take(KeyCode.B, Mod.Shift))
            {
                var open = Support.Open();
                Speech.Say(open.Count > 0 ? Support.Describe(open[0]) : "No open support requests.");
                return true;
            }
            if (Keys.Take(KeyCode.N))
            {
                var unseen = GameInfo.Unseen();
                if (unseen.Count == 0) Speech.Say("No new incidents.");
                else OpenScene(unseen[unseen.Count - 1]);
                return true;
            }
            if (Keys.Take(KeyCode.T)) { Speech.Say(Status()); return true; }
            if (Keys.Take(KeyCode.R)) { Speech.Say(GameHooks.LastCallerLine.Length > 0 ? GameHooks.LastCallerLine : "No caller yet."); return true; }
            if (Keys.Take(KeyCode.R, Mod.Shift))
            {
                string t = Calls.Transcript();
                Speech.Say(t.Length > 0 ? t : "No call open.");
                return true;
            }
            if (Keys.Take(KeyCode.O))
            {
                string s = Calls.OptionsText();
                Speech.Say(s.Length > 0 ? s : Calls.Live() != null ? "No options right now; the caller is talking." : "No call in progress.");
                return true;
            }
            if (Keys.Take(KeyCode.L))
            {
                var c = Calls.Live();
                Speech.Say(c != null ? Calls.LocationState(c) : "No call in progress.");
                return true;
            }
            if (Keys.Take(KeyCode.V, Mod.Ctrl)) { Speech.Say(Settings.Toggle(Settings.ReadVoicedLines, "Reading recorded lines")); return true; }
            if (Keys.Take(KeyCode.M, Mod.Ctrl)) { Speech.Say(Settings.Toggle(Settings.RadioMessages, "Radio messages")); return true; }
            if (Keys.Take(KeyCode.N, Mod.Ctrl)) { Speech.Say(Settings.Toggle(Settings.SceneEvents, "Incident announcements")); return true; }
            return base.HandleKeys();
        }
    }
}
