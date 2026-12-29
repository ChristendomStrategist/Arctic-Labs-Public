using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // DeckHelper builds a fresh row of actors after every pick. Keep speech and activation
    // together, and let its own release listener perform the replacement.
    internal class DeckSuggestions
    {
        private readonly IUiComponent m_owner;
        private readonly List<Actor> m_choices;
        private readonly HorizontalMenu<CollectionCardItem> m_menu;
        private readonly Actor m_replaced;

        internal DeckSuggestions(IUiComponent owner, DeckHelper helper)
        {
            m_owner = owner;
            m_choices = helper.Field<List<Actor>>("m_choiceActors")?.ToList() ?? new List<Actor>();
            m_replaced = helper.Field<Actor>("m_replaceCardActor");
            var name = m_replaced?.GetEntityDef()?.GetName();
            string title = string.IsNullOrEmpty(name) ? GameStrings.Get("GLUE_COLLECTION_DECK_TEMPLATE_HELP_BUTTON")
                : Text.Get("ACCESSIBILITY_REWRITE_DECK_REPLACE_WITH", "Replace {0} with", name);
            m_menu = new HorizontalMenu<CollectionCardItem>(owner, title, () => helper.Hide());
            foreach (var actor in m_choices)
            {
                var def = actor?.GetEntityDef();
                var card = def == null ? null : CardVariants.NewCard(GameUtils.GetCardRecord(def.GetCardId()), def, actor.GetPremium());
                if (card == null) continue;
                m_menu.AddOption(new CollectionCardItem(owner, card, readCount: false), () => Choose(helper, actor));
            }
        }

        private void Choose(DeckHelper helper, Actor actor)
        {
            var button = GameUi.Part<PegUIElement>(actor?.GetCollider());
            if (button == null || !Current(helper) || !button.IsEnabled(UIEventType.RELEASE))
            {
                Ui.Output(m_owner, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            var chosen = helper.Field<List<EntityDef>>("m_chosenCards");
            int before = chosen?.Count ?? 0;
            string name = actor.GetEntityDef().GetName();
            button.TriggerRelease();
            Ui.Output(m_owner, chosen?.Count > before
                ? Text.Get("ACCESSIBILITY_REWRITE_DECK_SUGGESTION_ADDED", "Added {0}", name)
                : Words.Get(WordKey.GLOBAL_CANNOT_DO_THAT));
        }

        internal bool Current(DeckHelper helper)
        {
            var now = helper.Field<List<Actor>>("m_choiceActors");
            return helper.Field<Actor>("m_replaceCardActor") == m_replaced && now != null && now.SequenceEqual(m_choices);
        }

        internal void Read() => m_menu.StartReading();
        internal string Help => m_menu.GetHelp();
        internal void HandleInput() => m_menu.HandlePopupInput();
    }
}
