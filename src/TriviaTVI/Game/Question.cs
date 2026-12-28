using System;
using System.Collections.Generic;
using System.Linq;
using TriviaTVI.UE;
using TriviaTVI.Ui;

namespace TriviaTVI.Game
{
    /// <summary>
    /// The question on the studio display and the screens answered by holding a
    /// number key (the answers, the cheat menu). The host reads the question and
    /// the answers aloud; what a screen reader user is missing is which key picks
    /// which answer, so that is spoken the moment answering opens. F4 reads the
    /// question and the answers again at any time.
    ///
    /// Those buttons are NavHoldButtons listed in the screen's AlwaysInputElements,
    /// with no focus path: the number keys pick them directly, and only when held.
    /// </summary>
    internal static class Question
    {
        private static string _lastQuestion;
        private static string _lastChoices;
        private static List<UObj> _roots = new List<UObj>();
        private static DateTime _rootsAt = DateTime.MinValue;

        public enum Kind { None, Choice, Line, Map }

        /// <summary>How the last question was answered.</summary>
        public static Kind Asked;

        /// <summary>The last multiple choice question's answers by their numbers: "2" is "France".</summary>
        public static readonly Dictionary<string, string> Answers = new Dictionary<string, string>();

        public static void Reset()
        {
            _lastQuestion = null;
            _lastChoices = null;
            _roots.Clear();
            _rootsAt = DateTime.MinValue;
            _hintFor = UObj.Null;
        }

        public static void Tick()
        {
            string q = QuestionText();
            if (!string.IsNullOrEmpty(q) && q != _lastQuestion)
            {
                _lastQuestion = q;
                Log.Info("question: " + q);
            }

            var keyed = KeyedScreen();
            string choices = keyed.IsNull ? null : string.Join(". ", Choices(keyed));
            if (choices != _lastChoices)
            {
                bool opened = string.IsNullOrEmpty(_lastChoices);
                _lastChoices = choices;
                if (!string.IsNullOrEmpty(choices))
                {
                    if (keyed.ClassName == "WBP_MultipleChoiceWidget_C") Remember(keyed);
                    Log.Screen($"keyed {keyed.ClassName}: {choices}");
                    Speech.Say((opened ? (Bindings.OnPad ? "Hold a button. " : "Hold a number. ") : "") + choices + ".");
                    _hintFor = keyed;
                    _hintAt = DateTime.Now.AddMilliseconds(600);
                }
            }
            // The screen's other keys, the first time it comes up: the buttons come in one by
            // one, so a moment later, after the last of them.
            if (!_hintFor.IsNull && DateTime.Now >= _hintAt)
            {
                string extra = _hintFor == keyed ? Prompts.FirstTime(keyed) : null;
                _hintFor = UObj.Null;
                if (extra != null) Speech.Add(extra + ".");
            }
        }

        private static void Remember(UObj screen)
        {
            Asked = Kind.Choice;
            Answers.Clear();
            foreach (var nav in screen.ObjArray("AlwaysInputElements"))
            {
                if (nav.IsNull || !nav.IsLive || !Widgets.IsShown(nav)) continue;
                var owner = OwnerOf(nav);
                var b = owner.IsNull ? nav : owner;
                string key = KeyOf(b), text = TextOf(b);
                if (!string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(text)) Answers[key] = text;
            }
        }

        private static UObj _hintFor;
        private static DateTime _hintAt;

        /// <summary>
        /// The shown screen that has input and is worked by holding keys (its
        /// AlwaysInputElements): the answer buttons, the cheat menu.
        /// </summary>
        public static UObj KeyedScreen()
        {
            if ((DateTime.Now - _rootsAt).TotalMilliseconds > 500)
            {
                _roots = Objects.InstancesOf(Objects.FindClass("NavRootWidget"));
                _rootsAt = DateTime.Now;
            }
            foreach (var w in _roots)
            {
                if (!w.IsLive || !Widgets.IsShown(w)) continue;
                // The skip prompt is a hold button too; Screens reads it.
                if (w.ClassName == "WBP_SkipUI_C") continue;
                // The number line and the map have readers of their own.
                if (w.IsA("LinearRangeInputWidget") || w.IsA("LocationPickerInputWidget")) continue;
                if (w.ObjArray("AlwaysInputElements").Count == 0) continue;
                try
                {
                    if (!(w.Call("IsInViewport") is bool v && v)) continue;
                    if (!(w.Call("HasInput") is bool b && b)) continue;
                }
                catch { continue; }
                return w;
            }
            return UObj.Null;
        }

