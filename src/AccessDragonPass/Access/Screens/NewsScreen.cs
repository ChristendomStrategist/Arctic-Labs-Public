using System.Collections.Generic;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access.Screens
{
    /// <summary>
    /// A news pop-up (NewsController): someone (speakerName, with a portrait
    /// that shows their profile) reports something, often with responses to
    /// choose from — battles use it for their pivotal moments. It sits inside
    /// whatever screen raised it and blocks that screen until answered.
    /// </summary>
    internal sealed class NewsScreen : ScreenHandler
    {
        public override string Title(ScreenContext ctx) => ctx.Find("speakerName")?.Text ?? "";

        private static UiNode Column(ScreenContext ctx) => ctx.Find("scrollerView") ?? ctx.Find("contents") ?? ctx.Active;

        public override string Intro(ScreenContext ctx)
        {
            var parts = new List<string>();
            foreach (var it in ItemBuilder.Build(Column(ctx)))
                if (it.Kind == ItemKind.Text && !it.Node.NameIs("speakerName")) parts.Add(it.Label);
            return TextUtil.Join(parts.ToArray());
        }

        public override List<Item> BuildItems(ScreenContext ctx)
        {
            var items = new List<Item>();
            foreach (var it in ItemBuilder.Build(ctx.Active))
            {
                if (it.Node != null && it.Node.NameIs("speakerName")) continue;
                if (it.Node != null && it.Node.NameIs("speakerFace"))
                {
                    it.Label = Loc.Get("speaker_details");
                    continue;   // added last: it is rarely what you want first
                }
                if (it.Node != null && it.Node.IsHighlighted) it.Label = TextUtil.Join(it.Label, Loc.Get("recommended"));
                items.Add(it);
            }
            var face = ctx.Find("speakerFace");
            if (face != null)
            {
                var f = ItemBuilder.ForControl(face);
                if (f != null) { f.Label = Loc.Get("speaker_details"); items.Add(f); }
            }
            return items;
        }

        public override List<Item> Choices(ScreenContext ctx, List<Item> items) =>
            items.FindAll(i => i.Kind == ItemKind.Button && i.Node != null && !i.Node.NameIs("speakerFace") && !i.Node.NameIs("blackdrop"));

        public override int InitialFocus(ScreenContext ctx, List<Item> items) => items.FindIndex(i => i.Kind == ItemKind.Text);

        public override string ReadAll(ScreenContext ctx, List<Item> items)
        {
            var parts = new List<string> { Title(ctx), Intro(ctx) };
            var choices = Choices(ctx, items);
            for (int i = 0; i < choices.Count; i++) parts.Add((i + 1) + ": " + choices[i].Label);
            return TextUtil.Join(parts.ToArray());
        }

        public override string Help(ScreenContext ctx) => Loc.Get("help_news");
    }
}
