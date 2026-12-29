using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    internal static class ShopLabels
    {
        internal static string Status(ProductDataModel product)
        {
            if (ShopWords.IsAvailable(product)) return null;
            return product?.Availability == ProductAvailability.ALREADY_OWNED
                ? Text.Get("ACCESSIBILITY_REWRITE_SHOP_BOUGHT", "Purchased")
                : Text.Get("ACCESSIBILITY_REWRITE_SHOP_UNAVAILABLE", "Not available");
        }

        internal static string Tab(ShopTabBase tab, string title)
        {
            var data = tab?.CurrentData;
            if (data?.Locked == true)
            {
                string why = null;
                if (tab is ShopTab main) main.GetBlockedReasonText(out _, out why);
                return SpokenText.CombineSentences(title, string.IsNullOrEmpty(why)
                    ? GameStrings.Get("GLUE_STORE_UNAVAILABLE_REASON_TITLE_LOCKED") : why);
            }
            return data?.HasUndisplayedProducts == true ? SpokenText.CombineWordsWithComma(title, CommonWords.COLLECTION_CARD_NEW) : title;
        }

        internal static string Price(PriceDataModel price, bool action = false)
        {
            if (!ShopWords.IsWholePrice(price) || !ShopWords.IsOwned(price.Currency)) return null;
            int amount = (int)price.Amount;
            var key = price.Currency == CurrencyType.GOLD ? WordKey.UI_REWARD_N_GOLD
                : price.Currency == CurrencyType.CN_ARCANE_ORBS ? WordKey.UI_REWARD_N_ARCANE_ORBS : WordKey.UI_REWARD_N_RUNESTONES;
            string label = action ? ShopWords.BuyText(price) : amount == 0 ? Text.Get("ACCESSIBILITY_REWRITE_SHOP_FREE", "Free") : Words.Format(key, amount);
            return price.OnSale && price.OriginalAmount > amount && price.OriginalAmount < int.MaxValue && price.OriginalAmount == (int)price.OriginalAmount
                ? Text.Get("ACCESSIBILITY_REWRITE_SHOP_MARKDOWN", "{0}, previously {1}", label, Words.Format(key, (int)price.OriginalAmount)) : label;
        }

        // One spoken label per tile or version. Read the game's localized banner text and the current price.
        internal static string Product(ProductDataModel product, string title, bool version)
        {
            if (product == null) return Status(null);
            var parts = new List<string> { string.IsNullOrWhiteSpace(title) ? product.Name : title };
            bool Tag(string tag) => product.Tags?.Contains(tag) == true;
            void Banner(string key) => parts.Add(GameStrings.Get(key));
            bool versions = !version && product.Variants?.Count > 1;
            string status = Status(product);
            if (status != null && !(versions && product.Variants.Any(ShopWords.CanBuy)))
            {
                parts.Add(status);
                return SpokenText.CombineLines(parts);
            }
            if (Tag("new")) parts.Add(CommonWords.COLLECTION_CARD_NEW);
            if (Tag("latest_expansion") && Tag("booster")) Banner("GLUE_STORE_PACKS_LATEST_EXPANSION");
            else if (Tag("latest_expansion") && Tag("adventure")) Banner("GLUE_SHOP_RIBBON_LATEST_ADVENTURE");
            else if (Tag("prepurchase")) Banner("GLUE_SHOP_RIBBON_PREPURCHASE_BUNDLE");
            else if (Tag("best_value_ribbon")) Banner("GLUE_STORE_PACKBUY_BEST_VALUE");
            else if (Tag("great_for_new_players_ribbon")) Banner("GLUE_SHOP_RIBBON_GREATEST_NEWPLAYERS");
            else if (Tag("limited_time_ribbon")) Banner("GLUE_STORE_PACKBUY_LIMITED_TIME");
            else if (Tag("rotating_soon")) Banner("GLUE_STORE_PACKBUY_ROTATING_SOON");

            if (Tag("personalized")) Banner("GLUE_STORE_PRODUCT_UNLOCKED_OFFER");
            if (product.IsScheduled && (Tag("timer_max") || Tag("lto_max") ||
                (Tag("timer_min") && product.DaysBeforeEnd < 7) || (Tag("lto_min") && product.DaysBeforeEnd == 0)))
            {
                parts.Add(product.DaysBeforeEnd > 0
                    ? Text.Get("ACCESSIBILITY_REWRITE_SHOP_END_DAYS", "{0} |4(day,days) remaining", product.DaysBeforeEnd)
                    : product.HoursBeforeEnd > 0
                        ? Text.Get("ACCESSIBILITY_REWRITE_SHOP_END_HOURS", "{0} |4(hour,hours) remaining", product.HoursBeforeEnd)
                        : Text.Get("ACCESSIBILITY_REWRITE_SHOP_END_SOON", "Less than one hour remaining"));
            }
            bool markdown = false;
            if (status == null && product.Prices != null && (version || (!Tag("hide_price") && (!versions || Tag("show_price")))))
            {
                foreach (var price in product.Prices)
                {
                    var spoken = Price(price);
                    if (spoken == null) continue;
                    parts.Add(spoken);
                    markdown |= price.OnSale && price.OriginalAmount > price.Amount;
                    if (price.Amount == 0 || (!version && (Tag("pricestyle_single") || Tag("pricestyle_singleicon")))) break;
                }
            }
            var value = product.AdditionalBannerData;
            bool supplied = !string.IsNullOrWhiteSpace(value);
            if (Tag("value_percent") && supplied) parts.Add(GameStrings.Format("GLUE_STORE_VALUE_PERCENT", value));
            else if (Tag("value_multiply") && supplied) parts.Add(GameStrings.Format("GLUE_STORE_VALUE_MULTIPLY", value));
            else if (Tag("most_popular")) Banner("GLUE_STORE_MOST_POPULAR");
            else if (Tag("on_sale"))
            {
                if (Tag("sale_percentage_whole") && supplied) parts.Add(GameStrings.Format("GLUE_STORE_SALE_PERCENT", value));
                else if (Tag("sale_percentage_average") && supplied) parts.Add(GameStrings.Format("GLUE_STORE_SALE_AVERAGE_PERCENT", value));
                else if (!markdown) Banner("GLUE_STORE_SALE");
            }
            return SpokenText.CombineLines(parts.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct().ToList());
        }
    }
}
