using System.Collections.Generic;
using HearthstoneAccess.Core;
using HearthstoneAccess.Game;

namespace HearthstoneAccess
{
    // A reward, as the game gives it after matches, from chests and for quests (RewardData)
    internal class RewardDataItem : UiItem
    {
        internal RewardData RewardData { get; }

        private List<string> m_cachedLines;

        // The reward on the screen, when it's one shown by itself: what it shows is read for the kinds this has no
        // words for (an adventure's Class Challenges unlocked, the adventure completed, a dungeon run's new deck)
        private readonly Reward m_shown;

        internal RewardDataItem(IUiComponent parent, RewardData rewardData, Reward shown = null) : base(parent)
        {
            RewardData = rewardData;
            m_shown = shown;
        }

        internal override List<string> GetLines()
        {
            if (m_cachedLines == null)
            {
                m_cachedLines = GetLinesImpl();
            }

            return m_cachedLines;
        }

        private List<string> GetLinesImpl()
        {
            switch (RewardData.RewardType)
            {
                case Reward.Type.ARCANE_DUST:
                    return GetLinesForArcaneDustReward();
                case Reward.Type.BOOSTER_PACK:
                    return GetLinesForBoosterPackReward();
                case Reward.Type.GOLD:
                    return GetLinesForGoldReward();
                case Reward.Type.CARD:
                    return GetLinesForCardReward();
                case Reward.Type.CARD_BACK:
                    return GetLinesForCardBackReward();
                case Reward.Type.MOUNT:
                    return GetLinesForMountReward();
                case Reward.Type.ARCANE_ORBS:
                    return GetLinesForArcaneOrbsReward();
                case Reward.Type.MINI_SET:
                    return GetLinesForMiniSetReward();
                case Reward.Type.FORGE_TICKET:
                    return GetLinesForForgeTicketReward();
                case Reward.Type.DECK:
                    return GetLinesForDeckReward();
                case Reward.Type.BATTLEGROUNDS_TOKEN:
                    return GetLinesForBattlegroundsTokenReward();
                // Mercenaries, and the kinds that are reward items
                case Reward.Type.MERCENARY_COIN when RewardData is MercenaryCoinRewardData coin:
                    return AsLines(MercenariesWords.Coins(coin.Quantity, MercenariesWords.NameOf(coin.MercenaryId)));
                case Reward.Type.MERCENARY_EXP:
                    return AsLines(MercenariesWords.ExperienceGained((MercenaryExpRewardData)RewardData));
                case Reward.Type.MERCENARY_ABILITY_UNLOCK:
                    {
                        var unlock = (MercenariesAbilityUnlockRewardData)RewardData;
                        var ability = CollectionManager.Get()?.GetMercenary(unlock.MercenaryId)?.GetLettuceAbility(unlock.AbilityId);
                        return AsLines(ability == null
                            ? Text.Get("ACCESSIBILITY_REWRITE_REWARD_MERCENARY_NEW_ABILITY", "{0}: new ability", MercenariesWords.NameOf(unlock.MercenaryId))
                            : Text.Get("ACCESSIBILITY_REWRITE_REWARD_MERCENARY_NEW_ABILITY_NAMED", "{0}: new ability, {1}", MercenariesWords.NameOf(unlock.MercenaryId), CleanName(ability.GetCardName())));
                    }
                case Reward.Type.MERCENARY_EQUIPMENT:
                    {
                        var equip = (MercenariesEquipmentRewardData)RewardData;
                        var item = CollectionManager.Get()?.GetMercenary(equip.MercenaryId)?.GetLettuceEquipment(equip.EquipmentId);
                        return AsLines(item == null
                            ? Text.Get("ACCESSIBILITY_REWRITE_REWARD_MERCENARY_EQUIPMENT", "{0}: equipment", MercenariesWords.NameOf(equip.MercenaryId))
                            : Text.Get("ACCESSIBILITY_REWRITE_REWARD_MERCENARY_EQUIPMENT_NAMED", "{0}: equipment, {1}", MercenariesWords.NameOf(equip.MercenaryId), CleanName(item.GetCardName())));
                    }
                case Reward.Type.MERCENARY_RENOWN:
                    return AsLines(Text.Get("ACCESSIBILITY_REWRITE_REWARD_RENOWN", "{0} renown", ((MercenaryRenownRewardData)RewardData).Amount));
                case Reward.Type.MERCENARY_KNOCKOUT:
                    {
                        var knockout = (MercenariesKnockoutRewardData)RewardData;
                        var lines = new List<string>();
                        if (knockout.MercenaryDataModel != null) lines.AddRange(new RewardModelItem(m_parent, knockout.MercenaryDataModel).GetLines());
                        if (knockout.KnockoutDataModel != null) lines.AddRange(new RewardModelItem(m_parent, knockout.KnockoutDataModel).GetLines());
                        return lines.Count > 0 ? lines : GetLinesForUnknownReward();
                    }
                case Reward.Type.REWARD_ITEM:
                case Reward.Type.MERCENARY_COIN: // RewardUtils can wrap the same reward in an item model.
                case Reward.Type.MERCENARY_BOOSTER:
                case Reward.Type.MERCENARY_MERCENARY:
                case Reward.Type.MERCENARY_RANDOM_MERCENARY:
                case Reward.Type.BATTLEGROUNDS_GUIDE_SKIN:
                case Reward.Type.BATTLEGROUNDS_HERO_SKIN:
                case Reward.Type.BATTLEGROUNDS_FINISHER:
                case Reward.Type.BATTLEGROUNDS_BOARD_SKIN:
                case Reward.Type.BATTLEGROUNDS_EMOTE:
                case Reward.Type.PET:
                case Reward.Type.PET_VARIANT:
                case Reward.Type.REWARD_LIST:
                    if (RewardData is RewardItemRewardData itemReward && itemReward.DataModel != null)
                    {
                        return new RewardModelItem(m_parent, itemReward.DataModel).GetLines();
                    }
                    return GetLinesForUnknownReward();
                case Reward.Type.CRAFTABLE_CARD:
                case Reward.Type.CLASS_CHALLENGE:
                case Reward.Type.EVENT:
                case Reward.Type.RANDOM_CARD:
                case Reward.Type.BONUS_CHALLENGE:
                case Reward.Type.ADVENTURE_DECK:
                case Reward.Type.ADVENTURE_HERO_POWER:
                default:
                    return GetLinesForUnknownReward();
            }
        }

