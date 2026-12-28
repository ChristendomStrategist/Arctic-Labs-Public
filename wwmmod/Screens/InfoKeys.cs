using System;
using System.Collections.Generic;
using UnityEngine;

namespace VI_Millionaire
{
    /// <summary>
    /// The information keys: ask the game a question without moving anything.
    /// </summary>
    /// <remarks>
    /// These replace the eight scattered hotkeys the old mod had, and fix three problems they
    /// shared.
    ///
    /// Six of the eight lived inside postfixes on <c>UIController.Update</c>, so they simply did
    /// not exist on the main menu, in the shop, or during a load — a player pressing the
    /// documented key heard nothing and reasonably concluded the mod was broken. Every key here
    /// is read from the mod's own frame pump, so it works everywhere.
    ///
    /// M was handled twice: once bare, and once with Alt for the shop balance. Both fired on
    /// Alt+M, and since every announcement interrupted the previous one the player heard a
    /// fragment of one and then the other. Modifiers are now part of the match.
    ///
    /// And a key pressed in the wrong place said nothing at all. Silence is the one thing a
    /// screen-reader user cannot interpret, so every key here answers — with the information, or
    /// with a plain statement that it is not available on this screen.
    /// </remarks>
    public static class InfoKeys
    {
        /// <summary>Registers the keys with the router. Called once at startup.</summary>
        public static void Register()
        {
            AccessRouter.ContextHandlers.Add(Handle);
        }

        private static bool Handle(AccessKey key)
        {
            // Alt+M is the shop balance and must be matched before bare M, or the two collide the
            // way they did before.
            if (key.Code == KeyCode.M && key.Alt && !key.Control && !key.Shift)
            {
                return Balance();
            }

            if (!key.Plain) return false;

            // A screen that wants letters for searching gets them first: typing "s" to find a
            // pack must not be swallowed by the "walk away" key.
            AccessScreen top = ScreenStack.Top;
            if (key.IsLetterOrDigit && top != null && top.SupportsTypeahead) return false;

            switch (key.Code)
            {
                case KeyCode.R: return RepeatQuestion();
                case KeyCode.N: return QuestionNumber();
                case KeyCode.L: return Ladder();
                case KeyCode.M: return PlayingFor();
                case KeyCode.W: return WalkAway();
                case KeyCode.J: return Lifelines();
                case KeyCode.P: return Audience();
                case KeyCode.T: return TimeRemaining();
                case KeyCode.I: return CandidateBiography();
            }

            return false;
        }

        // ------------------------------------------------------------ handlers

        /// <summary>
        /// The player's coin balance, read straight off the shop rather than from a screen.
        /// </summary>
        /// <remarks>
        /// Going to the live MenuShop rather than through <see cref="ShopScreen"/> means the key
        /// answers even when the mod's own shop screen is not the one in focus — for instance
        /// while a buy prompt is up over it.
        /// </remarks>
        private static bool Balance()
        {
            object shop = GameReflect.FindActive("MenuShop");
            string money = shop == null ? "" : Gameplay.Balance(shop);

            Speech.Say(string.IsNullOrEmpty(money)
                ? Loc.Get(Str.NoItems)
                : Loc.Format(Str.Balance, money), SpeechPriority.High);
            return true;
        }

        private static bool RepeatQuestion()
        {
            if (!Gameplay.InGame) { NotHere(Str.NoQuestion); return true; }

            // Marked in the log, because a repeat and a mod-initiated re-announcement produce
            // byte-identical output. A played match showed the board read twice per question with
            // no way to tell from the log which it was; the player confirmed it was this key, and
            // the line stays so the same question never has to be asked again.
            if (AccessSettings.VerboseLogging) Log.Speech("[key] R repeat question");

            QuestionScreen.Instance.Refresh();
            QuestionScreen.Instance.AnnounceBoard();
            return true;
        }

        private static bool QuestionNumber()
        {
            int number = Gameplay.QuestionNumber();
            int total = Gameplay.LadderSize();

            if (number <= 0 || total <= 0) { NotHere(Str.NoQuestion); return true; }

            Speech.Say(Loc.Get(Str.Question) + " " + Loc.Format(Str.PositionOf, number, total),
                SpeechPriority.High);
            return true;
        }

