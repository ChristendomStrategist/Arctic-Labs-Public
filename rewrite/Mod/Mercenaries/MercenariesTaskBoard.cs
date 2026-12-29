using System.Linq;
using System;
using System.Collections.Generic;
using Hearthstone;
using Hearthstone.DataModels;
using Assets;
using HearthstoneAccess.Core;
using Hearthstone.UI;
using UnityEngine;

namespace HearthstoneAccess
{
    // The Campfire (the village's task board), with the game's two tabs. The first has the story, timed event and daily
    // visitors and the trade offers; Mercenary Tasks has each mercenary's own chain of tasks, where most of the game's
    // progress is (up to 0.4.0 the mod only read the first tab, so those tasks could never be claimed). Enter on a
    // finished task claims it; on any other it opens the details through the game, as a click does (Shift+Enter opens a
    // finished one's), where a task can be claimed too, or abandoned (the game's own button, which asks first). Used by
    // the village and by the bounty map, whose "task list" stops open the same Campfire.
    internal class MercenariesTaskBoard
    {
        private readonly IUiScreen m_owner;

        // Rebuilds the owner's menu (and reads it)
        private readonly Action m_refresh;

        private MercenaryVillageTaskItemDataModel m_open;

        // A claim in the middle of a mercenary's chain leaves the details open, and once the rewards are closed the game
        // moves them on to the next task (LettuceVillageTaskDetail.OnTaskRewardsDismissed): the claimed task until then,
        // so the menu goes there too
        private int m_claimedInChain;

        // The menu waited while the game was busy, and is read again once it's done
        private bool m_waited;

        // The task whose details were opened from the list, where the list starts when they're closed (after a claim it
        // starts at the top again, where the next ones to claim are)
        private int m_lastTask;

        // The finished task Enter was pressed on in the list, until it's claimed (ClaimWhenOpen): only its details can do
        // it, so the game is asked to open them. Too late for that, they're read, with "Claim" in them.
        private MercenaryVillageTaskItemDataModel m_toClaim;
        private bool m_toClaimOpened;
        private float m_toClaimBy;
        private const float OpenTime = 5f;

        // The last claim was one of those: it ends in the list again, on the next task to claim if there is one
        private bool m_claimedFromList;

        internal MercenariesTaskBoard(IUiScreen owner, Action refresh)
        {
            m_owner = owner;
            m_refresh = refresh;
        }

        private static LettuceVillageTaskBoardManager Manager(LettuceVillagePopupManager popups) => popups?.TaskBoard();

        private static LettuceVillageTaskDetail Detail(LettuceVillagePopupManager popups) => Manager(popups)?.Field<LettuceVillageTaskDetail>("m_taskDetail");

        // Claiming, asking before abandoning, or showing what a claim gave: until then the game won't close the
        // Campfire or take another task
        private static bool Busy(LettuceVillageTaskBoardManager manager) => manager != null && (manager.IsProcessing || manager.IsShowingRewards);

        // The same, for the screen the Campfire is over: read again when it's done (TakeReadRequest), not before
        internal static bool IsBusy(LettuceVillagePopupManager popups) => Busy(Manager(popups));

        private static bool OnMercenaryTasksTab(LettuceVillagePopupManager popups) => Manager(popups)?.OnMercenaryTasksTab() ?? false;

        internal static List<MercenaryVillageTaskItemDataModel> Tasks(LettuceVillagePopupManager popups) =>
            Manager(popups)?.Tasks() ?? new List<MercenaryVillageTaskItemDataModel>();

        private static List<MercenaryVillageTaskItemDataModel> MercenaryTasks(LettuceVillagePopupManager popups) =>
            Manager(popups)?.MercenaryTasks() ?? new List<MercenaryVillageTaskItemDataModel>();

        // The game's search box over the Mercenary Tasks
        private static CollectionSearch SearchBox(LettuceVillagePopupManager popups) => Manager(popups)?.TaskSearch();

        private static string Title() => GameStrings.Get("GLUE_LETTUCE_VILLAGE_TASK_TITLE");

        // The game's name for the second tab (the header of its tutorial about it)
        private static string MercenaryTasksName() => GameStrings.Get("GLUE_MERCENARIES_VILLAGE_TUTORIAL_TASK_COLLECTION_HEADER");

