using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone;
using Hearthstone.DataModels;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The village's training hall: its slots, putting a mercenary in (the game's drag and drop), and the slot's own
    // button (collect the experience, or take the mercenary out; the game asks first when that would lose progress).
    // The experience popup after collecting closes with Enter.
    internal class MercenariesTrainingHall
    {
        private readonly IUiScreen m_owner;

        private readonly Action m_refresh;

        // The empty slot a mercenary is being chosen for, or -1
        private int m_choosingFor = -1;

        internal MercenariesTrainingHall(IUiScreen owner, Action refresh)
        {
            m_owner = owner;
            m_refresh = refresh;
        }

        private static LettuceVillageTrainingHall Hall(LettuceVillagePopupManager popups) => popups?.Field<LettuceVillageTrainingHall>("m_trainingHall");

        private static LettuceTrainingHallPopupDataModel Data(LettuceVillageTrainingHall hall) => hall?.Field<LettuceTrainingHallPopupDataModel>("m_dataModel");

        internal static bool IsBusy(LettuceVillagePopupManager popups) => Hall(popups)?.IsProcessingUpdate() ?? false;

        private static bool ShowingReward(LettuceVillageTrainingHall hall) => hall != null && hall.Field<bool>("m_isShowingMercenariesExperienceRewards");

        internal void Reset() => m_choosingFor = -1;

        // The game's search box over its list of mercenaries
        private static CollectionSearch SearchBox(LettuceVillageTrainingHall hall) => hall?.m_searchReference?.Object as CollectionSearch;

        private bool m_rewardWasShowing;

        // True once each time the experience popup appears or goes away
        internal bool TakeReadRequest(LettuceVillagePopupManager popups)
        {
            bool showing = ShowingReward(Hall(popups));
            bool changed = showing != m_rewardWasShowing;
            m_rewardWasShowing = showing;
            return changed;
        }

        internal string Signature(LettuceVillagePopupManager popups)
        {
            var hall = Hall(popups);
            var data = Data(hall);
            if (data == null)
            {
                return "";
            }
            // Progress is left out: it ticks up while the menu is open. The mercenaries come a few at a time when the
            // building opens, and a search changes them.
            string mercs = m_choosingFor < 0 || data.MercenaryList == null ? "" : string.Join(",", data.MercenaryList.Select(merc => merc?.MercenaryId));
            return $"{m_choosingFor}|{ShowingReward(hall)}|{hall.IsProcessingUpdate()}|{SlotKey(data.Slot1)}|{SlotKey(data.Slot2)}|{mercs}";
        }

        private static string SlotKey(LettuceTrainingHallSlotDataModel slot) =>
            slot == null ? "" : $"{slot.Locked}{slot.SlotIsEmpty}{slot.Mercenary?.MercenaryId}{slot.TrainingIsComplete}{slot.PreparationText != null}";

        // The building's name, as the village shows it
        private static string Name() => MercenariesGame.BuildingName(Assets.MercenaryBuilding.Mercenarybuildingtype.TRAININGHALL,
            Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TRAINING_HALL", "Training Hall"));

        internal MercenariesMenu BuildMenu(LettuceVillagePopupManager popups, Action close)
        {
            var hall = Hall(popups);
            var data = Data(hall);
            if (hall == null || data == null)
            {
                return MercenariesMenu.Loading(m_owner, Name(), close);
            }
            if (ShowingReward(hall))
            {
                return RewardMenu(hall);
            }
            if (m_choosingFor >= 0)
            {
                return ChooseMenu(hall, data);
            }
            // Left and right between the slots, up and down through the one you're on; Backspace closes the building
            var menu = MercenariesMenu.Choice(m_owner, Name(), close);
            AddSlot(menu, hall, data.Slot1, 0);
            AddSlot(menu, hall, data.Slot2, 1);
            return menu;
        }

        private void AddSlot(MercenariesMenu menu, LettuceVillageTrainingHall hall, LettuceTrainingHallSlotDataModel slot, int index)
        {
            if (slot == null)
            {
                return;
            }
            string name = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT", "Slot {0}", index + 1);
            if (slot.Locked)
            {
                string why = GameStrings.Get("GLUE_TRAINING_HALL_BUTTON_LOCKED_TOOLTIP");
                menu.AddOption(new List<string> { Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_LOCKED", "{0}: locked", name), why }, () => Ui.Output(m_owner, why));
                return;
            }
            if (slot.SlotIsEmpty || slot.Mercenary == null)
            {
                menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_EMPTY", "{0}: empty, choose a mercenary to train", name), () =>
                {
                    m_choosingFor = index;
                    m_refresh();
                });
                return;
            }
            var parts = new List<string> { Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_TRAINING", "{0}: {1}, level {2}", name, slot.Mercenary.MercenaryName, slot.Mercenary.MercenaryLevel) };
            string action;
            if (slot.MercIsMaxLevel)
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MAX_LEVEL_ITEM", "max level"));
                action = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_TAKE_OUT", "take out");
            }
            else if (!string.IsNullOrEmpty(slot.PreparationText))
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_PREPARING", "preparing, {0}", slot.PreparationText));
                action = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_TAKE_OUT", "take out");
            }
            else
            {
                parts.Add(slot.TrainingIsComplete ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_EXPERIENCE_FULL", "{0} experience, full", slot.Progress) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_EXPERIENCE", "{0} of {1} experience", slot.Progress, slot.MaxExp));
                action = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_COLLECT", "collect the experience");
            }
            parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_ENTER_TO", "Enter to {0}", action));
            menu.AddOption(parts, () => PressSlot(hall, index));
        }

        private void PressSlot(LettuceVillageTrainingHall hall, int index)
        {
            if (hall.IsProcessingUpdate())
            {
                Ui.Output(m_owner, CommonWords.GLOBAL_LOADING);
                return;
            }
            ModLog.Detail($"Mercenaries training slot {index} pressed");
            Reflect.Call(hall, "OnSlotButtonPressed", index);
        }

        // The mercenaries who can train, in the game's order (the lowest level first): by role, as in the Tavern, with
        // the game's own search box; Backspace goes back to the slots
        private MercenariesMenu ChooseMenu(LettuceVillageTrainingHall hall, LettuceTrainingHallPopupDataModel data)
        {
            int slot = m_choosingFor;
            var search = SearchBox(hall);
            var menu = MercenariesMenu.ByRole(m_owner, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TRAIN_IN_SLOT", "Train in slot {0}", slot + 1), () =>
            {
                LeaveChoosing(hall);
                m_refresh();
            });
            menu.OnSearch = () => MercenariesSearch.Open(m_owner, search, m_refresh);
            int count = 0;
            foreach (var merc in data.MercenaryList)
            {
                var m = merc;
                if (m == null)
                {
                    continue;
                }
                count++;
                bool maxLevel = CollectionManager.Get().GetMercenary(m.MercenaryId)?.IsMaxLevel() ?? false;
                string role = MercenariesWords.GetRoleName(m.MercenaryRole);
                var lines = new List<string>
                {
                    Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NAME_LEVEL", "{0}, level {1}", m.MercenaryName, m.MercenaryLevel),
                    role,
                    maxLevel ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MAX_LEVEL_ITEM", "max level") : null,
                };
                menu.AddInGroup(role, lines, () =>
                {
                    if (maxLevel)
                    {
                        // The game doesn't take one either (LettuceVillageTrainingHall.MercDropped)
                        Ui.Output(m_owner, GameStrings.Get("GLUE_TRAINING_HALL_MAX_LEVEL_MSG"));
                        return;
                    }
                    if (hall.IsProcessingUpdate())
                    {
                        Ui.Output(m_owner, CommonWords.GLOBAL_LOADING); // (the game wouldn't take another one yet)
                        return;
                    }
                    ModLog.Detail($"Mercenaries train {m.MercenaryId} in slot {slot}");
                    hall.PlaceMercenaryInTraining(m.MercenaryId, slot);
                    LeaveChoosing(hall);
                    Ui.Output(m_owner, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TRAINING", "Training {0}", m.MercenaryName));
                });
            }
            if (count == 0 && MercenariesSearch.WordsIn(search).Length == 0) // a search with nothing found says "No items"
            {
                menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NONE_CAN_TRAIN", "No mercenaries can train right now"), () => { });
            }
            return menu;
        }

        private void LeaveChoosing(LettuceVillageTrainingHall hall)
        {
            m_choosingFor = -1;
            MercenariesSearch.Clear(SearchBox(hall));
        }

        private MercenariesMenu RewardMenu(LettuceVillageTrainingHall hall)
        {
            var popup = GameUi.Part<MercenariesTrainingHallExpRewardPopup>(hall.Field<UnityEngine.GameObject>("m_expRewardContainer")?.transform);
            Action dismiss = () =>
            {
                if (popup != null)
                {
                    Reflect.Call(popup, "OnClosed");
                }
            };
            // Left and right, as the game's reward screens: Enter or Backspace closes it
            var menu = MercenariesMenu.Choice(m_owner, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EXPERIENCE_GAINED", "Experience gained"), dismiss);
            foreach (var reward in popup?.Field<List<MercenaryExpRewardData>>("m_mercenaryExpRewards") ?? new List<MercenaryExpRewardData>())
            {
                menu.AddOption(MercenariesWords.ExperienceGained(reward), dismiss);
            }
            menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_CONTINUE", "Continue"), dismiss);
            return menu;
        }
    }
}
