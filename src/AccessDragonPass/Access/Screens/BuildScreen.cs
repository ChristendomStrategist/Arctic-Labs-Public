using System.Collections.Generic;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access.Screens
{
    /// <summary>
    /// Build (from the Magic screen): a small table with a row each for a shrine,
    /// a temple and a great temple to the chosen god. Each row has a Build or
    /// Reduce button, a picture of the building, and the blessings it gives, its
    /// cost and its yearly upkeep. Which building a row is shows only in the
    /// picture, so each row is read as one line: "Reduce shrine: 1 blessing,
    /// cost 10, upkeep 4 goods 2 cows a year".
    /// </summary>
    internal sealed class BuildScreen : DialogScreen
    {
        private static readonly (string Group, string Button, string Prefix, string Kind)[] Rows =
        {
            ("temple0", "buildShrineBut", "shrine", "build_shrine"),
            ("templeGroup", "buildTempleBut", "temple", "build_temple"),
            ("templeGreat", "buildGreatTempleBut", "greatTemple", "build_great_temple"),
        };

        public override string Title(ScreenContext ctx) => TextUtil.Join(Loc.Get("title_build"), ctx.Find("dietyName")?.Text);

        public override string Intro(ScreenContext ctx) => ctx.Find("sizeExplorationLabel")?.Text ?? "";

        public override List<Item> BuildItems(ScreenContext ctx)
        {
            var items = new List<Item>();
            var message = ctx.Find("sizeExplorationLabel");
            if (message != null && message.Text.Length > 0)
                items.Add(new Item { Kind = ItemKind.Text, Label = message.Text, Key = "message", Node = message });

            foreach (var (group, button, prefix, kind) in Rows)
            {
                if (ctx.Find(group) == null) continue;
                var b = ctx.Find(button);
                if (b == null) continue;
                var it = ItemBuilder.ForControl(b);
                if (it == null) continue;
                string blessings = ctx.Find(prefix + "Bless")?.Text;
                string cost = ctx.Find(prefix + "Cost")?.Text;
                string upkeep = ctx.Find(prefix + "Annual")?.Text;
                it.Label = Loc.Get("build_row", b.Text, Loc.Get(kind),
                                   Loc.Get(blessings == "1" ? "build_blessing" : "build_blessings", blessings),
                                   cost, upkeep);
                items.Add(it);
            }

            // Then the ring's advice, the resources and Close, as in every dialog.
            foreach (var it in ItemBuilder.Build(ctx.Active))
            {
                if (it.Node == null || it.Node.NameIs("dietyName") || it.Node.NameIs("sizeExplorationLabel")) continue;
                if (InTable(it.Node)) continue;
                items.Add(it);
            }
            return items;
        }

        /// <summary>The table's headings and cells, already folded into the row lines.</summary>
        private static bool InTable(UiNode n)
        {
            if (n.NameIs("tittleBlessing") || n.NameIs("tittleCost") || n.NameIs("tittleAnnual")) return true;
            for (var p = n; p != null; p = p.Parent)
                if (p.NameIs("temple0") || p.NameIs("templeGroup") || p.NameIs("templeGreat")) return true;
            return false;
        }

        public override int InitialFocus(ScreenContext ctx, List<Item> items) => items.FindIndex(i => i.Kind == ItemKind.Button);

        public override string Help(ScreenContext ctx) => TextUtil.Join(Loc.Get("help_build"), base.Help(ctx));
    }
}
