namespace AccessibleOperator
{
    internal static class Screens
    {
        /// <summary>Order matters: the first active screen wins (modal things first).</summary>
        public static void RegisterAll()
        {
            ScreenManager.Register(new PopupScreen());
            ScreenManager.Register(new LoaderScreen());
            ScreenManager.Register(new TutorialScreen());
            ScreenManager.Register(new SummaryScreen());
            ScreenManager.Register(new CardScreen());
            ScreenManager.Register(new LauncherScreen());
            ScreenManager.Register(new IntroScreen());
            ScreenManager.Register(new MenuScreen());
            ScreenManager.Register(new DutyScreen());
            ScreenManager.Register(new ManagementScreen());
            ScreenManager.Register(new FallbackScreen());
        }
    }
}
