using System;
using MelonLoader;

namespace VI_Millionaire
{
    /// <summary>
    /// Player-facing preferences, persisted by MelonLoader to
    /// <c>UserData/MelonPreferences.cfg</c>.
    /// </summary>
    /// <remarks>
    /// Every read goes through a plain field, and the MelonPreferences entries only write into
    /// those fields at load. If the preferences API is not what we expect on the installed
    /// MelonLoader, <see cref="Initialize"/> logs once and everything keeps working on defaults —
    /// a settings system that can break the mod is worse than no settings system.
    /// </remarks>
    public static class AccessSettings
    {
        /// <summary>Arrow keys stop at the ends of a list instead of cycling round.</summary>
        public static bool WrapNavigation;

        /// <summary>Append "3 of 8" to list items.</summary>
        public static bool AnnouncePosition = true;

        /// <summary>Read the question and all four answers automatically when a question appears.</summary>
        public static bool AutoReadAnswers = true;

        /// <summary>Announce the audience result by itself once the bars finish filling.</summary>
        public static bool AutoReadAudience = true;

        /// <summary>Call out the countdown at 30, 20, 15, 10 and each of the last five seconds.</summary>
        public static bool AnnounceTimer = true;

        /// <summary>Prefix answers with their letter, as "B. Zeus".</summary>
        public static bool AnnounceAnswerLetters = true;

        /// <summary>Type-to-search in lists longer than <see cref="TypeaheadMinItems"/>.</summary>
        public static bool Typeahead = true;

        /// <summary>Below this many items, letters stay free for the information hotkeys.</summary>
        public static int TypeaheadMinItems = 7;

        /// <summary>
        /// Read the answers and the question packs as a straight list rather than as a grid.
        /// </summary>
        /// <remarks>
        /// Both of those menus are laid out in rows on screen, so the game's down arrow steps to
        /// whatever sits physically below — from A to C, not from A to B. Turning this off hands
        /// grid movement back to the game, which is what someone playing alongside a sighted
        /// player reading the layout would want.
        /// </remarks>
        public static bool LinearGrids = true;

        /// <summary>
        /// Read the loading screen's rotating tips aloud.
        /// </summary>
        /// <remarks>
        /// Separate from the "press a key to continue" prompt, which is not optional — that one is
        /// the difference between a game that is still loading and one that has been waiting for
        /// thirty seconds, and a blind player has no other way to tell them apart.
        /// </remarks>
        public static bool AnnounceLoadingTips = true;

        /// <summary>Draw a small on-screen banner so a sighted person can see the mod is driving.</summary>
        public static bool ShowOverlay = true;

        /// <summary>Hide MelonLoader's console window, so it is not in the player's alt-tab list.</summary>
        public static bool HideConsole = true;

        /// <summary>Write every mod decision to the MelonLoader log.</summary>
        public static bool VerboseLogging;

        /// <summary>Language override; empty means follow the game.</summary>
        public static string Language = "";

        /// <summary>
        /// The section name in MelonPreferences.cfg.
        /// </summary>
        /// <remarks>
        /// Renamed with the mod rather than frozen at the old <c>WWTBAM_Access</c>. A settings key
        /// is storage — the player's saved values are found by matching it against the section
        /// already in their file — so changing it does strand whatever was written under the old
        /// heading. That is a real cost once a mod is out, and no cost at all before: two people
        /// have this installed, and both can rename one line in the file or take the defaults
        /// again. Carrying a permanently wrong name forever to save them that is the worse trade.
        /// </remarks>
        private const string CategoryId = "VI_Millionaire";

        private static MelonPreferences_Entry<bool> wrapEntry;
        private static MelonPreferences_Entry<bool> positionEntry;
        private static MelonPreferences_Entry<bool> autoAnswersEntry;
        private static MelonPreferences_Entry<bool> autoAudienceEntry;
        private static MelonPreferences_Entry<bool> timerEntry;
        private static MelonPreferences_Entry<bool> lettersEntry;
        private static MelonPreferences_Entry<bool> typeaheadEntry;
        private static MelonPreferences_Entry<int> typeaheadMinEntry;
        private static MelonPreferences_Entry<bool> linearGridsEntry;
        private static MelonPreferences_Entry<bool> loadingTipsEntry;
        private static MelonPreferences_Entry<bool> overlayEntry;
        private static MelonPreferences_Entry<bool> hideConsoleEntry;
        private static MelonPreferences_Entry<bool> verboseEntry;
        private static MelonPreferences_Entry<string> languageEntry;

