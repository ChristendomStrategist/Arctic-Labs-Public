using System.Collections.Generic;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access.Screens
{
    /// <summary>
    /// The leader chooser that pops up over mission dialogs (emissary,
    /// caravan, exploration, heroquest): a question, a skill filter, the
    /// clan's people as portraits, and Choose. The game draws only skills
    /// under each portrait; the mod adds the name and age from the game's
    /// people data. Selection is only a highlight in the game, so the mod
    /// remembers whom you picked, and marks the leader the dialog had.
    /// </summary>
    internal sealed class ChooseLeaderScreen : ScreenHandler
    {
        private uint _picked;

        public override string Title(ScreenContext ctx) => ctx.Find("QestionLabel")?.Text ?? Loc.Get("choose_leader");

        public override string Intro(ScreenContext ctx) => "";

        /// <summary>The name on the mission dialog's leader button, underneath this pop-up.</summary>
        private static string CurrentLeader(ScreenContext ctx)
        {
            var b = ctx.Root?.Find(n => n.Shown && (n.NameIs("leaderName") || n.NameIs("ExpleaderName")));
            return b?.Text;
        }

        public override List<Item> BuildItems(ScreenContext ctx)
        {
            var items = ItemBuilder.Build(ctx.Active);
            items.RemoveAll(i => i.Node != null && i.Node.NameIs("QestionLabel"));
            string current = CurrentLeader(ctx);
            foreach (var it in items)
            {
                if (it.Node == null || it.Node.Class != "CPersonModel") continue;
                it.Key = ItemBuilder.Key(it.Node);
                if (!string.IsNullOrEmpty(current) && it.Node.PersonName != null && it.Node.PersonName.StartsWith(current + ","))
                    it.Label = TextUtil.Join(it.Label, Loc.Get("current_leader"));
                if (it.Node.Addr == _picked) it.Label = TextUtil.Join(it.Label, Loc.Get("role_radio_on"));
                var node = it.Node;
                it.Activate = () => { _picked = node.Addr; Actions.Click(node); };
            }
            return items;
        }

        public override int InitialFocus(ScreenContext ctx, List<Item> items)
        {
            _picked = 0;
            int current = items.FindIndex(i => i.Label != null && i.Label.Contains(Loc.Get("current_leader")));
            return current >= 0 ? current : items.FindIndex(i => i.Node?.Class == "CPersonModel");
        }

        public override List<Item> Choices(ScreenContext ctx, List<Item> items) => new List<Item>();

        public override UiNode BackButton(ScreenContext ctx) => ctx.Find("ChooseBut");

        public override string Help(ScreenContext ctx) => Loc.Get("help_choose_leader");
    }
}
