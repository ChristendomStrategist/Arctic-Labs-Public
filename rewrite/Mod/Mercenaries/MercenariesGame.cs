using System.Collections.Generic;
using System.Linq;
using Hearthstone;
using Hearthstone.DataModels;
using HearthstoneAccess.Core;
using PegasusLettuce;
using UnityEngine;
using Building = Assets.MercenaryBuilding.Mercenarybuildingtype;
using TutorialEvent = Assets.LettuceTutorialVo.LettuceTutorialEvent;

namespace HearthstoneAccess
{
    // What the Mercenaries screens ask of the game's village (its buildings, workshop and task board) and bounty map,
    // and what they have it do: mostly things its own buttons and widgets keep to themselves
    internal static class MercenariesGame
    {
        // ---------- The village ----------

        internal class VillageBuilding
        {
            public Building Type;
            public string Name;

            // Something new waits there, or it's where the tutorial goes on (not both)
            public bool IsNew;
            public bool IsNextInTutorial;
        }

        // In the order they're read
        private static readonly Building[] s_buildings =
        {
            Building.BUILDINGMANAGER, Building.COLLECTION, Building.TASKBOARD, Building.PVEZONES,
            Building.SHOP, Building.TRAININGHALL, Building.MAILBOX, Building.PVP,
        };

        private static bool IsBuilt(MercenaryBuildingDbfRecord building)
        {
            var state = LettuceVillageDataUtil.BuildingStates?.Find(s => s.BuildingId == building.ID);
            return state != null && LettuceVillageDataUtil.BuildingIsBuilt(state);
        }

        internal static bool IsBuilt(Building type)
        {
            var building = LettuceVillageDataUtil.GetBuildingRecordByType(type);
            return building != null && IsBuilt(building);
        }

        // The ones you can go into
        internal static List<VillageBuilding> OpenBuildings(this LettuceVillage village)
        {
            var open = new List<VillageBuilding>();
            var onMap = village.Field<Dictionary<Building, LettuceVillage.BuildingReferences>>("m_buildingLookup");
            if (!village.VillageIsReady || onMap == null)
            {
                return open;
            }
            var available = LettuceVillageDataUtil.GetAvailableBuildingsForCurrentFTUEState();
            bool workToDo = village.Field<int>("m_numBuildingsToBuild") > 0 || village.Field<int>("m_numBuildingsToUpgrade") > 0;
            var pointedAt = HelpPopups(village).Where(popup => popup.helpPopup != null).Select(popup => BuildingFor(popup.tutEvent)).ToList();
            var marks = village.Field<MercenaryVillageDataModel>("m_villageDataModel");
            foreach (var type in s_buildings)
            {
                var building = LettuceVillageDataUtil.GetBuildingRecordByType(type);
                if (building == null || !available.Contains(type) || !onMap.TryGetValue(type, out var place) || !(place?.DataModel?.Enabled ?? false)
                    || (type != Building.BUILDINGMANAGER && !IsBuilt(building)))
                {
                    continue;
                }
                var name = building.Name?.GetString();
                bool next = pointedAt.Contains(type);
                open.Add(new VillageBuilding
                {
                    Type = type,
                    Name = string.IsNullOrEmpty(name) ? type.ToString() : name,
                    IsNew = !next && (LettuceVillageDataUtil.GetNotificationStatusForBuilding(type) || HasMark(marks, type) || (type == Building.BUILDINGMANAGER && workToDo)),
                    IsNextInTutorial = next,
                });
            }
            return open;
        }

        // The bubbles the village's tutorial points at a building with
        private static IEnumerable<LettuceVillage.LettuceTutorialNotification> HelpPopups(LettuceVillage village) =>
            (village.Field<List<LettuceVillage.LettuceTutorialNotification>>("m_helpPopups") ?? new List<LettuceVillage.LettuceTutorialNotification>()).Where(popup => popup != null);

