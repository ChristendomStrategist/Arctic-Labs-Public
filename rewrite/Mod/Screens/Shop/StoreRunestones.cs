using System;
using System.Linq;
using Blizzard.T5.Services;
using Hearthstone.DataModels;
using Hearthstone.Store;
using HearthstoneAccess.Core;

// Paying with Runestones on the older purchase popups built on Store: the Tavern Brawl entry (TavernBrawlStore) and an
// adventure's wing or whole adventure (AdventureStore).
//
// Why the mod checks the balance itself: the game keeps its Runestones button on when the balance is short
// (Store.DetermineBuyButtonState says ENABLED while Runestones can be bought; TavernBrawlStore always enables it).
// Pressed then, PurchaseManager plans a purchase of Runestones first (TryGetPrerequisitePurchase), which asks "Not
// enough Runestones! Get more?" and opens the shop page that sells them for money. As in the shop, the mod offers
// Runestones only when the balance already covers the price the game will charge, by the game's own test for that plan
// (ShopUtils.GetDeficit), checks again just before pressing the game's button, and never offers real money.
namespace HearthstoneAccess
{
    internal static class StoreRunestones
    {
        internal static bool IsRunestones(CurrencyType currency) => currency == CurrencyType.ROW_RUNESTONES || currency == CurrencyType.CN_RUNESTONES;

        // The product as the shop describes it (Store.BindProductDataModel)
        internal static ProductDataModel Product(ProductInfo bundle)
        {
            return bundle != null && bundle.Id.IsValid() && ServiceManager.TryGet<IProductDataService>(out var service) ? service.GetProductDataModel(bundle.Id.Value) : null;
        }

        // The price Store.FireBuyWithVirtualCurrencyEvent charges for this bundle (its first currency other than gold,
        // found in the product's prices the same way), when that currency is Runestones; null otherwise or when it
        // can't be known
        internal static PriceDataModel Price(ProductInfo bundle)
        {
            try
            {
                if (bundle == null)
                {
                    return null;
                }
                var currency = bundle.GetFirstNonGoldVirtualCurrencyPriceType();
                if (!IsRunestones(currency) || !ShopUtils.IsVirtualCurrencyEnabled() || !ShopUtils.IsVirtualCurrencyTypeEnabled(currency))
                {
                    return null;
                }
                var price = Product(bundle)?.Prices?.FirstOrDefault(p => p.Currency == currency);
                return ShopWords.IsWholePrice(price) && price.Amount > 0f ? price : null;
            }
            catch (Exception e)
            {
                ModLog.Error("store: couldn't read the Runestones price: " + e.Message);
                return null;
            }
        }

        // What you have covers the price, so the game would plan no purchase of Runestones first
        internal static bool Covered(PriceDataModel price)
        {
            try
            {
                return price != null && IsRunestones(price.Currency) && ShopUtils.GetDeficit(price) <= 0;
            }
            catch (Exception e)
            {
                ModLog.Error("store: couldn't check the Runestones balance: " + e.Message);
                return false;
            }
        }

        internal static long Amount(PriceDataModel price) => price != null ? (long)Math.Round(price.Amount) : 0;

        // For noticing a change of price or balance while the popup is open
        internal static string Key(ProductInfo bundle)
        {
            var price = Price(bundle);
            return price == null ? "" : $"{price.Currency}:{Amount(price)}:{Covered(price)}";
        }

        // Checked again as the game's button is about to be pressed: the price offered, in the same currency, and still
        // covered. Says why not when it isn't.
        internal static bool StillCovered(ProductInfo bundle, CurrencyType currency, long amount, IUiComponent speaker)
        {
            var now = Price(bundle);
            if (now == null || now.Currency != currency || Amount(now) != amount)
            {
                ModLog.Info($"store: not buying with Runestones: the price changed or can't be read ({(now == null ? "none" : now.Currency + " " + Amount(now))})");
                ShopWords.SayPriceUnsure(speaker);
                return false;
            }
            if (!Covered(now))
            {
                Ui.Output(speaker, GameStrings.Get("GLUE_STORE_FAIL_NOT_ENOUGH_RUNESTONES"));
                return false;
            }
            return true;
        }
    }
}
