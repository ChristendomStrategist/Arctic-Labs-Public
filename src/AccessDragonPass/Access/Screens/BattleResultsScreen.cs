using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access.Screens
{
    /// <summary>
    /// Battle results (BattleResultsController, raised inside whatever screen
    /// the battle interrupted): who reports, what happened, and a casualty
    /// table with a column for each side. Each table row is read as
    /// "Fighters killed: Ours 3, Horse Nomads 5".
    /// </summary>
    internal sealed class BattleResultsScreen : ScreenHandler
    {
        private static readonly Regex Number = new Regex(@"^[+\-]?\d[\d,]*$", RegexOptions.Compiled);

        public override string Title(ScreenContext ctx) => Loc.Get("title_battle_results");

        public override string Intro(ScreenContext ctx) =>
            TextUtil.Join(ctx.Find("speakerName")?.Text, ctx.Find("introText")?.Text, TableText(ctx));

        /// <summary>The casualty table as lines, from labels grouped by their row.</summary>
        private static List<string> Table(ScreenContext ctx)
        {
            var labels = new List<UiNode>();
            ctx.Active?.Find(n =>
            {
                if (n.Shown && n.Class == "CIwUILabel" && !string.IsNullOrWhiteSpace(n.Caption)
                    && !n.NameIs("speakerName") && !n.NameIs("introText")) labels.Add(n);
                return false;
            });
            var rows = labels.GroupBy(l => (l.AbsY + l.H / 2) / 10).OrderBy(g => g.Key)
                             .Select(g => g.OrderBy(l => l.AbsX).ToList()).ToList();
            var lines = new List<string>();
            List<UiNode> header = null;
            foreach (var row in rows)
            {
                var numbers = row.Where(l => Number.IsMatch(l.Text)).ToList();
                var words = row.Where(l => !Number.IsMatch(l.Text)).ToList();
                if (numbers.Count == 0 && words.Count >= 2 && header == null) { header = words; continue; }
                if (header != null && numbers.Count > 0 && words.Count > 0)
                {
                    // Cells and headings are right-aligned in wide boxes: a number belongs
                    // to the heading whose right edge is nearest its own.
                    var parts = numbers.Select(num =>
                    {
                        var col = header.OrderBy(h => System.Math.Abs((h.AbsX + h.W) - (num.AbsX + num.W))).First();
                        return col.Text + " " + num.Text;
                    });
                    lines.Add(string.Join(" ", words.Select(w => w.Text)) + ": " + string.Join(", ", parts));
                }
                else lines.Add(string.Join(" ", row.Select(l => l.Text)));
            }
            return lines;
        }

        private static string TableText(ScreenContext ctx) => TextUtil.Join(Table(ctx).ToArray());

        public override List<Item> BuildItems(ScreenContext ctx)
        {
            var items = new List<Item>();
            void Text(string key, string label) { if (!string.IsNullOrEmpty(label)) items.Add(new Item { Kind = ItemKind.Text, Label = label, Key = key, Node = ctx.Active }); }
            Text("speaker", ctx.Find("speakerName")?.Text);
            Text("intro", ctx.Find("introText")?.Text);
            int n = 0;
            foreach (string line in Table(ctx)) Text("row" + n++, line);
            var close = ctx.Find("closeBut");
            if (close != null) { var c = ItemBuilder.ForControl(close); if (c != null) items.Add(c); }
            var face = ctx.Find("speakerFace");
            if (face != null) { var f = ItemBuilder.ForControl(face); if (f != null) { f.Label = Loc.Get("speaker_details"); items.Add(f); } }
            return items;
        }

        public override int InitialFocus(ScreenContext ctx, List<Item> items) => items.FindIndex(i => i.Key == "intro");

        public override bool AutoReadParagraphs => false;

        public override List<Item> Choices(ScreenContext ctx, List<Item> items) => new List<Item>();

        public override UiNode BackButton(ScreenContext ctx) => ctx.Find("closeBut");
    }
}
