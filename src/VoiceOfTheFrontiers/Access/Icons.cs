using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace VoiceOfTheFrontiers.Access
{
    /// <summary>
    /// Words for the game's information icons. Much of Star Traders' UI says
    /// things with pictures — a refuel mark on a system, a price marker on a
    /// commodity, a job badge on a crew member — and the sprite-frame names say
    /// what they are ("mapmark_refuel", "icon_job_pilot"). Decorative frames
    /// (backgrounds, borders, animation frames) return null and are never read.
    /// </summary>
    internal static class Icons
    {
        private static readonly Dictionary<string, string> Exact = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "mapmark_spice", "spice hall" },
            { "mapmark_refuel", "refuel" },
            { "mapmark_repair", "repair" },
            { "mapmark_doctor", "doctor" },
            { "mapmark_explore", "exploration" },
            { "mapmark_contact", "contact" },
            { "mapmark_zone_pop", "population zone" },
            { "mapmark_zone_luxpop", "luxury population zone" },
            { "mapmark_zone_hightech", "high tech zone" },
            { "mapmark_zone_orbital", "orbital station" },
            { "mapmark_zone_industrial", "industrial zone" },
            { "mapmark_zone_tradeway", "tradeway" },
            { "icon_prop_seen", "visited" },
            { "icon_prop_checkmark", "checked" },
            // Encounter comparisons: the arrow is the verdict (the game's own sentence is sometimes self-contradictory).
            { "icon_prop_compare_up_blue", "strong advantage" },
            { "icon_prop_compare_up_yellow", "advantage" },
            { "icon_prop_compare_up_red", "advantage" },
            { "icon_prop_compare_down_yellow", "disadvantage" },
            { "icon_prop_compare_down_blue", "disadvantage" },
            { "icon_prop_compare_down_red", "strong disadvantage" },
            // Galactic map: every quadrant carries a plain marker; "rtg" markers have no known meaning. Neither is read.
            { "mapmark_quad", null },
            { "mapmark_rtg", null },
            // A list row's own tick (who is included in a treatment, a leave, a repair).
            { "btn_option_checked", "checked" },
            { "btn_option_unchecked", "not checked" },
            { "btn_option_checked_system", "checked" },
            { "btn_option_unchecked_system", "not checked" },
            { "icon_prop_smallcraft_splash", "small craft" },
            { "talent_selected", "selected" },
            { "talent_movelarge_advance", "advance" }, { "talent_movelarge_escape", "escape" },
            { "talent_movelarge_retreat", "retreat" }, { "talent_movelarge_boarding", "boarding" },
            { "talent_move", "move" },
            { "shipcombat_outofrange", "out of range" }, { "shipcombat_damaged", "damaged" },
            { "shipcombat_nopilot", "no pilot" }, { "shipcombat_inflight", "in flight" }, { "shipcombat_launching", "launching" },
            { "ship_comp_weapon_torps", "torpedoes" }, { "ship_comp_weapon_missiles", "missiles" },
            { "ship_comp_weapon_autocannon", "autocannon" }, { "ship_comp_weapon_gdriver", "gauss driver" },
            { "ship_comp_weapon_lance", "lance" }, { "ship_comp_weapon_plasmacannon", "plasma cannon" },
            { "ship_comp_weapon_plasmacannon2", "plasma cannon" }, { "ship_comp_weapon_railgun", "railgun" },
            { "ship_comp_weapon_railgun2", "railgun" }, { "ship_comp_fighterbay", "fighter bay" },
            { "ship_comp_fuelscoop", "fuel scoop" }, { "ship_comp_weaponslocker", "weapons locker" },
            { "ship_comp_exocrawler", "exo crawler" }, { "ship_comp_hyperwarp_ex", "hyperwarp" },
            { "ship_comp_hyperwarp_combat", "combat hyperwarp" }, { "ship_comp_intel_bonus", "intel bonus" },
            { "ship_comp_engine_battle", "battle engine" }, { "ship_comp_damage_overlay", null },
            { "ship_comp_lock", "locked" },
            { "ship_comp_boosters", "booster" }, { "ship_comp_boosters_nav", "navigation booster" },
            { "ship_comp_boosters_pilot", "pilot booster" }, { "ship_comp_boosters_aggro", "aggro booster" },
            { "ship_comp_boosters_aggro_rad", "radiation aggro booster" }, { "ship_comp_boosters_aggro_void", "void aggro booster" },
            { "ship_comp_msasredux", "mass reduction" }, { "ship_comp_fuel", "fuel tank" }, { "ship_comp_medical", "medical bay" },
            { "icon_prop_icon_contact_permit", "permit needed" },
            { "icon_exchange_NA", "not available" },
            { "icon_exchange_bm_access", "black market access" },
            { "icon_exchange_bm_noaccess", "no black market access" },
            { "icon_exchange_illegal", "illegal" },
            { "icon_exchange_illegal_bm", "illegal, black market" },
            { "icon_exchange_legal", "legal" },
            { "icon_exchange_legal_bm", "legal, black market" },
            { "icon_exchange_permitindie", "independent permit" },
            { "icon_exchange_permitlegal", "permit" },
            { "icon_exchange_permitrestricted", "restricted permit" },
            { "icon_job_anti_wing", "anti-wing" },
            { "icon_job_bladedancer", "blade dancer" },
            { "icon_job_bomber_wing", "bomber wing" },
            { "icon_job_bountyhunter", "bounty hunter" },
            { "icon_job_combatmedic", "combat medic" },
            { "icon_job_exoscout", "exo scout" },
            { "icon_job_militaryofficer", "military officer" },
            { "icon_job_startrader", "star trader" },
            { "icon_job_strooper", "storm trooper" },
            { "icon_job_wing_leader", "wing leader" },
            { "icon_job_wing_support", "wing support" },
            { "icon_job_xenohunter", "xeno hunter" },
            { "icon_job_question", "unknown job" },
            { "icon_jobtype_captain", "captain" },
            { "icon_jobtype_crew", "crew" },
            { "icon_jobtype_officer", "officer" },
            { "icon_officer_badge", "officer" },
            { "icon_levelup", "can level up" },
            { "icon_advisor", "advisor" },
            { "icon_era", "era" },
            { "icon_cargo_mission_package", "mission package" },
            { "icon_cargo_mission_passenger", "mission passenger" },
            { "icon_cargo_mission_prisoner", "mission prisoner" },
            { "icon_cc_okay", "ok" },
            { "icon_ccfail_budget", "over budget" },
            { "icon_ccfail_contacts", "contacts incomplete" },
            { "icon_ccfail_lock", "locked" },
            { "icon_ccfail_points", "points unspent" },
            { "icon_ccfail_ship", "ship not chosen" },
            { "ui_hud_warning_hyper_ok", "hyperwarp ready" },
            { "ui_hud_warning_hyper_notok", "hyperwarp not ready" },
            { "ui_hud_warning_craft_ok", "small craft ready" },
            { "ui_hud_warning_recruitcrew", "crew needed" },
            { "ui_hud_warning_recruitofficer", "officer needed" },
            { "ui_hud_warning_level", "crew can level up" },
            { "ui_hud_warning_comps", "damaged components" },
            { "ui_hud_warning_craft", "small craft warning" },
            { "ui_hud_warning_health", "injured crew" },
            { "ui_hud_warning_morale", "low morale" },
            { "ui_hud_warning_pilot", "no pilot" },
            { "ui_hud_warning_gunnery", "gunnery warning" },
            { "ui_hud_warning_shipops", "ship operations warning" },
            { "ui_hud_warning_navigation", "navigation warning" },
            { "ui_hud_warning_electronics", "electronics warning" },
            { "icon_conflict_alliance", "alliance" }, { "icon_conflict_assassins", "assassins" },
            { "icon_conflict_info", "conflict" }, { "icon_conflict_solarwar", "solar war" },
            { "icon_conflict_tradealliance", "trade alliance" }, { "icon_conflict_tradeban", "trade ban" },
            { "icon_conflict_tradewar", "trade war" },
            { "ui_combat_critical", "critical" },
            { "ui_combat_missed", "missed" },
            { "table_crew_levelup", "can level up" },
            { "star_disabled", null },
            { "star_gold", "gold star" }, { "star_blue", "blue star" }, { "star_green", "green star" }, { "star_red", "red star" },
        };

        // Families of frames that carry information; everything else is decoration.
        private static readonly string[] Informative =
        {
            "mapmark_", "icon_", "card_", "effect_", "talent_", "small_banner_", "banner_", "pc_hover_",
            "ui_hud_warning_", "star_", "ui_combat_critical", "ui_combat_missed", "table_crew_levelup",
            "talent_selected", "shipcombat_", "ship_comp_",
        };

        private static readonly Regex Number = new Regex(@"^(?<stem>.*?)_?(?<n>\d+)$", RegexOptions.Compiled);

        /// <summary>A word or phrase for an information icon, or null for decoration.</summary>
        public static string Describe(string frame)
        {
            if (string.IsNullOrEmpty(frame)) return null;
            string f = frame;
            if (f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
                f = f.Substring(0, f.Length - 4);
            if (Exact.TryGetValue(f, out string exact)) return exact;
            string stem = Labels.Stem(frame);
            if (Exact.TryGetValue(stem, out exact)) return exact;

            bool informative = false;
            foreach (string p in Informative)
                if (f.StartsWith(p, StringComparison.OrdinalIgnoreCase)) { informative = true; break; }
            if (!informative) return null;

            if (f == "mapmark_empty" || f == "mapmark_system" || f.StartsWith("ui_hud_warning_bg") || f.StartsWith("ui_hud_warning_container")) return null;

            // Numbered families.
            var m = Number.Match(f);
            if (m.Success)
            {
                string s = m.Groups["stem"].Value;
                int n = int.Parse(m.Groups["n"].Value);
                switch (s)
                {
                    case "small_banner_diff":
                        return null;   // difficulty badges: the difficulty's name is written beside them
                    case "small_banner":
                    case "banner":
                        return GameNames.Faction(n);
                    case "icon_resource":
                        return GameNames.Commodity(n);
                    case "icon_exchange_price":
                        return "price level " + n;
                    case "pc_hover":
                        return n.ToString();
                    case "icon_explorer_raw":
                        return "raw materials " + n;
                    case "icon_explorer_crewdmg":
                        return "crew damage " + n;
                    case "card_ship_danger":
                        return "ship danger " + n;
                    case "card_crew_danger":
                        return "crew danger " + n;
                }
            }

            // icon_event_<letters>: an event's outcomes, built by the game one letter
            // per effect (H crew health, S hull damage / R hull repair by the sign
            // of the hull change, M morale, F fuel, X experience).
            var ev = Regex.Match(f, "^icon_event_([HSRMFX]+)$");
            if (ev.Success)
            {
                var parts = new List<string>();
                foreach (char c in ev.Groups[1].Value)
                    switch (c)
                    {
                        case 'H': parts.Add("crew health"); break;
                        case 'S': parts.Add("hull damage"); break;
                        case 'R': parts.Add("hull repair"); break;
                        case 'M': parts.Add("morale"); break;
                        case 'F': parts.Add("fuel"); break;
                        case 'X': parts.Add("experience"); break;
                    }
                return string.Join(", ", parts);
            }

            // icon_event_skill_<skill>[_fail]: a skill check made during an event.
            if (stem.StartsWith("icon_event_skill_", StringComparison.OrdinalIgnoreCase))
            {
                string rest = stem.Substring("icon_event_skill_".Length);
                bool fail = rest.EndsWith("_fail", StringComparison.OrdinalIgnoreCase);
                if (fail) rest = rest.Substring(0, rest.Length - 5);
                rest = rest.Replace("eletrconics", "electronics").Replace("shipops", "ship ops");
                return Words(rest) + (fail ? " check failed" : " check");
            }

            // icon_landed_<service>[_ok|_notok|_denied|_disabled|_rank|_tab]
            if (stem.StartsWith("icon_landed_", StringComparison.OrdinalIgnoreCase))
            {
                string rest = stem.Substring("icon_landed_".Length);
                string state = null;
                foreach (var st in new[] { ("_notok", "needed"), ("_ok", "ok"), ("_denied", "denied"), ("_rank", "needs rank"), ("_tab", null) })
                    if (rest.EndsWith(st.Item1, StringComparison.OrdinalIgnoreCase)) { rest = rest.Substring(0, rest.Length - st.Item1.Length); state = st.Item2; break; }
                if (frame.IndexOf("_disabled", StringComparison.OrdinalIgnoreCase) >= 0) state = "unavailable";
                string svc = Words(rest.Replace("upgradeship", "upgrade ship").Replace("newship", "new ship").Replace("drydock", "dry dock"));
                return state == null ? svc : svc + " " + state;
            }

            // A contact's status and services: icon_prop_icon_contact_<rank|permit|edict|mission|...>.
            if (stem.StartsWith("icon_prop_icon_contact_", StringComparison.OrdinalIgnoreCase))
                return Words(stem.Substring("icon_prop_icon_contact_".Length).Replace("blackmarket", "black market"));

            // The Roman numeral drawn on a ship component (I to XIII): its mark.
            var mark = Regex.Match(stem, @"^ship_comp_over_(\d+)$");
            if (mark.Success) return "mark " + mark.Groups[1].Value;

            if (stem.StartsWith("talent_skill_", StringComparison.OrdinalIgnoreCase))
                return Words(stem.Substring("talent_skill_".Length)) + " skill";

            // Talents and effects come in _small / _full sizes of one picture.
            string sized = Regex.Replace(stem, "_(small|full)$", "", RegexOptions.IgnoreCase);
            if (sized.StartsWith("talent_", StringComparison.OrdinalIgnoreCase))
            {
                string learned = GameNames.Talent(sized);
                if (learned != null) return learned;
                // talent_<job>_<name>: the job is not part of the talent's name.
                string rest = sized.Substring("talent_".Length);
                int us = rest.IndexOf('_');
                string name = Words(us > 0 ? rest.Substring(us + 1) : rest);
                // Every fighter's basic moves (seen live in crew combat: default shoot,
                // default slash, default skip) are just "shoot", "slash", "skip turn".
                if (name.StartsWith("default ", StringComparison.OrdinalIgnoreCase))
                {
                    name = name.Substring("default ".Length);
                    return name == "skip" ? "skip turn" : name;
                }
                return name + " talent";
            }
            if (sized.StartsWith("effect_", StringComparison.OrdinalIgnoreCase))
                return Words(sized.Substring(sized.StartsWith("effect_weapon_", StringComparison.OrdinalIgnoreCase) ? "effect_weapon_".Length : "effect_".Length));

            string w = stem;
            foreach (string p in new[] { "ship_comp_", "ui_hud_warning_", "icon_prop_icon_", "icon_prop_", "icon_job_", "icon_event_", "icon_contact_", "icon_", "mapmark_zone_", "mapmark_", "card_", "effect_weapon_", "effect_", "talent_" })
                if (w.StartsWith(p, StringComparison.OrdinalIgnoreCase)) { w = w.Substring(p.Length); break; }
            if (stem.StartsWith("icon_contact_", StringComparison.OrdinalIgnoreCase)) return "contact " + Words(w);
            if (stem.StartsWith("ui_hud_warning_", StringComparison.OrdinalIgnoreCase)) return Words(w) + " warning";
            return Words(w);
        }

        /// <summary>The faction number of a banner frame ("small_banner_4.png" -> 4), or -1.</summary>
        public static int BannerNumber(string frame)
        {
            if (frame == null) return -1;
            var m = Regex.Match(frame, @"^(?:small_)?banner_(\d+)(?:\.png)?$");
            return m.Success ? int.Parse(m.Groups[1].Value) : -1;
        }

        private static string Words(string s) =>
            Regex.Replace(s.Replace("eletrconics", "electronics").Replace("shipops", "ship ops").Replace('_', ' ').Replace('-', ' '), @"\s+", " ").Trim().ToLowerInvariant();
    }

    /// <summary>
    /// Names the game only shows as numbered pictures: faction banners and
    /// commodity icons. Learned from screens that show the name and the picture
    /// together (the faction chooser, the exchange), falling back to "faction 4".
    /// </summary>
    internal static class GameNames
    {
        // Banner numbers are fixed game data (read from the Faction Politics list,
        // v3.4.59); later sessions can still learn or correct them.
        private static readonly Dictionary<int, string> Factions = new Dictionary<int, string>
        {
            { 0, "Independent" }, { 1, "De Valtos Syndicate" }, { 2, "Cadar Syndicate" }, { 3, "Syndicate Rychart" },
            { 4, "House Thulun" }, { 5, "Clan Javat" }, { 6, "Steel Song Clan" }, { 7, "Moklumnue Clan" },
            { 8, "Clan Alta Mesa" }, { 9, "Clan Zenrin" }, { 10, "Templar Order" }, { 11, "Hunna Collective" },
        };
        private static readonly Dictionary<int, string> Commodities = new Dictionary<int, string>();
        private static string _file;

        public static string Faction(int n) => Factions.TryGetValue(n, out string s) ? s : "faction " + n;
        public static string Commodity(int n) => Commodities.TryGetValue(n, out string s) ? s : "commodity " + n;
        public static bool KnowsFaction(int n) => Factions.ContainsKey(n);

        // Talent pictures (talent_pilot_sharpsteering) named by the "Sharp Steering Talent" line beside them.
        private static readonly Dictionary<string, string> Talents = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public static string Talent(string stem) => Talents.TryGetValue(stem, out string s) ? s : null;

        public static void LearnTalent(string stem, string name)
        {
            name = TextUtil.ForSpeech(name);
            if (string.IsNullOrWhiteSpace(name) || stem == null) return;
            if (!Talents.TryGetValue(stem, out string had) || had != name) { Talents[stem] = name; Log.Info($"learned talent {stem} = {name}"); Save(); }
        }
        public static bool KnowsCommodity(int n) => Commodities.ContainsKey(n);

        /// <summary>
        /// Load names learned in earlier sessions. They live in the user's local
        /// app data (%LOCALAPPDATA%\VoiceOfTheFrontiers\names.txt), not next to the
        /// exe: players unzip the companion anywhere, including folders an
        /// unsigned program may not be allowed to modify.
        /// </summary>
        public static void Load()
        {
            string dir = Log.DataDir;
            try { System.IO.Directory.CreateDirectory(dir); } catch (Exception ex) { Log.Exception("names dir", ex); }
            _file = System.IO.Path.Combine(dir, "names.txt");
            Log.Info("learned names file: " + _file);
            try
            {
                if (!System.IO.File.Exists(_file)) return;
                foreach (string line in System.IO.File.ReadAllLines(_file))
                {
                    var p = line.Split('\t');
                    if (p.Length >= 3 && p[0] == "talent") { Talents[p[1]] = p[2]; continue; }
                    if (p.Length < 3 || !int.TryParse(p[1], out int n)) continue;
                    if (p[0] == "faction") Factions[n] = FactionOnly(p[2]);
                    else if (p[0] == "commodity") Commodities[n] = p[2];
                }
                Log.Info($"names loaded: {Factions.Count} factions, {Commodities.Count} commodities");
            }
            catch (Exception ex) { Log.Exception("GameNames.Load", ex); }
        }

        private static void Save()
        {
            if (_file == null) return;
            try
            {
                var sb = new System.Text.StringBuilder();
                foreach (var kv in Factions) sb.Append("faction\t").Append(kv.Key).Append('\t').AppendLine(kv.Value);
                foreach (var kv in Commodities) sb.Append("commodity\t").Append(kv.Key).Append('\t').AppendLine(kv.Value);
                foreach (var kv in Talents) sb.Append("talent\t").Append(kv.Key).Append('\t').AppendLine(kv.Value);
                System.IO.File.WriteAllText(_file, sb.ToString(), new System.Text.UTF8Encoding(false));
            }
            catch (Exception ex) { Log.Exception("GameNames.Save", ex); }
        }

        public static void LearnFaction(int n, string name)
        {
            name = FactionOnly(TextUtil.ForSpeech(name));
            if (string.IsNullOrWhiteSpace(name)) return;
            // A longer form of a name already known ("House Thulun Territory") is not a new name.
            if (Factions.TryGetValue(n, out string had) && (had == name || name.StartsWith(had + " ", StringComparison.Ordinal))) return;
            Factions[n] = name;
            Log.Info($"learned faction banner {n} = {name}");
            Save();
        }

        private static readonly System.Text.RegularExpressions.Regex ZoneKind = new System.Text.RegularExpressions.Regex(
            @"\s+(?:Luxury\s+)?(?:Population|Tradeway|Industrial|High\s+Tech|Military|Religious|Farming|Mining|Research|Frontier|Outlaw|Wilderness|Pirate|Holy|Academic)\s+Zone$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>Zone lines name the faction and the zone's kind ("House Thulun Population Zone"); a banner is the faction.</summary>
        private static string FactionOnly(string name) => string.IsNullOrEmpty(name) ? name : ZoneKind.Replace(name, "").Trim();

        public static void LearnCommodity(int n, string name)
        {
            name = TextUtil.ForSpeech(name);
            if (string.IsNullOrWhiteSpace(name)) return;
            if (!Commodities.TryGetValue(n, out string had) || had != name) { Commodities[n] = name; Log.Info($"learned commodity {n} = {name}"); Save(); }
        }
    }
}
