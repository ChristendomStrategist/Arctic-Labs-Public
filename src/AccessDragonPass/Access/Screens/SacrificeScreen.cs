using System.Collections.Generic;

namespace AccessDragonPass.Access.Screens
{
    /// <summary>
    /// Sacrifice (from the Magic screen): how many cows, goods and thralls to
    /// give, and what to ask for, one of the god's blessings or its Mysteries.
    /// Each choice is a radio box with its description in a label beneath; the
    /// mod reads the two as one line. A blessing not yet learned cannot be
    /// chosen (the game marks the box unselectable), and a blessing the clan
    /// already has, from a shrine or temple or from this year's sacrifice, says
    /// so, as the Magic screen showed it.
    /// </summary>
    internal sealed class SacrificeScreen : DialogScreen
    {
        public override List<Item> BuildItems(ScreenContext ctx)
        {
            var items = base.BuildItems(ctx);
            string deity = ctx.Find("SacrificeTypeLabel")?.Text;
            bool sameGod = deity != null && deity == MagicScreen.ShownDeity;
            for (int e = 1; e <= 5; e++)
            {
                var box = items.Find(i => i.Node != null && i.Node.NameIs("effect" + e + "Box"));
                if (box == null) continue;
                var desc = items.Find(i => i.Node != null && i.Node.NameIs("effectDesc" + e + "Label"));
                string state = null;
                if (!box.Node.Enabled) state = Loc.Get("blessing_unknown");
                else if (sameGod && MagicScreen.BlessingStates.TryGetValue(box.Node.Text, out string s)
                         && s != Loc.Get("blessing_known")) state = s;
                box.Label = TextUtil.Join(box.Label, desc?.Label, state).Replace(". ", ", ");
                if (desc != null) items.Remove(desc);
            }
            return items;
        }

        public override string Help(ScreenContext ctx) => TextUtil.Join(Loc.Get("help_sacrifice"), base.Help(ctx));
    }
}
