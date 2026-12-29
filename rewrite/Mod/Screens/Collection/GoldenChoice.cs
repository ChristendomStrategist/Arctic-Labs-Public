using System;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The game's CreateUpgrade button opens this widget. Let it own the transaction, animations and close.
    internal sealed class GoldenChoice : IUiPopup
    {
        private static GoldenChoice s_open;
        private readonly UpgradeToGoldenPopup m_target;
        private readonly CraftingData m_offer;
        private UiMenu m_menu;

        private GoldenChoice(UpgradeToGoldenPopup target)
        {
            m_target = target;
            m_offer = CraftingData.Current();
        }

        internal static void Show(UpgradeToGoldenPopup target)
        {
            if (target == null) return;
            if (s_open != null) Hide(s_open.m_target);
            s_open = new GoldenChoice(target);
            Ui.ShowUI(s_open);
            s_open.Read();
        }

        internal static void Hide(UpgradeToGoldenPopup target)
        {
            if (s_open == null || s_open.m_target != target) return;
            var old = s_open;
            s_open = null;
            Ui.HideUI(old);
        }

        internal static string Label(CraftingData data) => Text.Get("ACCESSIBILITY_REWRITE_CRAFT_UPGRADE",
            "Upgrade {0} to golden for {1} dust, using one of your {2} normal copies", data.CardName, data.UpgradeCost, data.NormalCopies);

        internal static UiMenu Confirm(IUiComponent owner, CraftingData data, Action back, Action go)
        {
            var menu = new UiMenu(owner, Label(data), back) { IsQuestion = true };
            menu.AddOption(GameStrings.Get("GLOBAL_CANCEL"), back);
            menu.AddOption(GameStrings.Get("GLUE_CRAFTING_UTG_ALERT_CONFIRM"), go);
            menu.StartReading();
            return menu;
        }

        private void Read()
        {
            m_menu = new UiMenu(this, m_offer?.CardName, Close);
            m_menu.AddOption(GameStrings.Get("GLOBAL_CANCEL"), Close);
            if (m_offer?.CreateState == CraftingButton.CraftingState.CreateUpgrade && m_offer.UpgradeCost.HasValue)
            {
                m_menu.AddOption(Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARD_FOR_N_DUST, m_offer.CraftCost), () => Choose(false));
                m_menu.AddOption(Label(m_offer), () => m_menu = Confirm(this, m_offer, Read, () => Choose(true)));
            }
            m_menu.StartReading();
        }

        private void Choose(bool upgrade)
        {
            // The widget's event handler spends directly. Recheck both prices and the selected card before sending it.
            var manager = CraftingManager.Get();
            if (s_open != this || m_target == null || !m_offer.Matches(CraftingData.Current()) ||
                !manager.GetShownCardInfo(out var card, out var premium, out var variant) || card == null ||
                (upgrade ? manager.CanUpgradeCardToGolden(card.GetCardId(), premium, variant, card) != CraftingManager.CanCraftCardResult.CanUpgrade
                    : manager.CanCraftCardRightNow(card, premium, variant) != CraftingManager.CanCraftCardResult.CanCraft ||
                        !manager.TryGetCardBuyValue(card.GetCardId(), premium, variant, out int price) || price != m_offer.CraftCost))
            {
                Ui.Output(this, Words.Get(WordKey.GLOBAL_CANNOT_DO_THAT));
                return;
            }
            Reflect.Call(m_target, "HandleEvent", upgrade ? "CODE_UPGRADE" : "CODE_CREATE");
        }

        private void Close() => CraftingManager.Get().HideUpgradeToGoldenWidget();
        public void HandlePopupInput() => m_menu?.HandlePopupInput();
        public string GetPopupHelp() => m_menu?.GetHelp();
    }
}
