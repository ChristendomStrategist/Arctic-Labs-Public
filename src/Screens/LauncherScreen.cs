using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AccessibleOperator
{
    /// <summary>
    /// The publisher's launcher: a page of banners for other games, shown
    /// before the main menu (and again on quitting, with an Exit button).
    /// Its Skip button only appears after a few seconds of spinner, so the
    /// mod offers Continue straight away by calling the launcher's own skip.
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

        private bool Exiting { get { return SceneManager.GetActiveScene().buildIndex != 0; } }

        public override bool IsActive()
        {
            var l = L;
            return l != null && l && l.gameObject.activeInHierarchy;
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
                if (Ui.Visible(skip)) Ui.Click(skip.gameObject);
                else Priv.Call(l, "SkipLauncher");
            }));
            var never = Priv.Field<Toggle>(l, "neverShowAgain");
            if (never != null && never.gameObject.activeInHierarchy)
            {
                var t = never;
                items.Add(new Item(t, () => "Skip this page next time, checkbox " + (t.isOn ? "checked" : "not checked"),
                    () => { t.isOn = !t.isOn; }) { Go = t.gameObject });
            }
            var title = Priv.Field<Text>(l, "title");
            if (title != null && Speech.Clean(title.text).Length > 0)
                items.Add(new Item("title", () => Speech.Clean(title.text)));
        }

        public override void Enter()
        {
            Index = 0;
            Refresh();
            Speech.Say(Speech.Join(Title(), Current != null ? Current.Text() : ""));
        }
    }
}
