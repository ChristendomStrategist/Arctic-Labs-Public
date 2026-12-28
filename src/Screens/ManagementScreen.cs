using System;
using System.Collections.Generic;
using System.Linq;
using Call911.GameLogic;
using Call911.Managers;
using UnityEngine;
using UnityEngine.UI;

namespace AccessibleOperator
{
    /// <summary>
    /// Between shifts: teams, staff, vehicles, equipment and the shops, as
    /// lists switched with Tab. Assigning, buying and selling replay the
    /// game's drag-and-drop, so prices and confirmations are the game's.
    /// </summary>
    internal class ManagementScreen : Screen, IHelp
    {
        private enum Sec { Overview, Teams, Staff, Vehicles, Equipment, Recruits, VehicleShop, EquipmentShop, Choose }
        private static readonly Sec[] Order = { Sec.Overview, Sec.Teams, Sec.Staff, Sec.Vehicles, Sec.Equipment, Sec.Recruits, Sec.VehicleShop, Sec.EquipmentShop };

        private Sec sec = Sec.Overview;
        private Sec returnTo = Sec.Overview;
        private string chooseTitle = "";
        private List<Item> chooseItems = new List<Item>();

        public override string Id { get { return "management"; } }
        private static ManagmentManager M { get { return ManagmentManager.instance; } }

        public override bool IsActive()
        {
            var m = M;
            var g = GameInfo.Gm;
            return m != null && m.gameObject.activeInHierarchy && g != null && !g.dutyMode && !g.deploymentMode
                && (g.dutySummary == null || !g.dutySummary.gameObject.activeInHierarchy);
        }

        public override string Title() { return Speech.Join("Management", SecName()); }

        public string Help()
        {
            return "Tab and Shift Tab switch between overview, teams, staff, vehicles, equipment, recruits and the shops. "
                + "Up and Down move, Enter opens the actions for an item, Escape goes back; in the overview it asks whether to quit to the main menu. I reads details. "
                + "To build a team: give it a vehicle first, then staff of the same service, then equipment.";
        }

        private string SecName()
        {
            switch (sec)
            {
                case Sec.Overview: return "Overview";
                case Sec.Teams: return "Teams";
                case Sec.Staff: return "Unassigned staff";
                case Sec.Vehicles: return "Unassigned vehicles";
                case Sec.Equipment: return "Unassigned equipment";
                case Sec.Recruits: return "Recruits for hire";
                case Sec.VehicleShop: return "Vehicle shop";
                case Sec.EquipmentShop: return "Equipment shop";
                case Sec.Choose: return chooseTitle;
            }
            return "";
        }

        private float leftAt = -1000f;
        private bool leftUnderneath;

        public override void Leave()
        {
            // A popup, loader or summary over the management screen: it is still there underneath.
            leftAt = Time.realtimeSinceStartup;
            leftUnderneath = M != null && M.gameObject.activeInHierarchy;
        }

        public override void Enter()
        {
            var g = GameInfo.Gm;
            bool resume = leftUnderneath && Time.realtimeSinceStartup - leftAt < 300f
                && g != null && !g.dutyMode && !g.deploymentMode;
            leftUnderneath = false;
            if (!resume)
            {
                // A new visit (after a duty, from the menu): start at the overview.
                sec = Sec.Overview;
                pending = null;
                base.Enter();
                return;
            }
            // Back from a box over this screen (a hire, a sale, a warning): stay where the player was.
            // A choice list may name what the box just sold or dismissed: go back to the list it came from.
            if (pending == null && sec == Sec.Choose) Back();
            Refresh();
            if (pending != null)
            {
                // The box was the game's confirmation; the check says how it went and where we are.
                pending.CheckAt = Time.realtimeSinceStartup + 0.3f;
                return;
            }
            Speech.Say(Speech.Join(Title(), Current != null ? Current.Text() : ""));
        }