        /// <summary>"1, Gerry", "2, Jacob", ..., "4, Cheat": the screen's hold buttons with their keys.</summary>
        public static List<string> Choices(UObj screen)
        {
            var list = new List<string>();
            foreach (var nav in screen.ObjArray("AlwaysInputElements"))
            {
                if (nav.IsNull || !nav.IsLive || !Widgets.IsShown(nav)) continue;
                var owner = OwnerOf(nav);
                if (!owner.IsNull && !Widgets.IsShown(owner)) continue;
                var b = owner.IsNull ? nav : owner;
                string text = TextOf(b);
                if (string.IsNullOrEmpty(text)) continue;
                // A cheat already used stays on the menu greyed out, its key icon gone.
                if (!Widgets.IsEnabled(b) || !Widgets.IsEnabled(nav)) { list.Add(text + ", already used"); continue; }
                string key = KeyOf(b);
                string item = string.IsNullOrEmpty(key) ? text : key + ", " + text;
                string votes = Votes(b);
                if (votes != null) item += ", " + votes;
                list.Add(item);
            }
            return list;
        }

        /// <summary>
        /// "Hold Enter to confirm. Hold 4 for Cheat.": the buttons of the number line
        /// and the map. A button without a key on it is the accept button (Enter).
        /// </summary>
        public static string HoldHints(UObj screen)
        {
            var hints = new List<string>();
            foreach (var c in Choices(screen))
            {
                if (c.EndsWith(", already used", StringComparison.Ordinal)) continue;
                int comma = c.IndexOf(", ", StringComparison.Ordinal);
                if (comma < 0) hints.Add($"Hold {Bindings.Name("GameplayAccept") ?? Bindings.Accept} to " + c.ToLowerInvariant());
                else hints.Add($"Hold {c.Substring(0, comma)} for {c.Substring(comma + 2)}");
            }
            return string.Join(". ", hints);
        }

        /// <summary>The user widget a NavButton is the button of (ChoiceButton1, CopyCheat).</summary>
        private static UObj OwnerOf(UObj nav)
        {
            for (var o = nav.Outer; !o.IsNull; o = o.Outer)
                if (o.IsA(Widgets.UserWidgetClass)) return o;
            return UObj.Null;
        }

        /// <summary>Classmates' (or other players') pictures on an answer: "picked by Isak and Halima", or null.</summary>
        private static string Votes(UObj button)
        {
            int n = 0;
            var names = new List<string>();
            foreach (var d in Focus.Descendants(button, false))
            {
                if (d.ClassName != "WBP_ProfilePicture_C") continue;
                n++;
                string who = Faces.NameIn(d);
                if (who != null && !names.Contains(who)) names.Add(who);
            }
            if (n == 0) return null;
            if (names.Count == n) return "picked by " + Faces.List(names);
            Log.WarnOnce("votes", $"{n} pictures on an answer, {names.Count} names");
            return n + (n == 1 ? " pick" : " picks");
        }

        private static string TextOf(UObj button)
        {
            var t = button.Obj("ButtonText");
            if (!t.IsNull && Widgets.IsShown(t))
            {
                string s = TextUtil.ForSpeech(Widgets.OwnText(t));
                if (!string.IsNullOrEmpty(s)) return s;
            }
            string key = KeyOf(button);
            return string.Join(", ", Focus.Strings(button).Where(s => s != key));
        }

        /// <summary>The key shown on the button's input icon ("1").</summary>
        public static string KeyOf(UObj w)
        {
            foreach (var d in Focus.Descendants(w, true))
                if (d.IsA("InputIconWidget") && Bindings.IconKey(d) is string icon) return icon;
                else if (d.Name == "KeyText")
                {
                    string k = TextUtil.ForSpeech(Widgets.OwnText(d));
                    if (!string.IsNullOrEmpty(k)) return k;
                }
            return null;
        }

