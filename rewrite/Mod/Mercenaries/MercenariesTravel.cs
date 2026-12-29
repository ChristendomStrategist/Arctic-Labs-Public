using System;
using System.Collections.Generic;
using System.Linq;
using Assets;
using Hearthstone;
using Hearthstone.DataModels;
using HearthstoneAccess.Core;
using UnityEngine;

// The way into a bounty: the village's travel point (zone and difficulty; MercenariesVillageScreen uses
// MercenariesZonePortal), the bounty board (LettuceBountyBoardDisplay) and the team picker
// (LettuceBountyTeamSelectDisplay). Each choice takes two Enters: the first reads what was picked, the second goes on.
// The game's screens choose through widget events; here the same choice is made the way those events do (the fields and
// methods they set and call), and the game's own Play and Back buttons do the rest, so its checks and confirmation
// popups (read by the dialog reader) still apply. MercenariesHooks.cs makes the screens current.
namespace HearthstoneAccess
{
    internal static class MercenariesTravel
    {
        internal static string DifficultyName(LettuceBounty.MercenariesBountyDifficulty difficulty)
        {
            var key = $"GLUE_LETTUCE_{difficulty}_SUB_BUTTON";
            var text = GameStrings.Get(key);
            return string.IsNullOrEmpty(text) || text == key ? difficulty.ToString().ToLowerInvariant() : text;
        }

        internal static LettuceVillageDisplay.LettuceSceneTransitionPayload Payload(object display) =>
            display?.Field<object>("m_sceneTransitionPayload") as LettuceVillageDisplay.LettuceSceneTransitionPayload;

        // The travel point with a bounty already under way goes straight to its map. LettuceVillageZonePortal's
        // TryNavigatingDirectlyToMap builds the same payload, but hands it to the village screen by an event sent up
        // from the portal's object, which goes nowhere right after the travel point is built. Here the village screen
        // is asked directly, as its TRANSITION_SCENE handler does.
        internal static bool TryGoToActiveMap()
        {
            var map = NetCache.Get()?.GetNetObject<NetCache.NetCacheLettuceMap>()?.Map;
            if (map == null || !map.Active)
            {
                return false;
            }
            var bounty = GameDbf.LettuceBounty.GetRecord((int)map.BountyId);
            var set = bounty == null ? null : GameDbf.LettuceBountySet.GetRecord(bounty.BountySetId);
            var display = Live.Newest<LettuceVillage>()?.Field<LettuceVillageDisplay>("m_display");
            if (set == null || display == null)
            {
                return false;
            }
            var payload = new LettuceVillageDisplay.LettuceSceneTransitionPayload
            {
                m_SelectedBountySet = set,
                m_DifficultyMode = bounty.DifficultyMode
            };
            if (set.IsTutorial)
            {
                payload.m_SelectedBounty = GameDbf.LettuceBounty.GetRecord(r => r.BountySetId == set.ID);
            }
            ModLog.Info($"mercenaries: travel point goes to the bounty under way ({bounty.ID})");
            if (!Network.IsLoggedIn())
            {
                DialogManager.Get().ShowReconnectHelperDialog();
                return true;
            }
            display.SetNextModeAndHandleTransition(SceneMgr.Mode.LETTUCE_MAP, SceneMgr.TransitionHandlerType.NEXT_SCENE, payload);
            return true;
        }