        public static void Initialize()
        {
            try
            {
                MelonPreferences_Category category = MelonPreferences.CreateCategory(CategoryId, "VI Millionaire");

                wrapEntry = category.CreateEntry("WrapNavigation", WrapNavigation,
                    "Wrap navigation", "Arrow keys cycle from the last item back to the first.");
                positionEntry = category.CreateEntry("AnnouncePosition", AnnouncePosition,
                    "Announce position", "Append '3 of 8' to list items.");
                autoAnswersEntry = category.CreateEntry("AutoReadAnswers", AutoReadAnswers,
                    "Read answers automatically", "Read the question and all four answers when a question appears.");
                autoAudienceEntry = category.CreateEntry("AutoReadAudience", AutoReadAudience,
                    "Read audience result automatically", "Announce the audience vote once the bars finish.");
                timerEntry = category.CreateEntry("AnnounceTimer", AnnounceTimer,
                    "Announce the countdown", "Call out 30, 20, 15, 10 and the last five seconds.");
                lettersEntry = category.CreateEntry("AnnounceAnswerLetters", AnnounceAnswerLetters,
                    "Announce answer letters", "Read answers as 'B. Zeus' rather than 'Zeus'.");
                typeaheadEntry = category.CreateEntry("Typeahead", Typeahead,
                    "Type to search", "In long lists, letter keys jump to a matching item.");
                typeaheadMinEntry = category.CreateEntry("TypeaheadMinItems", TypeaheadMinItems,
                    "Type to search from", "Shortest list that turns type-to-search on.");
                linearGridsEntry = category.CreateEntry("LinearGrids", LinearGrids,
                    "Straight-line grids", "Read the answers and the question packs as a list, not a grid.");
                loadingTipsEntry = category.CreateEntry("AnnounceLoadingTips", AnnounceLoadingTips,
                    "Read loading tips", "Read the loading screen's rotating tips aloud.");
                overlayEntry = category.CreateEntry("ShowOverlay", ShowOverlay,
                    "Show on-screen banner", "Draw a small banner when the mod is driving a menu.");
                hideConsoleEntry = category.CreateEntry("HideConsole", HideConsole,
                    "Hide the MelonLoader console", "Keep the loader's console window off the screen and out of alt-tab. The log file is written either way.");
                verboseEntry = category.CreateEntry("VerboseLogging", VerboseLogging,
                    "Verbose logging", "Write every mod decision to the log. Use when reporting a bug.");
                languageEntry = category.CreateEntry("Language", Language,
                    "Announcement language", "Empty follows the game. Otherwise 'english' or 'german'.");

                Reload();

                // Without this the category exists only in memory and MelonPreferences.cfg is
                // never written, so there is nothing on disk for the player to edit — the
                // settings would be documented but unreachable.
                MelonPreferences.Save();

                Log.Info("Preferences loaded.");
            }
            catch (Exception ex)
            {
                Log.Warn("Could not create preferences (" + ex.Message + "); continuing on defaults.");
            }
        }

        /// <summary>Copies preference entries into the plain fields the mod reads at runtime.</summary>
        public static void Reload()
        {
            try
            {
                if (wrapEntry != null) WrapNavigation = wrapEntry.Value;
                if (positionEntry != null) AnnouncePosition = positionEntry.Value;
                if (autoAnswersEntry != null) AutoReadAnswers = autoAnswersEntry.Value;
                if (autoAudienceEntry != null) AutoReadAudience = autoAudienceEntry.Value;
                if (timerEntry != null) AnnounceTimer = timerEntry.Value;
                if (lettersEntry != null) AnnounceAnswerLetters = lettersEntry.Value;
                if (typeaheadEntry != null) Typeahead = typeaheadEntry.Value;
                if (typeaheadMinEntry != null) TypeaheadMinItems = Math.Max(2, typeaheadMinEntry.Value);
                if (linearGridsEntry != null) LinearGrids = linearGridsEntry.Value;
                if (loadingTipsEntry != null) AnnounceLoadingTips = loadingTipsEntry.Value;
                if (overlayEntry != null) ShowOverlay = overlayEntry.Value;
                if (hideConsoleEntry != null) HideConsole = hideConsoleEntry.Value;
                if (verboseEntry != null) VerboseLogging = verboseEntry.Value;
                if (languageEntry != null) Language = languageEntry.Value ?? "";

                Log.Verbose = VerboseLogging;

                if (!string.IsNullOrEmpty(Language)) Loc.DetectFrom(Language);
            }
            catch (Exception ex)
            {
                Log.Warn("Could not read preferences (" + ex.Message + "); keeping current values.");
            }
        }
    }
}
