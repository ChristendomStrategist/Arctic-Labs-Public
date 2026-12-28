namespace DarkestSkies
{
    /// <summary>Every screen the mod knows, from the most specific to the generic containers.</summary>
    internal static class Screens
    {
        private const string Main = "UI Director(Clone)/Canvas-main/";

        public static void RegisterAll()
        {
            ScreenManager.Register(new ContainerScreen("report", "UI Director(Clone)/Canvas-UserReporting/UserReporting-container", 110, "Bug report"));
            ScreenManager.Register(new ContainerScreen("modal", "UI Director(Clone)/Canvas-modal/Modal-container", 100));
            ScreenManager.Register(new ContainerScreen("title-sub", Main + "TitleScreen-container", 80));
            ScreenManager.Register(new ContainerScreen("creation", Main + "Creation-container", 70));
            ScreenManager.Register(new ContainerScreen("chart", "UI Director(Clone)/Canvas-chart", 60, "Chart"));
            ScreenManager.Register(new ContainerScreen("side", Main + "Panels-container/Side Panel", 50));
            ScreenManager.Register(new ContainerScreen("main", Main + "Panels-container/Main Panel", 40));
            ScreenManager.Register(new ContainerScreen("interaction", Main + "Interaction-container", 30));
            ScreenManager.Register(new ContainerScreen("footer", Main + "Footer-container", 20));
            ScreenManager.Register(new ContainerScreen("title", Main + "HUD-container/Title Screen(Clone)", 15, "Main menu"));
            // The HUD's captain portrait is a button; in flight that must not turn the arrows into menu keys.
            ScreenManager.Register(new ContainerScreen("hud", Main + "HUD-container", 10,
                when: () => World.Player == null || World.Docking == Skyless.Assets.Code.Skyless.Game.Enums.DockingState.Docked));
        }
    }
}
