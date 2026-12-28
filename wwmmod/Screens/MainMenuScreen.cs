using System;
using System.Collections;
using System.Collections.Generic;

namespace VI_Millionaire
{
    /// <summary>
    /// The main menu.
    /// </summary>
    /// <remarks>
    /// The old version patched only <c>MoveInMenu</c> and kept a static "last index" it never
    /// reset. Two consequences, both of which a player meets in the first minute: arriving at the
    /// main menu announced nothing, so there was no confirmation the game had finished loading or
    /// which entry the cursor sat on; and coming back from Options — which restores the cursor to
    /// the entry you left from — announced nothing either, because the index had not changed
    /// since the mod last spoke.
    ///
    /// Opening the screen always announces, and the screen is opened from the menu's own start
    /// callback, so both cases are covered by construction rather than by remembering to reset a
    /// flag.
    /// </remarks>
    public sealed class MainMenuScreen : AccessScreen
    {
        public static readonly MainMenuScreen Instance = new MainMenuScreen();

        private object host;

        /// <summary>The hidden row last announced, so resting on one does not repeat it.</summary>
        private int lastHiddenAnnounced = -1;

        private MainMenuScreen()
        {
        }

        public override string Name
        {
            get { return "Main menu"; }
        }

        public override bool StillValid
        {
            get { return GameReflect.IsLive(host); }
        }

        /// <summary>Escape backs out of the game's menus, not out of the mod's description.</summary>
        public override bool ClosesOnBack
        {
            get { return false; }
        }

        /// <summary>
        /// Opens the main menu, clearing whatever the player came back from.
        /// </summary>
        /// <remarks>
        /// <see cref="ScreenStack.Replace"/> rather than a plain push, because the main menu is
        /// where every other menu leads back to and nothing can still be open underneath it.
        /// Backing out of Options with Backspace showed why: the game left options and started the
        /// main menu, the mod pushed the main menu on top of option screens that had never been
        /// told to close, and from then on the two answered keys and announced over each other.
        ///
        /// Anything the mod failed to close on its own way out gets closed here, which makes the
        /// main menu a reliable place to end up rather than one more layer on a growing stack.
        /// </remarks>
        /// <param name="fromStart">
        /// True when the game said the main menu is starting, which is the only moment it is safe
        /// to clear the stack. The move callback is polled every frame and can run while a
        /// sub-menu is on top, so clearing from there would wipe the screen the player is on.
        /// </param>
        public void OpenOrRefresh(object mainMenu, bool fromStart = false)
        {
            host = mainMenu;

            if (ScreenStack.Top == this) { Refresh(); return; }

            if (fromStart)
            {
                // Nothing can still be open underneath the main menu; it is where every other menu
                // leads back to. Backing out of Options with Backspace showed why this matters —
                // the game left options and started the main menu, the mod pushed the main menu on
                // top of option screens that had never been told to close, and from then on the
                // two answered keys and announced over each other.
                ScreenStack.Replace(this);
                return;
            }

            ScreenStack.Push(this);
        }

        /// <summary>Whether a menu entry is the additional-content one.</summary>
        private static bool IsDlc(object menuValue)
        {
            return menuValue != null && menuValue.ToString() == "DLC";
        }

        /// <summary>
        /// Asks the game to drop the additional-content entry from its own menu.
        /// </summary>
        /// <remarks>
        /// Leaving it out of the mod's list is not enough on its own. This screen is in mirror
        /// mode — the game owns the arrow keys and the mod follows — so an entry the mod has
        /// filtered is still an entry the game's cursor will stop on, and the mod would then have
        /// nothing to announce for it. Silence on a menu row is the one outcome a blind player
        /// cannot interpret, and it would sit directly in front of the panel that traps them.
        ///
        /// <c>HideDLCButton</c> is the game's own method for this; it exists because the entry is
        /// not shown on every platform. Whether it also shortens
        /// <c>mMainMenuContainerLenght</c> — the bound the game navigates within — is what decides
        /// whether the cursor can still reach the entry, so both are logged.
        ///
        /// If it turns out not to shorten it, nothing breaks: the filter still keeps the row out
        /// of the mod's list and <see cref="OnGameMoved"/> catches a cursor that lands there.
        /// </remarks>
        public void HideAdditionalContent()
        {
            if (host == null) return;

            bool asked = GameReflect.Invoke(host, "HideDLCButton");

            int before = GameReflect.Get(host, "mMainMenuContainerLenght", -1);
            int after = before;

            // HideDLCButton hides the button and leaves the menu's navigable length alone — a
            // played session logged "6 -> 6" — so on its own it stops nothing. The cursor kept
            // arriving on a row the mod no longer lists, and the warning meant for that case
            // fired on every frame the cursor rested there: thirty announcements a second, one
            // glued to the next.
            //
            // The length is the bound the game's own movement wraps within, and the
            // additional-content entry is the last element of the array, so shortening it by one
            // puts the row out of reach without renumbering anything in front of it. Only done
            // when that entry really is last — truncating past anything else would take a working
            // menu item with it.
            int dlc = LastDlcIndex();
            if (before > 1 && dlc == before - 1 && GameReflect.Set(host, "mMainMenuContainerLenght", dlc))
            {
                after = dlc;

                // If the cursor was already parked past the new end, bring it back inside before
                // the game tries to move from there.
                if (GameReflect.Get(host, "mFirstHighlighted", 0) >= after)
                {
                    GameReflect.Set(host, "mFirstHighlighted", 0);
                }
            }

            if (!AccessSettings.VerboseLogging) return;
            Log.Speech("[menu] HideDLCButton called=" + asked + " dlcIndex=" + dlc
                       + " navigable length " + before + " -> " + after);
        }

