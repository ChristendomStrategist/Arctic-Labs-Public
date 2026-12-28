using System;
using System.Collections.Generic;
using Call911.General;
using UnityEngine;
using UnityEngine.UI;

namespace AccessibleOperator
{
    /// <summary>The game's message box: text, OK/Cancel, sometimes a city list.</summary>
    internal class PopupScreen : Screen
    {
        public override string Id { get { return "popup"; } }

        private static PopUpManager P { get { return PopUpManager.instance; } }

        public override bool IsActive()
        {
            var p = P;
            return p != null && p.alertPanel != null && p.alertPanel.activeInHierarchy;
        }

        private string lastText;

        public override string Title()
        {
            return Message();
        }

        private string Message()
        {
            var p = P;
            string s = Ui.Text(p.popUpText);
            if (p.slot != null && p.slot.activeInHierarchy)
            {
                string slot = Ui.Texts(p.slot);
                // The slot can echo the message itself; read it once.
                if (slot.Length > 0 && slot.IndexOf(s, StringComparison.OrdinalIgnoreCase) < 0) s = Speech.Join(s, slot);
                else if (slot.Length > s.Length) s = slot;
            }
            // "You have some invalid teams!" names none; say which and why.
            if (s.Length > 0 && string.Equals(Speech.Clean(Ui.Text(P.popUpText)), GameInfo.L("popup.message.invalidTeams"), StringComparison.OrdinalIgnoreCase))
                s = Speech.Join(s, ManagementScreen.InvalidTeamsText());
            return s;
        }

        /// <summary>Spoken before the box's buttons were live: focus moves to the first one when they appear.</summary>
        private bool noButtonYet;

        public override void Enter()
        {
            base.Enter();
            lastText = Ui.Text(P.popUpText);
        }

        public override void Tick()
        {
            // The game reuses the open box for the next message.
            string t = Ui.Text(P.popUpText);
            if (t != lastText) { lastText = t; Index = 0; Refresh(); Announce(true); }
            else if (noButtonYet && Index <= 1)
            {
                // The buttons and their labels can come a frame or two after the message.
                Refresh();
                int d = DefaultIndex();
                if (d > 0 && LabelReady(Items[d].Text()))
                {
                    noButtonYet = false;
                    Index = d;
                    Speech.Queue(Current.Text());
                }
            }
            base.Tick();
        }

        protected override void Build(List<Item> items)
        {
            var p = P;
            items.Add(new Item("msg", Message));
            if (p.citiesListView != null && p.citiesListView.activeInHierarchy)
                UiItems.Collect(p.citiesListView, items);
            if (p.confirmButton != null && p.confirmButton.gameObject.activeInHierarchy)
                items.Add(UiItems.ForSelectable(p.confirmButton));
            if (p.cancelButton != null && p.cancelButton.gameObject.activeInHierarchy)
                items.Add(UiItems.ForSelectable(p.cancelButton));
        }

        protected override void Announce(bool withTitle)
        {
            // Message, then the focused button, so Enter's effect is known.
            Index = DefaultIndex();
            string msg = Message(), button = Index > 0 ? Current.Text() : "";
            if (!LabelReady(button)) button = "";
            noButtonYet = button.Length == 0;
            Speech.Say(Speech.Join(msg, button));
        }

        /// <summary>
        /// Focus starts on the first button, except on the quit duty box: once reports
        /// closed by themselves, a habitual Escape opened it with Ok focused, and one
        /// Enter would have thrown the shift away.
        /// </summary>
        private int DefaultIndex()
        {
            if (Items.Count < 2 || Items[1].Activate == null) return 0;
            var p = P;
            if (p.cancelButton != null && string.Equals(Speech.Clean(Ui.Text(p.popUpText)), GameInfo.L("popup.message.quitDuty"), StringComparison.OrdinalIgnoreCase))
            {
                int c = Items.FindIndex(x => Equals(x.Key, p.cancelButton));
                if (c > 0) return c;
            }
            return 1;
        }

        /// <summary>
        /// The game fills in the button's own label a frame after the box opens; until
        /// then the nearest text it finds is the message itself (the hire box said its
        /// question and never "Ok").
        /// </summary>
        private bool LabelReady(string label)
        {
            string b = Speech.Clean(label);
            return b.Length > 0 && !string.Equals(b, Speech.Clean(Message()), StringComparison.OrdinalIgnoreCase)
                && !string.Equals(b, Speech.Clean(Ui.Text(P.popUpText)), StringComparison.OrdinalIgnoreCase);
        }

        protected override bool HandleKeys()
        {
            if (Keys.Take(KeyCode.Escape))
            {
                var p = P;
                var b = p.cancelButton != null && p.cancelButton.gameObject.activeInHierarchy ? p.cancelButton : p.confirmButton;
                if (b != null && b.gameObject.activeInHierarchy) Ui.Click(b);
                return true;
            }
            return base.HandleKeys();
        }
    }

    /// <summary>Loading box and tip of the day.</summary>
    internal class LoaderScreen : Screen
    {
        public override string Id { get { return "loader"; } }
        private static TipManager T { get { return TipManager.instance; } }
        private string lastLoader = "";

        public override bool IsActive()
        {
            var t = T;
            return t != null && ((t.loader != null && t.loader.activeInHierarchy) || (t.tip != null && t.tip.activeInHierarchy));
        }

        public override string Title()
        {
            var t = T;
            if (t.loader != null && t.loader.activeInHierarchy) return Ui.Text(t.loaderText);
            return "Tip";
        }