        private static List<string> AsLines(string line) => new List<string> { line };

        // Ability card names end in their tier ("Crusader's Blow 1")
        internal static string CleanName(string name) => System.Text.RegularExpressions.Regex.Replace(name ?? "", @"\s+\d+$", "");

        private List<string> GetLinesForUnknownReward()
        {
            var ret = m_shown != null ? PopupContent.Texts(m_shown.gameObject) : new List<string>();
            if (ret.Count == 0)
            {
                ret.Add(Words.Get(WordKey.UI_REWARD_TYPE_UNKNOWN));
            }
            return ret;
        }

        private List<string> GetLinesForForgeTicketReward()
        {
            var ret = new List<string>();

            ForgeTicketRewardData reward = (ForgeTicketRewardData)RewardData;

            var numTickets = reward.Quantity;

            ret.Add(Words.Format(WordKey.UI_REWARD_N_TICKETS, numTickets));
            return ret;
        }

        private List<string> GetLinesForMiniSetReward()
        {
            var ret = new List<string>();

            MiniSetRewardData reward = (MiniSetRewardData)RewardData;

            int count = GameUtils.GetCardsFromDeck(GameDbf.MiniSet.GetRecord(reward.MiniSetID)?.DeckRecord)?.Count ?? 0;

            ret.Add(Words.Format(WordKey.UI_REWARD_MINI_SET_WITH_N_CARDS, count));
            return ret;
        }

        private List<string> GetLinesForArcaneOrbsReward()
        {
            var ret = new List<string>();

            SimpleRewardData reward = (SimpleRewardData)RewardData;

            ret.Add(Words.Format(WordKey.UI_REWARD_N_ARCANE_ORBS, reward.Amount));
            return ret;
        }

        private List<string> GetLinesForMountReward()
        {
            var ret = new List<string>();

            ret.Add(Words.Get(WordKey.UI_REWARD_TYPE_ONE_MOUNT));
            return ret;
        }

        private List<string> GetLinesForArcaneDustReward()
        {
            var ret = new List<string>();

            ArcaneDustRewardData reward = (ArcaneDustRewardData)RewardData;

            ret.Add(Words.Format(WordKey.UI_REWARD_N_ARCANE_DUST, reward.Amount));
            return ret;
        }

        private List<string> GetLinesForBoosterPackReward()
        {
            var ret = new List<string>();

            BoosterPackRewardData reward = (BoosterPackRewardData)RewardData;

            var numPacks = reward.Count;

            ret.Add(Words.Format(WordKey.UI_REWARD_N_CARD_PACKS, numPacks));

            CardWords.AddLineIfExists(CardWords.GetCardPackName(reward.Id), ret);

            return ret;
        }

