using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Only follow the visible login queue. The game can send a final update
    // after the sign has disappeared and the main menu has taken focus.
    internal sealed class LoginQueue : SpokenPopup
    {
        internal static readonly LoginQueue Instance = new LoginQueue();
        private SplashScreen m_splash;
        private string m_wait;
        private bool Visible => m_splash != null && GameUi.IsOn(m_splash.m_queueSign);
        private bool CanQuit => Visible && GameUi.IsOn(m_splash.m_quitButton) && m_splash.m_quitButton.IsEnabled(UIEventType.RELEASE);

        internal void Update(SplashScreen splash, long seconds)
        {
            if (splash == null || !GameUi.IsOn(splash.m_queueSign) || seconds < 0) return;
            bool first = m_splash != splash || Menu == null;
            m_splash = splash;
            string estimate = seconds / 60 > 15 ? GameStrings.Format("GLOBAL_DATETIME_GREATER_THAN_X_MINUTES", 15L)
                : TimeUtils.GetElapsedTimeString((int)seconds, TimeUtils.SPLASHSCREEN_DATETIME_STRINGSET);
            string previous = m_wait;
            m_wait = GameStrings.Get("GLUE_SPLASH_QUEUE_TEXT") + " " + estimate;
            if (first)
            {
                Menu = new UiMenu(this, null, null);
                Menu.AddOption(() => m_wait, () => Menu.ReadCurrentOption());
                if (CanQuit) Menu.AddOption(GameStrings.Get("GLOBAL_QUIT"), () =>
                {
                    if (CanQuit) m_splash.m_quitButton.TriggerRelease();
                });
                Open(GameStrings.Get("GLUE_SPLASH_QUEUE_TITLE"));
                Menu.StartReading(false);
            }
            else if (m_wait != previous) Ui.Output(this, m_wait);
        }

        public override void HandlePopupInput()
        {
            if (Visible)
            {
                if (KeyBinding.SPACE.IsPressed()) Ui.Output(this, m_wait);
                else base.HandlePopupInput();
                return;
            }
            m_splash = null;
            Menu = null;
            Ui.HideUI(this);
        }
    }
}
