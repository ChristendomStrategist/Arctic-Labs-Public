using System.Collections.Generic;
using AccessDragonPass.Input;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access.Screens
{
    /// <summary>
    /// The dialogs raised from the management screens (Caravan, Emissary,
    /// Heroquest, Moot policy, Feast, Sacrifice, Weaponthanes...). They share
    /// a frame: the controls, the ring's advice and the resource counts, with
    /// a close box and one action button (Send, Perform, Set...). They ask no
    /// question, so number keys and the choice count stay out of the way.
    /// </summary>
    internal class DialogScreen : ScreenHandler
    {
        /// <summary>A management dialog: the shared close box, or the ring's advice panel.</summary>
        public static bool IsDialog(ScreenContext ctx) =>
            ctx.Active?.Find(n => n.NameIs("FCcloseBut") || n.NameIs("GCcloseBut") || n.Class == "AdviceView") != null;

        public override List<Item> Choices(ScreenContext ctx, List<Item> items) => new List<Item>();

        /// <summary>The button that carries out the dialog (Send, Perform, Feast...), most specific first.</summary>
        private static readonly string[] ActionButtons =
            { "FoodCresultDialogBut", "sacr_A_choose_But", "FoodCrecruitBut", "FCfeastBut", "GCdistributeBut", "sacrificeBut" };

        public override bool HandleKey(ScreenContext ctx, AccessController ac, KeyPress key)
        {
            if (key.Is(0x71))                                                  // F2: resources
            {
                string stats = ManagementScreen.Stats(ctx);
                Speech.Say(string.IsNullOrEmpty(stats) ? Loc.Get("nothing") : stats);
                return true;
            }
            if (key.Vk == 0x0D && key.Ctrl && !key.Shift && !key.Alt)         // Ctrl+Enter: carry out the dialog
            {
                var action = ActionItem(ctx, ac.Items);
                if (action == null) Speech.Say(Loc.Get("no_action_button"));
                else { ac.FocusNode(action.Node, speak: false); Speech.Say(action.Label); ac.Activate(action); }
                return true;
            }
            return false;
        }

        private Item ActionItem(ScreenContext ctx, List<Item> items)
        {
            foreach (string name in ActionButtons)
            {
                var it = items.Find(i => i.Kind == ItemKind.Button && i.Node != null && i.Node.NameIs(name));
                if (it != null) return it;
            }
            var back = BackButton(ctx);
            return items.FindLast(i => i.Kind == ItemKind.Button && i.Node != null && (back == null || i.Node.Addr != back.Addr));
        }

        public override UiNode BackButton(ScreenContext ctx) =>
            ctx.Find("FCcloseBut") ?? ctx.Find("GCcloseBut") ?? base.BackButton(ctx);

        public override string Help(ScreenContext ctx) => Loc.Get("help_dialog");
    }
}
