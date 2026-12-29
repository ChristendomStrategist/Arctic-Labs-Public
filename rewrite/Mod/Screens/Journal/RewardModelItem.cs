using Assets;
using Hearthstone.DataModels;
using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A reward as the rewards track, achievements and the shop give it (RewardItemDataModel)
    internal class RewardModelItem : UiItem
    {
        private readonly RewardItemDataModel m_reward;
        private readonly bool m_includeRewardType; // not where it's said already: choosing a hero skin, for example
        private readonly bool m_named;
        private readonly string m_description;

        private List<string> m_cachedLines;

        internal RewardModelItem(IUiComponent parent, RewardItemDataModel reward, bool includeRewardType = true) : base(parent)
        {
            m_reward = reward;
            m_includeRewardType = includeRewardType;
        }

        // Named: its first line says which one it is too ("1 card back: ..."), for lists where that line is all that's
        // heard on the way. The description, when the game has one for this reward alone, is for the kinds of reward
        // the mod has no words for.
        internal static RewardModelItem Named(IUiComponent parent, RewardItemDataModel reward, string description = null) => new RewardModelItem(parent, reward, description);

        // What a list of rewards holds, in one line, or null
        internal static string Names(IUiComponent parent, RewardListDataModel rewards)
        {
            var names = rewards?.Items?.Where(item => item != null).Select(item => Named(parent, item).GetLines()[0]).ToList();
            return names?.Count > 0 ? SpokenText.HumanizeList(names) : string.IsNullOrEmpty(rewards?.Description) ? null : rewards.Description;
        }

        private RewardModelItem(IUiComponent parent, RewardItemDataModel reward, string description) : this(parent, reward)
        {
            m_named = true;
            m_description = description;
        }

        internal override List<string> GetLines()
        {
            if (m_cachedLines == null)
            {
                m_cachedLines = GetLinesImpl();
                if (m_cachedLines.Count == 0 || string.IsNullOrEmpty(m_cachedLines[0]))
                {
                    m_cachedLines.Insert(0, Words.Get(WordKey.UI_REWARD_TYPE_UNKNOWN));
                }
                if (m_named)
                {
                    NameInFirstLine(m_cachedLines);
                }
            }

            return m_cachedLines;
        }

        private void NameInFirstLine(List<string> lines)
        {
            string name = CosmeticName();
            if (name == null && lines.Count > 1)
            {
                // The kind of reward comes first, then its name
                name = lines[1];
                lines.RemoveAt(1);
            }
            if (!string.IsNullOrEmpty(name))
            {
                bool ended = SpokenText.SentenceEnds().IndexOf(lines[0][lines[0].Length - 1]) >= 0;
                lines[0] = ended ? $"{lines[0]} {name}" : SpokenText.CombineWordsWithColon(lines[0], name);
            }
        }

        // The names of what's only counted below, as the collection has them
        private string CosmeticName()
        {
            switch (m_reward.ItemType)
            {
                case RewardItemType.CARD_BACK:
                    return MenuData.CardBackName(m_reward.ItemId);
                case RewardItemType.CUSTOM_COIN:
                    return GameDbf.CosmeticCoin.GetRecord(m_reward.ItemId)?.Name;
                case RewardItemType.BATTLEGROUNDS_HERO_SKIN:
                case RewardItemType.BATTLEGROUNDS_GUIDE_SKIN:
                    return m_reward.Card?.Name;
                case RewardItemType.BATTLEGROUNDS_EMOTE:
                    return m_reward.BGEmote?.DisplayName;
                case RewardItemType.BATTLEGROUNDS_FINISHER:
                    return m_reward.BGFinisher?.DetailsDisplayName;
                case RewardItemType.BATTLEGROUNDS_BOARD_SKIN:
                    return m_reward.BGBoardSkin?.DetailsDisplayName;
                default:
                    return null;
            }
        }

        private List<string> GetLinesImpl()
        {
            switch (m_reward.ItemType)
            {
                case RewardItemType.BOOSTER:
                    return GetLinesForCardPackReward();
                case RewardItemType.DUST:
                    return AsList(Words.Format(WordKey.UI_REWARD_N_ARCANE_DUST, m_reward.Quantity));
                case RewardItemType.HERO_SKIN:
                    return GetLinesForHeroSkinReward();
                case RewardItemType.CARD_BACK:
                    return AsList(Words.Format(WordKey.UI_REWARD_N_CARD_BACKS, m_reward.Quantity));
                case RewardItemType.ARENA_TICKET:
                    return AsList(Words.Format(WordKey.UI_REWARD_N_ARENA_TICKETS, m_reward.Quantity));
                case RewardItemType.CN_RUNESTONES:
                    return AsList(Words.Format(WordKey.UI_REWARD_N_RUNESTONES, m_reward.Quantity));
                case RewardItemType.CN_ARCANE_ORBS:
                    return AsList(Words.Format(WordKey.UI_REWARD_N_ARCANE_ORBS, m_reward.Quantity));
                case RewardItemType.ADVENTURE:
                    return AsList(Words.Format(WordKey.UI_REWARD_N_ADVENTURES, m_reward.Quantity));
                case RewardItemType.CARD:
                    return GetLinesForCardReward();
                case RewardItemType.TAVERN_BRAWL_TICKET:
                    return AsList(Words.Format(WordKey.UI_REWARD_N_TAVERN_BRAWL_TICKETS, m_reward.Quantity));
                case RewardItemType.GOLD:
                    return AsList(Words.Format(WordKey.UI_REWARD_N_GOLD, m_reward.Quantity));
                case RewardItemType.CUSTOM_COIN:
                    return AsList(Words.Format(WordKey.UI_REWARD_N_CUSTOM_COINS, m_reward.Quantity));
                case RewardItemType.REWARD_TRACK_XP_BOOST:
                    return AsList(Words.Format(WordKey.UI_REWARD_XP_BOOST, m_reward.Quantity));
                case RewardItemType.MINI_SET:
                    return AsList(Words.Format(WordKey.UI_REWARD_N_MINI_SETS, m_reward.Quantity));
                case RewardItemType.BATTLEGROUNDS_HERO_SKIN:
                    return AsList(Words.Format(WordKey.UI_REWARD_N_BATTLEGROUNDS_HERO_SKINS, m_reward.Quantity));
                case RewardItemType.BATTLEGROUNDS_EMOTE:
                    return AsList(Words.Format(WordKey.UI_REWARD_N_BATTLEGROUNDS_EMOTES, m_reward.Quantity));
                case RewardItemType.BATTLEGROUNDS_GUIDE_SKIN:
                    return AsList(Words.Format(WordKey.UI_REWARD_N_BATTLEGROUNDS_GUIDE_SKINS, m_reward.Quantity));
                case RewardItemType.BATTLEGROUNDS_FINISHER:
                    return AsList(Words.Format(WordKey.UI_REWARD_N_BATTLEGROUNDS_STRIKES, m_reward.Quantity));
                case RewardItemType.DECK:
                    return GetLinesForDeckReward();
                case RewardItemType.GAME_MODE:
                    return GetLinesForGameModeReward();
                case RewardItemType.LOANER_DECKS:
                    return AsList(Words.Get(WordKey.UI_REWARD_LOANER_DECKS));
                case RewardItemType.BATTLEGROUNDS_TOKEN:
                    return AsList(Words.Format(WordKey.UI_REWARD_N_BATTLEGROUNDS_TOKENS, m_reward.Quantity));
                // Mercenaries
                case RewardItemType.MERCENARY_COIN:
                    {
                        var coin = m_reward.MercenaryCoin;
                        int amount = coin?.Quantity > 0 ? coin.Quantity : m_reward.Quantity;
                        string who = coin == null || coin.IsRandom || string.IsNullOrEmpty(coin.MercenaryName) ? Text.Get("ACCESSIBILITY_REWRITE_REWARD_RANDOM_MERCENARY", "random mercenary") : coin.MercenaryName;
                        return AsList(MercenariesWords.Coins(amount, who));
                    }
                case RewardItemType.MERCENARY when m_reward.Mercenary?.ExperienceFinal > m_reward.Mercenary?.ExperienceInitial:
                    // Experience for a mercenary, from a run's chest: the game shows it on the mercenary's card
                    return AsList(MercenariesWords.ExperienceGained(m_reward.Mercenary.MercenaryName, m_reward.Mercenary.ExperienceFinal - m_reward.Mercenary.ExperienceInitial,
                        m_reward.Mercenary.ExperienceInitial, m_reward.Mercenary.ExperienceFinal));
                case RewardItemType.MERCENARY:
                    return AsList(m_reward.Mercenary?.MercenaryName is string name && name.Length > 0 ? Text.Get("ACCESSIBILITY_REWRITE_REWARD_MERCENARY", "Mercenary: {0}", name) : Text.Get("ACCESSIBILITY_REWRITE_REWARD_A_MERCENARY", "A mercenary"));
                case RewardItemType.MERCENARY_RANDOM_MERCENARY:
                    return AsList(m_reward.Quantity > 1 ? Text.Get("ACCESSIBILITY_REWRITE_REWARD_RANDOM_MERCENARIES", "{0} random mercenaries", m_reward.Quantity) : Text.Get("ACCESSIBILITY_REWRITE_REWARD_A_RANDOM_MERCENARY", "A random mercenary"));
                case RewardItemType.MERCENARY_XP:
                    return AsList(Text.Get("ACCESSIBILITY_REWRITE_REWARD_MERCENARY_EXPERIENCE", "{0} experience", m_reward.Quantity));
                case RewardItemType.MERCENARY_EQUIPMENT:
                case RewardItemType.MERCENARY_EQUIPMENT_ICON:
                    return AsList(EquipmentName(m_reward.MercenaryEquip) is string equip && equip.Length > 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EQUIPMENT", "Equipment: {0}", equip) : Text.Get("ACCESSIBILITY_REWRITE_REWARD_EQUIPMENT", "Equipment"));
                case RewardItemType.MERCENARY_BOOSTER:
                    return AsList(Text.Get("ACCESSIBILITY_REWRITE_REWARD_MERCENARIES_PACKS", "{0} Mercenaries |4(pack,packs)", m_reward.Quantity));
                case RewardItemType.MERCENARY_RENOWN:
                    // (how much is in the price: the quantity is 1 for surplus coins traded, and 0 from a run's chest)
                    return AsList(Text.Get("ACCESSIBILITY_REWRITE_REWARD_RENOWN", "{0} renown", m_reward.Currency?.Amount > 0f ? (int)m_reward.Currency.Amount : m_reward.Quantity));
                case RewardItemType.ROW_RUNESTONES:
                    return AsList(Words.Format(WordKey.UI_REWARD_N_RUNESTONES, m_reward.Quantity));
                case RewardItemType.BATTLEGROUNDS_BOARD_SKIN:
                    return AsList(m_reward.Quantity > 1 ? Text.Get("ACCESSIBILITY_REWRITE_REWARD_BOARD_SKINS", "{0} Battlegrounds board skins", m_reward.Quantity) : Text.Get("ACCESSIBILITY_REWRITE_REWARD_A_BOARD_SKIN", "A Battlegrounds board skin"));
                case RewardItemType.REWARD_TRACK_XP:
                    return AsList(Text.Get("ACCESSIBILITY_REWRITE_REWARD_TRACK_EXPERIENCE", "{0} reward track experience", m_reward.Quantity));
                // A pet, and one of its skins: the game's names (RewardUtils.GetName), and its words for a pet reward
                case RewardItemType.PET:
                    return AsList(PetName() is string pet ? GameStrings.Format("GLUE_PET_REWARD_SCROLL_DESCRIPTION", pet) : GameStrings.Get("GLUE_PET_PREVIEW"));
                case RewardItemType.PET_VARIANT:
                    return GetLinesForPetSkinReward();
                // Arena's prizes, the shop's bundles: a card of a rarity, picked at random
                case RewardItemType.RANDOM_CARD:
                    return GetLinesForRandomCardReward();
                // Mercenaries' knockout prizes: a mercenary, or one picked at random
                case RewardItemType.MERCENARY_KNOCKOUT_SPECIFIC:
                    return AsList(m_reward.Mercenary?.MercenaryName is string knockout && knockout.Length > 0 ? Text.Get("ACCESSIBILITY_REWRITE_REWARD_MERCENARY", "Mercenary: {0}", knockout) : Text.Get("ACCESSIBILITY_REWRITE_REWARD_A_MERCENARY", "A mercenary"));
                case RewardItemType.MERCENARY_KNOCKOUT_RANDOM:
                    return AsList(m_reward.Quantity > 1 ? Text.Get("ACCESSIBILITY_REWRITE_REWARD_RANDOM_MERCENARIES", "{0} random mercenaries", m_reward.Quantity) : Text.Get("ACCESSIBILITY_REWRITE_REWARD_A_RANDOM_MERCENARY", "A random mercenary"));
                case RewardItemType.BATTLEGROUNDS_EMOTE_PILE:
                    return AsList(Words.Format(WordKey.UI_REWARD_N_BATTLEGROUNDS_EMOTES, m_reward.BGEmotePile?.Count > 0 ? m_reward.BGEmotePile.Count : m_reward.Quantity));
                case RewardItemType.HERO_CLASS:
                    if (m_reward.HeroClassId > 0)
                    {
                        return AsList(GameStrings.GetClassName((TAG_CLASS)m_reward.HeroClassId));
                    }
                    goto default;
                default:
                    // The game's own text when it has one, else the kind of reward
                    if (!string.IsNullOrEmpty(m_reward.StandaloneDescription))
                    {
                        return AsList(m_reward.StandaloneDescription);
                    }
                    if (!string.IsNullOrEmpty(m_description))
                    {
                        return AsList(m_description);
                    }
                    if (m_reward.ItemType != RewardItemType.UNDEFINED)
                    {
                        string kind = m_reward.ItemType.ToString().Replace('_', ' ').ToLowerInvariant();
                        return AsList(m_reward.Quantity > 1 ? $"{m_reward.Quantity} {kind}" : kind);
                    }
                    return AsList(Words.Get(WordKey.UI_REWARD_TYPE_UNKNOWN));
            }
        }

        // A pet's name: its skin in the reward (a pet's own skin has the pet's name), else the game's data
        private string PetName()
        {
            string name = m_reward.PetSkin?.DisplayName;
            if (string.IsNullOrEmpty(name) && m_reward.ItemId > 0)
            {
                var record = GameDbf.Pet.GetRecord(m_reward.ItemId);
                if (record != null)
                {
                    name = record.Name;
                }
            }
            return string.IsNullOrEmpty(name) ? null : name;
        }

        // A pet's skin, and whose skin it is
        private List<string> GetLinesForPetSkinReward()
        {
            var skin = m_reward.PetSkin;
            if (string.IsNullOrEmpty(skin?.DisplayName))
            {
                return AsList(Text.Get("ACCESSIBILITY_REWRITE_REWARD_A_PET_SKIN", "A pet skin"));
            }
            if (string.IsNullOrEmpty(skin.ParentName) || skin.ParentName == skin.DisplayName)
            {
                return AsList(skin.DisplayName);
            }
            return AsList(Text.Get("ACCESSIBILITY_REWRITE_REWARD_PET_SKIN", "{0}, a skin for {1}", skin.DisplayName, skin.ParentName));
        }

        // So many cards of a rarity, golden or not, picked at random
        private List<string> GetLinesForRandomCardReward()
        {
            var random = m_reward.RandomCard;
            int count = random?.Count > 0 ? random.Count : System.Math.Max(1, m_reward.Quantity);
            string rarity = random == null || random.Rarity == TAG_RARITY.INVALID ? null : GameStrings.GetRarityText(random.Rarity);
            string cards = string.IsNullOrEmpty(rarity)
                ? Text.Get("ACCESSIBILITY_REWRITE_REWARD_RANDOM_CARDS", "{0} random |4(card,cards)", count)
                : Text.Get("ACCESSIBILITY_REWRITE_REWARD_RANDOM_RARITY_CARDS", "{0} random {1} |4(card,cards)", count, rarity);
            return AsList(CardWords.GetNameWithPremium(cards, random?.Premium ?? TAG_PREMIUM.NORMAL));
        }

        private List<string> GetLinesForHeroSkinReward()
        {
            var ret = new List<string>();

            if (m_includeRewardType)
            {
                ret.Add(Words.Format(WordKey.UI_REWARD_N_HERO_SKINS, m_reward.Quantity));
            }

            string skinName;
            string className;

            if (m_reward.Card != null)
            {
                EntityDef entityDef = DefLoader.Get().GetEntityDef(m_reward.Card.CardId);
                skinName = entityDef?.GetName();
                className = GameStrings.GetClassName((TAG_CLASS)(entityDef?.GetTag(GAME_TAG.CLASS) ?? 0));
            }
            else
            {
                var record = GameDbf.RewardItem.GetRecord(m_reward.AssetId);
                if (record?.CardRecord == null)
                {
                    return ret;
                }
                skinName = record.CardRecord.Name?.GetString();
                className = GameStrings.GetClassName(GameUtils.GetTagClassFromCardDbId(record.Card));
            }

            if ((skinName?.Length ?? 0) > 0)
            {
                ret.Add(skinName);
            }

            if ((className?.Length ?? 0) > 0)
            {
                ret.Add(className);
            }

            return ret;
        }

        private List<string> GetLinesForCardPackReward()
        {
            var ret = new List<string>();

            ret.Add(Words.Format(WordKey.UI_REWARD_N_CARD_PACKS, m_reward.Quantity));

            if (m_reward.Booster != null)
            {
                CardWords.AddLineIfExists(CardWords.GetCardPackName((int)m_reward.Booster.Type), ret);
            }

            return ret;
        }

        private List<string> GetLinesForCardReward()
        {
            var ret = new List<string>();

            ret.Add(Words.Format(WordKey.UI_REWARD_CARD, m_reward.Quantity));

            var card = m_reward.Card == null ? null : CardVariants.GetCard(m_reward.Card.CardId, m_reward.Card.Premium);
            if (card == null)
            {
                return ret;
            }
            var item = new CollectionCardItem(m_parent, card, false, true);

            ret.AddRange(item.GetLines());

            return ret;
        }

        private List<string> GetLinesForDeckReward()
        {
            var ret = new List<string>();
            if (m_includeRewardType)
            {
                ret.Add(Words.Get(WordKey.UI_REWARD_DECK));
            }
            var record = GameDbf.DeckTemplate.GetRecord(m_reward.DeckTemplateId);
            var deckRecord = record?.DeckRecord;
            if (deckRecord == null)
            {
                return ret;
            }
            CardWords.AddLineIfExists(deckRecord.Name?.GetString(), ret);
            ret.Add(GameStrings.GetClassName((TAG_CLASS)record.ClassId));
            CardWords.AddLineIfExists(deckRecord.Description?.GetString(), ret);
            return ret;
        }

        private List<string> GetLinesForGameModeReward()
        {
            var ret = new List<string>();
            if (m_includeRewardType)
            {
                ret.Add(Words.Format(WordKey.UI_REWARD_GAME_MODE));
            }

            ret.Add(GameStrings.GetGameModeName((RewardItem.UnlockableGameMode)m_reward.GameModeId));
            return ret;
        }

        // The name on the equipment's card. The game's own name for it here is a note for its makers ("LT21 02E3 01 - Blade Catcher 1").
        private static string EquipmentName(LettuceAbilityDataModel equipment)
        {
            if (equipment?.AbilityTiers != null)
            {
                foreach (var tier in equipment.AbilityTiers)
                {
                    if (tier != null && tier.Tier == equipment.CurrentTier && !string.IsNullOrEmpty(tier.AbilityName))
                    {
                        return RewardDataItem.CleanName(tier.AbilityName);
                    }
                }
            }
            return null;
        }

        private List<string> AsList(string str)
        {
            return new List<string> { str };
        }

        internal RewardItemDataModel GetDataModel()
        {
            return m_reward;
        }
    }
}