        /// <summary>The position of the additional-content entry in the game's array, or -1.</summary>
        private int LastDlcIndex()
        {
            IList containers = GameReflect.GetList(host, "mMainMenuContainers");
            if (containers == null) return -1;

            for (int i = containers.Count - 1; i >= 0; i--)
            {
                if (IsDlc(GameReflect.GetMember(containers[i], "mValue"))) return i;
            }

            return -1;
        }

        public override void Rebuild()
        {
            Items.Clear();
            if (host == null) return;

            IList containers = GameReflect.GetList(host, "mMainMenuContainers");
            if (containers == null) return;

            for (int i = 0; i < containers.Count; i++)
            {
                object container = containers[i];

                object value = GameReflect.GetMember(container, "mValue");

                string label = GameReflect.TextField(container, "mtxt");
                if (string.IsNullOrEmpty(label))
                {
                    // Fall back to the entry's enum, humanised. Speaking it raw would have the
                    // screen reader spell "NEW_GAME" out letter by letter.
                    label = MenuHelper.Humanize(value);
                }

                if (string.IsNullOrEmpty(label)) continue;

                // The additional-content entry is left out of the menu entirely. It opens a panel
                // the mod cannot read and the keyboard cannot close, so every route to it is a
                // route to being stuck with the game running behind a screen the player cannot
                // hear. An item that can only hurt is not worth offering, and the game's own
                // HideDLCButton is asked to drop it from the menu proper — see IsDlc.
                if (IsDlc(value)) continue;

                Items.Add(new AccessItem
                {
                    Label = label,

                    // Tagged by the entry's enum, not its text. This menu's labels are not
                    // stable: a logged session has the last one reading "Update the game and
                    // access the additional content" and then, nine seconds later, "Access the
                    // additional content" — the game rewrites it once its update check finishes.
                    // A cursor tagged by the old wording does not survive that.
                    Tag = value != null ? value : (object)label,
                    GameIndex = i
                });
            }

        }

        /// <summary>
        /// Only reached by Home, End and type-to-search; the game owns the arrow keys here.
        /// </summary>
        /// <remarks>
        /// The index is written but the game's <c>MoveInMenu</c> is deliberately not called.
        /// That method is the game's input handler, not a redraw — calling it would make the menu
        /// read the arrow keys a second time and move again. The visual highlight may therefore
        /// lag by one keypress after a jump, which costs a sighted onlooker something and the
        /// player nothing, and the game's own commit reads the field we set.
        /// </remarks>
        protected override void ApplySelection(int index)
        {
            AccessItem item = Current;
            if (item == null || host == null) return;

            GameReflect.Set(host, "mFirstHighlighted", item.GameIndex);
        }

        /// <summary>
        /// Follows the game's cursor, and speaks up if it lands somewhere the mod has hidden.
        /// </summary>
        /// <remarks>
        /// The else-branch is the safety net for the additional-content entry. If the game will
        /// not drop it from its own navigation, its cursor can still stop there on a row the mod
        /// has no item for, and <see cref="FollowGameIndex"/> would quietly do nothing — leaving
        /// the player on a menu row that says nothing at all, one keypress from a panel they
        /// cannot leave. Better to name it and warn.
        /// </remarks>
        public void OnGameMoved(object mainMenu)
        {
            host = mainMenu;
            if (!ScreenStack.IsOpen(this)) return;

            int gameIndex = CurrentGameIndex();

            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i] != null && Items[i].GameIndex == gameIndex)
                {
                    lastHiddenAnnounced = -1;
                    FollowGameIndex(gameIndex);
                    return;
                }
            }

            AnnounceHiddenEntry(gameIndex);
        }

        /// <summary>
        /// Names a row the mod has hidden, once per arrival.
        /// </summary>
        /// <remarks>
        /// The guard is not optional. This runs from postfixes on both <c>MoveInMenu</c> and
        /// <c>HighlightSelected</c>, each of which the game calls every frame the cursor is
        /// resting — the first version had no change test and produced thirty identical warnings a
        /// second, two to an utterance. Announcing on arrival is the same rule
        /// <see cref="FollowGameIndex"/> already follows for every other row.
        /// </remarks>
        private void AnnounceHiddenEntry(int gameIndex)
        {
            if (gameIndex == lastHiddenAnnounced) return;

            object container = GameReflect.GetListItem(host, "mMainMenuContainers", gameIndex);
            if (container == null) return;

            if (!IsDlc(GameReflect.GetMember(container, "mValue"))) return;

            lastHiddenAnnounced = gameIndex;

            string label = GameReflect.TextField(container, "mtxt");
            Speech.Say(MenuHelper.Join(label, Loc.Get(Str.DeadEndPanel)), SpeechPriority.High);
        }

        protected override void OnReset()
        {
            host = null;
            lastHiddenAnnounced = -1;
        }

        private int CurrentGameIndex()
        {
            return GameReflect.Get(host, "mFirstHighlighted", 0);
        }

        /// <summary>Land on whatever the game already has highlighted, not on row one.</summary>
        protected override int DefaultStartIndex()
        {
            return IndexOfGameIndex(CurrentGameIndex());
        }

        private int IndexOfGameIndex(int gameIndex)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].GameIndex == gameIndex) return i;
            }
            return 0;
        }
    }
}