        public override void Enter()
        {
            lastLoader = Title();
            base.Enter();
        }

        public override void Tick()
        {
            string l = Title();
            if (l != lastLoader)
            {
                bool done = l == "Tip" && lastLoader != "Tip" && lastLoader.Length > 0;
                lastLoader = l;
                if (done)
                {
                    // Loading finished; the tip stays up with Continue. Put focus there.
                    Refresh();
                    var t = T;
                    int i = Items.FindIndex(x => Equals(x.Key, t.closeTipButton));
                    if (i >= 0) Index = i;
                    Speech.Say(Speech.Join("Loading complete", Current != null ? Current.Text() : ""));
                }
                else Speech.Say(l);
            }
            base.Tick();
        }

        protected override void Build(List<Item> items)
        {
            var t = T;
            if (t.tip != null && t.tip.activeInHierarchy)
            {
                items.Add(new Item("tip", TipText));
                foreach (var b in new[] { t.prevTipButton, t.nextTipButton, t.closeTipButton })
                    if (b != null && b.gameObject.activeInHierarchy) items.Add(UiItems.ForSelectable(b));
            }
            if (t.abortButton != null && t.abortButton.gameObject.activeInHierarchy)
                items.Add(UiItems.ForSelectable(t.abortButton));
            if (items.Count == 0) items.Add(new Item("wait", () => ""));
        }

        private static string TipText()
        {
            var t = T;
            return Speech.HeadAndBody(Ui.Text(t.tipTitle), Ui.Text(t.tipDesc));
        }

        protected override void ActivateCurrent()
        {
            base.ActivateCurrent();
            // Next/previous tip replace the text in place.
            if (T.tip != null && T.tip.activeInHierarchy && Current != null && !(Current.Key is string))
                Speech.Queue(TipText());
        }

        protected override bool HandleKeys()
        {
            var t = T;
            // Escape closes the tip once loading is done. It used to reach the game, which
            // opened "quit to the menu?" behind the tip.
            if (Keys.Take(KeyCode.Escape))
            {
                var close = t.closeTipButton;
                if (t.tip != null && t.tip.activeInHierarchy && close != null && close.gameObject.activeInHierarchy && close.IsInteractable())
                    Ui.Click(close);
                else Speech.Say("Still loading.");
                return true;
            }
            // Left and Right page through the tips like the Previous and Next buttons.
            if (t.tip != null && t.tip.activeInHierarchy)
            {
                foreach (var pair in new[] { new { Key = KeyCode.LeftArrow, Button = t.prevTipButton }, new { Key = KeyCode.RightArrow, Button = t.nextTipButton } })
                {
                    if (!Keys.Take(pair.Key)) continue;
                    if (pair.Button != null && pair.Button.gameObject.activeInHierarchy && pair.Button.IsInteractable())
                    {
                        Ui.Click(pair.Button);
                        Speech.Say(TipText());
                    }
                    else Speech.Say(pair.Key == KeyCode.LeftArrow ? "First tip." : "Last tip.");
                    return true;
                }
            }
            return base.HandleKeys();
        }
    }

    /// <summary>Tutorial message waiting for OK (or the "skip?" question).</summary>
    internal class TutorialScreen : Screen
    {
        public override string Id { get { return "tutorial"; } }
        private static TutorialManager M { get { return TutorialManager.instance; } }

        public override bool IsActive()
        {
            var m = M;
            return m != null && m.gameObject.activeInHierarchy && m.state != TutorialManager.TUTORIAL_PHASE.OFF
                && Ui.Visible(Priv.TutorialOk(m));
        }

        public override string Title() { return Tutorial.Text(); }

        protected override void Build(List<Item> items)
        {
            var m = M;
            items.Add(new Item("text", Tutorial.Text));
            var ok = Priv.TutorialOk(m);
            var skip = Priv.TutorialSkip(m);
            if (ok != null && ok.gameObject.activeInHierarchy) items.Add(UiItems.ForSelectable(ok));
            if (skip != null && skip.gameObject.activeInHierarchy) items.Add(UiItems.ForSelectable(skip));
        }

        public override void Enter()
        {
            Index = 0;
            Refresh();
            Index = Items.Count > 1 ? 1 : 0;
            Speech.Say(Speech.Join("Tutorial", Tutorial.Text(), Current != null && Index > 0 ? Current.Text() : ""));
            Tutorial.MarkSpoken();
        }

        public override void Tick()
        {
            // OK moves to the next step in the same panel: read the new text.
            if (Tutorial.Changed)
            {
                Refresh();
                Index = Items.Count > 1 ? 1 : 0;
                Speech.Say(Speech.Join(Tutorial.Text(), Current != null && Index > 0 ? Current.Text() : ""));
                Tutorial.MarkSpoken();
            }
            base.Tick();
        }

        protected override bool HandleKeys()
        {
            // The call tutorial teaches "O repeats the options" while its own box is up.
            var call = Conversations.Active();
            if (call != null && Keys.Take(KeyCode.O))
            {
                string opts = Conversations.OptionsText(call);
                Speech.Say(opts.Length > 0 ? opts : "No options right now.");
                return true;
            }
            // Escape here used to reach the game, which closed the report or asked to quit the duty.
            if (Keys.Take(KeyCode.Escape))
            {
                Speech.Say(Speech.Join("Tutorial message", Items.Count > 1 ? "Enter on OK goes on" : ""));
                return true;
            }
            return base.HandleKeys();
        }
    }
}
