using System;
using System.Collections.Generic;

namespace VI_Millionaire
{
    /// <summary>Every phrase the mod itself produces. Game text is never listed here.</summary>
    public enum Str
    {
        ModReady,
        NoScreenReader,

        SpeechOn,
        SpeechOff,
        NothingToRepeat,
        HistoryEmpty,
        HistoryOldest,
        HistoryNewest,

        PositionOf,
        MenuClosed,
        NoItems,
        Unavailable,
        Disabled,
        TypeToSearch,
        SearchCleared,
        NoMatchesFor,
        MatchesFor,
        EndOfList,
        StartOfList,

        Selected,
        NotSelected,
        Purchased,
        NotPurchased,
        PressEnterToBuy,
        PressSpaceToBuy,
        PacksChosen,
        NeedMorePacks,
        TimerOn,
        TimerOff,
        Balance,
        Price,

        Question,
        QuestionNumber,
        NoQuestion,
        AnswerRemoved,
        AnswersRemaining,
        LockedIn,
        AnswerCorrect,
        AnswerWrong,
        CorrectAnswerWas,
        ConfirmPrompt,
        CandidateAge,
        WonTopPrize,
        WalkedAway,
        CertaintySure,
        CertaintyFairly,
        CertaintyUnsure,

        PrizeLadder,
        PlayingFor,
        Guaranteed,
        GuaranteedNothing,
        SafeLevel,
        CurrentLevel,
        LadderEmpty,

        Lifelines,
        LifelineAvailable,
        LifelineUsed,
        LifelineNone,
        AudienceVote,
        NoAudienceResults,
        FriendSays,

        TimeRemaining,
        NoTimer,
        TimeAlmostUp,

        CallAFriend,
        DeadEndPanel,
        DeadEndPanelDetail,
        Credits,
        Loading,
        PressAnyKey,

        Paused,
        Resumed,

        YouAreOut,
        YouWon,
        MatchOver,
        LobbyStatus,
        NoLobbyInfo,
        Players,
        PlayersJoined,
        Rank,
        Eliminated,
        Remaining,

        OnlineStandings,
        OnlineScore,
        PlayerOut,
        ThatsYou,
        YourName,
        WaitingForPlayers,
        MatchStarting,
        StartingIn,
        FinalStandings,
        SuddenDeath,
        SuddenDeathShort,
        Spectating,
        OnlineDisconnected,
        OnlineUnavailable,
        OnlineNoInternet,
        OnlineTimeout,
        OnlineOtherError,

        Leaderboard,
        LeaderboardLoading,
        LeaderboardFailed,
        LeaderboardRange,
        YourPlace,

        CandidateInfo,
        Job,
        Hobby,

        ScreenDumpWritten,
        ScreenDumpFailed,

        HelpTitle,
        HelpGlobal,
        HelpNavigation,
        HelpGameplay,
        HelpOnline,
        HelpEnd
    }

    /// <summary>
    /// Mod phrasing in the player's language.
    /// </summary>
    /// <remarks>
    /// The old code mixed languages inside one build: the online status patch spoke German
    /// ("Rang 5 von 99. Eliminiert: 12.") while every other screen spoke English, so a German
    /// player got English and an English player got German, depending on which screen they were
    /// on. All mod-authored text now goes through here.
    ///
    /// Game-authored text — question bodies, answer text, menu labels, prize amounts — is never
    /// translated; it is read back exactly as the game rendered it, so it is already in whatever
    /// language the player chose.
    ///
    /// English is the fallback for any key a language does not define, so a partial translation
    /// degrades to mixed-but-complete rather than to blank announcements.
    /// </remarks>
    public static class Loc
    {
        public enum Lang { English, German }

        private static Lang current = Lang.English;
        private static readonly Dictionary<Str, string> English = new Dictionary<Str, string>();
        private static readonly Dictionary<Str, string> German = new Dictionary<Str, string>();

        /// <summary>Set from preferences, or auto-detected from the game's own language setting.</summary>
        public static Lang Current
        {
            get { return current; }
            set { current = value; }
        }

        static Loc()
        {
            BuildEnglish();
            BuildGerman();
        }

        public static string Get(Str key)
        {
            string value;
            if (current == Lang.German && German.TryGetValue(key, out value)) return value;
            if (English.TryGetValue(key, out value)) return value;
            return key.ToString();
        }

