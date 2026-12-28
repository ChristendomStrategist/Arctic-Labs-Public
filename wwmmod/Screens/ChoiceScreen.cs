using System;
using System.Collections;
using System.Collections.Generic;

namespace VI_Millionaire
{
    /// <summary>
    /// The game's simple option lists — mode, difficulty, and the timer on/off screen.
    /// </summary>
    /// <remarks>
    /// <c>SimpleChoice</c> and <c>SimpleOption</c> are two game classes with the same shape: an
    /// index, an old index, and an array of containers each holding a label and a data value. One
    /// screen class serves both, constructed with the field names that differ.
    ///
    /// Three faults are fixed here. The old code compared <c>mCurrentSelected</c> against
    /// <c>mOldSelected</c> — the game's own bookkeeping — to decide whether to speak, which fails
    /// in both directions depending on when the game updates it: either the entry is announced
    /// twice or never. Two separate patches on <c>SimpleOption</c> both spoke, with two different
    /// guards, so the same entry could stutter. And the screen banner was spoken with an
    /// interrupt immediately before the first entry, so the banner was always cut off mid-word.
    ///
    /// The screen now announces once, from one place, and the banner and the first entry go out
    /// as a single utterance.
    /// </remarks>
    public sealed class ChoiceScreen : AccessScreen
    {
        /// <summary>The mode-and-difficulty list.</summary>
        public static readonly ChoiceScreen SimpleChoice =
            new ChoiceScreen("SimpleChoice", "mGameplayChoices", "mCurrentSelected");

        /// <summary>The timer and gameplay-option list.</summary>
        public static readonly ChoiceScreen SimpleOption =
            new ChoiceScreen("SimpleOption", "mGameplayChoices", "mCurrentSelected");

        private readonly string gameTypeName;
        private readonly string listField;
        private readonly string indexField;

        private object host;
        private string title;

        /// <summary>Last raw game index written to the log, so a move is recorded once.</summary>
        private int lastLoggedIndex = -1;

        private ChoiceScreen(string gameTypeName, string listField, string indexField)
        {
            this.gameTypeName = gameTypeName;
            this.listField = listField;
            this.indexField = indexField;
        }

        public override string Name
        {
            get { return string.IsNullOrEmpty(title) ? MenuHelper.Humanize(gameTypeName) : title; }
        }

        /// <summary>
        /// Live only while the gameplay menu is actually showing this list.
        /// </summary>
        /// <remarks>
        /// Mode, difficulty, the pack picker and the candidate carousel are all children of
        /// <c>MenuGameplay</c> and all exist at the same time. Keeping them open together is what
        /// let one screen's keys be answered by another. See PackSelectionScreen.StillValid.
        /// </remarks>
        public override bool StillValid
        {
            get { return GameReflect.IsLive(host) && MenuFlow.IsShowingSubStep(host); }
        }

        public override bool ClosesOnBack
        {
            get { return false; }
        }

        public void OpenOrRefresh(object instance)
        {
            host = instance;
            title = ReadTitle(instance);

            LogContents();

            if (ScreenStack.IsOpen(this)) { Refresh(); return; }
            ScreenStack.Push(this);
        }

        /// <summary>
        /// Writes out what this list actually contains, once per visit.
        /// </summary>
        /// <remarks>
        /// Added to settle quick mode after two wrong guesses, and kept because it did. The dump
        /// showed the difficulty list holding two entries — NORMAL and EASY — with <c>ADULT_FAST</c>
        /// alongside them as a fully populated container: text <c>QUICK</c>, value
        /// <c>ADULT_FAST</c>, and <c>drawn=False</c>. Listing it from that container made the mod
        /// announce a third option that the game's own cursor then refused to visit, because the
        /// game navigates the array and quick mode is not in it.
        ///
        /// So the mod no longer invents that row: a menu entry a blind player is told about and
        /// cannot reach is worse than one they are not told about. What is missing is how the game
        /// puts quick mode into play at all, and this line is what will show it — if the array ever
        /// comes back with three entries, that is the answer.
        /// </remarks>
        private void LogContents()
        {
            if (!AccessSettings.VerboseLogging || host == null) return;

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append("[choices] ").Append(gameTypeName).Append(' ').Append(title).Append(" —");

            IList containers = GameReflect.GetList(host, listField);
            sb.Append(" array=").Append(containers == null ? -1 : containers.Count);

            if (containers != null)
            {
                for (int i = 0; i < containers.Count; i++)
                {
                    // drawn is reported for the ordinary entries too, which the first version of
                    // this line failed to do. It logged drawn=False for ADULT_FAST and left no way
                    // to tell whether that meant "not on screen" or "this visibility test says
                    // false for everything on this screen" — and those lead to opposite
                    // conclusions about whether the player can see a QUICK option at all.
                    sb.Append(" [").Append(i).Append("]'")
                      .Append(GameReflect.TextField(containers[i], "mText")).Append("'=")
                      .Append(GameReflect.GetMember(containers[i], "mDataValue"))
                      .Append(" drawn=")
                      .Append(GameReflect.IsVisible(GameReflect.GetMember(containers[i], "mText")));
                }
            }

            object quick = GameReflect.GetMember(host, "ADULT_FAST");
            sb.Append(" ADULT_FAST=").Append(quick == null ? "missing" : "present");

            if (quick != null)
            {
                object text = GameReflect.GetMember(quick, "mText");
                sb.Append(" text='").Append(GameReflect.TextOf(text)).Append('\'')
                  .Append(" drawn=").Append(GameReflect.IsVisible(text))
                  .Append(" value=").Append(GameReflect.GetMember(quick, "mDataValue"));
            }

            Log.Speech(sb.ToString());
        }

