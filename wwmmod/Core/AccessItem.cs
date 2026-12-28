using System;

namespace VI_Millionaire
{
    /// <summary>
    /// One row of whatever the player is looking at, as the mod models it.
    /// </summary>
    /// <remarks>
    /// This is the heart of the windowless conversion. The old mod had no model at all: it waited
    /// for the game to move its own highlight and then read whichever label happened to be under
    /// it. That meant the mod could only ever describe one item, could never say how many there
    /// were, could not say what was on either side, and went completely silent whenever the game
    /// did not move the highlight it was watching.
    ///
    /// With a model, a screen can answer questions the game's UI never asks: how long is this
    /// list, what is the third entry, which entries are unavailable, what is the value of the one
    /// I am on.
    /// </remarks>
    public sealed class AccessItem
    {
        /// <summary>What the thing is called. Always game text where the game provides it.</summary>
        public string Label = "";

        /// <summary>Its current value, for settings and sliders. Empty for plain entries.</summary>
        public string Value = "";

        /// <summary>Short status such as "purchased" or "already used".</summary>
        public string Status = "";

        /// <summary>Longer text spoken only when the player asks for a description with Space.</summary>
        public string Detail = "";

        /// <summary>False when activating this item would do nothing.</summary>
        public bool Enabled = true;

        /// <summary>Why it is unavailable, spoken instead of a bare "unavailable" when set.</summary>
        public string DisabledReason = "";

        /// <summary>The game object, struct or index this row stands for.</summary>
        public object Tag;

        /// <summary>Index into the game's own collection, which is not always the display order.</summary>
        public int GameIndex = -1;

        /// <summary>Runs when the player presses Enter. Null means the screen handles activation.</summary>
        public Action Activate;

        public AccessItem()
        {
        }

        public AccessItem(string label)
        {
            Label = label ?? "";
        }

        /// <summary>
        /// The full focus announcement: label, value, status, position.
        /// </summary>
        /// <remarks>
        /// Position comes last and may be empty, so it is joined rather than concatenated —
        /// a player who turned positions off should not hear a dangling full stop.
        /// </remarks>
        public string Describe(int displayIndex, int total)
        {
            string status = Status;
            if (!Enabled && string.IsNullOrEmpty(status))
            {
                status = string.IsNullOrEmpty(DisabledReason)
                    ? Loc.Get(Str.Unavailable)
                    : DisabledReason;
            }

            string head = string.IsNullOrEmpty(Value) ? Label : Label + ": " + Value;
            return MenuHelper.Join(head, status, MenuHelper.FormatPosition(displayIndex, total));
        }

        /// <summary>Everything known about the item, for the describe key.</summary>
        public string DescribeInFull(int displayIndex, int total)
        {
            return MenuHelper.Join(Describe(displayIndex, total), Detail);
        }

        public override string ToString()
        {
            return MenuHelper.Join(Label, Value, Status);
        }
    }
}
