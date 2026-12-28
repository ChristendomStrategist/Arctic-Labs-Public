using System.Collections.Generic;
using System.Linq;
using com.jutsugames.operator112.UI.menu.districtsView;
using com.jutsugames.operator112.UI.menu.playMenu;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AccessibleOperatorII
{
    /// <summary>Finds the main-menu PlayMenu and its open panel.</summary>
    internal static class Menus
    {
        private static PlayMenu menu;
        private static float nextFind;

        public static PlayMenu Play
        {
            get
            {
                if ((menu == null || !menu) && Time.unscaledTime >= nextFind)
                {
                    nextFind = Time.unscaledTime + 0.5f;
                    menu = Object.FindObjectOfType<PlayMenu>();
                }
                return menu;
            }
        }

        public static PlayMenuPanel Panel { get { return Priv.Field<PlayMenuPanel>(Play, "currentPanel"); } }

        /// <summary>The district map that is showing (new game, campaign or scenario), or null.</summary>
        public static DistrictsViewPanel Districts
        {
            get
            {
                var add = AddPanel;
                if (add != null) return add;
                var p = Panel as PlayMenuPanelDistricts;
                if (p == null) return null;
                foreach (var v in p.GetComponentsInChildren<DistrictsViewPanel>(true))
                    if (v.IsActive) return v;
                return null;
            }
        }

        /// <summary>The in-game "add a district" map after a promotion, when it is showing.</summary>
        public static DistrictsViewAddPanel AddPanel
        {
            get
            {
                var ds = MonoBehaviourSingleton<com.jutsugames.operator112.UI.management.DutySummary>.instance;
                if (ds == null) return null;
                var add = Priv.Field<DistrictsViewAddPanel>(ds, "addDistrictsPanel");
                return add != null && add.IsActive ? add : null;
            }
        }
    }

    /// <summary>
    /// The district map before a game: the game's districts are shapes on a
    /// map clicked with the mouse. Here they are a list; Enter chooses or
    /// drops one, as a click would.
    /// </summary>
    internal class DistrictsScreen : Screen, IHelp
    {
        public override string Id { get { return "districts"; } }

        private DistrictsViewPanel V { get { return Menus.Districts; } }

        public override bool IsActive()
        {
            var v = V;
            if (v == null) return false;
            // Career stage and difficulty windows sit on top of the map.
            foreach (var w in v.GetComponentsInChildren<CareerStageWindow>(false)) if (w.gameObject.activeInHierarchy) return false;
            foreach (var w in v.GetComponentsInChildren<LevelDificultyWindow>(false)) if (w.gameObject.activeInHierarchy) return false;
            return true;
        }

        public override string Title()
        {
            var v = V;
            if (v == null) return "";
            string city = Speech.TitleCase(v.CityName ?? "");
            if (v is DistrictsViewScenarioPanel) return Speech.Join("Scenario districts", city);
            if (v is DistrictsViewAddPanel) return Speech.Join("Promotion, new districts", city);
            return v.IsCampaing ? Speech.Join("Campaign", city) : Speech.Join("Choose starting districts", city);
        }

        public string Help()
        {
            return "Up and Down move through the city information, the districts and the buttons. Enter on a district chooses it or drops it. I reads a district's details. Escape goes back.";
        }

        private List<DistrictDataTag> Districts(DistrictsViewPanel v)
        {
            var l = Priv.Field<List<DistrictDataTag>>(v, "availableDistricts");
            return l == null ? new List<DistrictDataTag>() : l.Where(d => d != null).OrderBy(d => d.GetNameText()).ToList();
        }

        private static string StateText(DistrictDataTag d, DistrictsViewPanel v)
        {
            switch (d.TagState)
            {
                case DistrictTagState.Chosen: return "chosen";
                case DistrictTagState.Disabled: return v.IsCampaing ? "" : "not available";
                default: return "available";
            }
        }

        private static void AddText(List<Item> items, string key, TMP_Text t)
        {
            if (t == null || !t.gameObject.activeInHierarchy) return;
            items.Add(new Item(key, () => Ui.Text(t)));
        }

        protected override void Build(List<Item> items)
        {
            var v = V;
            if (v == null) return;
            var sel = v as DistrictsViewSelectPanel;
            if (sel != null)
            {
                var info = Priv.Field<TMP_Text>(sel, "cityInfo");
                if (info != null && Ui.Text(info).Length > 0)
                {
                    var pl = Priv.Field<TMP_Text>(sel, "populationLabel");
                    var pc = Priv.Field<TMP_Text>(sel, "populationCount");
                    items.Add(new Item("city", () => Speech.Join(Ui.Text(info), Ui.Text(pl) + " " + Ui.Text(pc))));
                }
                if (sel.textTopInfo != null && Ui.Visible(sel.textTopInfo.gameObject) && !v.IsCampaing)
                    items.Add(new Item("top", () => Ui.Text(sel.textTopInfo)));
            }
            AddText(items, "cpavail", Priv.Field<TMP_Text>(v, "carrerPointsAvailableText"));
            AddText(items, "cpused", Priv.Field<TMP_Text>(v, "carrerPointsUsedText"));

            var scenario = v as DistrictsViewScenarioPanel;
            if (scenario != null) AddScenarioInfo(items, scenario);

            var add = v as DistrictsViewAddPanel;
            if (add != null)
            {
                items.Add(new Item("added", () =>
                {
                    var ld = com.jutsugames.operator112.gamelogic.LevelDataHelper.GetLevelData();
                    var had = ld != null && ld.districtsData != null ? new HashSet<long>(ld.districtsData.areas.Select(a => a.id)) : new HashSet<long>();
                    var added = Districts(v).Where(d => d.TagState == DistrictTagState.Chosen && d.DistrictsData != null && !had.Contains(d.DistrictsData.id))
                        .Select(d => d.GetNameText()).ToArray();
                    if (added.Length == 0) return v.IsCampaing ? "No new district" : "Choose new districts with your career points";
                    return (added.Length == 1 ? "New district: " : "New districts: ") + string.Join(", ", added);
                }));
                var progress = Priv.Field<Component>(add, "campaignProgressBar");
                if (progress != null && progress.gameObject.activeInHierarchy)
                    items.Add(new Item("progress", () => Ui.Texts(progress.gameObject)));
            }

            if (v.IsCampaing)
            {
                // The campaign assigns the districts; only the assigned ones matter.
                items.Add(new Item("mine", () =>
                {
                    var mine = Districts(v).Where(d => d.TagState == DistrictTagState.Chosen).Select(d => d.GetNameText()).ToArray();
                    if (mine.Length == 0 && scenario != null) return "Your districts: shown once you choose a difficulty";
                    return "Your districts: " + string.Join(", ", mine);
                }));
            }
            else foreach (var d in Districts(v))
            {
                var tag = d;
                items.Add(new Item(tag, () =>
                {
                    string cp = v.IsCampaing ? "" : tag.DistrictsData.CareerPoints + (tag.DistrictsData.CareerPoints == 1 ? " career point" : " career points");
                    return Speech.Join(tag.GetNameText(), StateText(tag, v), cp);
                }, () =>
                {
                    if (tag.TagState == DistrictTagState.Disabled && !v.IsCampaing) { Speech.Say(tag.GetNameText() + " is not available"); return; }
                    if (v.IsCampaing) { Speech.Say("The campaign sets the districts"); return; }
                    var before = tag.TagState;
                    v.DistrictClicked(tag);
                    Later.Run(() =>
                    {
                        string now = StateText(tag, v);
                        if (tag.TagState == before && before != DistrictTagState.Chosen)
                        {
                            var top = sel != null && sel.textTopInfo != null ? Ui.Text(sel.textTopInfo) : "";
                            Speech.Say(Speech.Join("Cannot choose " + tag.GetNameText(), top));
                        }
                        else Speech.Say(Speech.Join(tag.GetNameText(), now, Ui.Text(Priv.Field<TMP_Text>(v, "carrerPointsAvailableText"))));
                    }, 2, "district");
                })
                { Detail = () => Speech.Join(tag.GetNameText(), StateText(tag, v), tag.GetInfoText()) });
            }

            // Start, Continue, Cancel and the free-game options.
            var controls = Priv.Field<CanvasGroup>(v, "controls");
            if (controls != null) UiItems.Collect(controls.gameObject, items, false);
            var custom = v.GetComponentInChildren<CustomizeGameWindow>(false);
            if (custom != null)
            {
                if (scenario != null) AddDifficulties(items, custom);
                UiItems.Collect(custom.gameObject, items, false,
                    go => go.GetComponent<com.jutsugames.operator112.gamelogic.scenarios.Scenarios.ScenarioDifficulty>() != null);
            }
        }

        /// <summary>A scenario's name, place, date, story and objectives (the right-hand panel).</summary>
        private static void AddScenarioInfo(List<Item> items, DistrictsViewScenarioPanel v)
        {
            var custom = v.GetComponentInChildren<CustomizeGameWindow>(false);
            if (custom == null) return;
            var root = custom.transform;
            System.Func<string, string> text = name =>
            {
                foreach (var t in root.GetComponentsInChildren<TMP_Text>(false))
                    if (t.name == name && Ui.Visible(t.gameObject)) return Ui.Text(t);
                return "";
            };
            items.Add(new Item("scenario", () => Speech.Join(Speech.TitleCase(text("cityName")), text("Region"), text("Date"))));
            items.Add(new Item("story", () => text("Description")));
            items.Add(new Item("objectives", () =>
            {
                string o = "";
                foreach (var t in root.GetComponentsInChildren<TMP_Text>(false))
                    if (t.name == "Objectives" && Ui.Visible(t.gameObject)) o = Speech.Bullets(t.text);
                return o.Length > 0 ? "Objectives: " + o : "";
            }));
        }

        /// <summary>Scenario difficulty: big buttons with a name and a description; the choice fills in the districts.</summary>
        private static void AddDifficulties(List<Item> items, CustomizeGameWindow custom)
        {
            foreach (var d in custom.GetComponentsInChildren<com.jutsugames.operator112.gamelogic.scenarios.Scenarios.ScenarioDifficulty>(false))
            {
                var diff = d;
                var b = Priv.Field<Button>(diff, "button");
                System.Func<string> name = () => Ui.Text(Priv.Field<TMP_Text>(diff, "diffName"));
                items.Add(new Item(diff, () => Speech.Join(Speech.TitleCase(name()), Priv.Value(diff, "selected", false) ? "selected" : "",
                    b != null && !b.IsInteractable() ? "unavailable" : "", Speech.Bullets(Ui.Text(Priv.Field<TMP_Text>(diff, "desc")))), () =>
                {
                    if (b != null && !b.IsInteractable()) { Speech.Say("unavailable"); return; }
                    diff.Choose();
                    Later.Run(() => Speech.Say(Speech.Join(Speech.TitleCase(name()), Priv.Value(diff, "selected", false) ? "selected" : "")), 2, "difficulty");
                }) { Quiet = true });
            }
        }

        public override void Enter()
        {
            ResetPending();
            Index = 0;
            Refresh();
            Announce(true);
        }

        protected override bool HandleKeys()
        {
            if (Keys.Take(KeyCode.Escape))
            {
                var p = Menus.Panel;
                if (p != null) p.Back();
                return true;
            }
            return base.HandleKeys();
        }
    }

    /// <summary>Career stage choice before a free game (junior, senior...).</summary>
    internal class CareerStageScreen : WindowScreen
    {
        public override string Id { get { return "careerstage"; } }

        protected override GameObject Root()
        {
            var v = Menus.Districts;
            if (v == null) return null;
            foreach (var w in v.GetComponentsInChildren<CareerStageWindow>(false))
                if (w.gameObject.activeInHierarchy) return w.gameObject;
            return null;
        }

        public override string Title() { return "Choose career stage"; }
        protected override bool StartOnControl { get { return true; } }
    }

    /// <summary>Difficulty choice after Start.</summary>
    internal class DifficultyScreen : WindowScreen
    {
        public override string Id { get { return "difficulty"; } }

        protected override GameObject Root()
        {
            var v = Menus.Districts;
            if (v == null) return null;
            foreach (var w in v.GetComponentsInChildren<LevelDificultyWindow>(false))
                if (w.gameObject.activeInHierarchy) return w.gameObject;
            return null;
        }

        public override string Title() { return "Choose difficulty"; }
        protected override bool StartOnControl { get { return true; } }
    }
}
