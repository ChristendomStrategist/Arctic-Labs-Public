using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using com.jutsugames.operator112.gamelogic;
using com.jutsugames.operator112.gamelogic.squads;
using com.jutsugames.operator112.gamelogic.teammembers;
using com.jutsugames.operator112.managers;
using com.jutsugames.operator112.UI.common;
using com.jutsugames.operator112.UI.management;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AccessibleOperatorII
{
    /// <summary>
    /// Between duties. Tab moves between the overview (status, start duty, the
    /// info panels), the units, the open info panel and the open shop. Enter on a
    /// unit lists what can be changed in it; choosing a vehicle, crew member or
    /// gear opens the game's shop for it.
    /// </summary>
    internal class ManagementScreen : Screen, IHelp
    {
        private enum Pane { Overview, Units, Info, Shop, UnitMenu, Move }

        private Pane pane = Pane.Overview;
        private Squad menuFor;
        private Squad shopFor;
        private TeamMember gearFor;
        private string shopBefore;
        private float deleteArmed = -10f;
        private bool buying;
        private string lastShopTitle = "";
        private string lastInfoTitle = "";

        public override string Id { get { return "management"; } }

        private static ManagementController Mc { get { return MonoBehaviourSingleton<ManagementController>.instance; } }

        private static Transform Layout
        {
            get
            {
                var mc = Mc;
                if (mc == null) return null;
                var c = mc.transform.Find("ManagementCanvas/LayoutV2");
                return c;
            }
        }

        public override bool IsActive()
        {
            var g = GameInfo.Gm;
            if (g == null || g.GameMode != GameMode.MANAGEMENT) return false;
            var l = Layout;
            return l != null && Ui.Visible(l.gameObject) && !Mc.ViewOnlny;
        }

        public override string Title() { return Speech.Join("Management", PaneName()); }

        public override void Enter()
        {
            ResetPending();
            KeyGate.Blocked = k => k != KeyCode.Escape;
            // Back from a tip or a confirmation: stay where we were if it is still there.
            bool keep = pane == Pane.Units
                || pane == Pane.Info && InfoPanel() != null
                || pane == Pane.Shop && ShopPanel() != null
                || (pane == Pane.UnitMenu || pane == Pane.Move) && menuFor != null && LevelDataHelper.Squads.Contains(menuFor);
            if (!keep) { pane = Pane.Overview; menuFor = null; Index = 0; }
            Refresh();
            if (pane == Pane.Shop) lastShopTitle = ShopTitle();
            if (pane == Pane.Info) lastInfoTitle = InfoTitle();
            Announce(true);
        }

        public override void Leave()
        {
            KeyGate.Blocked = k => false;
        }

        private string PaneName()
        {
            switch (pane)
            {
                case Pane.Overview: return "Overview";
                case Pane.Units: return "Units";
                case Pane.Info: return InfoTitle();
                case Pane.Shop: return ShopTitle();
                case Pane.UnitMenu: return menuFor != null ? SquadName(menuFor) : "Unit";
                case Pane.Move: return "Move " + (menuFor != null ? SquadName(menuFor) : "unit") + " to:";
            }
            return "";
        }

        // ---------------- game panels ----------------

        private static GameObject InfoPanel()
        {
            var l = Layout;
            var left = l != null ? l.Find("LeftPanel") : null;
            if (left == null) return null;
            foreach (Transform t in left)
                if (t.gameObject.activeInHierarchy && t.name != "SquadsPanel" && t.name != "CloseBtn" && t.GetComponent<Canvas>() != null)
                    return t.gameObject;
            return null;
        }

        private static GameObject ShopPanel()
        {
            var l = Layout;
            var right = l != null ? l.Find("RightPanel") : null;
            if (right == null) return null;
            var shops = right.Find("ShopsPanel");
            if (shops != null)
                foreach (Transform t in shops)
                    if (t.gameObject.activeInHierarchy && t.GetComponent<Canvas>() != null) return t.gameObject;
            foreach (Transform t in right)
                if (t.gameObject.activeInHierarchy && t.GetComponent<Canvas>() != null) return t.gameObject;
            return null;
        }

        private static string HeaderOf(GameObject panel)
        {
            if (panel == null) return "";
            var h = panel.transform.Find("PanelHeader/Title");
            if (h == null)
            {
                foreach (var t in panel.GetComponentsInChildren<Transform>(false))
                    if (t.name == "Title" && t.GetComponent<TMP_Text>() != null) { h = t; break; }
            }
            string s = h != null ? Ui.Text(h.GetComponent<TMP_Text>()) : "";
            if (s.Length == 0) s = Regex.Replace(panel.name.Replace("Panel", ""), "([a-z])([A-Z])", "$1 $2");
            return Speech.Cap(s);
        }

        private static string InfoTitle() { return HeaderOf(InfoPanel()); }
        private static string ShopTitle() { return HeaderOf(ShopPanel()); }

        private static Transform TopPanel()
        {
            var l = Layout;
            return l != null ? l.Find("TopPanel") : null;
        }

        // ---------------- build ----------------

        protected override void Build(List<Item> items)
        {
            switch (pane)
            {
                case Pane.Overview: BuildOverview(items); break;
                case Pane.Units: BuildUnits(items); break;
                case Pane.Info: BuildInfo(items); break;
                case Pane.Shop: BuildShop(items); break;
                case Pane.UnitMenu: BuildUnitMenu(items); break;
                case Pane.Move: BuildMove(items); break;
            }
        }

        private void BuildOverview(List<Item> items)
        {
            var mc = Mc;
            items.Add(new Item("status", Status));
            var start = mc.startDeploymentButton;
            if (start != null && start.gameObject.activeInHierarchy)
                items.Add(new Item(start, () => "Start duty" + (start.IsInteractable() ? "" : ", unavailable") + StartBlocker(), () => StartDuty()));
            var top = TopPanel();
            var buttons = top != null ? top.Find("Background/PanelButtons") : null;
            if (buttons != null)
            {
                foreach (var b in buttons.GetComponentsInChildren<PanelActivationButton>(false))
                {
                    var btn = b.GetComponent<Button>();
                    if (btn == null) continue;
                    var go = b.gameObject;
                    items.Add(new Item(b, () => PanelButtonLabel(go), () => OpenPanel(btn)));
                }
            }
            AddControllerButton(items, mc.newSquadButtonInteractable, "Add new unit", () => AfterShopOpen(null));
            AddControllerButton(items, mc.predefinedSquadsButtonInteractable, "Add predefined unit", () => AfterShopOpen(null));
            if (mc.addDistrictButton != null && mc.addDistrictButton.gameObject.activeInHierarchy)
                items.Add(new Item(mc.addDistrictButton, () => "Add district" + (mc.addDistrictButton.IsInteractable() ? "" : ", unavailable"), () => Click(mc.addDistrictButton)));
        }

        private static string PanelButtonLabel(GameObject go)
        {
            var text = go.transform.Find("Content/Text");
            string s = text != null ? Speech.Cap(Ui.Text(text.GetComponent<TMP_Text>())) : go.name;
            var alert = go.transform.Find("Content/Alert");
            if (alert != null && alert.gameObject.activeInHierarchy)
            {
                string n = Ui.Texts(alert.gameObject);
                s += n.Length > 0 ? ", " + n + " new" : ", new";
            }
            return s;
        }

        private static void AddControllerButton(List<Item> items, ButtonInteractableChange bic, string name, Action after)
        {
            if (bic == null || !bic.gameObject.activeInHierarchy) return;
            var b = bic.GetComponent<Button>();
            if (b == null) return;
            items.Add(new Item(b, () => name + (b.IsInteractable() ? "" : ", unavailable"), () =>
            {
                if (!b.IsInteractable()) { Speech.Say(name + " is unavailable."); return; }
                Ui.Click(b.gameObject);
                after();
            }));
        }

        private static string Status()
        {
            var ld = GameInfo.Gm != null ? GameInfo.Gm.levelData : null;
            var parts = new List<string>();
            parts.Add("Duty " + (LevelDataHelper.DutyNumber + 1));
            if (ld != null)
            {
                parts.Add("money " + ld.Money);
                parts.Add("career points " + ld.CareerPoints);
            }
            try { parts.Add("reputation " + Mathf.RoundToInt(LevelDataHelper.GetTotalReputation())); } catch { }
            int units = LevelDataHelper.Squads.Count(s => s.HasVehicle);
            parts.Add(units + (units == 1 ? " unit" : " units"));
            return Speech.Join(parts.ToArray());
        }

        private static string StartBlocker()
        {
            var ld = GameInfo.Gm != null ? GameInfo.Gm.levelData : null;
            try
            {
                if (ld != null && Mc.MustAddDistictValue(ld)) return ", add a district first";
            }
            catch { }
            return "";
        }

        private void StartDuty()
        {
            var b = Mc.startDeploymentButton;
            if (!b.IsInteractable()) { Speech.Say("Start duty is unavailable" + StartBlocker() + "."); return; }
            string invalid = InvalidUnits();
            Ui.Click(b.gameObject);
            if (invalid.Length > 0) Later.Run(() =>
            {
                if (IsActive()) Speech.Say("The duty did not start. " + invalid);
            }, 10, "start-duty");
        }

        private static string InvalidUnits()
        {
            var bad = new List<string>();
            foreach (var s in LevelDataHelper.Squads)
            {
                string why = Problem(s);
                if (why.Length > 0) bad.Add(SquadName(s) + ": " + why);
            }
            return bad.Count == 0 ? "" : string.Join(". ", bad.ToArray()) + ".";
        }

        private bool UnitsShown()
        {
            var p = Layout != null ? Layout.Find("LeftPanel/SquadsPanel") : null;
            return p != null && p.gameObject.activeInHierarchy;
        }

        private void OpenPanel(Button b)
        {
            Ui.Click(b.gameObject);
            bool squads = b.name == "Squads";
            Later.Run(() =>
            {
                SwitchTo(squads ? Pane.Units : InfoPanel() != null ? Pane.Info : Pane.Overview, true);
            }, 3, "open-panel");
        }

        // ---------------- units ----------------

        private static List<NewSquadLabel> Labels()
        {
            var l = Layout;
            var list = l != null ? l.Find("LeftPanel/SquadsPanel/SquadsUnitsPanel/SquadListPanel/SquadList") : null;
            if (list == null) return new List<NewSquadLabel>();
            return list.GetComponentsInChildren<NewSquadLabel>(false).Where(x => x.Element != null).ToList();
        }

        private static NewSquadLabel LabelFor(Squad s)
        {
            return Labels().FirstOrDefault(x => x.Element == s);
        }

        private void BuildUnits(List<Item> items)
        {
            if (!UnitsShown())
            {
                items.Add(new Item("closed", () => "The units panel is closed. Enter opens it.", () =>
                {
                    var b = Mc.squadsPanelButton;
                    if (b != null) Ui.Click(b.gameObject);
                }));
                return;
            }
            foreach (var label in Labels())
            {
                var s = label.Element;
                items.Add(new Item(s, () => SquadLine(s), () => OpenUnitMenu(s)) { Detail = () => SquadDetail(s) });
            }
            if (items.Count == 0) items.Add(new Item("none", () => "No units."));
            AddControllerButton(items, Mc.newSquadButtonInteractable, "Add new unit", () => AfterShopOpen(null));
            AddControllerButton(items, Mc.predefinedSquadsButtonInteractable, "Add predefined unit", () => AfterShopOpen(null));
        }

        public static string SquadName(Squad s)
        {
            string n = Speech.Clean(s.Name ?? "").Replace("​", "");
            return n.Length > 0 ? n : "Unnamed unit";
        }

        private static string VehicleName(VehicleInstance v)
        {
            if (v == null) return "";
            string id = v.ofTypeId;
            string n = GameInfo.L("text.names." + id);
            return Speech.Clean(n.Length > 0 && n != id ? n : id);
        }

        private static string MemberName(TeamMember m)
        {
            try { return Speech.Clean(m.appearance.FullName); } catch { return "someone"; }
        }

        private static string GearName(TeamMember m)
        {
            try
            {
                var g = m.equippedGear;
                if (g == null || g.GearType == null) return "";
                string n = GameInfo.L("text.names." + g.GearType.Id);
                return Speech.Clean(n.Length > 0 ? n : g.GearType.Name);
            }
            catch { return ""; }
        }

        /// <summary>Why the game would refuse to deploy this unit, or "".</summary>
        private static string Problem(Squad s)
        {
            if (!s.HasVehicle) return s.members.Count > 0 ? "no vehicle" : "";
            if (s.members.Count == 0) return "no crew";
            if (s.members.Any(m => m.injured)) return "injured crew";
            if (s.members.Any(m => m.type != s.Type && s.Type != ManagementObject.ObjectType.ARMY)) return "crew of another service";
            return "";
        }

        private static string SquadLine(Squad s)
        {
            var parts = new List<string> { SquadName(s), GameInfo.TypeName(s.Type) };
            if (s.HasVehicle) parts.Add(VehicleName(s.vehicle)); else parts.Add("no vehicle");
            int max = 0;
            try { max = s.HasVehicle ? s.MaxMemberCount : 0; } catch { }
            parts.Add(max > 0 ? s.members.Count + " of " + max + " crew" : s.members.Count + " crew");
            string p = Problem(s);
            if (p.Length > 0) parts.Add("invalid: " + p);
            var label = LabelFor(s);
            if (label != null && label.warningMessage != null && label.warningMessage.activeInHierarchy && label.warningText != null)
            {
                string w = Ui.Text(label.warningText);
                if (w.Length > 0) parts.Add(w);
            }
            string start = StartingPlace(s);
            if (start.Length > 0) parts.Add("starts in " + start);
            return Speech.Join(parts.ToArray());
        }

        private static string SquadDetail(Squad s)
        {
            var parts = new List<string> { SquadLine(s) };
            foreach (var m in s.members) parts.Add(MemberLine(m));
            return Speech.Join(parts.ToArray());
        }

        private static string MemberLine(TeamMember m)
        {
            var parts = new List<string> { MemberName(m) };
            string occ = Speech.Clean(m.OccupationName);
            if (occ.Length > 0) parts.Add(Speech.Uncap(occ).ToLowerInvariant());
            string g = GearName(m);
            parts.Add(g.Length > 0 ? "gear " + g : "no gear");
            if (m.injured) parts.Add("injured");
            if (m.sickness) parts.Add("sick");
            return Speech.Join(parts.ToArray());
        }

        // ---------------- where a unit starts the duty ----------------

        private Squad moveFor;
        private List<Destinations.Dest> places = new List<Destinations.Dest>();

        /// <summary>The district a unit waits in when the duty starts; the game only draws it on the map.</summary>
        private static string StartingPlace(Squad s)
        {
            try { return s.unit != null ? GameInfo.DistrictAt(s.unit.transform.position) : ""; }
            catch { return ""; }
        }

        private void OpenMove(Squad s)
        {
            if (s == null || s.unit == null) { Speech.Say("This unit is not on the map yet. It needs a vehicle and a crew."); return; }
            menuFor = moveFor = s;
            // The distances are from where it stands now; the list keeps its order while it is open.
            places = Destinations.For(s.unit);
            SwitchTo(Pane.Move, true);
        }

        private void BuildMove(List<Item> items)
        {
            var s = moveFor;
            if (s == null || s.unit == null) { items.Add(new Item("gone", () => "This unit is gone. Escape goes back.")); return; }
            foreach (var d in places)
            {
                var dest = d;
                items.Add(new Item(dest.Key, () => Destinations.Text(dest, s.unit), () =>
                {
                    Destinations.Go(s.unit, dest);
                    SwitchTo(Pane.Units, false);
                    Speech.Say(SquadName(s) + " will start the duty " + (dest.Poi == com.jutsugames.worldmaker.data.PoiType.NONE ? "in " + dest.Name : "at the " + char.ToLowerInvariant(dest.Name[0]) + dest.Name.Substring(1)) + ".");
                }) { Quiet = true });
            }
            if (items.Count == 0) items.Add(new Item("none", () => "No places to move it to."));
        }

        // ---------------- unit menu ----------------

        private void OpenUnitMenu(Squad s)
        {
            menuFor = s;
            SwitchTo(Pane.UnitMenu, true);
        }

        private void BuildUnitMenu(List<Item> items)
        {
            var s = menuFor;
            var label = s != null ? LabelFor(s) : null;
            if (s == null || label == null || !LevelDataHelper.Squads.Contains(s))
            {
                items.Add(new Item("gone", () => "This unit is gone. Escape goes back."));
                return;
            }
            items.Add(new Item("head", () => SquadLine(s)) { Detail = () => SquadDetail(s) });

            if (s.Type != ManagementObject.ObjectType.ARMY)
                items.Add(new Item("vehicle", () => s.HasVehicle ? "Vehicle: " + VehicleName(s.vehicle) + ". Enter to change" : "Choose a vehicle", () =>
                {
                    shopFor = s;
                    Mc.SelectVehicle(s);
                    AfterShopOpen(s);
                }));

            foreach (var tag in label.GetComponentsInChildren<TeamMemberTag>(false))
            {
                var t = tag;
                var m = t.Element;
                if (m == null) continue;
                items.Add(new Item(m, () => "Crew: " + MemberLine(m) + ". Enter to replace", () =>
                {
                    shopFor = s;
                    Mc.ReplaceMember(s, m, t.transform.GetSiblingIndex());
                    AfterShopOpen(s);
                }) { Detail = () => Speech.Join(MemberLine(m), TipText(t.gameObject)) });
                if (m.canUseGear && !(m is Dog))
                    items.Add(new Item("gear" + m.GetHashCode(), () => "Gear for " + MemberName(m) + ": " + (GearName(m).Length > 0 ? GearName(m) : "none") + ". Enter to change", () =>
                    {
                        t.EditGear();
                        AfterShopOpen(s);
                        gearFor = m;
                    }));
                items.Add(new Item("remove" + m.GetHashCode(), () => "Take " + MemberName(m) + " out of the unit", () =>
                {
                    Mc.Unassign(s, t);
                    Later.Run(() => Speech.Say(s.members.Contains(m) ? MemberName(m) + " is still in the unit." : MemberName(m) + " moved to the reserve."), 2, "unassign");
                }));
            }

            int max = 0;
            try { max = s.HasVehicle ? s.MaxMemberCount : 0; } catch { }
            if (s.HasVehicle && s.members.Count < max)
                items.Add(new Item("add", () => "Add crew, " + (max - s.members.Count) + (max - s.members.Count == 1 ? " seat free" : " seats free"), () =>
                {
                    shopFor = s;
                    Mc.SelectAddingMembers(s);
                    AfterShopOpen(s);
                }));

            if (s.unit != null)
                items.Add(new Item("place", () => "Starting place: " + (StartingPlace(s).Length > 0 ? StartingPlace(s) : "outside the districts") + ". Enter to move", () => OpenMove(s)) { Quiet = true });
            if (label.nameInput != null && label.nameInput.gameObject.activeInHierarchy)
                items.Add(new Item("rename", () => "Rename unit", () => TextEntry.Begin(label.nameInput)) { Quiet = true });
            var tog = label.usableByDispatchersToggle;
            if (tog != null && tog.gameObject.activeInHierarchy)
                items.Add(new Item(tog, () => "Usable by dispatchers: " + (tog.isOn ? "yes" : "no"), () =>
                {
                    tog.isOn = !tog.isOn;
                    Speech.Say("Usable by dispatchers: " + (tog.isOn ? "yes" : "no"));
                }) { Quiet = true });
            items.Add(new Item("delete", () => "Delete unit", () =>
            {
                if (Time.realtimeSinceStartup - deleteArmed > 3f)
                {
                    deleteArmed = Time.realtimeSinceStartup;
                    Speech.Say("Delete " + SquadName(s) + "? Its crew and vehicle go to the reserve. Press Enter again to delete.");
                    return;
                }
                deleteArmed = -10f;
                Priv.Call(label, "RemoveSquad");
                Later.Run(() =>
                {
                    if (!LevelDataHelper.Squads.Contains(s)) { Speech.Say(SquadName(s) + " deleted."); SwitchTo(Pane.Units, false); }
                }, 3, "delete-unit");
            }) { Quiet = true });
        }

        // ---------------- shop ----------------

        private void AfterShopOpen(Squad s)
        {
            shopFor = s;
            gearFor = null;
            Later.Run(() =>
            {
                if (ShopPanel() != null) SwitchTo(Pane.Shop, true);
                else Speech.Say("Nothing opened.");
            }, 3, "open-shop");
        }

        private void BuildShop(List<Item> items)
        {
            var panel = ShopPanel();
            if (panel == null) { items.Add(new Item("none", () => "No shop is open.")); return; }
            if (gearFor != null && panel.GetComponent<GearPanel>() != null)
                items.Add(new Item("for", () => "For " + MemberName(gearFor) + ", now " + (GearName(gearFor).Length > 0 ? GearName(gearFor) : "no gear")));
            else if (shopFor != null) items.Add(new Item("for", () => "For " + SquadLine(shopFor)));
            var predefined = panel.GetComponent<PredefinedSquadsPanel>();
            if (predefined != null) { BuildPredefined(predefined, items); return; }
            var sections = panel.transform.Find("ContentPanel/Sections");
            if (sections == null)
            {
                UiItems.Collect(panel, items, true);
                return;
            }
            foreach (Transform section in sections)
            {
                if (!section.gameObject.activeInHierarchy) continue;
                var grid = section.Find("Grid");
                if (grid == null) continue;
                var header = section.Find("Header");
                string h = header != null ? Speech.Cap(Ui.Text(header.GetComponent<TMP_Text>())) : section.name;
                int n = 0;
                foreach (Transform cell in grid)
                {
                    if (!cell.gameObject.activeInHierarchy) continue;
                    var c = cell;
                    string hh = h;
                    items.Add(new Item(c, () => CellText(c, hh), () => Buy(c)) { Quiet = true, Detail = () => Speech.Join(CellText(c, hh), TipText(c.gameObject)) });
                    n++;
                }
                if (n == 0) items.Add(new Item(section, () => h + ": empty"));
            }
            if (items.Count(x => !(x.Key is string)) == 0) items.Add(new Item("empty", () => "Nothing to choose here."));
        }

        // ---------------- predefined units ----------------

        /// <summary>Ready-made units: filters, sort order, then one line per unit; Enter buys, I tells its crew.</summary>
        private void BuildPredefined(PredefinedSquadsPanel panel, List<Item> items)
        {
            var filters = panel.GetComponentsInChildren<SquadFilterButton>(false);
            foreach (var f in filters)
            {
                var ff = f;
                items.Add(new Item(f, () => FilterText(ff, filters), () =>
                {
                    Ui.Click(ff.gameObject);
                    Later.Run(() => { Refresh(); Speech.Say(Speech.Join(FilterText(ff, filters), PredefinedCount(panel))); }, 3, "filter");
                }));
            }
            var order = panel.GetComponentInChildren<TMP_Dropdown>(false);
            if (order != null)
            {
                var it = UiItems.ForSelectable(order);
                Func<string> text = it.Label;
                it.Label = () => "Sort by, " + Speech.Clean(text != null ? text() : "").Replace("combo box, ", "");
                items.Add(it);
            }
            int n = 0;
            foreach (var l in panel.GetComponentsInChildren<PredefinedSquadLabel>(false))
            {
                var lab = l;
                var c = l.transform;
                items.Add(new Item(c, () => PredefinedText(lab), () => BuyPredefined(lab)) { Detail = () => PredefinedDetail(lab) });
                n++;
            }
            if (n == 0) items.Add(new Item("empty", () => "No ready-made units with this filter."));
        }

        private static string PredefinedCount(PredefinedSquadsPanel panel)
        {
            int n = panel.GetComponentsInChildren<PredefinedSquadLabel>(false).Length;
            return n == 1 ? "1 unit" : n + " units";
        }

        private static string FilterText(SquadFilterButton f, SquadFilterButton[] all)
        {
            string name;
            switch (f.name)
            {
                case "NoneFilter": name = "Show all"; break;
                case "PoliceFilter": name = "Show police"; break;
                case "MedicalFilter": name = "Show medical"; break;
                case "FireFilter": name = "Show fire"; break;
                default: name = Ui.Pretty(f.name); break;
            }
            Func<SquadFilterButton, bool> dot = x => x.transform.childCount > 0 && x.transform.GetChild(0).gameObject.activeSelf;
            // Every dot lit means no filter: only "Show all" is the chosen one then.
            bool allLit = all.All(dot);
            bool chosen = allLit ? f.name == "NoneFilter" : dot(f);
            return chosen ? name + ", selected" : name;
        }

        private static string PredefinedText(PredefinedSquadLabel l)
        {
            var parts = new List<string> { Ui.Text(l.squadName) };
            var squad = l.Element;
            VehicleType v = null;
            try { v = squad != null ? Singleton<com.jutsugames.operator112.gamelogic.content.GameContent>.instance.GetVehicleTypeById(squad.vehicleType) : null; } catch { }
            if (v != null) parts.Add(GameInfo.NeedName(v.Type));
            parts.Add("speed " + Ui.Text(l.speed));
            parts.Add("crew seats " + Ui.Text(l.memberSeats));
            if (v != null && v.TransportSeats > 0) parts.Add("transport seats " + v.TransportSeats);
            else if (v != null && v.WaterCapacity > 0f) parts.Add("water " + v.WaterCapacity);
            string price = Ui.Text(l.squadPrice);
            if (price.ToUpperInvariant() == price) price = Speech.Cap(price.ToLowerInvariant());
            parts.Add(price);
            var b = BuyButton(l.transform);
            if (!l.buyable || b != null && !b.IsInteractable()) parts.Add(Speech.Join("unavailable", Unbuyable(l)));
            else if (squad != null && squad.Price > GameInfo.Gm.levelData.Money) parts.Add("not enough money");
            if (l.teamMembers != null && l.teamMembers.Count > 0)
                parts.Add("crew: " + string.Join(", ", l.teamMembers.Select(m => Profession(m.teamMember) + " " + m.teamMember.appearance.name).ToArray()));
            return Speech.Join(parts.ToArray());
        }

        private static string Unbuyable(PredefinedSquadLabel l)
        {
            var squad = l.Element;
            int want = squad != null && squad.members != null ? squad.members.Length : 0;
            int have = l.teamMembers != null ? l.teamMembers.Count : 0;
            if (have < want) return "only " + have + " of its " + want + " crew can be hired now";
            var ld = LevelDataHelper.GetLevelData();
            if (ld != null && ld.lockEquipment) return "equipment is locked";
            return "";
        }

        /// <summary>Buys a ready-made unit and names the unit it became.</summary>
        private void BuyPredefined(PredefinedSquadLabel l)
        {
            var squad = l.Element;
            int money = GameInfo.Gm.levelData.Money;
            var b = BuyButton(l.transform);
            if (b == null || !l.buyable || !b.IsInteractable()) { Speech.Say(Speech.Join("Unavailable", Unbuyable(l))); return; }
            if (squad != null && squad.Price > money) { Speech.Say("Not enough money: it costs " + squad.Price + ", you have " + money + "."); return; }
            var old = new HashSet<Squad>(LevelDataHelper.Squads);
            buying = true;
            Ui.Click(b.gameObject);
            Later.Run(() =>
            {
                buying = false;
                int spent = money - GameInfo.Gm.levelData.Money;
                var added = LevelDataHelper.Squads.FirstOrDefault(x => !old.Contains(x));
                if (added == null) Speech.Say("Nothing bought.");
                else Speech.Say(Speech.Join("Bought", SquadLine(added), spent > 0 ? spent + " spent, " + GameInfo.Gm.levelData.Money + " left" : ""));
                Refresh();
                if (Index >= Items.Count) Index = 0;
            }, 4, "buy-predefined");
        }

        private static string Profession(com.jutsugames.operator112.gamelogic.teammembers.TeamMember m)
        {
            return m == null ? "" : Regex.Replace(m.GetType().Name, "([a-z])([A-Z])", "$1 $2").ToLowerInvariant();
        }

        private static string PredefinedDetail(PredefinedSquadLabel l)
        {
            var parts = new List<string> { Ui.Text(l.squadName) };
            var tt = l.infoTooltipTrigger;
            if (tt != null)
            {
                if (tt.tooltip != null && !string.IsNullOrEmpty(tt.tooltip.text)) parts.Add(Speech.Clean(tt.tooltip.text.Replace("\n", ". ")));
                if (tt.skills != null)
                    foreach (var sk in tt.skills)
                        if (!sk.displayOnlyName && Mathf.Approximately(sk.maxValue, 1f) && sk.value > 0f)
                            parts.Add(Speech.Clean(sk.name) + " " + Mathf.RoundToInt(sk.value * 100f) + "%");
            }
            foreach (var tag in l.GetComponentsInChildren<PredefinedSquadTeamMemberTag>(false))
            {
                var who = Priv.Field<TooltipTrigger>(tag, "tooltipTrigger");
                var gear = Priv.Field<TooltipTrigger>(tag, "gearTooltipTrigger");
                string w = who != null ? TipText(who.gameObject) : Ui.Texts(tag.gameObject);
                string g = gear != null && gear.gameObject.activeInHierarchy && gear.tooltip != null ? Speech.Clean(gear.tooltip.text) : "";
                parts.Add(Speech.Join(w, g.Length > 0 ? "gear: " + g : ""));
            }
            return Speech.Join(parts.ToArray());
        }

        private static readonly Dictionary<string, string> StatNames = new Dictionary<string, string>
        {
            { "Speed", "speed" }, { "MemberPlaces", "crew seats" }, { "Transport", "transport seats" },
            { "ProfessionSkill", "skill" }, { "DrivingSkill", "driving" }, { "Salary", "salary" },
        };

        /// <summary>A shop cell: its name and figures, each figure with the name of its icon.</summary>
        private static string CellText(Transform cell, string section)
        {
            var parts = new List<string>();
            foreach (var t in cell.GetComponentsInChildren<TMP_Text>(false))
            {
                if (!Ui.Visible(t.gameObject)) continue;
                string s = Ui.Text(t);
                if (s.Length == 0) continue;
                string stat = StatName(t.transform);
                if (stat.Length > 0) s = stat + " " + s;
                else if (s.ToUpperInvariant() == s && s.Any(char.IsLetter)) s = Speech.Cap(s.ToLowerInvariant());
                parts.Add(s);
            }
            var b = BuyButton(cell);
            if (b != null && !b.IsInteractable()) parts.Add("unavailable");
            string un = "";
            var unavailable = cell.Find("UnavailableLabel");
            if (unavailable != null && unavailable.gameObject.activeInHierarchy) un = Ui.Texts(unavailable.gameObject);
            if (un.Length > 0) parts.Add(un);
            return Speech.Join(section + ":", Speech.Join(parts.ToArray()));
        }

        private static string StatName(Transform t)
        {
            string key = null;
            if (t.name == "Value" && t.parent != null) key = t.parent.name;
            else if (t.name.EndsWith("Value") && t.parent != null)
            {
                int i = t.GetSiblingIndex();
                if (i > 0) key = t.parent.GetChild(i - 1).name;
            }
            if (key == null) return "";
            string n;
            if (StatNames.TryGetValue(key, out n)) return n;
            return Regex.Replace(key, "([a-z])([A-Z])", "$1 $2").ToLowerInvariant();
        }

        private static Button BuyButton(Transform cell)
        {
            var assign = cell.GetComponentsInChildren<Transform>(false).FirstOrDefault(x => x.name == "AssignButton");
            if (assign != null)
            {
                var b = assign.GetComponentInChildren<Button>(false);
                if (b != null) return b;
            }
            var own = cell.GetComponent<Button>();
            if (own != null) return own;
            return cell.GetComponentsInChildren<Button>(false).FirstOrDefault();
        }

        private void Buy(Transform cell)
        {
            var b = BuyButton(cell);
            if (b == null) { Speech.Say("Nothing to do with this one."); return; }
            if (!b.IsInteractable()) { Speech.Say("Unavailable. " + TipText(cell.gameObject)); return; }
            var s = shopFor ?? LevelDataHelper.SelectedSquad;
            string before = s != null ? SquadDetail(s) : "";
            int money = GameInfo.Gm.levelData.Money;
            buying = true;
            Ui.Click(b.gameObject);
            Later.Run(() =>
            {
                buying = false;
                int spent = money - GameInfo.Gm.levelData.Money;
                string after = s != null ? SquadDetail(s) : "";
                var parts = new List<string>();
                if (s != null && after != before) parts.Add(SquadLine(s));
                else parts.Add("Done");
                if (spent > 0) parts.Add(spent + " spent, " + GameInfo.Gm.levelData.Money + " left");
                else if (spent < 0) parts.Add((-spent) + " received");
                if (s != null && after == before && spent == 0) parts[0] = "Nothing changed";
                if (ShopPanel() != null) parts.Add(ShopTitle());
                Speech.Say(Speech.Join(parts.ToArray()));
                Refresh();
                if (Index >= Items.Count) Index = 0;
            }, 4, "shop-buy");
        }

        // ---------------- info panels ----------------

        private void BuildInfo(List<Item> items)
        {
            var panel = InfoPanel();
            if (panel == null) { items.Add(new Item("none", () => "No panel is open.")); return; }
            foreach (Transform t in panel.transform) Walk(t, items);
            // A caption that only repeats the control after it ("Details", then the Details checkbox).
            for (int i = items.Count - 2; i >= 0; i--)
            {
                if (items[i].Activate != null || items[i].Adjust != null) continue;
                string a = Speech.Clean(items[i].Text()), b = Speech.Clean(items[i + 1].Text());
                if (a.Length > 0 && b.StartsWith(a + ",", StringComparison.OrdinalIgnoreCase)) items.RemoveAt(i);
            }
            if (items.Count == 0) items.Add(new Item("empty", () => "Nothing here."));
        }

        /// <summary>
        /// The panel in reading order, with each of the game's list rows (an
        /// objective, a mail, a district) read as one item.
        /// </summary>
        private static void Walk(Transform t, List<Item> items)
        {
            if (!t.gameObject.activeInHierarchy) return;
            string n = t.name;
            if (n == "TopStripe" || n.StartsWith("Separator") || n == "Template") return;
            if (t.GetComponent<Scrollbar>() != null) return;
            var cg = t.GetComponent<CanvasGroup>();
            if (cg != null && cg.alpha <= 0.01f) return;
            if (t.GetComponent<com.jutsugames.operator112.UI.mails.MailLabel>() != null) { AddMail(t, items); return; }
            if (t.GetComponents<MonoBehaviour>().Any(c => c != null && c.GetType().Name == "BarChart")) { AddChart(t, items); return; }
            // A figure and its caption ("5", "Total reputation gained"): one item, caption first.
            var pair = Pair(t);
            if (pair != null) { var pt = t; items.Add(new Item(pt, () => Pair(pt) ?? "")); return; }
            if (IsRow(t))
            {
                var row = t;
                string text = RowText(row.gameObject);
                if (text.Length == 0) return;
                var inner = row.GetComponentsInChildren<Button>(false).Where(x => x.gameObject != row.gameObject && Ui.Visible(x.gameObject) && Ui.Texts(x.gameObject).Length > 0).ToList();
                var b = row.GetComponent<Button>() ?? (inner.Count == 1 ? inner[0] : null);
                items.Add(new Item(row, () => RowText(row.gameObject), b == null ? (Action)null : () =>
                {
                    if (!b.IsInteractable()) { Speech.Say("unavailable"); return; }
                    Ui.Click(b.gameObject);
                }) { Detail = () => Speech.Join(RowText(row.gameObject), TipText(row.gameObject)) });
                // Its own buttons ("Units", "Statistics" on a district) after it.
                if (inner.Count > 1 || inner.Count == 1 && b != inner[0])
                {
                    string first = text.Split('.')[0];
                    foreach (var ib in inner)
                    {
                        var x = ib;
                        items.Add(new Item(x, () => first + ": " + Speech.Cap(Ui.Texts(x.gameObject)), () =>
                        {
                            if (!x.IsInteractable()) { Speech.Say("unavailable"); return; }
                            Ui.Click(x.gameObject);
                        }));
                    }
                }
                return;
            }
            var sel = t.GetComponent<Selectable>();
            if (sel != null && sel.enabled && sel.GetComponent<Graphic>() != null)
            {
                // The game's tab buttons show a second, highlighted text when chosen.
                var active = t.Find("ActivationText");
                if (active != null && sel is Button)
                {
                    var b = (Button)sel;
                    var txtc = t.Find("Text");
                    items.Add(new Item(b, () => Speech.Cap(Ui.Text(txtc != null ? txtc.GetComponent<TMP_Text>() : null)) + (active.gameObject.activeSelf ? ", selected" : ""), () =>
                    {
                        Ui.Click(b.gameObject);
                    }) { Go = b.gameObject });
                    return;
                }
                var it = UiItems.ForSelectable(sel);
                if (Speech.Clean(it.Text()).Length > 0) items.Add(it);
                return;
            }
            var txt = t.GetComponent<TMP_Text>();
            if (txt != null && txt.enabled && Ui.Visible(t.gameObject))
            {
                string s = Ui.Text(txt);
                if (s.Length > 0) { var tt = txt; items.Add(new Item(tt, () => Speech.Cap(Ui.Text(tt)))); }
            }
            foreach (Transform c in t) Walk(c, items);
        }

        /// <summary>
        /// A mail: its header in the list; Enter opens it (the game marks it read)
        /// and reads it, and its reply buttons follow it while it is open.
        /// </summary>
        private static void AddMail(Transform mail, List<Item> items)
        {
            var head = mail.Find("Header");
            var content = mail.Find("ContentPanel");
            var preview = content != null ? content.Find("ContentPreview") : null;
            var b = mail.GetComponent<Button>();
            Func<bool> open = () => content != null && ((RectTransform)content).rect.height > 2f;
            Func<string> body = () => preview != null ? Speech.Bullets(preview.GetComponent<TMP_Text>().text) : "";
            Func<string> header = () =>
            {
                // The header's mark is the game's "important" flag; read and unread is MailInstance.seen.
                var mi = Priv.Field<com.jutsugames.operator112.gamelogic.mails.MailInstance>(mail.GetComponent<com.jutsugames.operator112.UI.mails.MailLabel>(), "mail");
                // "<Herman von Sternberg> address": the name is in angle brackets, which read as a tag.
                var fromT = head != null ? head.Find("From") : null;
                string from = fromT != null ? Speech.Clean(Regex.Replace(fromT.GetComponent<TMP_Text>().text ?? "", @"<([^<>=/]+ [^<>=/]+)>", "$1,")) : "";
                string subject = Ui.Text(head, "Subject");
                return Speech.Join(mi != null && !mi.seen ? "Unread" : "", mi != null && mi.important ? (mi.seen ? "Important" : "important") : "",
                    Speech.EndSentence(Speech.Cap(subject)), "From " + from,
                    Ui.Text(head, "DutyNr"), Ui.Text(head, "Month"), open() ? "open" : "");
            };
            items.Add(new Item(mail, header, () =>
            {
                bool was = open();
                if (b != null) Ui.Click(b.gameObject);
                Later.Run(() => Speech.Say(open() ? body() : was ? "Closed." : body()), 3, "mail");
            }) { Quiet = true, Detail = body });
            if (content == null || !open()) return;
            items.Add(new Item(preview, () => "Message: " + body()));
            foreach (var ans in content.GetComponentsInChildren<Button>(false))
            {
                if (!Ui.Visible(ans.gameObject)) continue;
                string l = Ui.Texts(ans.gameObject);
                if (l.Length == 0) continue;
                var a = ans;
                var list = mail.parent;
                var replied = mail;
                items.Add(new Item(a, () => "Reply: " + Ui.Texts(a.gameObject), () =>
                {
                    var before = new HashSet<Transform>(Mails(list));
                    Ui.Click(a.gameObject);
                    Later.Run(() =>
                    {
                        var me = ScreenManager.Current as ManagementScreen;
                        if (me != null) me.AfterReply(list, before, replied);
                    }, 4, "mail-reply");
                }) { Quiet = true });
            }
            var del = head != null ? head.Find("delete") : null;
            if (del != null && del.gameObject.activeInHierarchy && del.GetComponent<Button>() != null)
            {
                var list = mail.parent;
                var gone = mail;
                items.Add(new Item(del, () => "Delete this mail", () =>
                {
                    int at = Mails(list).IndexOf(gone);
                    Ui.Click(del.gameObject);
                    Later.Run(() =>
                    {
                        var me = ScreenManager.Current as ManagementScreen;
                        if (me != null) me.AfterDelete(list, at);
                    }, 4, "mail-delete");
                }) { Quiet = true });
            }
        }

        private static List<Transform> Mails(Transform list)
        {
            var r = new List<Transform>();
            if (list == null) return r;
            foreach (Transform c in list)
                if (c.gameObject.activeInHierarchy && c.GetComponent<com.jutsugames.operator112.UI.mails.MailLabel>() != null) r.Add(c);
            return r;
        }

        /// <summary>After a reply: say so, and go to the mail it brought (a new tip, an answer), else stay on the mail.</summary>
        private void AfterReply(Transform list, HashSet<Transform> before, Transform replied)
        {
            CancelSettle();
            Refresh();
            Transform fresh = null;
            foreach (var m in Mails(list)) if (!before.Contains(m)) { fresh = m; break; }
            int i = Items.FindIndex(x => Equals(x.Key, fresh ?? replied));
            if (i >= 0) Index = i;
            Speech.Say(fresh != null && i >= 0 ? "Reply sent. New mail: " + Items[i].Text() : "Reply sent.");
        }

        private void AfterDelete(Transform list, int at)
        {
            CancelSettle();
            Refresh();
            var left = Mails(list);
            if (left.Count == 0) { Speech.Say("Mail deleted. No mails left."); return; }
            var next = left[Mathf.Clamp(at, 0, left.Count - 1)];
            int i = Items.FindIndex(x => Equals(x.Key, next));
            if (i >= 0) Index = i;
            Speech.Say("Mail deleted. " + (Current != null ? Current.Text() : ""));
        }

        /// <summary>A bar chart (the weather forecast): "08:00 5, sunny; 09:00 7, ..." in one item.</summary>
        private static void AddChart(Transform chart, List<Item> items)
        {
            var c = chart;
            items.Add(new Item(c, () =>
            {
                var parts = new List<string>();
                string lastSky = "";
                foreach (Transform bar in c)
                {
                    if (!bar.gameObject.activeInHierarchy) continue;
                    string x = Ui.Text(bar, "valueY"), v = Ui.Text(bar, "valueX");
                    if (x.Length == 0 && v.Length == 0) continue;
                    if (Regex.IsMatch(v, @"^\d+:\d\d$")) { string sw = x; x = v; v = sw; }
                    var icon = bar.Find("WeatherIcon");
                    var img = icon != null && icon.gameObject.activeInHierarchy ? icon.GetComponent<Image>() : null;
                    string sky = img != null && img.sprite != null ? Regex.Replace(Regex.Replace(img.sprite.name, @"[_\-]+|(?<=[a-z])(?=[A-Z])", " "), @"^day |\s*\d+$", "").Trim().ToLowerInvariant() : "";
                    parts.Add(Speech.Join(x + " " + v, sky != lastSky ? sky : ""));
                    lastSky = sky;
                }
                return string.Join("; ", parts.ToArray());
            }));
        }

        private static readonly Regex Figure = new Regex(@"^[-+]?[\d\s.,:%€$£]*\d[\d\s.,:%€$£]*$");

        private static string Pair(Transform t)
        {
            if (t.GetComponentInChildren<Selectable>(false) != null) return null;
            var texts = t.GetComponentsInChildren<TMP_Text>(false).Where(x => x.enabled && Ui.Visible(x.gameObject)).Select(x => Ui.Text(x)).Where(x => x.Length > 0).ToList();
            if (texts.Count != 2) return null;
            bool a = Figure.IsMatch(texts[0]), b = Figure.IsMatch(texts[1]);
            if (a == b) return null;
            return a ? Speech.Cap(texts[1]).TrimEnd(':') + ": " + texts[0] : Speech.Cap(texts[0]).TrimEnd(':') + ": " + texts[1];
        }

        /// <summary>A row's texts as sentences: "First Aid. Give proper first aid instructions. Duties left: 1."</summary>
        private static string RowText(GameObject go)
        {
            var parts = new List<string>();
            RowParts(go.transform, go.transform, parts);
            return Speech.Sentences(parts);
        }

        /// <summary>Texts in order, figures joined to their captions, its own buttons left out.</summary>
        private static void RowParts(Transform t, Transform row, List<string> parts)
        {
            if (!t.gameObject.activeInHierarchy) return;
            if (t != row)
            {
                if (t.GetComponent<Button>() != null) return;
                var p = Pair(t);
                if (p != null) { parts.Add(p); return; }
            }
            var txt = t.GetComponent<TMP_Text>();
            if (txt != null && txt.enabled && Ui.Visible(t.gameObject))
            {
                string s = Speech.Cap(Ui.Text(txt));
                if (s.Length > 0) parts.Add(s);
            }
            foreach (Transform c in t) RowParts(c, row, parts);
        }

        private static bool IsRow(Transform t)
        {
            foreach (var c in t.GetComponents<MonoBehaviour>())
            {
                if (c == null || c is TMP_Text || c is Graphic || c is Selectable) continue;
                var type = c.GetType();
                if ((type.Namespace ?? "").StartsWith("UnityEngine")) continue;
                string n = type.Name;
                if (n.EndsWith("Label") || n.EndsWith("Element") || n == "MailInstanceLabel") return true;
            }
            return false;
        }

        /// <summary>Name, text and figures of the first tooltip under go.</summary>
        public static string TipText(GameObject go)
        {
            if (go == null) return "";
            foreach (var tt in go.GetComponentsInChildren<TooltipTrigger>(false))
            {
                if (!tt.enabled) continue;
                var parts = new List<string>();
                if (!string.IsNullOrEmpty(tt.nameText)) parts.Add(Speech.Clean(tt.nameText));
                if (tt.tooltip != null && !string.IsNullOrEmpty(tt.tooltip.text)) parts.Add(Speech.Clean(tt.tooltip.text.Replace("\n", ". ")));
                if (tt.skills != null)
                    foreach (var sk in tt.skills)
                        parts.Add(sk.displayOnlyName ? Speech.Clean(sk.name) : Speech.Clean(sk.name) + " " + Mathf.RoundToInt(sk.value * 100f) + "%");
                string r = Speech.Join(parts.ToArray());
                if (r.Length > 0) return r;
            }
            return "";
        }

        // ---------------- panes and keys ----------------

        private List<Pane> Cycle()
        {
            var l = new List<Pane> { Pane.Overview, Pane.Units };
            if (InfoPanel() != null) l.Add(Pane.Info);
            if (ShopPanel() != null) l.Add(Pane.Shop);
            return l;
        }

        private void SwitchTo(Pane p, bool announce)
        {
            CancelSettle();
            pane = p;
            Items.Clear();
            Index = 0;
            Refresh();
            if (p == Pane.Units && menuFor != null)
            {
                int i = Items.FindIndex(x => Equals(x.Key, menuFor));
                if (i >= 0) Index = i;
            }
            if (p == Pane.Shop) lastShopTitle = ShopTitle();
            if (p == Pane.Info) lastInfoTitle = InfoTitle();
            // Not over a tutorial tip or a confirmation that came up meanwhile.
            if (announce && ScreenManager.CurrentName == Id)
            {
                string cur = Current != null ? Current.Text() : "";
                string name = PaneName();
                if (string.Equals(Speech.Clean(cur), Speech.Clean(name), StringComparison.OrdinalIgnoreCase)) cur = "";
                if (cur.StartsWith(name + ",", StringComparison.OrdinalIgnoreCase)) name = "";
                Speech.Say(Speech.Join(name.Length > 0 ? Speech.EndSentence(name) : "", cur));
            }
        }

        private void SwitchPane(int dir)
        {
            var c = Cycle();
            var from = pane == Pane.UnitMenu || pane == Pane.Move ? Pane.Units : pane;
            int i = c.IndexOf(from);
            if (i < 0) i = 0;
            i = (i + dir + c.Count) % c.Count;
            SwitchTo(c[i], true);
        }

        public override void Tick()
        {
            if (TextEntry.Tick()) return;
            // A shop or panel closed under us (the game moves on after a purchase).
            if (pane == Pane.Shop && ShopPanel() == null) SwitchTo(menuFor != null ? Pane.UnitMenu : Pane.Units, true);
            else if (pane == Pane.Shop && ShopTitle() != lastShopTitle) SwitchTo(Pane.Shop, !buying);
            // A panel's own button can swap it for the units list (a district's Units button).
            else if (pane == Pane.Info && InfoPanel() == null) SwitchTo(UnitsShown() ? Pane.Units : Pane.Overview, true);
            base.Tick();
        }

        protected override bool HandleKeys()
        {
            if (Keys.Take(KeyCode.Tab)) { SwitchPane(1); return true; }
            if (Keys.Take(KeyCode.Tab, Mod.Shift)) { SwitchPane(-1); return true; }
            if (Keys.Take(KeyCode.T)) { Speech.Say(Status()); return true; }
            if (Keys.Take(KeyCode.M))
            {
                var s = pane == Pane.Units && Current != null ? Current.Key as Squad : pane == Pane.UnitMenu ? menuFor : null;
                if (s != null) OpenMove(s);
                else Speech.Say("Choose a unit in the units list first.");
                return true;
            }
            if (Keys.Pressed(KeyCode.Escape) && (pane == Pane.UnitMenu || pane == Pane.Shop || pane == Pane.Move))
            {
                Keys.Take(KeyCode.Escape);
                if (pane == Pane.Shop)
                {
                    var s = LevelDataHelper.SelectedSquad;
                    if (s != null) Mc.SelectSquad(s, ShopType.NONE);
                    SwitchTo(menuFor != null && LevelDataHelper.Squads.Contains(menuFor) ? Pane.UnitMenu : Pane.Units, true);
                }
                else SwitchTo(Pane.Units, true);
                return true;
            }
            // Escape on an open panel (objectives, e-mails, weather...) closes it, as its close button does.
            if (Keys.Pressed(KeyCode.Escape) && pane == Pane.Info && InfoPanel() != null)
            {
                Keys.Take(KeyCode.Escape);
                var left = Layout != null ? Layout.Find("LeftPanel") : null;
                var close = left != null ? left.Find("CloseBtn") : null;
                // The screen notices the panel closing and goes back to the overview itself.
                if (close != null && close.gameObject.activeInHierarchy) Ui.Click(close.gameObject);
                else SwitchTo(Pane.Overview, true);
                return true;
            }
            return base.HandleKeys();
        }

        private static void Click(Button b)
        {
            if (!b.IsInteractable()) { Speech.Say("unavailable"); return; }
            Ui.Click(b.gameObject);
        }

        public string Help()
        {
            return "Management, between duties. Tab and Shift+Tab move between the overview, the units, an open panel such as objectives or e-mails, and an open shop. " +
                "In the overview: Start duty, and the game's panels. On a unit, Enter lists its vehicle, crew and gear: Enter on one opens the shop to change it, " +
                "and Enter on a shop item buys or assigns it. M on a unit chooses the district or station it waits at when the duty starts. Escape leaves a unit, a shop or a panel. T says money and reputation. I reads details.";
        }
    }
}
