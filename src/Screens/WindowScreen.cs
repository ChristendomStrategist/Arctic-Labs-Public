using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AccessibleOperatorII
{
    /// <summary>
    /// A screen over one live window: its visible controls (and, unless turned
    /// off, its free-standing texts) in reading order. Escape presses the
    /// window's own back/close/cancel control when it has one.
    /// </summary>
    internal abstract class WindowScreen : Screen
    {
        /// <summary>The window's root, or null when it is not open.</summary>
        protected abstract GameObject Root();

        protected virtual bool IncludeTexts { get { return true; } }

        protected virtual bool Skip(GameObject go) { return false; }

        public override bool IsActive()
        {
            var r = Root();
            return r != null && Ui.Visible(r);
        }

        protected override void Build(List<Item> items)
        {
            var r = Root();
            if (r == null) return;
            UiItems.Collect(r, items, IncludeTexts, Skip);
        }

        /// <summary>Starts on the first control rather than on a heading text.</summary>
        public override void Enter()
        {
            ResetPending();
            Index = 0;
            Refresh();
            int i = Items.FindIndex(x => x.Activate != null || x.Adjust != null);
            if (i >= 0 && StartOnControl) Index = i;
            Announce(true);
        }

        protected virtual bool StartOnControl { get { return false; } }

        protected override bool HandleKeys()
        {
            if (Keys.Take(KeyCode.Escape)) { Back(); return true; }
            return base.HandleKeys();
        }

        /// <summary>Escape: the window's back/close/cancel button, if one is visible.</summary>
        protected virtual void Back()
        {
            var b = FindBack(Root());
            if (b != null) { Ui.Click(b.gameObject); return; }
            Speech.Say("No back button here");
        }

        private static readonly string[] BackNames = { "back", "close", "cancel", "exit", "return", "no" };

        public static Selectable FindBack(GameObject root)
        {
            if (root == null) return null;
            foreach (var name in BackNames)
            {
                foreach (var s in root.GetComponentsInChildren<Button>(false))
                {
                    if (!s.IsInteractable() || !Ui.Visible(s.gameObject)) continue;
                    string n = s.gameObject.name.ToLowerInvariant();
                    string label = Ui.Texts(s.gameObject).ToLowerInvariant();
                    if (n.Contains(name) || label == name) return s;
                }
            }
            return null;
        }
    }
}
