using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // TutorialProgressScreen, between the tutorial's fights: who you've beaten and who's next. Enter goes on to the
    // fight, or opens the reward chest after the last one. TutorialHooks.cs drives it.
    internal class TutorialScreen : IUiScreen
    {
        private static readonly TutorialScreen s_instance = new TutorialScreen();

        internal static TutorialScreen Get() => s_instance;

        private TutorialProgress? m_progress;

        // The screen whose reward chest was opened, until its reward (the Mage) is closed
        private TutorialProgressScreen m_chestScreen;

        private bool IsFinished => m_progress == TutorialProgress.LICH_KING_COMPLETE;

        // Login.StartTutorial: straight into a fight
        internal void OnStartTutorial()
        {
            m_progress = null;
            Ui.SetScreen(this);
            Ui.Output(this, CommonWords.TUTORIAL_LOADING_TUTORIAL);
            Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
            Ui.TransitioningScreens();
        }

        internal void OnUpdateProgress(TutorialProgress progress)
        {
            m_progress = progress;
            m_chestScreen = null;
            Ui.ReadScreen(this);
        }

        public void OnGainedFocus()
        {
            if (!(m_chestScreen is null))
            {
                return; // on the way to the main menu
            }
            switch (m_progress)
            {
                case TutorialProgress.NOTHING_COMPLETE:
                    Ui.Output(this, Words.Get(WordKey.NEW_TUTORIAL_NEXT_REXXAR));
                    break;
                case TutorialProgress.REXXAR_COMPLETE:
                    Ui.Output(this, Words.Get(WordKey.NEW_TUTORIAL_DEFEATED_REXXAR));
                    Ui.Output(this, Words.Get(WordKey.NEW_TUTORIAL_NEXT_GARROSH));
                    break;
                case TutorialProgress.GARROSH_COMPLETE:
                    Ui.Output(this, Words.Get(WordKey.NEW_TUTORIAL_DEFEATED_GARROSH));
                    Ui.Output(this, Words.Get(WordKey.NEW_TUTORIAL_NEXT_LICH_KING));
                    break;
                case TutorialProgress.LICH_KING_COMPLETE:
                    Ui.Output(this, Words.Get(WordKey.NEW_TUTORIAL_DEFEATED_LICH_KING));
                    break;
                case null:
                    return;
            }
            Ui.Output(this, Words.Format(WordKey.PRESS_KEY_TO_CONTINUE, KeyBinding.CONFIRM));
        }

        public void HandleInput()
        {
            var screen = TutorialProgressScreen.Get();
            if (!KeyBinding.CONFIRM.IsPressed() || m_progress == null || screen == null)
            {
                return;
            }
            if (!IsFinished)
            {
                // The game switches its play button off only for clicks: a second Enter waits here
                GameUi.PressOnce(this, () => Reflect.Call(screen, "OnPlayButton", new object[] { null }));
            }
            else if (m_chestScreen is null)
            {
                m_chestScreen = screen;
                Reflect.Call(screen, "OnRewardChest", new object[] { null });
            }
        }

        // The game goes on to the main menu only on a click on the reward (OnRewardDismissed), so closing it with Enter
        // (RewardScrollPopup) goes on here. The screen has destroyed itself by then, but that handler only needs the
        // end screen it was given.
        internal void OnRewardClosed()
        {
            var screen = m_chestScreen;
            m_chestScreen = null;
            if (!(screen is null) && SceneMgr.Get()?.GetMode() == SceneMgr.Mode.GAMEPLAY)
            {
                Reflect.Call(screen, "OnRewardDismissed", new object[] { null });
            }
        }

        public string GetHelp()
        {
            if (m_progress == null)
            {
                return "";
            }
            return IsFinished ? Words.Format(WordKey.PRESS_KEY_TO_CONTINUE, KeyBinding.CONFIRM) : Sayings.PRESS_ENTER_TO_START;
        }
    }
}
