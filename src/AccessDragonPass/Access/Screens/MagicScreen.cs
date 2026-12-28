using System.Collections.Generic;
using AccessDragonPass.Game;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access.Screens
{
    /// <summary>
    /// The Magic screen. Much of it is drawn rather than written:
    ///
    /// - Each god in the deity list carries an icon for the size of its god-house
    ///   (shrine, temple, great temple) and a flame if we sacrificed to it within the
    ///   year. The mod reads the facts the icons are drawn from, in our clan record
    ///   (RVA 0x4B1278): a bit per deity id in +0x26C (shrine), +0x2D8 (temple),
    ///   +0x64 (great temple) — see 0x12FE80 — and a byte at +0x257 + id for the flame
    ///   (0x12CEC0). The list shows the ids 1..20 whose bit is set in +0x600, in order,
    ///   leaving out id 12 while the byte at RVA 0x4C6274 is set (0x1A3F10).
    /// - Each of the god's blessings is a checkbox, set up by 0x1654D0: dimmed to half
    ///   alpha when not yet learned (CCheckBox byte +0x101 clear), ticked when our
    ///   shrine or temple provides it, and showing a flame instead of a tick when a
    ///   sacrifice made it active this year (byte +0xF8). Its description is the label
    ///   under it.
    /// </summary>
    internal sealed class MagicScreen : ManagementScreen
    {
        /// <summary>The god on show and its blessings' states, for the Sacrifice dialog opened from here.</summary>
        public static string ShownDeity;
        public static readonly Dictionary<string, string> BlessingStates = new Dictionary<string, string>();

        private const uint Clan_Deities = 0x600, Clan_Shrines = 0x26C, Clan_Temples = 0x2D8, Clan_GreatTemples = 0x64;
        private const uint Clan_Sacrificed = 0x257;
        private const uint Clan_TempleBlessings = 0x26D;    // byte per (5 * deity + slot): the god-house gives this blessing
        private const uint G_HideDeity12 = 0x4C6274;
        private const uint Box_Known = 0x101, Box_Sacrifice = 0xF8;

        /// <summary>The deity ids in the order the list shows them.</summary>
        private static List<int> DeityIds(uint clan)
        {
            var ids = new List<int>();
            bool hide12 = Mem.U8(GameImage.Rva(G_HideDeity12)) != 0;
            uint mask = Mem.U32(clan + Clan_Deities);
            for (int id = 1; id <= 20; id++)
            {
                if (id == 12 && hide12) continue;
                if ((mask & (1u << id)) != 0) ids.Add(id);
            }
            return ids;
        }

        /// <summary>"temple, sacrificed to this year": what the deity list's icons say about a god.</summary>
        private static string Status(uint clan, int id)
        {
            uint bit = 1u << id;
            string house = (Mem.U32(clan + Clan_GreatTemples) & bit) != 0 ? Loc.Get("magic_great_temple")
                         : (Mem.U32(clan + Clan_Temples) & bit) != 0 ? Loc.Get("magic_temple")
                         : (Mem.U32(clan + Clan_Shrines) & bit) != 0 ? Loc.Get("magic_shrine") : null;
            string flame = Mem.U8(clan + Clan_Sacrificed + (uint)id) != 0 ? Loc.Get("magic_sacrificed") : null;
            return TextUtil.Join(house, flame).Replace(". ", ", ");
        }

        protected override List<Item> ContentItems(ScreenContext ctx)
        {
            var items = base.ContentItems(ctx);
            Mem.Guard("magic screen", () =>
            {
                uint clan = Mem.U32(GameImage.Rva(IwUi.G_People));
                if (clan == 0) return;
                var ids = DeityIds(clan);

                // The deity list: one row per god, in the order of the ids.
                int row = 0, selectedId = 0;
                string selected = null;
                foreach (var it in items)
                {
                    if (it.Node == null || it.Node.Class != "DeityListItm") continue;
                    if (row < ids.Count)
                    {
                        string status = Status(clan, ids[row]);
                        if (status.Length > 0) it.Label = TextUtil.Join(it.Label, status).Replace(". ", ", ");
                        if (it.Checked == true) { selected = status; selectedId = ids[row]; }
                    }
                    row++;
                }

                // The god on show: its name, then the same facts.
                var name = items.Find(i => i.Node != null && i.Node.NameIs("MCdietyName"));
                if (name != null && !string.IsNullOrEmpty(selected)) name.Label = TextUtil.Join(name.Label, selected).Replace(". ", ", ");

                // The blessings: name, what it does, and its state, as one line each.
                ShownDeity = name?.Node?.Text;
                BlessingStates.Clear();
                for (int e = 1; e <= 4; e++)
                {
                    var box = items.Find(i => i.Node != null && i.Node.NameIs("MCeffect" + e + "CheckBox"));
                    if (box == null) continue;
                    var desc = items.Find(i => i.Node != null && i.Node.NameIs("MCeffect" + e + "Label"));
                    bool known = Mem.U8(box.Node.Addr + Box_Known) != 0;
                    // Whether the god-house gives it comes from the clan's data: while the game shows a
                    // refusal ("Enlarge your temple...") it leaves the box drawn ticked.
                    if (selectedId > 0) box.Checked = Mem.U8(clan + Clan_TempleBlessings + (uint)(5 * selectedId + e)) != 0;
                    bool bySacrifice = Mem.U8(box.Node.Addr + Box_Sacrifice) != 0 && box.Checked != true;
                    string state = !known ? Loc.Get("blessing_unknown")
                                 : box.Checked == true ? Loc.Get("blessing_in_use")
                                 : bySacrifice ? Loc.Get("blessing_sacrifice")
                                 : Loc.Get("blessing_known");
                    if (box.Node.Caption != null) BlessingStates[box.Node.Text] = state;
                    box.Label = TextUtil.Join(box.Label, desc?.Label, state).Replace(". ", ", ");
                    if (desc != null) items.Remove(desc);
                }
            });
            return items;
        }

        /// <summary>Start on the god being described, so the announcement names it.</summary>
        public override int InitialFocus(ScreenContext ctx, List<Item> items)
        {
            int i = items.FindIndex(it => it.Node != null && it.Node.Class == "DeityListItm" && it.Checked == true);
            return i >= 0 ? i : base.InitialFocus(ctx, items);
        }

        public override string Help(ScreenContext ctx) => TextUtil.Join(Loc.Get("help_magic"), base.Help(ctx));
    }
}
