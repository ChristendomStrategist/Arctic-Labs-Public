using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // RewardTrackSeasonRoll: a rewards track ended with rewards nobody claimed. First how many the game has added to
    // the collection, then, if one of them was a choice (of a hero skin, usually), the choice. EndScreenHooks.cs drives
    // it.
    internal class ForgottenRewardsPopup : SpokenPopup, IUiRefocusable
    {
        private static readonly ForgottenRewardsPopup s_instance = new ForgottenRewardsPopup();

        internal static ForgottenRewardsPopup Get() => s_instance;

        private RewardTrackSeasonRoll m_roll;

        // The choice, or null while there's none
        private UiList<RewardModelItem> m_choices;
        private List<RewardItemDataModel> m_offered; // in the game's order, the ones you have already included
        private bool m_confirming;

        // RewardTrackSeasonRoll.Show: read once the game's popup has been laid out
        internal void OnShown(RewardTrackSeasonRoll roll)
        {
            roll.Field<Widget>("m_currentForgotPopup")?.RegisterDoneChangingStatesListener(_ => Hooks.Guard("forgotten rewards", () =>
            {
                m_roll = roll;
                m_choices = null;
                Menu = new UiMenu(this, "", null);
                // What the popup's button sends
                Menu.AddOption(GameStrings.Get("GLOBAL_BUTTON_OK"), roll.ShowChooseOneRewardPickerPopup);
                ReadRewards();
            }), null, true, true);
        }

        private void ReadRewards()
        {
            Open();
            // As RewardTrackForgotRewardsPopup.Show writes them. With nothing to add, only a choice, there's no second
            // text.
            var track = m_roll.Field<RewardTrackDataModel>("m_rewardTrackDataModel");
            Say(GameStrings.FormatPlurals("GLUE_PROGRESSION_REWARD_TRACK_POPUP_FORGOT_REWARDS_TITLE", GameStrings.MakePlurals(track.Unclaimed)));
            if (track.Unclaimed > 0)
            {
                var text = ProgressUtils.IsEventRewardTrackType(track.RewardTrackType)
                    ? "GLUE_PROGRESSION_EVENT_TAB_POPUP_FORGOT_REWARDS_BODY" : "GLUE_PROGRESSION_REWARD_TRACK_POPUP_FORGOT_REWARDS_BODY";
                Say(GameStrings.Format(text, track.Unclaimed, track.Name));
            }
            Menu.StartReading();
        }

        // RewardTrackSeasonRoll.ShowChooseOneRewardPickerPopup: the choice is next, if there is one
        internal void OnChoosing(RewardTrackSeasonRoll roll)
        {
            var popup = roll.m_chooseOneItemPopupWidget;
            var rewards = popup?.GetDataModel<RewardTrackNodeRewardsDataModel>()?.Items;
            if (rewards == null)
            {
                return;
            }
            popup.RegisterDoneChangingStatesListener(_ => Hooks.Guard("forgotten choice", () =>
            {
                m_roll = roll;
                m_offered = rewards.Items.ToList();
                // The ones already in the collection can't be chosen, unless all of them are
                var missing = m_offered.Where(reward => reward.Card?.Owned != true).ToList();
                m_choices = new UiList<RewardModelItem>(this, (missing.Count > 0 ? missing : m_offered).Select(reward => new RewardModelItem(this, reward, false)).ToList());
                Open();
                Say(GameStrings.Get("GLUE_PROGRESSION_REWARD_TRACK_POPUP_SKIN_CHOICE_TITLE"));
                ReadChoices();
            }), null, true, true);
        }

        private void ReadChoices()
        {
            m_confirming = false;
            m_choices.StartReading();
        }

        // RewardTrackSeasonRoll.Hide
        internal void OnHidden()
        {
            m_choices = null;
            Ui.HideUI(this);
        }

        // Backspace in the game's "Confirm your choice": the choice again
        public void OnGainedFocus()
        {
            if (m_choices != null)
            {
                ReadChoices();
            }
            else
            {
                ReadRewards();
            }
        }

        protected override void ReadPosition()
        {
            if (m_choices == null)
            {
                base.ReadPosition();
            }
            else if (!m_confirming)
            {
                m_choices.StartReading();
            }
        }

        public override void HandlePopupInput()
        {
            if (m_choices == null)
            {
                base.HandlePopupInput();
            }
            else if (m_confirming)
            {
                if (KeyBinding.CONFIRM.IsPressed())
                {
                    // What the Claim button sends: the game asks once more, with the reward's name
                    GameUi.Send(m_roll.m_chooseOneItemPopupWidget, "CODE_CLAIM_CLICKED", Chosen);
                }
                else if (KeyBinding.BACK.IsPressed())
                {
                    ReadChoices();
                }
            }
            else if (KeyBinding.CONFIRM.IsPressed())
            {
                // What a click on it sends: the game marks it and lights its Claim button
                GameUi.Send(m_roll.m_chooseOneItemPopupWidget, "CHOOSE_ONE_CHOICE", Chosen);
                m_confirming = true;
                Ui.Output(this, GetPopupHelp());
            }
            else if (m_choices.HandlePopupInput())
            {
                ShowItsPage();
            }
        }

        private RewardItemDataModel Chosen => m_choices.GetItemBeingRead().GetDataModel();

        // The game shows a few at a time: it turns, with its own arrows' events, to the page with the one being read
        private void ShowItsPage()
        {
            var popup = m_roll.m_chooseOneItemPopupWidget;
            var pages = popup.GetDataModel<PageInfoDataModel>();
            if (pages == null || pages.ItemsPerPage < 1)
            {
                return; // not laid out yet
            }
            int turns = m_offered.IndexOf(Chosen) / pages.ItemsPerPage + 1 - pages.PageNumber;
            for (int i = 0; i < Math.Abs(turns); i++)
            {
                GameUi.Send(popup, turns > 0 ? "CODE_TURN_PAGE_RIGHT" : "CODE_TURN_PAGE_LEFT");
            }
        }

        public override string GetPopupHelp()
        {
            if (m_choices == null)
            {
                return base.GetPopupHelp();
            }
            return m_confirming ? CommonWords.GLOBAL_PRESS_ENTER_TO_CONFIRM_OR_BACKSPACE_TO_CANCEL : m_choices.GetHelp(false);
        }
    }
}