        private static bool Ladder()
        {
            if (!Gameplay.InGame) { NotHere(Str.LadderEmpty); return true; }

            // L opens the ladder as a screen the player can walk, rather than reciting fifteen
            // rungs in one breath. The summary comes first, so a player who only wanted "where am
            // I on the ladder" has it immediately and can press Escape.
            LadderScreen.Instance.Toggle();
            return true;
        }

        private static bool PlayingFor()
        {
            string prize = Gameplay.CurrentPrize();
            if (string.IsNullOrEmpty(prize)) { NotHere(Str.LadderEmpty); return true; }

            Speech.Say(Loc.Format(Str.PlayingFor, prize), SpeechPriority.High);
            return true;
        }

        /// <summary>
        /// What walking away right now is worth.
        /// </summary>
        /// <remarks>
        /// The old key said "Won: 16,000", which is ambiguous in a way that costs real money:
        /// what you keep by walking away and what you keep by answering wrongly are different
        /// numbers, and a player told they had banked 16,000 would gamble on it. The phrasing
        /// here names the situation it applies to.
        /// </remarks>
        private static bool WalkAway()
        {
            if (!Gameplay.InGame) { NotHere(Str.LadderEmpty); return true; }

            string walkAway = Gameplay.WalkAwayPrize();
            Speech.Say(string.IsNullOrEmpty(walkAway)
                ? Loc.Get(Str.GuaranteedNothing)
                : Loc.Format(Str.Guaranteed, walkAway), SpeechPriority.High);
            return true;
        }

        private static bool Lifelines()
        {
            if (!Gameplay.InGame) { NotHere(Str.LifelineNone); return true; }

            LifelineScreen.AnnounceAvailability();
            return true;
        }

        /// <summary>
        /// The audience result, plus the friend's answer and the host's advice if either lifeline
        /// has been used this question.
        /// </summary>
        /// <remarks>
        /// The friend and the host deliver their answers as voice-over. The old mod read the
        /// friend's name and job off the picker and then never touched the answer itself, so the
        /// most information-dense lifeline in the game returned nothing a blind player could act
        /// on. Whatever the patches manage to capture is replayed here.
        /// </remarks>
        private static bool Audience()
        {
            bool saidSomething = false;

            if (GameState.AudienceResult.Count > 0)
            {
                Speech.Say(GameplayWatcher.DescribeAudience(GameState.AudienceResult), SpeechPriority.High);
                saidSomething = true;
            }

            if (!string.IsNullOrEmpty(GameState.FriendAnswer))
            {
                Speech.Say(Loc.Format(Str.FriendSays, GameState.FriendName, GameState.FriendAnswer));
                saidSomething = true;
            }

            if (!string.IsNullOrEmpty(GameState.HostAdvice))
            {
                Speech.Say(GameState.HostAdvice);
                saidSomething = true;
            }

            if (!saidSomething) NotHere(Str.NoAudienceResults);
            return true;
        }

        private static bool TimeRemaining()
        {
            int seconds = Gameplay.SecondsRemaining();

            Speech.Say(seconds < 0
                ? Loc.Get(Str.NoTimer)
                : Loc.Format(Str.TimeRemaining, seconds), SpeechPriority.High);
            return true;
        }

        /// <summary>
        /// The selected candidate's biography.
        /// </summary>
        /// <remarks>
        /// Only meaningful on the character screen, which owns the biography text; elsewhere this
        /// says so rather than going quiet. The old version scanned the whole scene for the first
        /// active candidate object, which is not necessarily the selected one — a player could
        /// hear one person's biography and pick a different person on the strength of it.
        /// </remarks>
        private static bool CandidateBiography()
        {
            AccessScreen top = ScreenStack.Top;
            if (top == null || top != CandidateSelectScreen.Instance)
            {
                NotHere(Str.NoItems);
                return true;
            }

            top.DescribeInFull();
            return true;
        }

        /// <summary>
        /// Says why there is nothing to report. Never leave a documented key silent — silence is
        /// indistinguishable from a broken mod.
        /// </summary>
        private static void NotHere(Str reason)
        {
            Speech.Say(Loc.Get(reason), SpeechPriority.High);
        }
    }
}
