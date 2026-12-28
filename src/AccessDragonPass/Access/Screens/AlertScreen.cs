using System.Collections.Generic;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access.Screens
{
    /// <summary>The game's message box (AlertView): an optional title, a message, and one or two buttons.</summary>
    internal sealed class AlertScreen : ScreenHandler
    {
        public override string Title(ScreenContext ctx) => ctx.Find("title")?.Text ?? "";

        public override string Intro(ScreenContext ctx) => ctx.Find("caption")?.Text ?? base.Intro(ctx);

        public override List<Item> BuildItems(ScreenContext ctx)
        {
            var items = ItemBuilder.Build(ctx.Active);
            items.RemoveAll(i => i.Node != null && i.Node.NameIs("title"));
            return items;
        }

        public override List<Item> Choices(ScreenContext ctx, List<Item> items) => items.FindAll(i => i.Kind == ItemKind.Button);

        public override int InitialFocus(ScreenContext ctx, List<Item> items) => items.FindIndex(i => i.Kind == ItemKind.Button);
    }

    /// <summary>Controls: sound switches, New Game, Tutorial, Main Menu, and the credits (read on request, not on arrival).</summary>
    internal sealed class ControlsScreen : ManagementScreen
    {
        public override string Intro(ScreenContext ctx)
        {
            var status = ctx.Active?.Find(n => n.Shown && n.Text.StartsWith("You are currently playing"));
            return status?.Text ?? "";
        }

        public override bool AutoReadParagraphs => false;
    }
}
