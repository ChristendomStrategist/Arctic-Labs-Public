using System.Collections.Generic;
using HearthstoneAccess.Core;
using UnityEngine;

namespace HearthstoneAccess
{
    // Finding a game (MatchingPopupDisplay) and loading one (LoadingPopupDisplay): the title, and Backspace to cancel
    // while the game allows it. PopupHooks.cs drives these and the error screen below.
    internal abstract class FindingGamePopup : IUiPopup
    {
        protected TransitionPopup m_target;

        // What the game writes at the top of its popup
        protected abstract string Title { get; }

        private UberText TipLabel => m_target is MatchingPopupDisplay matching ? matching.m_tipOfTheDay
            : (m_target as LoadingPopupDisplay)?.m_tipOfTheDay;

        protected string Tip => ModOptionsPopup.SkipTips ? null : GameUi.FixedText(TipLabel);

        private GameObject m_hiddenTip;

        protected bool CanCancel => GameUi.IsOn(m_target.m_cancelButton);

        public abstract void HandlePopupInput();
        public abstract string GetPopupHelp();

        internal void OnShow()
        {
            // Matchmaking and loading show their own floating label outside NotificationManager.
            // Hide only that child, leaving the title, wait estimate and Cancel button accessible.
            if (Ui.IsAccessibilityEnabled() && ModOptionsPopup.SkipTips && TipLabel != null)
            {
                var label = TipLabel.gameObject;
                if (GameUi.IsOn(label) && label != m_target.gameObject)
                {
                    m_hiddenTip = label;
                    label.SetActive(false);
                }
            }
            Ui.ShowUI(this);
            Ui.Output(this, Title, true);
            string tip = Tip;
            Ui.Output(this, string.IsNullOrWhiteSpace(tip) ? CommonWords.GLOBAL_PLEASE_WAIT : tip);
        }

        internal void OnHide()
        {
            if (m_hiddenTip != null) m_hiddenTip.SetActive(true);
            m_hiddenTip = null;
            Ui.HideUI(this);
        }

        protected void CancelOnBack()
        {
            if (KeyBinding.BACK.IsPressed() && CanCancel)
            {
                m_target.m_cancelButton.TriggerRelease();
            }
        }
    }

    internal class LoadingGamePopup : FindingGamePopup
    {
        private static readonly LoadingGamePopup s_instance = new LoadingGamePopup();

        internal static LoadingGamePopup For(LoadingPopupDisplay target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        // LoadingPopupDisplay.Awake
        protected override string Title => GameStrings.Get("GLUE_STARTING_GAME");

        public override void HandlePopupInput()
        {
            if (KeyBinding.SPACE.IsPressed() && !string.IsNullOrEmpty(Tip)) Ui.Output(this, Tip);
            else CancelOnBack();
        }

        public override string GetPopupHelp()
        {
            return SpokenText.CombineLines(new List<string>
            {
                Title,
                string.IsNullOrEmpty(Tip) ? "" : Words.Format(WordKey.PRESS_KEY_TO_READ_DETAILS, KeyBinding.SPACE),
                CanCancel ? Words.Format(WordKey.GAMEPLAY_CANCEL_HELP, KeyBinding.BACK) : CommonWords.GLOBAL_PLEASE_WAIT
            });
        }
    }

    internal class MatchingGamePopup : FindingGamePopup
    {
        private static readonly MatchingGamePopup s_instance = new MatchingGamePopup();