        protected override void Build(List<Item> items)
        {
            switch (sec)
            {
                case Sec.Overview: BuildOverview(items); break;
                case Sec.Teams: BuildTeams(items); break;
                case Sec.Staff: BuildTags(items, M.PolicemanGrid, StaffActions); break;
                case Sec.Vehicles: BuildTags(items, M.VehiclesGrid, VehicleActions); break;
                case Sec.Equipment: BuildTags(items, M.EquipmentGrid, EquipmentActions); break;
                case Sec.Recruits: BuildTags(items, M.PolicemanShop, RecruitActions); break;
                case Sec.VehicleShop: BuildTags(items, M.VehicleShop, ShopActions); break;
                case Sec.EquipmentShop: BuildTags(items, M.EquipmentShop, ShopActions); break;
                case Sec.Choose: items.AddRange(chooseItems); break;
            }
            if (items.Count == 0) items.Add(new Item("empty", () => "Empty."));
        }

        // ---------------- overview ----------------

        private void BuildOverview(List<Item> items)
        {
            var m = M;
            var g = GameInfo.Gm;
            items.Add(new Item("title", () => Speech.Join(Ui.Text(m.cityName), "cash " + g.levelData.cash)));
            var gui = ManagementGUI.instance;
            if (gui != null)
            {
                // The deployment button's click is wired outside onClick; call the game's own entry point.
                if (gui.startDeployment != null && gui.startDeployment.gameObject.activeInHierarchy)
                    items.Add(new Item(gui.startDeployment, () => "Start deployment", () => g.startDeployment()));
                if (gui.statistics != null && gui.statistics.gameObject.activeInHierarchy)
                    items.Add(UiItems.ForSelectable(gui.statistics));
                if (gui.answerCalls != null && gui.answerCalls.gameObject.activeInHierarchy)
                    items.Add(UiItems.ForSelectable(gui.answerCalls));
            }
            // Everything else on the management canvas that is not one of the lists.
            var skip = new List<Transform> { m.SquadsGrid, m.AllResources, m.AllShopsPanel, m.VehiclesGrid, m.EquipmentGrid, m.PolicemanGrid, m.VehicleShop, m.EquipmentShop, m.PolicemanShop };
            var have = new HashSet<object>(items.Select(i => i.Key));
            var rest = new List<Item>();
            // Also skipped: the Staff/Vehicles/Equipment buttons of both columns and New team
            // (each is its own section here) and the colour filter of the teams list.
            UiItems.Collect(m.Canvas.gameObject, rest, false, go => skip.Any(s => s != null && go.transform.IsChildOf(s)) || InSkippedPanel(go.transform));
            foreach (var it in rest) if (!have.Contains(it.Key)) items.Add(it);
        }

        private static readonly string[] SkippedPanels = { "ResourcesButtons", "ResourcesButtons (1)", "FilterPanel", "CreateTeamButton" };

        private static bool InSkippedPanel(Transform t)
        {
            for (; t != null; t = t.parent)
                if (System.Array.IndexOf(SkippedPanels, t.name) >= 0) return true;
            return false;
        }

        // ---------------- teams ----------------

        private static List<SquadPanel> Squads()
        {
            return M.SquadsGrid.GetComponentsInChildren<SquadPanel>(true).Where(s => s.policeSquad != null).ToList();
        }

        private static List<PolicemanPanel> Seats(SquadPanel sp)
        {
            return sp.policemanLabels.GetComponentsInChildren<PolicemanPanel>(true).ToList();
        }

        private static DragableTag VehicleTag(SquadPanel sp)
        {
            var slot = sp.GetComponentInChildren<SlotVehicleSquad>(true);
            if (slot == null) return null;
            return slot.GetComponentInChildren<DragableTag>(true);
        }

        private static string TypeWord(string type) { return GameInfo.UnitTypeName(type); }

        private static string MemberName(TeamMember t)
        {
            if (t == null) return "";
            string s = Speech.Clean(t.appearance.name) + ", " + TypeWord(t.type) + ", rank " + t.appearance.rank;
            if (t.fighter != null && t.fighter.healthPoints < 100f) s += ", injured " + Mathf.RoundToInt(t.fighter.healthPoints) + " health";
            return s;
        }

        private static string NameOf(TeamMember t) { return t != null && t.appearance != null ? Speech.Clean(t.appearance.name) : "Staff member"; }

        /// <summary>
        /// The game will not move staff below full health: their tag refuses to be
        /// dragged until they recover, a set amount per duty spent unassigned.
        /// </summary>
        private static string InjuryText(TeamMember t)
        {
            if (t == null || t.fighter == null || t.fighter.healthPoints >= 100f) return "";
            float hp = t.fighter.healthPoints;
            int duties = Mathf.CeilToInt((100f - hp) / Mathf.Max(1, TeamMember.hpRecoveryPerDuty));
            return "injured, health " + Mathf.RoundToInt(hp) + ", fit again after " + (duties == 1 ? "1 more duty" : duties + " more duties");
        }

