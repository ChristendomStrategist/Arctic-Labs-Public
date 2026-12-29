using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using Hearthstone.UI;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A choose-one entitlement (RewardListChooseOneItemPopup). The game's own confirmation asks before a claim.
    internal sealed class ShopRewardChoice : IUiPopup, IUiRefocusable
    {
        private static ShopRewardChoice s_open;
        private readonly RewardListChooseOneItemPopup m_target;
        private readonly List<RewardItemDataModel> m_all;
        private readonly UiList<RewardModelItem> m_list;

        internal static void Show(RewardListChooseOneItemPopup popup)
        {
            var items = popup?.Field<RewardListDataModel>("m_rewardListDataModel")?.Items;
            if (items == null || !items.Any(i => i != null && !i.IsClaimed) || s_open?.m_target == popup) return;
            if (s_open != null) Hide(s_open.m_target);
            s_open = new ShopRewardChoice(popup, items.ToList());
            Ui.ShowUI(s_open);
            s_open.OnGainedFocus();
        }

        private ShopRewardChoice(RewardListChooseOneItemPopup popup, List<RewardItemDataModel> items)
        {
            m_target = popup;
            m_all = items;
            var choices = items.Where(i => i != null && !i.IsClaimed).ToList();
            var missing = choices.Where(i => i.Card?.Owned != true && i.PetSkin?.Owned != true && i.CardBack?.Owned != true).ToList();
            var visible = missing.Count == 0 ? choices : missing;
            m_list = new UiList<RewardModelItem>(this, visible.Select(i =>
                i.ItemType == RewardItemType.HERO_SKIN || i.ItemType == RewardItemType.DECK
                    ? new RewardModelItem(this, i, false) : RewardModelItem.Named(this, i)).ToList());
        }

        internal static void Hide(RewardListChooseOneItemPopup popup)
        {
            if (s_open == null || s_open.m_target != popup) return;
            var previous = s_open;
            s_open = null;
            Ui.HideUI(previous);
        }

        public void OnGainedFocus()
        {
            Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_SHOP_REWARD_CHOICE", "Choose a reward"));
            m_list.StartReadingFromIndex(System.Math.Max(0, m_list.GetItemBeingReadIndex()));
            ShowPage();
        }

        private void ShowPage()
        {
            var item = m_list.GetItemBeingRead()?.GetDataModel();
            var pager = m_target.Field<ProductPagePaginationController>("m_pagePaginationController");
            int size = m_target.Field<int>("m_numberOfItemsPerPage");
            int index = m_all.IndexOf(item);
            if (pager != null && index >= 0 && size > 0 && pager.CurrentPage != index / size) pager.TurnToPage(index / size);
        }

        public void HandlePopupInput()
        {
            if (m_target == null)
            {
                Hide(m_target);
                return;
            }
            if (KeyBinding.CONFIRM.IsPressed())
            {
                var choice = m_list.GetItemBeingRead()?.GetDataModel();
                var widget = m_target.Field<WidgetTemplate>("m_widget");
                var live = widget?.GetDataModel<RewardListChoiceDataModel>();
                if (choice == null || choice.IsClaimed || live == null || !live.IsClaimable || live.IsClaimed || live.Items?.Items?.Contains(choice) != true)
                {
                    Ui.Output(this, Words.Get(WordKey.GLOBAL_CANNOT_DO_THAT));
                    return;
                }
                GameUi.Send(widget, "CHOOSE_ONE_CHOICE", choice);
                GameUi.Send(widget, "CODE_CLAIM_CLICKED", choice);
            }
            else if (m_list.HandlePopupInput()) ShowPage();
        }

        public string GetPopupHelp() => m_list.GetHelp(true);
    }
}
