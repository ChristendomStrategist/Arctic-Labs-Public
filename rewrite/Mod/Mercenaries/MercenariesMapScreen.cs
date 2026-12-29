using Hearthstone;
using Hearthstone.DataModels;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The Mercenaries bounty map: the next stop, the anomaly a stop gave you, treasures and visitors to choose, the task
    // board when a stop opens it, and the end of the run
    class MercenariesMapScreen : IUiScreen
    {
        private enum State { LOADING, MAP, ANOMALY, TREASURE, VISITOR, END_OF_RUN, TASKS };

        private State m_curState = State.LOADING;

        private LettuceMapDisplay m_display;

        private MercenariesMenu m_menu;

        private int m_treasureChoiceIndex = -1;
        private int m_confirmChoice = -1;

        private float m_nextPoll;

        private bool m_busyWaitingForGame;

        private MercenariesTaskBoard m_tasks;

        private string m_taskSignature;

        // The anomalies already known. A stop can add one: the game shows its card over the map and waits until it's
        // closed, so it's read then, and Enter closes it.
        private HashSet<string> m_knownAnomalies;
        private MercenariesGame.Anomaly m_newAnomaly;
        private UiTextLines m_newAnomalyLines;

        // When Enter was pressed on it (-1: not). The card can still be flying in; it's closed once it's there.
        private float m_closingAnomaly = -1f;

        // How long the card gets to fly in before the map goes on without it being closed
        private const float AnomalyTime = 4f;

        // When Continue was pressed at the end of the run (-1: not). The game takes a second to open the Campfire or
        // leave, and the map stays as it was until then: it isn't read again, and Continue isn't offered twice.
        private float m_continuedAt = -1f;

        // How long it's waited for before Continue is offered again (the game didn't go on)
        private const float ContinueTime = 8f;

        // Since when the map has waited for an animation after a stop: past 8 seconds Enter moves it on, so the map
        // can't stay on "Loading"
        private float m_animationWaitSince = -1f;
        private bool m_offeredSkip;

        private static MercenariesMapScreen s_instance = new MercenariesMapScreen();

        internal static MercenariesMapScreen Get()
        {
            return s_instance;
        }

        internal void OnMapDisplayStarted(LettuceMapDisplay display)
        {
            if (!MercenariesWords.IsSupportEnabled())
            {
                return;
            }
            try
            {
                m_display = display;
                m_curState = State.LOADING;
                m_menu = null;
                m_treasureChoiceIndex = -1;
                m_busyWaitingForGame = false;
                m_knownAnomalies = null;
                m_newAnomaly = null;
                m_closingAnomaly = -1f;
                m_continuedAt = -1f;
                m_animationWaitSince = -1f;
                m_offeredSkip = false;
                ModLog.Detail("Mercenaries map started");
                Ui.SetScreen(this);
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
        }

        private static bool Leaving => GameUi.Leaving(SceneMgr.Mode.LETTUCE_MAP);

        private State GetWantedState()
        {
            if (m_display == null || !m_display.IsReady())
            {
                return State.LOADING;
            }
            // A "task list" stop opens the village's task board over the map
            if (LettuceVillagePopupManager.Get()?.CurrentlyOpenPopup == LettuceVillagePopupManager.PopupType.TASKBOARD)
            {
                if (m_continuedAt >= 0f)
                {
                    m_continuedAt = Time.realtimeSinceStartup; // the game leaves once the Campfire is closed
                }
                return State.TASKS;
            }
            if (m_display.TreasureChoice() != null)
            {
                return State.TREASURE;
            }
            if (m_display.VisitorChoice() != null)
            {
                return State.VISITOR;
            }
            // After a lost run the game goes on by itself, in the same moment it has finished with the map: how the run
            // ended is said then
            if (m_display.IsComplete() && !m_display.IsWon() && Leaving)
            {
                return State.END_OF_RUN;
            }
            if (m_display.IsBusy())
            {
                return m_newAnomaly != null ? State.ANOMALY : State.LOADING;
            }
            if (m_display.IsComplete())
            {
                bool goingOn = m_continuedAt >= 0f && (Leaving || Time.realtimeSinceStartup - m_continuedAt < ContinueTime);
                return goingOn ? State.LOADING : State.END_OF_RUN;
            }
            return State.MAP;
        }

        public void HandleInput()
        {
            if (m_display == null)
            {
                MercenariesVillageScreen.Get().TryRefocus();
                return;
            }

            try
            {
                if (Time.realtimeSinceStartup >= m_nextPoll)
                {
                    m_nextPoll = Time.realtimeSinceStartup + 0.2f;
                    FindNewAnomaly();
                    var wanted = GetWantedState();
                    WatchAnimationWait(wanted);
                    bool treasureMovedOn = wanted == State.TREASURE && m_display.TreasureRound() != m_treasureChoiceIndex;
                    if (wanted == State.TASKS)
                    {
                        m_tasks?.ClaimWhenOpen(LettuceVillagePopupManager.Get());
                    }
                    string taskSignature = wanted == State.TASKS && m_tasks != null ? m_tasks.Signature(LettuceVillagePopupManager.Get()) : null;
                    if (wanted != m_curState || treasureMovedOn || taskSignature != m_taskSignature)
                    {
                        if (wanted != State.TASKS)
                        {
                            m_tasks?.Reset();
                        }
                        ModLog.Detail($"Mercenaries map state {m_curState} -> {wanted}");
                        // (the Campfire is read again once the game is done with a claim)
                        bool read = wanted != m_curState || treasureMovedOn ||
                            (wanted == State.TASKS && m_tasks != null && m_tasks.TakeReadRequest(LettuceVillagePopupManager.Get()));
                        m_curState = wanted;
                        m_taskSignature = taskSignature;
                        SetupMenuForState(read);
                    }
                }

                if (m_curState == State.ANOMALY)
                {
                    HandleAnomalyInput();
                }
                else if (m_curState != State.LOADING)
                {
                    if (KeyContext.Down.Any() && !KeyBinding.CONFIRM.IsPressed()) m_confirmChoice = -1;
                    m_menu?.HandlePopupInput();
                }
                else if (m_offeredSkip && KeyBinding.CONFIRM.IsPressed())
                {
                    ModLog.Detail("Mercenaries map: the animation after the stop was skipped with Enter");
                    m_offeredSkip = false;
                    m_animationWaitSince = -1f;
                    m_display.SkipAnimation();
                }
                else if (MercenariesMenu.KeyPressed())
                {
                    // The map can be busy for a few seconds after a stop: a key says so
                    Ui.Output(this, CommonWords.GLOBAL_LOADING);
                }
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
        }

        private void FindNewAnomaly()
        {
            if (m_display == null || !m_display.IsReady())
            {
                return;
            }
            var anomalies = m_display.Anomalies();
            m_knownAnomalies = m_knownAnomalies ?? new HashSet<string>(anomalies.Select(anomaly => anomaly.Id));
            foreach (var anomaly in anomalies.Where(anomaly => m_knownAnomalies.Add(anomaly.Id)))
            {
                ModLog.Detail($"Mercenaries map: new anomaly {anomaly.Id}");
                m_newAnomaly = anomaly;
                m_closingAnomaly = -1f;
            }
            if (m_newAnomaly != null && !m_display.IsBusy())
            {
                if (m_curState != State.ANOMALY)
                {
                    Ui.Output(this, SpokenText.CombineLines(NewAnomalyLines())); // it came without its card
                }
                m_newAnomaly = null; // (or the card has been closed)
            }
        }

        private List<string> NewAnomalyLines()
        {
            var lines = MercenariesWords.GetLinesForEntityDef(m_newAnomaly.Card);
            if (lines.Count == 0)
            {
                lines.Add("");
            }
            lines[0] = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEW_ANOMALY", "New anomaly: {0}", lines[0]);
            return lines;
        }

        // Up and Down read the card, Enter or Backspace closes it, and the map goes on
        private void HandleAnomalyInput()
        {
            if (m_closingAnomaly < 0f)
            {
                if (!KeyBinding.CONFIRM.IsPressed() && !KeyBinding.BACK.IsPressed())
                {
                    m_newAnomalyLines?.HandlePopupInput();
                    return;
                }
                m_closingAnomaly = Time.realtimeSinceStartup;
            }
            bool closed = m_display.CloseNewAnomaly();
            if (!closed && Time.realtimeSinceStartup - m_closingAnomaly < AnomalyTime)
            {
                return; // still flying in
            }
            ModLog.Detail($"Mercenaries map: the new anomaly was {(closed ? "closed" : "skipped: its card isn't there")}");
            if (!closed)
            {
                m_display.SkipAnimation();
            }
            m_newAnomaly = null;
            m_curState = State.LOADING;
        }

        private void WatchAnimationWait(State wanted)
        {
            bool waiting = wanted == State.LOADING && m_display != null && m_display.IsBusy() && m_display.IsAnimating();
            if (!waiting)
            {
                m_animationWaitSince = -1f;
                m_offeredSkip = false;
                return;
            }
            if (m_animationWaitSince < 0f)
            {
                m_animationWaitSince = Time.realtimeSinceStartup;
                return;
            }
            if (!m_offeredSkip && Time.realtimeSinceStartup - m_animationWaitSince > 8f)
            {
                m_offeredSkip = true;
                ModLog.Detail("Mercenaries map: still waiting for the animation after the stop");
                Ui.Output(this, Sayings.PRESS_ENTER_TO_CONTINUE);
            }
        }

        private void SetupMenuForState(bool read)
        {
            m_confirmChoice = -1;
            var old = m_menu;
            m_menu = null;
            switch (m_curState)
            {
                case State.MAP:
                    SetupMapMenu();
                    break;
                case State.ANOMALY:
                    m_newAnomalyLines = new UiTextLines(this, NewAnomalyLines());
                    if (read)
                    {
                        Ui.Output(this, SpokenText.CombineLines(m_newAnomalyLines.GetLines()));
                        Ui.Output(this, Sayings.PRESS_ENTER_TO_CONTINUE);
                    }
                    break;
                case State.TREASURE:
                    SetupTreasureMenu();
                    break;
                case State.VISITOR:
                    SetupVisitorMenu();
                    break;
                case State.END_OF_RUN when Leaving:
                    // Nothing to press: the game is on its way
                    if (read)
                    {
                        Ui.Output(this, EndOfRunTitle());
                    }
                    break;
                case State.END_OF_RUN:
                    SetupEndOfRunMenu();
                    break;
                case State.TASKS:
                    var popups = LettuceVillagePopupManager.Get();
                    m_tasks = m_tasks ?? new MercenariesTaskBoard(this, () =>
                    {
                        SetupMenuForState(true);
                        m_taskSignature = m_tasks.Signature(LettuceVillagePopupManager.Get());
                    });
                    m_menu = m_tasks.BuildMenu(popups, () => popups?.Hide(LettuceVillagePopupManager.PopupType.TASKBOARD));
                    break;
                default:
                    if (read && !m_busyWaitingForGame)
                    {
                        Ui.Output(this, CommonWords.GLOBAL_LOADING);
                    }
                    break;
            }

            if (read && m_menu != null)
            {
                m_menu.StartReading();
            }
            else if (!read && m_menu != null)
            {
                m_menu.ContinueFrom(old); // something in it changed
            }
        }

        // A stop, a line each: its name (with the role, for a fight: "Caster Battle"), who's there, and what it does
        private static List<string> StopLines(LettuceMapCoinDataModel stop, LettuceMapDisplay display)
        {
            string name = string.IsNullOrWhiteSpace(stop.HoverTooltipHeader) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NODE", "Node") : stop.HoverTooltipHeader;
            var bosses = display.BossNames(stop.Id);
            string role = MercenariesWords.GetRoleName(GameUtils.GetMercenaryTagRoleFromProtoRole(stop.MercenaryRole));
            return new List<string>
            {
                name,
                bosses.Count > 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ENEMIES", "Enemies: {0}", string.Join(", ", bosses)) : null,
                name.Contains(role) ? null : role,
                stop.HoverTooltipBody,
                Paths(stop, display),
            };
        }

        private static string StopLabel(LettuceMapCoinDataModel coin, LettuceMapDisplay display, List<LettuceMapCoinDataModel> stops)
        {
            int row = display.RowOf(coin.Id);
            int position = 1;
            foreach (var stop in stops)
            {
                if (stop.Id == coin.Id) break;
                if (display.RowOf(stop.Id) == row) ++position;
            }
            return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MAP_POSITION", "{0}, {1}", position, coin.HoverTooltipHeader);
        }

        private static string Paths(LettuceMapCoinDataModel coin, LettuceMapDisplay display)
        {
            if (coin.NeighborIds == null || coin.NeighborIds.Count == 0) return null;
            var stops = display.Stops();
            var names = stops.Where(next => coin.NeighborIds.Contains(next.Id))
                .Select(next => StopLabel(next, display, stops)).ToList();
            return names.Count == 0 ? null : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MAP_PATHS", "Leads to {0}", SpokenText.HumanizeList(names));
        }

        private void SetupMapMenu()
        {
            string bountyName = m_display.BountyName();
            string title = string.IsNullOrEmpty(bountyName) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BOUNTY_MAP", "Bounty map") : bountyName;
            // Left and right between the stops you can go to, up and down through the one you're on; after them the
            // anomalies, and what else there is to do. Backspace goes back.
            m_menu = MercenariesMenu.Choice(this, title, OnGoBack);

            var unlocked = m_display.OpenStops();
            foreach (var coin in unlocked)
            {
                var c = coin;
                m_menu.AddOption(StopLines(c, m_display), () => PlayCoin(c));
            }

            if (unlocked.Count == 0)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NOTHING_TO_PLAY", "Nothing to play right now"), () => { });
            }

            foreach (var anomaly in m_display.Anomalies())
            {
                var lines = MercenariesWords.GetLinesForEntityDef(anomaly.Card);
                if (lines.Count > 0)
                {
                    lines[0] = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ANOMALY", "Anomaly: {0}", lines[0]);
                    m_menu.AddOption(lines, () => { });
                }
            }

            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_READ_WHOLE_MAP", "Read whole map"), ReadWholeMap);
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_READ_TEAM", "Read party"), ReadTeam);
            var turns = m_display.Turns(true);
            if (!string.IsNullOrEmpty(turns)) m_menu.AddOption(turns, () => Ui.Output(this, turns));
            if (m_display.Bounty() is { } bounty)
            {
                var rewards = MercenariesBountyScreen.BossRewards(bounty);
                if (rewards.Count > 0)
                {
                    rewards.Insert(0, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MAP_PRIZES", "Final boss rewards"));
                    m_menu.AddOption(rewards, () => Ui.Output(this, SpokenText.CombineLines(rewards)));
                }
            }
            if (!m_display.IsTutorial())
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_SCREEN_ADVENTURE_SCREEN_ADVENTURE_MENU_RETIRE_OPTION", "Retire"), () => m_display.Retire());
            }
        }

        private void PlayCoin(LettuceMapCoinDataModel coin)
        {
            ModLog.Detail($"Mercenaries map play coin {coin.Id} type {coin.NodeTypeId} state {coin.CoinState}");
            if (!m_display.Play(coin, out string whyNot))
            {
                Ui.Output(this, whyNot);
                return;
            }
            m_busyWaitingForGame = true;
            m_curState = State.LOADING;
            m_menu = null;
            Ui.Output(this, CommonWords.GLOBAL_LOADING);
        }

        private void ReadWholeMap()
        {
            var coins = m_display.Stops();
            if (coins.Count == 0)
            {
                Ui.Output(this, CommonWords.MENU_NO_ITEMS);
                return;
            }

            var byRow = new SortedDictionary<int, List<LettuceMapCoinDataModel>>();
            foreach (var coin in coins)
            {
                int row = m_display.RowOf(coin.Id);
                if (!byRow.ContainsKey(row))
                {
                    byRow[row] = new List<LettuceMapCoinDataModel>();
                }
                byRow[row].Add(coin);
            }

            var lines = new List<string>();
            foreach (var entry in byRow)
            {
                var names = new List<string>();
                foreach (var coin in entry.Value)
                {
                    var heading = $"{StopLabel(coin, m_display, coins)} ({MercenariesWords.GetNodeStateName(coin.CoinState)})";
                    names.Add(SpokenText.CombineSentences(heading, Paths(coin, m_display) ?? ""));
                }
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MAP_STEP", "Step {0}: {1}", entry.Key + 1, string.Join(", ", names)));
            }

            foreach (var line in lines)
            {
                Ui.Output(this, line);
            }
        }

        private void ReadTeam()
        {
            var team = m_display.Team();
            if (team?.MercenaryList == null || team.MercenaryList.Count == 0)
            {
                Ui.Output(this, CommonWords.MENU_NO_ITEMS);
                return;
            }

            foreach (var merc in team.MercenaryList)
            {
                Ui.Output(this, MercenariesWords.DescribeMercenaryDataModel(merc, true));
            }
        }

        private void SetupTreasureMenu()
        {
            var selection = m_display.TreasureChoice();
            m_treasureChoiceIndex = m_display.TreasureRound();
            if (selection == null)
            {
                return;
            }

            string mercName = selection.ChoiceMercenary?.MercenaryName ?? "";
            // The game's title for the choice: pick one, keep or replace the treasure the mercenary has, or upgrade it
            string choice = GameStrings.Get(selection.ChoiceMercenaryHasUpgrade ? "GLUE_LETTUCE_MAP_TREASURE_UPGRADE"
                : selection.ChoiceMercenaryHasTreasure ? "GLUE_LETTUCE_MAP_TREASURE_KEEP" : "GLUE_LETTUCE_MAP_TREASURE_PICK");
            string title = string.IsNullOrEmpty(mercName) ? choice : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TREASURE_CHOICE_FOR", "{0} for {1}", choice, mercName);
            // Left and right, as a dungeon run's treasures: each treasure's name, then its text
            m_menu = MercenariesMenu.Choice(this, title, null);

            // Said as part of the list (spoken before it, the list's title cut it off)
            var held = selection.ChoiceMercenaryTreasure;
            if (selection.ChoiceMercenaryHasTreasure && held != null && selection.TreasureOptions.FirstOrDefault()?.CardId != held.CardId)
            {
                var current = MercenariesWords.GetLinesForCardDataModel(selection.ChoiceMercenaryTreasure);
                if (current.Count > 0)
                {
                    current[0] = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CURRENT_TREASURE", "Current treasure: {0}", current[0]);
                }
                m_menu.AddOption(current, () => { });
            }

            for (int i = 0; i < selection.TreasureOptions.Count; i++)
            {
                int index = i;
                var treasure = selection.TreasureOptions[i];
                var lines = MercenariesWords.GetLinesForCardDataModel(treasure);
                if (lines.Count == 0) continue;
                if (index == 0 && selection.ChoiceMercenaryHasTreasure)
                    lines[0] = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_KEEP_TREASURE", "Keep {0}", lines[0]);
                m_menu.AddOption(lines, () =>
                {
                    if (m_display.TreasureChoice() == selection && m_display.TreasureRound() == m_treasureChoiceIndex &&
                        ConfirmChoice(index, lines[0])) ChooseTreasure(index);
                });
            }
        }

        private bool ConfirmChoice(int index, string name)
        {
            if (m_confirmChoice != index)
            {
                m_confirmChoice = index;
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONFIRM_MAP_CHOICE", "{0}. Press Enter again to confirm", name));
                return false;
            }
            m_confirmChoice = -1;
            return true;
        }

        private void ChooseTreasure(int index)
        {
            ModLog.Detail($"Mercenaries choose treasure {index}");
            m_display.ChooseTreasure(index);
            m_curState = State.LOADING;
            m_menu = null;
            m_treasureChoiceIndex = -1;
        }

        private void SetupVisitorMenu()
        {
            var selection = m_display.VisitorChoice();
            if (selection == null)
            {
                return;
            }

            // Left and right, as a dungeon run's loot: the visitor's name, then the rest
            m_menu = MercenariesMenu.Choice(this, GameStrings.Get("GLUE_LETTUCE_MAP_VISITOR_PICK"), null);
            for (int i = 0; i < selection.VisitorOptions.Count; i++)
            {
                int index = i;
                var merc = selection.VisitorOptions[i];
                var lines = MercenariesWords.GetLinesForMercenaryDataModel(merc, false);
                if (selection.TaskOptions != null && i < selection.TaskOptions.Count && selection.TaskOptions[i] != null)
                {
                    var task = selection.TaskOptions[i];
                    lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_VISITOR_TASK", "Task: {0}", task.Title));
                    lines.Add(task.Description);
                }
                if (lines.Count > 0) m_menu.AddOption(lines, () =>
                {
                    if (m_display.VisitorChoice() == selection && ConfirmChoice(index, lines[0])) ChooseVisitor(index);
                });
            }
        }

        private void ChooseVisitor(int index)
        {
            ModLog.Detail($"Mercenaries choose visitor {index}");
            m_display.ChooseVisitor(index);
            m_curState = State.LOADING;
            m_menu = null;
        }

        private string EndOfRunTitle()
        {
            string bountyName = m_display.BountyName();
            string result = m_display.IsWon() ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BOUNTY_COMPLETE", "Bounty complete") : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BOUNTY_FAILED", "Bounty failed");
            var title = string.IsNullOrEmpty(bountyName) ? result : $"{result}: {bountyName}";
            return m_display.IsWon() ? SpokenText.CombineSentences(title, m_display.Turns(false)) : title;
        }

        private void SetupEndOfRunMenu()
        {
            m_menu = new MercenariesMenu(this, EndOfRunTitle(), null);
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_CONTINUE", "Continue"), () =>
            {
                m_curState = State.LOADING;
                m_menu = null;
                m_continuedAt = Time.realtimeSinceStartup;
                Ui.Output(this, CommonWords.GLOBAL_LOADING);
                m_display.FinishRun();
            });
        }

        private void OnGoBack() => GameUi.PressOnce(this, () => m_display?.GoBack());

        public string GetHelp()
        {
            return m_curState == State.ANOMALY ? SpokenText.CombineSentences(Words.Get(WordKey.GAMEPLAY_READ_CARD_HELP), Sayings.PRESS_ENTER_TO_CONTINUE)
                : m_menu?.GetHelp() ?? "";
        }

        public void OnGainedFocus()
        {
            if (m_display == null)
            {
                return;
            }
            FindNewAnomaly();
            m_curState = GetWantedState();
            // Not between two rewards of a claim: the Campfire is read once the game is done with it
            SetupMenuForState(!(m_curState == State.TASKS && MercenariesTaskBoard.IsBusy(LettuceVillagePopupManager.Get())));
        }
    }
}