        private List<string> GetLinesForGoldReward()
        {
            var ret = new List<string>();

            GoldRewardData reward = (GoldRewardData)RewardData;

            ret.Add(Words.Format(WordKey.UI_REWARD_N_GOLD, reward.Amount));
            return ret;
        }

        private List<string> GetLinesForCardReward()
        {
            CardRewardData reward = (CardRewardData)RewardData;

            EntityDef entityDef = DefLoader.Get().GetEntityDef(reward.CardID);

            if (entityDef.GetTag(GAME_TAG.BACON_SKIN) == 1)
            {
                // BG Hero skins are marked with RewardType card for some reason (even though a proper RewardType exists
                // for it)
                return GetLinesForUnknownReward();
            }
            else if (entityDef.IsHeroSkin())
            {
                return GetLinesForUnlockedHero(reward);
            }
            else
            {
                var ret = new List<string>();
                var numCards = reward.Count;
                var collectibleCard = CardVariants.GetCard(reward.CardID, reward.Premium);
                var cardClass = GameStrings.GetClassName(entityDef.GetClass());

                if (entityDef.IsCoreCard())
                {
                    ret.Add(Words.Format(WordKey.UI_REWARD_CORE_CARD_FROM_CLASS, numCards, cardClass));
                }
                else
                {
                    ret.Add(Words.Format(WordKey.UI_REWARD_CARD_FROM_CLASS, numCards, cardClass));
                }

                ret.AddRange(new CollectionCardItem(m_parent, collectibleCard, false).GetLines());

                return ret;
            }
        }

        private List<string> GetLinesForUnlockedHero(CardRewardData reward)
        {
            var ret = new List<string>();

            var collectibleCard = CardVariants.GetCard(reward.CardID, TAG_PREMIUM.NORMAL);
            var heroName = collectibleCard.Name;
            var @class = DefLoader.Get().GetEntityDef(reward.CardID).GetClass();
            var className = GameStrings.GetClassName(@class);

            if (reward.Premium == TAG_PREMIUM.GOLDEN)
            {
                ret.Add(Words.Format(WordKey.UI_REWARD_GOLDEN_HERO, heroName));
                ret.Add(Words.Format(WordKey.UI_REWARD_CLASS_HERO, className));
                return ret;
            }
            else if (GameUtils.IsVanillaHero(reward.CardID))
            {
                var numHeroes = GameUtils.DEFAULT_HERO_CLASSES.Length;
                var numUnlockedHeroes = MenuGameExtensions.NumDefaultHeroesUnlocked();
                var record = GameDbf.Class.GetRecord((int)@class);

                ret.Add(Words.Get(WordKey.UI_REWARD_NEW_CLASS_UNLOCKED));
                ret.Add(Words.Format(WordKey.UI_REWARD_CLASS_HERO, className));
                ret.Add(record.PreviewDesc.GetString());
                ret.Add(Words.Format(WordKey.UI_REWARD_NEW_CLASS_STRENGTHS, record.StrengthsDesc.GetString()));
                ret.Add(Words.Format(WordKey.UI_REWARD_NEW_CLASS_WEAKNESSES, record.WeaknessesDesc.GetString()));
                ret.Add(Words.Format(WordKey.UI_REWARD_CLASS_UNLOCK_PROGRESS, numUnlockedHeroes, numHeroes));
                return ret;
            }
            else
            {
                ret.Add(heroName);
                ret.Add(Words.Format(WordKey.UI_REWARD_CLASS_HERO, className));
                return ret;
            }
        }

        private List<string> GetLinesForCardBackReward()
        {
            var ret = new List<string>();

            ret.Add(Words.Get(WordKey.UI_REWARD_TYPE_ONE_CARD_BACK));
            return ret;
        }

        private List<string> GetLinesForDeckReward()
        {
            var ret = new List<string>();
            DeckRewardData reward = (DeckRewardData)RewardData;
            ret.Add(Words.Get(WordKey.UI_REWARD_DECK));
            var record = GameDbf.Deck.GetRecord(reward.DeckId);
            if (record != null)
            {
                ret.Add(record.Name.GetString());
            }
            return ret;
        }

        private List<string> GetLinesForBattlegroundsTokenReward()
        {
            var reward = (BattlegroundsTokenRewardData)RewardData;
            var ret = new List<string>();
            ret.Add(Words.Format(WordKey.UI_REWARD_N_BATTLEGROUNDS_TOKENS, reward.Amount));
            return ret;
        }
    }
}
