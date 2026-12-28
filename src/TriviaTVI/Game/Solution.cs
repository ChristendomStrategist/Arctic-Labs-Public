using System;
using System.Collections.Generic;
using TriviaTVI.Ui;

namespace TriviaTVI.Game
{
    /// <summary>
    /// After a map or number line question the game shows the right answer in a
    /// box ("The correct answer is: Utah", "The correct answer is: 350
    /// centimeters") while the host says it. The box is spoken when it comes up.
    /// Multiple choice answers need nothing: their texts were read with the keys.
    /// </summary>
    internal static class Solution
    {
        private static readonly string[] Classes = { "WBP_LocationPicker_SolutionWidget_C", "WBP_LinearRange_SolutionWidget_C" };

        private static string _said;
        private static DateTime _goneSince = DateTime.MaxValue;

        public static void Reset()
        {
            _said = null;
            _goneSince = DateTime.MaxValue;
            _spotUntil = DateTime.MinValue;
        }

        private static DateTime _spotUntil;

        public static void Tick()
        {
            // Where an exact spot on a map was: its marker comes up beside the box.
            if (DateTime.Now < _spotUntil && MapPicker.AnswerSpot(Score.AllPlayers().Count == 1) is string spot)
            {
                _spotUntil = DateTime.MinValue;
                Log.Screen("solution spot: " + spot);
                Speech.Add(spot + ".");
            }
            string text = Shown(out string answer);
            if (text == null)
            {
                // The box fades in and out: only a box gone for a while is gone.
                if (_goneSince == DateTime.MaxValue) _goneSince = DateTime.Now;
                else if ((DateTime.Now - _goneSince).TotalMilliseconds > 1500) _said = null;
                return;
            }
            _goneSince = DateTime.MaxValue;
            // Once per answer, even if the heading fades in a moment later.
            if (answer == _said) return;
            _said = answer;
            Log.Screen("solution: " + text);
            Speech.Add(text);
            if (Question.Asked == Question.Kind.Map) _spotUntil = DateTime.Now.AddSeconds(8);
        }

        private static string Shown(out string answer)
        {
            answer = null;
            foreach (var cls in Classes)
            {
                // The box of an earlier question lingers: only one on the screen counts.
                var w = Focus.Shown(cls);
                if (w.IsNull || !Focus.InViewport(w)) continue;
                var t = w.Obj("CorrectAnswerText");
                if (t.IsNull || !Widgets.IsShown(t)) continue;
                string s = TextUtil.ForSpeech(Widgets.OwnText(t));
                if (string.IsNullOrEmpty(s)) continue;
                // The box's own heading ("The correct answer is:", in the game's language)
                // is a text of its own, drawn above the answer.
                var heading = new List<string>();
                foreach (var other in Focus.TextsIn(w, true))
                {
                    if (other == t) continue;
                    string h = TextUtil.ForSpeech(Widgets.OwnText(other));
                    if (!string.IsNullOrEmpty(h) && h != s) heading.Add(h);
                }
                heading.Add(s);
                answer = s;
                return TextUtil.Sentences(heading);
            }
            return null;
        }
    }
}