        public static string Format(Str key, params object[] args)
        {
            string template = Get(key);
            if (args == null || args.Length == 0) return template;
            try { return string.Format(template, args); }
            catch (FormatException)
            {
                // A bad placeholder in a translation must not silence the announcement.
                Log.Warn("Malformed localisation template for " + key);
                return template;
            }
        }

        /// <summary>
        /// Picks a language from whatever the game calls its current locale. Anything we do not
        /// have strings for falls back to English rather than guessing.
        /// </summary>
        public static void DetectFrom(string gameLanguageHint)
        {
            if (string.IsNullOrEmpty(gameLanguageHint)) return;
            string hint = gameLanguageHint.ToLowerInvariant();

            if (hint.Contains("german") || hint.Contains("deutsch") || hint.StartsWith("de"))
            {
                current = Lang.German;
                Log.Info("Mod announcements set to German.");
                return;
            }

            current = Lang.English;
        }

        private static void BuildEnglish()
        {
            Dictionary<Str, string> t = English;
            t[Str.ModReady] = "Millionaire accessibility ready. Press F6 for the key list";
            t[Str.NoScreenReader] = "No screen reader detected. Speech may be silent";

            t[Str.SpeechOn] = "Speech on";
            t[Str.SpeechOff] = "Speech off";
            t[Str.NothingToRepeat] = "Nothing to repeat";
            t[Str.HistoryEmpty] = "History is empty";
            t[Str.HistoryOldest] = "Oldest";
            t[Str.HistoryNewest] = "Newest";

            t[Str.PositionOf] = "{0} of {1}";
            t[Str.MenuClosed] = "Menu closed";
            t[Str.NoItems] = "Nothing here";
            t[Str.Unavailable] = "unavailable";
            t[Str.Disabled] = "disabled";
            t[Str.TypeToSearch] = "Type to search";
            t[Str.SearchCleared] = "Search cleared";
            t[Str.NoMatchesFor] = "No matches for {0}";
            t[Str.MatchesFor] = "{0} of {1} matches for {2}";
            t[Str.EndOfList] = "End of list";
            t[Str.StartOfList] = "Start of list";

            t[Str.Selected] = "selected";
            t[Str.NotSelected] = "not selected";
            t[Str.Purchased] = "purchased";
            t[Str.NotPurchased] = "not purchased";
            t[Str.PressEnterToBuy] = "press Enter to buy";
            t[Str.PressSpaceToBuy] = "press Space to buy";
            t[Str.PacksChosen] = "{0} packs chosen";
            t[Str.NeedMorePacks] = "choose at least {0}";
            t[Str.TimerOn] = "countdown on";
            t[Str.TimerOff] = "no countdown";
            t[Str.Balance] = "Balance {0}";
            t[Str.Price] = "price {0}";

            t[Str.Question] = "Question";
            t[Str.QuestionNumber] = "Question {0}";
            t[Str.NoQuestion] = "No question on screen";
            t[Str.AnswerRemoved] = "{0} removed";
            t[Str.AnswersRemaining] = "Remaining: {0}";
            t[Str.LockedIn] = "Locked in {0}";
            t[Str.AnswerCorrect] = "Correct";
            t[Str.AnswerWrong] = "Wrong";
            t[Str.CorrectAnswerWas] = "The correct answer was {0}";
            t[Str.ConfirmPrompt] = "Confirm";
            t[Str.CandidateAge] = "age {0}";
            t[Str.WonTopPrize] = "You have won {0}";
            t[Str.WalkedAway] = "You walked away";
            t[Str.CertaintySure] = "and is sure";
            t[Str.CertaintyFairly] = "and is fairly sure";
            t[Str.CertaintyUnsure] = "but is not sure";

            t[Str.PrizeLadder] = "Prize ladder";
            t[Str.PlayingFor] = "Playing for {0}";
            t[Str.Guaranteed] = "Guaranteed {0}";
            t[Str.GuaranteedNothing] = "Nothing guaranteed yet";
            t[Str.SafeLevel] = "safe level";
            t[Str.CurrentLevel] = "current";
            t[Str.LadderEmpty] = "Prize ladder not available";

            t[Str.Lifelines] = "Lifelines";
            t[Str.LifelineAvailable] = "available";
            t[Str.LifelineUsed] = "already used";
            t[Str.LifelineNone] = "No lifelines left";
            t[Str.AudienceVote] = "Audience vote";
            t[Str.NoAudienceResults] = "No audience results yet";
            t[Str.FriendSays] = "{0} says {1}";

            t[Str.TimeRemaining] = "{0} seconds left";
            t[Str.NoTimer] = "No timer running";
            t[Str.TimeAlmostUp] = "{0} seconds";

            t[Str.CallAFriend] = "Phone a friend";
            t[Str.DeadEndPanel] = "warning, not accessible";
            t[Str.DeadEndPanelDetail] =
                "This opens a panel the mod cannot read, and the keyboard cannot close it again. "
                + "There is no way back to the menu from it without a controller or restarting the "
                + "game. Nothing here is lost by leaving it alone";
            t[Str.Credits] = "Credits";
            t[Str.Loading] = "Loading";
            t[Str.PressAnyKey] = "Press any key to continue";

            t[Str.Paused] = "Paused";
            t[Str.Resumed] = "Resumed";

            t[Str.YouAreOut] = "You are out";
            t[Str.YouWon] = "You won";
            t[Str.MatchOver] = "Match over";
            t[Str.LobbyStatus] = "Lobby";
            t[Str.NoLobbyInfo] = "No lobby information";
            t[Str.Players] = "Players {0}";
            t[Str.PlayersJoined] = "{0} players in the lobby";
            t[Str.Rank] = "Rank {0} of {1}";
            t[Str.Eliminated] = "{0} eliminated";
            t[Str.Remaining] = "{0} still playing";

            t[Str.OnlineStandings] = "Standings";
            t[Str.OnlineScore] = "Score {0}";
            t[Str.PlayerOut] = "out";
            t[Str.ThatsYou] = "you";
            t[Str.YourName] = "Playing as {0}";
            t[Str.WaitingForPlayers] = "Waiting for players";
            t[Str.MatchStarting] = "Match starting";
            t[Str.StartingIn] = "Starting in {0}";
            t[Str.FinalStandings] = "Final standings";
            t[Str.SuddenDeath] = "Sudden death. The clock gets shorter with every question";
            t[Str.SuddenDeathShort] = "Sudden death";
            t[Str.Spectating] = "You are now watching the rest of the match";
            t[Str.OnlineDisconnected] = "Disconnected from the match";
            t[Str.OnlineUnavailable] = "Online play is not available";
            t[Str.OnlineNoInternet] = "No internet connection";
            t[Str.OnlineTimeout] = "The server did not answer";
            t[Str.OnlineOtherError] = "The online service reported an error";

            t[Str.Leaderboard] = "Leaderboard";
            t[Str.LeaderboardLoading] = "Loading";
            t[Str.LeaderboardFailed] = "The leaderboard could not be loaded";
            t[Str.LeaderboardRange] = "Places {0} to {1}";
            t[Str.YourPlace] = "Your place {0}";

            t[Str.CandidateInfo] = "Candidate {0}";
            t[Str.Job] = "job {0}";
            t[Str.Hobby] = "hobby {0}";

            t[Str.ScreenDumpWritten] = "Screen written to {0}";
            t[Str.ScreenDumpFailed] = "Could not write the screen dump";

            t[Str.HelpTitle] = "Millionaire accessibility keys";
            t[Str.HelpGlobal] =
                "F1 where am I. F2 repeat. F3 speech on or off. F6 this key list. F7 write the screen to a file. " +
                "Comma and period step back and forward through what was said. Shift plus comma or period jumps to the oldest or newest";
            t[Str.HelpNavigation] =
                "Arrow keys move. Enter activates. Space describes the focused item in full. Escape or Backspace goes back. " +
                "Home and End jump to the first and last item. In long lists, type letters to search";
            t[Str.HelpGameplay] =
                "R repeats the question and all answers. N the question number. L the prize ladder. M what you are playing for. " +
                "W what you have guaranteed. J the lifelines and which are left. P the audience vote. T time remaining. " +
                "I the candidate biography. Alt plus M your shop balance";
            t[Str.HelpOnline] =
                "Online: O lobby status. U your rank, score and how many are left. " +
                "S opens and closes the standings, which you can walk with the arrows";
            t[Str.HelpEnd] = "End of key list";
        }

