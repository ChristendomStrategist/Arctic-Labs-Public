using System;
using System.Collections.Generic;
using AccessDragonPass.Game;
using AccessDragonPass.Input;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access.Screens
{
    /// <summary>
    /// Reorganize: choose the seven members of the clan ring and its chief.
    /// The controller keeps the ring as seven person ids (slot 0 is the
    /// chief). Each portrait has two small checkboxes, ring and chief, which
    /// the game shows only when they can be tapped; the mod reads the ring
    /// from the controller and toggles the boxes the way a tap does. The
    /// Reorganize button makes the changes stick.
    /// </summary>
    internal sealed class ReorganizeScreen : ScreenHandler
    {
        private static UiNode Box(UiNode model, bool chief)
        {
            foreach (var c in model.Children)
                if (c.IsCheckbox && (c.AbsY > model.AbsY + 5) == chief) return c;
            return null;
        }

        private static short[] Ring(ScreenContext ctx) =>
            ctx.Root?.Find(n => n.Class == "ReorganizeController")?.Ring ?? new short[0];

        private static bool OnRing(short[] ring, UiNode m) => m.PersonId > 0 && Array.IndexOf(ring, (short)m.PersonId) >= 0;
        private static bool IsChief(short[] ring, UiNode m) => m.PersonId > 0 && ring.Length > 0 && ring[0] == m.PersonId;
        private static int Members(short[] ring) { int n = 0; foreach (short s in ring) if (s > 0) n++; return n; }

        public override string Title(ScreenContext ctx) => Loc.Get("title_reorganize");

        public override string Intro(ScreenContext ctx)
        {
            var ring = Ring(ctx);
            string chief = null;
            foreach (var m in People(ctx)) if (IsChief(ring, m)) chief = m.PersonName;
            return TextUtil.Join(ctx.Find("ReoCChoose")?.Text, Loc.Get("reorg_count", Members(ring)),
                chief == null ? Loc.Get("reorg_no_chief") : Loc.Get("reorg_chief_is", chief.Split(',')[0]));
        }

        private static List<UiNode> People(ScreenContext ctx)
        {
            var list = new List<UiNode>();
            ctx.Active?.Find(n => { if (n.Shown && n.Class == "CPersonModel") list.Add(n); return false; });
            return list;
        }

        public override List<Item> BuildItems(ScreenContext ctx)
        {
            var ring = Ring(ctx);
            var items = new List<Item>();
            foreach (var it in ItemBuilder.Build(ctx.Active))
            {
                if (it.Node != null && it.Node.NameIs("ReoCChoose")) continue;
                if (it.Node?.Class == "CPersonModel")
                {
                    if (IsChief(ring, it.Node)) it.Label = TextUtil.Join(it.Label, Loc.Get("reorg_chief"));
                    else if (OnRing(ring, it.Node)) it.Label = TextUtil.Join(it.Label, Loc.Get("reorg_on_ring"));
                    it.Tag = it.Node.Addr;
                }
                items.Add(it);
            }
            return items;
        }

        public override int InitialFocus(ScreenContext ctx, List<Item> items) => items.FindIndex(i => i.Node?.Class == "CPersonModel");

        public override List<Item> Choices(ScreenContext ctx, List<Item> items) => new List<Item>();

        public override bool HandleKey(ScreenContext ctx, AccessController ac, KeyPress key)
        {
            if (!(ac.Focused?.Tag is uint addr)) return false;
            var model = ctx.Root.Find(n => n.Addr == addr);
            if (model == null) return false;
            if (key.Is(0x20)) { ToggleRing(ctx, ac, model); return true; }   // Space: on or off the ring
            if (key.Is(0x43)) { MakeChief(ctx, ac, model); return true; }    // C: chief
            return false;
        }

        private static void ToggleRing(ScreenContext ctx, AccessController ac, UiNode model)
        {
            var ring = Ring(ctx);
            bool on = OnRing(ring, model);
            if (!on && Members(ring) >= 7) { Speech.Say(Loc.Get("reorg_full")); return; }
            var box = Box(model, chief: false);
            if (box == null) { Speech.Say(Loc.Get("nothing")); return; }
            GameCalls.SetChecked(box.Addr, !on);
            var after = ScreenContext.From(ModThread.SnapshotNow());
            var controller = after.Root?.Find(n => n.Class == "ReorganizeController");
            var now = after.Root?.Find(n => n.Addr == model.Addr);
            if (controller != null && now != null && OnRing(Ring(after), now) == on)
                GameThread.Call(GameImage.Rva(IwUi.Fn_ReorganizeRingChecked), controller.Addr, box.Addr, !on ? 1u : 0u);
            Report(ac);
        }

        private static void MakeChief(ScreenContext ctx, AccessController ac, UiNode model)
        {
            if (IsChief(Ring(ctx), model)) { Speech.Say(Loc.Get("reorg_already_chief")); return; }
            var box = Box(model, chief: true);
            if (box == null) { Speech.Say(Loc.Get("nothing")); return; }
            GameCalls.SetChecked(box.Addr, true);
            // A hidden box sets its state but fires no signal; tell the controller directly.
            var after = ScreenContext.From(ModThread.SnapshotNow());
            var controller = after.Root?.Find(n => n.Class == "ReorganizeController");
            var now = after.Root?.Find(n => n.Addr == model.Addr);
            if (controller != null && now != null && !IsChief(Ring(after), now))
                GameThread.Call(GameImage.Rva(IwUi.Fn_ReorganizeChiefChecked), controller.Addr, box.Addr, 1);
            Report(ac);
        }

        private static void Report(AccessController ac)
        {
            ModThread.SnapshotNow();
            ac.AfterGameAction();
            Speech.Say(TextUtil.Join(ac.Focused?.Spoken(), Loc.Get("reorg_count", Members(Ring(ac.Context)))));
        }

        public override string Help(ScreenContext ctx) => Loc.Get("help_reorganize");
    }
}
