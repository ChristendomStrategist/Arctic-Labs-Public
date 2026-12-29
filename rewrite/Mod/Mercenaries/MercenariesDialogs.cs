using HearthstoneAccess.Core;
using UnityEngine;

namespace HearthstoneAccess
{
    // Two Mercenaries dialogs, shown from coroutines, so looked for each frame and read once they're up: the season
    // reward chest the Fighting Pit shows after a season ends, and "Zone Unlocked" when a new bounty zone opens
    internal abstract class MercenariesDialogReader : MessageDialogReader
    {
        private bool m_read;

        internal static void Frame()
        {
            var dialog = DialogManager.Get()?.Field<DialogBase>("m_currentDialog");
            if ((dialog is MercenariesSeasonRewardsDialog || dialog is MercenariesZoneUnlockDialog) && dialog.IsShown())
            {
                Do<MercenariesDialogReader>(dialog, reader =>
                {
                    if (!reader.m_read)
                    {
                        reader.m_read = true;
                        ModLog.Info($"{dialog.GetType().Name} shown");
                        reader.Read();
                    }
                });
            }
        }

        // Backspace closes them too, as a click anywhere does
        public override void HandlePopupInput()
        {
            if (KeyBinding.CONFIRM.IsPressed() || KeyBinding.BACK.IsPressed())
            {
                Continue();
            }
        }
    }

    // "Mercenary Rating Reward": Enter opens the chest; its rewards come up in the reward boxes (RewardBoxesPopup) and,
    // for mercenaries and items, as banners after them, which Enter closes here one by one. Then the dialog closes.
    internal sealed class MercenariesSeasonRewardsReader : MercenariesDialogReader
    {
        // The event the chest widget sends when it's clicked (MercenariesSeasonRewardsDialog.ChestEventListener)
        private const string ChestClicked = "MERC_REWARD_3D_CHEST_CLICKED";

        // How long the chest's opening animation may take before the dialog is moved on without it
        private const float OpeningTime = 8f;

        private readonly MercenariesSeasonRewardsDialog m_dialog;
        private float m_openedAt = -1f;
        private bool m_openedWithoutChest;

        internal MercenariesSeasonRewardsReader(MercenariesSeasonRewardsDialog dialog)
        {
            m_dialog = dialog;
        }

        private bool ChestOpened => m_dialog.Field<bool>("m_chestOpened");

        internal override void Read()
        {
            Open();
            Say(GameStrings.Get("GLUE_LETTUCE_SEASON_RATING_REWARD_TITLE"));
            Say(GameStrings.Get("GLUE_LETTUCE_SEASON_RATING_REWARD_HEADER"));
            // The rating the chest is for, then "Next Reward at Rating ..." unless it's the top one
            var rewards = LettucePlayDisplay.SortedRewardRecords;
            var info = m_dialog.Field<MercenariesSeasonRewardsDialog.Info>("m_info");
            int index = info == null || rewards == null ? -1 : rewards.FindIndex(reward => reward.ID == info.m_rewardAssetId);
            if (index >= 0 && rewards[index].MinPublicRatingUnlock > 0)
            {
                Say($"{GameStrings.Get("GLUE_LETTUCE_SEASON_REWARD_DECKSELECT_TITLE_TEXT_RATING")} {rewards[index].MinPublicRatingUnlock}");
            }
            if (index >= 0 && index + 1 < rewards.Count)
            {
                Say(GameStrings.Format("GLUE_LETTUCE_SEASON_RATING_REWARD_FOOTER", rewards[index + 1].MinPublicRatingUnlock));
            }
            Say(GetPopupHelp());
        }

        protected override void Continue()
        {
            // A banner after the reward boxes (a mercenary, an item) waits for a click
            if (QuestToast.IsQuestActive())
            {
                QuestToast.GetCurrentToast()?.CloseQuestToast();
                return;
            }
            if (!ChestOpened)
            {
                OpenChest();
                return;
            }
            if (m_openedAt < 0f)
            {
                m_openedAt = Time.realtimeSinceStartup; // opened some other way (a click)
            }
            // The rewards are on their way (the chest is opening) or showing
            if (RewardBoxesDisplay.Get() != null || Time.realtimeSinceStartup - m_openedAt < OpeningTime)
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT, true);
                return;
            }
            // Safety net: the chest's animation never brought the rewards up, or they're done and the dialog stayed.
            // What the game would have done next, so the dialog can't stay (the rewards are the player's already: the
            // dialog only shows them)
            if (!m_openedWithoutChest && m_dialog.Field<object>("m_boxRewards") == null)
            {
                m_openedWithoutChest = true;
                m_openedAt = Time.realtimeSinceStartup;
                ModLog.Info("Mercenaries season rewards: the chest didn't bring the rewards up; showing them");
                Reflect.Call(m_dialog, "OpenRewards");
                return;
            }
            ModLog.Info("Mercenaries season rewards: closing the dialog");
            Reflect.Call(m_dialog, "AckAndHide");
        }

        private void OpenChest()
        {
            var chest = m_dialog.Field<Hearthstone.UI.Widget>("m_chestWidget");
            if (chest == null)
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT, true);
                return;
            }
            chest.TriggerEvent(ChestClicked);
            if (!ChestOpened)
            {
                // The widget's event didn't reach the dialog: its listener directly (it opens the chest only once)
                Reflect.Call(m_dialog, "ChestEventListener", ChestClicked);
            }
            m_openedAt = Time.realtimeSinceStartup;
            ModLog.Info($"Mercenaries season rewards: chest opened {ChestOpened}");
        }

        public override string GetPopupHelp()
        {
            return ChestOpened ? base.GetPopupHelp() : Words.Format(WordKey.UI_SEASON_END_DIALOG_CHEST_EARNED_HELP, KeyBinding.CONFIRM);
        }
    }

    // "Zone Unlocked", the zone's name and what it says
    internal sealed class MercenariesZoneUnlockReader : MercenariesDialogReader
    {
        private readonly MercenariesZoneUnlockDialog m_dialog;

        internal MercenariesZoneUnlockReader(MercenariesZoneUnlockDialog dialog)
        {
            m_dialog = dialog;
        }

        internal override void Read()
        {
            Open();
            Say(GameStrings.Get("GLUE_LETTUCE_ZONE_UNLOCK_HEADER"));
            var info = m_dialog.Field<MercenariesZoneUnlockDialog.Info>("m_info");
            var zone = info != null ? GameDbf.LettuceBountySet.GetRecord(info.m_zoneId) : null;
            if (zone != null)
            {
                Say(zone.Name);
                Say(zone.UnlockPopupText);
            }
            Say(Sayings.PRESS_ENTER_TO_CONTINUE);
        }

        protected override void Continue()
        {
            if (m_dialog.m_clickCatcher != null)
            {
                m_dialog.m_clickCatcher.TriggerRelease();
            }
            else
            {
                m_dialog.Hide();
            }
        }
    }
}
