using System;
using System.Collections.Generic;

namespace VoiceOfTheFrontiers.Access
{
    /// <summary>Spoken names for the game's screen classes; unknown ones are de-CamelCased.</summary>
    internal static class ScreenNames
    {
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "CCGMainMenu", "Main menu" },
            { "CCGOptionsKeybinding", "Key bindings" },
            { "STNewGame", "New game" },
            { "STNewGameProfile", "Prepare your captain" },
            { "STNewGameAttributes", "Attributes" },
            { "STNewGameContacts", "Starting contacts" },
            { "STNewGameDifficulty", "Difficulty" },
            { "STNewGameFactionList", "Choose faction" },
            { "STNewGameMapList", "Choose map" },
            { "STNewGameNewMap", "New map" },
            { "STNewGamePriorityList", "Priorities" },
            { "STNewGameProfession", "Profession" },
            { "STNewGameShipList", "Choose ship" },
            { "STNewGameSkills", "Skills" },
            { "STGameSaveSlotMenu", "Save slots" },
            { "STMenuManageGames", "Manage games" },
            { "STMenuCredits", "Credits" },
            { "STMenuUnlocks", "Unlocks" },
            { "STLoreLibrary", "Library" },
            { "STLoadingSceneRegionMap", "Loading" },
            { "STRegionMapScene", "Map" },
            { "STQuadrantMap", "Galactic map" },
            { "STZone", "Landing zone" },
            { "STWorldOrbit", "Orbit" },
            { "STWorldList", "Worlds" },
            { "STCombatShip", "Ship combat" },
            { "STCombatCrew", "Crew combat" },
            { "STCombatShipPreamble", "Ship encounter" },
            { "STCombatResolutionVictory", "Victory" },
            { "STCombatResolutionDefeat", "Defeat" },
            { "STCombatResolutionDraw", "Combat ended" },
            { "STStatusMain", "Status" },
            { "STStatusGameOver", "Game over" },
            { "STShipMutiny", "Mutiny" },
            { "STGateJump", "Jump gate" },
            { "STEMenuBox", "Menu" },
            { "STEMenuBoxCombat", "Menu" },
            { "STESelectBlockBox", "Choose" },
            { "STBarkBox", "Message" },
            { "STBlockPlayer", "Story" },
            { "STWorldOrbitOps", "Orbit operations" },
            { "STCombatCrewSelect", "Choose boarding party" },
            { "STCombatResolutionVictoryCrew", "Boarding victory" },
            { "STCombatResolutionDefeatCrew", "Boarding defeat" },
            { "STCombatResolutionVictoryCargo", "Loot cargo" },
            { "STCombatResolutionVictoryEnslave", "Prisoners" },
            { "STStatusCrewList", "Crew manifest" },
            { "STStatusCrewDetail", "Crew member" },
            { "STStatusCrewEquip", "Crew equipment" },
            { "STStatusCrewStudio", "Crew appearance" },
            { "STStatusTalentList", "Talents" },
            { "STStatusCargoList", "Cargo hold" },
            { "STStatusMissionList", "Missions" },
            { "STStatusContactList", "Contacts" },
            { "STStatusRumorList", "Rumors" },
            { "STStatusCaptainsLog", "Captain's log" },
            { "STZoneContactDetails", "Contact" },
            { "STZoneRecruit", "Recruit crew" },
            { "STZoneExplore", "Explore" },
            { "STZoneMissionRun", "Mission" },
            { "STZoneStarportNewShip", "Shipyard" },
            { "STZoneStarportDryDock", "Dry dock" },
            { "STZoneStarportRepair", "Repair" },
            { "STZoneStarportComponents", "Ship components" },
            { "STZoneStarportNewCraft", "New craft" },
            { "STZoneStarportRepComp", "Component repair" },
            { "STZoneContactMissionOffer", "Mission offer" },
            { "STZoneContactDataList", "Contact services" },
            { "STZoneMarketOps", "Market operations" },
            { "STZoneSpiceHall", "Spice hall" },
            { "STZoneSpiceHallBase", "Spice hall" },
            { "STZoneSpiceHallDoctorCrew", "Doctor" },
            { "STZoneSpiceHallPayCrew", "Pay wages" },
            { "STZoneSpiceHallSpiceCrew", "Spice hall leave" },
            { "STZoneStashPut", "Stash" },
            { "STZoneBaseRoller", "Roll" },
            { "STStatusAwardList", "Awards" },
            { "STStatusCraftCrewSelect", "Choose crew" },
            { "STStatusCrewArmorList", "Armor" },
            { "STStatusCrewBlobList", "Accessories" },
            { "STStatusCrewGearList", "Gear" },
            { "STStatusCrewWeaponList", "Weapons" },
            { "STStatusDataList", "Intel" },
            { "STStatusJobList", "Jobs" },
            { "STStatusMissionItemList", "Mission items" },
            { "STStatusMissionStepList", "Mission steps" },
            { "STStatusQuestStepList", "Quest steps" },
            { "STStatusScoreList", "Scores" },
            { "STStatusTalentSummary", "Talent summary" },
            { "STLayerCommandList", "Commands" },
            { "STQuadrantMapPreview", "Map preview" },
            { "STWorldListMapPreview", "Map preview" },
            { "STCombatRouter", "Combat" },
        };

        private static readonly Dictionary<string, string> Panels = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "STWorldList", "Star Atlas" },
            { "STStatusRankList", "Faction politics" },
            { "STZoneExchangeBuy", "Exchange" },
            { "STZoneExchangeSell", "Exchange, sell" },
        };

        // Dialogs worth naming when they show no heading of their own (story barks and
        // choice boxes are not: their words say what they are).
        private static readonly Dictionary<string, string> Dialogs = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "STEMenuBox", "Game menu" },
            { "STEMenuBoxCombat", "Game menu" },
            { "CCGOptionsMenu", "Options" },
            { "STGameSaveSlotMenu", "Save slots" },
        };

        /// <summary>Name of a dialog, or null when its text should speak for itself.</summary>
        public static string ForDialog(ScreenModel m)
        {
            string cls = Game.Rtti.Short(m?.Root?.Class);
            return cls != null && Dialogs.TryGetValue(cls, out string n) ? n : null;
        }

        /// <summary>Name of a panel opened over a screen (used when it shows no heading).</summary>
        public static string ForPanel(Game.UiNode panel)
        {
            string cls = Game.Rtti.Short(panel?.Class);
            if (cls == null) return "Panel";
            return Panels.TryGetValue(cls, out string n) ? n : (Names.TryGetValue(cls, out n) ? n : Labels.Words(cls));
        }

        public static string For(ScreenModel m)
        {
            string cls = Game.Rtti.Short(m?.ScreenClass);
            if (cls == null) return "Screen";
            if (Names.TryGetValue(cls, out string n)) return n;
            if (cls.StartsWith("STCinema", StringComparison.Ordinal)) return "Story";
            return Labels.Words(cls);
        }
    }
}
