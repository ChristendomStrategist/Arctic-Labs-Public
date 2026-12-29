using System;
using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;
using HearthstoneAccess.Game;
using UnityEngine;

namespace HearthstoneAccess
{
    // Where something on the game board is: what Tab goes by in the list
    internal enum BoardPart
    {
        Pets,
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight,
    }

    // Something on the game board that can be used: a pet, its treat or toy, or what's to click in a corner
    internal abstract class BoardListItem : UiItem
    {
        protected BoardListItem(IUiComponent parent) : base(parent)
        {
        }

        internal abstract BoardPart Part { get; }

        // How many of them there are, for a number to choose one
        internal virtual int Count => 1;

        // Enter, or the number of one of several
        internal abstract void Press(int? number);

        // What Enter does with it, for F1
        internal virtual string EnterHelp => Text.Get("ACCESSIBILITY_REWRITE_BOARD_HELP_CLICK", "Press {0} to click it.", KeyBinding.CONFIRM);

        // In every frame while you're on it
        internal virtual void Update()
        {
        }

        // You moved on, or the list was closed
        internal virtual void LetGo()
        {
        }
    }

    // Everything of one name in one corner: a door, or 4 candles
    internal sealed class BoardThingsItem : BoardListItem
    {
        private readonly BoardClicker m_clicker;
        private readonly BoardPart m_part;
        private readonly string m_name; // null when its makers didn't say what it is
        private List<BoardThing> m_things = new List<BoardThing>();
        private object m_last; // the one that was clicked last

        internal BoardThingsItem(IUiComponent parent, BoardClicker clicker, BoardPart part, string name) : base(parent)
        {
            m_clicker = clicker;
            m_part = part;
            m_name = name;
        }

        internal override BoardPart Part => m_part;

        internal bool HasName => m_name != null;

        internal override int Count => m_things.Count;

        // From left to right
        internal void SetThings(List<BoardThing> things) => m_things = things;

        internal bool Has(object key) => m_things.Any(thing => thing.Key.Equals(key));

        // What it was, now that it goes by another name: the door that was closed
        internal bool Was(BoardThingsItem other) => m_last != null ? other.Has(m_last) : m_things.Any(thing => other.Has(thing.Key));

        internal override List<string> GetLines()
        {
            var lines = new List<string> { Title };
            if (Count > 1)
            {
                lines.Add(Count < 10
                    ? Text.Get("ACCESSIBILITY_REWRITE_BOARD_CHOOSE", "Press a number from 1 to {0} to choose one. 1 is the leftmost.", Count)
                    : Text.Get("ACCESSIBILITY_REWRITE_BOARD_CHOOSE_OF_MANY", "Press a number to choose one of the first ten. 1 is the leftmost, and 0 is the tenth."));
            }
            if (m_things.Any(thing => thing.HasMoreWhenHeld))
            {
                lines.Add(HoldHint);
            }
            return lines;
        }

        internal static string HoldHint => Text.Get("ACCESSIBILITY_REWRITE_BOARD_HOLD", "Hold {0} to keep hold of it.", KeyBinding.CONFIRM);

        private string Title
        {
            get
            {
                string name = m_name ?? CornerName(m_part);
                string several = Count > 1 && m_name != null ? ObjectNames.Plural(m_name) : null;
                return Count <= 1 ? name : several != null ? Count + " " + several : Text.Get("ACCESSIBILITY_REWRITE_BOARD_PLACES", "{0}, {1} places", name, Count);
            }
        }

        private static string CornerName(BoardPart part)
        {
            switch (part)
            {
                case BoardPart.TopLeft: return Text.Get("ACCESSIBILITY_REWRITE_BOARD_TOP_LEFT_CORNER", "Top left corner");
                case BoardPart.TopRight: return Text.Get("ACCESSIBILITY_REWRITE_BOARD_TOP_RIGHT_CORNER", "Top right corner");
                case BoardPart.BottomLeft: return Text.Get("ACCESSIBILITY_REWRITE_BOARD_BOTTOM_LEFT_CORNER", "Bottom left corner");
                default: return Text.Get("ACCESSIBILITY_REWRITE_BOARD_BOTTOM_RIGHT_CORNER", "Bottom right corner");
            }
        }

