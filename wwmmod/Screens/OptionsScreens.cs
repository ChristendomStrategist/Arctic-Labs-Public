using System;
using System.Collections;
using System.Collections.Generic;

namespace VI_Millionaire
{
    /// <summary>
    /// One page of the options menu: audio, video or language.
    /// </summary>
    /// <remarks>
    /// The three pages have the same shape — an index and an array of rows, each row a setting
    /// with a value displayed somewhere — so one class serves all three, parameterised by the
    /// field names that differ.
    ///
    /// The bug this replaces is worth stating precisely, because it is the clearest example of
    /// what having no model costs. All three pages shared a single static
    /// <c>OptionFocusState.LastOptionIndex</c>, and each page refused to speak unless the index
    /// differed from whatever that static held. So moving from row 1 of Audio to row 1 of Video
    /// announced <em>nothing</em>: same number, different menu. The player was on an unknown row
    /// of an unknown page. Each page owns its own cursor here, and the shared static is gone.
    ///
    /// Two more, fixed by construction: entering a page announced only the page name and never
    /// the row the cursor was on, so the player had to press an arrow — losing their place — to
    /// find out where they were; and re-entering Options after backing out announced nothing at
    /// all, because the "last category" static was never reset.
    /// </remarks>
    public sealed class OptionsPageScreen : AccessScreen
    {
        /// <summary>Volume sliders.</summary>
        public static readonly OptionsPageScreen Audio =
            new OptionsPageScreen("Audio", "mAudioChoices", "mCurrentSelected");

        /// <summary>Resolution, quality and display mode.</summary>
        public static readonly OptionsPageScreen Video =
            new OptionsPageScreen("Video", "mVideoChoice", "mCurrentSelected");

        /// <summary>Subtitles and country.</summary>
        public static readonly OptionsPageScreen Language =
            new OptionsPageScreen("Language", "mLanguageChoice", "mCurrentSelected");

        /// <summary>
        /// Where each page keeps the text of a setting's current value.
        /// </summary>
        /// <remarks>
        /// Video and language do not store a value on the row itself — the row holds only its
        /// data enum, and the displayed value lives in a field on the page. This maps the enum
        /// name to that field so the mod does not need a hard-coded English switch the way the
        /// old code did.
        /// </remarks>
        private static readonly Dictionary<string, string> ValueFieldByDataValue =
            new Dictionary<string, string>
            {
                { "RESOLUTION", "mResolutionTxt" },
                { "QUALITY", "mQualityTxt" },
                { "DISPLAY", "mFullScreen" },
                { "SUBTITLES", "mSubtitle" },
                { "COUNTRY", "mCountryTxt" }
            };

        private readonly string pageName;
        private readonly string listField;
        private readonly string indexField;

        private object host;

        private OptionsPageScreen(string pageName, string listField, string indexField)
        {
            this.pageName = pageName;
            this.listField = listField;
            this.indexField = indexField;
        }

        public override string Name
        {
            get { return pageName; }
        }

        public override bool StillValid
        {
            get { return GameReflect.IsLive(host); }
        }

        public override bool ClosesOnBack
        {
            get { return false; }
        }

        public override IEnumerable<string> ExtraKeyHelp
        {
            get
            {
                yield return "Up and down move between settings. Left and right change the setting in focus";
            }
        }

        public void OpenOrRefresh(object page)
        {
            host = page;

            if (ScreenStack.IsOpen(this)) { Refresh(); return; }

            // The three pages are alternatives, not layers. Without this, switching Audio to Video
            // pushed Video on top of a still-open Audio; switching back announced Audio correctly
            // while Video stayed on top of the stack, so from then on Enter, Home, End and
            // type-to-search all went to the video page and wrote the video page's index.
            CloseSiblings();

            ScreenStack.Push(this);
        }

        private void CloseSiblings()
        {
            if (this != Audio) ScreenStack.Close(Audio, announce: false);
            if (this != Video) ScreenStack.Close(Video, announce: false);
            if (this != Language) ScreenStack.Close(Language, announce: false);
        }

        public void OnGameMoved(object page)
        {
            host = page;
            if (!ScreenStack.IsOpen(this)) return;

            FollowGameIndex(CurrentGameIndex());
        }

        /// <summary>
        /// A setting's value changed. The row is re-read and announced in the same phrasing as a
        /// focus move, so the player hears the new value in a form they already recognise.
        /// </summary>
        public void OnValueChanged(object page)
        {
            host = page;
            if (!ScreenStack.IsOpen(this)) return;

            Refresh();
            AnnounceCurrent(SpeechPriority.High);
        }

        public override void Rebuild()
        {
            Items.Clear();
            if (host == null) return;

            IList rows = GameReflect.GetList(host, listField);
            if (rows == null) return;

            for (int i = 0; i < rows.Count; i++)
            {
                object row = rows[i];
                object dataValue = GameReflect.GetMember(row, "mDataValue");

                Items.Add(new AccessItem
                {
                    Label = MenuHelper.Humanize(dataValue),
                    Value = ValueOf(row, dataValue),
                    Tag = dataValue == null ? (object)i : dataValue.ToString(),
                    GameIndex = i
                });
            }
        }

        /// <summary>
        /// The mod moves between settings on the key press; the game keeps the value arrows.
        /// </summary>
        /// <remarks>
        /// These pages carry the same rate-limiting fields as the answer board — <c>mTimer</c>,
        /// <c>mBuffer</c>, <c>mFastBuffer</c>, <c>mJustMoved</c> — so waiting for the game to move
        /// meant waiting out its buffer on every keypress, which is the lag a played run reported
        /// on this screen. Moving on the press removes it.
        ///
        /// Only the vertical half is taken. Left and right change the focused setting rather than
        /// moving, and the game runs both through the same method, so
        /// <see cref="GridNavigation.ShouldSuppressVertical"/> declines it only while an up or
        /// down arrow is involved.
        /// </remarks>
        public override bool OwnsCursor
        {
            get { return true; }
        }