        // What the game writes under that tab: "Mercenaries must be in your party to complete personal tasks!"
        private static string MercenaryTasksTip() => GameStrings.Get(SceneMgr.Get()?.GetMode() == SceneMgr.Mode.LETTUCE_MAP
            ? "GLUE_LETTUCE_VILLAGE_TASK_COLLECTION_MAP_HELPER_TIP" : "GLUE_LETTUCE_VILLAGE_TASK_COLLECTION_HELPER_TIP");

        internal string Signature(LettuceVillagePopupManager popups)
        {
            var parts = new List<string> { m_open?.TaskId.ToString() ?? "", Busy(Manager(popups)) ? "busy" : m_toClaim != null ? "claiming" : "", OnMercenaryTasksTab(popups) ? "tasks tab" : "" };
            if (m_claimedInChain != 0)
            {
                parts.Add(Detail(popups)?.CurrentTaskData?.TaskId.ToString() ?? "");
            }
            foreach (var task in Tasks(popups).Concat(MercenaryTasks(popups)))
            {
                parts.Add($"{task.TaskId}{task.Progress}{task.TaskStatus}");
            }
            return string.Join("|", parts);
        }

        // Once, when the game is done with a claim or a question: the Campfire is read again where the game left it
        internal bool TakeReadRequest(LettuceVillagePopupManager popups)
        {
            if (!m_waited || m_toClaim != null || Busy(Manager(popups)))
            {
                return false;
            }
            m_waited = false;
            return true;
        }

        // Closing the Campfire forgets the open task
        internal void Reset()
        {
            m_open = null;
            m_claimedInChain = 0;
            m_waited = false;
            m_lastTask = 0;
            m_toClaim = null;
            m_claimedFromList = false;
        }

        // Tab goes to the other tab, as it goes from one part of the collection to the next
        private void TabGoesTo(MercenariesMenu menu, LettuceVillagePopupManager popups, bool mercenaryTasks)
        {
            menu.OnTab = () => ShowTab(popups, mercenaryTasks);
            menu.MoreHelp = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_OTHER_TAB_HELP", "Press {0} to go to {1}", KeyBinding.READ_NEXT_VALID_ITEM, mercenaryTasks ? MercenaryTasksName() : Title());
        }

        internal MercenariesMenu BuildMenu(LettuceVillagePopupManager popups, Action close)
        {
            if (Busy(Manager(popups)))
            {
                m_waited = true;
                return MercenariesMenu.Loading(m_owner, Title(), close);
            }
            if (m_toClaim != null)
            {
                return MercenariesMenu.Loading(m_owner, Title(), () => CloseDetail(popups));
            }
            // Read now (the screen came back from the game's rewards or question): not again when the poll sees it
            m_waited = false;
            FollowChain(popups);
            if (m_open != null)
            {
                return DetailMenu(popups);
            }
            if (OnMercenaryTasksTab(popups))
            {
                return MercenaryTasksMenu(popups);
            }
            // Left and right, as the journal's quests: the Mercenary Tasks tab first, then the visitors, each who gives
            // the task, then its title (with its place in the visitor's chain), how far it is, what it asks, its reward
            // and when a timed event ends, a line each. Enter opens it (its buttons); Backspace closes the Campfire
            var menu = MercenariesMenu.Choice(m_owner, Title(), close);
            TabGoesTo(menu, popups, true);
            var tabLines = new List<string> { MercenariesGame.MercenaryTasksNextInTutorial()
                ? $"{MercenaryTasksName()}, {Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BUILDING_NEXT_IN_TUTORIAL", "next in the tutorial")}" : MercenaryTasksName() };
            int toClaim = MercenaryTasks(popups).Count(IsDone);
            if (toClaim > 0)
            {
                tabLines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TASKS_TO_CLAIM", "{0} |4(task,tasks) to claim", toClaim));
            }
            tabLines.Add(MercenaryTasksTip());
            menu.AddOption(tabLines, () => ShowTab(popups, true));
            var tasks = Tasks(popups);
            AddTasks(menu, popups, tasks);
            // Then the places still empty, as the game marks them
            var empty = EmptyPlaces(popups);
            foreach (var place in empty)
            {
                menu.AddOption(place, () => { });
            }
            if (tasks.Count == 0 && empty.Count == 0)
            {
                menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_TASKS", "No tasks"), () => { });
            }
            return menu;
        }

