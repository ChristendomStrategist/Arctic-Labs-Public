using System.Collections.Generic;
using AccessDragonPass.Game;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access
{
    /// <summary>
    /// The clan ring's advice. Screens that ask for a decision show the ring
    /// as a row of portraits (AdviceButton) inside an AdviceView; clicking one
    /// shows that advisor's name and advice in a DescriptionBox. The mod
    /// presses the portraits itself and reads the box.
    /// </summary>
    internal static class Advice
    {
        private static int _next;

        public static List<UiNode> Advisors(ScreenContext ctx)
        {
            var list = new List<UiNode>();
            var view = ctx.Active?.Find(n => n.Shown && n.Class == "AdviceView");
            if (view == null) return list;
            foreach (var n in view.Descendants())
                if (n.Shown && n.Class == "AdviceButton") list.Add(n);
            return list;
        }

        /// <summary>The advice currently on screen: "name: advice", or null.</summary>
        public static string Current(UiNode root)
        {
            var box = root?.Find(n => n.Shown && n.Class == "DescriptionBox" && n.Ancestor("AdviceView") != null);
            if (box == null) return null;
            var parts = new List<string>();
            foreach (var n in box.Descendants())
                if (n.Shown && !string.IsNullOrWhiteSpace(n.Caption)) parts.Add(n.Text);
            if (parts.Count == 0) return null;
            string said = parts.Count == 1 ? parts[0] : parts[0] + ": " + TextUtil.Join(parts.GetRange(1, parts.Count - 1).ToArray());
            return TextUtil.Join(said, Recommended(root));
        }

        /// <summary>"Recommends 2, throw her a feast." from the responses the game turned blue.</summary>
        public static string Recommended(UiNode root)
        {
            var responses = new List<UiNode>();
            root?.Find(n => { if (n.Shown && n.Class == "CTextButton") responses.Add(n); return false; });
            var picks = new List<string>();
            for (int i = 0; i < responses.Count; i++)
                if (responses[i].IsHighlighted) picks.Add((i + 1) + ", " + responses[i].Text.TrimEnd('.'));
            return picks.Count == 0 ? null : Loc.Get("recommends", string.Join("; ", picks));
        }

        /// <summary>
        /// Clicking an advisor shows their advice; clicking the one already
        /// shown flips the box to their profile ("Name, age N, skills..."). So
        /// press until the box shows what we want, at most twice.
        /// </summary>
        private static string Press(ScreenContext ctx, int index, bool wantProfile)
        {
            var advisors = Advisors(ctx);
            if (index < 0 || index >= advisors.Count) return null;
            string text = null;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (!GameCalls.PressButton(advisors[index].Addr)) return null;
                text = Current(ModThread.SnapshotNow());
                if (text != null && IsProfile(text) == wantProfile) return text;
            }
            return text;
        }

        private static bool IsProfile(string text) => System.Text.RegularExpressions.Regex.IsMatch(text, @"^[^:]{1,40}, age \d+");

        /// <summary>Press advisor <paramref name="index"/> and return their advice.</summary>
        public static string Ask(ScreenContext ctx, int index) => Press(ctx, index, wantProfile: false);

        /// <summary>Ctrl+F3: the profile (age, skills, god) of the advisor last asked.</summary>
        public static void SpeakProfile(ScreenContext ctx)
        {
            int count = Advisors(ctx).Count;
            if (count == 0) { Speech.Say(Loc.Get("no_advisors")); return; }
            int index = (_next - 1 + count) % count;
            Speech.Say(Press(ctx, index, wantProfile: true) ?? Loc.Get("no_advice"));
        }

        /// <summary>F3: the next advisor's advice, cycling round the ring.</summary>
        public static void SpeakNext(ScreenContext ctx)
        {
            int count = Advisors(ctx).Count;
            if (count == 0) { Speech.Say(Loc.Get("no_advisors")); return; }
            if (_next >= count) _next = 0;
            string text = Ask(ctx, _next);
            _next = (_next + 1) % count;
            Speech.Say(text ?? Loc.Get("no_advice"));
        }

        /// <summary>Shift+F3: every advisor in turn.</summary>
        public static void SpeakAll(ScreenContext ctx)
        {
            int count = Advisors(ctx).Count;
            if (count == 0) { Speech.Say(Loc.Get("no_advisors")); return; }
            var all = new List<string>();
            string last = null;
            for (int i = 0; i < count; i++)
            {
                string text = Ask(ctx, i);
                if (text != null && text != last) all.Add(text);
                last = text;
            }
            _next = 0;
            Speech.Say(all.Count > 0 ? TextUtil.Join(all.ToArray()) : Loc.Get("no_advice"));
        }

        public static void Reset() => _next = 0;
    }
}
