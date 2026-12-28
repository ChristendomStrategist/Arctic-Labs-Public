using System.Collections.Generic;
using com.jutsugames.utilities.SceneLoader;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AccessibleOperatorII
{
    /// <summary>
    /// The loading screen: a tip (title and text) with previous/next buttons,
    /// a progress bar, and a Start button once the city has loaded.
    /// </summary>
    internal class LoadingScreen : Screen, IHelp
    {
        private bool startShown;
        private string lastTip = "";
        private float nextProgress;

        public override string Id { get { return "loading"; } }

        private static TipsSceneLoader L
        {
            get
            {
                var sl = MonoBehaviourSingleton<SceneLoader>.instance;
                return sl != null ? sl.TipsLoader : null;
            }
        }

        public override bool IsActive()
        {
            var l = L;
            if (l == null || !l.gameObject.activeInHierarchy) return false;
            var cg = Priv.Field<CanvasGroup>(l, "loadingScreen");
            return cg != null && cg.gameObject.activeInHierarchy && cg.alpha > 0.5f;
        }

        public override string Title() { return "Loading"; }

        public string Help() { return "Left and Right read other tips. Up and Down read the tip and the buttons, Enter presses a button. Start appears when loading is done; Escape presses it too."; }

        private string Tip()
        {
            // Read from the tip itself: while it fades the texts on screen come and go one by one.
            var tm = L != null ? Priv.Field<com.jutsugames.operator112.UI.totd.TipsManager>(L, "tipsPanel") : null;
            var title = tm != null ? Priv.Field<TextMeshProUGUI>(tm, "tipTitle") : null;
            var desc = tm != null ? Priv.Field<TextMeshProUGUI>(tm, "tipDescription") : null;
            if (title != null && desc != null) return Speech.Join(Ui.Text(title), Ui.Text(desc));
            var l = L;
            var tips = Priv.Field<Component>(l, "tipsPanel");
            if (tips == null) return "";
            var c = tips.transform.Find("contents");
            if (c == null) return Ui.Texts(tips.gameObject);
            return Speech.Join(Ui.Text(c, "TitleText"), Ui.Text(c, "DescContainer"));
        }

        private bool StartVisible()
        {
            var cg = Priv.Field<CanvasGroup>(L, "startBtnCanvas");
            var b = Priv.Field<Button>(L, "startButton");
            return cg != null && cg.alpha > 0.5f && b != null && b.gameObject.activeInHierarchy && b.IsInteractable();
        }

        /// <summary>"The map couldn't be downloaded..." when the city map failed to download.</summary>
        private string DownloadError()
        {
            var e = Priv.Field<GameObject>(L, "downloadError");
            return e != null && e.activeInHierarchy ? Ui.Texts(e) : "";
        }

        private bool errorShown;

        private string Progress()
        {
            var bar = Priv.Field<Slider>(L, "loadingBar");
            if (bar == null || !bar.gameObject.activeInHierarchy) return "";
            var cg = bar.GetComponent<CanvasGroup>();
            if (cg != null && cg.alpha < 0.5f) return "";
            // The game's own line ("Downloading data tile [82/273]") says more than the bar while a map downloads.
            string info = Ui.Text(Priv.Field<TMP_Text>(L, "loadingInfo"));
            info = System.Text.RegularExpressions.Regex.Replace(info, @"\[(\d+)/(\d+)\]\s*\.?", "$1 of $2").Trim().TrimEnd('.', ' ');
            return info.Length > 0 ? info : Mathf.RoundToInt(bar.normalizedValue * 100f) + " percent loaded";
        }

        protected override void Build(List<Item> items)
        {
            var l = L;
            if (l == null) return;
            if (DownloadError().Length > 0) items.Add(new Item("error", DownloadError));
            items.Add(new Item("tip", Tip));
            var panel = l.transform.Find("ButtonsPanel");
            if (panel == null) return;
            foreach (var name in new[] { "PrevButton", "NextButton" })
            {
                var b = Ui.Find<Button>(panel, name);
                if (b == null || !Ui.Visible(b.gameObject)) continue;
                var bb = b;
                items.Add(new Item(name, () => UiItems.LabelOf(bb), () => Page(bb.name)));
            }
            if (StartVisible())
            {
                var s = Priv.Field<Button>(l, "startButton");
                items.Add(new Item("start", () => "Start", () => Ui.Click(s.gameObject)) { Quiet = true });
            }
            var cancelCg = Priv.Field<CanvasGroup>(l, "cancelBtnCanvas");
            var cancel = Priv.Field<Button>(l, "cancelButton");
            if (cancelCg != null && cancelCg.alpha > 0.5f && cancel != null && cancel.gameObject.activeInHierarchy)
                items.Add(new Item("cancel", () => "Cancel", () => Ui.Click(cancel.gameObject)));
            string p = Progress();
            if (p.Length > 0) items.Add(new Item("progress", Progress));
        }

        // A tip fades out and the next one fades in: the buttons are off and the old text still up meanwhile.
        private string pageButton;
        private float pageUntil = -1f, tipUntil = -1f;

        private void Page(string button)
        {
            pageButton = button;
            pageUntil = Time.realtimeSinceStartup + 8f;
            PageTick();
        }

        /// <summary>Presses the waiting Previous or Next as soon as the game takes it, and reads the tip once it has changed.</summary>
        private void PageTick()
        {
            float now = Time.realtimeSinceStartup;
            if (pageUntil > 0f)
            {
                var panel = L != null ? L.transform.Find("ButtonsPanel") : null;
                var b = panel != null ? Ui.Find<Button>(panel, pageButton) : null;
                if (b != null && Ui.Visible(b.gameObject) && b.IsInteractable())
                {
                    pageUntil = -1f;
                    tipUntil = now + 8f;
                    lastTip = Tip();
                    Ui.Click(b.gameObject);
                }
                else if (now > pageUntil) { pageUntil = -1f; Speech.Say("No other tips."); }
                return;
            }
            if (tipUntil < 0f) return;
            string tip = Tip();
            if (tip.Length > 0 && tip != lastTip) { tipUntil = -1f; lastTip = tip; Speech.Say(tip); }
            else if (now > tipUntil) { tipUntil = -1f; Speech.Say(lastTip); }
        }

        protected override bool HandleKeys()
        {
            bool left = Keys.Take(KeyCode.LeftArrow);
            if (left || Keys.Take(KeyCode.RightArrow))
            {
                Page(left ? "PrevButton" : "NextButton");
                return true;
            }
            if (Keys.Take(KeyCode.Escape))
            {
                if (StartVisible()) Ui.Click(Priv.Field<Button>(L, "startButton").gameObject);
                else Speech.Say(Speech.Join("Still loading", Progress(), Items.Exists(x => Equals(x.Key, "cancel")) ? "Cancel is in the list" : ""));
                return true;
            }
            return base.HandleKeys();
        }

        public override void Enter()
        {
            ResetPending();
            startShown = false;
            errorShown = false;
            pageUntil = tipUntil = -1f;
            Index = 0;
            Refresh();
            lastTip = Tip();
            Speech.Say(Speech.Join("Loading", lastTip));
        }

        public override void Tick()
        {
            base.Tick();
            PageTick();
            string err = DownloadError();
            if (!errorShown && err.Length > 0)
            {
                errorShown = true;
                Refresh();
                Index = 0;
                Speech.Say(err);
            }
            if (!startShown && StartVisible())
            {
                startShown = true;
                Refresh();
                int i = Items.FindIndex(x => Equals(x.Key, "start"));
                if (i >= 0) Index = i;
                Speech.Queue("Loading done. Start");
            }
        }
    }
}