        private static void BuildGerman()
        {
            Dictionary<Str, string> t = German;
            t[Str.ModReady] = "Millionär Barrierefreiheit bereit. F6 für die Tastenliste";
            t[Str.NoScreenReader] = "Kein Screenreader erkannt. Sprache bleibt möglicherweise stumm";

            t[Str.SpeechOn] = "Sprache ein";
            t[Str.SpeechOff] = "Sprache aus";
            t[Str.NothingToRepeat] = "Nichts zu wiederholen";
            t[Str.HistoryEmpty] = "Verlauf ist leer";
            t[Str.HistoryOldest] = "Ältester Eintrag";
            t[Str.HistoryNewest] = "Neuester Eintrag";

            t[Str.PositionOf] = "{0} von {1}";
            t[Str.MenuClosed] = "Menü geschlossen";
            t[Str.NoItems] = "Nichts vorhanden";
            t[Str.Unavailable] = "nicht verfügbar";
            t[Str.Disabled] = "deaktiviert";
            t[Str.TypeToSearch] = "Buchstaben tippen zum Suchen";
            t[Str.SearchCleared] = "Suche gelöscht";
            t[Str.NoMatchesFor] = "Keine Treffer für {0}";
            t[Str.MatchesFor] = "{0} von {1} Treffern für {2}";
            t[Str.EndOfList] = "Ende der Liste";
            t[Str.StartOfList] = "Anfang der Liste";

            t[Str.Selected] = "ausgewählt";
            t[Str.NotSelected] = "nicht ausgewählt";
            t[Str.Purchased] = "gekauft";
            t[Str.NotPurchased] = "nicht gekauft";
            t[Str.PressEnterToBuy] = "Enter zum Kaufen";
            t[Str.PressSpaceToBuy] = "Leertaste zum Kaufen";
            t[Str.PacksChosen] = "{0} Pakete gewählt";
            t[Str.NeedMorePacks] = "mindestens {0} wählen";
            t[Str.TimerOn] = "mit Countdown";
            t[Str.TimerOff] = "ohne Countdown";
            t[Str.Balance] = "Guthaben {0}";
            t[Str.Price] = "Preis {0}";

            t[Str.Question] = "Frage";
            t[Str.QuestionNumber] = "Frage {0}";
            t[Str.NoQuestion] = "Keine Frage auf dem Bildschirm";
            t[Str.AnswerRemoved] = "{0} entfernt";
            t[Str.AnswersRemaining] = "Übrig: {0}";
            t[Str.LockedIn] = "{0} eingeloggt";
            t[Str.AnswerCorrect] = "Richtig";
            t[Str.AnswerWrong] = "Falsch";
            t[Str.CorrectAnswerWas] = "Die richtige Antwort war {0}";
            t[Str.ConfirmPrompt] = "Bestätigen";
            t[Str.CandidateAge] = "Alter {0}";
            t[Str.WonTopPrize] = "Sie haben {0} gewonnen";
            t[Str.WalkedAway] = "Sie sind ausgestiegen";
            t[Str.CertaintySure] = "und ist sicher";
            t[Str.CertaintyFairly] = "und ist ziemlich sicher";
            t[Str.CertaintyUnsure] = "ist sich aber nicht sicher";

            t[Str.PrizeLadder] = "Gewinnleiter";
            t[Str.PlayingFor] = "Es geht um {0}";
            t[Str.Guaranteed] = "Sicher {0}";
            t[Str.GuaranteedNothing] = "Noch nichts sicher";
            t[Str.SafeLevel] = "Sicherheitsstufe";
            t[Str.CurrentLevel] = "aktuell";
            t[Str.LadderEmpty] = "Gewinnleiter nicht verfügbar";

            t[Str.Lifelines] = "Joker";
            t[Str.LifelineAvailable] = "verfügbar";
            t[Str.LifelineUsed] = "bereits benutzt";
            t[Str.LifelineNone] = "Keine Joker mehr";
            t[Str.AudienceVote] = "Publikumsjoker";
            t[Str.NoAudienceResults] = "Noch kein Publikumsergebnis";
            t[Str.FriendSays] = "{0} sagt {1}";

            t[Str.TimeRemaining] = "Noch {0} Sekunden";
            t[Str.NoTimer] = "Kein Timer aktiv";
            t[Str.TimeAlmostUp] = "{0} Sekunden";

            t[Str.CallAFriend] = "Telefonjoker";
            t[Str.DeadEndPanel] = "Achtung, nicht zugänglich";
            t[Str.DeadEndPanelDetail] =
                "Dies öffnet ein Fenster, das der Mod nicht vorlesen kann und das sich mit der "
                + "Tastatur nicht wieder schließen lässt. Ohne Controller oder Neustart führt kein "
                + "Weg zurück ins Menü. Sie verpassen nichts, wenn Sie es auslassen";
            t[Str.Credits] = "Abspann";
            t[Str.Loading] = "Lädt";
            t[Str.PressAnyKey] = "Beliebige Taste zum Fortfahren";

            t[Str.Paused] = "Pausiert";
            t[Str.Resumed] = "Fortgesetzt";

            t[Str.LobbyStatus] = "Lobby";
            t[Str.YouAreOut] = "Sie sind ausgeschieden";
            t[Str.YouWon] = "Sie haben gewonnen";
            t[Str.MatchOver] = "Spiel beendet";
            t[Str.NoLobbyInfo] = "Keine Lobby-Informationen";
            t[Str.Players] = "Spieler {0}";
            t[Str.PlayersJoined] = "{0} Spieler in der Lobby";
            t[Str.Rank] = "Rang {0} von {1}";
            t[Str.Eliminated] = "{0} ausgeschieden";
            t[Str.Remaining] = "{0} noch im Spiel";

            t[Str.OnlineStandings] = "Rangliste";
            t[Str.OnlineScore] = "Punkte {0}";
            t[Str.PlayerOut] = "ausgeschieden";
            t[Str.ThatsYou] = "Sie";
            t[Str.YourName] = "Sie spielen als {0}";
            t[Str.WaitingForPlayers] = "Warten auf Spieler";
            t[Str.MatchStarting] = "Das Spiel beginnt";
            t[Str.StartingIn] = "Start in {0}";
            t[Str.FinalStandings] = "Endstand";
            t[Str.SuddenDeath] = "Sudden Death. Die Zeit wird mit jeder Frage kürzer";
            t[Str.SuddenDeathShort] = "Sudden Death";
            t[Str.Spectating] = "Sie sehen dem restlichen Spiel zu";
            t[Str.OnlineDisconnected] = "Verbindung zum Spiel verloren";
            t[Str.OnlineUnavailable] = "Online-Spiel ist nicht verfügbar";
            t[Str.OnlineNoInternet] = "Keine Internetverbindung";
            t[Str.OnlineTimeout] = "Der Server hat nicht geantwortet";
            t[Str.OnlineOtherError] = "Der Online-Dienst meldet einen Fehler";

            t[Str.Leaderboard] = "Bestenliste";
            t[Str.LeaderboardLoading] = "Wird geladen";
            t[Str.LeaderboardFailed] = "Die Bestenliste konnte nicht geladen werden";
            t[Str.LeaderboardRange] = "Plätze {0} bis {1}";
            t[Str.YourPlace] = "Ihr Platz {0}";

            t[Str.CandidateInfo] = "Kandidat {0}";
            t[Str.Job] = "Beruf {0}";
            t[Str.Hobby] = "Hobby {0}";

            t[Str.ScreenDumpWritten] = "Bildschirm gespeichert unter {0}";
            t[Str.ScreenDumpFailed] = "Bildschirmauszug konnte nicht geschrieben werden";

            t[Str.HelpTitle] = "Tastenliste Millionär Barrierefreiheit";
            t[Str.HelpGlobal] =
                "F1 wo bin ich. F2 wiederholen. F3 Sprache ein oder aus. F6 diese Tastenliste. F7 Bildschirm in Datei schreiben. " +
                "Komma und Punkt gehen im Gesprochenen zurück und vor. Umschalt plus Komma oder Punkt springt zum ältesten oder neuesten Eintrag";
            t[Str.HelpNavigation] =
                "Pfeiltasten bewegen. Enter aktiviert. Leertaste beschreibt den Eintrag ausführlich. Escape oder Rücktaste geht zurück. " +
                "Pos1 und Ende springen zum ersten und letzten Eintrag. In langen Listen Buchstaben tippen zum Suchen";
            t[Str.HelpGameplay] =
                "R wiederholt Frage und alle Antworten. N die Fragenummer. L die Gewinnleiter. M worum gespielt wird. " +
                "W was sicher ist. J die Joker und welche noch übrig sind. P das Publikumsergebnis. T die Restzeit. " +
                "I die Kandidatenbiografie. Alt plus M das Guthaben im Shop";
            t[Str.HelpOnline] =
                "Online: O Lobby-Status. U Rang, Punkte und wie viele noch im Spiel sind. " +
                "S öffnet und schließt die Rangliste, die Sie mit den Pfeiltasten durchgehen";
            t[Str.HelpEnd] = "Ende der Tastenliste";
        }
    }
}