        /// <summary>
        /// False, so left and right are not movement. Returning false from
        /// <see cref="AdjustCurrent"/> lets them through to the game, which is what changes the
        /// value.
        /// </summary>
        public override bool HorizontalNavigation
        {
            get { return false; }
        }

        protected override void ApplySelection(int index)
        {
            AccessItem item = Current;
            if (item == null || host == null) return;

            GridNavigation.NoteVerticalMove();

            GameReflect.Set(host, indexField, item.GameIndex);

            // Repaint, so the highlight a sighted onlooker sees keeps up with the cursor the mod
            // is driving. HighlightSelected only draws; it does not read the arrows, so calling it
            // cannot move the selection a second time.
            GameReflect.Invoke(host, "HighlightSelected");
        }

        protected override void OnReset()
        {
            host = null;
        }

        private int CurrentGameIndex()
        {
            return GameReflect.Get(host, indexField, 0);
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
        /// The displayed value of a setting: a slider percentage, or the page's own value label.
        /// </summary>
        private string ValueOf(object row, object dataValue)
        {
            // Audio rows carry their own slider.
            object slider = GameReflect.GetMember(row, "mSlider") as UnityEngine.UI.Slider;
            if (slider != null)
            {
                UnityEngine.UI.Slider s = (UnityEngine.UI.Slider)slider;
                try
                {
                    // Reading the range rather than assuming 0-100: a normalised slider announced
                    // every volume in the game as "0 percent" before.
                    return MenuHelper.SliderPercent(s.value, s.minValue, s.maxValue) + "%";
                }
                catch (Exception ex)
                {
                    Log.Exception("OptionsPageScreen.ValueOf.slider", ex);
                    return "";
                }
            }

            if (dataValue == null) return "";

            string field;
            if (ValueFieldByDataValue.TryGetValue(dataValue.ToString(), out field))
            {
                return GameReflect.TextField(host, field);
            }

            // An unknown setting still gets its own row and its name; only the value is missing,
            // which is better than the row vanishing.
            return "";
        }
    }

    /// <summary>
    /// The options menu's category strip — audio, video, language.
    /// </summary>
    /// <remarks>
    /// The game switches pages itself; this exists so that arriving at Options announces which
    /// page is showing and which setting the cursor is on, rather than the bare category name
    /// followed by silence.
    /// </remarks>
    public sealed class OptionsCategoryScreen : AccessScreen
    {
        public static readonly OptionsCategoryScreen Instance = new OptionsCategoryScreen();

        private object host;
        private string category = "";

        /// <summary>The raw enum last seen, so the per-frame check costs no formatting.</summary>
        private object lastMenu;

        private OptionsCategoryScreen()
        {
        }

        public override string Name
        {
            get { return MenuHelper.Join("Options", category); }
        }

        public override bool StillValid
        {
            get { return GameReflect.IsLive(host); }
        }

        public override bool ClosesOnBack
        {
            get { return false; }
        }

        public void OnCategoryChanged(object menuOption)
        {
            host = menuOption;
            AnnounceIfChanged();
        }

        /// <summary>
        /// Watches the category the game has switched to, rather than waiting to be told.
        /// </summary>
        /// <remarks>
        /// Same complaint and same cause as the candidate carousel: tabbing between Audio, Video
        /// and Language felt a beat behind the key. <c>CurrentInit</c> is the game's "this page is
        /// now showing" call and it arrives after the page has transitioned in, so the mod was
        /// announcing an animation rather than a keypress. <c>mCurrentMenu</c> holds the answer as
        /// soon as the game has decided, so that is what this reads.
        ///
        /// The hook stays as well. It costs nothing, and it still covers any route that changes
        /// the page while this screen is not the one being ticked.
        /// </remarks>
        public override void Tick()
        {
            if (host == null) return;
            AnnounceIfChanged();
        }

        private void AnnounceIfChanged()
        {
            if (host == null) return;

            // The raw enum is compared before anything is formatted from it, because this runs
            // every frame: Humanize allocates, and doing that sixty times a second to find the
            // page had not changed is exactly the waste this screen is being fixed for.
            object current = GameReflect.GetMember(host, "mCurrentMenu");
            if (current == null) return;
            if (Equals(current, lastMenu) && ScreenStack.IsOpen(this)) return;
            lastMenu = current;

            string name = MenuHelper.Humanize(current);
            if (string.IsNullOrEmpty(name)) return;
            if (name == category && ScreenStack.IsOpen(this)) return;
            category = name;

            if (!ScreenStack.IsOpen(this)) { ScreenStack.Push(this); return; }

            Refresh();
            AnnounceCurrent(SpeechPriority.High);
        }

        /// <summary>
        /// One item: the page currently showing. The pages themselves are separate screens pushed
        /// on top of this one by their own callbacks.
        /// </summary>
        public override void Rebuild()
        {
            Items.Clear();
            if (string.IsNullOrEmpty(category)) return;

            Items.Add(new AccessItem
            {
                Label = category,
                Tag = category,
                GameIndex = 0
            });
        }

        protected override void ApplySelection(int index)
        {
        }

        protected override void OnReset()
        {
            host = null;
            category = "";
            lastMenu = null;
        }
    }
}
