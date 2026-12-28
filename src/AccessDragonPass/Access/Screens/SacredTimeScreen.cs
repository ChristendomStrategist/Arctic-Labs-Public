using System.Collections.Generic;
using AccessDragonPass.Game;
using AccessDragonPass.Input;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access.Screens
{
    /// <summary>
    /// Sacred Time, the start of each year: a forecast, last year's summary,
    /// and the magic allocation. Each ritual (Crops, Mysteries, ...) is a row
    /// of one to three boxes, each worth one point of magic from the reserve.
    /// The mod turns each row into one line: Left and Right take a point away
    /// or add one, and the reserve is announced after every change.
    /// </summary>
    internal sealed class SacredTimeScreen : ScreenHandler
    {
        private static readonly string[] Rows =
            { "Crops", "Mysteries", "Diplomacy", "Quests", "Health", "Trade", "Herds", "War", "Destiny", "Heroism" };

        private sealed class Row
        {
            public string Name;         // element name suffix
            public string Label;        // spoken ritual name
            public List<UiNode> Boxes = new List<UiNode>();
            public int Allocated => Boxes.FindAll(b => b.Checked == true).Count;
        }

        public override string Title(ScreenContext ctx) =>
            TextUtil.Join(ctx.Find("SacredSeason")?.Text ?? Loc.Get("title_sacred"), ctx.Find("SacredYear")?.Text);

        /// <summary>Last year's summary and the clan's standing, then this year's forecast and the magic to spend.</summary>
        public override string Intro(ScreenContext ctx) =>
            TextUtil.Join(Recap(ctx), Reputation(ctx), ctx.Find("SacredForecastText")?.Text, Reserve(ctx));

        private static string Recap(ScreenContext ctx) =>
            TextUtil.Join(ctx.Find("SacredrecapHeading")?.Text, ctx.Find("SacredrecapText")?.Text);

        private static string Reserve(ScreenContext ctx) => ctx.Find("SacredGridReserve")?.Text;

        private static List<Row> ReadRows(ScreenContext ctx)
        {
            var rows = new List<Row>();
            foreach (string r in Rows)
            {
                var group = ctx.Find("Sacred" + r);
                if (group == null) continue;
                var row = new Row { Name = r, Label = ctx.Find("Sacred" + r + "Label")?.Text ?? r };
                for (int i = 0; i < 3; i++)
                {
                    var box = group.Find(n => n.Shown && n.NameIs("Sacred" + r + i));
                    if (box != null) row.Boxes.Add(box);
                }
                if (row.Boxes.Count > 0) rows.Add(row);
            }
            return rows;
        }

        public override List<Item> BuildItems(ScreenContext ctx)
        {
            var items = new List<Item>();
            void Text(string key, string label)
            {
                if (!string.IsNullOrEmpty(label)) items.Add(new Item { Kind = ItemKind.Text, Label = label, Key = key, Node = ctx.Active });
            }

            Text("forecast", TextUtil.Join(ctx.Find("SacredForecast")?.Text, ctx.Find("SacredForecastText")?.Text));
            Text("reserve", Reserve(ctx));
            foreach (var row in ReadRows(ctx))
            {
                items.Add(new Item
                {
                    Kind = ItemKind.Slider,
                    Label = row.Label,
                    Value = Loc.Get("sacred_points", row.Allocated, row.Boxes.Count),
                    Key = "row" + row.Name,
                    Node = row.Boxes[0],
                    Tag = row.Name,
                    Activate = () => Adjust(ctx, row.Name, +1),
                });
            }
            Text("recap", Recap(ctx));
            Text("stats", Stats(ctx));
            Text("reputation", Reputation(ctx));
            var advice = Advice.Current(ctx.Root);
            if (advice != null) Text("advice", advice);
            var proceed = ctx.Find("SacredButtonProceed");
            if (proceed != null) items.Add(ItemBuilder.ForControl(proceed));
            return items;
        }

        /// <summary>"Cows 800, Food 550, ..." from the QuantityLabel pairs.</summary>
        public static string Stats(ScreenContext ctx)
        {
            var labels = ctx.Find("SacredGridLabels");
            if (labels == null) return null;
            var parts = new List<string>();
            foreach (var q in labels.Children)
                if (q.Shown && q.Class == "QuantityLabel") parts.Add(q.AllText().Replace(":.", ""));
            return string.Join(", ", parts);
        }

        /// <summary>
        /// The kingship indicator: a dot on an arc between two names (Stickpicker
        /// and King; other names once the clan has made a tribe). The dot's angle
        /// is 90 - 4.4 x reputation degrees, clamped to 24..156, so the scale the
        /// player sees runs from -15 to +15. Read the value the game draws from.
        /// </summary>
        private static string Reputation(ScreenContext ctx)
        {
            var title = ctx.Find("SacredReputation");
            if (title == null) return null;
            string min = ctx.Find("SacredReputationMin")?.Text, max = ctx.Find("SacredReputationMax")?.Text;
            return Access.Reputation.Describe(title.Text, min, max) ?? TextUtil.Join(title.Text, Loc.Get("sacred_reputation_range", min, max));
        }

        public override int InitialFocus(ScreenContext ctx, List<Item> items) => items.FindIndex(i => i.Kind == ItemKind.Slider);

        public override void Tick(ScreenContext ctx, AccessController ac) => ManagementScreen.ExpectNewSeason();

        public override bool HandleKey(ScreenContext ctx, AccessController ac, KeyPress key)
        {
            var it = ac.Focused;
            if (it?.Tag is string row)
            {
                if (key.Is(0x27)) { Adjust(ctx, row, +1); return true; }   // Right
                if (key.Is(0x25)) { Adjust(ctx, row, -1); return true; }   // Left
            }
            if (key.Is(0x50))                                               // P: proceed
            {
                var proceed = ctx.Find("SacredButtonProceed");
                if (proceed != null) Actions.Click(proceed);
                return true;
            }
            return false;
        }

        /// <summary>Add or remove one point of magic on a ritual, then say the row and the reserve.</summary>
        private void Adjust(ScreenContext ctx, string rowName, int dir)
        {
            var row = ReadRows(ctx).Find(r => r.Name == rowName);
            if (row == null) return;
            UiNode target = null;
            if (dir > 0) target = row.Boxes.Find(b => b.Checked != true);
            else for (int i = row.Boxes.Count - 1; i >= 0 && target == null; i--) if (row.Boxes[i].Checked == true) target = row.Boxes[i];
            if (target == null)
            {
                Speech.Say(Loc.Get(dir > 0 ? "sacred_row_full" : "sacred_row_empty", row.Label));
                return;
            }
            GameCalls.SetChecked(target.Addr, dir > 0);

            var after = ScreenContext.From(ModThread.SnapshotNow());
            var now = ReadRows(after).Find(r => r.Name == rowName);
            Speech.Say(TextUtil.Join(row.Label, Loc.Get("sacred_points", now?.Allocated ?? 0, row.Boxes.Count), Reserve(after)));
        }

        public override string ReadAll(ScreenContext ctx, List<Item> items)
        {
            var parts = new List<string>();
            foreach (var it in items) parts.Add(it.Spoken());
            return TextUtil.Join(parts.ToArray());
        }

        public override bool AutoReadParagraphs => false;

        public override string Help(ScreenContext ctx) => Loc.Get("help_sacred");
    }
}