        // The game's own mark on a building (LettuceVillage.RefreshNotificationForBuilding): its news, or a step of the
        // tutorial waiting there, such as the Campfire's "View your personal tasks"
        private static bool HasMark(MercenaryVillageDataModel marks, Building type) => marks != null && type switch
        {
            Building.BUILDINGMANAGER => marks.WorkshopHasUpdates,
            Building.COLLECTION => marks.CollectionHasUpdates,
            Building.PVEZONES => marks.ZoneSelectionHasUpdates,
            Building.PVP => marks.ArenaHasUpdates,
            Building.SHOP => marks.ShopHasUpdates,
            Building.TASKBOARD => marks.TaskboardHasUpdates,
            Building.TRAININGHALL => marks.TrainingHallHasUpdates,
            _ => false,
        };

        // The tutorial's step "View your personal tasks": the game marks the Campfire's Mercenary Tasks tab until it's
        // opened (LettuceVillageTaskBoardManager.HandleTutorialPromptsOnOpen)
        internal static bool MercenaryTasksNextInTutorial() =>
            LettuceTutorialUtils.IsEventTypeComplete(TutorialEvent.VILLAGE_TUTORIAL_VIEW_TASKS_POPUP) &&
            !LettuceTutorialUtils.IsEventTypeComplete(TutorialEvent.VILLAGE_TUTORIAL_TASK_COLLECTION_POPUP);

        internal static List<string> TutorialHints(this LettuceVillage village) =>
            HelpPopups(village).Select(popup => TipBubbles.TextOf(popup.helpPopup)).Where(text => !string.IsNullOrWhiteSpace(text)).ToList();

        private static Building BuildingFor(TutorialEvent step)
        {
            var name = step.ToString();
            bool Names(params string[] words) => words.Any(name.Contains);
            // (the Campfire's TASK_COLLECTION before the Tavern's COLLECTION)
            return Names("WORKSHOP", "BUILD_START", "UPGRADE_AVAILABLE") ? Building.BUILDINGMANAGER
                : Names("TASK", "CAMPFIRE") ? Building.TASKBOARD
                : Names("TAVERN", "COLLECTION", "UPGRADE_ABILITY", "MYTHIC") ? Building.COLLECTION
                : Names("TRAVEL", "PVE") ? Building.PVEZONES
                : Names("SHOP", "PACK") ? Building.SHOP
                : Names("MAILBOX") ? Building.MAILBOX
                : Names("TRAINING") ? Building.TRAININGHALL
                : Building.INVALID;
        }

        internal static bool IsBusy(this LettuceVillage village) => village.Field<bool>("m_isBuildingAnimating");

        internal static void EnterBuilding(this LettuceVillage village, Building type)
        {
            village.HideHelpPopups();
            Reflect.Call(village, "ExecuteBuildingClicked", type);
        }

        internal static int PacksToOpen(this LettuceVillage village) => village.Field<MercenaryVillageDataModel>("m_villageDataModel")?.NumPacksAvailable ?? 0;

        internal static void OpenPacks(this LettuceVillage village) => Reflect.Call(village, "ShowPackOpeningScreen");

        internal static void Leave(this LettuceVillage village) => Reflect.Call(village, "ExitScene");

        internal static LettuceVillagePopupManager Popups(this LettuceVillage village) => village.Field<LettuceVillagePopupManager>("m_popupManager");

        internal static LettuceVillageWorkshop Workshop(this LettuceVillagePopupManager popups) => popups.Field<LettuceVillageWorkshop>("m_workshop");

        internal static LettuceVillageZonePortal TravelPoint(this LettuceVillagePopupManager popups) => popups.Field<LettuceVillageZonePortal>("m_zonePortal");

        internal static LettuceVillageTaskBoardManager TaskBoard(this LettuceVillagePopupManager popups) => popups.Field<LettuceVillageTaskBoardManager>("m_taskBoard");

        // The tasks on the board, in its order
        internal static List<MercenaryVillageTaskItemDataModel> Tasks(this LettuceVillageTaskBoardManager board)
        {
            var tasks = new List<MercenaryVillageTaskItemDataModel>();
            if (board.Field<LettuceVillageTaskBoard>("m_taskBoard").Field<object>("m_currentDataModels") is System.Collections.IEnumerable places)
            {
                foreach (var place in places)
                {
                    var task = place.Field<MercenaryVillageTaskItemDataModel>("dataModel");
                    if (task != null)
                    {
                        tasks.Add(task);
                    }
                }
            }
            return tasks;
        }

