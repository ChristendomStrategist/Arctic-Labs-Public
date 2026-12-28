using System;
using System.Collections.Generic;
using System.Text;

namespace VI_Millionaire
{
    /// <summary>
    /// The lifelines, and — the part that was missing — which of them are still there.
    /// </summary>
    /// <remarks>
    /// The old mod read the highlighted lifeline's enum name and nothing else, so the player
    /// heard "Lifeline selected: FIFTY_FIFTY" whether that lifeline was available or had been
    /// spent ten questions ago. Selecting a used one produced the identical announcement followed
    /// by nothing happening, and there was no way to survey what was left before committing.
    ///
    /// Two smaller fixes come with it. The enum name went to the screen reader raw, and most
    /// readers spell an all-caps token out letter by letter — "eff eye eff tee wye underscore
    /// eff eye eff tee wye" — so names now go through <see cref="MenuHelper.Humanize"/>. And the
    /// word "selected" was used for merely moving the cursor onto a lifeline, which on a screen
    /// where selection is irreversible is actively dangerous phrasing.
    /// </remarks>
    public sealed class LifelineScreen : AccessScreen
    {
        public static readonly LifelineScreen Instance = new LifelineScreen();

        private LifelineScreen()
        {
        }

        public override string Name
        {
            get { return Loc.Get(Str.Lifelines); }
        }

        public override bool StillValid
        {
            get { return Gameplay.InGame && Gameplay.InLifelineContext(); }
        }

        public override bool SupportsTypeahead
        {
            get { return false; }
        }

        /// <summary>The lifeline strip runs across the screen, so left and right move along it.</summary>
        public override bool HorizontalNavigation
        {
            get { return true; }
        }

        /// <summary>Escape backs out of lifeline selection in the game, not in the mod.</summary>
        public override bool ClosesOnBack
        {
            get { return false; }
        }

        public override IEnumerable<string> ExtraKeyHelp
        {
            get
            {
                yield return "Left and right move along the lifelines. Enter uses the one in focus";
                yield return "Backspace goes back to the answers without spending one";
                yield return "J reads every lifeline and whether it is still available";
            }
        }

        /// <summary>
        /// Backspace leaves the lifeline strip without using anything.
        /// </summary>
        /// <remarks>
        /// The game's own way out is the same key that opened it, which is fine once you know it
        /// and unguessable until you do — and getting it wrong on this screen spends a lifeline.
        /// A dedicated "go back" key is the convention every other screen in this mod follows.
        ///
        /// It works by putting the strip's highlight away, which is also what the mod reads to
        /// decide whether the player is in the lifelines at all, so the screen closes and the
        /// question board comes back. The pyramid goes down with it because the two rise together.
        ///
        /// What this deliberately does not do is call <c>AnswerStep.LifelineSelectionButton</c>.
        /// Those <c>*Button</c> methods are the game's per-frame input handlers — they read the
        /// keyboard themselves, so invoking one does nothing unless that key is already down, and
        /// the one that looks like the way out may well be the one that spends the lifeline.
        /// </remarks>
        public override bool HandleKey(AccessKey key)
        {
            if (key.Code == UnityEngine.KeyCode.Backspace && key.Plain && !Typeahead.HasActiveSearch)
            {
                LeaveLifelines();
                return true;
            }

            return base.HandleKey(key);
        }

        private void LeaveLifelines()
        {
            object controller = Gameplay.Controller;

            if (controller != null)
            {
                GameReflect.Invoke(controller, "HideLifelineHighlight");
                GameReflect.Invoke(controller, "HidePyramid");
            }

            // Closed here rather than left to the watcher, so the player hears the answer board
            // come back on the keypress instead of whenever the highlight finishes fading.
            ScreenStack.Close(this, announce: false);

            if (ScreenStack.IsOpen(QuestionScreen.Instance)) QuestionScreen.Instance.AnnounceBoard();
        }

        public void OpenOrRefresh()
        {
            if (ScreenStack.IsOpen(this)) { Refresh(); return; }

            int highlighted = Gameplay.HighlightedLifelineByImage();
            if (highlighted < 0) highlighted = Gameplay.HighlightedLifeline();
            ScreenStack.Push(this, highlighted < 0 ? 0 : highlighted);
        }

        public override void Rebuild()
        {
            Items.Clear();

            List<Gameplay.LifelineSlot> slots = Gameplay.Lifelines();

            for (int i = 0; i < slots.Count; i++)
            {
                Gameplay.LifelineSlot slot = slots[i];

                Items.Add(new AccessItem
                {
                    Label = slot.Name,
                    Status = slot.Available ? Loc.Get(Str.LifelineAvailable) : Loc.Get(Str.LifelineUsed),
                    Enabled = slot.Available,
                    DisabledReason = Loc.Get(Str.LifelineUsed),
                    Tag = slot.Name,
                    GameIndex = slot.Index
                });
            }
        }

        protected override void ApplySelection(int index)
        {
            AccessItem item = Current;
            if (item == null) return;
            Gameplay.SetHighlightedLifeline(item.GameIndex);
        }

        /// <summary>
        /// A used lifeline is stopped here with a spoken reason rather than being passed to the
        /// game, which would silently do nothing. An available one falls through to the game,
        /// which reads the same index we just wrote.
        /// </summary>
        protected override bool ActivateCurrent()
        {
            AccessItem item = Current;
            if (item == null) return false;

            if (!item.Enabled)
            {
                Speech.Say(MenuHelper.Join(item.Label, Loc.Get(Str.LifelineUsed)), SpeechPriority.High);
                return true;
            }

            return false;
        }

        protected override void AnnounceOpen()
        {
            Speech.Say(MenuHelper.Join(Name, DescribeCurrent()), SpeechPriority.High);
        }

        /// <summary>Every lifeline and its state, for the J key.</summary>
        public static void AnnounceAvailability()
        {
            List<Gameplay.LifelineSlot> slots = Gameplay.Lifelines();

            if (slots.Count == 0)
            {
                Speech.Say(Loc.Get(Str.LifelineNone), SpeechPriority.High);
                return;
            }

            StringBuilder sb = new StringBuilder();
            sb.Append(Loc.Get(Str.Lifelines));

            int availableCount = 0;

            for (int i = 0; i < slots.Count; i++)
            {
                sb.Append(". ").Append(slots[i].Name).Append(", ");
                sb.Append(slots[i].Available ? Loc.Get(Str.LifelineAvailable) : Loc.Get(Str.LifelineUsed));
                if (slots[i].Available) availableCount++;
            }

            if (availableCount == 0) sb.Append(". ").Append(Loc.Get(Str.LifelineNone));

            Speech.Say(sb.ToString(), SpeechPriority.High);
        }

        /// <summary>Follows the game when it moves the lifeline highlight without us.</summary>
        public void FollowGameHighlight()
        {
            int highlighted = Gameplay.HighlightedLifelineByImage();
            if (highlighted < 0) highlighted = Gameplay.HighlightedLifeline();
            if (highlighted < 0) return;

            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].GameIndex != highlighted) continue;
                if (i == SelectedIndex) return;

                SelectedIndex = i;
                AnnounceCurrent();
                return;
            }
        }
    }
}
