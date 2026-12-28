using System;
using System.Collections;
using System.Collections.Generic;

namespace VI_Millionaire
{
    /// <summary>
    /// The pause prompt: resume, or leave the game.
    /// </summary>
    /// <remarks>
    /// This is the reference example of the "drive the index, let the game commit" pattern.
    /// Left and right move our cursor and write the game's own <c>mPauseInYes</c> flag, so the
    /// game's highlight follows us. Enter is deliberately *not* consumed: the game reads that
    /// same flag when it commits, so letting the key through means the mod never has to know how
    /// leaving a game actually works.
    ///
    /// The old version had two bugs here worth naming. It announced the prompt but never said
    /// which button the cursor was on, because its change-guard was initialised to the same value
    /// as the initial selection. And it latched a static <c>IsPaused</c> flag that four Harmony
    /// prefixes used to block the game's answer buttons — so choosing "leave game", which changes
    /// scene without the unpause callback ever running, left that flag stuck on and the player
    /// could not lock in an answer for the rest of the session. Nothing here blocks a game
    /// method; the mod narrates and moves a cursor, and that is all.
    /// </remarks>
    public sealed class PauseScreen : AccessScreen
    {
        public static readonly PauseScreen Instance = new PauseScreen();

        private object controller;

        private PauseScreen()
        {
        }

        public override string Name
        {
            get { return Loc.Get(Str.Paused); }
        }

        public override bool StillValid
        {
            get { return GameReflect.Alive(controller); }
        }

        /// <summary>
        /// Resume and Leave sit side by side and the game already moves between them, so the mod
        /// follows rather than competing — see <see cref="OwnsCursor"/> on the base class.
        /// </summary>
        public override bool HorizontalNavigation
        {
            get { return true; }
        }

        /// <summary>Escape belongs to the game here: it is how the player unpauses.</summary>
        public override bool ClosesOnBack
        {
            get { return false; }
        }

        /// <summary>Two items; letters must stay free for the information keys.</summary>
        public override bool SupportsTypeahead
        {
            get { return false; }
        }

        public override IEnumerable<string> ExtraKeyHelp
        {
            get
            {
                yield return "Left and right choose. Enter confirms. Escape resumes";
            }
        }

        public void Open(object uiController)
        {
            controller = uiController;

            // Follow whichever button the game already has selected, so the announcement matches
            // what pressing Enter would actually do.
            bool onLeave = GameReflect.Get(controller, "mPauseInYes", false);
            ScreenStack.Push(this, onLeave ? 1 : 0);
        }

        /// <summary>
        /// Called from the game's own highlight method, so the announcement tracks the mouse and
        /// the controller as well as the keyboard.
        /// </summary>
        public void OnHighlightChanged(object uiController)
        {
            if (!ScreenStack.IsOpen(this)) return;

            controller = uiController;
            FollowGameIndex(GameReflect.Get(uiController, "mPauseInYes", false) ? 1 : 0);
        }

        public void CloseFromGame()
        {
            controller = null;
            ScreenStack.Close(this, announce: false);
        }

        public override void Rebuild()
        {
            Items.Clear();
            if (controller == null) return;

            // The game holds both button labels in one array; index 0 is resume, index 1 is
            // leave. Reading them means the prompt is spoken in the game's language rather than
            // in whatever the mod hard-coded.
            IList buttons = GameReflect.GetList(controller, "mPausePopupAnswer");

            Items.Add(new AccessItem
            {
                Label = LabelFor(buttons, 0, "Resume"),
                Tag = "resume",
                GameIndex = 0
            });

            Items.Add(new AccessItem
            {
                Label = LabelFor(buttons, 1, "Leave"),
                Tag = "leave",
                GameIndex = 1
            });
        }

        protected override void AnnounceOpen()
        {
            string note = ControllerDisconnected()
                ? "Controller disconnected"
                : "";

            Speech.Say(MenuHelper.Join(note, Loc.Get(Str.Paused), DescribeCurrent()), SpeechPriority.High);
        }

        protected override void ApplySelection(int index)
        {
            if (controller == null) return;

            // Write the game's own flag, then let it redraw. The game commits from this flag, so
            // our cursor and its behaviour cannot drift apart.
            GameReflect.Set(controller, "mPauseInYes", index == 1);
            GameReflect.Invoke(controller, "HighlightPause");
        }

        /// <summary>
        /// Returning false lets Enter reach the game, which already does the right thing with the
        /// flag we just set.
        /// </summary>
        protected override bool ActivateCurrent()
        {
            AccessItem item = Current;
            if (item != null) Speech.Say(item.Label, SpeechPriority.High);
            return false;
        }

        protected override void OnReset()
        {
            controller = null;
        }

        private bool ControllerDisconnected()
        {
            object text = GameReflect.GetMember(controller, "mControllerText");
            if (text == null) return false;

            object alpha = GameReflect.GetMember(text, "alpha");
            if (alpha is float) return (float)alpha > 0.5f;

            return GameReflect.IsVisible(text);
        }

        private static string LabelFor(IList buttons, int index, string fallback)
        {
            if (buttons == null || index < 0 || index >= buttons.Count) return fallback;

            string label = GameReflect.TextField(buttons[index], "mText");
            return string.IsNullOrEmpty(label) ? fallback : label;
        }
    }
}
