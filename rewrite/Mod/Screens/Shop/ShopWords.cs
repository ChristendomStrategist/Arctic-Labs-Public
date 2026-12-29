using System;
using System.Collections.Generic;
using System.Linq;
using Blizzard.T5.Services;
using Hearthstone.DataModels;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The shop's products and prices. Only what you own is offered and spent here (gold, Runestones and Arcane Orbs),
    // never money.
    internal static class ShopWords
    {
        internal static bool IsOwned(CurrencyType currency) => currency == CurrencyType.GOLD || IsRunestones(currency) || currency == CurrencyType.CN_ARCANE_ORBS;

        private static bool IsRunestones(CurrencyType currency) => currency == CurrencyType.ROW_RUNESTONES || currency == CurrencyType.CN_RUNESTONES;

        internal static bool InChina => ShopUtils.GetVirtualCurrencyMode() == VirtualCurrencyMode.China;

        // ---- What can be bought

        internal static bool IsAvailable(ProductDataModel product) => product?.Availability == ProductAvailability.CAN_PURCHASE;

        // Never round a fractional, missing or malformed price into a free offer.
        internal static bool IsWholePrice(PriceDataModel price) => price != null && price.Amount >= 0f
            && price.Amount < int.MaxValue && price.Amount == (int)price.Amount;

        internal static bool HasOwnedPrice(ProductDataModel product) => product?.Prices?.Any(price => IsWholePrice(price) && IsOwned(price.Currency)) == true;

        internal static bool CanBuy(ProductDataModel product) => IsAvailable(product) && HasOwnedPrice(product);

        internal static List<ProductDataModel> VariantsToOffer(ProductDataModel product) =>
            product?.Variants?.Where(v => v != null && (HasOwnedPrice(v) || v.Availability == ProductAvailability.ALREADY_OWNED)).ToList()
                ?? new List<ProductDataModel>();

        // The products that, themselves or in one of their variants, can be paid for with what you own
        internal static List<ShopSlot> SlotsToOffer(IEnumerable<ShopSlot> slots) => slots.Where(slot =>
        {
            var product = slot?.BrowserButtonDataModel?.DisplayProduct;
            return product != null && (HasOwnedPrice(product) || product.Variants?.Any(HasOwnedPrice) == true
                || product.Availability == ProductAvailability.ALREADY_OWNED);
        }).ToList();

        // ---- Buying

        // The price ProductPage.TryBuy(priceOption) will actually charge on this page,
        // found the way TryBuy finds it (the selected variant's own unchanged copy, GetImmutableVariant, at that
        // index). The mod's menus offer prices from the selected variant as it's shown, so a buy goes ahead only when
        // this price is in the same currency, and one bought with what the player owns. Null when it can't be known,
        // which includes a page that buys its own way (a TryBuy of its own: ChainOfferPage charges the offer showing).
        private static PriceDataModel PriceTryBuyCharges(ProductPage page, int priceOption, out int quantity)
        {
            quantity = 1;
            try
            {
                var tryBuy = page == null || priceOption < 0 ? null : Reflect.FindMethod(page.GetType(), "TryBuy", 1);
                var selected = tryBuy?.DeclaringType == typeof(ProductPage) ? page.GetSelectedVariant() : null;
                var original = selected == null ? null : Reflect.Call(page, "GetImmutableVariant", selected) as ProductDataModel;
                if (!IsAvailable(selected) || !IsAvailable(original) || original.PmtId != selected.PmtId) return null;
                if (selected != original)
                {
                    int index = page.Field<ProductDataModel>("m_productImmutable")?.Variants?.IndexOf(original) ?? -1;
                    if (index < 0)
                    {
                        return null;
                    }
                    quantity = page.GetVariantQuantityByIndex(index);
                }
                var prices = original?.Prices;
                return prices != null && priceOption < prices.Count ? prices[priceOption] : null;
            }
            catch (Exception e)
            {
                ModLog.Detail("Finding the price a purchase charges failed: " + e.Message);
                return null;
            }
        }

        // Whether TryBuy(priceOption) would charge in a currency the player owns (the one offered, when given); says
        // why not when it wouldn't
        internal static bool ChargesOwnedCurrency(ProductPage page, int priceOption, CurrencyType? offered, IUiComponent speaker, float? amount = null)
        {
            var charged = PriceTryBuyCharges(page, priceOption, out int quantity);
            if (IsWholePrice(charged) && quantity > 0 && (amount == null || charged.Amount * quantity == amount.Value)
                && (offered == null || charged.Currency == offered.Value) && IsOwned(charged.Currency))
            {
                return true;
            }
            ModLog.Info($"shop: not buying on {page?.GetType().Name}: offered {(offered?.ToString() ?? "any owned currency")} at {priceOption}, the game would charge {(charged != null ? charged.Currency.ToString() : "an unknown price")}");
            SayPriceUnsure(speaker);
            return false;
        }

        // Nothing was bought: what the game would charge isn't what was offered, or can't be read
        internal static void SayPriceUnsure(IUiComponent speaker) =>
            Ui.Output(speaker, Text.Get("ACCESSIBILITY_REWRITE_SHOP_PRICE_UNSURE", "Not bought: Hearthstone Maccess couldn't confirm the price is in gold, Runestones or Arcane Orbs"));

        // ---- Words

        internal static string BuyText(PriceDataModel price)
        {
            int cost = (int)price.Amount;
            return cost == 0 ? Words.Get(WordKey.UI_SHOP_ITEM_GET_FOR_FREE)
                : price.Currency == CurrencyType.GOLD ? Words.Format(WordKey.UI_SHOP_ITEM_BUY_FOR_N_GOLD, cost)
                : IsRunestones(price.Currency) ? Words.Format(WordKey.UI_SHOP_ITEM_BUY_FOR_N_RUNESTONES, cost)
                : price.Currency == CurrencyType.CN_ARCANE_ORBS ? Words.Format(WordKey.UI_SHOP_ITEM_BUY_FOR_N_ARCANE_ORBS, cost)
                : "";
        }

        internal static string NotEnough(CurrencyType currency) =>
            currency == CurrencyType.GOLD ? GameStrings.Get("GAMEPLAY_PlayErrors_REQ_ENOUGH_COIN")
            : currency == CurrencyType.CN_ARCANE_ORBS ? Words.Get(WordKey.UI_SHOP_NOT_ENOUGH_ARCANE_ORBS)
            : Words.Get(WordKey.UI_SHOP_NOT_ENOUGH_RUNESTONES);

        internal static List<string> DescriptionLines(ProductDataModel product)
        {
            var lines = new List<string>();
            CardWords.AddLineIfExists(product.DescriptionHeader, lines);
            lines.AddRange((product.Description ?? "").Split('•').Where(line => line.Length > 0));
            return lines;
        }

        // ---- What you have

        private static long Balance(CurrencyType currency) => ServiceManager.Get<CurrencyManager>().GetBalance(currency);

        internal static long Runestones => Balance(InChina ? CurrencyType.CN_RUNESTONES : CurrencyType.ROW_RUNESTONES);

        internal static void ReadTokens(IUiComponent speaker) => Ui.Output(speaker, Words.Format(WordKey.UI_REWARD_N_BATTLEGROUNDS_TOKENS, Balance(CurrencyType.BG_TOKEN)));

        internal static void ReadTickets(IUiComponent speaker) => Ui.Output(speaker, Words.Format(WordKey.UI_REWARD_N_TICKETS, Balance(CurrencyType.TAVERN_TICKET)));

        internal static void ReadGold(IUiComponent speaker) => Ui.Output(speaker, Words.Format(WordKey.UI_REWARD_N_GOLD, Balance(CurrencyType.GOLD)));

        internal static void ReadRunestones(IUiComponent speaker) => Ui.Output(speaker, Words.Format(WordKey.UI_REWARD_N_RUNESTONES, Runestones));

        internal static void ReadArcaneOrbs(IUiComponent speaker) => Ui.Output(speaker, Words.Format(WordKey.UI_REWARD_N_ARCANE_ORBS, Balance(CurrencyType.CN_ARCANE_ORBS)));

        // After buying something
        internal static void ReadWhatsLeft(IUiComponent speaker)
        {
            Ui.Output(speaker, Words.Format(WordKey.UI_SHOP_PURCHASE_COMPLETE_GOLD_REMAINING, Balance(CurrencyType.GOLD)));
            Ui.Output(speaker, Words.Format(WordKey.UI_SHOP_PURCHASE_COMPLETE_RUNESTONES_REMAINING, Runestones));
            if (InChina)
            {
                Ui.Output(speaker, Words.Format(WordKey.UI_SHOP_PURCHASE_COMPLETE_ARCANE_ORBS_REMAINING, Balance(CurrencyType.CN_ARCANE_ORBS)));
            }
        }
    }
}