        private static bool IsInjured(DragableTag t)
        {
            var tm = t.gameLogicObject as TeamMember;
            return tm != null && tm.fighter != null && tm.fighter.healthPoints < 100f;
        }

        /// <summary>
        /// Why the game would refuse to start a deployment with this team, by its
        /// own rules (validateTeams). Its red warning on the team label is only
        /// set when deployment is tried and stays until the next try, so it is
        /// not read: "You do not have any team member!" stayed after the seats were filled.
        /// </summary>
        private static string TeamProblem(PoliceSquad sq)
        {
            try
            {
                if (sq.members.Count == 0 && sq.vehicles.Count == 0) return "empty team";
                if (sq.members.Count == 0) return "no crew";
                if (sq.vehicles.Count == 0) return "no vehicle";
                if (sq.members.Count > sq.getMaxPolicemen()) return "too many crew for the vehicle";
                if (!M.validateTypeMember(sq)) return "crew of the wrong service";
            }
            catch (Exception e) { Log.Error("team problem", e); }
            return "";
        }

        /// <summary>For the game's "You have some invalid teams!" box: which ones, and why.</summary>
        public static string InvalidTeamsText()
        {
            if (M == null) return "";
            var bad = new List<string>();
            foreach (var sp in Squads())
            {
                string p = TeamProblem(sp.policeSquad);
                if (p.Length > 0) bad.Add(Ui.Text(sp.unitNo) + ": " + p);
            }
            return bad.Count == 0 ? "" : string.Join("; ", bad.ToArray()) + ". Fill or delete these in the Teams list.";
        }

        private static string TeamText(SquadPanel sp)
        {
            var sq = sp.policeSquad;
            string veh = sq.vehicles.Count > 0 ? Speech.Clean(sq.vehicles[0].ofType.name) : "no vehicle";
            var seats = Seats(sp);
            int filled = seats.Count(s => s.policeman != null);
            string crew = sq.members.Count == 0 ? "no crew" : string.Join(", ", sq.members.Select(t => Speech.Clean(t.appearance.name)).ToArray());
            string seatText = sq.vehicles.Count > 0 ? filled + " of " + seats.Count + " seats" : "";
            string problem = TeamProblem(sq);
            // "no crew" is already said; the problem adds that deployment will refuse it.
            return Speech.Join(Ui.Text(sp.unitNo), veh, seatText, crew, problem.Length > 0 ? "invalid, " + problem : "");
        }

        private void BuildTeams(List<Item> items)
        {
            foreach (var sp in Squads())
            {
                var s = sp;
                items.Add(new Item(s, () => TeamText(s), () => OpenTeam(s)) { Detail = () => TeamDetail(s) });
            }
            var add = FindButtonCalling("addEmptySquadLabel");
            if (add != null) items.Add(new Item(add, () => "Add a new team", () => { Ui.Click(add); Speech.Say("Team added."); }));
        }

        private static string TeamDetail(SquadPanel sp)
        {
            var parts = new List<string> { TeamText(sp) };
            foreach (var seat in Seats(sp))
            {
                if (seat.policeman == null) { parts.Add("empty seat"); continue; }
                var t = seat.policeman;
                string eq = string.Join(", ", new[] { t.equipment1, t.equipment2 }.Where(e => e != null && e.ofTypeId != null)
                    .Select(e => Speech.Clean(e.getName())).ToArray());
                parts.Add(MemberName(t) + (eq.Length > 0 ? ", equipment " + eq : ", no equipment"));
            }
            return Speech.Join(parts.ToArray());
        }

