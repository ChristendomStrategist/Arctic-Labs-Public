using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    public abstract class CardItem : UiItem
    {
        protected readonly Card m_card;

        internal CardItem(IUiComponent parent, Card card) : base(parent)
        {
            m_card = card;
        }

        internal Card GetCard()
        {
            return m_card;
        }

        internal override IEnumerable<List<string>> GetPages() => RelatedCards.Of(m_parent, m_card);

        public static CardItem CreateCard(IUiComponent parent, Card card)
        {
            if (MatchGame.IsPlayingBattlegrounds())
            {
                return new BattlegroundsCard(parent, card);
            }
            else
            {
                // Use traditional for everything else so players can play other unsupported game modes such as
                // Mercenaries with OCR
                return new MatchCard(parent, card);
            }
        }

        #region Common stuff

        protected List<string> GetHeader()
        {
            var ret = new List<string>();

            var name = GetName();

            ret.Add(name);
            AddTrailingHeader(ret);

            return ret;
        }

        protected void AddTrailingHeader(List<string> ret)
        {
            if (CardWords.IsCursed(m_card.GetEntity()))
            {
                ret.Add(Words.Get(WordKey.GLOBAL_CURSED));
            }
            if (m_card.GetEntity().HasTag(GAME_TAG.VALEERASHADOW))
            {
                ret.Add(Words.Get(WordKey.GLOBAL_HAUNTED));
            }
            if (CardWords.IsReady(m_card))
            {
                ret.Add(Words.Get(WordKey.GLOBAL_READY));
            }
            var flames = m_card.GetEntity().GetTag(GAME_TAG.IMMOLATESTAGE);
            if (flames >= 1 && flames <= 3 && m_card.GetEntity().HasTag(GAME_TAG.IMMOLATING))
            {
                ret.Add(Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_BURNING_STAGE", "Burning, stage {0} of 3", 4 - flames));
            }

            if (m_card.GetEntity().GetZone() == TAG_ZONE.SECRET && m_card.GetEntity().IsObjective())
            {
                // (Empty when the card hides its progress, as Secret Deity does)
                CardWords.AddLineIfExists(m_card.GetEntity().GetCustomObjectiveBannerText(), ret);
            }

            CardWords.AddLineIfExists(CardWords.GetCardPingedText(m_card.GetActor()), ret);
        }

        protected string GetName()
        {
            if (m_card.GetEntity().IsHero() && m_card.GetEntity().GetZone() == TAG_ZONE.PLAY)
            {
                if (m_card.GetEntity().IsControlledByFriendlySidePlayer())
                {
                    // On your Duos teammate's board the hero is theirs
                    if (GameMgr.Get().IsBattlegroundDuoGame() && TeammateBoard.IsOnIt(m_card.GetActor()))
                    {
                        return Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TEAMMATE_HERO", "Their Hero");
                    }
                    return Words.Get(WordKey.GAMEPLAY_ZONE_PLAYER_HERO);
                }
                else
                {
                    return Words.Get(WordKey.GAMEPLAY_ZONE_OPPONENT_HERO);
                }
            }
            else if (CardWords.IsConcealedSecret(m_card.GetEntity()))
            {
                var secretClass = GameStrings.GetClassName(m_card.GetEntity().GetClass());
                return Words.Format(WordKey.GLOBAL_SECRET, secretClass);
            }
            else
            {
                var name = EntityNames.SpokenName(m_card.GetEntity());
                return CardWords.IsLockedAbility(m_card.GetEntity()) ? CardWords.Locked(name) : name;
            }
        }

        protected string GetEffects()
        {
            // (GetEffectsNotInEntityDef has the same list)

            List<string> effects = new List<string>();

            var entity = m_card.GetEntity();

            if (CardWords.IsSilencedMinion(entity)) effects.Add(CommonWords.GLOBAL_SILENCE);
            if (entity.HasTag(GAME_TAG.DARKMOON_TICKET)) effects.Add(Words.Get(WordKey.BATTLEGROUNDS_GAMEPLAY_DARKMOON_TICKET));
            if (entity.HasDivineShield()) effects.Add(CommonWords.GLOBAL_DIVINE_SHIELD);
            if (entity.IsFrozen()) effects.Add(CommonWords.GLOBAL_FROZEN);
            if (entity.HasLifesteal()) effects.Add(CommonWords.GLOBAL_LIFESTEAL);
            if (entity.HasDeathrattle()) effects.Add(CommonWords.GLOBAL_DEATHRATTLE);
            if (entity.IsPoisonous()) effects.Add(CommonWords.GLOBAL_POISONOUS);
            if (entity.IsStealthed()) effects.Add(CommonWords.GLOBAL_STEALTH);
            if (entity.HasTaunt()) effects.Add(CommonWords.GLOBAL_TAUNT);
            if (entity.HasTag(GAME_TAG.ELUSIVE)) effects.Add(CommonWords.GLOBAL_ELUSIVE);
            if (entity.IsImmune()) effects.Add(CommonWords.GLOBAL_IMMUNE);
            if (entity.IsDormant()) effects.Add(CommonWords.GLOBAL_DORMANT);
            if (entity.HasReborn()) effects.Add(CommonWords.GLOBAL_REBORN);
            if (entity.HasResilient()) effects.Add(CommonWords.GLOBAL_RESILIENT);
            if (entity.HasWindfury()) effects.Add(CommonWords.GLOBAL_WINDFURY);
            if (entity.IsVenomous()) effects.Add(CommonWords.GLOBAL_VENOMOUS);
            if (entity.HasTag(GAME_TAG.HAS_DARK_GIFT)) effects.Add(CommonWords.GLOBAL_DARK_GIFT);

            if (entity.GetZone() == TAG_ZONE.PLAY && entity.IsMinion() && !entity.IsDormant() &&
                !MatchGame.IsPlayingBattlegrounds() && !MercenariesWords.IsPlayingMercenaries() && entity.IsAsleep())
            {
                effects.Add(MatchCues.Asleep());
            }

            if (effects.Count == 0)
            {
                return "";
            }

            return SpokenText.HumanizeList(effects);
        }

        protected string GetEffectsNotInEntityDef()
        {
            // The ones the card wasn't printed with: for the opponent's board as a Battlegrounds fight starts, to keep
            // it short
            List<string> effects = new List<string>();

            var entity = m_card.GetEntity();
            var entityDef = entity.GetEntityDef();

            if (CardWords.IsSilencedMinion(entity)) effects.Add(CommonWords.GLOBAL_SILENCE);

            if (entity.HasDivineShield() && !entityDef.HasDivineShield()) effects.Add(CommonWords.GLOBAL_DIVINE_SHIELD);
            if (entity.IsFrozen() && !entityDef.IsFrozen()) effects.Add(CommonWords.GLOBAL_FROZEN);
            if (entity.HasLifesteal() && !entityDef.HasLifesteal()) effects.Add(CommonWords.GLOBAL_LIFESTEAL);
            if (entity.HasDeathrattle() && !entityDef.HasDeathrattle()) effects.Add(CommonWords.GLOBAL_DEATHRATTLE);
            if (entity.IsPoisonous() && !entityDef.IsPoisonous()) effects.Add(CommonWords.GLOBAL_POISONOUS);
            if (entity.IsStealthed() && !entityDef.IsStealthed()) effects.Add(CommonWords.GLOBAL_STEALTH);
            if (entity.HasTaunt() && !entityDef.HasTaunt()) effects.Add(CommonWords.GLOBAL_TAUNT);
            if (entity.IsImmune() && !entityDef.IsImmune()) effects.Add(CommonWords.GLOBAL_IMMUNE);
            if (entity.IsDormant() && !entityDef.IsDormant()) effects.Add(CommonWords.GLOBAL_DORMANT);
            if (entity.HasReborn() && !entityDef.HasReborn()) effects.Add(CommonWords.GLOBAL_REBORN);
            if (entity.HasResilient() && !entityDef.HasResilient()) effects.Add(CommonWords.GLOBAL_RESILIENT);
            if (entity.HasWindfury() && !entityDef.HasWindfury()) effects.Add(CommonWords.GLOBAL_WINDFURY);
            if (entity.IsVenomous() && !entityDef.IsVenomous()) effects.Add(CommonWords.GLOBAL_VENOMOUS);

            if (effects.Count == 0)
            {
                return "";
            }

            return SpokenText.HumanizeList(effects);
        }

        protected List<string> GetLinesForHeroPower()
        {
            var lines = new List<string>();
            lines.AddRange(GetHeader());
            var power = m_card.GetEntity();
            if (power.GetZone() == TAG_ZONE.PLAY && power.IsDisabledHeroPower())
            {
                lines[0] = Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_POWER_DISABLED", "{0}, disabled", lines[0]);
            }
            else if (power.GetZone() == TAG_ZONE.PLAY && power.IsExhausted())
            {
                lines[0] = MatchCues.PowerUsed(lines[0]);
            }

            if (!CardWords.IsCostHidden(m_card))
            {
                lines.Add(CardWords.GetCost(m_card));
            }

            CardWords.AddLineIfExists(GetDescription(), lines);

            // While Hamuul's effect is on, the game shows on the hero power how many spells are left until the next
            // Nature Imbue (HamuulImbueCounter)
            var controller = m_card.GetEntity().GetController();
            if (controller != null && controller.HasTag(GAME_TAG.HAMUUL_ACTIVE))
            {
                lines.Add(GameStrings.Format("GAMEPLAY_HERO_POWER_NATURE_IMBUE", controller.GetTag(GAME_TAG.IMBUE_SUB_COUNTER).ToString()).Replace("\n", " "));
            }

            return lines;
        }

        protected virtual string GetDescription()
        {
            Entity entity = m_card.GetEntity();

            if (CardWords.IsSilencedMinion(entity))
            {
                return CommonWords.GLOBAL_SILENCE;
            }
            if (TeammateBoard.IsDeity(m_card))
            {
                return TeammateBoard.DeityText(entity);
            }

            return entity.GetCardTextBuilder().BuildCardTextInHand(entity);
        }

        protected List<string> GetLinesForOpponentSecret()
        {
            var lines = new List<string>();
            lines.AddRange(GetHeader());
            return lines;
        }

        protected string GetResources()
        {
            if (!m_card.GetEntity().IsLaunchpad() && (m_card.GetEntity().IsDormant() || m_card.GetEntity().HasTag(GAME_TAG.DORMANT_VISUAL)))
            {
                return "";
            }
            else if (m_card.GetEntity().GetTag(GAME_TAG.HIDE_STATS) == 1 && !m_card.GetEntity().IsStarship())
            {
                // e.g. Divine Bell in BoH Garrosh 7
                return "";
            }
            else if (m_card.GetEntity().IsMinion())
            {
                var atk = m_card.GetEntity().GetATK();
                var hp = m_card.GetEntity().GetCurrentHealth();
                return Words.Format(WordKey.READ_CARD_ATK_HEALTH, atk, hp);
            }
            else if (m_card.GetEntity().IsWeapon())
            {
                var atk = m_card.GetEntity().GetATK();
                var durability = m_card.GetEntity().GetCurrentHealth();
                return Words.Format(WordKey.READ_CARD_ATK_DURABILITY, atk, durability);
            }
            else if (m_card.GetEntity().IsLocation())
            {
                // This is internally tracked as health, but most game literature refers to it as durability so we do
                // too
                return Words.Format(WordKey.READ_CARD_DURABILITY, m_card.GetEntity().GetCurrentHealth());
            }
            else if (m_card.GetEntity().IsHero())
            {
                var atk = m_card.GetEntity().GetATK();
                var hp = m_card.GetEntity().GetCurrentHealth();
                var armor = m_card.GetEntity().GetArmor();

                var atkHidden = CardWords.IsAttackHidden(m_card);
                var hpHidden = CardWords.IsHealthHidden(m_card);
                var armorHidden = CardWords.IsArmorHidden(m_card);

                var showAtk = !atkHidden && atk > 0;
                var showHp = !hpHidden;
                var showArmor = !armorHidden && armor > 0;

                var stats = new List<string>();

                if (showAtk)
                {
                    stats.Add(Words.Format(WordKey.READ_HERO_CARD_ATK, atk));
                }
                if (showArmor)
                {
                    stats.Add(Words.Format(WordKey.READ_HERO_CARD_ARMOR, armor));
                }
                if (showHp)
                {
                    stats.Add(Words.Format(WordKey.READ_HERO_CARD_HEALTH, hp));
                }

                return SpokenText.HumanizeList(stats);
            }
            else
            {
                return "";
            }
        }

        protected string GetCardType()
        {
            return CardWords.GetType(m_card.GetEntity().GetCardType());
        }

        protected string GetRace()
        {
            // (Spell schools too)
            return m_card.GetEntity().GetEntityDef().GetRaceText();
        }

        protected string GetFaction()
        {
            return CardWords.GetFaction(m_card.GetEntity().GetEntityDef());
        }

        protected List<string> GetLinesForQuest()
        {
            var lines = new List<string>();
            lines.AddRange(GetHeader());

            CardWords.AddLineIfExists(GetDescription(), lines);
            CardWords.AddLineIfExists(GetQuestProgress(), lines);
            lines.AddRange(GetQuestReward());

            return lines;
        }

        // A Puzzle Lab puzzle (in the secret zone, like a quest): its name, goal and progress, as it's shown on it (the
        // progress in a quest's words: the game's "3/8" would be read "3 8")
        protected List<string> GetLinesForPuzzle()
        {
            var entity = m_card.GetEntity();
            var lines = new List<string>();
            lines.AddRange(GetHeader());
            CardWords.AddLineIfExists(GetDescription(), lines);
            int total = entity.GetTag(GAME_TAG.PUZZLE_PROGRESS_TOTAL);
            if (total > 0)
            {
                lines.Add(Words.Format(WordKey.TOAST_QUEST_PROGRESS_TOAST_PROGRESS, entity.GetTag(GAME_TAG.PUZZLE_PROGRESS), total));
            }
            return lines;
        }

        protected string GetQuestProgress()
        {
            return CardWords.GetQuestProgressLine(m_card.GetEntity());
        }

        protected List<string> GetQuestReward()
        {
            var rewardCardId = CardWords.GetRewardCardIDFromQuestCardID(m_card.GetEntity());

            if (rewardCardId == null)
            {
                return new List<string>();
            }

            return CardWords.GetQuestRewardCardLines(m_card.GetEntity(), rewardCardId);
        }

        #endregion
    }
}
