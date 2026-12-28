using System;
using System.Collections.Generic;
using VoiceOfTheFrontiers.Game;

namespace VoiceOfTheFrontiers.Access
{
    internal enum ItemKind { Text, Button, Cell, Tab, Checkbox, Slider, Continue, Place, Edit, Group }

    /// <summary>One thing the player can focus: a control to activate or a line of text to hear.</summary>
    internal sealed class AccessItem
    {
        public UiNode Node;
        public string Label;          // the spoken name (already cleaned)
        public string Description;    // the game's tooltip description, if any
        public ItemKind Kind;
        public bool Enabled = true;
        public bool? Checked;         // checkboxes
        public bool IsSelected;       // tabs / selected list rows
        public UiNode Table;          // the CCTableView a cell belongs to
        public int Region;            // panel / list the item belongs to (Tab moves between regions)
        public UiNode Scroller;       // nearest scroll/table view ancestor, for scrolling it into view
        public int TileCol = -1, TileRow = -1;   // map places: the tile to travel to
        public bool InHud;            // part of the always-on HUD (not where focus starts)
        public int RowIdx = -1;       // list rows: the table row index
        public int GridCol = -1;      // grid rows (crew cards): the column of this card
        public bool IsCloser;         // a full-screen "click outside to close" area
        public FighterState Fighter;  // crew combat positions: who stands here, for change announcements

        // Ship combat: a readout belonging to one ship ("hull 1930 of 1950"), so a
        // change is said with whose it is and by how much (CombatLayout).
        public string Side;           // CombatLayout.Ours / CombatLayout.Enemy
        public string Stat;           // which readout ("hull"), unique within its side
        public string StatText;       // how a change is said: "hull 1930 of 1950"
        public float StatValue = float.NaN;
        public bool LiveQuiet;        // never announced as it changes (a line another one already says)

        // A card drawn as a name plate over a status plate (the landing zone's tasks):
        // one item. Enter presses the name (it opens the task's window); the status
        // plate does the job at once, and is pressed with shift+Enter.
        public string Status;         // "Fuel tanks full", said after the name
        public UiNode Quick;          // the status plate
        public bool QuickEnabled = true;
        // A list row's bookmark star works the same way: the row says "blue star" when
        // it is starred, and shift+Enter changes the star.
        public bool QuickIsStar;

        // Tree view (ScreenTree): a group heading, or an item with items of its own
        // (a list row and the buttons on it), holds Children; every item knows its Parent.
        public AccessItem Parent;
        public List<AccessItem> Children;
        public int Depth;
        public string GroupKey;       // identity of a group for remembering whether it is open
        public bool StartOpen;        // opened when the screen is first shown (the map's places)

        public bool HasChildren => Children != null && Children.Count > 0;
        public bool Actionable => Kind != ItemKind.Text && Kind != ItemKind.Group;

        /// <summary>A copy under another name (the tree reading a heading and its one line as one).</summary>
        public AccessItem WithLabel(string label)
        {
            var c = (AccessItem)MemberwiseClone();
            c.Label = label;
            c.Parent = null; c.Children = null;
            return c;
        }

        /// <summary>
        /// Identity that survives a re-read of the same screen (node address + label).
        /// A group heading is its group: its name may change (a ship's hull in it).
        /// </summary>
        public string Key => Kind == ItemKind.Group && GroupKey != null ? "grp|" + GroupKey : $"{Node?.Addr:X8}|{Label}";

        public static string FormatNumber(float v) =>
            Math.Abs(v - (float)Math.Round(v)) < 0.01f ? ((int)Math.Round(v)).ToString() : v.ToString("0.##");

        /// <summary>How this item is spoken when focused (without its description or position).</summary>
        public string Speak()
        {
            string label = string.IsNullOrWhiteSpace(Label) ? null : Label.Trim();
            if (!string.IsNullOrWhiteSpace(Status)) label = label == null ? Status : TextUtil.Join(label, Status);
            string role;
            switch (Kind)
            {
                case ItemKind.Button: role = "button"; break;
                case ItemKind.Continue: role = "button"; break;
                case ItemKind.Edit: role = "text field"; break;
                case ItemKind.Tab: role = "tab"; break;
                case ItemKind.Checkbox: role = "checkbox"; break;
                case ItemKind.Slider: role = "slider"; break;
                default: role = null; break;
            }
            string state = null;
            if (Checked.HasValue) state = Checked.Value ? "checked" : "not checked";
            if (Kind == ItemKind.Slider && Node != null)
            {
                bool whole = Math.Abs(Node.SliderMin - Math.Round(Node.SliderMin)) < 0.001 && Math.Abs(Node.SliderMax - Math.Round(Node.SliderMax)) < 0.001;
                state = FormatNumber(whole ? (float)Math.Floor(Node.SliderValue + 0.001f) : Node.SliderValue);
            }
            if (Kind == ItemKind.Tab && IsSelected) state = "selected";
            if (Kind == ItemKind.Cell && IsSelected) state = "selected";
            if (!Enabled) state = state == null ? "unavailable" : state + ", unavailable";

            if (label == null) label = role ?? "item";
            else if (role != null) label = label + ", " + role;
            return state == null ? label : label + ", " + state;
        }
    }
}