        private void OpenTeam(SquadPanel sp, object focus = null, string intro = "")
        {
            var list = new List<Item>();
            var vt = VehicleTag(sp);
            var sq = sp.policeSquad;
            // The vehicle tag's own name is blank; the squad knows the vehicle type.
            Func<string> vehName = () => sq.vehicles.Count > 0 ? Speech.Clean(sq.vehicles[0].ofType.name) : Speech.Clean(vt.gameLogicObject.getName());
            if (vt != null)
                list.Add(new Item("veh", () => "Vehicle: " + vehName() + ". Enter to take it out of the team",
                    () => { Drag.Run(vt, null); Speech.Say("Vehicle returned to unassigned vehicles."); Back(); }));
            else
                list.Add(new Item("veh", () => "No vehicle. Enter to choose one", () => ChooseVehicleFor(sp)));
            int n = 0;
            foreach (var seat in Seats(sp))
            {
                var st = seat;
                n++;
                int no = n;
                if (st.policeman == null)
                    list.Add(new Item(st, () => "Seat " + no + ", empty. Enter to assign staff", () => ChooseStaffFor(sp, st)));
                else
                    list.Add(new Item(st, () => "Seat " + no + ", " + MemberName(st.policeman), () => OpenMember(sp, st)));
            }
            var del = sp.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.gameObject.activeInHierarchy && (b.name.ToLowerInvariant().Contains("delete") || b.name.ToLowerInvariant().Contains("remove")));
            if (del != null) list.Add(new Item(del, () => "Delete this team", () => { Ui.Click(del); Back(); }));
            Choose("Team " + Ui.Text(sp.unitNo), list, focus, intro);
        }

        // ---------------- checking that a drop took ----------------

        /// <summary>
        /// A drop the game refused is silent (an injured staff member's tag will
        /// not move, a recruit box can be cancelled), so each assignment is
        /// checked shortly after, and the result decides where focus goes.
        /// </summary>
        private class Pending
        {
            public Func<bool> Done;
            public Func<string> Ok, Fail;
            public Action<bool> After;
            public float CheckAt;
        }

        private Pending pending;

        private void Expect(Func<bool> done, Func<string> ok, Func<string> fail, Action<bool> after)
        {
            pending = new Pending { Done = done, Ok = ok, Fail = fail, After = after, CheckAt = Time.realtimeSinceStartup + 0.3f };
        }

        private void ResolvePending()
        {
            var p = pending;
            pending = null;
            // This says where focus lands; the vanished-item re-read would move it to the top.
            CancelSettle();
            bool ok = false;
            try { ok = p.Done(); } catch (Exception e) { Log.Error("pending check", e); }
            string msg = ok ? p.Ok() : p.Fail();
            if (p.After != null) p.After(ok);
            Speech.Say(Speech.Join(msg, chooseSpoken));
            chooseSpoken = "";
        }

        public override void Tick()
        {
            if (pending != null && Time.realtimeSinceStartup >= pending.CheckAt) ResolvePending();
            base.Tick();
        }

        private SquadPanel PanelOf(PoliceSquad sq) { return Squads().FirstOrDefault(s => s.policeSquad == sq); }

        /// <summary>
        /// After staff join a team: stay in the team on its next empty seat, or,
        /// when it is full, back on the team in the Teams list.
        /// </summary>
        private void ReturnToTeam(PoliceSquad sq, bool joined, object seatKey)
        {
            var sp = PanelOf(sq);
            if (sp == null) return;
            if (returnTo != Sec.Teams)
            {
                // Started from the Staff, Recruits or Vehicles list: back there, on the next row.
                if (joined && sec == Sec.Choose) { Back(); chooseSpoken = Current != null ? Current.Text() : ""; }
                return;
            }
            var empty = Seats(sp).FirstOrDefault(s => s.policeman == null);
            if (joined && empty == null)
            {
                if (sec == Sec.Choose) Back();
                int i = sec == Sec.Teams ? Items.FindIndex(x => Equals(x.Key, sp)) : -1;
                if (i >= 0) { Index = i; chooseSpoken = "Team full. " + Current.Text(); }
                else chooseSpoken = "Team full.";
                return;
            }
            OpenTeam(sp, joined ? (object)empty : seatKey, null, true);
        }

        /// <summary>Text Choose would have spoken, held so the check's result is said first.</summary>
        private string chooseSpoken = "";

        private void OpenTeam(SquadPanel sp, object focus, string intro, bool quiet)
        {
            quietChoose = quiet;
            OpenTeam(sp, focus, intro ?? "");
            quietChoose = false;
        }

        private bool quietChoose;

