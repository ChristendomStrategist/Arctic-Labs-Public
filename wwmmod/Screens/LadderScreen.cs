using System;
using System.Collections.Generic;
using System.Text;

namespace VI_Millionaire
{
    /// <summary>
    /// The prize ladder: every rung, which one is in play, and what walking away is worth.
    /// </summary>
    /// <remarks>
    /// A sighted player has the whole ladder on screen at all times — fifteen rungs, the current
    /// one lit, and the guaranteed levels picked out in a different colour. It is the strategic
    /// core of the game: whether to risk a question depends entirely on how far above the last
    /// safe level you are.
    ///
    /// The old mod never read it. It patched the button that opens the ladder overlay, but only
    /// to block that button while paused — it never read the thing the button reveals. The only
    /// money information available was two hotkeys reading one number each.
    ///
    /// One deliberate omission: this screen does not claim to know which rungs are guaranteed
    /// unless the game exposes a flag saying so. A wrong guarantee is worse than none — it would
    /// tell a player they have banked money they have not banked, and they would gamble on the
    /// strength of it. See <see cref="SafeLevelFlag"/>.
    /// </remarks>
    public sealed class LadderScreen : AccessScreen
    {
        public static readonly LadderScreen Instance = new LadderScreen();

        /// <summary>
        /// The game does not mark guaranteed levels in a way the mod can read.
        /// </summary>
        /// <remarks>
        /// Checked against the real assembly: a rung is a <c>StepContainer</c>, whose entire
        /// contents are <c>mSelection</c>, <c>mValidation</c>, <c>mEuro</c>, <c>mAllTextColor</c>
        /// and <c>mValue</c> — images, a colour array and the amount. Nothing distinguishes a safe
        /// level; the game draws that distinction with colours applied elsewhere.
        ///
        /// So safe levels are not announced at all. The list is kept because a later game version
        /// may add such a flag, and the lookup costs nothing when it finds none.
        /// </remarks>
        private static readonly string[] SafeLevelFields =
        {
            "mSafe", "mGuaranteed", "mCheckpoint", "mSecure", "mIsSafe", "mPalier"
        };

        /// <summary>How long a self-raised ladder holds its announcement back.</summary>
        /// <remarks>
        /// Comfortably longer than the roughly one second a logged round shows between the pyramid
        /// rising and the lifeline strip appearing, so the common case resolves before it fires.
        /// </remarks>
        private const float DeferSeconds = 1.5f;

        private float deferAnnounceUntil;
        private int deferredFrom = -1;

        private LadderScreen()
        {
        }

        public override string Name
        {
            get { return Loc.Get(Str.PrizeLadder); }
        }

        public override bool StillValid
        {
            get { return Gameplay.InGame; }
        }

        /// <summary>
        /// The one screen here that genuinely owns its arrows. The game draws the ladder but puts
        /// no cursor on it — there is nothing to walk it with and so nothing to collide with.
        /// </summary>
        public override bool OwnsCursor
        {
            get { return true; }
        }

        /// <summary>Fifteen rungs, but they are numbers — typing letters would match nothing.</summary>
        public override bool SupportsTypeahead
        {
            get { return false; }
        }

        public override IEnumerable<string> ExtraKeyHelp
        {
            get
            {
                yield return "Up and down walk the ladder. Home and End jump to the lowest and highest rung";
                yield return "Escape closes the ladder";
            }
        }

        public void Toggle()
        {
            if (ScreenStack.IsOpen(this)) { ScreenStack.Close(this); return; }
            OpenAtCurrentRung();
        }

        /// <param name="announce">
        /// False when the game raised the ladder by itself rather than the player asking for it.
        /// The screen takes focus immediately either way — the arrows have to work — but holds its
        /// announcement briefly, and drops it entirely if the lifeline strip turns out to be what
        /// was actually coming. <see cref="Tick"/> has the reasoning.
        /// </param>
        public void OpenAtCurrentRung(bool announce = true)
        {
            List<Gameplay.Rung> rungs = Gameplay.Ladder();
            if (rungs.Count == 0)
            {
                if (announce) Speech.Say(Loc.Get(Str.LadderEmpty), SpeechPriority.High);
                return;
            }

            // Start on the rung being played for rather than at the bottom, so the first thing
            // the player hears is where they actually are.
            int start = 0;
            for (int i = 0; i < rungs.Count; i++)
            {
                if (rungs[i].IsCurrent) { start = i; break; }
            }

            deferAnnounceUntil = announce ? 0f : Now() + DeferSeconds;
            deferredFrom = start;

            ScreenStack.Push(this, start);
        }

