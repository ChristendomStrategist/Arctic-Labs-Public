using System.Collections.Generic;
using GamesOperators.Launcher.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace AccessibleOperatorII
{
    /// <summary>
    /// The publisher's launcher: a page of banners for other games and DLC,
    /// shown before the main menu (and again on quitting). The mod offers
    /// Continue straight away through the launcher's own OK button.
    /// </summary>
    internal class LauncherScreen : Screen
    {
        private Launcher launcher;
        private float nextFind;

        public override string Id { get { return "launcher"; } }

        private Launcher L
        {
            get
            {
                if ((launcher == null || !launcher) && Time.unscaledTime >= nextFind)
                {
                    nextFind = Time.unscaledTime + 0.5f;
                    launcher = Object.FindObjectOfType<Launcher>();
                }
                return launcher;
            }
        }

        private bool Exiting { get { return Priv.Value<bool>(L, "_exitGame"); } }

        public override bool IsActive()
        {
            var l = L;
            if (l == null || !l || !l.gameObject.activeInHierarchy) return false;
            // The launcher object stays alive all game; its page is a child shown and hidden.
            var content = Priv.Field<GameObject>(l, "content");
            return content != null && content.activeInHierarchy;
        }

        public override string Title()
        {
            return Exiting ? "Publisher page, shown on quitting." : "Publisher page, before the main menu.";
        }

        protected override void Build(List<Item> items)
        {
            var l = L;
            if (l == null) return;
            var skip = Priv.Field<Button>(l, "skipButton");
            items.Add(new Item("go", () => Exiting ? "Exit the game" : "Continue to the game", () =>
            {
                if (skip != null && Ui.Visible(skip)) Ui.Click(skip.gameObject);
                else Launcher.Close();
            }));
            var title = Priv.Field<Text>(l, "title");
            if (title != null && Ui.Text(title).Length > 0)
                items.Add(new Item("title", () => Ui.Text(title)));
        }

        public override void Enter()
        {
            Index = 0;
            Refresh();
            Speech.Say(Speech.Join(Title(), Current != null ? Current.Text() : ""));
        }
    }
}
