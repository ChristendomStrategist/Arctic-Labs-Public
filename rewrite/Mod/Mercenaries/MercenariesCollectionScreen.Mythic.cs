using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using HearthstoneAccess.Core;
using PegasusLettuce;
using UnityEngine;
using Kind = MERCENARY_MYTHIC_UPGRADE_TYPE;
using Extras = CollectionUtils.MercenaryDataPopluateExtra;

namespace HearthstoneAccess
{
    partial class MercenariesCollectionScreen
    {
        // Build the same views the Tavern uses. The loadout affects abilities as well as
        // the mercenary's stats, so a bare entity definition is only the fallback.
        private static LettuceMercenaryDataModel LoadoutView(LettuceMercenary merc, bool mythic)
        {
            if (mythic && !HasMythic(merc)) return null;
            if (GameDbf.LettuceMercenary?.GetRecord(merc.ID) == null || merc.GetEquippedArtVariation() == null) return null;
            try
            {
                var view = new LettuceMercenaryDataModel();
                var extras = Extras.Abilities | Extras.UpdateValuesWithSlottedEquipment;
                if (mythic) extras |= Extras.MythicAll;
                CollectionUtils.PopulateMercenaryDataModel(view, merc, extras);
                return view;
            }
            catch (Exception error)
            {
                // A missing table during a patch must not leave the entire detail menu empty.
                ModLog.Detail($"Mercenary {merc.ID} view unavailable: {error.Message}");
                return null;
            }
        }

        private static LettuceAbilityDataModel AbilityView(LettuceMercenaryDataModel view, LettuceAbility ability, bool equipment) =>
            (equipment ? view?.EquipmentList : view?.AbilityList)?.FirstOrDefault(entry => entry.AbilityId == ability.ID);

        private static EntityDef TierCard(LettuceAbilityDataModel ability, int tier)
        {
            var tiers = ability?.AbilityTiers;
            return tiers != null && tier > 0 && tier <= tiers.Count
                ? MercenariesWords.DisplayedCard(tiers[tier - 1].AbilityTierCard) : null;
        }

        private static string Effect(EntityDef card)
        {
            if (card == null) return "";
            var parts = new List<string>();
            if (card.IsLettuceAbility() && MercenariesWords.HasSpeed(card))
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SPEED", "Speed {0}", card.GetCost()));
            CardWords.AddLineIfExists(MercenariesWords.NumbersOfItsMinion(card), parts);
            CardWords.AddLineIfExists(card.GetCardTextInHand(), parts);
            var cooldown = card.GetTag(GAME_TAG.LETTUCE_COOLDOWN_CONFIG);
            if (cooldown > 0) parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COOLDOWN", "Cooldown {0} |4(turn,turns)", cooldown));
            return SpokenText.CombineLines(parts);
        }

        private static bool HasMythic(LettuceMercenary merc)
        {
            if (!merc.IsMythicUpgradable()) return false;
            var settings = NetCache.Get()?.GetNetObject<NetCache.NetCacheFeatures>();
            if (settings?.Games?.MercenariesMythic != true || settings.Mercenaries == null) return false;
            // During loading, the scale and the server's treasure map can be absent.
            var prices = settings.Mercenaries;
            return NetCache.Get().GetNetObject<NetCache.NetCacheMercenariesMythicTreasureInfo>()?.MythicTreasureScalarMap != null &&
                GameDbf.FormulaChangePoint != null && GameDbf.Formula?.GetRecord(prices.MythicAbilityRenownScaleAssetId) != null &&
                GameDbf.Formula.GetRecord(prices.MythicEquipmentRenownScaleAssetId) != null &&
                GameDbf.Formula.GetRecord(prices.MythicTreasureRenownScaleAssetId) != null;
        }

        private static string MythicLevel(int level) => Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MYTHIC_LEVEL", "Renown level {0}", level);

        private static string RenownCost(Kind type, int level)
        {
            int cost = LettuceMercenary.GetRenownCostOfMythicUpgrade(type, level, 1);
            return cost > 0 && cost < int.MaxValue ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MYTHIC_PRICE", "Next level costs {0} renown", cost) : null;
        }

        private void AddMythicTreasures(LettuceMercenary merc, LettuceMercenaryDataModel mythic)
        {
            if (mythic?.MythicTreasureList == null) return;
            foreach (var item in mythic.MythicTreasureList)
            {
                int id = item.TreasureId;
                var lines = MercenariesWords.GetLinesForCardDataModel(item.MyticTreasure);
                if (lines.Count == 0) continue;
                lines[0] = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MYTHIC_TREASURE", "Treasure, {0}, {1}", lines[0], MythicLevel(item.TreasureScalar));
                CardWords.AddLineIfExists(RenownCost(Kind.TREASURE, item.TreasureScalar), lines);
                m_menu.AddOption(lines, () => UpgradeWithRenown(merc, Kind.TREASURE, id));
            }
        }

