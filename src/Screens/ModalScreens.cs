using System.Collections.Generic;
using com.jutsugames.operator112.UI.common;
using com.jutsugames.utilities.SceneLoader;
using UnityEngine;
using UnityEngine.UI;

namespace AccessibleOperatorII
{
    /// <summary>The game's yes/no box (PopUpWindow): message, then its buttons.</summary>
    internal class PopupScreen : WindowScreen
    {
        private PopUpWindowVariables vars;
        private float nextFind;

        public override string Id { get { return "popup"; } }

        private PopUpWindowVariables V
        {
            get
            {
                if ((vars == null || !vars || !vars.gameObject.activeInHierarchy) && Time.unscaledTime >= nextFind)
                {
                    nextFind = Time.unscaledTime + 0.25f;
                    vars = null;
                    foreach (var v in Object.FindObjectsOfType<PopUpWindowVariables>())
                        if (v.gameObject.activeInHierarchy) { vars = v; break; }
                }
                return vars;
            }
        }

        protected override GameObject Root()
        {
            if (!PopUpWindow.IsPopUpWindowActive) return null;
            var v = V;
            return v != null ? v.gameObject : null;
        }

        public override string Title() { var v = V; return v != null ? Ui.Text(v.text) : ""; }

        protected override bool StartOnControl { get { return true; } }

        /// <summary>Questions where Yes quits the duty, or loses a save or progress.</summary>
        private static readonly string[] Destructive =
        {
            "Confirm Exit Duty", "Are you sure ?", "OverrideSlot",
            "Your current progress will be lost", "Your current autosave will be deleted",
        };

        /// <summary>One habitual Enter must not end a duty or delete a save: those questions start on No.</summary>
        public override void Enter()
        {
            ResetPending();
            Index = 0;
            Refresh();
            int i = Items.FindIndex(x => x.Activate != null || x.Adjust != null);
            if (i >= 0) Index = i;
            var v = V;
            string text = v != null ? Ui.Text(v.text) : "";
            if (text.Length > 0 && v.cancelButton != null)
                foreach (var id in Destructive)
                {
                    if (Speech.Clean(GameInfo.L("text.descriptions." + id)) != text) continue;
                    int no = Items.FindIndex(x => Equals(x.Key, v.cancelButton));
                    if (no >= 0) Index = no;
                    break;
                }
            Announce(true);
        }

        protected override void Build(List<Item> items)
        {
            var v = V;
            if (v == null) return;
            items.Add(new Item("msg", () => Ui.Text(v.text)));
            foreach (var b in new[] { v.confirmationButton, v.cancelButton, v.optionalButton })
            {
                if (b == null || !b.gameObject.activeInHierarchy) continue;
                items.Add(UiItems.ForSelectable(b));
            }
            var t = v.dontShowAgainToggle;
            if (t != null && t.gameObject.activeInHierarchy)
                items.Add(UiItems.ForSelectable(t));
        }

        protected override void Back()
        {
            var v = V;
            if (v != null && v.cancelButton != null && v.cancelButton.gameObject.activeInHierarchy) Ui.Click(v.cancelButton.gameObject);
            else Speech.Say("Choose a button");
        }
    }

    /// <summary>The Escape menu (resume, save, load, settings, quit...).</summary>
    internal class EscMenuScreen : WindowScreen
    {
        public override string Id { get { return "escmenu"; } }

        protected override GameObject Root()
        {
            var sl = MonoBehaviourSingleton<SceneLoader>.instance;
            return sl != null && sl.escPopUp != null && sl.escPopUp.activeInHierarchy ? sl.escPopUp : null;
        }

        public override string Title() { return "Game menu"; }

        protected override bool StartOnControl { get { return true; } }

        protected override void Back()
        {
            var sl = MonoBehaviourSingleton<SceneLoader>.instance;
            if (sl != null) sl.ChangeEscPopUpState();
        }
    }

    /// <summary>Settings window (from the main menu or the Escape menu).</summary>
    internal class OptionsScreen : WindowScreen
    {
        public override string Id { get { return "options"; } }

        protected override GameObject Root()
        {
            var sl = MonoBehaviourSingleton<SceneLoader>.instance;
            if (sl == null || sl.OptionsPanel == null || !sl.OptionsPanel.IsActive) return null;
            return sl.OptionsPanel.gameObject;
        }

        public override string Title() { return "Settings"; }

        protected override bool StartOnControl { get { return true; } }
    }
}