        /// <summary>Put a staff member (owned or recruit) in a seat, then check it took.</summary>
        private void JoinSeat(SquadPanel sp, PolicemanPanel seat, DragableTag t, bool hire)
        {
            var sq = sp.policeSquad;
            var tm = t.gameLogicObject as TeamMember;
            string name = NameOf(tm);
            string team = Ui.Text(sp.unitNo);
            if (!hire && IsInjured(t))
            {
                Speech.Say(name + " can't join a team yet: " + InjuryText(tm) + ".");
                return;
            }
            object seatKey = seat;
            Action act = () =>
            {
                Drag.Run(t, seat.memberSlot.gameObject);
                Expect(() => sq.members.Contains(tm),
                    () => name + (hire ? " hired into " : " joined ") + team + ".",
                    () => hire ? name + " not hired." : name + " did not join " + team + ".",
                    ok => ReturnToTeam(sq, ok, seatKey));
            };
            if (hire) ShowShop(M.PolicemanRec, act); else Expand(M.PolicemanPanel, act);
        }

        private void OpenMember(SquadPanel sp, PolicemanPanel seat)
        {
            var t = seat.policeman;
            var list = new List<Item>();
            var tag = seat.memberSlot != null ? seat.memberSlot.GetComponentInChildren<DragableTagPoliceman>(true) : null;
            list.Add(new Item("out", () => "Take " + Speech.Clean(t.appearance.name) + " out of the team", () =>
            {
                Drag.Run(tag, null);
                Speech.Say("Returned to unassigned staff.");
                Back();
            }));
            foreach (var slot in new[] { seat.equipSlot1, seat.equipSlot2 })
            {
                if (slot == null) continue;
                var sl = slot;
                var eqTag = sl.item != null ? sl.item.GetComponent<DragableTag>() : null;
                if (eqTag != null)
                    list.Add(new Item(sl, () => "Equipment " + Speech.Clean(eqTag.gameLogicObject.getName()) + ". Enter to take it off",
                        () => { Drag.Run(eqTag, null); Speech.Say("Equipment returned."); Back(); }));
                else
                    list.Add(new Item(sl, () => "Empty equipment slot. Enter to equip", () => ChooseEquipmentFor(sl, t)));
            }
            Choose(Speech.Clean(t.appearance.name), list);
        }

        private void ChooseVehicleFor(SquadPanel sp)
        {
            var target = sp.GetComponentInChildren<SlotVehicleSquad>(true);
            if (target == null) { Speech.Say("This team has no vehicle slot."); return; }
            var list = new List<Item>();
            foreach (var tag in Tags(M.VehiclesGrid))
            {
                var t = tag;
                list.Add(new Item(t, () => Speech.Join("Owned", RowText(t)), () => Expand(M.VehiclePanel, () => { Drag.Run(t, target.gameObject); ExpectVehicle(sp, false); })));
            }
            foreach (var tag in Tags(M.VehicleShop))
            {
                var t = tag;
                list.Add(new Item(t, () => Speech.Join("Buy", RowText(t)), () => ShowShop(M.ShopPanel, () => { Drag.Run(t, target.gameObject); ExpectVehicle(sp, true); })));
            }
            Choose("Vehicle for team " + Ui.Text(sp.unitNo), list);
        }

        private void ExpectEquipped(PolicemanEquipSlot slot, TeamMember who)
        {
            string name = NameOf(who);
            Expect(() => slot != null && slot.item != null,
                () => name + " equipped.",
                () => name + " not equipped. Some equipment is for one service only; I on the item reads its description.",
                null);
        }

        /// <summary>A vehicle dropped on a team: say whether it took, then go to its first empty seat.</summary>
        private void ExpectVehicle(SquadPanel sp, bool bought)
        {
            var sq = sp.policeSquad;
            string team = Ui.Text(sp.unitNo);
            Expect(() => sq.vehicles.Count > 0,
                () => "Vehicle " + (bought ? "bought for " : "given to ") + team + ".",
                () => bought ? "Vehicle not bought." : "The vehicle was not given to " + team + ".",
                ok => { if (ok) ReturnToTeam(sq, true, null); });
        }