        private static int? CurrentLevel(LettuceMercenary merc, Kind type, int id)
        {
            if (!HasMythic(merc)) return null;
            if (type == Kind.TREASURE)
            {
                var cache = NetCache.Get().GetNetObject<NetCache.NetCacheMercenariesMythicTreasureInfo>();
                if (cache == null || !GameDbf.GetIndex().GetMercenaryTreasureByMercenaryID(merc.ID).Any(entry => entry.TreasureId == id)) return null;
                return cache.MythicTreasureScalarMap.TryGetValue(id, out var scalar) ? scalar.Scalar : 0;
            }
            bool equipment = type == Kind.EQUIPMENT;
            var ability = equipment ? merc.GetLettuceEquipment(id) : merc.GetLettuceAbility(id);
            if (ability == null || ability.m_tier != ability.GetMaxTier() || (equipment && !ability.Owned)) return null;
            var tags = equipment ? GameDbf.LettuceEquipment.GetRecord(id)?.ScalingTags?.Count : GameDbf.LettuceAbility.GetRecord(id)?.ScalingTags?.Count;
            return tags > 0 ? ability.m_mythicModifier : (int?)null;
        }

        // A confirmation belongs to one specific price and starting level on this item.
        // Get a fresh quote on each Enter. Never queue a second request while the first is in flight.
        private (int Merc, Kind Type, int Id, int Level, int Cost)? m_renownQuote;
        private (LettuceMercenary Merc, Kind Type, int Id, int Level, float Sent)? m_renownRequest;

        private void UpgradeWithRenown(LettuceMercenary merc, Kind type, int id)
        {
            var pending = m_renownQuote;
            ClearConfirmations();
            if (m_upgradeSent != null || m_renownRequest.HasValue)
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            var current = CurrentLevel(merc, type, id);
            if (!current.HasValue)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_FULLY_UPGRADED", "Fully upgraded"));
                return;
            }
            int level = current.Value;
            var source = type == Kind.TREASURE ? CollectionUtils.CreateTreasureCardDataModel(id, 0, level) :
                new CardDataModel { CardId = (type == Kind.ABILITY ? merc.GetLettuceAbility(id) : merc.GetLettuceEquipment(id)).GetCardId() };
            var display = new MercenaryMythicUpgradeDisplayDataModel
            {
                CurrentCard = source, UpgradeType = type, UpgradeId = id, CurrentMythicLevel = level
            };
            var stats = new LettuceMercenaryDataModel { MythicModifier = merc.GetMythicModifier() };
            CollectionUtils.PopulateMercenaryMythicUpgradeDisplay(display, stats, merc);
            var next = display.UpgradeChoices?.FirstOrDefault(choice => choice.LevelCount == 1);
            if (next == null || next.Cost <= 0 || next.Cost == int.MaxValue || next.UpgradeCard == null)
            {
                Ui.Output(this, UpgradeFailed());
                return;
            }
            if (display.CurrentRenown < next.Cost)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MYTHIC_BALANCE", "Needs {0} renown, you have {1}", next.Cost, display.CurrentRenown));
                return;
            }
            var quote = (merc.ID, type, id, level, next.Cost);
            if (!pending.HasValue || !pending.Value.Equals(quote))
            {
                var card = MercenariesWords.DisplayedCard(next.UpgradeCard);
                if (card == null) { Ui.Output(this, UpgradeFailed()); return; }
                var question = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MYTHIC_BUY", "Upgrade {0} to renown level {1} for {2} renown? You have {3}", card.GetName(), level + 1, next.Cost, display.CurrentRenown);
                var lines = new List<string> { question };
                CardWords.AddLineIfExists(Effect(card), lines);
                CardWords.AddLineIfExists(display.MercUpgradeText, lines);
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MYTHIC_CONFIRM", "Press Enter again to confirm"));
                Ui.Output(this, SpokenText.CombineLines(lines));
                m_renownQuote = quote;
                return;
            }

            var network = Network.Get();
            switch (type)
            {
                case Kind.ABILITY:
                    network.MercenariesMythicUpgradeAbilityRequest(new MercenariesMythicUpgradeAbilityRequest
                    { AbilityId = id, MercenaryId = merc.ID, PurchaseCount = 1, StartingModifier = (uint)level });
                    break;
                case Kind.EQUIPMENT:
                    network.MercenariesMythicUpgradeEquipmentRequest(new MercenariesMythicUpgradeEquipmentRequest
                    { EquipmentId = id, MercenaryId = merc.ID, PurchaseCount = 1, StartingModifier = (uint)level });
                    break;
                case Kind.TREASURE:
                    network.MercenariesMythicTreasureScalarPurchaseRequest(new MercenariesMythicTreasureScalarPurchaseRequest
                    { PurchaseCount = 1, TreasureScalar = new MercenaryMythicTreasureScalar { TreasureId = id, Scalar = (uint)level } });
                    break;
                default: return;
            }
            m_renownRequest = (merc, type, id, level, Time.realtimeSinceStartup);
            Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_UPGRADING", "Upgrading"));
        }

        private static string UpgradeFailed() => Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_UPGRADE_FAILED", "The upgrade was not confirmed");

        private void CheckRenown()
        {
            if (m_renownRequest is not { } request) return;
            var level = CurrentLevel(request.Merc, request.Type, request.Id);
            if (level > request.Level)
            {
                m_renownRequest = null;
                Ui.Output(this, MythicLevel(level.Value));
                m_signature = null;
            }
            else if (Time.realtimeSinceStartup - request.Sent > 15f)
            {
                m_renownRequest = null;
                Ui.Output(this, UpgradeFailed());
            }
        }
    }
}