        internal override void Press(int? number)
        {
            // Without a number they take turns, those that a click does nothing to now left out
            int last = m_things.FindIndex(thing => thing.Key.Equals(m_last));
            var inTurn = m_things.Skip(last + 1).Concat(m_things.Take(last + 1)).ToList();
            var chosen = number is int place ? m_things[place - 1] : inTurn.FirstOrDefault(thing => thing.IsReady) ?? inTurn[0];
            m_last = chosen.Key;
            m_clicker.Click(chosen);
        }
    }

    // Clicks the board's things, one at a time, and says what came of it
    internal sealed class BoardClicker
    {
        private readonly IUiComponent m_parent;
        private ClickWatch m_watch;

        // The mod's mouse, for what only it reaches, and for what can be held: it's put over the thing, its button is down
        // for as long as Enter is, and then it goes back to where it was
        private BoardThing m_underMouse;
        private Vector3 m_point;
        private Vector3 m_before;
        private int m_frame;
        private int m_released;

        internal BoardClicker(IUiComponent parent)
        {
            m_parent = parent;
        }

        internal void Click(BoardThing thing)
        {
            if (m_underMouse != null)
            {
                return;
            }
            bool isReady = thing.IsReady;
            var point = isReady && thing.ForMouse != null ? HitTest.PointOn(thing.ForMouse, thing.Aim) : null;
            if (point != null)
            {
                Watch(null);
                m_underMouse = thing;
                m_point = point.Value;
                m_before = Pointer.AimedPosition;
                m_frame = m_released = 0;
                return;
            }
            var watch = isReady ? new ClickWatch(thing) : null;
            if (isReady && thing.Click())
            {
                Watch(watch);
                return;
            }
            watch?.Stop();
            if (m_watch == null)
            {
                Ui.Output(m_parent, NotReady);
            }
        }

        internal static string NotReady => Text.Get("ACCESSIBILITY_REWRITE_BOARD_NOT_READY", "Not ready yet.");

        private void Watch(ClickWatch watch)
        {
            m_watch?.Stop();
            m_watch = watch;
        }

        internal void Update()
        {
            if (m_underMouse != null)
            {
                MoveMouse();
            }
            string outcome = m_watch?.Update();
            if (outcome == null)
            {
                return;
            }
            var watched = m_watch;
            m_watch = null;
            // Another name says it best: the clam is a "Small clam, open" now
            string name = BoardThings.Find().FirstOrDefault(thing => thing.Key.Equals(watched.Thing.Key))?.Name;
            string said = name != null && name != watched.Name ? name : outcome;
            if (said.Length > 0)
            {
                Ui.Output(m_parent, said);
            }
        }

        // (What's aimed at and pressed in a frame is what the game sees in the next)
        private void MoveMouse()
        {
            const int BEFORE = 2, DOWN = 3, AFTER = 2;
            m_frame++;
            if (m_released > AFTER)
            {
                m_underMouse = null;
                Pointer.MoveToScreenPosition(m_before);
                return;
            }
            Pointer.MoveToScreenPosition(m_point);
            if (m_frame <= BEFORE)
            {
                return;
            }
            if (m_frame == BEFORE + 1)
            {
                Watch(new ClickWatch(m_underMouse));
                foreach (var machine in m_underMouse.Machines)
                {
                    BoardThings.TellWhere(machine, m_underMouse.ForMouse);
                }
            }
            if (m_released == 0 && (m_frame <= BEFORE + DOWN || IsEnterHeld))
            {
                Pointer.HoldButton();
            }
            else
            {
                m_released++;
            }
        }

        internal static bool IsEnterHeld => Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter);

