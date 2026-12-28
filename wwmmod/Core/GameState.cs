using System;
using System.Collections.Generic;

namespace VI_Millionaire
{
    /// <summary>
    /// The handful of facts the game shows once and then throws away.
    /// </summary>
    /// <remarks>
    /// Most of what the mod says is read live out of the game whenever the player asks. A few
    /// things cannot be: the two answers the fifty-fifty lifeline removed are simply gone from
    /// the screen afterwards, the friend's answer is spoken by a voice actor and then never
    /// referenced again, and the audience bars stop existing when the overlay closes.
    ///
    /// A sighted player sees all of these while they are on screen and remembers them. Keeping
    /// them here is what lets a blind player ask again a minute later, which is the difference
    /// between the lifelines being usable and being decorative.
    /// </remarks>
    public static class GameState
    {
        /// <summary>Answer letters the fifty-fifty lifeline removed this question.</summary>
        public static readonly List<string> RemovedAnswers = new List<string>();

        /// <summary>The audience percentages, keyed by answer letter, from the last vote.</summary>
        public static readonly List<string> AudienceResult = new List<string>();

        /// <summary>Who was phoned and what they said, as the game displayed it.</summary>
        public static string FriendName = "";
        public static string FriendAnswer = "";

        /// <summary>What the host advised, when the ask-the-host lifeline was used.</summary>
        public static string HostAdvice = "";

        /// <summary>The answer the player locked in, so "what did I pick" survives the reveal.</summary>
        public static string LockedInAnswer = "";

        /// <summary>Question text as last read, so the repeat key works between questions.</summary>
        public static string QuestionText = "";

        /// <summary>One-based question number, or 0 when unknown.</summary>
        public static int QuestionNumber;

        /// <summary>Seconds last announced, so the countdown only speaks on a threshold.</summary>
        public static int LastAnnouncedSecond = -1;

        /// <summary>True between a question appearing and its result being resolved.</summary>
        public static bool QuestionInProgress;

        /// <summary>
        /// Set when the fifty-fifty lifeline starts, cleared once its removal has been announced.
        /// </summary>
        /// <remarks>
        /// The board changing is not by itself evidence of a removal — answers fade in when a
        /// question appears and fade out at the reveal, and both look identical to two answers
        /// vanishing. This is the game telling us a real removal is coming, so the visual check
        /// only has to work out <em>which</em> two went, never <em>whether</em> any did.
        /// </remarks>
        public static bool FiftyFiftyPending;

        /// <summary>
        /// Set when the ask-the-audience lifeline starts, cleared once its result is announced.
        /// </summary>
        /// <remarks>
        /// The percentage labels are not blank before the lifeline runs — they sit at "100%" — so
        /// watching them fill announced "Audience vote. A 100%. B 100%. C 100%. D 100%" at the
        /// start of every question, before the player had used anything.
        /// </remarks>
        public static bool AudiencePending;

        /// <summary>Clears the per-question facts. Called whenever a new question starts.</summary>
        public static void NewQuestion()
        {
            RemovedAnswers.Clear();
            AudienceResult.Clear();
            FriendName = "";
            FriendAnswer = "";
            HostAdvice = "";
            LockedInAnswer = "";
            LastAnnouncedSecond = -1;
            FiftyFiftyPending = false;
            AudiencePending = false;
            QuestionInProgress = true;
        }

        /// <summary>Clears everything, including facts that outlive a single question.</summary>
        public static void Reset()
        {
            NewQuestion();
            QuestionText = "";
            QuestionNumber = 0;
            QuestionInProgress = false;
        }

        /// <summary>"A and C removed", or an empty string when the lifeline has not been used.</summary>
        public static string DescribeRemoved()
        {
            if (RemovedAnswers.Count == 0) return "";
            return Loc.Format(Str.AnswerRemoved, string.Join(", ", RemovedAnswers.ToArray()));
        }
    }
}