        /// <summary>
        /// Emits a held-back announcement, or throws it away if the lifelines took over.
        /// </summary>
        /// <remarks>
        /// The pyramid rising is not, on this game, a request to read the prize ladder. A logged
        /// round has it going up on the lifeline key every time, about a second ahead of the
        /// lifeline strip, and never once by itself — so announcing on sight meant pressing that
        /// key read out the whole ladder before reaching the lifelines the player wanted.
        ///
        /// Waiting instead is a judgement about intent, so it is kept to what can be justified:
        /// focus moves immediately, nothing is suppressed permanently, and a ladder that really is
        /// where the player meant to be still announces itself a moment later. Moving the cursor
        /// in the meantime speaks for itself and cancels the wait.
        /// </remarks>
        public override void Tick()
        {
            if (deferAnnounceUntil <= 0f) return;

            // The lifelines arrived: this was their animation all along.
            if (ScreenStack.IsOpen(LifelineScreen.Instance)) { deferAnnounceUntil = 0f; return; }

            // The player moved, which announced the new rung and made a heading redundant.
            if (SelectedIndex != deferredFrom) { deferAnnounceUntil = 0f; return; }

            if (Now() < deferAnnounceUntil) return;

            deferAnnounceUntil = 0f;
            AnnounceContext();
        }

        private static float Now()
        {
            try { return UnityEngine.Time.realtimeSinceStartup; }
            catch { return 0f; }
        }

        public override void Rebuild()
        {
            Items.Clear();

            List<Gameplay.Rung> rungs = Gameplay.Ladder();
            object controller = Gameplay.Controller;
            System.Collections.IList steps = GameReflect.GetList(controller, "mSteps");

            for (int i = 0; i < rungs.Count; i++)
            {
                Gameplay.Rung rung = rungs[i];

                string status = "";
                if (rung.IsCurrent) status = Loc.Get(Str.CurrentLevel);

                bool? safe = SafeLevelFlag(steps, rung.Index);
                if (safe.HasValue && safe.Value)
                {
                    status = MenuHelper.Join(status, Loc.Get(Str.SafeLevel));
                }

                Items.Add(new AccessItem
                {
                    Label = rung.Text,
                    Status = status,
                    Tag = rung.Index,
                    GameIndex = rung.Index
                });
            }
        }

        /// <summary>
        /// Reading the ladder does not move anything in the game — the overlay is the game's own
        /// and the mod is only describing it, so there is no index to push down.
        /// </summary>
        protected override void ApplySelection(int index)
        {
        }

        protected override bool ActivateCurrent()
        {
            // Nothing to activate; a rung is information, not a control.
            AnnounceCurrent(SpeechPriority.High);
            return true;
        }

        protected override void AnnounceOpen()
        {
            // Held back when the game raised the ladder by itself; Tick decides whether it is ever
            // said. Opening silently is not the same as never announcing.
            if (deferAnnounceUntil > 0f) return;

            Speech.Say(MenuHelper.Join(Name, Summary(), DescribeCurrent()), SpeechPriority.High);
        }

        public override void AnnounceContext()
        {
            Speech.Say(MenuHelper.Join(Name, Summary(), DescribeCurrent()), SpeechPriority.High);
        }

        /// <summary>"Question 7 of 15. Playing for 16,000. Walk away with 8,000."</summary>
        public string Summary()
        {
            StringBuilder sb = new StringBuilder();

            int number = Gameplay.QuestionNumber();
            int total = Gameplay.LadderSize();
            if (number > 0 && total > 0)
            {
                // "Question" plus "7 of 15", so the player hears how far through the ladder they
                // are rather than a bare rung number with nothing to measure it against.
                sb.Append(Loc.Get(Str.Question)).Append(' ').Append(Loc.Format(Str.PositionOf, number, total));
            }

            string playingFor = Gameplay.CurrentPrize();
            if (!string.IsNullOrEmpty(playingFor))
            {
                if (sb.Length > 0) sb.Append(". ");
                sb.Append(Loc.Format(Str.PlayingFor, playingFor));
            }

            string walkAway = Gameplay.WalkAwayPrize();
            if (sb.Length > 0) sb.Append(". ");
            sb.Append(string.IsNullOrEmpty(walkAway)
                ? Loc.Get(Str.GuaranteedNothing)
                : Loc.Format(Str.Guaranteed, walkAway));

            return sb.ToString();
        }

        /// <summary>
        /// Whether the game marks this rung as a guaranteed level.
        /// </summary>
        /// <returns>
        /// Null when the game exposes no such flag, which is treated as "do not mention safe
        /// levels at all" rather than "not safe".
        /// </returns>
        private static bool? SafeLevelFlag(System.Collections.IList steps, int index)
        {
            if (steps == null || index < 0 || index >= steps.Count) return null;

            object step = steps[index];
            if (step == null) return null;

            for (int i = 0; i < SafeLevelFields.Length; i++)
            {
                object value = GameReflect.GetMember(step, SafeLevelFields[i]);
                if (value is bool) return (bool)value;
            }

            return null;
        }
    }
}
