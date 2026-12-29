using System;
using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The menus of the Mercenaries screens, with the same keys as the rest of the game. new MercenariesMenu(...) is a
    // menu of places and commands, moved through with up and down. The others are lists of things, as in the rest of the
    // game: left and right between them, each saying its name first, with its details on the lines after it, read with
    // up and down. Choice is choosing one of several things (a treasure, a task, a party). In ByRole (mercenaries) and
    // ByDifficulty (the Travel Point's zones) Tab goes through the groups they come in.
    internal class MercenariesMenu
    {
        // The keys a list answers, whatever is in it
        private static readonly KeyBinding[] s_keys =
        {
            KeyBinding.READ_NEXT_ITEM, KeyBinding.READ_PREV_ITEM, KeyBinding.READ_NEXT_LINE, KeyBinding.READ_PREV_LINE,
            KeyBinding.READ_FIRST_ITEM, KeyBinding.READ_LAST_ITEM, KeyBinding.READ_NEXT_VALID_ITEM, KeyBinding.READ_PREV_VALID_ITEM,
            KeyBinding.CONFIRM,
        };

        // One of them was pressed (while the game is busy, it's answered with "Loading")
        internal static bool KeyPressed() => s_keys.Any(key => key.IsPressed());

        private readonly UiMenu m_upDown;

        private readonly GroupedList m_list;

        // Control+F, where the game has a search box for the list (MercenariesSearch)
        internal Action OnSearch;

        // Tab in a list that has nothing to group by, for the page beside it (the Campfire's other tab)
        internal Action OnTab;

        // A preview belongs to one list item. Reading more lines of that item keeps it active.
        internal Action OnLeaveItem { set => m_list.OnLeaveItem = value; }

        // What those keys do, after the rest of the help
        internal string MoreHelp;

        internal MercenariesMenu(IUiComponent parent, string name, Action goBack)
        {
            m_upDown = new UiMenu(parent, name, goBack);
        }

        private MercenariesMenu(GroupedList list)
        {
            m_list = list;
        }

        internal static MercenariesMenu Choice(IUiComponent parent, string name, Action goBack) =>
            new MercenariesMenu(new GroupedList(parent, name, goBack, null, null));

        // A list whose things are still on their way: "Loading", and again for any of a list's keys
        internal static MercenariesMenu Loading(IUiComponent parent, string name, Action goBack) =>
            new MercenariesMenu(new GroupedList(parent, name, goBack, null, null) { Loading = true });

        // Mercenaries by role: Tab and Shift+Tab go through the roles (Protector, Fighter, Caster: the game's own
        // grouping; the player's choice, 18 December 2026, as the collection's classes go with Tab)
        internal static MercenariesMenu ByRole(IUiComponent parent, string name, Action goBack) =>
            new MercenariesMenu(new GroupedList(parent, name, goBack, RoleOrder, () =>
                Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BY_ROLE_TAB_HELP", "Use the left and right arrow keys to move between mercenaries, and the up and down arrow keys to read the one you're on. Press {0} to change the role. Press {1} to search. Press {2} to select. Press {3} to go back", KeyBinding.READ_NEXT_VALID_ITEM, KeyBinding.GLOBAL_FIND, KeyBinding.CONFIRM, KeyBinding.BACK)));

        // Zones by difficulty: Tab and Shift+Tab go through Normal, Heroic and Mythic
        internal static MercenariesMenu ByDifficulty(IUiComponent parent, string name, Action goBack, int initialSteps) =>
            new MercenariesMenu(new GroupedList(parent, name, goBack, DifficultyOrder, () =>
                Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BY_DIFFICULTY_HELP", "Use the left and right arrow keys to move between zones, and the up and down arrow keys to read the one you're on. Press {0} or {3} to change the difficulty, keeping the same zone if available. Press {1} to select. Press {2} to go back", KeyBinding.READ_NEXT_VALID_ITEM, KeyBinding.CONFIRM, KeyBinding.BACK, KeyBinding.READ_PREV_VALID_ITEM)) { InitialGroupSteps = initialSteps });

        // The game's order, whatever order they come in
        private static int RoleOrder(string name)
        {
            if (name == MercenariesWords.GetRoleName(TAG_ROLE.TANK)) return 0;
            if (name == MercenariesWords.GetRoleName(TAG_ROLE.FIGHTER)) return 1;
            if (name == MercenariesWords.GetRoleName(TAG_ROLE.CASTER)) return 2;
            return 3;
        }

        private static int DifficultyOrder(string name) =>
            Enum.GetValues(typeof(Assets.LettuceBounty.MercenariesBountyDifficulty)).Cast<Assets.LettuceBounty.MercenariesBountyDifficulty>()
                .ToList().FindIndex(difficulty => MercenariesTravel.DifficultyName(difficulty) == name);

        // A thing in one of the list's groups (a mercenary in its role): its name, then its details
        internal void AddInGroup(string group, List<string> lines, Action onClick, int? zoneId = null) =>
            m_list.Add(group, lines, onClick, null, zoneId: zoneId);

        // A command, or a thing said in one line
        internal void AddOption(string text, Action onClick)
        {
            if (m_upDown != null)
            {
                m_upDown.AddOption(text, onClick);
            }
            else
            {
                m_list.Add(null, new List<string> { text }, onClick, null);
            }
        }

        // A thing: its name, then its details (in a menu of commands, all of it in one line). onOpen: what Shift+Enter
        // does with it, as with a card in a deck you're building
        internal void AddOption(List<string> lines, Action onClick, Action onOpen = null, string name = null)
        {
            if (m_upDown != null)
            {
                m_upDown.AddOption(SpokenText.CombineLines(lines.FindAll(line => !string.IsNullOrEmpty(line))), onClick);
            }
            else
            {
                m_list.Add(null, lines, onClick, onOpen, name);
            }
        }

        // The thing just added is where the list starts when it's read out (the mercenary whose details were closed),
        // instead of the first one
        internal void StartHere()
        {
            m_upDown?.SetIndex(m_upDown.GetNumItems() - 1);
            m_list?.StartHere();
        }

        internal bool HandlePopupInput()
        {
            if (OnSearch != null && KeyBinding.GLOBAL_FIND.IsPressed())
            {
                OnSearch();
                return true;
            }
            if (OnTab != null && (KeyBinding.READ_NEXT_VALID_ITEM.IsPressed() || KeyBinding.READ_PREV_VALID_ITEM.IsPressed()))
            {
                OnTab();
                return true;
            }
            return m_upDown != null ? m_upDown.HandlePopupInput() : m_list.HandlePopupInput();
        }

        internal void StartReading()
        {
            if (m_upDown != null)
            {
                m_upDown.StartReading();
            }
            else
            {
                m_list.StartReading();
            }
        }

        // Instead of the old one, which was made again in place because something in it changed while you're in it: the
        // keys go on from the thing you were on (from what's in its place now, if it's gone), and nothing is said. (A menu
        // that hasn't been read out ignores Enter.)
        internal void ContinueFrom(MercenariesMenu old)
        {
            if (m_list != null)
            {
                m_list.ContinueFrom(old?.m_list);
                return;
            }
            m_upDown.SetIndex(Math.Max(0, Math.Min(old?.m_upDown?.GetIndex() ?? 0, m_upDown.GetNumItems() - 1)));
            m_upDown.ContinueSilently();
        }

        // The thing you're on, for a menu made again after what you did there took it away
        internal void ReadCurrent()
        {
            if (m_list != null)
            {
                m_list.ReadCurrent();
            }
            else
            {
                m_upDown.ReadCurrentOption();
            }
        }

        internal string GetHelp()
        {
            string help = m_upDown != null ? m_upDown.GetHelp() : m_list.GetHelp(OnTab == null);
            return string.IsNullOrEmpty(MoreHelp) ? help : SpokenText.CombineSentences(help, MoreHelp);
        }

        // Left and right between things, Home and End the first and last, up and down the lines of the one you're on, Tab
        // and Shift+Tab round the groups they come in, when they come in groups
        private class GroupedList : UiPart
        {
            private class Item
            {
                internal string Group;
                internal int? ZoneId;
                internal string Name; // For first-letter navigation only, without "selected", "empty", etc.
                internal UiTextLines Lines;
                internal Action OnClick;
                internal Action OnOpen;
            }

            private class Group
            {
                internal string Name;
                internal List<Item> Items;
            }

            private readonly string m_name;
            private readonly Action m_goBack;
            private readonly Func<string, int> m_order; // where each group goes, or null in a list without groups
            private readonly Func<string> m_help;
            private readonly List<Item> m_all = new List<Item>();
            private List<Group> m_groups; // made from the things once they're all there
            private Item m_start;
            private int m_group;
            private int m_item;
            private bool m_reading;
            private bool m_hasNames;

            internal bool Loading;
            internal int InitialGroupSteps;
            internal Action OnLeaveItem;

            internal GroupedList(IUiComponent parent, string name, Action goBack, Func<string, int> order, Func<string> help) : base(parent)
            {
                m_name = name;
                m_goBack = goBack;
                m_order = order;
                m_help = help;
            }

            // group: null or empty for a thing in no group (a tutorial line, a mercenary with no role), which is in every
            // group's list, in its place. lines: its name first.
            internal void Add(string group, List<string> lines, Action onClick, Action onOpen, string name = null, int? zoneId = null)
            {
                var shown = lines.FindAll(line => !string.IsNullOrEmpty(line));
                if (shown.Count == 0)
                {
                    shown.Add("");
                }
                name = name?.Trim();
                m_hasNames |= !string.IsNullOrEmpty(name);
                m_all.Add(new Item { Group = group, Name = name, ZoneId = zoneId, Lines = new UiTextLines(m_parent, shown), OnClick = onClick, OnOpen = onOpen });
                m_groups = null;
            }

            internal void StartHere() => m_start = m_all.LastOrDefault();

            private List<Group> Groups => m_groups ?? (m_groups = MakeGroups());

            private List<Group> MakeGroups()
            {
                var names = m_order == null ? new List<string>()
                    : m_all.Select(item => item.Group).Where(group => !string.IsNullOrEmpty(group)).Distinct().OrderBy(m_order).ToList();
                if (names.Count == 0)
                {
                    names.Add(null); // one list of everything
                }
                return names.Select(name => new Group
                {
                    Name = name,
                    Items = m_all.FindAll(item => name == null || item.Group == name || string.IsNullOrEmpty(item.Group)),
                }).ToList();
            }

            private List<Item> Items => Groups[m_group].Items;

            internal bool HandlePopupInput()
            {
                if (Loading && KeyPressed())
                {
                    Output(CommonWords.GLOBAL_LOADING);
                    return true;
                }
                if (KeyBinding.READ_NEXT_ITEM.IsPressed())
                {
                    return ReadItem(m_item + 1);
                }
                if (KeyBinding.READ_PREV_ITEM.IsPressed())
                {
                    return ReadItem(m_item - 1);
                }
                if (KeyBinding.READ_FIRST_ITEM.IsPressed())
                {
                    return ReadItem(0);
                }
                if (KeyBinding.READ_LAST_ITEM.IsPressed())
                {
                    return ReadItem(Items.Count - 1);
                }
                if (KeyBinding.READ_NEXT_VALID_ITEM.IsPressed())
                {
                    return ChangeGroup(1);
                }
                if (KeyBinding.READ_PREV_VALID_ITEM.IsPressed())
                {
                    return ChangeGroup(-1);
                }
                if (KeyBinding.BACK.IsPressed() && m_goBack != null)
                {
                    OnLeaveItem?.Invoke();
                    m_goBack();
                    return true;
                }
                if (!m_reading || m_item >= Items.Count)
                {
                    return false;
                }
                var current = Items[m_item];
                if (KeyBinding.CONFIRM.IsPressed())
                {
                    current.OnClick?.Invoke();
                    return true;
                }
                if (current.OnOpen != null && KeyBinding.EDIT_DECK_ENTER_CRAFTING_MODE.IsPressed())
                {
                    current.OnOpen();
                    return true;
                }
                // Up and Down, Shift+Up and Shift+Down: the one you're on, a line at a time
                if (current.Lines.HandlePopupInput()) return true;
                if (!m_hasNames) return false;
                int index = Letters.Find(Items.Count, m_item, i => Items[i].Name);
                return index >= 0 && ReadItem(index);
            }

            // Its name and where it is in the list; its details are on the lines after the name
            private bool ReadItem(int index)
            {
                if (index < 0 || index >= Items.Count)
                {
                    SilentKeys.AtEdge();
                    return false;
                }
                if (index != m_item) OnLeaveItem?.Invoke();
                m_item = index;
                var lines = Items[index].Lines;
                lines.Reset();
                Output(Sayings.MENU_OPTION(lines.GetLine(0), index + 1, Items.Count));
                return true;
            }

            // Round and round the groups; one with nothing in this list isn't there
            private bool ChangeGroup(int step)
            {
                if (!m_reading || Items.Count == 0) return false;
                if (m_order == null)
                {
                    // Like UiList, Tab wraps round the items of a plain list. Special Tab actions ran first.
                    return ReadItem((m_item + step + Items.Count) % Items.Count);
                }
                if (Groups.Count < 2) return ReadItem(m_item);
                OnLeaveItem?.Invoke();
                MoveGroup(step);
                Output(Groups[m_group].Name);
                return ReadItem(m_item);
            }

            private void MoveGroup(int steps)
            {
                int? zoneId = Items[m_item].ZoneId;
                m_group = (m_group + steps % Groups.Count + Groups.Count) % Groups.Count;
                // The same zone can be in a different position or missing at this difficulty.
                int index = zoneId.HasValue ? Items.FindIndex(item => item.ZoneId == zoneId) : -1;
                m_item = Math.Max(0, index);
            }

            internal void StartReading()
            {
                Output(m_name);
                if (m_all.Count == 0)
                {
                    Output(Loading ? CommonWords.GLOBAL_LOADING : CommonWords.MENU_NO_ITEMS);
                    return;
                }
                if (m_start != null)
                {
                    m_group = Math.Max(0, Groups.FindIndex(group => group.Items.Contains(m_start)));
                    m_item = Items.IndexOf(m_start);
                }
                if (InitialGroupSteps != 0)
                {
                    MoveGroup(InitialGroupSteps);
                    InitialGroupSteps = 0;
                }
                if (Groups[m_group].Name != null)
                {
                    Output(Groups[m_group].Name); // so you know which role you're hearing
                }
                ReadItem(m_item);
                m_reading = true;
            }

            internal void ContinueFrom(GroupedList old)
            {
                m_reading = m_all.Count > 0;
                if (!m_reading || old == null || old.m_all.Count == 0)
                {
                    return;
                }
                string group = old.Groups[old.m_group].Name;
                string name = old.Items[old.m_item].Lines.GetLine(0);
                m_group = Groups.FindIndex(g => g.Name == group);
                m_group = m_group < 0 ? Math.Min(old.m_group, Groups.Count - 1) : m_group;
                // (of two with one name, such as two Double Bosses, the nearer one)
                var same = Enumerable.Range(0, Items.Count).Where(i => Items[i].Lines.GetLine(0) == name).ToList();
                m_item = same.Count > 0 ? same.OrderBy(i => Math.Abs(i - old.m_item)).First() : Math.Min(old.m_item, Items.Count - 1);
            }

            internal void ReadCurrent()
            {
                if (m_reading)
                {
                    ReadItem(m_item);
                }
            }

            internal string GetHelp(bool defaultTab)
            {
                if (m_all.Count == 0) return Sayings.MENU_NO_ITEMS_HELP;
                if (m_help != null) return m_help();
                string help = Sayings.MENU_HORIZONTAL_HELP(m_goBack != null);
                if (defaultTab)
                {
                    help = SpokenText.CombineSentences(help, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CYCLE_HELP", "Press {0} or {1} to move through the list and wrap at either end", KeyBinding.READ_NEXT_VALID_ITEM, KeyBinding.READ_PREV_VALID_ITEM));
                }
                return m_hasNames ? SpokenText.CombineSentences(help, UiOutput.LettersHelp()) : help;
            }
        }
    }

    // Control+F on a Mercenaries list: the game's own search box for it (the Tavern's, the Training Grounds', the one of
    // the Campfire's Mercenary Tasks), opened as the collection opens its own. What's typed goes to the box, and the list
    // shows everything again until Enter searches (the cm-search hook).
    internal static class MercenariesSearch
    {
        // The box opened last, who opened it, and how its list is read again
        private static CollectionSearch s_box;
        private static IUiComponent s_speaker;
        private static Action s_onSearched;

        internal static void Open(IUiComponent speaker, CollectionSearch box, Action onSearched)
        {
            if (box == null || box.m_background == null)
            {
                ModLog.Info("mercenaries: no search box");
                return;
            }
            ModLog.Info("mercenaries: search box opened");
            s_box = box;
            s_speaker = speaker;
            s_onSearched = onSearched;
            Ui.Output(speaker, Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_SEARCH_PROMPT));
            box.m_background.TriggerRelease();
            box.ClearFilter(false);
        }

        // Enter in the box: the game has searched its own list by now, so the mod's is made again from it and read from
        // the start, after the words that were searched for
        internal static void OnSearched(CollectionSearch box)
        {
            if (box == null || box != s_box || !Ui.IsCurrentlyFocused(s_speaker))
            {
                return;
            }
            string words = WordsIn(box);
            ModLog.Info(words.Length > 0 ? "mercenaries: searched" : "mercenaries: search cleared");
            if (words.Length > 0)
            {
                Ui.Output(s_speaker, words);
            }
            s_onSearched?.Invoke();
        }

        // What the box searches for, or empty
        internal static string WordsIn(CollectionSearch box) => box?.Field<string>("m_text")?.Trim() ?? "";

        // Leaving the list the search was made in: the next one has everything
        internal static void Clear(CollectionSearch box)
        {
            if (WordsIn(box).Length == 0)
            {
                return;
            }
            try
            {
                box.ClearFilter(false);
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
        }
    }
}
