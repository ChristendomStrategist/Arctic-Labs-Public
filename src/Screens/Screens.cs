namespace AccessibleOperatorII
{
    internal static class Screens
    {
        /// <summary>Order matters: the first active screen wins (modal things first).</summary>
        public static void RegisterAll()
        {
            ScreenManager.Register(new PopupScreen());
            ScreenManager.Register(new LauncherScreen());
            ScreenManager.Register(new LoadingScreen());
            ScreenManager.Register(new CutsceneScreen());
            ScreenManager.Register(new TutorialScreen());
            ScreenManager.Register(new OptionsScreen());
            ScreenManager.Register(new EscMenuScreen());
            ScreenManager.Register(new DutySummaryScreen());
            ScreenManager.Register(new DutyScreen());
            ScreenManager.Register(new ManagementScreen());
            ScreenManager.Register(new CareerStageScreen());
            ScreenManager.Register(new DifficultyScreen());
            ScreenManager.Register(new DistrictsScreen());
            ScreenManager.Register(new MenuScreen());
            ScreenManager.Register(new FallbackScreen());
        }
    }
}