        private void ChooseStaffFor(SquadPanel sp, PolicemanPanel seat)
        {
            var sq = sp.policeSquad;
            string need = sq.vehicles.Count > 0 ? sq.vehicles[0].ofType.type : null;
            // Right service first, own staff before recruits; then the wrong service; injured
            // staff last, since the game will not move them until they recover.
            var rows = new List<KeyValuePair<int, Item>>();
            foreach (var tag in Tags(M.PolicemanGrid))
            {
                var t = tag;
                var tm = t.gameLogicObject as TeamMember;
                bool hurt = IsInjured(t);
                int rank = hurt ? 4 : Matches(t, need) ? 0 : 2;
                rows.Add(new KeyValuePair<int, Item>(rank, new Item(t,
                    () => Speech.Join(hurt ? InjuryText(tm) + ", can't join yet" : "", Matches(t, need) ? "" : "wrong service", RowText(t)),
                    () => JoinSeat(sp, seat, t, false))));
            }
            foreach (var tag in Tags(M.PolicemanShop))
            {
                var t = tag;
                rows.Add(new KeyValuePair<int, Item>(Matches(t, need) ? 1 : 3, new Item(t,
                    () => Speech.Join("Hire", Matches(t, need) ? "" : "wrong service", RowText(t)),
                    () => JoinSeat(sp, seat, t, true))));
            }
            var list = rows.OrderBy(r => r.Key).Select(r => r.Value).ToList();
            Choose("Staff for team " + Ui.Text(sp.unitNo) + (need != null ? ", needs " + TypeWord(need) : ""), list);
        }

        private static bool Matches(DragableTag t, string type)
        {
            var tm = t.gameLogicObject as TeamMember;
            return type == null || tm == null || tm.type == type;
        }

        private void ChooseEquipmentFor(PolicemanEquipSlot slot, TeamMember who)
        {
            var list = new List<Item>();
            foreach (var tag in Tags(M.EquipmentGrid))
            {
                var t = tag;
                list.Add(new Item(t, () => Speech.Join("Owned", RowText(t)), () => Expand(M.EquipmentPanel, () => { Drag.Run(t, slot.gameObject); ExpectEquipped(slot, who); })));
            }
            foreach (var tag in Tags(M.EquipmentShop))
            {
                var t = tag;
                list.Add(new Item(t, () => Speech.Join("Buy", RowText(t)), () => ShowShop(M.EquipmentShopPanel, () => { Drag.Run(t, slot.gameObject); ExpectEquipped(slot, who); })));
            }
            Choose("Equipment for " + Speech.Clean(who.appearance.name), list);
        }

        // ---------------- resource and shop rows ----------------

        private static List<DragableTag> Tags(Transform container)
        {
            if (container == null) return new List<DragableTag>();
            return container.GetComponentsInChildren<DragableTag>(true).Where(t => t.gameLogicObject != null).ToList();
        }

        /// <summary>The row the tag sits in: name, stats, price, count.</summary>
        private static string RowText(DragableTag t)
        {
            var row = t.tagLabel != null ? t.tagLabel.transform : FindRow(t.transform);
            string s = row != null ? TextsIncludingInactive(row) : "";
            if (s.Length == 0) s = Speech.Clean(t.gameLogicObject.getName());
            var slot = t.transform.parent != null ? t.transform.parent.GetComponent<Slot>() : null;
            if (slot != null && slot.counter != null && slot.counter.activeSelf) s += ", " + Speech.Clean(slot.counter.GetComponent<Text>().text).Replace("X", "") + " owned";
            return s;
        }

        private static Transform FindRow(Transform t)
        {
            // Shop rows: the tag is inside the row's slot.
            var p = t.parent;
            while (p != null && p.parent != null && p.parent != M.VehicleShop && p.parent != M.EquipmentShop && p.parent != M.PolicemanShop
                && p.parent != M.VehiclesGrid && p.parent != M.EquipmentGrid && p.parent != M.PolicemanGrid)
                p = p.parent;
            return p;
        }

        /// <summary>Row texts even while its panel is collapsed.</summary>
        private static string TextsIncludingInactive(Transform row)
        {
            var parts = new List<string>();
            foreach (var tx in row.GetComponentsInChildren<Text>(true))
            {
                if (!tx.enabled || !tx.gameObject.activeSelf) continue;
                string c = Speech.Clean(tx.text);
                if (c.StartsWith("Lorem ipsum")) continue; // the game's unfinished staff bios
                // The first text of a row is a name, written in capitals ("QUINN ADAMS").
                if (parts.Count == 0 && tx.text.Trim() == tx.text.Trim().ToUpperInvariant()) c = Speech.TitleCase(c);
                if (c.Length > 0 && !parts.Contains(c)) parts.Add(c);
            }
            return string.Join(", ", parts.ToArray());
        }