        internal void Stop()
        {
            Watch(null);
            if (m_underMouse != null)
            {
                m_underMouse = null;
                Pointer.MoveToScreenPosition(m_before);
            }
        }
    }

    // The game board itself, which a sighted player can play with while waiting: the pets, with a treat and a toy for your
    // own, and the things in the corners that do something when they're clicked. Shift+B opens it as a list, in your turn
    // or your opponent's: Left/Right go through it, Tab/Shift+Tab from one corner to the next, Up/Down read more about
    // what you're on, and Enter does what a click does. Shift+B or Backspace closes it, and so does any key of the match,
    // which then does what it always does. What's on it changes with every click, so it's looked at again for every key.
    internal sealed class BoardBrowser
    {
        // Where a thing was when it was first seen: some move about
        private sealed class Place
        {
            internal BoardPart Part;
            internal float X;
        }

        private readonly IUiComponent m_parent;
        private readonly Action m_onClose;
        private readonly BoardClicker m_clicker;
        private readonly PetPlay m_pets;
        private readonly Dictionary<object, Place> m_places = new Dictionary<object, Place>();
        private readonly Dictionary<string, BoardThingsItem> m_known = new Dictionary<string, BoardThingsItem>(); // by corner and name
        private List<BoardListItem> m_items = new List<BoardListItem>();
        private BoardListItem m_current;
        private int m_index;
        private bool m_isGone; // there's nothing more to do with what you're on

        // Null, after saying so, when there's nothing on it
        internal static BoardBrowser Open(IUiComponent parent, Action onClose)
        {
            var board = new BoardBrowser(parent, onClose);
            board.Refresh();
            if (board.m_items.Count == 0)
            {
                Ui.Output(parent, Empty);
                return null;
            }
            ModLog.Info($"game board: opened, {board.m_items.Count} things");
            Ui.Output(parent, Text.Get("ACCESSIBILITY_REWRITE_BOARD", "Game board"));
            board.GoTo(0);
            return board;
        }

        private static string Empty => Text.Get("ACCESSIBILITY_REWRITE_BOARD_EMPTY", "There's nothing on this board to click.");

        private BoardBrowser(IUiComponent parent, Action onClose)
        {
            m_parent = parent;
            m_onClose = onClose;
            m_clicker = new BoardClicker(parent);
            m_pets = new PetPlay(parent);
        }

        internal string GetHelp() => Text.Get("ACCESSIBILITY_REWRITE_BOARD_HELP",
            "Use the left and right arrow keys to go through what's on the game board, and the up and down arrow keys to read more about it. {0} Press {1} or {2} to go from one corner to the next. Press {3} or {4} to close the game board.",
            m_current.EnterHelp, KeyBinding.READ_NEXT_VALID_ITEM, KeyBinding.READ_PREV_VALID_ITEM, KeyBinding.BACK, KeyBinding.GAME_BOARD);

        // In every frame. False when it was closed by a key that's for the match.
        internal bool HandleInput()
        {
            m_clicker.Update();
            m_current.Update();
            if (!KeyContext.AnyKeyDown)
            {
                return true;
            }
            if (KeyBinding.GAME_BOARD.IsPressed() || KeyBinding.BACK.IsPressed())
            {
                Close();
                Ui.Output(m_parent, Text.Get("ACCESSIBILITY_REWRITE_BOARD_CLOSED", "Closed the game board."));
                return true;
            }
            if (MatchKeys.AnyDown)
            {
                Close();
                return false;
            }
            Refresh();
            if (m_items.Count == 0) // a fight in Battlegrounds began, say
            {
                Close();
                Ui.Output(m_parent, Empty);
            }
            else if (KeyBinding.READ_NEXT_ITEM.IsPressed())
            {
                GoTo(m_isGone ? Math.Min(m_index, m_items.Count - 1) : m_index + 1); // to what took its place
            }
            else if (KeyBinding.READ_PREV_ITEM.IsPressed())
            {
                GoTo(m_isGone ? Math.Min(Math.Max(m_index - 1, 0), m_items.Count - 1) : m_index - 1);
            }
            else if (KeyBinding.READ_FIRST_ITEM.IsPressed())
            {
                GoTo(0);
            }
            else if (KeyBinding.READ_LAST_ITEM.IsPressed())
            {
                GoTo(m_items.Count - 1);
            }
            else if (KeyBinding.READ_NEXT_VALID_ITEM.IsPressed())
            {
                GoToPart(1);
            }
            else if (KeyBinding.READ_PREV_VALID_ITEM.IsPressed())
            {
                GoToPart(-1);
            }
            else if (m_isGone)
            {
                if (KeyBinding.CONFIRM.IsPressed() || KeyBinding.READ_NEXT_LINE.IsPressed() || KeyBinding.READ_PREV_LINE.IsPressed())
                {
                    Ui.Output(m_parent, Text.Get("ACCESSIBILITY_REWRITE_BOARD_GONE", "Nothing more to do with it."));
                }
            }
            else if (KeyBinding.CONFIRM.IsPressed())
            {
                m_current.Press(null);
            }
            else if (KeyContext.Down.All(HasNoModifiers) && KeyContext.NumberDown() is int number)
            {
                if (number <= m_current.Count)
                {
                    m_current.Press(number);
                }
                else
                {
                    Ui.Output(m_parent, m_current.GetLine(0)); // it says how many there are now
                }
            }
            else
            {
                m_current.HandlePopupInput();
            }
            return true;
        }

        private static bool HasNoModifiers(KeyPress key) => !key.Shift && !key.Control && !key.Option && !key.Command;

        // ---- What's on it

        private void Refresh()
        {
            m_items = m_pets.Items().Concat(Things()).ToList();
            int index = m_items.IndexOf(m_current);
            if (index < 0 && m_current is BoardThingsItem before)
            {
                index = m_items.FindIndex(item => item is BoardThingsItem now && before.Was(now));
            }
            m_isGone = index < 0;
            if (!m_isGone)
            {
                m_index = index;
                m_current = m_items[index];
            }
        }

        // The things in the corners, from left to right in each. Those of the same name are one item.
        private IEnumerable<BoardListItem> Things()
        {
            var things = BoardThings.Find();
            var middle = BoardThings.Middle();
            foreach (var thing in things.Where(thing => !m_places.ContainsKey(thing.Key)))
            {
                var at = thing.Position;
                bool isLeft = at.x < middle.x;
                m_places[thing.Key] = new Place
                {
                    Part = at.z > middle.z ? (isLeft ? BoardPart.TopLeft : BoardPart.TopRight) : (isLeft ? BoardPart.BottomLeft : BoardPart.BottomRight),
                    X = at.x,
                };
            }
            var items = new List<BoardListItem>();
            foreach (var corner in things.OrderBy(thing => m_places[thing.Key].X).GroupBy(thing => m_places[thing.Key].Part).OrderBy(corner => corner.Key))
            {
                foreach (var same in corner.GroupBy(thing => thing.Name))
                {
                    string key = corner.Key + " " + same.Key;
                    if (!m_known.TryGetValue(key, out var item))
                    {
                        m_known[key] = item = new BoardThingsItem(m_parent, m_clicker, corner.Key, same.Key);
                    }
                    item.SetThings(same.ToList());
                    items.Add(item);
                }
            }
            return items;
        }

        // ---- Going through it

        private void GoTo(int index, bool sayPart = false)
        {
            if (index < 0 || index >= m_items.Count)
            {
                UiOutput.AtEdge();
                return;
            }
            var item = m_items[index];
            if (item != m_current || m_isGone)
            {
                m_clicker.Stop();
                m_current?.LetGo();
            }
            if (sayPart || item.Part != m_current?.Part)
            {
                SayPart(item.Part);
            }
            m_current = item;
            m_index = index;
            m_isGone = false;
            item.Reset();
            Ui.Output(m_parent, UiOutput.MenuOption(item.GetLine(0), index + 1, m_items.Count));
        }

        // (Where you were may have nothing left in it)
        private void GoToPart(int step)
        {
            var parts = m_items.Select(item => item.Part).Distinct().ToList();
            var further = parts.Where(part => step > 0 ? part > m_current.Part : part < m_current.Part).DefaultIfEmpty(step > 0 ? parts.First() : parts.Last());
            var next = step > 0 ? further.First() : further.Last();
            GoTo(m_items.FindIndex(item => item.Part == next), sayPart: true);
        }

        // The corner and how much there is in it. A pet says what it is itself, and so does what has no name but its corner's.
        private void SayPart(BoardPart part)
        {
            var items = m_items.Where(item => item.Part == part).ToList();
            if (items.Any(item => item is BoardThingsItem thing && thing.HasName))
            {
                Ui.Output(m_parent, PartName(part) + ", " + items.Count);
            }
        }

        private static string PartName(BoardPart part)
        {
            switch (part)
            {
                case BoardPart.TopLeft: return Text.Get("ACCESSIBILITY_REWRITE_BOARD_TOP_LEFT", "Top left");
                case BoardPart.TopRight: return Text.Get("ACCESSIBILITY_REWRITE_BOARD_TOP_RIGHT", "Top right");
                case BoardPart.BottomLeft: return Text.Get("ACCESSIBILITY_REWRITE_BOARD_BOTTOM_LEFT", "Bottom left");
                default: return Text.Get("ACCESSIBILITY_REWRITE_BOARD_BOTTOM_RIGHT", "Bottom right");
            }
        }

        // ---- Closing it

        private void Close()
        {
            Drop();
            m_onClose();
        }

        // Without a word: a choice came up, or the match ended
        internal void Drop()
        {
            m_clicker.Stop();
            m_current?.LetGo();
        }
    }
}
