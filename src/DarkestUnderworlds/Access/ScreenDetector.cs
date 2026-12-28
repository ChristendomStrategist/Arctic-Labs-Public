using System;
using Godot;

namespace DarkestUnderworlds.Access
{
    /// <summary>
    /// Finds the screen on top. The game adds dialogs and popups as children of the Director
    /// (or of the main menu), and Godot draws later siblings over earlier ones, so of all the
    /// dialogs showing, the last one in tree order is the one in front.
    /// </summary>
    internal static class ScreenDetector
    {
        public static Screen Detect(Node root)
        {
            Node director = root.GetNodeOrNull("Director");
            if (director == null) return null;
            Node menu = director.GetNodeOrNull("MainMenu");
            Node cardGame = director.GetNodeOrNull("CardGame");

            // The top dialog: walk the Director's children in drawing order, looking one level
            // into the main menu (its dialogs) and the challenge (its review of plays).
            Screen top = null;
            foreach (Node c in director.GetChildren())
            {
                Screen s = DialogFor(c, cardGame);
                if (s != null) top = s;
                if (c == menu && NodeUtil.IsShown(menu, 0.01f))
                    foreach (Node m in menu.GetChildren())
                    {
                        Screen ms = DialogFor(m, cardGame);
                        if (ms != null) top = ms;
                    }
                if (c == cardGame && NodeUtil.IsShown(cardGame))
                    foreach (Node k in cardGame.GetChildren())
                        if (NodeUtil.HasScript(k, "CardReview") && Showing(k))
                            top = new CardReviewScreen(k, cardGame);
            }
            if (top != null) return top;

            // Travel: the story zooms away into the map and the team walks to the next place.
            Node map = director.GetNodeOrNull("Map");
            Node play = director.GetNodeOrNull("Play");
            if (map != null && NodeUtil.IsShown(map) && (play == null || !NodeUtil.IsShown(play, 0.3f)))
                return new TravelScreen(map);

            if (play != null && NodeUtil.Valid(play) && play.IsInsideTree() && ((CanvasItem)play).Visible)
            {
                // A finished challenge's board lingers (and even fades back in after a popup)
                // until the next scene; once it is over, the screen is the story again.
                if (cardGame != null && NodeUtil.IsShown(cardGame) && !NodeUtil.GetBool(cardGame, "challengeIsOver"))
                    return new ChallengeScreen(play, cardGame);
                Node recruiting = play.GetNodeOrNull("Recruiting");
                if (recruiting != null && NodeUtil.IsShown(recruiting, 0.02f)) return new RecruitScreen(play);
                return new PlayScreen(play);
            }

            if (menu != null && NodeUtil.IsShown(menu)) return new MainMenuScreen(menu);
            return null;
        }

        private static bool Showing(Node n) =>
            NodeUtil.Valid(n) && !n.IsQueuedForDeletion() && NodeUtil.IsShown(n, 0.02f);

        /// <summary>The screen for a dialog or popup node, or null when it is not one (or not showing).</summary>
        private static Screen DialogFor(Node n, Node cardGame)
        {
            string script = NodeUtil.ScriptName(n);
            if (script == null) return null;
            switch (script)
            {
                case "HelpScreen":
                    return Showing(n) ? new HelpScreen(n) : null;
                case "BugReportPanel":
                    return Showing(n) ? new BugReportScreen(n) : null;
                case "ErrorPanel":
                    return Showing(n) ? new ErrorScreen(n) : null;
                case "OptionsDialog":
                    return Showing(n) ? new DialogScreen(n, "Options") : null;
                case "CreditsScreen":
                    return Showing(n) ? new DialogScreen(n, "Credits") : null;
                case "NewGame":
                    return Showing(n) ? new NewGameScreen(n) : null;
                // Popups over the story fade in from alpha 0; they count as soon as they exist.
                case "InventoryPanel":
                    return Popup(n) ? new InventoryScreen(n) : null;
                case "UnderworldPanel":
                    return Popup(n) ? new UnderworldScreen(n) : null;
                case "PersonPanel":
                    return Popup(n) ? new PersonScreen(n) : null;
            }
            return null;
        }

        private static bool Popup(Node n) =>
            NodeUtil.Valid(n) && !n.IsQueuedForDeletion() && n is CanvasItem ci && ci.Visible;
    }
}
