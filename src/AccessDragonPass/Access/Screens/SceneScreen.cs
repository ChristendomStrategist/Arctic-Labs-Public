using System.Collections.Generic;
using System.Text.RegularExpressions;
using AccessDragonPass.Input;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access.Screens
{
    /// <summary>
    /// A story scene (SceneController): the scene text with its responses,
    /// the ring's advice, a clan list for reference, and the resource counts.
    /// The text is read on arrival and whenever it changes (the outcome after
    /// a response); number keys pick responses; responses the last advisor
    /// recommended are marked.
    /// </summary>
    internal sealed class SceneScreen : ScreenHandler
    {
        private readonly string _titleKey;
        private readonly string _helpKey;

        /// <summary>Scenes speak no title of their own; a heroquest says "Heroquest" as it begins.</summary>
        public SceneScreen(string titleKey = null, string helpKey = "help_scene")
        {
            _titleKey = titleKey;
            _helpKey = helpKey;
        }

        public override string Title(ScreenContext ctx) => _titleKey == null ? "" : Loc.Get(_titleKey);

        private static readonly Regex HintsCaption = new Regex(@"^Hints\b\D*(\d*)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>A heroquest's "Hints ╳ 2" button: not a response.</summary>
        private static bool IsHintButton(UiNode n) => n.Caption != null && HintsCaption.IsMatch(n.Caption.Trim());

        /// <summary>The story column: scene text, then outcome text and the response or Done buttons, in order.</summary>
        private static UiNode Column(ScreenContext ctx) =>
            ctx.Find("scrollerView") ?? ctx.Find("scrollView") ?? ctx.Find("textHolder");

        /// <summary>Battles put their situation above the column, in introText.</summary>
        private static UiNode Situation(ScreenContext ctx)
        {
            var intro = ctx.Find("introText");
            var column = Column(ctx);
            return intro != null && (column == null || column.Find(n => n.Addr == intro.Addr) == null) ? intro : null;
        }

        public override string Intro(ScreenContext ctx)
        {
            var column = Column(ctx);
            if (column == null) return base.Intro(ctx);
            var parts = new List<string> { Situation(ctx)?.Text };
            // Section headings (a battle's "Preparation", "Tactics") are for moving around, not for reading out.
            foreach (var it in ItemBuilder.Build(column))
                if (it.Kind == ItemKind.Text && it.Label.IndexOf(' ') >= 0) parts.Add(it.Label);
            return TextUtil.Join(parts.ToArray());
        }

        private static List<UiNode> Responses(ScreenContext ctx)
        {
            var list = new List<UiNode>();
            Column(ctx)?.Find(n =>
            {
                if (n.Shown && ItemBuilder.IsButton(n) && !IsHintButton(n)) list.Add(n);
                return false;
            });
            return list;
        }

        /// <summary>
        /// Spend a heroquest hint: the game turns the expected response blue and
        /// hides the button. Say which response that is.
        /// </summary>
        private static void PressHint(UiNode hint)
        {
            Actions.Click(hint);
            var root = ModThread.SnapshotNow();
            if (root == null) return;
            var responses = Responses(ScreenContext.From(root));
            var marked = new List<string>();
            for (int i = 0; i < responses.Count; i++)
                if (responses[i].IsHighlighted) marked.Add((i + 1) + ", " + Labels.For(responses[i]));
            Speech.Say(marked.Count == 0 ? Loc.Get("hint_none") : Loc.Get("hint_is", string.Join("; ", marked)));
        }

        public override List<Item> BuildItems(ScreenContext ctx)
        {
            var items = new List<Item>();
            var situation = Situation(ctx);
            if (situation != null && situation.Text.Length > 0)
                items.Add(new Item { Kind = ItemKind.Text, Label = situation.Text, Key = ItemBuilder.Key(situation), Node = situation });
            var column = Column(ctx);
            if (column != null)
                foreach (var it in ItemBuilder.Build(column))
                {
                    if (it.Node != null && IsHintButton(it.Node))
                    {
                        var hint = it.Node;
                        string left = HintsCaption.Match(hint.Caption.Trim()).Groups[1].Value;
                        it.Label = left.Length > 0 ? Loc.Get("hints_left", left) : Labels.For(hint);
                        it.Activate = () => PressHint(hint);
                    }
                    else if (it.Node != null && it.Node.IsHighlighted) it.Label = TextUtil.Join(it.Label, Loc.Get("recommended"));
                    items.Add(it);
                }

            string advice = Advice.Current(ctx.Root);
            if (advice != null) items.Add(new Item { Kind = ItemKind.Text, Label = advice, Key = "advice", Node = ctx.Active });

            // Everything else on the scene: the clan reference list, gains and losses, Saga and Manual.
            foreach (var it in ItemBuilder.Build(ctx.Active))
            {
                if (it.Node == null) continue;
                if (items.Exists(x => x.Node != null && x.Node.Addr == it.Node.Addr)) continue;
                if (it.Key == "advice") continue;
                items.Add(it);
            }
            return items;
        }

        public override List<Item> Choices(ScreenContext ctx, List<Item> items)
        {
            var responses = Responses(ctx);
            return items.FindAll(i => i.Node != null && responses.Exists(r => r.Addr == i.Node.Addr));
        }

        public override int InitialFocus(ScreenContext ctx, List<Item> items) => 0;

        public override string ReadAll(ScreenContext ctx, List<Item> items)
        {
            var parts = new List<string> { Intro(ctx) };
            var choices = Choices(ctx, items);
            for (int i = 0; i < choices.Count; i++) parts.Add((i + 1) + ": " + choices[i].Label);
            return TextUtil.Join(parts.ToArray());
        }

        public override bool HandleKey(ScreenContext ctx, AccessController ac, KeyPress key)
        {
            if (key.Is(0x71))                                                  // F2: season and resources
            {
                Speech.Say(TextUtil.Join(ctx.Find("seasonName")?.Text, ManagementScreen.Stats(ctx)));
                return true;
            }
            if (key.Is(0x59) || key.Is(0x4E))                                   // Y / N: answer a yes-or-no question
            {
                var choices = Choices(ctx, ac.Items);
                string want = key.Vk == 0x59 ? "yes" : "no";
                int i = choices.FindIndex(c => (c.Node?.Caption ?? c.Label ?? "").Trim().TrimEnd('.', '!').ToLowerInvariant() == want);
                if (i >= 0) return ac.PickChoice(i + 1);
            }
            return false;
        }

        public override string Help(ScreenContext ctx) => Loc.Get(_helpKey);
    }
}
