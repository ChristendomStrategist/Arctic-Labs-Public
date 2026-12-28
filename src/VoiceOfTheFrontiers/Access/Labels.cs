using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace VoiceOfTheFrontiers.Access
{
    /// <summary>
    /// Turns sprite-frame names ("btn_mainmenu_library_normal.png") into spoken
    /// labels ("Library"). The game's own tooltip title always wins when a button
    /// has one; this is the fallback for image buttons without a tooltip, plus a
    /// table of frames whose file name says nothing useful.
    /// </summary>
    internal static class Labels
    {
        // Frame stems (after stripping state suffixes and ".png") with a better name than their words.
        private static readonly Dictionary<string, string> Known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "btn_minigameblue2_left", "Back" },
            { "btn_minigameblue2_right", "Continue" },
            { "btn_minigameblue2", "Continue" },
            { "btn_minigameblue3_left", "Previous" },
            { "btn_minigameblue3_right", "Next" },
            { "btn_minigameblue3", "Continue" },
            { "btn_minigameblue", "Continue" },
            { "btn_minigame", "Continue" },
            { "btn_closemodal", "Close" },
            { "btn_equip_remove", "Remove gear" },
            { "btn_equip", "Equip" },
            // Key bindings: the button shows the page on screen; pressing it shows the other one.
            { "btn_options_keybinder_map", "Show combat keys" },
            { "btn_options_keybinder_combat", "Show map keys" },
            { "btn_closemodal_large", "Close" },
            { "btn_floating_back", "Back" },
            { "btn_main_back", "Back" },
            { "btn_mmain_back", "Back" },
            { "btn_text_backblue", "Back" },
            { "btn_text_acceptblue", "Accept" },
            { "btn_table_up", "Scroll up" },
            { "btn_table_down", "Scroll down" },
            { "btn_table9_sort", "Sort" },
            { "btn_table9_sorted", "Sort" },
            { "btn_table9_filter", "Filter" },
            { "btn_table9_filter_on", "Filter, on" },
            { "clear", "Continue" },
            { "btn_mainmenu_library", "Library" },
            { "btn_mainmenu_wiki", "Wiki" },
            { "btn_mainmenu_community", "Community" },
            { "ui_mainmenu_copyright", "Copyright" },
            { "CKF-Banner", "Cyber Knights: Flashpoint banner" },
            { "social_reddit", "Reddit" },
            { "social_facebook", "Facebook" },
            { "social_twitter", "Twitter" },
            { "social_discord", "Discord" },
            { "btn_keybinds", "Key bindings" },
            { "btn_newgame", "New game" },
            { "btn_loadgame", "Load game" },
            { "btn_endturn", "End turn" },
            { "btn_option_unchecked", "Checkbox" },
            { "btn_option_checked", "Checkbox" },
            { "btn_options_plus", "Increase" },
            { "btn_options_plus_small", "Increase" },
            { "btn_options_minus", "Decrease" },
            { "btn_options_minus_small", "Decrease" },
            { "main_hud_cargo_tray", "Cargo" },
            { "ui_hud_warning_container", "Warnings" },
            { "ui_combat_grid_select_ship", "Our ship" }, { "ui_combat_grid_select_ship2", "Our ship" },
            { "ui_combat_grid_select_ship_e", "Enemy ship" }, { "ui_combat_grid_select_ship2_e", "Enemy ship" },

            // Caption images drawn on generic buttons (btn_text_*).
            { "btn_text_cancelblue", "Cancel" },
            { "btn_text_blackmarket", "Black market" }, { "btn_text_claimall", "Claim all" },
            { "btn_text_emergencyjump", "Emergency jump" }, { "btn_text_fightblue", "Fight" },
            { "btn_text_land_dock", "Land, dock" }, { "btn_text_land_quarantine", "Land, quarantine" },
            { "btn_text_landblockade", "Run the blockade" }, { "btn_text_missionblue", "Mission" },
            { "btn_text_recruitcrew", "Recruit crew" }, { "btn_text_recruitofficer", "Recruit officer" },
            { "btn_text_removepilot", "Remove pilot" }, { "btn_text_savemap", "Save map" },
            { "btn_text_savemod", "Save mod" }, { "btn_text_savetemplate", "Save template" },
            { "btn_text_sell_all", "Sell all" }, { "btn_text_sellintel", "Sell intel" },
            { "btn_text_skipall", "Skip all" }, { "btn_text_stashall", "Stash all" },
            { "btn_text_tradehouse", "Trade house" },

            // Run-together button names, for buttons without a tooltip.
            { "btn_acceptmission", "Accept mission" }, { "btn_acceptmission_waypoint", "Accept mission and set waypoint" },
            { "btn_allcrew", "All crew" }, { "btn_autolevel", "Auto level" }, { "btn_autooutfit", "Auto outfit" },
            { "btn_buycargo", "Buy cargo" }, { "btn_sellcargo", "Sell cargo" }, { "btn_getcargo", "Take cargo" }, { "btn_putcargo", "Store cargo" },
            { "btn_byjob", "By job" }, { "btn_cancelmission", "Cancel mission" }, { "btn_clearsearch", "Clear search" },
            { "btn_combatconsult", "Consult officers" }, { "btn_combatinfo", "Combat info" }, { "btn_combatlog", "Combat log" },
            { "btn_combatlopt_auto", "Auto" }, { "btn_combatlopt_fast", "Fast" }, { "btn_combatstatus", "Status" },
            { "btn_copytemplate", "Copy template" }, { "btn_newtemplate", "New template" }, { "btn_dd_waypoint", "Set waypoint" },
            { "btn_delete_game", "Delete game" }, { "btn_delete_map", "Delete map" }, { "btn_dismisstext", "Dismiss" }, { "btn_keeptext", "Keep" },
            { "btn_lockoutfit", "Lock outfit" }, { "btn_unlockoutfit", "Unlock outfit" }, { "btn_moremissions", "More missions" },
            { "btn_missionwaypoint", "Mission waypoint" }, { "btn_randomize_name", "Randomize name" }, { "btn_randomizeoutfit", "Randomize outfit" },
            { "btn_recruit_officer", "Recruit officer" }, { "btn_riskreward", "Risk and reward" }, { "btn_selftest", "Self test" },
            { "btn_service_news", "News" }, { "btn_service_news_large", "News" }, { "btn_service_payall", "Pay all" }, { "btn_service_payall_large", "Pay all" },
            { "btn_ship_comp_all", "All components" }, { "btn_skipall", "Skip all" },
            { "btn_starport_now", "Now" }, { "btn_starport_queue", "Queue" }, { "btn_writelog", "Write log" },
            { "btn_tab_combatlog", "Combat log" }, { "btn_tab_drydock", "Dry dock" }, { "btn_tab_loyalcrew", "Loyal crew" },
            { "btn_tab_newship", "New ship" }, { "btn_tab_shipreport", "Ship report" },
            { "btn_table9_navnow", "Navigate now" }, { "btn_table9_waypoint", "Set waypoint" }, { "btn_table9_center", "Center" },
            { "btn_table9_actiondrop", "Actions" },
            { "btn_modal_navigate", "Navigate" }, { "btn_modal_atlas", "Atlas" }, { "btn_modal_cancel", "Cancel" },
            { "btn_pinmodal", "Pin" }, { "btn_pinmodal_large", "Pin" }, { "btn_pinnedmodal", "Unpin" }, { "btn_pinnedmodal_large", "Unpin" },
            { "btn_mmain_resume", "Resume" }, { "btn_mmain_saveslot", "Save slots" }, { "btn_mmain_exit", "Exit" }, { "btn_mmain_quit", "Quit" },
            { "btn_mmain_load", "Load" }, { "btn_mmain_new", "New game" }, { "btn_mmain_options", "Options" }, { "btn_mmain_credits", "Credits" },
            { "btn_mmain_unlocks", "Unlocks" }, { "btn_mmain_menu", "Menu" }, { "btn_mmain_map", "Map" }, { "btn_mmain_land", "Land" },
            { "btn_newgame_overwrite", "Overwrite" }, { "btn_newgame_reset", "Reset" }, { "btn_newgame_restore", "Restore" },
            { "btn_newgame_save", "Save" }, { "btn_newgame_saveslots", "Save slots" }, { "btn_newgame_select", "Select" },
            { "btn_sort_name_az", "Sort by name, A to Z" }, { "btn_sort_name_za", "Sort by name, Z to A" },
            { "btn_sort_mass_high", "Sort by mass, highest first" }, { "btn_sort_mass_low", "Sort by mass, lowest first" },
            { "btn_sort_econtype", "Sort by economy" }, { "btn_sort_mp", "Sort by morale" }, { "btn_sort_hp", "Sort by health" },
            { "btn_small_arrowdown", "Down" }, { "btn_small_arrowup", "Up" }, { "btn_small_delete", "Delete" }, { "btn_small_lock", "Lock" },
            { "btn_yes", "Yes" }, { "btn_no", "No" },
        };

        private static readonly string[] StateSuffixes =
            { "_normal", "_pressed", "_disabled", "_selected", "_highlight", "_on", "_off" };

        private static readonly string[] Prefixes =
            { "btn_text_", "btn_tab_", "btn_table9_", "btn_", "ui_hexmenu_", "ui_hud_permabtn_", "ui_hud_", "ui_", "text_label_", "icon_", "main_hud_" };

        /// <summary>Frame name without extension and state suffix: "btn_quit_normal.png" -> "btn_quit".</summary>
        public static string Stem(string frame)
        {
            if (string.IsNullOrEmpty(frame)) return frame;
            string s = frame;
            if (s.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || s.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(0, s.Length - 4);
            foreach (string suf in StateSuffixes)
                if (s.EndsWith(suf, StringComparison.OrdinalIgnoreCase)) { s = s.Substring(0, s.Length - suf.Length); break; }
            return s;
        }

        /// <summary>True if the frame's own name marks a toggled-on / selected state.</summary>
        public static bool FrameSaysSelected(string frame)
        {
            if (frame == null) return false;
            string s = frame.ToLowerInvariant();
            return s.Contains("_selected") || s.Contains("_on.") || s.Contains("_on_") || s.Contains("_checked") && !s.Contains("_unchecked");
        }

        /// <summary>A spoken name for an image, or null if the frame name carries no meaning.</summary>
        public static string FromFrame(string frame)
        {
            string stem = Stem(frame);
            if (string.IsNullOrEmpty(stem)) return null;
            if (Known.TryGetValue(stem, out string known)) return known;
            string s = stem;
            foreach (string p in Prefixes)
                if (s.StartsWith(p, StringComparison.OrdinalIgnoreCase)) { s = s.Substring(p.Length); break; }
            s = s.Replace("mainmenu_", "").Replace("minigame", "").Replace('_', ' ').Replace('-', ' ').Trim();
            s = Regex.Replace(s, @"\s+\d+$", "");    // trailing variant numbers ("banner 4")
            s = Regex.Replace(s, @"\s+", " ").Trim();
            if (s.Length == 0 || Regex.IsMatch(s, @"^[\d\s]+$")) return null;
            return char.ToUpperInvariant(s[0]) + s.Substring(1).ToLowerInvariant();
        }

        /// <summary>Tooltip text as the game wrote it, cleaned for speech ("New  Game" -> "New Game", stray "?" kept).</summary>
        public static string Clean(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = TextUtil.ForSpeech(s);
            return s.Length == 0 ? null : s;
        }

        /// <summary>De-CamelCase a class name into words: "STZoneExchangeBuy" -> "Zone Exchange Buy".</summary>
        public static string Words(string cls)
        {
            if (string.IsNullOrEmpty(cls)) return cls;
            string s = Game.Rtti.Short(cls);
            foreach (string p in new[] { "STE", "STZone", "STStatus", "STNewGame", "STMenu", "CCG", "ST", "CC" })
                if (s.StartsWith(p, StringComparison.Ordinal) && s.Length > p.Length && char.IsUpper(s[p.Length])) { s = s.Substring(p.Length); break; }
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (i > 0 && char.IsUpper(ch) && (!char.IsUpper(s[i - 1]) || (i + 1 < s.Length && char.IsLower(s[i + 1]))))
                    sb.Append(' ');
                sb.Append(ch);
            }
            return sb.ToString().Trim();
        }
    }
}