        private delegate List<Item> RowActions(DragableTag t);

        private void BuildTags(List<Item> items, Transform container, RowActions actions)
        {
            foreach (var tag in Tags(container))
            {
                var t = tag;
                items.Add(new Item(t, () => Speech.Join(InjuryText(t.gameLogicObject as TeamMember), RowText(t)), () => Choose(Speech.Clean(t.gameLogicObject.getName()), actions(t))));
            }
        }

        private List<Item> StaffActions(DragableTag t)
        {
            var l = new List<Item>();
            var tm = t.gameLogicObject as TeamMember;
            if (IsInjured(t))
            {
                // The game will not drag an injured member anywhere: no team, no dismissal.
                l.Add(new Item("injured", () => Speech.EndSentence(InjuryText(tm)) + " Until then they can't join a team or be dismissed."));
                return l;
            }
            foreach (var sp in Squads())
            {
                var s = sp;
                var seat = Seats(s).FirstOrDefault(x => x.policeman == null);
                if (seat == null) continue;
                string need = s.policeSquad.vehicles.Count > 0 ? s.policeSquad.vehicles[0].ofType.type : null;
                l.Add(new Item(s, () => Speech.Join("Put in team " + Ui.Text(s.unitNo), need != null && tm != null && need != tm.type ? "wrong service" : ""),
                    () => JoinSeat(s, seat, t, false)));
            }
            if (l.Count == 0) l.Add(new Item("noseat", () => "No team has a free seat. Give a team a vehicle first."));
            AddSell(l, t, M.PolicemanPanel, "Dismiss");
            return l;
        }

        private List<Item> VehicleActions(DragableTag t)
        {
            var l = new List<Item>();
            foreach (var sp in Squads().Where(s => s.policeSquad.vehicles.Count == 0))
            {
                var s = sp;
                var slot = s.GetComponentInChildren<SlotVehicleSquad>(true);
                if (slot == null) continue;
                l.Add(new Item(s, () => "Give to team " + Ui.Text(s.unitNo), () => Expand(M.VehiclePanel, () => { Drag.Run(t, slot.gameObject); ExpectVehicle(s, false); })));
            }
            if (l.Count == 0) l.Add(new Item("noteam", () => "Every team has a vehicle. Add a team in the Teams list."));
            AddSell(l, t, M.VehiclePanel, "Sell");
            return l;
        }

        private List<Item> EquipmentActions(DragableTag t)
        {
            var l = new List<Item>();
            foreach (var sp in Squads())
                foreach (var seat in Seats(sp).Where(x => x.policeman != null))
                    foreach (var slot in new[] { seat.equipSlot1, seat.equipSlot2 })
                    {
                        if (slot == null || slot.item != null) continue;
                        var sl = slot;
                        var who = seat.policeman;
                        l.Add(new Item(sl, () => "Give to " + MemberName(who), () => Expand(M.EquipmentPanel, () => { Drag.Run(t, sl.gameObject); ExpectEquipped(sl, who); })));
                        break;
                    }
            AddSell(l, t, M.EquipmentPanel, "Sell");
            return l;
        }

        private List<Item> RecruitActions(DragableTag t)
        {
            var l = new List<Item>();
            var res = Resources();
            if (res != null) l.Add(new Item("hire", () => "Hire into unassigned staff", () => ShowShop(M.PolicemanRec, () => Drag.Run(t, res))));
            foreach (var it in StaffActions(t).Where(i => i.Key is SquadPanel))
            {
                var sp = (SquadPanel)it.Key;
                var seat = Seats(sp).FirstOrDefault(x => x.policeman == null);
                if (seat == null) continue;
                l.Add(new Item(sp, () => "Hire into team " + Ui.Text(sp.unitNo), () => JoinSeat(sp, seat, t, true)));
            }
            return l;
        }

        private List<Item> ShopActions(DragableTag t)
        {
            var l = new List<Item>();
            var res = Resources();
            bool vehicle = t.gameLogicObject is PoliceVehicleType;
            if (res != null) l.Add(new Item("buy", () => "Buy", () => ShowShop(vehicle ? M.ShopPanel : M.EquipmentShopPanel, () => Drag.Run(t, res))));
            return l;
        }

