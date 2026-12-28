namespace AccessDragonPass.Access.Screens
{
    /// <summary>Screen id (controller class or layer name) -> handler.</summary>
    internal static class Registry
    {
        public static void Register(AccessController ac)
        {
            ac.Register("MythController", new DocumentScreen("Manual"));
            ac.Register("IntroController", new IntroScreen());
            ac.Register("SacredTimeController", new SacredTimeScreen());
            ac.Register("ClanController", new ClanScreen());
            var scene = new SceneScreen();
            ac.Register("SceneController", scene);
            ac.Register("InteractiveController", scene);
            ac.Register("HeroquestController", new SceneScreen("title_heroquest", "help_heroquest"));
            ac.Register("OffensiveBattleController", scene);
            ac.Register("DefensiveBattleController", scene);
            ac.Register("NewsController", new NewsScreen());
            ac.Register("ChooseLeader", new ChooseLeaderScreen());
            ac.Register("ReorganizeController", new ReorganizeScreen());
            ac.Register("MapController", new MapScreen());
            ac.Register("BattleResultsController", new BattleResultsScreen());
            ac.Register("AlertView", new AlertScreen());
            ac.Register("ControlsController", new ControlsScreen());
            ac.Register("MagicController", new MagicScreen());
            ac.Register("BuildController", new BuildScreen());
            ac.Register("SacrificeController", new SacrificeScreen());
            ac.Register("VictoryController", new EndGameScreen("title_victory", "victory_slideshow"));
            ac.Register("WonController", new EndGameScreen("title_won"));
            ac.Register("LostController", new EndGameScreen("title_lost"));
            ac.Register("SagaView", new SagaPanelScreen());
        }
    }
}