        /// <summary>The question shown on the studio display.</summary>
        public static string QuestionText()
        {
            foreach (var cls in new[] { "WBP_QuestionTextWidget_C", "WBP_LinearRange_QuestionTextWidget_C", "WBP_LocationPickerQuestionTextWidget_C" })
            {
                var w = Focus.Shown(cls);
                if (w.IsNull) continue;
                foreach (var t in Focus.TextsIn(w, true))
                {
                    if (t.Name.IndexOf("Question", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    string s = TextUtil.ForSpeech(Widgets.OwnText(t));
                    if (!string.IsNullOrEmpty(s)) return s;
                }
            }
            return null;
        }

        /// <summary>
        /// Dev, in test mode only: logs the number of the right answer, or puts the pin on it,
        /// so a test run can get through Exam mode.
        /// </summary>
        public static void RightAnswer()
        {
            // Every game has a provider of its own, and the old ones linger: the one asking this.
            var q = UObj.Null;
            foreach (var p in Objects.InstancesOf(Objects.FindClass("QuestionProvider")))
            {
                if (p.IsDefault || !p.IsLive || !(p.Call("GetQuestion") is UObj w) || w.IsNull || !(w.Call("GetAsBase") is byte[] b) || b.Length < 0x40) continue;
                unsafe { fixed (byte* asked = b) if (TextUtil.ForSpeech(Values.FText((IntPtr)(asked + 0x28))) == _lastQuestion) q = w; }
            }
            string right = q.IsNull ? null : q.Call("GetCorrectAnswer") as string;
            var keyed = KeyedScreen();
            // Multiple choice gives "AnswerIndex: 3", before the answers were shuffled.
            if (right != null && right.StartsWith("Correct Value: ", StringComparison.Ordinal)) right = right.EndsWith("0") ? "False" : "True";
            if (!MapPicker.Active().IsNull && q.Call("GetAsLocationPicker") is byte[] place && place.Length >= 0xC0)
                unsafe { fixed (byte* at0 = place) right = Values.FText((IntPtr)(at0 + 0x98)); }
            if (right != null && right.StartsWith("AnswerIndex: ", StringComparison.Ordinal) && int.TryParse(right.Substring(13), out int n))
            {
                bool yesNo = !keyed.IsNull && Choices(keyed).Any(c => c.EndsWith(", True", StringComparison.Ordinal));
                if (yesNo) right = n == 1 ? "True" : "False";
                else if (n >= 1 && n <= 3 && q.Call("GetAsMultiChoice") is byte[] data && data.Length >= 0x98 + n * 0x18)
                    unsafe { fixed (byte* answers = data) right = Values.FText((IntPtr)(answers + 0x98 + (n - 1) * 0x18)); }
            }
            int at = keyed.IsNull || right == null ? -1
                : Choices(keyed).FindIndex(c => c.EndsWith(", " + TextUtil.ForSpeech(right), StringComparison.OrdinalIgnoreCase));
            Log.Info($"rightanswer: {(at < 0 ? 0 : at + 1)} {right} {MapPicker.PinOn(right)}");
        }

        /// <summary>F4: the question and, while they are up, the answers.</summary>
        public static string ReadAll()
        {
            var parts = Lines();
            if (parts.Count == 0 && !string.IsNullOrEmpty(_lastQuestion)) parts.Add(_lastQuestion);
            return parts.Count == 0 ? "No question on screen." : TextUtil.Sentences(parts);
        }

        /// <summary>The question, its answers and its keys, line by line; empty when none is up.</summary>
        public static List<string> Lines()
        {
            var parts = new List<string>();
            var status = NumberLine.Status() ?? MapPicker.Status();
            string q = QuestionText();
            // A map or a number line covers the display the question is on (Y shows it again).
            if (string.IsNullOrEmpty(q) && status != null) q = _lastQuestion;
            if (!string.IsNullOrEmpty(q)) parts.Add(q);
            var keyed = KeyedScreen();
            if (!keyed.IsNull) parts.AddRange(Choices(keyed));
            if (status != null) parts.AddRange(status);
            else if (!keyed.IsNull) parts.Add(Prompts.Extra(keyed));
            parts.RemoveAll(string.IsNullOrEmpty);
            return parts;
        }
    }
}