        private void AddSell(List<Item> l, DragableTag t, GameObject panel, string verb)
        {
            var market = UnityEngine.Object.FindObjectOfType<Market>();
            if (market == null || !t.gameLogicObject.canSell()) return;
            l.Add(new Item("sell", () => verb, () => Expand(panel, () => Drag.Run(t, market.gameObject))));
        }

        private static GameObject Resources()
        {
            var r = UnityEngine.Object.FindObjectOfType<AllResources>();
            return r != null ? r.gameObject : null;
        }

        /// <summary>Open the resource panel holding the tag, then act once its tags are live.</summary>
        private void Expand(GameObject panel, Action act)
        {
            var bp = M.AllResources != null ? M.AllResources.GetComponent<ButtonsPostions>() : null;
            if (bp != null && panel != null) bp.expandPanel(panel);
            Later.Run(act, 2, "management action");
            Back();
        }

        /// <summary>Make a shop panel visible, then act.</summary>
        private void ShowShop(GameObject shopPanel, Action act)
        {
            if (shopPanel != null && !shopPanel.activeSelf) shopPanel.SetActive(true);
            Later.Run(act, 2, "shop action");
            Back();
        }

        private void Announce(string s) { Speech.Say(s); }

        private static Button FindButtonCalling(string method)
        {
            foreach (var b in M.Canvas.GetComponentsInChildren<Button>(false))
            {
                var ev = b.onClick;
                for (int i = 0; i < ev.GetPersistentEventCount(); i++)
                    if (ev.GetPersistentMethodName(i) == method) return b;
            }
            return null;
        }

        // ---------------- navigation ----------------

        /// <summary>The list item a choice list was opened from, so Back lands on it again.</summary>
        private object returnKey;

        private void Choose(string title, List<Item> list, object focus = null, string intro = "")
        {
            if (sec != Sec.Choose)
            {
                returnTo = sec;
                returnKey = Current != null ? Current.Key : null;
                returnIndex = Index;
            }
            chooseTitle = title;
            chooseItems = list;
            sec = Sec.Choose;
            Index = 0;
            Refresh();
            if (focus != null)
            {
                int i = Items.FindIndex(x => Equals(x.Key, focus));
                if (i >= 0) Index = i;
            }
            string say = Speech.Join(intro, title, Current != null ? Current.Text() : "nothing to choose");
            if (quietChoose) chooseSpoken = say; else Speech.Say(say);
        }

        private void Back()
        {
            if (sec != Sec.Choose) return;
            sec = returnTo;
            Index = 0;
            Refresh();
            // Back on the team (or row) the list was opened from, not the top of the list.
            if (returnKey != null)
            {
                int i = Items.FindIndex(x => Equals(x.Key, returnKey));
                // Gone (sold, dismissed): the row that took its place.
                Index = i >= 0 ? i : Math.Max(0, Math.Min(returnIndex, Items.Count - 1));
            }
        }

        private int returnIndex;

        private void Switch(int dir)
        {
            int i = Array.IndexOf(Order, sec == Sec.Choose ? returnTo : sec);
            sec = Order[(i + dir + Order.Length) % Order.Length];
            Index = 0;
            Refresh();
            Speech.Say(Speech.Join(SecName(), Current != null ? Current.Text() : ""));
        }

        protected override bool HandleKeys()
        {
            if (Keys.Take(KeyCode.Tab)) { Switch(1); return true; }
            if (Keys.Take(KeyCode.Tab, Mod.Shift)) { Switch(-1); return true; }
            bool esc = Keys.Take(KeyCode.Escape);
            if (esc || Keys.Take(KeyCode.Backspace))
            {
                if (sec == Sec.Choose) { Back(); Speech.Say(Speech.Join("Back", SecName(), Current != null ? Current.Text() : "")); }
                else if (sec != Sec.Overview)
                {
                    sec = Sec.Overview;
                    Index = 0;
                    Refresh();
                    Speech.Say(Speech.Join(SecName(), Current != null ? Current.Text() : ""));
                }
                // The game's own way back to the main menu: a quit prompt (Escape, which KeyGate keeps from it here).
                else if (esc) Priv.Call(GameInfo.Gm, "QuitManagement");
                else Speech.Say("Already at the overview. Escape quits to the main menu.");
                return true;
            }
            return base.HandleKeys();
        }
    }
}
