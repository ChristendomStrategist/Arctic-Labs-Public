using System;

namespace VI_Millionaire
{
    /// <summary>
    /// The loading screen: the tips it cycles through, and the prompt to press a key.
    /// </summary>
    /// <remarks>
    /// Reported from a played run as two separate silences, and the second one is the worse of
    /// the two. The game finishes loading and waits, showing "press any key to continue" — and to
    /// a blind player nothing at all has happened. There is no sound, no announcement, and no way
    /// to tell a game that is still loading from one that has been waiting for thirty seconds.
    /// The only way to find out is to press something and see.
    ///
    /// The tips are the other half. They are genuine game advice, cycled on a timer, and a
    /// sighted player reads them for free while they wait. They were never read out.
    ///
    /// This is not a menu — there is nothing to navigate and exactly one key does anything — so
    /// it announces rather than modelling a cursor. It stays a screen so that "where am I" and
    /// repeat work here as they do everywhere else, which on a screen with no other feedback is
    /// worth more than usual.
    /// </remarks>
    public sealed class LoadScreenReader : AccessScreen
    {
        public static readonly LoadScreenReader Instance = new LoadScreenReader();

        private object host;

        /// <summary>The tip last spoken, so the cycle does not re-read the one already given.</summary>
        private string lastTip = "";

        /// <summary>Whether the "press a key" prompt has been announced for this load.</summary>
        private bool continueAnnounced;

        /// <summary>Set while re-opening across a scene change, which is not worth announcing.</summary>
        private bool suppressOpenAnnounce;

        private LoadScreenReader()
        {
        }

        public override string Name
        {
            get { return Loc.Get(Str.Loading); }
        }

        public override bool StillValid
        {
            get { return GameReflect.Alive(host) && IsShowing(); }
        }

        /// <summary>Nothing to close: the only way out is the key the game is waiting for.</summary>
        public override bool ClosesOnBack
        {
            get { return false; }
        }

        public override bool SupportsTypeahead
        {
            get { return false; }
        }

        public override System.Collections.Generic.IEnumerable<string> ExtraKeyHelp
        {
            get { yield return "Space repeats the current tip"; }
        }

        public void OpenOrRefresh(object loadScreen)
        {
            host = loadScreen;
            lastTip = "";
            continueAnnounced = false;

            if (ScreenStack.IsOpen(this)) { Refresh(); return; }
            ScreenStack.Push(this);
        }

        /// <summary>
        /// Brings the reader back after a scene change, if the game is still loading.
        /// </summary>
        /// <remarks>
        /// The loading screen is the one screen in the game that spans a scene load — that is what
        /// it is for — and the mod wipes every screen when a scene initialises. So the reader was
        /// closed halfway through the load, its per-frame watch stopped with it, and the "press a
        /// key to continue" prompt it exists to catch was never announced: a logged round shows the
        /// scene arriving 46 seconds before the first question, with the mod silent for all of it.
        ///
        /// Read from <c>LoadScreen.sInstance</c> rather than from the host this screen was holding,
        /// because the reset has already cleared that.
        /// </remarks>
        public void ReopenIfShowing()
        {
            object loadScreen = GameReflect.GetStatic<object>("LoadScreen", "sInstance");
            if (!MenuFlow.IsShowing(loadScreen)) return;

            host = loadScreen;
            lastTip = "";
            continueAnnounced = false;

            // Pushed without the opening announcement: the player has already been told the game
            // is loading, and a scene arriving is not news to them. A single load crosses three
            // scenes on this game, so without this the word "Loading" is simply said four times.
            if (ScreenStack.IsOpen(this)) return;

            suppressOpenAnnounce = true;
            try { ScreenStack.Push(this); }
            finally { suppressOpenAnnounce = false; }
        }

        public void CloseFromGame()
        {
            lastTip = "";
            continueAnnounced = false;
            if (ScreenStack.IsOpen(this)) ScreenStack.Close(this, announce: false);
        }

