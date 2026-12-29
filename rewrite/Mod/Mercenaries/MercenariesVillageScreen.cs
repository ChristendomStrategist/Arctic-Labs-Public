using Assets;
using Hearthstone;
using Hearthstone.DataModels;
using System;
using System.Collections.Generic;
using UnityEngine;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The Mercenaries village: its buildings as a menu, and what opens over them (the workshop, the travel point, the
    // task board, the training hall, renown)
    class MercenariesVillageScreen : IUiScreen
    {
        private enum State { LOADING, VILLAGE, WORKSHOP, OTHER_POPUP };

        private State m_curState = State.LOADING;

        private LettuceVillage m_village;

        private MercenariesMenu m_menu;

        private string m_menuSignature;

        private LettuceVillagePopupManager.PopupType m_curPopup = LettuceVillagePopupManager.PopupType.INVALID;

        private float m_nextPoll;

        private static MercenariesVillageScreen s_instance = new MercenariesVillageScreen();

        internal static MercenariesVillageScreen Get()
        {
            return s_instance;
        }

        internal void OnVillageReady(LettuceVillage village)
        {
            if (!MercenariesWords.IsSupportEnabled())
            {
                return;
            }
            try
            {
                m_village = village;
                m_clickedAt = -1f;
                Zones.Reset();
                m_curState = State.LOADING;
                m_menu = null;
                m_menuSignature = null;
                ModLog.Detail("Mercenaries village ready");
                Ui.SetScreen(this);
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
        }

        internal void TryRefocus()
        {
            if (m_village != null && m_village.VillageIsReady)
            {
                m_curState = State.LOADING;
                Ui.SetScreen(this);
            }
        }

        private LettuceVillagePopupManager PopupManager => m_village?.Popups();

        private State GetWantedState(out LettuceVillagePopupManager.PopupType popup)
        {
            popup = LettuceVillagePopupManager.PopupType.INVALID;
            if (m_village == null || !m_village.VillageIsReady)
            {
                return State.LOADING;
            }
            var popupManager = PopupManager;
            if (popupManager != null && popupManager.CurrentlyOpenPopup != LettuceVillagePopupManager.PopupType.INVALID)
            {
                popup = popupManager.CurrentlyOpenPopup;
                if (popup == LettuceVillagePopupManager.PopupType.WORKSHOP)
                {
                    var workshop = popupManager.Workshop();
                    return workshop != null && workshop.IsPaying() ? State.LOADING : State.WORKSHOP;
                }
                return State.OTHER_POPUP;
            }
            // On the way out (the Travel Point closes just before the bounties open), the village isn't read again
            if (m_village.IsBusy() || GameUi.Leaving(SceneMgr.Mode.LETTUCE_VILLAGE))
            {
                return State.LOADING;
            }
            return State.VILLAGE;
        }

        private bool OpeningTravelPoint => m_clickedAt >= 0f && m_clickedType == MercenaryBuilding.Mercenarybuildingtype.PVEZONES;

        // Enter can open the Travel Point between two polls. Only the portal or a
        // pending request for it can take a Tab away from normal village navigation.
        private bool DeferTravelTab(float now)
        {
            if (OpeningTravelPoint && now - m_clickedAt >= ClickTimeout)
            {
                Zones.Reset();
                CheckClickAnswered();
            }
            if (KeyContext.Down.Count == 0) return false;
            var current = PopupManager?.CurrentlyOpenPopup ?? LettuceVillagePopupManager.PopupType.INVALID;
            bool atPortal = current == LettuceVillagePopupManager.PopupType.PVE;
            if (current != m_curPopup && (atPortal || OpeningTravelPoint || m_curPopup == LettuceVillagePopupManager.PopupType.PVE))
            {
                m_nextPoll = now;
            }
            if (atPortal) return Zones.DeferTab(current != m_curPopup);
            if (!OpeningTravelPoint) return false;
            if (current == LettuceVillagePopupManager.PopupType.INVALID && Zones.DeferTab(true)) return true;
            // The player moved on or another building answered instead.
            Zones.Reset();
            m_clickedAt = -1f;
            return false;
        }

        public void HandleInput()
        {
            if (m_village == null)
            {
                return;
            }

            try
            {
                if (m_convertPending && KeyContext.Down.Count != 0 && !KeyBinding.CONFIRM.IsPressed())
                    m_convertPending = false;
                float now = Time.realtimeSinceStartup;
                bool deferred = DeferTravelTab(now);
                if (now >= m_nextPoll)
                {
                    m_nextPoll = now + 0.25f;
                    var wanted = GetWantedState(out var popup);
                    if (wanted != State.VILLAGE && !(OpeningTravelPoint && wanted == State.LOADING))
                    {
                        m_clickedAt = -1f;
                    }
                    if (wanted != m_curState || popup != m_curPopup)
                    {
                        ModLog.Detail($"Mercenaries village state {m_curState}/{m_curPopup} -> {wanted}/{popup}");
                        if (popup != LettuceVillagePopupManager.PopupType.TASKBOARD)
                        {
                            Tasks.Reset();
                        }
                        if (popup != LettuceVillagePopupManager.PopupType.TRAININGHALL)
                        {
                            Hall.Reset();
                        }
                        if (popup != LettuceVillagePopupManager.PopupType.PVE && !OpeningTravelPoint)
                        {
                            Zones.Reset();
                        }
                        m_convertPending = false;
                        m_curState = wanted;
                        m_curPopup = popup;
                        SetupMenu(true);
                    }
                    else if (m_curState == State.VILLAGE || m_curState == State.WORKSHOP || m_curPopup == LettuceVillagePopupManager.PopupType.PVE ||
                        m_curPopup == LettuceVillagePopupManager.PopupType.TASKBOARD || m_curPopup == LettuceVillagePopupManager.PopupType.TRAININGHALL ||
                        m_curPopup == LettuceVillagePopupManager.PopupType.RENOWNCONVERSION)
                    {
                        if (m_curPopup == LettuceVillagePopupManager.PopupType.TASKBOARD)
                        {
                            Tasks.ClaimWhenOpen(PopupManager);
                        }
                        // Buildings and prices change as the tutorial goes on; keep the menu current without re-reading
                        // it
                        var signature = BuildSignature();
                        if (signature != m_menuSignature)
                        {
                            SetupMenu(TakeReadRequest());
                        }
                    }
                }

                if (deferred) return;
                if (m_curState != State.LOADING)
                {
                    m_menu?.HandlePopupInput();
                }
                if (!OpeningTravelPoint) CheckClickAnswered();
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
        }

        // Whether what changed in the popup that's open is read out: the experience after collecting from the training
        // hall, the Campfire once the game is done with a claim, the travel point's zones once they've come
        private bool TakeReadRequest() => m_curPopup switch
        {
            LettuceVillagePopupManager.PopupType.TRAININGHALL => Hall.TakeReadRequest(PopupManager),
            LettuceVillagePopupManager.PopupType.TASKBOARD => Tasks.TakeReadRequest(PopupManager),
            LettuceVillagePopupManager.PopupType.PVE => Zones.TakeReadRequest(PopupManager?.TravelPoint()),
            _ => false,
        };

        private string BuildSignature()
        {
            var parts = new List<string>();
            if (m_curState == State.VILLAGE)
            {
                foreach (var b in m_village.OpenBuildings())
                {
                    parts.Add(BuildingWords(b));
                }
                parts.Add(m_village.PacksToOpen().ToString());
            }
            else if (m_curState == State.WORKSHOP)
            {
                var workshop = PopupManager?.Workshop();
                if (workshop != null)
                {
                    foreach (var item in workshop.Upgrades())
                    {
                        parts.Add(SpokenText.CombineLines(WorkshopLines(item)));
                    }
                }
            }
            else if (m_curState == State.OTHER_POPUP && m_curPopup == LettuceVillagePopupManager.PopupType.TRAININGHALL)
            {
                parts.Add(Hall.Signature(PopupManager));
            }
            else if (m_curState == State.OTHER_POPUP && m_curPopup == LettuceVillagePopupManager.PopupType.RENOWNCONVERSION)
            {
                var trade = LettuceRenownUtil.GetCurrentRenownTradeData();
                parts.Add($"{trade?.CurrentRenownBalance}|{trade?.CoinConversionCount}|{trade?.CurrentConvertableRenownBalance}");
            }
            else if (m_curState == State.OTHER_POPUP && m_curPopup == LettuceVillagePopupManager.PopupType.TASKBOARD)
            {
                parts.Add(Tasks.Signature(PopupManager));
            }
            else if (m_curState == State.OTHER_POPUP && m_curPopup == LettuceVillagePopupManager.PopupType.PVE)
            {
                parts.Add(Zones.Signature(PopupManager?.TravelPoint()));
            }
            return string.Join("|", parts);
        }

        private void SetupMenu(bool read)
        {
            m_convertPending = false;
            var old = m_menu;
            m_menu = null;
            switch (m_curState)
            {
                case State.VILLAGE:
                    SetupVillageMenu();
                    break;
                case State.WORKSHOP:
                    SetupWorkshopMenu();
                    break;
                case State.OTHER_POPUP:
                    SetupOtherPopupMenu();
                    break;
            }
            m_menuSignature = BuildSignature();
            if (m_menu == null)
            {
                return;
            }
            if (read || old == null)
            {
                m_menu.StartReading(); // (or it had nothing to show until now)
            }
            else
            {
                m_menu.ContinueFrom(old); // something in it changed
            }
        }

        private static string BuildingWords(MercenariesGame.VillageBuilding building) =>
            building.IsNextInTutorial ? $"{building.Name}, {Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BUILDING_NEXT_IN_TUTORIAL", "next in the tutorial")}"
            : building.IsNew ? $"{building.Name}, {Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEW", "new")}"
            : building.Name;

        private void SetupVillageMenu()
        {
            m_menu = new MercenariesMenu(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_VILLAGE", "Mercenaries village"), () => m_village.Leave());

            var hints = m_village.TutorialHints();
            if (hints.Count > 0)
            {
                // Enter goes to the building the tutorial points at
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TUTORIAL", "Tutorial: {0}", string.Join(" ", hints)), () =>
                {
                    foreach (var b in m_village.OpenBuildings())
                    {
                        if (b.IsNextInTutorial)
                        {
                            ClickBuilding(b.Type);
                            return;
                        }
                    }
                });
            }

            else if (!GameUtils.IsMercenariesVillageTutorialComplete())
            {
                // No hint in the village (some steps only show theirs inside a building): point at what's new, the
                // workshop first
                MercenariesGame.VillageBuilding next = null;
                foreach (var b in m_village.OpenBuildings())
                {
                    if (b.IsNew && (next == null || b.Type == MercenaryBuilding.Mercenarybuildingtype.BUILDINGMANAGER))
                    {
                        next = b;
                    }
                }
                if (next != null)
                {
                    var target = next;
                    string what = target.Type == MercenaryBuilding.Mercenarybuildingtype.BUILDINGMANAGER &&
                        !MercenariesGame.IsBuilt(MercenaryBuilding.Mercenarybuildingtype.PVEZONES)
                        ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TUTORIAL_BUILD_TRAVEL_POINT", "build the Travel Point in the Workshop") : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TUTORIAL_GO_TO", "go to the {0}", target.Name);
                    m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TUTORIAL", "Tutorial: {0}", what), () => ClickBuilding(target.Type));
                }
            }

            foreach (var building in m_village.OpenBuildings())
            {
                var b = building;
                m_menu.AddOption(BuildingWords(b), () => ClickBuilding(b.Type));
            }

            int packs = m_village.PacksToOpen();
            if (packs > 0)
            {
                m_menu.AddOption(packs == 1 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_OPEN_PACK", "Open your pack") : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_OPEN_PACKS", "Open your packs, {0}", packs), () => m_village.OpenPacks());
            }

            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_GOLD", "Gold: {0}", MercenariesGame.Gold), () => { });
            m_menu.AddOption(CommonWords.SCREEN_GO_BACK, () => m_village.Leave());
        }

        // A building that doesn't respond is said, not left silent
        private float m_clickedAt = -1f;
        private MercenaryBuilding.Mercenarybuildingtype m_clickedType;
        private const float ClickTimeout = 2f;

        private void CheckClickAnswered()
        {
            if (m_clickedAt < 0f)
            {
                return;
            }
            // A key pressed after the click means you've moved on (or a popup came and went between two checks, as an
            // empty mailbox does): a late "Nothing opened" would be about something else by then
            if (KeyContext.AnyKeyDown && Time.realtimeSinceStartup - m_clickedAt > 0.2f)
            {
                m_clickedAt = -1f;
                return;
            }
            if (Time.realtimeSinceStartup - m_clickedAt < ClickTimeout)
            {
                return;
            }
            m_clickedAt = -1f;
            var scenes = SceneMgr.Get();
            if (m_curState == State.VILLAGE && scenes != null && scenes.GetMode() == SceneMgr.Mode.LETTUCE_VILLAGE && !scenes.IsTransitioning() &&
                PopupManager?.CurrentlyOpenPopup == LettuceVillagePopupManager.PopupType.INVALID)
            {
                ModLog.Info($"mercenaries: village click {m_clickedType} got no answer");
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NOTHING_OPENED", "Nothing opened. Try again."));
            }
        }

        private void ClickBuilding(MercenaryBuilding.Mercenarybuildingtype type)
        {
            Zones.Reset();
            var popups = PopupManager;
            ModLog.Info($"mercenaries: village click {type} (open popup {popups?.CurrentlyOpenPopup}, busy {m_village.IsBusy()})");
            if (type == MercenaryBuilding.Mercenarybuildingtype.PVEZONES && MercenariesTravel.TryGoToActiveMap())
            {
                Ui.Output(this, CommonWords.GLOBAL_LOADING);
                return;
            }
            // (the shop opens over the village without a village popup)
            m_clickedAt = type == MercenaryBuilding.Mercenarybuildingtype.SHOP ? -1f : Time.realtimeSinceStartup;
            m_clickedType = type;
            switch (type)
            {
                case MercenaryBuilding.Mercenarybuildingtype.COLLECTION:
                case MercenaryBuilding.Mercenarybuildingtype.SHOP:
                case MercenaryBuilding.Mercenarybuildingtype.PVP:
                    Ui.Output(this, CommonWords.GLOBAL_LOADING);
                    break;
            }
            m_village.EnterBuilding(type);
        }

        // A building that can be built or upgraded, a line each: its name, what it takes, and what it does
        private static List<string> WorkshopLines(MercenaryVillageWorkshopItemDataModel item)
        {
            var lines = new List<string>();
            lines.Add(item.Title);
            if (item.IsFullyUpgraded)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BUILDING_FULLY_UPGRADED", "fully upgraded"));
            }
            else if (!item.IsAchievementCompleted)
            {
                string progress = item.Quota > 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PROGRESS", "{0} of {1}", item.Progress, item.Quota) : "";
                // The game's description ends with a full stop ("...in the Barrens."), which read as "Barrens., 0 of 1"
                string why = item.AchievementDescription?.Trim().TrimEnd('.');
                lines.Add(string.IsNullOrEmpty(why) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LOCKED", "locked") : string.IsNullOrEmpty(progress) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BUILDING_LOCKED_BECAUSE", "locked: {0}", why) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BUILDING_LOCKED_PROGRESS", "locked: {0}, {1}", why, progress));
            }
            else
            {
                int cost = (int)(item.Price?.Amount ?? 0f);
                if (item.IsNewBuilding)
                {
                    lines.Add(cost > 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BUILD_FOR_GOLD", "Build for {0} gold", cost) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BUILD_FOR_FREE", "Build for free"));
                }
                else
                {
                    lines.Add(cost > 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_UPGRADE_FOR_GOLD", "Upgrade for {0} gold", cost) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_UPGRADE_FOR_FREE", "Upgrade for free"));
                }
                if (!item.CanAffordUpgrade && cost > 0)
                {
                    lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NOT_ENOUGH_GOLD", "not enough gold"));
                }
            }
            if (!string.IsNullOrEmpty(item.TierDescription))
            {
                lines.Add(item.TierDescription);
            }
            else if (!string.IsNullOrEmpty(item.Description))
            {
                lines.Add(item.Description);
            }
            return lines;
        }

        private void SetupWorkshopMenu()
        {
            var workshop = PopupManager?.Workshop();
            if (workshop == null)
            {
                return;
            }
            // Left and right between the buildings, up and down through the one you're on; Backspace closes it
            m_menu = MercenariesMenu.Choice(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_WORKSHOP", "Workshop, {0} gold", MercenariesGame.Gold), ClosePopup);
            var items = workshop.Upgrades();
            foreach (var item in items)
            {
                var it = item;
                m_menu.AddOption(WorkshopLines(it), () => ClickWorkshopItem(it));
            }
            if (items.Count == 0)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NOTHING_TO_BUILD", "Nothing to build right now"), () => { });
            }
        }

        private void ClickWorkshopItem(MercenaryVillageWorkshopItemDataModel item)
        {
            if (item.IsFullyUpgraded)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ALREADY_FULLY_UPGRADED", "Already fully upgraded"));
                return;
            }
            if (!item.IsAchievementCompleted)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NOT_UNLOCKED_YET", "Not unlocked yet"));
                return;
            }
            if (!item.CanAffordUpgrade && (item.Price?.Amount ?? 0f) > 0f)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NOT_ENOUGH_GOLD_TO_BUILD", "You don't have enough gold"));
                return;
            }
            ModLog.Detail($"Mercenaries workshop upgrade {item.Title} tier {item.NextTierId}");
            PopupManager.Workshop().Buy(item);
            m_curState = State.LOADING;
            m_menu = null;
        }

        private void SetupOtherPopupMenu()
        {
            string name;
            switch (m_curPopup)
            {
                case LettuceVillagePopupManager.PopupType.MAILBOX:
                    name = MercenariesGame.BuildingName(MercenaryBuilding.Mercenarybuildingtype.MAILBOX, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MAILBOX", "Mailbox"));
                    break;
                default:
                    name = m_curPopup.ToString();
                    break;
            }
            if (m_curPopup == LettuceVillagePopupManager.PopupType.TASKBOARD)
            {
                SetupTaskBoardMenu();
                return;
            }
            if (m_curPopup == LettuceVillagePopupManager.PopupType.PVE)
            {
                m_menu = Zones.BuildMenu(PopupManager?.TravelPoint(), ClosePopup);
                return;
            }
            if (m_curPopup == LettuceVillagePopupManager.PopupType.TRAININGHALL)
            {
                m_menu = Hall.BuildMenu(PopupManager, ClosePopup);
                return;
            }
            if (m_curPopup == LettuceVillagePopupManager.PopupType.RENOWNCONVERSION)
            {
                SetupRenownConversionMenu();
                return;
            }
            // The mailbox's letters are the game's message window (read by the message popup); this is what's under it
            m_menu = new MercenariesMenu(this, name, ClosePopup);
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_CLOSE", "Close"), ClosePopup);
        }

        private MercenariesTaskBoard m_tasks;

        private MercenariesTrainingHall m_hall;

        private MercenariesTrainingHall Hall => m_hall = m_hall ?? new MercenariesTrainingHall(this, () => SetupMenu(true));

        private MercenariesZonePortal m_zones;

        private MercenariesZonePortal Zones => m_zones = m_zones ?? new MercenariesZonePortal(this);

        private bool m_convertPending;

        // Surplus coins (for mercenaries that need no more) into renown: the game's one button, asked twice here
        // because it can't be undone
        private void SetupRenownConversionMenu()
        {
            m_menu = new MercenariesMenu(this, GameStrings.Get("GLUE_LETTUCE_RENOWN_CONVERSION_TITLE"), ClosePopup);
            var trade = LettuceRenownUtil.GetCurrentRenownTradeData();
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_RENOWN_BALANCE", "{0} renown", trade?.CurrentRenownBalance ?? 0), () => { });
            int coins = trade?.CoinConversionCount ?? 0;
            int renown = trade?.CurrentConvertableRenownBalance ?? 0;
            if (coins > 0 && renown > 0)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONVERT_COINS", "Convert {0} surplus coins into {1} renown", coins, renown), () =>
                {
                    var conversion = PopupManager?.Field<LettuceVillageRenownConversion>("m_renownConversion");
                    if (conversion == null || conversion.IsProcessing ||
                        PopupManager?.CurrentlyOpenPopup != LettuceVillagePopupManager.PopupType.RENOWNCONVERSION)
                    {
                        m_convertPending = false;
                        Ui.Output(this, CommonWords.GLOBAL_LOADING);
                        return;
                    }
                    // Recalculate at the button. The server converts every surplus coin,
                    // even if the collection changed while the menu was open.
                    var current = LettuceRenownUtil.GetCurrentRenownTradeData(true);
                    if (current?.CoinConversionCount != coins || current.CurrentConvertableRenownBalance != renown)
                    {
                        SetupMenu(true);
                        return;
                    }
                    if (!m_convertPending)
                    {
                        m_convertPending = true;
                        Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONFIRM_CONVERSION", "Convert {0} surplus coins into {1} renown? This can't be undone. Press {2} again to convert.", coins, renown, KeyBinding.CONFIRM));
                        return;
                    }
                    m_convertPending = false;
                    ModLog.Detail("Mercenaries renown conversion");
                    Reflect.Call(conversion, "OnConvertButtonReleased", new object[] { null });
                });
            }
            else
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_SURPLUS_COINS", "No surplus coins to convert"), () => { });
            }
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_CLOSE", "Close"), ClosePopup);
        }

        private MercenariesTaskBoard Tasks => m_tasks = m_tasks ?? new MercenariesTaskBoard(this, () => SetupMenu(true));

        private void SetupTaskBoardMenu()
        {
            m_menu = Tasks.BuildMenu(PopupManager, ClosePopup);
        }

        private void ClosePopup()
        {
            var popupManager = PopupManager;
            if (popupManager == null)
            {
                return;
            }
            // Not while the server's answer or a reward is on its way: the game leaves it open then
            if (Reflect.Call(popupManager, "CanHidePopup", popupManager.CurrentlyOpenPopup) is false)
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            popupManager.Hide(popupManager.CurrentlyOpenPopup);
        }

        public string GetHelp()
        {
            return m_menu?.GetHelp() ?? "";
        }

        public void OnGainedFocus()
        {
            if (m_village == null)
            {
                return;
            }
            m_curState = GetWantedState(out m_curPopup);
            // Not between two rewards of a claim: the Campfire is read once the game is done with it
            SetupMenu(!(m_curPopup == LettuceVillagePopupManager.PopupType.TASKBOARD && MercenariesTaskBoard.IsBusy(PopupManager)));
        }
    }
}
