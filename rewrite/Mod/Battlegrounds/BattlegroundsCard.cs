using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    class BattlegroundsCard : CardItem
    {
        internal BattlegroundsCard(IUiComponent parent, Card card) : base(parent, card)
        {
        }

        internal override List<string> GetLines()
        {
            if (m_card.GetEntity().IsHero())
            {
                return GetLinesForHero();
            }
            else if (m_card.GetEntity().IsHeroPower())
            {
                return GetLinesForHeroPower();
            }
            else if (m_card.GetEntity().IsQuest())
            {
                return GetLinesForQuest();
            }
            else if (m_card.GetEntity().IsSecret())
            {
                if (m_card.GetEntity().IsControlledByFriendlySidePlayer())
                {
                    return GetLinesForSpell();
                }
                else
                {
                    return GetLinesForOpponentSecret();
                }
            }
            else if (m_card.GetEntity().IsSpell() || m_card.GetEntity().GetCardType() == TAG_CARDTYPE.BATTLEGROUND_SPELL)
            {
                return GetLinesForSpell();
            }
            else if (m_card.GetEntity().IsBattlegroundQuestReward())
            {
                return GetLinesForBattlegroundsQuestReward();
            }
            else if (m_card.GetEntity().IsBattlegroundTrinket())
            {
                return GetLinesForBattlegroundsTrinket();
            }
            else
            {
                return GetLinesForNormalCard();
            }
        }

        private List<string> GetLinesForSpell()
        {
            // A spell, or one of your secrets. One in the secret zone has been played, so its cost isn't said, as in a
            // match (Secret Deity, which Aberrations give, would be "0 gold").

            var lines = new List<string>();
            lines.AddRange(GetHeader());

            if (!CardWords.IsCostHidden(m_card) && m_card.GetEntity().GetZone() != TAG_ZONE.SECRET)
            {
                var cost = CardWords.GetCost(m_card);
                var effects = GetEffects();
                if (effects.Length > 0)
                {
                    cost += $" {effects}";
                }
                lines.Add(cost);
            }

            CardWords.AddLineIfExists(GetDescription(), lines);

            CardWords.AddTypeLines(lines, m_card.GetEntity().GetCardType(), GetRace());
            // (A spell with no tier shows none: not "Tier 0")
            if (m_card.GetEntity().GetTag(GAME_TAG.TECH_LEVEL) > 0)
            {
                lines.Add(GetTier());
            }

            return lines;
        }

        private List<string> GetLinesForNormalCard()
        {
            // (Golden) Tarecgosa -> x atk x health -> description -> Dragon -> Tier 3 -> Minion (handles buddy as well
            // if necessary)

            var zone = m_card.GetEntity().GetZone();
            var isInPlayZone = zone == TAG_ZONE.PLAY;

            var lines = new List<string>();
            lines.AddRange(GetHeaderWithRarity());
            if (BoardMarks.IsMarked(m_card.GetEntity()))
            {
                lines[0] = Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_MARKED", "{0}, marked", lines[0]);
            }

            if (m_card.GetEntity().GetAlternateCost() == TAG_CARD_ALTERNATE_COST.ALT_TAVERN_COIN)
            {
                CardWords.AddLineIfExists(CardWords.GetCost(m_card), lines);
            }
            // One that a card made cheaper (minions are 3 gold otherwise, and don't say so)
            CardWords.AddLineIfExists(TavernPrices.LineFor(m_card.GetEntity()), lines);

            var resources = GetResources();
            if (resources.Length > 0)
            {
                if (isInPlayZone)
                {
                    var effects = GetEffects();
                    if (effects.Length > 0)
                    {
                        resources = $"{resources} {effects}";
                    }
                }

                lines.Add(resources);
            }
            else if (isInPlayZone)
            {
                CardWords.AddLineIfExists(GetEffects(), lines);
            }

            CardWords.AddLineIfExists(GetDescription(), lines);

            CardWords.AddLineIfExists(GetDarkGift(), lines);

            CardWords.AddLineIfExists(GetRace(), lines); // Handles spell school as well

            lines.Add(GetTier());

            CardWords.AddLineIfExists(GetCardType(), lines);

            return lines;
        }

        private List<string> GetLinesForHero()
        {
            if (IsControlledByTavernBob())
            {
                return GetLinesForTavernBob();
            }

            return GetLinesForHeroInPlayZone();
        }

        private List<string> GetLinesForHeroInPlayZone()
        {
            if (m_card.GetEntity().IsControlledByFriendlySidePlayer())
            {
                return GetLinesForPlayerHero();
            }
            else
            {
                return GetLinesForOpponentHero();
            }
        }

        private List<string> GetLinesForOpponentHero()
        {
            // Opponent's Hero -> AFK -> Tier 3 -> x health -> <player name>
            var lines = new List<string>();
            lines.AddRange(GetHeader());

            lines.Add(m_card.GetEntity().GetEntityDef().GetName());

            lines.Add(FormatTier(m_card.GetEntity().GetTag(GAME_TAG.PLAYER_TECH_LEVEL)));

            var resources = GetResources();
            if (resources.Length > 0)
            {
                var effects = GetEffects();
                if (effects.Length > 0)
                {
                    resources = $"{resources} {effects}";
                }

                lines.Add(resources);
            }
            else
            {
                CardWords.AddLineIfExists(GetEffects(), lines);
            }

            if (GameUi.IsInPvPGame())
            {
                lines.Add(BannerName(Player.Side.OPPOSING));
            }

            return lines;
        }

        // Teammate cards have our controller. The board's name banner uses the
        // actual player in combat. On a shop visit to the other board, use their ID.
        private string BannerName(Player.Side side)
        {
            var state = GameState.Get();
            var game = state.GetGameEntity();
            int partner = side == Player.Side.FRIENDLY && TeammateBoard.IsShown
                ? state.GetFriendlySidePlayer().GetTag(GAME_TAG.BACON_DUO_TEAMMATE_PLAYER_ID) : 0;
            var name = partner > 0 ? game.GetBestNameForPlayer(partner) : game.GetNameBannerOverride(side);
            return string.IsNullOrEmpty(name) ? MatchGame.BannerName(m_card.GetController()) : name;
        }

        private List<string> GetLinesForPlayerHero()
        {
            // Your Hero -> Tier 3 -> x health -> AFK -> <player name>
            var lines = new List<string>();
            lines.AddRange(GetHeader());

            lines.Add(GetControllerTier());

            var resources = GetResources();
            if (resources.Length > 0)
            {
                var effects = GetEffects();
                if (effects.Length > 0)
                {
                    resources = $"{resources} {effects}";
                }

                lines.Add(resources);
            }
            else
            {
                CardWords.AddLineIfExists(GetEffects(), lines);
            }

            lines.Add(m_card.GetEntity().GetEntityDef().GetName());

            if (GameUi.IsInPvPGame())
            {
                lines.Add(BannerName(Player.Side.FRIENDLY));
            }

            return lines;
        }

        private List<string> GetLinesForTavernBob()
        {
            var lines = new List<string>();

            lines.Add(GetFriendlySidePlayerTier());

            lines.Add(m_card.GetEntity().GetEntityDef().GetName());

            return lines;
        }

        private string GetControllerTier()
        {
            // (As far as the game's entity says, your teammate's hero on their board is controlled by you)
            if (TeammateBoard.IsOnIt(m_card.GetActor()))
            {
                return FormatTier(TeammateBoard.TavernTier);
            }
            return GetPlayerTier(m_card.GetController());
        }

        private string GetFriendlySidePlayerTier()
        {
            if (TeammateBoard.IsShown)
            {
                return FormatTier(TeammateBoard.TavernTier);
            }
            return GetPlayerTier(GameState.Get().GetFriendlySidePlayer());
        }

        private string GetPlayerTier(Player player)
        {
            return FormatTier(player.GetTag(GAME_TAG.PLAYER_TECH_LEVEL));
        }

        private string GetTier()
        {
            return FormatTier(m_card.GetEntity().GetTag(GAME_TAG.TECH_LEVEL));
        }

        private string FormatTier(int tier)
        {
            return Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_TIER, tier);
        }

        private bool IsControlledByTavernBob()
        {
            return BattlegroundsGame.IsShopPhase() && !m_card.GetEntity().IsControlledByFriendlySidePlayer();
        }

        private List<string> GetHeaderWithRarity()
        {
            if (!m_card.GetEntity().IsMinion())
            {
                return GetHeader();
            }

            var ret = new List<string>();

            ret.Add(CardWords.GetInGameCardNameWithPremium(m_card));

            AddTrailingHeader(ret);

            return ret;
        }

        // Used for quickly describing the opponent's board when combat phase starts
        public string GetMinionSummary()
        {
            var name = CardWords.GetInGameCardNameWithPremium(m_card);

            var effects = GetEffectsNotInEntityDef();
            var resources = GetResources();

            return $"{name} {resources} {effects}";
        }

        protected List<string> GetLinesForBattlegroundsQuestReward()
        {
            var lines = new List<string>();
            var reward = m_card.GetEntity();
            var name = reward.GetEntityDef().GetName();
            // Only a live reward in play has been granted. Offers and related cards
            // still use their plain names. Pending rewards are read from hero tags.
            lines.Add(reward.GetZone() == TAG_ZONE.PLAY
                ? SpokenText.CombineSentences(name, PlayerPowers.RewardStatus(true)) : name);

            CardWords.AddLineIfExists(GetDescription(), lines);

            return lines;
        }

        private List<string> GetLinesForBattlegroundsTrinket()
        {
            var ret = new List<string>();
            ret.Add(m_card.GetEntity().GetName());
            if (m_card.GetEntity().GetZone() != TAG_ZONE.PLAY)
            {
                CardWords.AddLineIfExists(CardWords.GetCost(m_card), ret);
            }
            ret.Add(GetDescription());
            CardWords.AddLineIfExists(GetRace(), ret); // Handles spell school as well
            return ret;
        }

        private string GetDarkGift()
        {
            var darkEntityId = m_card.GetEntity().GetTag(GAME_TAG.DARK_GIFT_ENTITY);
            if (darkEntityId == 0)
            {
                return null;
            }

            var darkEntity = GameState.Get().GetEntity(darkEntityId);
            if (darkEntity == null)
            {
                return null;
            }

            var text = darkEntity.GetCardTextBuilder().BuildCardTextInHand(darkEntity);
            return SpokenText.CombineWordsWithColon(darkEntity.GetName(), text);
        }
    }
}
