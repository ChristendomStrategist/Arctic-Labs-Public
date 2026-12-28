using System;
using System.Collections.Generic;
using System.Globalization;
using TriviaTVI.UE;
using TriviaTVI.Ui;

namespace TriviaTVI.Game
{
    /// <summary>
    /// Number line questions ("Mark 3/4 on the line"): a slider the player moves
    /// along the line and confirms. When answering opens, the line's range and
    /// steps are spoken; every move speaks the value the handle is on, written
    /// the way the line writes it (with its unit, as a fraction where it uses them).
    /// </summary>
    internal static class NumberLine
    {
        private static UObj _input;
        private static float? _last;

        public static void Reset()
        {
            _input = UObj.Null;
            _last = null;
            _others = _othersPending = null;
        }

        /// <summary>The number line input that has the player's input, or Null.</summary>
        public static UObj Active()
        {
            foreach (var w in Focus.InstancesOf("LinearRangeInputWidget"))
            {
                if (!Widgets.IsShown(w)) continue;
                try { if (w.Call("HasInput") is bool b && b) return w; } catch { }
            }
            return UObj.Null;
        }

        public static void Tick()
        {
            var input = Active();
            if (input.IsNull)
            {
                if (!_input.IsNull) Log.Screen("number line closed");
                Reset();
                return;
            }
            var slider = input.Obj("Slider");
            if (slider.IsNull) return;
            var d = Data(slider);
            float v = slider.Float("CurrentValue");
            if (input != _input)
            {
                _input = input;
                _last = v;
                _asked = d;
                Question.Asked = Question.Kind.Line;
                _lastSaid = Format(d, v);
                string keys = Question.HoldHints(input);
                Log.Screen($"number line {d.Lowest}..{d.Highest} step {d.SingleSteps} marked {d.MarkedSteps} format {d.Format} denom {d.Denominator} '{d.Prefix}' '{d.Suffix}' value {v}; keys: {keys}");
                Speech.Say(TextUtil.Sentences(new[]
                {
                    Describe(d),
                    Bindings.Movers(true) + (Bindings.OnPad ? " moves" : " move"),
                    keys,
                    "Now at " + Format(d, v),
                    Others(slider, d),
                    Prompts.FirstTime(input),
                }));
                _others = Others(slider, d);
                return;
            }
            if (Screens.Covers(ref _covered)) return;
            if (_covered) { _covered = false; Speech.Say("Back on the number line. Now at " + Format(d, v) + "."); }
            // Copy and Ask the Class put the classmates' faces on the line.
            string others = Others(slider, d);
            if (others != _others)
            {
                if (others == null) _others = null;
                else if (others != _othersPending) { _othersPending = others; _othersSince = DateTime.Now; }
                else if ((DateTime.Now - _othersSince).TotalMilliseconds > 400) { _others = others; Speech.Add(others); }
            }
            if (_last.HasValue && Math.Abs(v - _last.Value) < 1e-4f) return;
            _last = v;
            // The handle eases onto a step: only a new value as written is news.
            string said = Format(d, v);
            if (said == _lastSaid) return;
            _lastSaid = said;
            Speech.Say(said);
        }

        private static RangeData _asked;

        /// <summary>A value as the last question's line writes it ("4 stickers"), for the players' answers.</summary>
        public static string Written(float v) => Format(_asked, v);

        private static bool _covered;
        private static string _lastSaid;
        private static string _others, _othersPending;
        private static DateTime _othersSince;

        /// <summary>"Isak: 350 centimeters. Halima and Ava: 300 centimeters.", or null.</summary>
        private static string Others(UObj slider, RangeData d)
        {
            var at = new List<(float v, List<string> who)>();
            foreach (var list in new[] { "SmallAnswerIndicators", "MultiIndicators" })
                foreach (var mark in slider.ObjArray(list))
                {
                    if (mark.IsNull || !mark.IsLive || !Widgets.IsShown(mark)) continue;
                    float v = d.Lowest + mark.Float("CurrentNormalizedValue") * (d.Highest - d.Lowest);
                    string who = Faces.NameIn(mark);
                    if (who == null)
                    {
                        int n = list == "MultiIndicators" ? Math.Max(1, mark.Int("CurrentAmount")) : 1;
                        who = n == 1 ? "One answer" : n + " answers";
                    }
                    int i = at.FindIndex(a => Math.Abs(a.v - v) < 1e-3f * Math.Max(1f, Math.Abs(d.Highest - d.Lowest)));
                    if (i < 0) at.Add((v, new List<string> { who }));
                    else if (!at[i].who.Contains(who)) at[i].who.Add(who);
                }
            if (at.Count == 0) return null;
            at.Sort((a, b) => a.v.CompareTo(b.v));
            return TextUtil.Sentences(at.ConvertAll(a => Faces.Chose(a.who, Format(d, a.v))));
        }

