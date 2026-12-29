using Hearthstone.DataModels;
using Hearthstone.UI;

// What the shop's readers ask of the shop's game classes that the game keeps to itself
namespace HearthstoneAccess
{
    internal static class ShopGameExtensions
    {
        // ShopTab.GetTooltipData: why a locked tab can't be opened
        internal static void GetBlockedReasonText(this ShopTab tab, out string title, out string body)
        {
            title = string.Empty;
            body = string.Empty;
            if (tab.CurrentData != null && tab.CurrentData.Locked && (tab.CurrentData.LockedReason != 0 || tab.CurrentData.LockedReason != IGamemodeAvailabilityService.Status.READY))
            {
                title = GameStrings.Get("GLUE_STORE_UNAVAILABLE_REASON_TITLE_LOCKED");
                if (tab.CurrentData.LockedMode == IGamemodeAvailabilityService.Gamemode.NONE)
                {
                    body = GameStrings.Get("GLUE_STORE_UNAVAILABLE_REASON_UNKNOWN");
                    return;
                }
                var statusKey = (string)Reflect.CallStatic(typeof(ShopTab), "GetLocStrFromGamemodeStatus", tab.CurrentData.LockedReason);
                var modeName = (string)Reflect.CallStatic(typeof(ShopTab), "GetDisplayableStringForGamemodeName", tab.CurrentData.LockedMode);
                body = GameStrings.Format(statusKey, modeName);
            }
        }

        // Opens the product, as a click does
        internal static void ClickOpen(this ShopSlot slot)
        {
            slot.Field<Clickable>("m_clickable")?.PegUIElement()?.TriggerRelease();
        }

        // The address a click would open on the Battle.net web shop, as ShopSlot.OnRelease decides:
        // not a chain of offers, not Runestones with a choice of amounts, and the product has a web shop address
        internal static string WebshopUrl(this ShopSlot slot)
        {
            try
            {
                var product = slot.BrowserButtonDataModel?.DisplayProduct;
                if (product == null || slot.Widget?.GetDataModel<ChainOfferDataModel>() != null
                    || (product.Tags.Contains("vc") && product.Variants.Count > 1))
                {
                    return null;
                }
                return global::Game.Shop.WebshopWidgetUtils.ResolveWebshopProductUrl(product);
            }
            catch (System.Exception e)
            {
                ModLog.Detail("Finding whether a product opens the web shop failed: " + e.Message);
                return null;
            }
        }

        internal static PegUIElement PegUIElement(this Clickable clickable) => Reflect.Call(clickable, "GetOrCreatePegUIElement") as PegUIElement;

        internal static void SetCanTapOutConfirmationUI(this StoreManager manager, bool closeConfirmationUI) => Reflect.Call(manager, "SetCanTapOutConfirmationUI", closeConfirmationUI);
    }
}
