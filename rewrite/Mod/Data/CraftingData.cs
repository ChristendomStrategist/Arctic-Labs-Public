namespace HearthstoneAccess
{
    // The card the crafting view shows: what crafting it costs, what disenchanting it gives, and why neither is
    // possible, worked out as the game does (CraftingUI.UpdateCraftingButtonsAndSoulboundText). The create button
    // can buy another copy, replace a normal copy with a golden one, or ask which of the two to do.
    internal sealed class CraftingData
    {
        private string m_cardId;
        private TAG_PREMIUM m_premium;
        private int m_variant;

        // The menu may outlive the card, a refund event or a pending transaction.
        internal bool Matches(CraftingData current)
        {
            return CanCraft && current != null && current.CanCraft
                && m_cardId == current.m_cardId && m_premium == current.m_premium && m_variant == current.m_variant
                && CreateState == current.CreateState && UpgradeCost == current.UpgradeCost && NormalCopies == current.NormalCopies
                && Owned == current.Owned && CraftCost == current.CraftCost && DisenchantGain == current.DisenchantGain;
        }

        // GetCardValue uses the loaded definition, even if the actor still has its own copy.
        internal static bool HasValueDefinition(EntityDef card)
        {
            var id = card.GetCardId();
            if (string.IsNullOrEmpty(id)) return false;
            if (GameUtils.IsClassicCard(card)) id = GameUtils.GetLegacyCounterpartCardId(id);
            return DefLoader.Get()?.GetEntityDef(id) != null;
        }

        // The copies you own, with what's been crafted or disenchanted here and not sent to the server yet
        internal CraftingButton.CraftingState CreateState { get; private set; }
        internal int? UpgradeCost { get; private set; }
        internal int NormalCopies { get; private set; }
        internal string CardName { get; private set; }
        internal int Owned { get; private set; }
        internal int CraftCost { get; private set; }
        internal int DisenchantGain { get; private set; }
        internal bool CanCraft { get; private set; }
        // When it can't be crafted or disenchanted
        internal string ReasonTitle { get; private set; }
        internal string Reason { get; private set; }

        // Null when no card is shown
        internal static CraftingData Current()
        {
            var crafting = CraftingManager.Get();
            if (crafting == null || !crafting.GetShownCardInfo(out var card, out var premium, out var variant) || card == null)
            {
                return null;
            }
            var id = card.GetCardId();
            bool savedZilliax = GameUtils.IsSavedZilliaxVersion(card);
            if (!savedZilliax && !HasValueDefinition(card)) return null;
            int changes = crafting.GetNumClientTransactions(); // crafted: more than 0; disenchanted: less
            var value = savedZilliax ? null : CraftingManager.GetCardValue(id, premium, variant);
            var data = new CraftingData
            {
                m_cardId = id, m_premium = premium, m_variant = variant,
                Owned = savedZilliax ? 0 : crafting.GetNumOwnedIncludePending()
            };
            data.SetReason(card, premium, variant);

            if (value == null || ((premium == TAG_PREMIUM.SIGNATURE || premium == TAG_PREMIUM.DIAMOND) && changes >= 0 && data.Owned <= 0))
            {
                return data;
            }
            if (!CraftingUI.IsCraftingEventForCardActive(id, premium, variant, out bool soon) || !Network.IsLoggedIn())
            {
                if (soon)
                {
                    data.ReasonTitle = GameStrings.Get("GLUE_CRAFTING_EVENT_NOT_ACTIVE_TITLE");
                    data.Reason = GameStrings.Format("GLUE_CRAFTING_EVENT_NOT_ACTIVE_DESCRIPTION", GameStrings.GetCardSetName(card.GetCardSet()));
                }
                return data;
            }
            // Taking back what was just disenchanted or crafted costs, or gives, the same again
            data.CraftCost = changes < 0 ? value.GetSellValue() : value.GetBuyValue();
            data.DisenchantGain = changes > 0 ? value.GetBuyValue() : value.GetSellValue();
            data.CanCraft = FixedRewardsMgr.Get().CanCraftCard(id, premium, variant);
            data.CreateState = crafting.Field<CraftingUI>("m_craftingUI")?.m_buttonCreate?.GetCraftingState() ?? CraftingButton.CraftingState.Disabled;
            if (data.CanCraft && (data.CreateState == CraftingButton.CraftingState.Upgrade ||
                data.CreateState == CraftingButton.CraftingState.CreateUpgrade || data.CreateState == CraftingButton.CraftingState.Disabled)
                && NetCache.Get()?.GetNetObject<NetCache.NetCacheFeatures>()?.EnableUpgradeToGolden == true)
            {
                var result = crafting.CanUpgradeCardToGolden(id, premium, variant, card);
                if ((result == CraftingManager.CanCraftCardResult.CanUpgrade ||
                    (result == CraftingManager.CanCraftCardResult.NotEnoughDust && crafting.HasEnoughCopiesToUpgrade(id, premium, variant))) &&
                    crafting.TryGetCardUpgradeValue(id, variant, out int price) && price > 0)
                {
                    data.UpgradeCost = price;
                    data.NormalCopies = crafting.GetNumOwnedIncludePending(id, TAG_PREMIUM.NORMAL, variant);
                    data.CardName = card.GetName();
                }
            }
            return data;
        }

        private void SetReason(EntityDef card, TAG_PREMIUM premium, int variant)
        {
            var set = card.GetCardSet();
            ReasonTitle = GameStrings.Get("GLUE_CRAFTING_SOULBOUND");
            if (Owned > 0)
            {
                var record = GameDbf.GetIndex().GetCardSet(set);
                Reason = GameStrings.Get(record != null && record.IsFeaturedCardSet ? "GLUE_CRAFTING_SOULBOUND_FEATURED_DESC"
                    : record != null && record.IsCoreCardSet ? "GLUE_CRAFTING_SOULBOUND_CORE_DESC"
                    : Network.IsLoggedIn() ? "GLUE_CRAFTING_SOULBOUND_DESC" : "GLUE_CRAFTING_SOULBOUND_OFFLINE_DESC");
            }
            else if (GameUtils.IsZilliaxModule(card))
            {
                ReasonTitle = GameStrings.Get("GLUE_CRAFTING_ZILLIAX_MODULE");
                Reason = GameStrings.Get("GLUE_CRAFTING_ZILLIAX_MODULE_DESC");
            }
            else if (GameUtils.IsSavedZilliaxVersion(card))
            {
                ReasonTitle = GameStrings.Get("GLUE_CRAFTING_ZILLIAX_VERSION");
                Reason = GameStrings.Get("GLUE_CRAFTING_ZILLIAX_VERSION_DESC");
            }
            else
            {
                ReasonTitle = GameStrings.GetCardSetName(set);
                Reason = !Network.IsLoggedIn() ? GameStrings.Get("GLUE_CRAFTING_SOULBOUND_OFFLINE_DESC")
                    : set == TAG_CARD_SET.CORE_HIDDEN ? GameStrings.Get("GLUE_CRAFTING_SOULBOUND_CORE_ROTATED_DESC")
                    : card.GetHowToEarnVariantText(premium, variant);
            }
        }
    }
}