        public void OnGameMoved(object instance)
        {
            host = instance;
            if (!ScreenStack.IsOpen(this)) return;

            LogMove();
            FollowGameIndex(CurrentGameIndex());
        }

        /// <summary>
        /// Records the game's own index whenever it changes.
        /// </summary>
        /// <remarks>
        /// The one experiment that settles quick mode. It is gated behind the deluxe DLC, which
        /// this player owns, so the game ought to be offering it — and the container on the
        /// difficulty screen is fully populated, which says the game has set it up for exactly
        /// that. What is not known is whether the game's own cursor can reach it.
        ///
        /// If <c>mCurrentSelected</c> is only ever 0 or 1 no matter which arrow is pressed, quick
        /// mode is chosen somewhere other than by moving along this list, and the mod should be
        /// looking at a different screen. If it ever reads 2, the game does navigate to a third
        /// position the array does not contain, and the mod can follow it there — which is a small
        /// change, and one that would have been wrong to guess at.
        /// </remarks>
        private void LogMove()
        {
            if (!AccessSettings.VerboseLogging || host == null) return;

            int raw = GameReflect.Get(host, indexField, -1);
            if (raw == lastLoggedIndex) return;
            lastLoggedIndex = raw;

            Log.Speech("[choice-move] " + gameTypeName + " " + title +
                       " index=" + raw + " lit=" + LitGameIndex() + " items=" + Count);
        }


        public override void Rebuild()
        {
            Items.Clear();
            if (host == null) return;

            IList containers = GameReflect.GetList(host, listField);
            if (containers == null) return;

            for (int i = 0; i < containers.Count; i++)
            {
                AddChoice(containers[i], i);
            }
        }

        private void AddChoice(object container, int gameIndex)
        {
            string label = GameReflect.TextField(container, "mText");
            object dataValue = GameReflect.GetMember(container, "mDataValue");

            if (string.IsNullOrEmpty(label)) label = MenuHelper.Humanize(dataValue);
            if (string.IsNullOrEmpty(label)) return;

            Items.Add(new AccessItem
            {
                Label = label,
                Status = TimerHint(dataValue),
                Tag = label,
                GameIndex = gameIndex
            });
        }

        /// <summary>
        /// Pushes the cursor down into the game. Only reached by Home, End and type-to-search —
        /// the arrows belong to the game on this screen.
        /// </summary>
        /// <remarks>
        /// An index outside the array is never written. Handing the game one it will use to
        /// subscript that array is a crash in the game's own code rather than a missed announcement.
        /// </remarks>
        protected override void ApplySelection(int index)
        {
            AccessItem item = Current;
            if (item == null || host == null) return;

            int count = GameReflect.ListCount(host, listField);
            if (item.GameIndex < 0 || item.GameIndex >= count) return;

            GameReflect.Set(host, indexField, item.GameIndex);
        }

        protected override void OnReset()
        {
            host = null;
            title = null;
            lastLoggedIndex = -1;
        }

        /// <summary>
        /// Which choice the game has lit, preferring the highlight images over the index.
        /// </summary>
        /// <remarks>
        /// Each choice owns an <c>mOrange</c> and exactly one is drawn, which is what a sighted
        /// player reads. The stored index is the fallback for the moment between the game
        /// darkening one and lighting the next.
        /// </remarks>
        private int CurrentGameIndex()
        {
            int lit = LitGameIndex();
            return lit >= 0 ? lit : GameReflect.Get(host, indexField, 0);
        }

        private int LitGameIndex()
        {
            IList containers = GameReflect.GetList(host, listField);
            if (containers == null) return -1;

            for (int i = 0; i < containers.Count; i++)
            {
                if (GameReflect.IsVisible(GameReflect.GetMember(containers[i], "mOrange"))) return i;
            }

            return -1;
        }

        /// <summary>Land on whatever the game already has highlighted, not on row one.</summary>
        protected override int DefaultStartIndex()
        {
            return IndexOfGameIndex(CurrentGameIndex());
        }

        private int IndexOfGameIndex(int gameIndex)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].GameIndex == gameIndex) return i;
            }
            return 0;
        }

        /// <summary>
        /// Says plainly what the timer choice does.
        /// </summary>
        /// <remarks>
        /// The game's own labels for these are short and, read alone, ambiguous. Whether a
        /// countdown is running matters more to a blind player than to a sighted one — it is the
        /// difference between having time to think and being cut off mid-question — so the two
        /// timer values get an explicit gloss. Everything else is left as the game wrote it.
        /// </remarks>
        private static string TimerHint(object dataValue)
        {
            if (dataValue == null) return "";

            string raw = dataValue.ToString();

            // These have their own phrases rather than borrowing the countdown announcement's.
            // Reusing "{0} seconds left" with an empty number produced the bare fragment
            // "seconds left", which the game read out as the description of the option.
            if (raw == "TIMER") return Loc.Get(Str.TimerOn);
            if (raw == "NO_TIMER") return Loc.Get(Str.TimerOff);

            return "";
        }

        /// <summary>
        /// A readable name for the screen, taken from the game's selection mode.
        /// </summary>
        /// <remarks>
        /// The mode is an enum; humanising it gives "Difficulty" or "Game mode" without the mod
        /// hard-coding an English mapping the way the old version did.
        /// </remarks>
        private static string ReadTitle(object instance)
        {
            object mode = GameReflect.GetMember(instance, "mSelectionMode");
            return mode == null ? "" : MenuHelper.Humanize(mode);
        }
    }
}
