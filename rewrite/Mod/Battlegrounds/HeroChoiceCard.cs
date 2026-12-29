using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;
using PegasusShared;

namespace HearthstoneAccess
{
    class HeroChoiceCard : BattlegroundsCard
    {
        internal HeroChoiceCard(IUiComponent parent, Card card) : base(parent, card)
        {
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string>();

            var entity = m_card.GetEntity();

            ret.Add(Title(entity));
            if (!TeammateBoard.IsShown) CardWords.AddLineIfExists(BestPlace(entity), ret);

            var armor = entity.GetArmor();

            if (armor > 0)
            {
                ret.Add(Words.Format(WordKey.READ_HERO_CARD_ARMOR, armor));
            }

            try
            {
                ret.AddRange(CardWords.GetHeroPowerCardLinesForHeroCard(entity.GetCardId()));
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }

            return ret;
        }

        internal static string Title(Entity hero)
        {
            if (!hero.HasTag(GAME_TAG.BACON_LOCKED_MULLIGAN_HERO)) return hero.GetName();
            string name = CardWords.Locked(hero.GetName());
            return !TeammateBoard.IsShown && BattlegroundsPlay.HeroRerollEnabled() && hero.ShouldShowHeroRerollButton()
                ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_LOCKED_CHOICE", "{0}. Press {1} to unlock", name, KeyBinding.REFRESH_TAVERN)
                : name;
        }

        // The badges on your choices use two parallel lists, one hero ID per place.
        private static string BestPlace(Entity hero)
        {
            // Only read a loaded cache. Get() would create a network listener.
            var save = Reflect.StaticField<GameSaveDataManager>(typeof(GameSaveDataManager), "s_instance");
            if (save == null || !save.GetSubkeyValue(GameSaveKeyId.BACON, GameSaveKeySubkeyId.BACON_BEST_HERO_PLACE_HERO, out List<long> ids)
                || ids == null || !save.GetSubkeyValue(GameSaveKeyId.BACON, GameSaveKeySubkeyId.BACON_BEST_HERO_PLACE, out List<long> places)
                || places == null || places.Count != ids.Count) return null;
            int index = ids.IndexOf(GameUtils.TranslateCardIdToDbId(hero.GetCardId()));
            if (index < 0 || places[index] < 1 || places[index] > 4) return null;
            return GameStrings.Format("GAMEPLAY_MULLIGAN_BEST_PLACE", GameStrings.GetOrdinalNumber((int)places[index]));
        }

        // The card the hero power goes with, then the hero's buddy and its card
        internal override IEnumerable<List<string>> GetPages()
        {
            var entity = m_card.GetEntity();
            var pages = new List<List<string>>();
            try
            {
                pages.AddRange(RelatedCards.Of(DefLoader.Get().GetEntityDef(GameUtils.GetHeroPowerCardIdFromHero(entity.GetCardId()))));
                if (GameState.Get().BattlegroundAllowBuddies() && entity.GetHeroBuddyCardId() != 0)
                {
                    pages.Add(CardWords.GetHeroBuddyCardLinesForHeroCard(entity));
                    pages.AddRange(RelatedCards.Of(DefLoader.Get().GetEntityDef(entity.GetHeroBuddyCardId())));
                }
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
            return pages;
        }
    }
}
