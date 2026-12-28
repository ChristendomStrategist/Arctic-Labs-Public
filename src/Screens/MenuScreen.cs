using System.Collections.Generic;
using com.jutsugames.operator112.UI.menu.playMenu;
using UnityEngine;

namespace AccessibleOperatorII
{
    /// <summary>
    /// The main menu scene: PlayMenu shows one panel at a time (main, campaign,
    /// scenarios, free game search, load game, districts, extras).
    /// </summary>
    internal class MenuScreen : WindowScreen
    {
        private PlayMenu menu;
        private float nextFind;
        private PlayMenuPanel lastPanel;

        public override string Id { get { return "menu"; } }

        public MenuScreen() { AnnounceNewItems = true; }

        public PlayMenu Menu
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

        public PlayMenuPanel Panel { get { return Priv.Field<PlayMenuPanel>(Menu, "currentPanel"); } }

        protected override GameObject Root()
        {
            var p = Panel;
            if (p == null) return null;
            var t = Priv.Field<Transform>(p, "panelObject");
            return t != null ? t.gameObject : p.gameObject;
        }

        public override string Title()
        {
            var p = Panel;
            if (p == null) return "";
            if (p is PlayMenuPanelMain) return "Main menu";
            if (p is PlayMenuPanelCampaign) return "Campaign";
            if (p is PlayMenuPanelScenarios) return "Scenarios";
            if (p is PlayMenuPanelSearch) return "Free game: choose a city";
            if (p is PlayMenuPanelLoadGame) return "Load game";
            if (p is PlayMenuPanelDistricts) return "Choose districts";
            return Ui.Pretty(p.GetType().Name.Replace("PlayMenuPanel", ""));
        }

        protected override bool StartOnControl { get { return true; } }

        public override void Enter()
        {
            lastPanel = Panel;
            base.Enter();
        }

        public override void Tick()
        {
            var p = Panel;
            if (p != lastPanel)
            {
                lastPanel = p;
                if (p != null) { CancelSettle(); Enter(); return; }
            }
            base.Tick();
        }

        protected override void Back()
        {
            var p = Panel;
            if (p == null || p is PlayMenuPanelMain) { Speech.Say("Main menu"); return; }
            p.Back();
        }
    }
}