        // The Campfire's Mercenary Tasks tab (LettuceVillageTaskCollection): each mercenary's own chain of tasks, in the
        // tab's order (ready to claim first, then the furthest along, then the mercenaries with every task done). The
        // first tab only has the story, timed event and daily visitors.
        internal static List<MercenaryVillageTaskItemDataModel> MercenaryTasks(this LettuceVillageTaskBoardManager board)
        {
            var tasks = new List<MercenaryVillageTaskItemDataModel>();
            var collection = board.Field<LettuceVillageTaskCollection>("m_taskCollection");
            var rows = collection?.Field<MercenaryVillageTaskCollectionDataModel>("m_dataModel")?.TaskRows;
            if (rows != null && (rows.Count > 0 || MercenariesSearch.WordsIn(board.TaskSearch()).Length > 0))
            {
                foreach (var row in rows)
                {
                    if (row?.TaskList != null)
                    {
                        tasks.AddRange(row.TaskList.Where(task => task != null));
                    }
                }
                return tasks;
            }
            // Not laid out yet: the tasks as the tab keeps them
            var kept = collection?.Field<List<MercenaryVillageTaskItemDataModel>>("m_currentDataModels");
            if (kept != null)
            {
                tasks.AddRange(kept.Where(task => task != null));
            }
            return tasks;
        }

        internal static CollectionSearch TaskSearch(this LettuceVillageTaskBoardManager board) => board.Field<CollectionSearch>("m_search");

        // Which of the Campfire's two tabs the game shows, and its tab buttons
        internal static bool OnMercenaryTasksTab(this LettuceVillageTaskBoardManager board) =>
            board.Field<object>("m_currentTab")?.ToString() == "Collection";

        internal static void ShowTab(this LettuceVillageTaskBoardManager board, bool mercenaryTasks) =>
            Reflect.Call(board, mercenaryTasks ? "OnTaskCollectionTabClicked" : "OnTaskBoardTabClicked", new object[] { null });

        // A building's name, as the village shows it
        internal static string BuildingName(Building type, string fallback)
        {
            var name = LettuceVillageDataUtil.GetBuildingRecordByType(type)?.Name?.GetString();
            return string.IsNullOrEmpty(name) ? fallback : name;
        }

        // ---------- The workshop ----------

        internal static long Gold => Blizzard.T5.Services.ServiceManager.TryGet<CurrencyManager>(out var currencies) ? currencies.GetBalance(CurrencyType.GOLD) : 0;

        // What can be built or upgraded
        internal static List<MercenaryVillageWorkshopItemDataModel> Upgrades(this LettuceVillageWorkshop workshop)
        {
            var upgrades = new List<MercenaryVillageWorkshopItemDataModel>();
            if (Reflect.Call(workshop, "FillBuildingStateList") is System.Collections.IEnumerable buildings)
            {
                foreach (var building in buildings)
                {
                    if (Reflect.Call(workshop, "MakeWorkshopItemDataModel", building, Gold) is MercenaryVillageWorkshopItemDataModel upgrade)
                    {
                        upgrades.Add(upgrade);
                    }
                }
            }
            return upgrades;
        }

        internal static bool IsPaying(this LettuceVillageWorkshop workshop) =>
            workshop.Field<MercenaryVillageWorkshopItemDataModel>("m_buildingBeingUpgraded") != null || (workshop.Field<PurchaseAuthWindow>("m_purchaseAuthView")?.IsShown ?? false);

        internal static void Buy(this LettuceVillageWorkshop workshop, MercenaryVillageWorkshopItemDataModel upgrade) => Reflect.Call(workshop, "UpgradeClicked", upgrade);

        // ---------- The bounty map ----------

        private static LettuceMap Map(LettuceMapDisplay display) => display.Field<LettuceMap>("m_lettuceMap");

        // As the server sent it
        private static PegasusLettuce.LettuceMap MapData(LettuceMapDisplay display) => display.Field<PegasusLettuce.LettuceMap>("m_lettuceMapProto");

        private static LettuceMapNode Stop(LettuceMapDisplay display, int id) => MapData(display)?.Nodes.Find(node => node.NodeId == id);

