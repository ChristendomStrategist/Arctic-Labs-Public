using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A scene of the Journal's story: characters talk, one line after another, with their words on the screen. The actors
    // say the words, so what's read is who talks, and the words too when they can't be heard.
    internal sealed class StoryScenePopup : IUiPopup
    {
        private static StoryScenePopup s_open;

        private readonly NarrativeSequencePopup m_scene;
        private UiTextLines m_line;
        private string m_transcript;

        private StoryScenePopup(NarrativeSequencePopup scene)
        {
            m_scene = scene;
        }

        internal static void OnLine(NarrativeSequencePopup scene, NarrativeSequenceDialogOverride line)
        {
            if (scene == null || line == null)
            {
                return;
            }
            bool begins = s_open == null || s_open.m_scene != scene;
            if (begins)
            {
                if (s_open != null) Ui.CloseWithGame(s_open);
                s_open = new StoryScenePopup(scene);
                Ui.ShowUI(s_open);
            }
            s_open.Read(line, cutsIn: begins || !GoesOnByItself);
            if (begins && !GoesOnByItself)
            {
                Ui.Output(s_open, Sayings.PRESS_ENTER_TO_CONTINUE);
            }
        }

        internal static void OnClosed(NarrativeSequencePopup scene)
        {
            if (s_open != null && s_open.m_scene == scene)
            {
                var closed = s_open;
                s_open = null;
                Ui.CloseWithGame(closed);
                JournalScreen.Get().OnSceneOver();
            }
        }

        // (a line that comes by itself waits for the one before it to be read to its end)
        private void Read(NarrativeSequenceDialogOverride line, bool cutsIn)
        {
            m_line = new UiTextLines(this, line.SpeakerName, line.Transcription);
            m_transcript = string.IsNullOrEmpty(line.SpeakerName) ? line.Transcription :
                SpokenText.CombineWordsWithColon(line.SpeakerName, line.Transcription);
            Ui.Output(this, IsHeard(line) && !string.IsNullOrEmpty(line.SpeakerName) ? line.SpeakerName : m_transcript, cutsIn);
        }

        private static bool IsHeard(NarrativeSequenceDialogOverride line)
        {
            var options = Options.Get();
            return line.GetClipDuration() > 0f && options.GetBool(Option.SOUND) && options.GetFloat(Option.SOUND_VOLUME) > 0f && options.GetFloat(Option.DIALOG_VOLUME) > 0f;
        }

        private static bool GoesOnByItself => Options.Get().GetBool(Option.SPJ_NARRATIVE_AUTOPLAY);

        public void HandlePopupInput()
        {
            if (m_scene == null)
            {
                OnClosed(m_scene);
                return;
            }
            bool next = KeyBinding.CONFIRM.IsPressed();
            bool skip = KeyBinding.SPACE.IsPressed() || KeyBinding.BACK.IsPressed();
            if (KeyBinding.READ_CUR_LINE.IsPressed())
            {
                Ui.Output(this, m_transcript);
            }
            else if (!m_scene.IsPlaying)
            {
                // A queued scene can leave the previous popup on screen after its sequence ends.
                if (next || skip) m_scene.Close();
            }
            else if (skip)
            {
                Send("CODE_SKIP");
            }
            else if (next)
            {
                Send("CODE_NEXT");
            }
            else if (KeyBinding.STORY_AUTOPLAY.IsPressed())
            {
                Send("CODE_AUTOPLAY_TOGGLE");
                Ui.Output(this, GoesOnByItself ? Text.Get("ACCESSIBILITY_REWRITE_STORY_AUTOPLAY_ON", "Autoplay on") : Text.Get("ACCESSIBILITY_REWRITE_STORY_AUTOPLAY_OFF", "Autoplay off"));
            }
            else
            {
                m_line?.HandlePopupInput();
            }
        }

        private void Send(string eventName) => GameUi.Send(GameUi.Part<Hearthstone.UI.WidgetTemplate>(m_scene), eventName);

        public string GetPopupHelp() => SpokenText.CombineSentences(m_transcript ?? "",
            Text.Get("ACCESSIBILITY_REWRITE_STORY_SCENE_KEYS",
                "Press {0} for the next line, {1} for autoplay, or {2} or {3} to skip the scene. Use {4} to repeat the line. Up and Down read the speaker and dialogue.",
                KeyBinding.CONFIRM, KeyBinding.STORY_AUTOPLAY, KeyBinding.SPACE, KeyBinding.BACK, KeyBinding.READ_CUR_LINE));
    }
}
