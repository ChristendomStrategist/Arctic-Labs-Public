using System.Collections.Generic;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access.Screens
{
    /// <summary>
    /// The Clan screen: mood and attitudes on the right, and a population
    /// table (Population / Sick / Wounded) whose rows are read as one line
    /// each: "Farmers: 411, 3 sick". Farmers, Weaponthanes, Hunters and
    /// Thralls are buttons that open their own dialogs.
    /// </summary>
    internal sealed class ClanScreen : ManagementScreen
    {
        private static readonly string[] Rows = { "Farmers", "Children", "Weaponthanes", "Nobles", "Crafters", "Hunters", "Thralls", "Healthy" };

        public override string Intro(ScreenContext ctx) =>
            TextUtil.Join(ctx.Find("CCtypeText")?.Text, ctx.Find("CCmoodText")?.Text,
                          ctx.Find("CCfarmerAttitudeText")?.Text, ctx.Find("CCweaponthaneAttitudeText")?.Text);

        protected override List<Item> ContentItems(ScreenContext ctx)
        {
            var items = new List<Item>();
            // Right-hand column first: what the clan feels, and the clan-wide actions.
            var right = ctx.Find("CCRigthView");
            if (right != null) items.AddRange(ItemBuilder.Build(right));

            foreach (string row in Rows)
            {
                string count = ctx.Find("CC" + row + "Label")?.Text;
                if (string.IsNullOrEmpty(count)) continue;
                string sick = ctx.Find("CC" + row + "Sick")?.Text;
                string wounded = ctx.Find("CC" + row + "Wounded")?.Text;
                string name = row == "Healthy" ? Loc.Get("clan_total") : row;
                string label = TextUtil.Join(name + ": " + count,
                    string.IsNullOrEmpty(sick) ? null : Loc.Get("clan_sick", sick),
                    string.IsNullOrEmpty(wounded) ? null : Loc.Get("clan_wounded", wounded));

                // Rows with a button open that group's dialog; the others are plain text.
                var button = ctx.Find("CC" + row) ?? ctx.Find("CC" + row + "But");
                Item it = button != null && ItemBuilder.IsButton(button) ? ItemBuilder.ForControl(button) : null;
                if (it == null) it = new Item { Kind = ItemKind.Text, Node = ctx.Find("CC" + row + "Label"), Key = "row" + row };
                it.Label = label;
                items.Add(it);
            }
            return items;
        }
    }
}