        /// <summary>F4 while the line is up.</summary>
        public static List<string> Status()
        {
            var input = Active();
            if (input.IsNull) return null;
            var slider = input.Obj("Slider");
            if (slider.IsNull) return null;
            var d = Data(slider);
            return new List<string>
            {
                Describe(d), "Now at " + Format(d, slider.Float("CurrentValue")), Others(slider, d), Question.HoldHints(input), Prompts.Extra(input),
            };
        }

        private static string Describe(RangeData d)
        {
            string s = $"Number line from {Format(d, d.Lowest)} to {Format(d, d.Highest)}";
            if (d.SingleSteps > 0) s += ", in steps of " + Number(d, d.SingleSteps);
            return s;
        }

        // ---- the question's data ----------------------------------------------------

        private struct RangeData
        {
            public float Lowest, Highest, MarkedSteps, SingleSteps;
            public string Prefix, Suffix;
            public int Denominator, Format;
        }

        private static unsafe RangeData Data(UObj slider)
        {
            var d = new RangeData();
            var p = slider.Prop("LinearRangeQuestionData");
            if (p == null || p.Struct.IsNull) return d;
            byte* at = (byte*)slider.P + p.Offset;
            float F(string n) { var f = Reflect.FindProp(p.Struct, n); return f == null ? 0 : *(float*)(at + f.Offset); }
            int I(string n) { var f = Reflect.FindProp(p.Struct, n); return f == null ? 0 : (int)Values.ReadInteger((IntPtr)(at + f.Offset), f); }
            string T(string n) { var f = Reflect.FindProp(p.Struct, n); return f == null ? "" : TextUtil.ForSpeech(Values.FText((IntPtr)(at + f.Offset))) ?? ""; }
            d.Lowest = F("Lowest");
            d.Highest = F("Highest");
            d.MarkedSteps = F("MarkedSteps");
            d.SingleSteps = F("SingleSteps");
            d.Prefix = T("Prefix");
            d.Suffix = T("Suffix");
            d.Denominator = I("CommonDenominator");
            d.Format = I("Format");
            return d;
        }

        // ---- numbers as spoken --------------------------------------------------------

        private static string Format(RangeData d, float v)
        {
            string s = d.Prefix + Number(d, v);
            if (!string.IsNullOrEmpty(d.Suffix)) s += " " + d.Suffix;
            return s;
        }

        private static string Number(RangeData d, float v)
        {
            if (d.Format == 2 && d.Denominator > 1) return Fraction(v, d.Denominator);
            if (d.Format == 1)
            {
                int dec = Decimals(d.SingleSteps > 0 ? d.SingleSteps : 0.1f);
                return Math.Round(v, dec).ToString("0." + new string('#', Math.Max(1, dec)), CultureInfo.InvariantCulture);
            }
            return Math.Round(v).ToString(CultureInfo.InvariantCulture);
        }

        private static int Decimals(float step)
        {
            for (int i = 0; i < 4; i++)
                if (Math.Abs(step * Math.Pow(10, i) - Math.Round(step * Math.Pow(10, i))) < 1e-3) return i;
            return 4;
        }

        private static readonly Dictionary<int, (string one, string many)> Parts = new Dictionary<int, (string, string)>
        {
            [2] = ("half", "halves"), [3] = ("third", "thirds"), [4] = ("quarter", "quarters"), [5] = ("fifth", "fifths"),
            [6] = ("sixth", "sixths"), [7] = ("seventh", "sevenths"), [8] = ("eighth", "eighths"), [9] = ("ninth", "ninths"),
            [10] = ("tenth", "tenths"), [12] = ("twelfth", "twelfths"), [16] = ("sixteenth", "sixteenths"),
            [100] = ("hundredth", "hundredths"),
        };

        /// <summary>1.75 in quarters: "1 and 3 quarters".</summary>
        private static string Fraction(float v, int denom)
        {
            int n = (int)Math.Round(v * denom);
            string sign = n < 0 ? "minus " : "";
            n = Math.Abs(n);
            int whole = n / denom, rem = n % denom, den = denom;
            if (rem == 0) return sign + whole.ToString(CultureInfo.InvariantCulture);
            int g = Gcd(rem, den);
            rem /= g; den /= g;
            string part = Parts.TryGetValue(den, out var w) ? $"{rem} {(rem == 1 ? w.one : w.many)}" : $"{rem} over {den}";
            return sign + (whole == 0 ? part : $"{whole} and {part}");
        }

        private static int Gcd(int a, int b) { while (b != 0) { int t = a % b; a = b; b = t; } return a; }
    }
}
