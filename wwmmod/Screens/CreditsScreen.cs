using System;
using System.Collections.Generic;

namespace VI_Millionaire
{
    /// <summary>
    /// The credits roll, turned into something that can be read at the reader's own pace.
    /// </summary>
    /// <remarks>
    /// Found by auditing the main menu against the screens the mod models: Credits sits one
    /// keypress from the top-level menu and had no coverage at all, so choosing it dropped the
    /// player into silence with no indication of what was on screen or how to leave.
    ///
    /// It is presented as a list of lines rather than one announcement. The game scrolls the
    /// credits past at its own speed, which is the one presentation a screen reader cannot follow:
    /// by the time a name has been spoken it has moved on, and there is no way to go back. Split
    /// into lines the player walks it with the arrows, stops where they like, and re-reads
    /// anything with the repeat key.
    /// </remarks>
    public sealed class CreditsScreen : AccessScreen
    {
        public static readonly CreditsScreen Instance = new CreditsScreen();

        private object host;

        private CreditsScreen()
        {
        }

        public override string Name
        {
            get { return Loc.Get(Str.Credits); }
        }

        public override bool StillValid
        {
            get { return GameReflect.IsLive(host); }
        }

        /// <summary>
        /// The game scrolls the credits rather than putting a cursor on them, so there is no
        /// game cursor to collide with and the mod owns the arrows outright.
        /// </summary>
        public override bool OwnsCursor
        {
            get { return true; }
        }

        /// <summary>Escape belongs to the game; it is how the credits are left.</summary>
        public override bool ClosesOnBack
        {
            get { return false; }
        }

        public override IEnumerable<string> ExtraKeyHelp
        {
            get
            {
                yield return "Up and down read the credits one line at a time";
                yield return "Home and End jump to the start and the end. Escape leaves";
            }
        }

        public void OpenOrRefresh(object menuCredit)
        {
            host = menuCredit;

            if (ScreenStack.IsOpen(this)) { Refresh(); return; }
            ScreenStack.Push(this);
        }

        /// <summary>
        /// The game populates the text after the screen starts, so the list is rebuilt when it
        /// arrives rather than being left empty.
        /// </summary>
        public void OnPopulated(object menuCredit)
        {
            host = menuCredit;
            if (!ScreenStack.IsOpen(this)) { OpenOrRefresh(menuCredit); return; }

            int before = Count;
            Refresh();

            // Only worth saying something if the screen went from empty to populated; a refresh
            // that changes nothing should not interrupt whatever the player is reading.
            if (before == 0 && Count > 0) AnnounceOpen();
        }

        public override void Rebuild()
        {
            Items.Clear();
            if (host == null) return;

            string text = GameReflect.TextField(host, "mCredit");
            if (string.IsNullOrEmpty(text)) return;

            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

            for (int i = 0; i < lines.Length; i++)
            {
                string line = MenuHelper.Clean(lines[i]);
                if (string.IsNullOrEmpty(line)) continue;

                Items.Add(new AccessItem
                {
                    Label = line,
                    Tag = i,
                    GameIndex = i
                });
            }
        }

        protected override void AnnounceOpen()
        {
            if (Count == 0)
            {
                Speech.Say(MenuHelper.Join(Name, Loc.Get(Str.NoItems)), SpeechPriority.High);
                return;
            }

            Speech.Say(MenuHelper.Join(Name, DescribeCurrent()), SpeechPriority.High);
        }

        /// <summary>Nothing to push down: the game has no cursor here to move.</summary>
        protected override void ApplySelection(int index)
        {
        }

        protected override void OnReset()
        {
            host = null;
        }
    }
}
