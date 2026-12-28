using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace VI_Millionaire
{
    /// <summary>
    /// Shared read access to the quiz itself: the question, the answers, the prize ladder, the
    /// lifelines and the clock.
    /// </summary>
    /// <remarks>
    /// Everything the gameplay screens and the information keys need comes from one place, so a
    /// field the game renames is fixed once rather than in five screens. Every accessor returns
    /// an empty result rather than throwing, because these run from a per-frame postfix.
    /// </remarks>
    public static class Gameplay
    {
        /// <summary>
        /// Field names the question text might live under. The old mod hard-coded a guessing
        /// chain inline; keeping the candidates in one list means adding a name found in a later
        /// game version is a one-line change.
        /// </summary>
        private static readonly string[] QuestionFields =
        {
            "mQuestion", "mQuestionTxt", "mQuestionText", "mQuestionLabel"
        };

        /// <summary>
        /// The countdown displays, verified against the game's own UIController.
        /// </summary>
        /// <remarks>
        /// There are two, because the game shows the clock in two places: <c>mAnswerTimerText</c>
        /// during a question, and <c>mClockDigital</c> on the presenter's clock. Whichever is
        /// currently drawn is the one that answers.
        /// </remarks>
        private static readonly string[] TimerFields =
        {
            "mAnswerTimerText", "mClockDigital"
        };

        private static object cachedController;
        private static int cachedControllerFrame = -1;

        /// <summary>
        /// The live UIController, or null when no game is running.
        /// </summary>
        /// <remarks>
        /// Cached for the frame, and that is not a micro-optimisation. The watcher reaches this
        /// eight or so times per frame, and if <c>sInstance</c> is not the real field name — it is
        /// unverified, like everything else in this file — every one of those falls through to a
        /// full scene scan. Uncached, a wrong guess about one field name would not degrade a
        /// feature, it would halve the frame rate.
        /// </remarks>
        public static object Controller
        {
            get
            {
                int frame;
                try { frame = UnityEngine.Time.frameCount; }
                catch { frame = -1; }

                // Keyed on having looked this frame, not on having found something. Testing the
                // cached value instead means a frame where the answer is legitimately null — any
                // frame in the menus — misses the cache on every single call and pays for a full
                // scene scan each time, which is the opposite of what this cache is for.
                if (frame == cachedControllerFrame) return cachedController;
                cachedControllerFrame = frame;

                object instance = GameReflect.GetStatic<object>("UIController", "sInstance");

                // sInstance is null between scenes; fall back to a scene search so the
                // information keys still work during the first frames of a round.
                if (!GameReflect.Alive(instance)) instance = GameReflect.FindActive("UIController");

                cachedController = GameReflect.Alive(instance) ? instance : null;
                return cachedController;
            }
        }

        /// <summary>
        /// The player's spending balance, read from whichever menu is showing it.
        /// </summary>
        /// <remarks>
        /// The game's currency is "neurons", and the balance is not on the shop itself — both the
        /// shop and the pack picker hold a <c>MenuPlayerInfo</c>, and that is where
        /// <c>mNeurons</c> lives. The old mod looked for <c>mMoneyTxt</c> on the shop, which does
        /// not exist, so the balance hotkey could never have worked.
        ///
        /// Pass the menu to read it from, or null to find whichever is currently open.
        /// </remarks>
        public static string Balance(object menu = null)
        {
            object host = menu;

            if (host == null)
            {
                host = GameReflect.FindActive("MenuShop");
                if (host == null) host = GameReflect.FindActive("PackSelection");
            }

            if (host == null) return "";

            object playerInfo = GameReflect.GetMember(host, "mPlayerInfo");
            if (playerInfo == null) return "";

            string text = GameReflect.TextField(playerInfo, "mNeurons");
            if (!string.IsNullOrEmpty(text)) return text;

            // The numeric field is the same value without the formatting the label applies.
            int amount = GameReflect.Get(playerInfo, "mCurrentNeurons", int.MinValue);
            return amount == int.MinValue ? "" : amount.ToString();
        }

        /// <summary>Drops the cached controller. Called on a scene change.</summary>
        public static void Reset()
        {
            cachedController = null;
            cachedControllerFrame = -1;
            LadderOrderKnown = false;
        }

        public static bool InGame
        {
            get { return Controller != null; }
        }

        // ------------------------------------------------------------ question

        public static string QuestionText()
        {
            object controller = Controller;
            if (controller == null) return "";

            for (int i = 0; i < QuestionFields.Length; i++)
            {
                object member = GameReflect.GetMember(controller, QuestionFields[i]);
                if (member == null) continue;

                string text = GameReflect.TextOf(member);
                if (!string.IsNullOrEmpty(text)) return text;

                // Some builds wrap the label in a small struct; look one level in.
                string nested = GameReflect.TextField(member, "mText");
                if (!string.IsNullOrEmpty(nested)) return nested;
            }

            return "";
        }

        // ------------------------------------------------------------ answers

        /// <summary>One answer slot as the mod sees it.</summary>
        public struct AnswerSlot
        {
            public int Index;
            public string Letter;
            public string Text;
            public bool Visible;
        }

        /// <summary>
        /// Every answer slot, including ones a lifeline has emptied.
        /// </summary>
        /// <remarks>
        /// Visibility is how the fifty-fifty lifeline is detected: the game does not remove the
        /// slots, it fades them out. The old mod read the same alpha value but, when it found an
        /// invisible answer, logged an error and said nothing at all — so after a fifty-fifty the
        /// player arrowed onto a removed answer and heard silence, which reads exactly like a
        /// crashed mod.
        /// </remarks>
        public static List<AnswerSlot> Answers()
        {
            List<AnswerSlot> slots = new List<AnswerSlot>();

            object controller = Controller;
            if (controller == null) return slots;

            IList answers = GameReflect.GetList(controller, "mAnswers");
            if (answers == null) return slots;

            for (int i = 0; i < answers.Count; i++)
            {
                object entry = answers[i];
                object label = GameReflect.GetMember(entry, "mAnswer");

                slots.Add(new AnswerSlot
                {
                    Index = i,
                    Letter = MenuHelper.AnswerLetter(i),
                    Text = GameReflect.TextOf(label),
                    Visible = GameReflect.IsVisible(label)
                });
            }

            // While a question fades in, every slot reads as invisible. Treating that as "all
            // four removed" would be nonsense, so an all-invisible board is taken as not yet
            // drawn and every slot is reported as present.
            bool anyVisible = false;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].Visible) { anyVisible = true; break; }
            }

            if (!anyVisible)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    AnswerSlot slot = slots[i];
                    slot.Visible = true;
                    slots[i] = slot;
                }
            }

            return slots;
        }

        /// <summary>"B. Zeus", or just "Zeus" when the player turned letters off.</summary>
        public static string DescribeAnswer(AnswerSlot slot)
        {
            if (string.IsNullOrEmpty(slot.Text)) return slot.Letter;
            return AccessSettings.AnnounceAnswerLetters ? slot.Letter + ". " + slot.Text : slot.Text;
        }

        public static int HighlightedAnswer()
        {
            return GameReflect.Get(Controller, "mCurrentAnswerHighlighted", -1);
        }

        /// <summary>
        /// Whether the player has already committed to an answer on this question.
        /// </summary>
        /// <remarks>
        /// This is the flag the game sets when the answer is locked in, and it is what tells the
        /// mod to stop driving the board. Moving after this point would rewrite
        /// <c>mCurrentAnswerHighlighted</c> — the record of what the player actually chose —
        /// while the reveal is playing.
        /// </remarks>
        public static bool AnswerLockedIn()
        {
            return GameReflect.Get(AnswerStep, "mAnswerSelected", false);
        }

        /// <summary>
        /// Moves the game's answer cursor.
        /// </summary>
        /// <remarks>
        /// Writing the index is the part that matters: the game locks in whatever
        /// <c>mCurrentAnswerHighlighted</c> holds, so this is what makes Enter pick the answer the
        /// player was told they were on.
        ///
        /// The repaint used to be a guessing chain of five method names — <c>HighlightAnswer</c>,
        /// <c>RefreshAnswers</c> and so on — and a log from a played round shows every one of them
        /// missing, so nothing had ever redrawn anything. The game paints the highlight inside
        /// <c>MoveInAnswer</c>, which the mod now moves in place of, so the images are set here
        /// directly instead. It is presentation only, for anyone watching the screen, and it is
        /// allowed to fail without the move failing.
        /// </remarks>
        public static void SetHighlightedAnswer(int index)
        {
            object controller = Controller;
            if (controller == null) return;

            GameReflect.Set(controller, "mCurrentAnswerHighlighted", index);
            PaintHighlight(GameReflect.GetList(controller, "mAnswers"), index);
        }

        /// <summary>
        /// Lights the highlight image on one row of a strip and clears it on the others.
        /// </summary>
        /// <remarks>
        /// <c>Answer</c> and <c>Lifeline</c> are both structs held in arrays, so reading an
        /// element hands back a copy. That is harmless here precisely because nothing is written
        /// back: <c>mHighlight</c> is a reference to a live <c>Image</c>, and the copy points at
        /// the same one the game does.
        /// </remarks>
        private static void PaintHighlight(IList strip, int index)
        {
            if (strip == null) return;

            for (int i = 0; i < strip.Count; i++)
            {
                try
                {
                    UnityEngine.UI.Graphic highlight =
                        GameReflect.GetMember(strip[i], "mHighlight") as UnityEngine.UI.Graphic;

                    if (ReferenceEquals(highlight, null) || highlight == null) continue;

                    highlight.enabled = i == index;
                }
                catch (Exception ex)
                {
                    Log.Exception("Gameplay.PaintHighlight", ex);
                    return;
                }
            }
        }

        /// <summary>The correct answer's index, meaningful only once the game has revealed it.</summary>
        public static int CorrectAnswerIndex()
        {
            return GameReflect.InvokeResult(Controller, "GetRightAnswerValue", -1);
        }

        // ------------------------------------------------------------ lifelines

        public struct LifelineSlot
        {
            public int Index;
            public string Name;
            public bool Available;
        }

        /// <summary>
        /// The lifelines and, critically, whether each one is still there.
        /// </summary>
        /// <remarks>
        /// The old mod read only the lifeline's name, so a player could not tell a spent lifeline
        /// from an unspent one; selecting an already-used lifeline produced the same announcement
        /// as selecting a fresh one, and then nothing happened.
        ///
        /// The used flag is not a documented field, so several plausible names are tried and, if
        /// none resolve, availability falls back to whether the icon is still drawn.
        /// </remarks>
        public static List<LifelineSlot> Lifelines()
        {
            List<LifelineSlot> slots = new List<LifelineSlot>();

            object controller = Controller;
            if (controller == null) return slots;

            IList lifelines = GameReflect.GetList(controller, "mLifelines");
            if (lifelines == null) return slots;

            for (int i = 0; i < lifelines.Count; i++)
            {
                object entry = lifelines[i];

                slots.Add(new LifelineSlot
                {
                    Index = i,
                    Name = MenuHelper.Humanize(GameReflect.GetMember(entry, "mValue")),
                    Available = LifelineAvailable(entry)
                });
            }

            return slots;
        }

        /// <summary>
        /// Whether a lifeline has not been spent yet.
        /// </summary>
        /// <remarks>
        /// <c>Lifeline.mUsed</c> is an <c>Image</c>, not a flag — the game marks a spent lifeline
        /// by drawing a cross over it. Treating it as a boolean, which is the obvious reading of
        /// the name, silently reports every lifeline as available forever: the value is never a
        /// <c>bool</c>, so the test just falls through. Its visibility is the real answer.
        /// </remarks>
        private static bool LifelineAvailable(object entry)
        {
            object used = GameReflect.GetMember(entry, "mUsed");
            if (used is bool) return !(bool)used;
            if (used != null) return !GameReflect.IsVisible(used);

            return true;
        }

        public static int HighlightedLifeline()
        {
            return GameReflect.Get(Controller, "mCurrentLifelineHighlighted", -1);
        }

        private static object cachedAnswerStep;
        private static int cachedAnswerStepFrame = -1;

        /// <summary>
        /// The live answer step, cached for the frame — <c>AnswerStep</c> offline, its online
        /// sibling <c>AnswerOnline</c> in a match.
        /// </summary>
        /// <remarks>
        /// The two are separate classes under <c>BaseStep</c>, not one deriving from the other.
        /// Looking only for the offline one meant <see cref="AnswerLockedIn"/> answered false for
        /// the whole of an online question, so the board kept driving the game's highlight after
        /// the player had committed — writing over the record of what they had actually chosen
        /// while the answer was being revealed.
        /// </remarks>
        public static object AnswerStep
        {
            get
            {
                int frame;
                try { frame = UnityEngine.Time.frameCount; }
                catch { frame = -1; }

                // Keyed on having looked this frame rather than on having found something, for
                // the same reason as Controller above: this one is resolved by scene search every
                // time, so a null answer that does not stick costs a scan per call.
                if (frame == cachedAnswerStepFrame) return cachedAnswerStep;
                cachedAnswerStepFrame = frame;

                object found = GameReflect.FindActive("AnswerStep");
                if (!GameReflect.Alive(found)) found = GameReflect.FindActive("AnswerOnline");

                cachedAnswerStep = GameReflect.Alive(found) ? found : null;
                return cachedAnswerStep;
            }
        }

        /// <summary>
        /// Whether the player is choosing a lifeline rather than an answer.
        /// </summary>
        /// <remarks>
        /// This has to come from <c>AnswerStep.mLifelineSelected</c>, not from whether a lifeline
        /// is highlighted. The highlight index remembers the last lifeline the cursor touched and
        /// stays at that value afterwards, so treating "index is zero or more" as the context
        /// meant the mod believed the player was in the lifeline strip for the rest of the
        /// question. It then announced lifelines while they were trying to answer, and stopped
        /// announcing answer movement altogether — which is how a player ends up pressing Enter
        /// blind and spending a lifeline they meant to keep.
        /// </remarks>
        public static bool InLifelineContext()
        {
            // Online has no lifelines at all — AnswerOnline carries no lifeline handler, and the
            // mode is a straight elimination race. The strip is still in the studio scene, so
            // without this a highlight the prefab left switched on could open the lifeline screen
            // over an online question and take the arrows with it.
            if (OnlineFlow.Active) return false;

            // Whichever lifeline the cursor is on has its highlight image drawn, and none of them
            // does when the cursor is on the answers. That is the same thing a sighted player
            // reads off the screen, and unlike the flags it cannot go stale.
            //
            // Both of AnswerStep's flags were tried first and both were wrong: IsLifeline() and
            // mLifelineSelected stayed false for an entire logged session, including while the
            // player was in the strip. They describe something else.
            IList lifelines = GameReflect.GetList(Controller, "mLifelines");
            if (lifelines == null) return false;

            for (int i = 0; i < lifelines.Count; i++)
            {
                if (GameReflect.IsVisible(GameReflect.GetMember(lifelines[i], "mHighlight"))) return true;
            }

            return false;
        }

        /// <summary>Which lifeline the cursor is on, from the same highlight images.</summary>
        public static int HighlightedLifelineByImage()
        {
            IList lifelines = GameReflect.GetList(Controller, "mLifelines");
            if (lifelines == null) return -1;

            for (int i = 0; i < lifelines.Count; i++)
            {
                if (GameReflect.IsVisible(GameReflect.GetMember(lifelines[i], "mHighlight"))) return i;
            }

            return -1;
        }


        public static void SetHighlightedLifeline(int index)
        {
            object controller = Controller;
            if (controller == null) return;

            // Index only, deliberately. The answers get their highlight images painted to match,
            // but the lifelines must not: InLifelineContext reads those same images to decide
            // whether the player is in the strip at all. Painting one here would make the mod its
            // own sensor — the strip would look occupied because the mod had just lit it, and the
            // lifeline screen would never close again.
            GameReflect.Set(controller, "mCurrentLifelineHighlighted", index);
        }

        // ------------------------------------------------------------ prize ladder

        public struct Rung
        {
            public int Index;
            public string Text;
            public double Value;
            public bool IsCurrent;
        }

        /// <summary>
        /// The prize ladder in ascending money order, whichever order the game stores it in.
        /// </summary>
        /// <remarks>
        /// The array could be stored bottom-up or top-down and nothing in the old code
        /// established which. Rather than guess — and a guess here is expensive, because it turns
        /// "what do I keep if I walk away" into a wrong number that costs the player money — the
        /// amounts are parsed out of the rung labels and sorted. A ladder whose labels do not
        /// parse is reported in stored order and the walk-away figure is withheld.
        /// </remarks>
        public static List<Rung> Ladder()
        {
            List<Rung> rungs = new List<Rung>();

            object controller = Controller;
            if (controller == null) return rungs;

            IList steps = GameReflect.GetList(controller, "mSteps");
            if (steps == null) return rungs;

            int current = GameReflect.Get(controller, "mPyramidIndex", -1);

            for (int i = 0; i < steps.Count; i++)
            {
                string text = GameReflect.TextField(steps[i], "mValue");
                if (string.IsNullOrEmpty(text)) continue;

                rungs.Add(new Rung
                {
                    Index = i,
                    Text = text,
                    Value = ParseAmount(text),
                    IsCurrent = i == current
                });
            }

            bool allParsed = true;
            for (int i = 0; i < rungs.Count; i++)
            {
                if (rungs[i].Value < 0) { allParsed = false; break; }
            }

            LadderOrderKnown = allParsed || rungs.Count <= 1;

            if (allParsed && rungs.Count > 1)
            {
                rungs.Sort(delegate (Rung a, Rung b) { return a.Value.CompareTo(b.Value); });
            }

            return rungs;
        }

        /// <summary>
        /// Whether the ladder could be put into money order, set by the last <see cref="Ladder"/>.
        /// </summary>
        /// <remarks>
        /// The game may store the rungs bottom-up or top-down and nothing tells us which, so the
        /// order is recovered by parsing the amounts. When a label does not parse — an unfamiliar
        /// currency format, a placeholder — the order is unknown, and anything that depends on
        /// which rung is "below" the current one has to be withheld rather than guessed. Guessing
        /// wrong here means telling the player they have banked more than they have.
        /// </remarks>
        public static bool LadderOrderKnown { get; private set; }

        /// <summary>The rung being played for, or an empty string when unavailable.</summary>
        public static string CurrentPrize()
        {
            List<Rung> rungs = Ladder();
            for (int i = 0; i < rungs.Count; i++)
            {
                if (rungs[i].IsCurrent) return rungs[i].Text;
            }
            return "";
        }

        /// <summary>
        /// What the player keeps by walking away now: the rung below the one in play.
        /// </summary>
        /// <remarks>
        /// The old mod called this "Won", which is ambiguous in a way that costs money. Walking
        /// away and answering wrongly pay differently — answering wrongly drops you to the last
        /// guaranteed level, which is not necessarily the rung below. This value is only ever
        /// announced as the walk-away figure, and the mod does not claim to know the guaranteed
        /// level unless the game exposes one.
        /// </remarks>
        public static string WalkAwayPrize()
        {
            List<Rung> rungs = Ladder();

            // Without a known order, "the rung below" is meaningless: if the array runs top-down
            // this would name the rung above and overstate what the player has banked.
            if (!LadderOrderKnown) return "";

            for (int i = 0; i < rungs.Count; i++)
            {
                if (!rungs[i].IsCurrent) continue;
                return i == 0 ? "" : rungs[i - 1].Text;
            }

            return "";
        }

        /// <summary>One-based question number, or 0 when the ladder order could not be recovered.</summary>
        public static int QuestionNumber()
        {
            List<Rung> rungs = Ladder();
            if (!LadderOrderKnown) return 0;

            for (int i = 0; i < rungs.Count; i++)
            {
                if (rungs[i].IsCurrent) return i + 1;
            }
            return 0;
        }

        public static int LadderSize()
        {
            return Ladder().Count;
        }

        // ------------------------------------------------------------ audience

        /// <summary>The audience percentages by answer letter, or an empty list when not shown.</summary>
        public static List<string> AudienceResult()
        {
            List<string> results = new List<string>();

            object controller = Controller;
            if (controller == null) return results;

            IList containers = GameReflect.GetList(controller, "askPublicContainers");
            if (containers == null) return results;

            for (int i = 0; i < containers.Count; i++)
            {
                string percent = GameReflect.TextField(containers[i], "percent");
                if (string.IsNullOrEmpty(percent)) continue;

                results.Add(MenuHelper.AnswerLetter(i) + " " + percent);
            }

            return results;
        }

        // ------------------------------------------------------------ clock

        /// <summary>Seconds left on the countdown, or -1 when there is no readable timer.</summary>
        public static int SecondsRemaining()
        {
            object controller = Controller;
            if (controller == null) return -1;

            for (int i = 0; i < TimerFields.Length; i++)
            {
                object member = GameReflect.GetMember(controller, TimerFields[i]);
                if (member == null) continue;

                if (member is float) return (int)Math.Ceiling((float)member);
                if (member is int) return (int)member;

                if (!GameReflect.IsVisible(member)) continue;

                int parsed = ParseSeconds(GameReflect.TextOf(member));
                if (parsed >= 0) return parsed;
            }

            return -1;
        }

        // ------------------------------------------------------------ helpers

        /// <summary>Digits out of a prize label, ignoring currency and separators. -1 on failure.</summary>
        private static double ParseAmount(string text)
        {
            if (string.IsNullOrEmpty(text)) return -1;

            StringBuilder digits = new StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                if (char.IsDigit(text[i])) digits.Append(text[i]);
            }

            if (digits.Length == 0) return -1;

            double value;
            return double.TryParse(digits.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
                ? value
                : -1;
        }

        /// <summary>Reads "0:23" or "23" as seconds. -1 when it is not a clock.</summary>
        private static int ParseSeconds(string text)
        {
            if (string.IsNullOrEmpty(text)) return -1;

            string trimmed = text.Trim();
            int colon = trimmed.IndexOf(':');

            if (colon > 0)
            {
                int minutes, seconds;
                if (int.TryParse(trimmed.Substring(0, colon), out minutes) &&
                    int.TryParse(trimmed.Substring(colon + 1), out seconds))
                {
                    return minutes * 60 + seconds;
                }
                return -1;
            }

            int plain;
            return int.TryParse(trimmed, out plain) ? plain : -1;
        }

    }
}
