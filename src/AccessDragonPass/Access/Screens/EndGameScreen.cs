using System.Collections.Generic;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access.Screens
{
    /// <summary>
    /// The end of the game. A win first plays VictoryController, a wordless
    /// slideshow of the kingdom's future that moves on by itself to
    /// WonController; a loss goes straight to LostController. Both end
    /// screens are a short menu: replay the victory, review the saga (where an
    /// earlier year can be restored), start again.
    /// </summary>
    internal sealed class EndGameScreen : ScreenHandler
    {
        private readonly string _titleKey;
        private readonly string _introKey;

        public EndGameScreen(string titleKey, string introKey = null)
        {
            _titleKey = titleKey;
            _introKey = introKey;
        }

        public override string Title(ScreenContext ctx) => Loc.Get(_titleKey);

        public override string Intro(ScreenContext ctx) =>
            TextUtil.Join(_introKey == null ? null : Loc.Get(_introKey), base.Intro(ctx));

        /// <summary>The slideshow has nothing to focus: announce it at once.</summary>
        public override bool IsReady(ScreenContext ctx, List<Item> items) => true;

        public override List<Item> Choices(ScreenContext ctx, List<Item> items) => new List<Item>();

        public override string Help(ScreenContext ctx) => Loc.Get("help_endgame");
    }

    /// <summary>
    /// The saga opened over a screen without the management menu (from the
    /// end of the game): the years down the side, the chosen year's story, and
    /// Restore, which appears for an earlier year and starts the game again
    /// from that year's Sacred Time.
    /// </summary>
    internal sealed class SagaPanelScreen : ScreenHandler
    {
        public override string Title(ScreenContext ctx) => Loc.Get("title_saga");

        public override List<Item> Choices(ScreenContext ctx, List<Item> items) => new List<Item>();

        public override int InitialFocus(ScreenContext ctx, List<Item> items) => items.FindIndex(i => i.Kind == ItemKind.Row && i.Checked == true);

        public override UiNode BackButton(ScreenContext ctx) => ctx.Find("SVcloseBut") ?? base.BackButton(ctx);

        public override string Help(ScreenContext ctx) => Loc.Get("help_saga");
    }
}
