using System.Collections.Generic;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access.Screens
{
    /// <summary>
    /// Before a new game (IntroController): first the clan backstory
    /// questions (a page of text, then answer buttons), then the recap page
    /// with difficulty, length and clan name.
    /// </summary>
    internal sealed class IntroScreen : ScreenHandler
    {
        private static bool InRecap(ScreenContext ctx) => ctx.Find("RecapController") != null;

        public override string Title(ScreenContext ctx) => Loc.Get(InRecap(ctx) ? "title_recap" : "title_intro");

        public override string Intro(ScreenContext ctx)
        {
            if (!InRecap(ctx)) return base.Intro(ctx);
            return TextUtil.Join(ctx.Find("RecapVictCaption")?.Text, ctx.Find("RecapLenghtCaption")?.Text);
        }

        public override List<Item> BuildItems(ScreenContext ctx)
        {
            var items = ItemBuilder.Build(ctx.Active);
            if (InRecap(ctx)) return RecapItems(ctx, items);
            // Backstory: Skip goes last so arrowing down from the text lands on the first answer.
            var skip = items.FindAll(i => i.Node != null && i.Node.NameIs("Button_skip"));
            items.RemoveAll(i => skip.Contains(i));
            items.AddRange(skip);
            return items;
        }

        private static readonly string[] RecapNoise = { "RecapDifficulty", "RecapLength", "RecapClanName", "RecapVictCaption", "RecapLenghtCaption" };

        private static List<Item> RecapItems(ScreenContext ctx, List<Item> items)
        {
            var result = new List<Item>();
            Item Take(string name)
            {
                var it = items.Find(i => i.Node != null && i.Node.NameIs(name));
                if (it != null) items.Remove(it);
                return it;
            }
            void Add(Item it, string label)
            {
                if (it == null) return;
                if (label != null) it.Label = label;
                result.Add(it);
            }

            // Victory condition, clan name, the two option rows, the history, then Play and Restart.
            var victory = Take("RecapLenghtCaption");
            if (victory != null) { victory.Label = TextUtil.Join(Loc.Get("recap_victory"), victory.Label); result.Add(victory); }
            var name = Take("RecapUITextField");
            if (name != null) { name.Value = name.Node.Caption; Add(name, Loc.Get("recap_clan_name")); }
            Add(Take("RecapEasyBox"), Loc.Get("recap_difficulty", Loc.Get("difficulty_normal")));
            Add(Take("RecapMediumBox"), Loc.Get("recap_difficulty", Loc.Get("difficulty_fairly_hard")));
            Add(Take("RecapHardBox"), Loc.Get("recap_difficulty", Loc.Get("difficulty_hard")));
            Add(Take("RecapShortGameBox"), Loc.Get("recap_length", Loc.Get("length_short")));
            Add(Take("RecapLongGameBox"), Loc.Get("recap_length", Loc.Get("length_long")));
            Add(Take("RecapIntroText"), null);
            Add(Take("RecapButton_Play"), null);
            Add(Take("RecapButton_Restart"), null);

            // Whatever is left, minus the captions drawn next to the options.
            foreach (var it in items)
            {
                var n = it.Node;
                if (n == null) continue;
                bool noise = false;
                foreach (string r in RecapNoise) if (n.NameIs(r)) noise = true;
                if (n.Ancestor("CIwUIElement") != null && (n.Parent != null && (n.Parent.NameIs("difficultyEl") || n.Parent.NameIs("lengthEl")))) noise = true;
                if (!noise) result.Add(it);
            }
            return result;
        }

        public override int InitialFocus(ScreenContext ctx, List<Item> items)
        {
            if (!InRecap(ctx)) return -1;
            return items.FindIndex(i => i.Node != null && i.Node.NameIs("RecapButton_Play"));
        }

        public override List<Item> Choices(ScreenContext ctx, List<Item> items)
        {
            if (InRecap(ctx)) return new List<Item>();
            var list = base.Choices(ctx, items);
            list.RemoveAll(i => i.Node != null && i.Node.NameIs("Button_skip"));
            return list;
        }

        public override string Help(ScreenContext ctx) => Loc.Get(InRecap(ctx) ? "help_recap" : "help_intro");
    }
}