        internal static MatchingGamePopup For(MatchingPopupDisplay target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        // The game's estimate for the queue, as it last worked it out for a queue tab (the popup-queue-time hook)
        private static MatchingQueueTab s_estimateTab;
        private static string s_estimate;

        private MatchingQueueTab QueueTab => m_target.m_queueTab;

        // Finding an opponent, or opponents
        protected override string Title => Reflect.Call(m_target, "GetTitleTextBasedOnScenario") as string ?? GameStrings.Get("GLUE_MATCHMAKER_FINDING_OPPONENT");

        // MatchingQueueTab.UpdateDisplay: it shows an estimate only when it's over half a minute
        internal static void OnQueueTime(MatchingQueueTab tab, uint minSeconds, uint maxSeconds)
        {
            const uint Shortest = 30; // MatchingQueueTab.SUPPRESS_TIME
            uint waited = (uint)Mathf.RoundToInt(tab.Field<float>("m_timeInQueue"));
            s_estimateTab = tab;
            s_estimate = maxSeconds + waited <= Shortest ? null : Reflect.Call(tab, "GetElapsedTimeString", minSeconds + waited, maxSeconds + waited) as string;
        }

        // How long the search has been going on, and the estimate once the game has one
        private List<string> Details()
        {
            var lines = new List<string>();
            var tab = QueueTab;
            var strings = tab != null ? tab.Field<TimeUtils.ElapsedStringSet>("m_timeStringSet") : null;
            if (strings == null)
            {
                if (!string.IsNullOrWhiteSpace(Tip)) lines.Add(Tip);
                return lines;
            }
            // The tip was already read on opening. Space is for checking the queue.
            var waited = TimeUtils.GetElapsedTimeString(Mathf.RoundToInt(tab.Field<float>("m_timeInQueue")), strings);
            lines.Add($"{Words.Format(WordKey.GLOBAL_GAME_QUEUE_TIME_IN_QUEUE)}: {waited}");
            if (s_estimateTab == tab && s_estimate != null)
            {
                lines.Add($"{Words.Format(WordKey.GLOBAL_GAME_QUEUE_WAIT_TIME)}: {s_estimate}");
            }
            return lines;
        }

        public override void HandlePopupInput()
        {
            if (KeyBinding.SPACE.IsPressed())
            {
                var lines = Details();
                if (lines.Count != 0)
                {
                    Ui.Output(this, SpokenText.CombineLines(lines));
                }
                return;
            }
            CancelOnBack();
        }

        public override string GetPopupHelp()
        {
            var lines = new List<string> { Title };
            if (CanCancel)
            {
                lines.Add(Words.Format(WordKey.GAMEPLAY_CANCEL_HELP, KeyBinding.BACK));
            }
            if (Details().Count != 0)
            {
                lines.Add(Words.Format(WordKey.PRESS_KEY_TO_READ_DETAILS, KeyBinding.SPACE));
            }
            if (lines.Count == 1)
            {
                lines.Add(CommonWords.GLOBAL_PLEASE_WAIT);
            }
            return SpokenText.CombineLines(lines);
        }
    }

    // The game can't go on (FatalErrorScreen): what went wrong, and Enter to quit
    internal class ErrorScreen : IUiScreen
    {
        private static readonly ErrorScreen s_instance = new ErrorScreen();

        internal static ErrorScreen Get() => s_instance;

        private int m_openedFrame;
        private readonly List<string> m_lines = new List<string>();

        internal void ReadScreen()
        {
            m_openedFrame = Time.frameCount;
            Ui.ShowFatalError(this);
            m_lines.Clear();
            m_lines.Add(GameStrings.Get("GLOBAL_SPLASH_CLOSED_SIGN_TITLE"));
            var messages = FatalErrorMgr.Get()?.GetMessages();
            if (messages?.Length > 0) CardWords.AddLineIfExists(messages[0]?.m_text, m_lines);
            string code = FatalErrorMgr.Get()?.GetFormattedErrorCode();
            if (!string.IsNullOrEmpty(code))
                m_lines.Add(Text.Get("ACCESSIBILITY_REWRITE_TERMINAL_ERROR_CODE", "Error code {0}", code));
            m_lines.Add(Words.Format(WordKey.PRESS_KEY_TO_EXIT, KeyBinding.CONFIRM));
            Ui.Output(this, Words.Get(WordKey.SCREEN_FATAL_ERROR_SCREEN_TITLE), true);
            foreach (var line in m_lines) Ui.Output(this, line);
        }

        public void HandleInput()
        {
            if (Time.frameCount == m_openedFrame) return;
            if (KeyBinding.CONFIRM.IsPressed()) Hearthstone.HearthstoneApplication.Get().Exit();
            else if (KeyBinding.READ_PREV_LINE.IsPressed() || KeyBinding.READ_NEXT_LINE.IsPressed()) SilentKeys.AtEdge();
        }

        public string GetHelp() => SpokenText.CombineLines(m_lines);

        public void OnGainedFocus()
        {
        }
    }
}
