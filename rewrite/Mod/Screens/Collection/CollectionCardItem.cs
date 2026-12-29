using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    class CollectionCardItem : CollectibleItem
    {
        private readonly CollectibleCard m_card;

        private readonly PlaceOnPage m_place; // on the collection's page; none for a card that's only read

        private bool m_readCount;

        private bool m_readClass;

        private bool m_countOverride;
        private int m_count;

        private bool m_readOwned; // Used to read missing vs owned when e.g. crafting cards or seeing hero skins

        private bool m_readFavorites; // Used to read things like "favorite rogue" when reading hero skins or "favorite" when reading card backs

        internal CollectionCardItem(IUiComponent parent, CollectibleCard card, bool readCount = true, bool readClass = false, bool readOwned = false, bool readFavorites = false, CollectionCardActors actors = null) : base(parent)
        {
            m_card = card;
            m_readCount = readCount;
            m_readClass = readClass;
            m_readOwned = readOwned;
            m_readFavorites = readFavorites;

            m_place = actors != null ? new PlaceOnPage(actors) : null;
        }

        // Used for listing cards in e.g. deck building where the card count is not necessarily the owned count
        internal CollectionCardItem(IUiComponent parent, CollectibleCard card, int count) : base(parent)
        {
            m_card = card;
            m_countOverride = true;
            m_count = count;
            m_readCount = true;
            m_readClass = false;
            m_readOwned = false;
            m_readFavorites = false;
        }

        internal bool SameCard(CollectionCardItem other) => m_card.Equals(other.m_card);

        internal override List<string> GetLines()
        {
            switch (m_card.CardType)
            {
                case TAG_CARDTYPE.HERO:
                    return GetLinesForHero();
                case TAG_CARDTYPE.HERO_POWER:
                    return GetLinesForHeroPower();
                case TAG_CARDTYPE.WEAPON:
                case TAG_CARDTYPE.ENCHANTMENT:
                case TAG_CARDTYPE.MINION:
                case TAG_CARDTYPE.SPELL:
                case TAG_CARDTYPE.LOCATION:
                    return GetLinesForNormalCard();
                case TAG_CARDTYPE.PET:
                    return GetLinesForPet();
                default:
                    ModLog.Error($"collection: a card of type {m_card.CardType} is read like any other");
                    return GetLinesForNormalCard();
            }
        }

        // (Hero skins, coins and pets have nothing to do with playing)
        internal override IEnumerable<List<string>> GetPages() => m_card.IsHeroSkin || m_card.CardType == TAG_CARDTYPE.PET || IsCoin()
            ? base.GetPages() : RelatedCards.InCollection(m_card.GetEntityDef());

        private List<string> GetLinesForHero()
        {
            if (m_card.IsHeroSkin)
            {
                if (m_card.GetEntityDef().HasTag(GAME_TAG.BACON_SKIN))
                {
                    return GetLinesForBattlegroundsHeroSkin();
                }
                else if (m_card.GetEntityDef().HasTag(GAME_TAG.BACON_BOB_SKIN))
                {
                    return GetLinesForBattlegroundsGuideSkin();
                }
                else
                {
                    return GetLinesForTraditionalHeroSkin();
                }
            }
            else if (m_card.GetEntityDef().GetArmor() > 0) // nothing else tells a hero card from another hero
            {
                return GetLinesForHeroCard();
            }
            else
            {
                // Generic default just in case we're missing something
                var lines = new List<string>();
                lines.Add(GetName());

                CardWords.AddLineIfExists(GetResources(), lines);

                return lines;
            }
        }

        private List<string> GetLinesForHeroCard()
        {
            var lines = new List<string>();
            lines.Add(GetName());

            if (m_readClass)
            {
                lines.Add(GetClassName());
            }

            AddOwnedIfNeeded(lines);

            lines.Add(GetCost());
            lines.Add(GetCardType());

            var armor = m_card.GetEntityDef().GetArmor();

            lines.Add(Words.Format(WordKey.READ_HERO_CARD_ARMOR, armor));

            CardWords.AddLineIfExists(GetDescription(), lines);

            try
            {
                lines.AddRange(CardWords.GetHeroPowerCardLinesForHeroCard(m_card.GetEntityDef().GetCardId()));
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }

            CardWords.AddLineIfExists(GetRarity(), lines);

            CardWords.AddLineIfExists(CardWords.GetSet(m_card.GetEntityDef()), lines);

            return lines;
        }

        private string GetClassName()
        {
            var entityDef = m_card.GetEntityDef();
            if (entityDef.IsMultiClass())
            {
                return MenuGameExtensions.GetFamilyClassNames(entityDef);
            }
            return GameStrings.GetClassName(entityDef.GetClass());
        }

        private List<string> GetLinesForTraditionalHeroSkin()
        {
            var lines = new List<string>();
            lines.Add(GetName());

            if (m_readFavorites && CardWords.ShouldShowFavoriteHeroText(m_card.GetEntityDef()))
            {
                lines.Add(GameStrings.Format("GLUE_COLLECTION_MANAGER_FAVORITE_DEFAULT_TEXT", GameStrings.GetClassName(m_card.GetEntityDef().GetClass())));
            }
            else if (m_readClass)
            {
                lines.Add(GetClassName());
            }

            AddOwnedIfNeeded(lines);

            return lines;
        }

        private List<string> GetLinesForBattlegroundsHeroSkin()
        {
            var lines = new List<string>();
            lines.Add(GetName());
            if (m_readFavorites && BaconHeroSkinUtils.IsBattlegroundsHeroSkinFavorited(m_card.GetEntityDef()))
            {
                lines.Add(GameStrings.Get("GLUE_BACON_COLLECTION_FAVORITE"));
            }

            AddOwnedIfNeeded(lines);
            lines.Add(GetRarity());
            return lines;
        }

        private List<string> GetLinesForBattlegroundsGuideSkin()
        {
            var lines = new List<string>();
            lines.Add(GetName());
            if (m_readFavorites && BaconHeroSkinUtils.IsBattlegroundsGuideSkinFavorited(m_card.GetEntityDef()))
            {
                lines.Add(GameStrings.Get("GLUE_BACON_COLLECTION_FAVORITE_GUIDE"));
            }

            AddOwnedIfNeeded(lines);
            lines.Add(GetRarity());
            return lines;
        }

        private void AddOwnedIfNeeded(List<string> lines)
        {
            if (m_readOwned)
            {
                CardWords.AddOwnedLine(lines, GetNumCopies().OwnedCopies);
            }
        }

        // A pet on the pets page: the card is one of its skins
        private List<string> GetLinesForPet()
        {
            var pet = PetWords.Of(m_card);
            return pet != null ? PetWords.Lines(pet, m_readOwned, m_readFavorites) : new List<string> { GetName() };
        }

        private List<string> GetLinesForHeroPower()
        {
            var lines = new List<string>();
            lines.Add(GetName());
            lines.Add(GetCost());

            CardWords.AddLineIfExists(GetDescription(), lines);

            return lines;
        }

        private List<string> GetLinesForNormalCard()
        {
            string className = null;
            if (m_readClass)
            {
                className = GetClassName();
            }

            var lines = new List<string>();

            if (IsCoin())
            {
                AddCoinName(lines);
                AddFavoriteCoinIfNeeded(lines);
                AddOwnedIfNeeded(lines);

                lines.AddRange(CardWords.GetLinesForNormalEntityDef(m_card.GetEntityDef(), m_card.PremiumType));
            }
            else
            {
                lines.AddRange(CardWords.GetLinesForNormalEntityDef(m_card.GetEntityDef(), m_card.PremiumType, className, m_readOwned, GetNumCopies().OwnedCopies));
            }

            CardWords.AddLineIfExists(GetCardCount(), lines);

            CardWords.AddLineIfExists(CardWords.GetSet(m_card.GetEntityDef()), lines);
            return lines;
        }

        private bool IsCoin()
        {
            return CosmeticCoinManager.Get()?.IsCoinCard(m_card.CardId) ?? false;
        }

        private void AddCoinName(List<string> lines)
        {
            var coinRecord = CosmeticCoinManager.Get()?.GetCoinRecord(m_card);

            if (coinRecord != null)
            {
                lines.Add(coinRecord.Name);
            }
        }

        private void AddFavoriteCoinIfNeeded(List<string> lines)
        {
            if (!m_readFavorites)
            {
                return;
            }

            if (CosmeticCoinManager.Get()?.IsFavoriteCoinCard(m_card.CardId) ?? false)
            {
                lines.Add(GameStrings.Get("GLUE_COLLECTION_MANAGER_FAVORITE_COIN"));
            }
        }

        private string GetDescription()
        {
            return m_card.CardInHandText;
        }

        private string GetCardType()
        {
            return CardWords.GetType(m_card.CardType);
        }

        private string GetRarity()
        {
            return CardWords.GetRarity(m_card.GetEntityDef());
        }

        private string GetCost()
        {
            return CardWords.GetCardCost(m_card.ManaCost);
        }

        private string GetCardCount()
        {
            if (!m_readCount)
            {
                return "";
            }

            var numCopies = GetNumCopies();

            if (numCopies.OwnedCopies + numCopies.TrialCopies < 1)
            {
                return "";
            }

            switch (numCopies)
            {
                case { OwnedCopies: >= 1 } and { TrialCopies: 0 }:
                    return Words.Format(WordKey.READ_CARD_N_COPIES, numCopies.OwnedCopies);
                case { OwnedCopies: 0 } and { TrialCopies: >= 1 }:
                    return Words.Format(WordKey.READ_CARD_N_TRIAL_COPIES, numCopies.TrialCopies);
                case { OwnedCopies: >= 1 } and { TrialCopies: >= 1 }:
                    return SpokenText.HumanizeList(new[]
                    {
                    Words.Format(WordKey.READ_CARD_N_COPIES, numCopies.OwnedCopies),
                    Words.Format(WordKey.READ_CARD_N_TRIAL_COPIES, numCopies.TrialCopies)
                });
                default:
                    return "";
            }
        }

        private (int OwnedCopies, int TrialCopies) GetNumCopies()
        {
            if (m_countOverride)
            {
                // Used by e.g. deck builder
                return (m_count, 0);
            }
            else
            {
                return (m_card.OwnedCount, m_card.TrialCount);
            }
        }

        private string GetResources()
        {
            return CardWords.GetResourcesForEntityDef(m_card.GetEntityDef());
        }

        internal override string GetName()
        {
            if (m_card.CardType == TAG_CARDTYPE.PET && PetWords.Of(m_card) is { } pet)
            {
                return pet.DisplayName;
            }
            if (IsCoin())
            {
                var coinRecord = CosmeticCoinManager.Get()?.GetCoinRecord(m_card);

                if (coinRecord != null)
                {
                    return coinRecord.Name;
                }
            }
            return CardWords.GetNameWithPremium(m_card.Name, m_card.PremiumType);
        }

        internal void Inspect() => m_place?.RightClick();

        internal override void Activate()
        {
            if (CollectionScreen.Get().IsInEditDeckMode())
            {
                var reason = CraftingTray.Get()?.IsShown() == true ? null : m_place?.CannotAdd(m_card.GetEntityDef());
                if (!string.IsNullOrEmpty(reason)) Output(reason);
                else m_place?.Click();
            }
            else
            {
                m_place?.RightClick();
            }
        }

        internal override void Hover() => m_place?.Hover();
    }
}
