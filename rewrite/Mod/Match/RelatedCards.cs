using System;
using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // What the game shows next to a card you point at: a colossal minion's parts, a Titan's abilities, the minion a
    // trinket gives, the spell a minion gets you, the hero power behind a "Power of" spell, the Deity asleep in its
    // sigil, a mercenary's equipment, and the related cards of the collection and the Arena. Each is a page after the
    // card's own lines: Down goes on to it, and Page Down goes straight there.
    internal static class RelatedCards
    {
        // ---- In a match

        // (Not for a hero or its buddy: HeroChoiceCard and HeroBuddyCard know which card theirs belong to)
        internal static List<List<string>> Of(IUiComponent parent, Card card) => Pages(pages =>
        {
            var entity = card.GetEntity();
            // (Nothing about a card that's hidden from you)
            if (string.IsNullOrEmpty(entity?.GetCardId()) || CardWords.IsConcealedSecret(entity) || entity.IsHero() || entity.IsBattlegroundHeroBuddy())
            {
                return;
            }
            bool inHand = entity.GetZone() == TAG_ZONE.HAND;
            if (inHand && Def(entity.GetTag(GAME_TAG.DISPLAY_CARD_ON_MOUSEOVER)) is { } shown)
            {
                // The parts of a colossal minion, say: without a word before them
                pages.Add(MatchGame.IsPlayingBattlegrounds() ? InBattlegrounds(shown) : CardWords.GetLinesForNormalEntityDef(shown, TAG_PREMIUM.NORMAL));
            }
            if (entity.IsMercenary())
            {
                pages.Add(ChosenAbility(parent, entity));
                pages.Add(Equipment(entity));
            }
            // The server can also name a card of this match (Card.CreateCardsInTooltip, GameEntity.GetExtraMouseOverBigCardEntity)
            bool onBoard = entity.GetZone() == TAG_ZONE.PLAY || entity.GetZone() == TAG_ZONE.SECRET;
            var ofTheMatch = inHand ? OfTheMatch(parent, entity, GAME_TAG.DISPLAY_ENTITY_ON_MOUSEOVER)
                : onBoard && !MercenariesWords.IsPlayingMercenaries() ? OfTheMatch(parent, entity, GAME_TAG.DISPLAY_ENTITY_IN_PLAY_ID) : null;
            if (ofTheMatch != null)
            {
                pages.Add(ofTheMatch);
            }
            else
            {
                pages.AddRange(NamedBy(entity, entity));
            }
            pages.AddRange(Abilities(entity));
        });

        // A card that isn't in the match yet: a hero power or a buddy while heroes are chosen
        internal static List<List<string>> Of(EntityDef def) => Pages(pages => pages.AddRange(NamedBy(def, null)));

        // A line for each one, for where a card has one line itself (the leaderboard, what's in this game)
        internal static IEnumerable<string> InOneLine(EntityBase card) => NamedBy(card, card as Entity).Select(SpokenText.CombineLines);

        private static List<string> OfTheMatch(IUiComponent parent, Entity entity, GAME_TAG tag)
        {
            var other = entity.HasTag(tag) ? GameState.Get().GetEntity(entity.GetTag(tag)) : null;
            if (other == null || other == entity || other.GetCard() == null || string.IsNullOrEmpty(other.GetCardId()))
            {
                return null;
            }
            var lines = CardItem.CreateCard(parent, other.GetCard()).GetLines();
            return lines.Count > 0 ? Named(lines) : null;
        }

        // The ones a card names by itself, two at most (Card.SetupEvolutionCards, BigCard.LoadSecondaryBigCardIfNeeded).
        // With the card in the match, their texts have your bonuses in them, as the game writes them.
        private static IEnumerable<List<string>> NamedBy(EntityBase card, Entity inMatch)
        {
            foreach (var tag in new[] { GAME_TAG.BACON_EVOLUTION_CARD_ID, GAME_TAG.BACON_EVOLUTION_CARD_ID_2 })
            {
                var def = Def(card?.GetTag(tag) ?? 0)?.Clone(); // (a copy: the text's source is set on it)
                if (def == null)
                {
                    continue;
                }
                if (inMatch != null)
                {
                    def.GetCardTextBuilder()?.SetController(inMatch.GetController());
                    def.GetCardTextBuilder()?.SetSource(inMatch);
                }
                // The Deity's attack and health, as they are for this player by now
                Replace(def, GAME_TAG.ATK, card, GAME_TAG.BACON_EVOLUTION_CARD_OVERWRITE_ATK);
                Replace(def, GAME_TAG.HEALTH, card, GAME_TAG.BACON_EVOLUTION_CARD_OVERWRITE_HEALTH);
                if (inMatch?.GetCard() is Card shown && TeammateBoard.IsDeity(shown))
                {
                    def.SetTag(GAME_TAG.ATK, TeammateBoard.DeityAttack(inMatch));
                    def.SetTag(GAME_TAG.HEALTH, TeammateBoard.DeityHealth(inMatch));
                }
                yield return MatchGame.IsPlayingBattlegrounds() ? InBattlegrounds(def) : Named(CardWords.GetLinesForNormalEntityDef(def, TAG_PREMIUM.NORMAL));
            }
        }

        private static void Replace(EntityDef def, GAME_TAG number, EntityBase card, GAME_TAG by)
        {
            if (card.HasTag(by))
            {
                def.SetTag(number, card.GetTag(by));
            }
        }

        // In the order the tavern's cards are read in. The game shows no price on a Tavern spell that you get, only in its
        // guide (the minion pool).
        internal static List<string> InBattlegrounds(EntityDef def, bool inGuide = false)
        {
            var lines = new List<string> { def.GetPremiumType() == TAG_PREMIUM.GOLDEN ? Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_PREMIUM_GOLDEN, def.GetName()) : def.GetName() };
            var type = def.GetCardType();
            if (type == TAG_CARDTYPE.MINION)
            {
                lines.Add(Words.Format(WordKey.READ_CARD_ATK_HEALTH, def.GetATK(), def.GetHealth()));
            }
            else if (type == TAG_CARDTYPE.SPELL || type == TAG_CARDTYPE.HERO_POWER || inGuide)
            {
                CardWords.AddLineIfExists(CardWords.GetEntityDefCost(def), lines);
            }
            CardWords.AddLineIfExists(def.GetCardTextInHand(), lines);
            // A spell gives its school and type before the tier. Minions keep the type after it.
            bool hasType = GameStrings.HasCardTypeName(type);
            int tier = def.GetTag(GAME_TAG.TECH_LEVEL);
            if (type == TAG_CARDTYPE.SPELL || type == TAG_CARDTYPE.BATTLEGROUND_SPELL)
            {
                CardWords.AddTypeLines(lines, type, def.GetRaceText(), showType: hasType);
            }
            else
            {
                if (hasType && type != TAG_CARDTYPE.MINION)
                {
                    CardWords.AddLineIfExists(CardWords.GetType(type), lines);
                }
                CardWords.AddLineIfExists(def.GetRaceText(), lines);
            }
            CardWords.AddLineIfExists(tier > 0 ? Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_TIER, tier) : "", lines);
            if (hasType && type == TAG_CARDTYPE.MINION)
            {
                CardWords.AddLineIfExists(CardWords.GetType(type), lines);
            }
            return Named(lines);
        }

        // ---- Abilities

        // Those of a Titan or an Old God, and C'Thun's on every card that uses them. Beside the card the game marks the
        // ones of C'Thun's you've used in this game, and puts a lock on one that can't be used again (TooltipPanelManager).
        private static IEnumerable<List<string>> Abilities(Entity entity)
        {
            var own = !entity.IsActivatableMinion() ? new List<Entity>() : entity.GetSubCardIDs().Select(id => GameState.Get().GetEntity(id)).Where(ability => ability != null).ToList();
            if (!entity.HasTag(GAME_TAG.OLD_GOD_CTHUN_TOOLTIP))
            {
                return own.Select(ability => Ability(ability.GetName(), ability.GetCardTextBuilder().BuildCardTextInHand(ability), CardWords.IsLockedAbility(ability)));
            }
            var used = new[] { GAME_TAG.CTHUN_ABILITY1_USED, GAME_TAG.CTHUN_ABILITY2_USED, GAME_TAG.CTHUN_ABILITY3_USED, GAME_TAG.CTHUN_ABILITY4_USED };
            return used.Select((tag, i) => Ability(
                GameStrings.Get($"GAMEPLAY_TOOLTIP_CTHUN_ABILITY_{i + 1}_NAME"),
                GameStrings.Get($"GAMEPLAY_TOOLTIP_CTHUN_ABILITY_{i + 1}_CARD_TEXT") + (entity.GetController()?.HasTag(tag) == true ? GameStrings.Get("GAMEPLAY_TOOLTIP_OLD_GOD_ABILITY_USED") : ""),
                i < own.Count && CardWords.IsLockedAbility(own[i])));
        }

        private static List<string> Ability(string name, string text, bool locked = false)
        {
            var lines = new List<string> { Text.Get("ACCESSIBILITY_REWRITE_CARD_ABILITY", "Ability: {0}", locked ? CardWords.Locked(name) : name) };
            CardWords.AddLineIfExists(text, lines);
            return lines;
        }

        // In Mercenaries the game shows the ability a mercenary has chosen next to it, or else its equipment
        // (LettuceMissionEntity.GetExtraMouseOverBigCardEntity). Both are read here, and the equipment on the bench too.
        private static List<string> ChosenAbility(IUiComponent parent, Entity merc)
        {
            if (!MercenariesWords.CanReadPlan(merc)) return new List<string>();
            var ability = merc.GetZone() == TAG_ZONE.PLAY ? GameState.Get().GetEntity(merc.GetSelectedLettuceAbilityID()) : null;
            return string.IsNullOrEmpty(ability?.GetCardId()) || ability.GetCard() == null ? new List<string>() : CardItem.CreateCard(parent, ability.GetCard()).GetLines();
        }

        private static List<string> Equipment(Entity merc)
        {
            int id = merc.GetTag(GAME_TAG.LETTUCE_EQUIPMENT_ID);
            var equipment = id == 0 ? null : merc.GetLettuceAbilityEntityIDs().Select(ability => GameState.Get().GetEntity(ability))
                .FirstOrDefault(ability => !string.IsNullOrEmpty(ability?.GetCardId()) && GameUtils.TranslateCardIdToDbId(ability.GetCardId()) == id);
            var lines = new List<string>();
            if (equipment != null)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EQUIPMENT", "Equipment: {0}", EntityNames.SpokenName(equipment)));
                CardWords.AddLineIfExists(MercenariesWords.NumbersOfItsMinion(equipment), lines);
                CardWords.AddLineIfExists(equipment.GetCardTextBuilder().BuildCardTextInHand(equipment), lines);
            }
            return lines;
        }

        // ---- Outside a match

        // The ones the collection shows once a card is open, and the Arena in the tray beside a card
        // (RelatedCardsDispatcher): the game has a table of them. Not a card itself, nor a hero card's power, which is
        // among its own lines. A Titan's abilities, an Old God's and C'Thun's on his cards are read as abilities.
        internal static List<List<string>> InCollection(EntityDef def) => Pages(pages =>
        {
            if (def == null)
            {
                return;
            }
            var power = def.IsHero() ? GameUtils.GetHeroPowerCardIdFromHero(def.GetCardId()) : null;
            bool abilities = def.IsActivatableMinion() || def.HasTag(GAME_TAG.OLD_GOD_CTHUN_TOOLTIP);
            foreach (var id in GameUtils.GetRelatedCardIds(def, out _).Concat(GameUtils.GetBundledCardsIds(def.GetCardId())).Distinct())
            {
                var related = id == def.GetCardId() || id == power ? null : DefLoader.Get().GetEntityDef(id);
                if (related != null)
                {
                    pages.Add(abilities && related.IsSpell() ? Ability(related.GetName(), related.GetCardTextInHand())
                        : Named(CardWords.GetLinesForNormalEntityDef(related, TAG_PREMIUM.NORMAL)));
                }
            }
        });

        // A card in a deck or a draft: the cards inside it, if there are any, or else its related cards (for Zilliax, all
        // the modules there are)
        internal static List<List<string>> InDeck(EntityDef def, List<string> sideboard)
        {
            var inside = InSideboard(sideboard);
            return inside.Count > 0 ? inside : InCollection(def);
        }

        // The cards inside a card in a deck (E.T.C.'s band, Zilliax's modules), or null
        internal static List<string> Sideboard(CollectionDeck deck, string cardId) => deck?.GetSideboard(cardId)?.GetCards().Select(id => GameUtils.TranslateDbIdToCardId(id)).ToList();

        // In the order the game lists them in (without the module that's only Zilliax's looks)
        internal static List<List<string>> InSideboard(List<string> cards) => Pages(pages =>
        {
            foreach (var def in (cards ?? new List<string>()).Select(id => string.IsNullOrEmpty(id) ? null : DefLoader.Get().GetEntityDef(id))
                .Where(def => def != null && !def.HasTag(GAME_TAG.ZILLIAX_CUSTOMIZABLE_COSMETICMODULE)).OrderBy(def => def, Comparer<EntityDef>.Create(CollectionManager.EntityDefSortComparison)))
            {
                var lines = CardWords.GetLinesForNormalEntityDef(def, TAG_PREMIUM.NORMAL);
                lines[0] = SpokenText.CombineWordsWithColon(GameStrings.Get("GLUE_ARENA_SIDEBOARD"), lines[0]);
                pages.Add(lines);
            }
        });

        // ----

        // A card is read even when what goes with it can't be
        private static List<List<string>> Pages(Action<List<List<string>>> add)
        {
            var pages = new List<List<string>>();
            try
            {
                add(pages);
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
            return pages;
        }

        private static List<string> Named(List<string> lines)
        {
            lines[0] = Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_POOL_RELATED_CARD", "Related card: {0}", lines[0]);
            return lines;
        }

        private static EntityDef Def(int id) => id == 0 ? null : DefLoader.Get().GetEntityDef(id, false);
    }
}