        // The Mercenary Tasks tab, in its order: the tasks ready to claim come first. Control+F is the tab's own search
        // box (a mercenary, or words of a task). Backspace goes back to the first tab, as the game's tab button does
        private MercenariesMenu MercenaryTasksMenu(LettuceVillagePopupManager popups)
        {
            var menu = MercenariesMenu.Choice(m_owner, MercenaryTasksName(), () => ShowTab(popups, false));
            TabGoesTo(menu, popups, false);
            var search = SearchBox(popups);
            menu.OnSearch = () => MercenariesSearch.Open(m_owner, search, m_refresh);
            menu.MoreHelp = SpokenText.CombineSentences(menu.MoreHelp, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SEARCH_HELP", "Press {0} to search", KeyBinding.GLOBAL_FIND));
            var tasks = MercenaryTasks(popups);
            AddTasks(menu, popups, tasks);
            if (tasks.Count == 0 && MercenariesSearch.WordsIn(search).Length == 0) // a search with nothing found says "No items"
            {
                menu.AddOption(new List<string> { Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_TASKS", "No tasks"), MercenaryTasksTip() }, () => { });
            }
            return menu;
        }

        private void AddTasks(MercenariesMenu menu, LettuceVillagePopupManager popups, List<MercenaryVillageTaskItemDataModel> tasks)
        {
            int start = (m_claimedFromList ? tasks.Find(CanClaim)?.TaskId : null) ?? m_lastTask;
            foreach (var task in tasks)
            {
                var lines = new List<string> { task.MercenaryName, TitleLine(task), Status(task), task.Description, RewardLine(task), EventTime(task) };
                if (CanClaim(task))
                {
                    menu.AddOption(lines, () => Claim(popups, task), () => Open(popups, task));
                }
                else
                {
                    menu.AddOption(lines, () => Open(popups, task));
                }
                if (task.TaskId == start)
                {
                    menu.StartHere();
                }
            }
            if (tasks.Exists(CanClaim))
            {
                menu.MoreHelp = SpokenText.CombineSentences(menu.MoreHelp, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CLAIM_HELP",
                    "On a finished task, {0} claims its reward, and {1} opens its details", KeyBinding.CONFIRM, KeyBinding.EDIT_DECK_ENTER_CRAFTING_MODE));
            }
        }

        // The game's tab buttons
        private void ShowTab(LettuceVillagePopupManager popups, bool mercenaryTasks)
        {
            var manager = Manager(popups);
            if (manager == null)
            {
                return;
            }
            ModLog.Detail($"Mercenaries campfire tab {(mercenaryTasks ? "mercenary tasks" : "visitors")}");
            m_lastTask = 0;
            m_claimedFromList = false;
            MercenariesSearch.Clear(SearchBox(popups));
            manager.ShowTab(mercenaryTasks);
            if (manager.OnMercenaryTasksTab() != mercenaryTasks)
            {
                // The game isn't ready for it yet
                Ui.Output(m_owner, CommonWords.GLOBAL_LOADING);
                return;
            }
            m_refresh();
        }

        // The game's "Task 5: title" for a task in a chain (the task's number on its card)
        private static string TitleLine(MercenaryVillageTaskItemDataModel task) =>
            task.TaskChainLength > 1 && !string.IsNullOrEmpty(task.Title)
                ? GameStrings.Format("GLUE_LETTUCE_VILLAGE_TASK_NUMBER", task.TaskChainIndex + 1, task.Title)
                : task.Title;

        // "Ends in 2d 5h" for a timed event's visitor
        private static string EventTime(MercenaryVillageTaskItemDataModel task) =>
            task.IsTimedEvent && !string.IsNullOrEmpty(task.RemainingEventTime) ? task.RemainingEventTime.Replace("\n", " ") : null;

        // The board's empty places, in its order and words (LettuceVillageTaskBoard.RefreshVisuals): a new story
        // visitor or timed event coming soon, a new visitor tomorrow. A locked place is only a picture.
        private static List<string> EmptyPlaces(LettuceVillagePopupManager popups)
        {
            var places = new List<string>();
            var board = Manager(popups)?.Field<LettuceVillageTaskBoard>("m_taskBoard")?.Field<MercenaryVillageTaskBoardDataModel>("m_dataModel");
            if (board?.TaskListRow == null)
            {
                return places;
            }
            foreach (var row in board.TaskListRow)
            {
                if (row?.TaskList == null)
                {
                    continue;
                }
                foreach (var item in row.TaskList)
                {
                    var key = item?.TaskStyle switch
                    {
                        LettuceVillageTaskBoard.TaskStyle.VACANT => "GLUE_LETTUCE_VILLAGE_TASK_VACANT",
                        LettuceVillageTaskBoard.TaskStyle.VACANT_CAMPAIGN => "GLUE_LETTUCE_VILLAGE_TASK_VACANT_CAMPAIGN",
                        LettuceVillageTaskBoard.TaskStyle.VACANT_EVENT => "GLUE_LETTUCE_VILLAGE_TASK_VACANT_EVENT",
                        _ => null,
                    };
                    if (key != null)
                    {
                        places.Add(GameStrings.Get(key).Replace("\n", " "));
                    }
                }
            }
            return places;
        }

        // "Reward: ...", or null with no reward
        private string RewardLine(MercenaryVillageTaskItemDataModel task)
        {
            var rewards = new List<string>();
            if (task.RewardList?.Items != null)
            {
                foreach (var item in task.RewardList.Items)
                {
                    var line = new RewardModelItem(m_owner, item).GetLine(0);
                    if (!string.IsNullOrEmpty(line)) rewards.Add(line);
                }
            }
            // The same reward twice (two batches of coins for random mercenaries) is said once with how many times
            var grouped = rewards.GroupBy(r => r).Select(g => g.Count() > 1
                ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_REWARD_TIMES", "{0}, {1} times", g.Key, g.Count()) : g.Key).ToList();
            return grouped.Count > 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TASK_REWARD", "Reward: {0}", string.Join(", ", grouped)) : null;
        }

        private static bool IsDone(MercenaryVillageTaskItemDataModel task) =>
            task.TaskStatus == PegasusLettuce.MercenariesTaskState.Status.COMPLETE ||
            (task.TaskStatus != PegasusLettuce.MercenariesTaskState.Status.CLAIMED && task.ProgressNeeded > 0 && task.Progress >= task.ProgressNeeded);

        // A later task in a mercenary's chain, not reached yet (LettuceVillageDataUtil.GetCurrentTaskStatusForTaskRecord)
        private static bool IsAhead(MercenaryVillageTaskItemDataModel task) =>
            task.TaskStatus == PegasusLettuce.MercenariesTaskState.Status.INVALID && task.TaskChainLength > 1 && !task.IsRenownOffer;

        private static bool CanClaim(MercenaryVillageTaskItemDataModel task) => IsDone(task) && !IsAhead(task) && !task.IsRenownOffer && task.TaskId > 0;

        private static string Status(MercenaryVillageTaskItemDataModel task)
        {
            if (task.TaskStatus == PegasusLettuce.MercenariesTaskState.Status.CLAIMED)
            {
                return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TASK_DONE", "done");
            }
            if (IsAhead(task))
            {
                return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LOCKED", "locked");
            }
            if (IsDone(task))
            {
                return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TASK_COMPLETE", "complete, reward to claim");
            }
            return task.ProgressNeeded > 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PROGRESS", "{0} of {1}", task.Progress, task.ProgressNeeded) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TASK_IN_PROGRESS", "in progress");
        }

        private void Open(LettuceVillagePopupManager popups, MercenaryVillageTaskItemDataModel task)
        {
            if (Manager(popups) == null)
            {
                return;
            }
            ShowDetail(popups, task);
            m_open = task;
            m_lastTask = task.TaskId;
            m_claimedFromList = false;
            m_refresh();
        }

        private static void ShowDetail(LettuceVillagePopupManager popups, MercenaryVillageTaskItemDataModel task)
        {
            var manager = Manager(popups);
            ModLog.Detail($"Mercenaries open task {task.TaskId}");
            // What the game's TASK_CLICKED does, then the detail opens with this task
            manager.SetProperty("LastAcknowledgedTaskData", task);
            popups.HideHelpPopupsInVillage();
            Reflect.Call(manager, "ShowTaskDetail", task);
        }

        // Enter on a finished task in the list
        private void Claim(LettuceVillagePopupManager popups, MercenaryVillageTaskItemDataModel task)
        {
            if (Manager(popups) == null || m_toClaim != null)
            {
                return;
            }
            m_toClaim = task;
            m_toClaimOpened = false;
            m_toClaimBy = Time.realtimeSinceStartup + OpenTime;
            Ui.Output(m_owner, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CLAIMING", "Claiming"));
            ClaimWhenOpen(popups);
        }

        // Called regularly while the Campfire is open. Each step waits until the game's details stand still: opened while
        // they're closing after another task, they'd close again.
        internal void ClaimWhenOpen(LettuceVillagePopupManager popups)
        {
            if (m_toClaim == null)
            {
                return;
            }
            var task = m_toClaim;
            var manager = Manager(popups);
            if (Time.realtimeSinceStartup > m_toClaimBy)
            {
                ModLog.Info($"Mercenaries task {task.TaskId}: its details didn't open in time to claim it");
                m_toClaim = null;
                Open(popups, task);
            }
            else if (Busy(manager) || manager.Field<Widget>("m_taskDetailWidget")?.IsChangingStates == true)
            {
                return;
            }
            else if (!m_toClaimOpened)
            {
                ShowDetail(popups, task);
                m_toClaimOpened = true;
            }
            else if (Detail(popups)?.CurrentTaskData?.TaskId == task.TaskId)
            {
                m_toClaim = null;
                m_open = task;
                m_claimedFromList = true;
                PressButton(popups, "OnDismissButtonRelease", "claim");
            }
        }

        // After a claim in a chain, the details are on whatever task the game moved them to (the same one if the claim
        // failed: the game said why). Claimed from the list, they're closed, and that's where the list starts.
        private void FollowChain(LettuceVillagePopupManager popups)
        {
            if (m_claimedInChain == 0)
            {
                return;
            }
            var current = Detail(popups)?.CurrentTaskData;
            if (current != null && current.TaskId != m_claimedInChain)
            {
                ModLog.Detail($"Mercenaries task {m_claimedInChain} claimed, on to task {current.TaskId}");
                m_open = current;
            }
            m_claimedInChain = 0;
            if (m_claimedFromList)
            {
                m_lastTask = m_open.TaskId;
                m_open = null;
                Reflect.Call(Manager(popups), "DimissTaskDetail");
            }
        }

        private MercenariesMenu DetailMenu(LettuceVillagePopupManager popups)
        {
            var task = m_open;
            // The task is said as a dialog's text is, then its buttons
            var about = new List<string> { string.IsNullOrEmpty(task.Title) ? GameStrings.Get("GLUE_LETTUCE_VILLAGE_TASK_HEADER") : TitleLine(task), task.Description, Status(task) };
            if (!MercenariesGame.IsBuilt(MercenaryBuilding.Mercenarybuildingtype.PVEZONES))
            {
                about.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TASK_NEEDS_TRAVEL_POINT", "Bounties start from the Travel Point, which isn't built yet. Build it in the Workshop."));
            }
            about.Add(RewardLine(task));
            var menu = new MercenariesMenu(m_owner, SpokenText.CombineLines(about.FindAll(line => !string.IsNullOrEmpty(line))), () => CloseDetail(popups));
            if (task.IsRenownOffer)
            {
                // Paid in renown on the server (the game asks first); no shop and no money involved
                int cost = RenownCost(task.TaskId);
                int balance = LettuceRenownUtil.GetCurrentRenownTradeData()?.CurrentRenownBalance ?? 0;
                menu.AddOption(cost > 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TAKE_OFFER_FOR", "Trade for {0} renown, you have {1}", cost, balance) : GameStrings.Get("GLUE_LETTUCE_VILLAGE_CLAIM_OFFER"), () => PressButton(popups, "OnPurchaseButtonRelease", "take offer"));
                menu.AddOption(GameStrings.Get("GLUE_LETTUCE_VILLAGE_DISMISS_TITLE"), () => PressButton(popups, "OnDismissButtonRelease", "turn down offer"));
            }
            // Only the task a visitor is on now: the chain's earlier tasks are done and its later ones not reached. A
            // mercenary's own task is only claimed: abandoning is for visitors on the board (the game's warning says it
            // sends the visitor away)
            else if (CanClaim(task))
            {
                menu.AddOption(GameStrings.Get("GLUE_LETTUCE_VILLAGE_TASK_CLAIM"), () => PressButton(popups, "OnDismissButtonRelease", "claim"));
            }
            else if (task.TaskStatus != PegasusLettuce.MercenariesTaskState.Status.CLAIMED && !IsAhead(task) && task.TaskId > 0
                && task.TaskType != MercenaryVisitor.VillageVisitorType.STANDARD)
            {
                menu.AddOption(GameStrings.Get("GLUE_LETTUCE_VILLAGE_DISMISS_TITLE"), () => PressButton(popups, "OnDismissButtonRelease", "abandon"));
            }
            // A visitor's chain of tasks: the detail's arrows
            // (the game shows them for visitors' standard tasks only; a tutorial chain moves on by itself)
            if (task.TaskType == MercenaryVisitor.VillageVisitorType.STANDARD && task.TaskChainLength > 1)
            {
                if (task.TaskChainIndex + 1 < task.TaskChainLength)
                {
                    menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEXT_TASK", "Next task in the chain, {0} of {1}", task.TaskChainIndex + 2, task.TaskChainLength), () => MoveInChain(popups, "OnNextTaskButtonReleased"));
                }
                if (task.TaskChainIndex > 0)
                {
                    menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PREVIOUS_TASK", "Previous task in the chain, {0} of {1}", task.TaskChainIndex, task.TaskChainLength), () => MoveInChain(popups, "OnPreviousTaskButtonReleased"));
                }
            }
            menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_CLOSE", "Close"), () => CloseDetail(popups));
            return menu;
        }

        private static int RenownCost(int offerId)
        {
            foreach (var offer in LettuceVillageDataUtil.ActiveRenownStates ?? new List<PegasusLettuce.MercenariesRenownOfferData>())
            {
                if (offer.RenownOfferId == offerId)
                {
                    return (int)offer.RenownCost;
                }
            }
            return 0;
        }

        private LettuceVillageTaskDetail OpenDetail(LettuceVillagePopupManager popups)
        {
            var detail = Detail(popups);
            if (m_open == null || detail == null || detail.CurrentTaskData == null || detail.CurrentTaskData.TaskId != m_open.TaskId)
            {
                Ui.Output(m_owner, CommonWords.GLOBAL_LOADING);
                return null;
            }
            return detail;
        }

        // The detail's own buttons: claim a finished task or ask before abandoning one; trade for a renown offer or
        // abandon it (the game asks first)
        private void PressButton(LettuceVillagePopupManager popups, string button, string what)
        {
            var detail = OpenDetail(popups);
            if (detail == null)
            {
                return;
            }
            ModLog.Detail($"Mercenaries task {m_open.TaskId} {what}");
            // Asked before pressing: the game's answer is about the task the details are on
            bool staysOpen = what == "claim" && !detail.ShouldCloseAfterClaim();
            int taskId = m_open.TaskId;
            Reflect.Call(detail, button, new object[] { null });
            // The rewards (or the game's question) come next; the Campfire is read again afterwards
            m_waited = true;
            m_lastTask = 0;
            if (staysOpen)
            {
                m_claimedInChain = taskId;
            }
            else
            {
                m_open = null;
            }
            if (what == "claim" && !m_claimedFromList) // (said already)
            {
                Ui.Output(m_owner, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CLAIMING", "Claiming"));
            }
        }

        private void MoveInChain(LettuceVillagePopupManager popups, string button)
        {
            var detail = OpenDetail(popups);
            if (detail == null)
            {
                return;
            }
            Reflect.Call(detail, button, new object[] { null });
            if (detail.CurrentTaskData != null)
            {
                m_open = detail.CurrentTaskData;
            }
            m_refresh();
        }

        private void CloseDetail(LettuceVillagePopupManager popups)
        {
            var manager = Manager(popups);
            if (manager != null)
            {
                Reflect.Call(manager, "DimissTaskDetail");
            }
            m_open = null;
            m_toClaim = null;
            m_refresh();
        }
    }
}
