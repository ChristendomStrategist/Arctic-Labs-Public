using System;
using System.Collections.Generic;
using Hearthstone.BlackMarket;
using Hearthstone.DataModels;
using PegasusUtil;
using UnityEngine;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The Black Market: the event, your event currency, and its items. Buying sends what the item popup's confirmation
    // sends, and only with the event currency, which is earned by playing: nothing here opens the shop or spends money.
    internal class BlackMarketScreen : IUiScreen
    {
        private static readonly BlackMarketScreen s_instance = new BlackMarketScreen();

        internal static BlackMarketScreen Get() => s_instance;

        private BlackMarketDisplay m_display;
        private UiMenu m_menu;
        private BlackMarketItemDataModel m_pending;
        private string m_signature;
        private float m_nextPoll;

        private int m_count;
        private int m_total;
        private long? m_offer;
        private BlackMarketEventManager m_waiting;
        private int m_asset;
        private string m_sentName;
        private float m_sentAt;
        private bool m_haggling;

        private static BlackMarketDisplay s_shown;

        // Each frame: the market becomes the screen once its page is up
        internal static void Frame()
        {
            var scenes = SceneMgr.Get();
            if (scenes == null || scenes.GetMode() != SceneMgr.Mode.BLACK_MARKET)
            {
                s_shown = null;
                s_instance.StopWaiting();
                return;
            }
            if (s_shown != null || scenes.IsTransitioning())
            {
                return;
            }
            var display = scenes.GetScene()?.Field<AbsSceneDisplay>("m_sceneDisplay") as BlackMarketDisplay;
            if (display != null && display.Field<bool>("m_mainPageInitialized"))
            {
                s_shown = display;
                Ui.SetScreen(s_instance.Attach(display));
            }
        }

        private BlackMarketScreen Attach(BlackMarketDisplay display)
        {
            m_display = display;
            m_menu = null;
            m_pending = null;
            StopWaiting();
            return this;
        }

        private static BlackMarketDataModel Data => BlackMarketEventManager.Get()?.MainPageDataModel;

        private static long Balance()
        {
            Blizzard.T5.Services.ServiceManager.TryGet<CurrencyManager>(out var currencies);
            return currencies != null && currencies.IsBalanceAvailable(CurrencyType.BMEC) ? currencies.GetBalance(CurrencyType.BMEC) : 0;
        }

        private string Signature()
        {
            var data = Data;
            if (data?.Items == null)
            {
                return "";
            }
            var parts = new List<string> { $"{data.ID}:{data.IsClosed}:{Balance()}:{data.TotalPurchaseText}" };
            foreach (var item in data.Items)
            {
                if (item != null) parts.Add($"{item.ItemAssetId}:{item.SinglePrice?.Amount}:{item.ItemStock}:{item.PurchasedCount}:{item.IsLocked}:{item.HaggleStatus}");
            }
            return string.Join("|", parts);
        }

        private void BuildMenu()
        {
            m_pending = null;
            var data = Data;
            m_menu = new UiMenu(this, string.IsNullOrEmpty(data?.Name) ? GameStrings.Get("GLUE_TOOLTIP_BUTTON_BLACK_MARKET_HEADLINE") : data.Name, Close);
            m_signature = Signature();
            if (data == null)
            {
                m_menu.AddOption(CommonWords.GLOBAL_LOADING, () => { });
                return;
            }
            m_menu.AddOption(() => Summary(data), null);
            if (data.IsClosed)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_CLOSED", "The market is closed"), () => { });
            }
            else if (data.Items != null)
            {
                foreach (var item in data.Items)
                {
                    if (item != null) m_menu.AddOption(() => Describe(item), () => Review(item, 1));
                }
            }
            if (!string.IsNullOrEmpty(data.NextItemRefreshText))
                m_menu.AddOption(() => Titled("GLUE_BLACK_MARKET_ITEM_REFRESH_TITLE", data.NextItemRefreshText), null);
            if (!string.IsNullOrEmpty(data.NextPriceRefreshText))
                m_menu.AddOption(() => Titled("GLUE_BLACK_MARKET_PRICE_REFRESH_TITLE", data.NextPriceRefreshText), null);
            m_menu.AddOption(GameStrings.Get("GLOBAL_BUTTON_CLOSE"), Close);
        }

        private static string Titled(string tag, string value) =>
            SpokenText.CombineWordsWithColon(GameStrings.Get(tag), value?.Replace("/", " / "));

        private static string Summary(BlackMarketDataModel data)
        {
            var lines = new List<string> { Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_BALANCE", "You have {0} to spend", Balance()) };
            bool grace = BlackMarketEventManager.Get()?.IsCurrentEventInGracePeriod == true;
            var time = grace ? data.GraceTimeRemainingText : data.TimeRemainingText;
            if (!string.IsNullOrEmpty(time)) lines.Add(Titled(grace ? "GLUE_BLACK_MARKET_STORE_CLOSE_TITLE" : "GLUE_BLACK_MARKET_EVENT_END_TITLE", time));
            if (!string.IsNullOrEmpty(data.TotalPurchaseText) && data.TotalPurchaseText != "0")
                lines.Add(Titled("GLUE_BLACK_MARKET_ITEM_NUM_PURCHASED", data.TotalPurchaseText));
            if (!string.IsNullOrEmpty(data.DailyEarnCapText))
                lines.Add(Titled("GLUE_BLACK_MARKET_DAILY_EARN_CAP_TITLE", data.DailyEarnCapText));
            return SpokenText.CombineLines(lines);
        }

        private static string Title(BlackMarketItemDataModel item) => !string.IsNullOrWhiteSpace(item.DisplayName)
            ? item.DisplayName : !string.IsNullOrWhiteSpace(item.RewardList?.Description)
                ? item.RewardList.Description : Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_ITEM", "Item");

        private static bool Declined(BlackMarketItemDataModel item) => item.HaggleStatus == BlackMarketItemEntry.HaggleStatus.HS_DECLINED;

        private string Describe(BlackMarketItemDataModel item)
        {
            var parts = new List<string> { Title(item) };
            if (ShopWords.IsWholePrice(item.SinglePrice))
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_COSTS", "costs {0}", (int)item.SinglePrice.Amount));
            if (item.HasNewPrice && !string.IsNullOrEmpty(item.PriceIncrementText)) parts.Add(item.PriceIncrementText);
            else if (item.PriceAdjustment != 0 && !string.IsNullOrEmpty(item.PriceAdjustmentText)) parts.Add(item.PriceAdjustmentText);
            if (item.ItemStock != BlackMarketEventManager.UnlimitedItemStock && !string.IsNullOrEmpty(item.ItemStockText)) parts.Add(item.ItemStockText);
            if (Declined(item)) parts.Add(GameStrings.Get("GLUE_BLACK_MARKET_PURCHASE_FAIL_ALREADY_DECLINED"));
            else if (item.IsLocked) parts.Add(Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_LOCKED", "locked"));
            else if (CanHaggle(item, 1, Total(item, 1))) parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MARKET_CAN_OFFER", "You can make an offer"));
            if (!string.IsNullOrEmpty(item.Description)) parts.Add(item.Description);
            if (item.RewardList?.Items != null)
            {
                var rewards = new List<string>();
                foreach (var reward in item.RewardList.Items)
                {
                    var line = new RewardModelItem(this, reward).GetLine(0);
                    if (!string.IsNullOrEmpty(line)) rewards.Add(line);
                }
                if (rewards.Count > 0) parts.Add(Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_CONTAINS", "contains {0}", string.Join(", ", rewards)));
            }
            return SpokenText.CombineLines(parts);
        }

        // The event price is integral. A missing price, a different currency, stale stock or overflow never becomes free.
        internal static int Total(BlackMarketItemDataModel item, int count)
        {
            if (item == null || item.IsLocked || Declined(item) || item.ItemAssetId <= 0 || !ShopWords.IsWholePrice(item.SinglePrice)
                || item.SinglePrice.Currency != CurrencyType.BMEC || count < 1 ||
                (item.ItemStock != BlackMarketEventManager.UnlimitedItemStock && count > item.ItemStock)) return -1;
            long total = (long)item.SinglePrice.Amount * count;
            return total > int.MaxValue ? -1 : (int)total;
        }

        private static bool CanHaggle(BlackMarketItemDataModel item, int count, int total)
        {
            if (total <= 0 || item.HaggleStatus != BlackMarketItemEntry.HaggleStatus.HS_NONE || count > item.ItemStock ||
                BlackMarketEventManager.Get()?.IsCurrentEventInGracePeriod != true) return false;
            Blizzard.T5.Services.ServiceManager.TryGet<CurrencyManager>(out var currencies);
            return currencies?.IsBalanceAvailable(CurrencyType.BMEC) == true && Balance() < total;
        }

        private static string Refusal(BlackMarketItemDataModel item, int count, int total)
        {
            var market = BlackMarketEventManager.Get();
            var data = Data;
            if (market == null || market.IsShopClosedThisSession || data == null || data.IsClosed)
                return Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_CLOSED", "The market is closed");
            if (market.IsRewardPopupPending || data.Items?.Contains(item) != true) return CommonWords.GLOBAL_PLEASE_WAIT;
            if (Declined(item)) return GameStrings.Get("GLUE_BLACK_MARKET_PURCHASE_FAIL_ALREADY_DECLINED");
            if (item.IsLocked) return Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_LOCKED", "locked");
            if (item.ItemStock != BlackMarketEventManager.UnlimitedItemStock && item.ItemStock < count)
                return Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_SOLD_OUT", "Sold out");
            if (data.PurchaseCap > 0 && count > data.PurchaseCap - data.TotalPurchase)
                return GameStrings.Get("GLUE_BLACK_MARKET_PURCHASE_FAIL_PURCHASE_CAP_REACHED");
            if (total < 0) return Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_CANT_BUY", "You can't buy this right now");
            if (Balance() < total && !CanHaggle(item, count, total))
                return Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_NEEDS", "Needs {0}, you have {1}", total, Balance());
            return null;
        }

        private void Review(BlackMarketItemDataModel item, int count)
        {
            int total = Total(item, count);
            var refusal = Refusal(item, count, total);
            if (refusal != null)
            {
                m_pending = null;
                Ui.Output(this, refusal);
                return;
            }
            m_pending = item;
            m_count = count;
            m_total = total;
            m_offer = CanHaggle(item, count, total) ? Balance() : (long?)null;
            Ui.Output(this, m_offer.HasValue
                ? Text.Get("ACCESSIBILITY_REWRITE_MARKET_OFFER", "Offer your full balance of {0} for {1} of {2}, normally {3}?", m_offer, count, Title(item), total)
                : Text.Get("ACCESSIBILITY_REWRITE_MARKET_TOTAL", "Buy {0} of {1} for {2}?", count, Title(item), total));
        }

        private void ReviewKeys()
        {
            var item = m_pending;
            if (KeyBinding.BACK.IsPressed())
            {
                m_pending = null;
                m_menu.ReadCurrentOption();
                return;
            }
            int direction = KeyBinding.GLOBAL_RIGHT.IsPressed() ? 1 : KeyBinding.GLOBAL_LEFT.IsPressed() ? -1 : 0;
            if (direction != 0)
            {
                if (item.ItemStock < 2 || (direction < 0 && m_count <= 1) || (direction > 0 && m_count >= item.ItemStock))
                    SilentKeys.AtEdge();
                else Review(item, m_count + direction);
                return;
            }
            if (KeyBinding.READ_NEXT_LINE.IsPressed() || KeyBinding.READ_PREV_LINE.IsPressed())
            {
                SilentKeys.AtEdge();
                return;
            }
            if (!KeyBinding.CONFIRM.IsPressed()) return;
            m_pending = null;
            int total = Total(item, m_count);
            string refusal = Refusal(item, m_count, total);
            bool haggle = CanHaggle(item, m_count, total);
            if (refusal != null || m_total != total || m_offer.HasValue != haggle || (haggle && m_offer != Balance()))
            {
                Ui.Output(this, refusal ?? GameStrings.Get("GLUE_BLACK_MARKET_PURCHASE_FAIL_PRICE_MISMATCH"));
                return;
            }
            m_asset = item.ItemAssetId;
            m_sentName = Title(item);
            m_sentAt = Time.realtimeSinceStartup;
            m_haggling = haggle;
            m_waiting = BlackMarketEventManager.Get();
            try
            {
                if (haggle)
                {
                    m_waiting.SetHaggling(true);
                    m_waiting.OnHaggleResponse += OnHaggle;
                    // The game sends the full expected price. The server considers the player's balance as the offer.
                    m_waiting.RequestHaggleItem(m_asset, m_count, total);
                }
                else
                {
                    m_waiting.SetPurchasing(true);
                    m_waiting.OnPurchaseResponse += OnPurchase;
                    m_waiting.RequestPurchaseItem(m_asset, m_count, total);
                }
                if (m_waiting != null) Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
            }
            catch
            {
                StopWaiting();
                throw;
            }
        }

        private void StopWaiting()
        {
            if (m_waiting == null) return;
            m_waiting.OnPurchaseResponse -= OnPurchase;
            m_waiting.OnHaggleResponse -= OnHaggle;
            if (m_haggling) m_waiting.SetHaggling(false);
            else m_waiting.SetPurchasing(false);
            m_waiting = null;
        }

        private void OnPurchase(BlackMarketBuyItemResponse reply)
        {
            var status = reply?.Status_ ?? BlackMarketBuyItemResponse.Status.BMBI_UNKNOWN;
            if (reply?.HasItemAssetId == true && reply.ItemAssetId != m_asset) return;
            StopWaiting();
            SayResult(status == BlackMarketBuyItemResponse.Status.BMBI_SUCCESS, "GetPurchaseFailedStringKey", status);
        }

        private void OnHaggle(BlackMarketHaggleItemResponse reply)
        {
            var status = reply?.Status_ ?? BlackMarketHaggleItemResponse.Status.BMHI_UNKNOWN;
            if (reply?.HasItemAssetId == true && reply.ItemAssetId != m_asset) return;
            StopWaiting();
            if (status == BlackMarketHaggleItemResponse.Status.BMHI_DECLINED) BlackMarketEventManager.Get()?.AcknowledgeHaggleFailure();
            SayResult(status == BlackMarketHaggleItemResponse.Status.BMHI_ACCEPTED, "GetHaggleFailedStringKey", status);
        }

        private void SayResult(bool success, string method, object status)
        {
            if (success) Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_BOUGHT", "Bought {0}", m_sentName));
            else
            {
                var reason = Reflect.CallStatic(typeof(BlackMarketItemPopup), method, status) as string;
                Ui.Output(this, GameStrings.Get(reason ?? "GLUE_BLACK_MARKET_PURCHASE_FAIL_GENERIC"));
            }
        }

        private void Close() => GameUi.PressOnce(this, () => Reflect.Call(m_display, "OnCloseRequested"));

        public void HandleInput()
        {
            if (m_display == null) return;
            if (m_waiting != null)
            {
                if (KeyBinding.BACK.IsPressed())
                {
                    if (Time.realtimeSinceStartup - m_sentAt < 10f) Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                    else Close();
                }
                return;
            }
            if (m_pending != null)
            {
                ReviewKeys();
                return;
            }
            if (m_menu == null)
            {
                BuildMenu();
                m_menu.StartReading();
            }
            else if (Time.realtimeSinceStartup >= m_nextPoll)
            {
                m_nextPoll = Time.realtimeSinceStartup + 0.5f;
                if (Signature() != m_signature)
                {
                    int keep = m_menu.GetIndex();
                    BuildMenu();
                    m_menu.SetIndex(Math.Max(0, Math.Min(keep, m_menu.GetNumItems() - 1)));
                    m_menu.ContinueSilently();
                }
            }
            m_menu?.HandlePopupInput();
        }

        public string GetHelp()
        {
            if (m_pending == null) return m_menu?.GetHelp() ?? "";
            return m_pending.ItemStock > 1
                ? Text.Get("ACCESSIBILITY_REWRITE_MARKET_QUANTITY_HELP", "Use {0} and {1} to change the quantity, {2} to confirm or {3} to cancel",
                    KeyBinding.GLOBAL_LEFT, KeyBinding.GLOBAL_RIGHT, KeyBinding.CONFIRM, KeyBinding.BACK)
                : Text.Get("ACCESSIBILITY_REWRITE_MARKET_CONFIRM_HELP", "Use {0} to confirm or {1} to cancel", KeyBinding.CONFIRM, KeyBinding.BACK);
        }

        public void OnGainedFocus()
        {
            if (m_display == null)
            {
                return;
            }
            BuildMenu();
            m_menu.StartReading();
        }
    }
}