        /// <summary>
        /// Watches for a new tip and for the game becoming ready to continue.
        /// </summary>
        /// <remarks>
        /// Polled rather than hooked because the two things worth saying here happen on the game's
        /// own timers rather than at a call the mod could attach to: <c>ChangeTips</c> is driven by
        /// a coroutine, and <c>mCanNext</c> simply becomes true when loading finishes. Watching the
        /// state directly reports both on the frame they happen, and costs two field reads.
        /// </remarks>
        public override void Tick()
        {
            if (host == null) return;

            AnnounceReadyToContinue();
            AnnounceNewTip();
        }

        /// <summary>
        /// Says once that the game is waiting for a key.
        /// </summary>
        /// <remarks>
        /// Latched, because <c>mCanNext</c> stays true for as long as the game waits and this runs
        /// every frame.
        ///
        /// The mod's own wording, not the game's label, and that is a reversal. The label was used
        /// on the reasoning that it names whichever button this platform actually wants, which is
        /// better than the mod guessing — except that on the first load of a session the game has
        /// not applied the player's language yet, and an English player is read "Weiter mit
        /// beliebiger Knopf". Later loads say it in English, so the prompt changes language
        /// halfway through a session.
        ///
        /// The rule that game-authored text is never translated exists to protect content —
        /// question bodies, answers, prize amounts. This prompt has no content to protect: both
        /// wordings say press any button, and one of them is in a language the player is not
        /// playing in.
        /// </remarks>
        private void AnnounceReadyToContinue()
        {
            if (continueAnnounced) return;
            if (!GameReflect.Get(host, "mCanNext", false)) return;

            continueAnnounced = true;

            Speech.Say(Loc.Get(Str.PressAnyKey), SpeechPriority.High);
        }

        /// <summary>
        /// Reads a tip when it changes, at low priority.
        /// </summary>
        /// <remarks>
        /// Low, deliberately. Tips are worth having but they arrive on a timer the player does not
        /// control, and one must never cut off the announcement that the game is ready — which is
        /// the one thing on this screen they are waiting for.
        /// </remarks>
        private void AnnounceNewTip()
        {
            if (!AccessSettings.AnnounceLoadingTips) return;

            string tip = GameReflect.TextField(host, "mTipsText");
            if (string.IsNullOrEmpty(tip) || tip == lastTip) return;

            lastTip = tip;
            Speech.Say(tip, SpeechPriority.Low);
        }

        public override void Rebuild()
        {
            Items.Clear();
            if (host == null) return;

            string tip = GameReflect.TextField(host, "mTipsText");
            if (string.IsNullOrEmpty(tip)) return;

            Items.Add(new AccessItem
            {
                Label = tip,
                Tag = "tip",
                GameIndex = 0
            });
        }

        protected override void AnnounceOpen()
        {
            if (suppressOpenAnnounce) return;

            // Just that loading has started. The tip is left to Tick, which will read it as soon
            // as the game has put one there — announcing here would usually catch an empty label.
            Speech.Say(Name, SpeechPriority.High);
        }

        public override void AnnounceContext()
        {
            AccessItem item = Current;

            Speech.Say(MenuHelper.Join(
                Name,
                item == null ? "" : item.Label,
                GameReflect.Get(host, "mCanNext", false) ? ContinuePrompt() : ""),
                SpeechPriority.High);
        }

        public override void DescribeInFull()
        {
            Refresh();
            AnnounceContext();
        }

        /// <summary>The mod's own wording — see <see cref="AnnounceReadyToContinue"/>.</summary>
        private string ContinuePrompt()
        {
            return Loc.Get(Str.PressAnyKey);
        }

        protected override void OnReset()
        {
            host = null;
            lastTip = "";
            continueAnnounced = false;
        }

        /// <summary>Whether the loading screen is still up.</summary>
        private bool IsShowing()
        {
            return MenuFlow.IsShowing(host);
        }
    }
}