        private static LettuceMapDisplayDataModel Shown(LettuceMapDisplay display) => Reflect.Call(display, "GetDisplayDataModel") as LettuceMapDisplayDataModel;

        internal static string Turns(this LettuceMapDisplay display, bool showBest)
        {
            var map = Shown(display);
            if (map == null) return "";
            var count = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_RUN_TURNS", "Turns this run, {0}", map.CurrentTurns);
            return showBest && map.FewestTurns > 0
                ? SpokenText.CombineSentences(count, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_RUN_BEST", "Fewest turns, {0}", map.FewestTurns)) : count;
        }

        internal static LettuceBountyDbfRecord Bounty(this LettuceMapDisplay display) =>
            MapData(display) is { } map ? GameDbf.LettuceBounty.GetRecord((int)map.BountyId) : null;

        internal static bool IsReady(this LettuceMapDisplay display) => display.Field<bool>("m_lettuceMapDataInitialized") && Map(display) != null && MapData(display) != null;

        internal static bool IsBusy(this LettuceMapDisplay display) => GameUi.IsOn(display.Field<GameObject>("m_clickBlocker"));

        internal static bool IsComplete(this LettuceMapDisplay display) => display.Field<bool>("m_currentMapIsComplete");

        internal static bool IsWon(this LettuceMapDisplay display) => display.Field<object>("m_currentMapResult")?.ToString() == "WON_MAP";

        internal static bool IsTutorial(this LettuceMapDisplay display) => Reflect.Call(display, "IsCurrentBountyTutorial") is bool tutorial && tutorial;

        // After a stop the map waits for its animations (the card of a new anomaly, the Spirit Healer's light)
        internal static bool IsAnimating(this LettuceMapDisplay display) => display.Field<bool>("m_waitingForVisualControllerState");

        // What the end of that animation does (the visual controller's VISUAL_CONTROLLER_STATE_COMPLETE event)
        internal static void SkipAnimation(this LettuceMapDisplay display) => display.SetField("m_waitingForVisualControllerState", false);

        internal class Anomaly
        {
            public string Id;   // the stop that gave it and its card: the same card can come twice
            public string Card; // its card's id
        }

        // The bounty's anomalies: rules for its fights. A stop can add one (Hot Potato, a Boon, Cursed Treasure).
        internal static List<Anomaly> Anomalies(this LettuceMapDisplay display)
        {
            var anomalies = new List<Anomaly>();
            foreach (var given in MapData(display)?.AnomalyCards ?? new List<LettuceMapAnomalyAssignment>())
            {
                string card = GameUtils.TranslateDbIdToCardId(given.AnomalyCard);
                if (!string.IsNullOrEmpty(card))
                {
                    anomalies.Add(new Anomaly { Id = $"{given.SourceNodeId} {card}", Card = card });
                }
            }
            return anomalies;
        }

        // The card of an anomaly a stop gave you lies over the map until a click anywhere, and the map waits for that
        // (LettuceMapDisplay.DisplayNewlyGrantedAnomalyCards). This is that click, on what the map's layout has there to
        // take it. False while the card is still flying in: the layout switches it on after that.
        internal static bool CloseNewAnomaly(this LettuceMapDisplay display)
        {
            var clickCatcher = GameUi.LayoutPart(display, "SlidingRoot/DisplayController/AnomalyCardGrantManager/ClickCatcher");
            if (clickCatcher == null || !GameUi.IsOn(clickCatcher.gameObject))
            {
                return false;
            }
            GameUi.Press(GameUi.Part<PegUIElement>(clickCatcher));
            return true;
        }

        internal static string BountyName(this LettuceMapDisplay display)
        {
            var bounty = display.Bounty();
            return bounty != null && LettuceVillageDataUtil.TryGetBountyBossData(bounty, out string boss, out _) ? boss : "";
        }

        internal static LettuceTeamDataModel Team(this LettuceMapDisplay display) => Reflect.Call(display, "GetTeamPreviewDataModel") as LettuceTeamDataModel;

        // The stops (the game's "coins")

        internal static List<LettuceMapCoinDataModel> Stops(this LettuceMapDisplay display) =>
            Map(display).Field<List<LettuceMapCoinDataModel>>("m_lettuceCoinDataModels") ?? new List<LettuceMapCoinDataModel>();

        internal static List<LettuceMapCoinDataModel> OpenStops(this LettuceMapDisplay display)
        {
            var map = Map(display);
            return map == null ? new List<LettuceMapCoinDataModel>() : map.GetUnlockedCoinDataModels();
        }

        internal static int RowOf(this LettuceMapDisplay display, int stop) => (int)(Stop(display, stop)?.Row ?? 0);

        // Who you fight there
        internal static List<string> BossNames(this LettuceMapDisplay display, int stop)
        {
            if ((Stop(display, stop)?.BossCard.Count ?? 0) == 0)
            {
                return new List<string>();
            }
            var bosses = Reflect.Call(display, "GetBossCardIdsFromNodeId", stop) as List<string> ?? new List<string>();
            return bosses.Select(id => DefLoader.Get().GetEntityDef(id)).Where(boss => boss != null).Select(boss => boss.GetName()).ToList();
        }

        // Goes there, as a click on its coin and then Play. False, and why, when it can't be played.
        internal static bool Play(this LettuceMapDisplay display, LettuceMapCoinDataModel stop, out string whyNot)
        {
            whyNot = null;
            if (stop.CoinState == LettuceMapNode.NodeState.UNLOCKED)
            {
                LettuceTutorialUtils.FireEvent(TutorialEvent.MAP_ACTIVE_COIN_RELEASED, display.gameObject, stop.NodeTypeId, (int)MapData(display).BountyId);
            }
            Reflect.Call(display, "SelectCoinInternal", stop);
            if (GameDbf.LettuceMapNodeType.GetRecord(stop.NodeTypeId)?.AutoPlay ?? false)
            {
                return true; // choosing it was enough
            }
            if (!(Reflect.Call(display, "ShouldEnablePlayButton") is bool canPlay && canPlay))
            {
                whyNot = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NODE_CANT_PLAY", "This node can't be played right now.");
                return false;
            }
            Reflect.Call(display, "ExecutePlayLogic");
            return true;
        }

        // Treasures to choose from (there can be several rounds of them)

        internal static int TreasureRound(this LettuceMapDisplay display) => display.Field<int>("m_selectedTreasureChoices");

        internal static LettuceTreasureSelectionDataModel TreasureChoice(this LettuceMapDisplay display)
        {
            var rounds = Shown(display)?.TreasureSelectionData;
            int round = display.TreasureRound();
            return display.Field<bool>("m_waitingForTreasureSelection") && display.Field<List<int>>("m_selectedTreasureIndex") != null
                && rounds != null && round >= 0 && round < rounds.Count ? rounds[round] : null;
        }

        internal static void ChooseTreasure(this LettuceMapDisplay display, int index)
        {
            var chosen = display.Field<List<int>>("m_selectedTreasureIndex");
            if (chosen != null)
            {
                chosen[display.TreasureRound()] = index;
            }
            Reflect.Call(display, "OnTreasureChosen");
        }

        // Visitors to choose from

        internal static LettuceVisitorSelectionDataModel VisitorChoice(this LettuceMapDisplay display)
        {
            var choice = Shown(display)?.VisitorSelectionData;
            return display.Field<bool>("m_waitingForVisitorSelectionServerResponse") && choice?.VisitorOptions != null && choice.VisitorOptions.Count > 0 ? choice : null;
        }

        internal static void ChooseVisitor(this LettuceMapDisplay display, int index)
        {
            display.SetField("m_selectedVisitorIndex", index);
            Reflect.Call(display, "OnVisitorChosen");
        }

        // Its buttons

        internal static void Retire(this LettuceMapDisplay display) => Reflect.Call(display, "OnRetireButtonRelease", new object[] { null });

        internal static void GoBack(this LettuceMapDisplay display) => Reflect.Call(display, "OnBackButtonRelease", new object[] { null });

        internal static void FinishRun(this LettuceMapDisplay display) => Reflect.Call(display, "OnEndOfRunButtonRelease", new object[] { null });
    }
}