        // A team in a list you move through with left and right, as a deck is: its name (and whether it's the selected
        // one), then its mercenaries, then what stops it playing
        internal static List<string> TeamLines(LettuceTeam team, bool selected)
        {
            var names = new List<string>();
            foreach (var merc in team.GetMercs())
            {
                names.Add(!string.IsNullOrEmpty(merc.m_mercName) ? merc.m_mercName : DefLoader.Get().GetEntityDef(merc.GetCardId())?.GetName() ?? "");
            }
            string name = names.Count == 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TEAM_EMPTY", "{0}, empty", team.Name) : team.Name;
            var lines = new List<string> { selected ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TEAM_SELECTED", "{0}, selected", name) : name };
            if (names.Count > 0)
            {
                lines.Add(string.Join(", ", names));
            }
            if (!team.IsValid())
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TEAM_NOT_COMPLETE", "not complete"));
            }
            if (team.DoesContainDisabledMerc())
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TEAM_HAS_DISABLED", "has a mercenary that can't play"));
            }
            return lines;
        }
    }

    // The travel point's zones (part of the village screen)
    internal class MercenariesZonePortal
    {
        private readonly IUiComponent m_owner;
        private LettuceLobbyChooserSubButton m_pending;

        // The zones come one by one after the popup opens (since when), and are read once they're all there
        private float m_openedAt = -1f;
        private bool m_waited;
        private int m_difficultySteps;

        // How long it waits for one that doesn't come
        private const float LoadingTime = 3f;

        internal MercenariesZonePortal(IUiComponent owner)
        {
            m_owner = owner;
        }

        // The travel point is closed
        internal void Reset()
        {
            m_pending = null;
            m_openedAt = -1f;
            m_waited = false;
            m_difficultySteps = 0;
        }

        // Enter can open the portal between two village polls. Remember only the direction
        // of a difficulty change until the real groups exist. Never queue a selection.
        internal bool DeferTab(bool opening)
        {
            if (!opening && !m_waited && m_pending == null) return false;
            int step = KeyBinding.READ_NEXT_VALID_ITEM.IsPressed() ? 1 : KeyBinding.READ_PREV_VALID_ITEM.IsPressed() ? -1 : 0;
            if (step == 0) return false;
            m_pending = null; // A trip back to the same difficulty still needs a fresh preview.
            if (!opening && !m_waited) return false;
            m_difficultySteps += step;
            return true;
        }

        private static LettuceLobbyChooserTray Tray(LettuceVillageZonePortal portal) => portal?.Field<LettuceLobbyChooserTray>("m_lettuceLobbyChooserTray");

        // Every zone in each of its difficulties, in the game's order
        private static List<LettuceLobbyChooserSubButton> Zones(LettuceVillageZonePortal portal) =>
            (Tray(portal)?.Field<List<ChooserButton>>("m_ChooserButtons") ?? new List<ChooserButton>())
                .SelectMany(button => button?.GetSubButtons() ?? new ChooserSubButton[0]).Select(zone => zone as LettuceLobbyChooserSubButton)
                .Where(zone => zone != null && zone.GetBountySetRecord() != null).ToList();

        private bool IsLoading(LettuceVillageZonePortal portal) => Zones(portal).Count == 0 ||
            (Tray(portal).Field<int>("m_numButtonsLoading") > 0 && Time.realtimeSinceStartup - m_openedAt < LoadingTime);

        // What the menu is made from
        internal string Signature(LettuceVillageZonePortal portal) => $"zones{Zones(portal).Count}{IsLoading(portal)}";

        // True once, when the zones have come after "Loading" was said
        internal bool TakeReadRequest(LettuceVillageZonePortal portal)
        {
            bool read = m_waited && !IsLoading(portal);
            m_waited &= !read;
            return read;
        }

        internal MercenariesMenu BuildMenu(LettuceVillageZonePortal portal, Action close)
        {
            m_pending = null;
            m_openedAt = m_openedAt < 0f ? Time.realtimeSinceStartup : m_openedAt;
            string title = GameStrings.Get("GLUE_LETTUCE_VILLAGE_ZONES_TITLE");
            if (IsLoading(portal))
            {
                m_waited = true;
                return MercenariesMenu.Loading(m_owner, title, close);
            }
            m_waited = false;
            // Left and right between zones, up and down through the one you're on, Tab through the difficulties; it starts
            // on the zone the game has chosen, the one you were in last. Backspace closes it
            var menu = MercenariesMenu.ByDifficulty(m_owner, title, close, m_difficultySteps);
            menu.OnLeaveItem = () => m_pending = null;
            m_difficultySteps = 0;
            var chosen = Tray(portal).Field<ChooserSubButton>("m_SelectedSubButton");
            foreach (var zone in Zones(portal))
            {
                int setId = zone.GetBountySetRecord().ID;
                var difficulty = zone.GetDifficulty();
                menu.AddInGroup(MercenariesTravel.DifficultyName(difficulty), ZoneLines(zone), () => Choose(portal, setId, difficulty), zoneId: setId);
                if (zone == chosen)
                {
                    menu.StartHere();
                }
            }
            return menu;
        }

        // Its name (locked, or with bounties you haven't seen yet, as the game marks it), why it's locked, and the game's
        // words about it
        private static List<string> ZoneLines(LettuceLobbyChooserSubButton zone)
        {
            var set = zone.GetBountySetRecord();
            string name = set.Name?.GetString() ?? "";
            bool locked = zone.GetLockedReason() != MercenariesDataUtil.MercenariesBountyLockedReason.UNLOCKED;
            string mark = locked ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LOCKED", "locked")
                : GameUi.IsOn(zone.m_unlocksCounter) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEW", "new") : null;
            var about = zone.GetDifficulty() switch
            {
                LettuceBounty.MercenariesBountyDifficulty.HEROIC => set.DescriptionHeroic,
                LettuceBounty.MercenariesBountyDifficulty.MYTHIC => set.DescriptionMythic,
                _ => set.DescriptionNormal,
            };
            return new List<string> { mark == null ? name : $"{name}, {mark}", locked ? WhyLocked(zone) : null, about?.GetString(),
                zone.GetDifficulty() == LettuceBounty.MercenariesBountyDifficulty.MYTHIC ? BossRushReset() : null };
        }

        private static string BossRushReset()
        {
            var player = NetCache.Get()?.GetNetObject<NetCache.NetCacheMercenariesPlayerInfo>();
            var clock = BnetBar.Get();
            if (player == null || clock == null || !clock.TryGetServerTimeUTC(out var utc) || player.GeneratedBountyResetTime <= utc) return null;
            var remaining = player.GeneratedBountyResetTime - utc;
            if (remaining.TotalDays >= 1) return GameStrings.Format("GLUE_MERCENARIES_TRAVELPOINT_RESET_INDAYS", remaining.Days);
            if (remaining.TotalHours < 1) return GameStrings.Get("GLUE_MERCENARIES_TRAVELPOINT_RESET_SOON");
            return GameStrings.Format("GLUE_MERCENARIES_TRAVELPOINT_RESET_INHOURS", remaining.Hours);
        }

        // The words the popup shows for it once it's chosen (LettuceVillageZonePortal.SetLockedReasonOnDataModel)
        private static string WhyLocked(LettuceLobbyChooserSubButton zone)
        {
            if (!string.IsNullOrEmpty(zone.GetCustomLockedText()))
            {
                return zone.GetCustomLockedText();
            }
            const string reason = "GLUE_LETTUCE_BOUNTY_LOCKED_REASON_";
            switch (zone.GetLockedReason())
            {
                case MercenariesDataUtil.MercenariesBountyLockedReason.COMING_SOON:
                    return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COMING_SOON_ITEM", "coming soon");
                case MercenariesDataUtil.MercenariesBountyLockedReason.EVENT_NOT_STARTED:
                case MercenariesDataUtil.MercenariesBountyLockedReason.EVENT_NOT_COMPLETE:
                    return GameStrings.Get(reason + "EVENT_NOT_STARTED");
                case MercenariesDataUtil.MercenariesBountyLockedReason.EVENT_NOT_ACTIVE:
                    return GameStrings.Get(reason + "EVENT_NOT_ACTIVE");
                case MercenariesDataUtil.MercenariesBountyLockedReason.EVENT_ENDED:
                    return GameStrings.Get(reason + "EVENT_ENDED");
                case MercenariesDataUtil.MercenariesBountyLockedReason.PVE_BUILDING_NEEDS_UPGRADE:
                    return GameStrings.Get(reason + "BLDG_NEEDS_UPGRADE");
                case MercenariesDataUtil.MercenariesBountyLockedReason.PREVIOUS_ZONES_INCOMPLETE:
                    const int ahune = 78; // the bounty the game has words of its own for
                    return GameStrings.Get(reason + (zone.GetBountySetRecord().RequiredCompletedBounty == ahune ? "PRV_ZONES_INCOMPLETE_AHUNE" : "PRV_ZONES_INCOMPLETE"));
                default:
                    return null;
            }
        }

        private void RetryTravel() => Ui.Output(m_owner, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_RETRY_TRAVEL", "Couldn't confirm the zone and difficulty. Press Enter to try again"));

        private void Choose(LettuceVillageZonePortal portal, int setId, LettuceBounty.MercenariesBountyDifficulty difficulty)
        {
            var pending = m_pending;
            m_pending = null;
            // Buttons can be rebuilt while the menu is open. Resolve the row the player heard.
            var zone = Zones(portal).FirstOrDefault(z => z.GetBountySetRecord().ID == setId && z.GetDifficulty() == difficulty);
            if (zone == null)
            {
                RetryTravel();
                return;
            }
            if (pending != zone)
            {
                zone.TriggerRelease();
            }
            // A release can be ignored. Check what NavigateToMap will use on both Enters,
            // since another selection can also replace the preview before confirmation.
            var selected = Tray(portal)?.GetSelectedModeInfo();
            var data = portal.Field<MercenaryVillageZonePortalDataModel>("m_dataModel");
            if (selected?.Mode != SceneMgr.Mode.LETTUCE_BOUNTY_BOARD || selected.BountySetRecord?.ID != setId ||
                selected.Difficulty != difficulty || data == null)
            {
                ModLog.Detail($"Mercenaries travel expected {setId} {difficulty}, got {selected?.BountySetRecord?.ID} {selected?.Difficulty}");
                RetryTravel();
                return;
            }
            if (selected.Locked || data.IsSelectedModeLocked || zone.GetLockedReason() != MercenariesDataUtil.MercenariesBountyLockedReason.UNLOCKED)
            {
                var reason = data.IsSelectedModeLocked ? data.SelectedModeLockedReason : null;
                if (string.IsNullOrEmpty(reason))
                {
                    reason = WhyLocked(zone);
                }
                Ui.Output(m_owner, string.IsNullOrEmpty(reason) ? Text.Get("ACCESSIBILITY_SCREEN_MISSION_LOCKED", "Locked") : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LOCKED_REASON", "Locked. {0}", reason));
                return;
            }
            var choose = portal.Field<PlayButton>("m_chooseButton");
            if (!GameUi.IsOn(zone) || !zone.IsEnabled(UIEventType.RELEASE) ||
                !GameUi.IsOn(choose) || !choose.IsEnabled(UIEventType.RELEASE))
            {
                RetryTravel();
                return;
            }
            if (pending != zone)
            {
                m_pending = zone;
                var destination = SpokenText.CombineSentences(selected.BountySetRecord.Name?.GetString() ?? "", MercenariesTravel.DifficultyName(difficulty));
                var description = data.SelectedZoneDescription;
                var prompt = string.IsNullOrEmpty(description) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONFIRM_TRAVEL", "Press Enter again to travel") : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONFIRM_TRAVEL_DESCRIBED", "{0} Press Enter again to travel", description);
                Ui.Output(m_owner, SpokenText.CombineSentences(destination, prompt));
                return;
            }
            Ui.Output(m_owner, CommonWords.GLOBAL_LOADING);
            choose.TriggerRelease();
        }
    }

    // The bounty board
    internal class MercenariesBountyScreen : MercenariesDisplayScreen<LettuceBountyBoardDisplay>
    {
        private static readonly MercenariesBountyScreen s_instance = new MercenariesBountyScreen();

        internal static MercenariesBountyScreen Get() => s_instance;

        private int m_pending = -1;

        private LettuceBountyBoardDataModel Data => m_display?.Field<LettuceBountyBoardDataModel>("m_bountyBoardDataModel");

        protected override void BuildMenu()
        {
            m_pending = -1;
            var data = Data;
            // Left and right between the bounties, up and down through the one you're on; Backspace goes back
            var title = string.IsNullOrEmpty(data?.HeaderText) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BOUNTIES", "Bounties") : data.HeaderText;
            if (data != null && data.DifficultyMode != LettuceBounty.MercenariesBountyDifficulty.NONE)
            {
                title = SpokenText.CombineSentences(title, MercenariesTravel.DifficultyName(data.DifficultyMode));
            }
            m_menu = MercenariesMenu.Choice(this, title, GoBack);
            m_menu.OnLeaveItem = () => m_pending = -1;
            if (data?.Bounties != null)
            {
                foreach (var bounty in data.Bounties)
                {
                    var b = bounty;
                    var lines = BountyLines(b, out string name);
                    m_menu.AddOption(lines, () => Choose(b), name: name);
                }
            }
            if (data?.DifficultyMode == LettuceBounty.MercenariesBountyDifficulty.MYTHIC)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MYTHIC_LEVEL_OPTION", "Mythic level {0}, Enter to change", m_display.CurrentMythicLevel), ChooseMythicLevel);
            }
            // A Boss Rush board's help button (the board shows it for its Boss Rush set: OnSlidingTrayAnimationComplete)
            if (data?.BountySetShortGuid == "BR")
            {
                m_menu.AddOption(GameStrings.Get("GLUE_LETTUCE_MERCENARY_TUTORIAL_BOSS_RUSH_TITLE"), () => GameUi.Send(m_display.m_widgetTemplate, "OPEN_BOSS_RUSH_TUTORIAL"));
            }
        }

        // The mythic level slider as a list of its stops (1, then steps of 5, as the slider moves); choosing one does
        // what the selector's Set button does
        private void ChooseMythicLevel()
        {
            var info = NetCache.Get()?.GetNetObject<NetCache.NetCacheMercenariesPlayerInfo>();
            if (info == null)
            {
                Ui.Output(this, CommonWords.GLOBAL_LOADING);
                return;
            }
            int min = info.MinMythicBountyLevel == 1 ? 1 : (int)(Math.Ceiling(info.MinMythicBountyLevel / 5f) * 5);
            int max = (int)(Math.Floor(info.MaxMythicBountyLevel / 5f) * 5);
            var levels = new List<int>();
            if (min == 1)
            {
                levels.Add(1);
            }
            for (int level = Math.Max(5, min); level <= max; level += 5)
            {
                levels.Add(level);
            }
            if (levels.Count == 0)
            {
                levels.Add(Math.Max(1, info.MinMythicBountyLevel));
            }
            m_menu = new MercenariesMenu(this, GameStrings.Get("GLUE_MERCENARIES_MYTHICSCALER_TITLE"), BuildMenuAndRead);
            foreach (var level in levels)
            {
                int l = level;
                m_menu.AddOption(l == m_display.CurrentMythicLevel ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LEVEL_CURRENT", "Level {0}, current", l) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LEVEL_NUMBER", "Level {0}", l), () =>
                {
                    // As the game's SET_MYTHIC_LEVEL does
                    m_display.SetProperty("CurrentMythicLevel", l);
                    LettuceVillageDataUtil.UpdateCurrentSavedMythicBountyLevel(l);
                    ModLog.Detail($"Mercenaries mythic level {l}");
                    BuildMenuAndRead();
                });
            }
            m_menu.AddOption(CommonWords.SCREEN_GO_BACK, BuildMenuAndRead);
            m_menu.StartReading();
        }

        // The boss's name first, then the level once: unless a bounty has a poster name of its own, the game's poster
        // says just its level ("Level 4")
        private static List<string> BountyLines(LettuceBountyDataModel bounty, out string name)
        {
            var record = GameDbf.LettuceBounty.GetRecord(bounty.BountyId);
            var parts = new List<string>();
            string poster = bounty.PosterText;
            string bossName = null;
            bool hasBoss = record != null && LettuceVillageDataUtil.TryGetBountyBossData(record, out bossName, out var _) && !string.IsNullOrEmpty(bossName);
            bool posterIsLevel = record != null && !string.IsNullOrEmpty(poster) && poster == GameStrings.Format("GLUE_LETTUCE_BOUNTY_POSTER_TEXT", record.BountyLevel);
            // Match the name that's spoken first. A generic level or lock status isn't a name.
            name = !string.IsNullOrEmpty(poster) && !posterIsLevel ? poster : hasBoss ? bossName : null;
            if (!string.IsNullOrEmpty(poster) && !(posterIsLevel && hasBoss))
            {
                parts.Add(poster);
            }
            if (hasBoss && bossName != poster)
            {
                parts.Add(bossName);
            }
            if (record != null && !(posterIsLevel && !hasBoss))
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LEVEL", "level {0}", record.BountyLevel));
            }
            if (bounty.IsComingSoon)
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COMING_SOON_ITEM", "coming soon"));
            }
            else if (bounty.IsLocked || bounty.IsEventLocked)
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LOCKED", "locked"));
            }
            else if (bounty.Complete)
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COMPLETED", "completed"));
            }
            if (bounty.IsNew)
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEW", "new"));
            }
            if (bounty.BestMythicLevel > 0)
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BEST_MYTHIC_LEVEL", "best mythic level {0}", bounty.BestMythicLevel));
            }
            return parts;
        }

        internal static List<string> BossRewards(LettuceBountyDbfRecord record)
        {
            var lines = new List<string>();
            // The game gives the descriptions as text keys (its screen looks them up) and the rewards as a list
            var items = LettuceVillageDataUtil.GetFinalBossRewards(record, out string rewards, out string extra);
            if (!string.IsNullOrEmpty(rewards))
            {
                lines.Add(GameStrings.Get(rewards));
            }
            var names = new List<string>();
            foreach (var item in items)
            {
                if (item?.MercenaryCoin != null && !string.IsNullOrEmpty(item.MercenaryCoin.MercenaryName))
                {
                    names.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NAMED_COINS", "{0} coins", item.MercenaryCoin.MercenaryName));
                }
                else if (item?.ItemType == RewardItemType.MERCENARY_RENOWN)
                {
                    names.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_RENOWN", "Renown"));
                }
            }
            if (names.Count > 0)
            {
                lines.Add(string.Join(", ", names) + ".");
            }
            if (!string.IsNullOrEmpty(extra))
            {
                lines.Add(GameStrings.Get(extra));
            }
            return lines;
        }

        private void Choose(LettuceBountyDataModel bounty)
        {
            int pending = m_pending;
            m_pending = -1;
            if (Data?.Bounties?.Contains(bounty) != true)
            {
                BuildMenuAndRead();
                return;
            }
            var record = GameDbf.LettuceBounty.GetRecord(bounty.BountyId);
            if (record == null)
            {
                return;
            }
            bool playable = !bounty.IsDisabled && !bounty.IsLocked && !bounty.IsEventLocked && !bounty.IsComingSoon && bounty.Available;
            if (!playable)
            {
                Ui.Output(this, bounty.IsComingSoon ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COMING_SOON", "Coming soon") : Text.Get("ACCESSIBILITY_SCREEN_MISSION_LOCKED", "Locked"));
                return;
            }
            if (pending != bounty.BountyId)
            {
                m_pending = bounty.BountyId;
                var lines = BossRewards(record);
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONFIRM_CHOOSE_TEAM", "Press Enter again to choose your party"));
                Ui.Output(this, string.Join(" ", lines));
                return;
            }
            if (!(NetCache.Get().GetNetObject<NetCache.NetCacheFeatures>()?.Games?.MercenariesAI ?? false))
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BOUNTIES_UNAVAILABLE", "Bounties are unavailable right now"));
                return;
            }
            // What the board's OnBountySelected does with the chosen bounty, then its Play button
            var payload = MercenariesTravel.Payload(m_display);
            if (payload == null)
            {
                return;
            }
            payload.m_SelectedBounty = record;
            var data = Data;
            if (data != null)
            {
                data.CurrentSelectedBountyRecordId = record.ID;
            }
            Ui.Output(this, CommonWords.GLOBAL_LOADING);
            Play();
        }
    }

    // The team picker before a bounty
    internal class MercenariesTeamScreen : MercenariesPartyScreen<LettuceBountyTeamSelectDisplay>
    {
        private static readonly MercenariesTeamScreen s_instance = new MercenariesTeamScreen();

        internal static MercenariesTeamScreen Get() => s_instance;

        internal static bool IsReady(LettuceBountyTeamSelectDisplay display) =>
            display.Field<bool>("m_playButtonFinishedLoading") && display.Field<bool>("m_teamListFinishedLoading");

        protected override string ConfirmText => Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONFIRM_START", "Press Enter again to start");

        protected override bool StillListed(LettuceTeam party) =>
            m_display.Field<List<LettuceTeam>>("m_teamList")?.Exists(p => p != null && p.ID == party.ID) ?? true;

        protected override void BuildMenu()
        {
            var header = (Reflect.Call(m_display, "GetBountyTeamSelectDataModel") as LettuceBountyTeamSelectDataModel)?.HeaderText;
            m_menu = MercenariesMenu.Choice(this, string.IsNullOrEmpty(header) ? GameStrings.Get("GLUE_LETTUCE_DECK_SELECT_TITLE") : header, GoBack);
            AddParties(m_display.Field<List<LettuceTeam>>("m_teamList") ?? CollectionManager.Get().GetTeams(), null);
            AddEditParties();
        }

        protected override void OnSelected(LettuceTeam party)
        {
            var payload = MercenariesTravel.Payload(m_display);
            if (payload != null)
            {
                payload.m_TeamId = party.ID;
            }
            Remember(party);
        }
    }
}
