using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using UnityEngine;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The Mercenaries Tavern (its collection): mercenaries, ability upgrades, equipment, portraits and teams as menus
    partial class MercenariesCollectionScreen : IUiScreen
    {
        private enum State { LOADING, MAIN, MERC_LIST, TEAM_LIST, TEAM_EDIT_LIST, TEAM_DELETE_LIST, DETAIL, PORTRAITS, TEAM_EDIT, TEAM_MERCS, TEAM_ADD, RECRUIT };

        private State m_curState = State.LOADING;

        // The part of the main screen the player picked; DETAIL and TEAM_EDIT come from the game's own state
        private State m_mainSubState = State.MAIN;

        // The same in a party that's open: TEAM_EDIT, its menu, or TEAM_MERCS or TEAM_ADD, opened from that
        private State m_teamSubState = State.TEAM_EDIT;

        // The one of those you've just come back from to the party's menu, which starts there
        private State m_teamMenuAt = State.TEAM_EDIT;

        // In a mercenary's details: their portraits are open (the game's Portraits panel)
        private bool m_inPortraits;

        // Where a list starts when you come back to it: the mercenary (its id) or party you opened from it, or a
        // mercenary's portrait
        private int m_lastMerc;
        private bool m_fromMaxed;
        private float m_maxedUntil;
        private long m_lastParty;
        private float m_openingPartyUntil;
        private bool m_atPortrait;

        // Until when a party that's open may be one the game is filling from the clipboard
        private float m_fillingUntil;

        private LettuceCollectionDisplay m_display;

        private MercenariesMenu m_menu;

        private string m_signature;

        private float m_nextPoll;

        private LettuceAbility m_pendingUpgrade;
        private int m_pendingTier, m_pendingCost;

        // The portrait or equipment just picked, which Enter again gives to the parties that have another one
        private object m_pendingForParties;

        // An upgrade sent to the server, said when it comes through
        private LettuceAbility m_upgradeSent;
        private int m_upgradeSentTier;
        private float m_upgradeSentAt;

        private static MercenariesCollectionScreen s_instance = new MercenariesCollectionScreen();

        internal static MercenariesCollectionScreen Get()
        {
            return s_instance;
        }

        internal void OnCollectionReady(LettuceCollectionDisplay display)
        {
            if (!MercenariesWords.IsSupportEnabled())
            {
                return;
            }
            try
            {
                m_display = display;
                m_curState = State.LOADING;
                m_mainSubState = State.MAIN;
                m_teamSubState = State.TEAM_EDIT;
                m_inPortraits = false;
                m_menu = null;
                m_signature = null;
                m_pendingUpgrade = null;
                m_pendingForParties = null;
                m_lastMerc = 0;
                m_fromMaxed = false;
                m_renownQuote = null;
                m_lastParty = 0;
                m_openingPartyUntil = 0;
                ModLog.Detail("Mercenaries collection ready");
                Ui.SetScreen(this);
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
        }

        private State GetWantedState()
        {
            if (m_display == null)
            {
                return State.LOADING;
            }
            if (m_display.IsMercenaryDetailsDisplayActive())
            {
                return m_inPortraits ? State.PORTRAITS : State.DETAIL;
            }
            m_inPortraits = false;
            var collection = CollectionManager.Get();
            var party = collection?.GetEditingTeam();
            if (party != null)
            {
                m_openingPartyUntil = 0;
                // (one that's being closed or deleted is on its way out: the list is next)
                bool leaving = party.IsBeingDeleted() || !collection.IsInEditTeamMode();
                return leaving || IsBeingFilled ? State.LOADING : m_teamSubState;
            }
            m_teamSubState = State.TEAM_EDIT;
            return m_mainSubState;
        }

        public void HandleInput()
        {
            if (m_display == null)
            {
                // The tavern closed without another screen taking over
                MercenariesVillageScreen.Get().TryRefocus();
                return;
            }
            try
            {
                if (Time.realtimeSinceStartup >= m_nextPoll || KeyContext.Down.Any())
                {
                    m_nextPoll = Time.realtimeSinceStartup + 0.25f;
                    CheckUpgradeDone();
                    MercenariesPartyOptions.CloseDeleted();
                    var wanted = GetWantedState();
                    if (wanted != m_curState)
                    {
                        ModLog.Detail($"Mercenaries collection state {m_curState} -> {wanted}");
                        m_curState = wanted;
                        m_renownQuote = null;
                        m_pendingUpgrade = null;
                        m_pendingForParties = null;
                        SetupMenu(true);
                        return; // (a key pressed now was for what was there before)
                    }
                    var signature = BuildSignature();
                    if (signature != m_signature)
                    {
                        SetupMenu(false);
                    }
                    // A second Enter belongs to the choice we asked about, only while it's selected.
                    if ((m_pendingUpgrade != null || m_pendingRecruit != null || m_pendingForParties != null || m_renownQuote.HasValue)
                        && (KeyBinding.READ_NEXT_ITEM.IsPressed() || KeyBinding.READ_PREV_ITEM.IsPressed()
                            || KeyBinding.READ_FIRST_ITEM.IsPressed() || KeyBinding.READ_LAST_ITEM.IsPressed()
                            || KeyBinding.READ_NEXT_VALID_ITEM.IsPressed() || KeyBinding.READ_PREV_VALID_ITEM.IsPressed()))
                    {
                        ClearConfirmations();
                    }
                }
                m_menu?.HandlePopupInput();
            }
            catch (Exception e)
            {
                ModLog.Error(e);
            }
        }

        // Control+F in the lists of mercenaries, with the game's search box for them. It finds what the game's own search
        // does (CollectionManager.FindMercenaries with the words), and lasts while you're in that list.
        private CollectionSearch SearchBox => m_display?.m_search;

        private string SearchWords => MercenariesSearch.WordsIn(SearchBox);

        private void OpenSearch() => MercenariesSearch.Open(this, SearchBox, () =>
        {
            m_lastMerc = 0; // what was found, from the first one
            SetupMenu(true);
        });

        private void CheckUpgradeDone()
        {
            CheckRenown();
            if (m_maxedUntil > Time.realtimeSinceStartup && m_curState == State.DETAIL &&
                m_display.GetMercenaryDetailsDisplay()?.ShowFullyUpgradeMercIfNeeded() == true)
                m_maxedUntil = 0;
            if (m_recruitSent != null && m_recruitSent.m_owned)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CRAFTED", "Crafted {0}", GetMercName(m_recruitSent)));
                m_recruitSent = null;
            }
            else if (m_recruitSent != null && Time.realtimeSinceStartup - m_recruitSentAt > 15f)
            {
                m_recruitSent = null;
            }
            if (m_upgradeSent == null)
            {
                return;
            }
            if (m_upgradeSent.m_tier >= m_upgradeSentTier)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_UPGRADED_TO_TIER", "Upgraded to tier {0}", m_upgradeSent.m_tier));
                m_upgradeSent = null;
                m_maxedUntil = Time.realtimeSinceStartup + 10f;
            }
            else if (Time.realtimeSinceStartup - m_upgradeSentAt > 15f)
            {
                m_upgradeSent = null;
                Ui.Output(this, UpgradeFailed());
            }
        }

        // The village tutorial's "upgrade an ability" step: the game points at one mercenary and one ability; here
        // they're marked, and the tutorial line goes to them
        private bool TutorialActive => m_display != null && m_display.TutorialShouldShowAbilityUpgrade();

        private static LettuceMercenary TutorialMerc()
        {
            foreach (var merc in GetOwnedMercenaries())
            {
                if (merc.CanAnyAbilityBeUpgraded())
                {
                    return merc;
                }
            }
            return null;
        }

        private string TutorialText()
        {
            var text = TipBubbles.TextOf(m_display.Field<Notification>("m_helpPopup"));
            return string.IsNullOrEmpty(text) ? GameStrings.Get("GLUE_LETTUCE_COLLECTION_TUTORIAL01") : text;
        }

        #region Data

        // search: words for the game's own search (names, roles and the rest, as its search box takes them), or null
        private static List<LettuceMercenary> GetOwnedMercenaries(string search = null)
        {
            var result = CollectionManager.Get().FindMercenaries(string.IsNullOrEmpty(search) ? null : search, true, null, null, true).m_mercenaries;
            return result ?? new List<LettuceMercenary>();
        }

        private static string GetMercName(LettuceMercenary merc)
        {
            if (!string.IsNullOrEmpty(merc.m_mercName))
            {
                return merc.m_mercName;
            }
            return DefLoader.Get().GetEntityDef(merc.GetCardId())?.GetName() ?? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_UNKNOWN_NAME", "Mercenary");
        }

        private static string GetRole(LettuceMercenary merc)
        {
            var def = DefLoader.Get().GetEntityDef(merc.GetCardId());
            return def == null ? "" : MercenariesWords.GetRoleName(def.GetTag<TAG_ROLE>(GAME_TAG.LETTUCE_ROLE));
        }

        private static string DescribeMerc(LettuceMercenary merc, bool brief)
        {
            return SpokenText.CombineLines(MercLines(merc, brief));
        }

        // The same, a line each (the name first), for the lists you move through with left and right
        private static List<string> MercLines(LettuceMercenary merc, bool brief)
        {
            var lines = new List<string>();
            var name = GetMercName(merc);
            if (merc.m_isFullyUpgraded) name = With(name, MaxedGroup);
            if (merc.m_owned && CollectionManager.Get()?.DoesMercenaryNeedToBeAcknowledged(merc) == true)
                name = With(name, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEW", "new"));
            lines.Add(name);
            lines.Add(merc.IsMaxLevel() ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MAX_LEVEL", "max level {0}", merc.m_level) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LEVEL", "level {0}", merc.m_level));
            var role = GetRole(merc);
            if (!string.IsNullOrEmpty(role)) lines.Add(role);
            if (!brief)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ATTACK_HEALTH", "{0} attack, {1} health", merc.m_attack, merc.m_health));
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COINS", "{0} coins", merc.m_currencyAmount));
            }
            if (merc.CanAnyCardBeUpgraded()) lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_UPGRADE_AVAILABLE", "upgrade available"));
            return lines;
        }

        // Without the tier digit the card names carry ("Crusader's Blow 1")
        private static string AbilityName(LettuceAbility ability)
        {
            string name = DefLoader.Get().GetEntityDef(ability.GetCardId())?.GetName();
            if (string.IsNullOrEmpty(name))
            {
                name = ability.GetCardName();
            }
            return System.Text.RegularExpressions.Regex.Replace(name ?? "", @"\s+\d+$", "");
        }

        // An ability or a piece of equipment, a line each: its name and how it stands first (equipped, not owned, the
        // level it unlocks at)
        private static List<string> AbilityLines(LettuceMercenary merc, LettuceAbility ability, bool isEquipment,
            LettuceMercenaryDataModel normal, LettuceMercenaryDataModel mythic)
        {
            var basic = AbilityView(normal, ability, isEquipment);
            var upgraded = AbilityView(mythic, ability, isEquipment);
            var def = TierCard(basic, ability.m_tier) ?? DefLoader.Get().GetEntityDef(ability.GetCardId());
            string name = AbilityName(ability);
            if (basic?.IsNew == true) name = With(name, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEW", "new"));
            if (upgraded?.CanMythicScale == true) name = With(name, MythicLevel(ability.m_mythicModifier));
            if (isEquipment)
            {
                name = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EQUIPMENT", "Equipment: {0}", name);
                name = !ability.Owned ? With(name, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NOT_OWNED", "not owned"))
                    : merc.GetSlottedEquipment() == ability ? With(name, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EQUIPPED_STATUS", "equipped")) : name;
            }
            else if (merc.m_level < ability.m_unlockLevel)
            {
                name = With(name, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_UNLOCKS_AT_LEVEL", "unlocks at level {0}", ability.m_unlockLevel));
            }
            var lines = new List<string> { name };
            if (isEquipment && !ability.Owned) CardWords.AddLineIfExists(basic?.LockPlateText, lines);

            int maxTier = ability.GetMaxTier();
            if (maxTier > 1)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_TIER", "tier {0} of {1}", ability.m_tier, maxTier));
            }

            if (!isEquipment && def != null && MercenariesWords.HasSpeed(def))
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_SPEED", "speed {0}", def.GetCost()));
                int cooldown = def.GetTag(GAME_TAG.LETTUCE_COOLDOWN_CONFIG);
                if (cooldown > 0)
                {
                    lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_COOLDOWN", "cooldown {0} |4(turn,turns)", cooldown));
                }
            }

            if (def != null)
            {
                CardWords.AddLineIfExists(MercenariesWords.NumbersOfItsMinion(def), lines);
                CardWords.AddLineIfExists(def.GetCardTextInHand(), lines);
            }

            bool unlocked = isEquipment ? ability.Owned : merc.m_level >= ability.m_unlockLevel;
            if (unlocked && ability.m_tier < maxTier)
            {
                int cost = ability.GetNextUpgradeCost();
                var next = TierCard(basic, ability.GetNextTier());
                if (next == null && ability.GetAbilityTier(ability.GetNextTier())?.m_cardId is string id)
                    next = DefLoader.Get().GetEntityDef(id);
                if (next != null) lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEXT_TIER", "Next tier, {0}", Effect(next)));
                lines.Add(merc.IsCardReadyForUpgrade(ability) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_UPGRADE_AVAILABLE", "upgrade available for {0} coins", cost) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_NEXT_UPGRADE", "next upgrade costs {0} coins", cost));
            }
            if (unlocked && upgraded?.CanMythicScale == true)
            {
                var effect = Effect(TierCard(upgraded, ability.m_tier));
                if (effect.Length > 0 && effect != Effect(def))
                    lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MYTHIC_EFFECT", "In Mythic bounties, {0}", effect));
                CardWords.AddLineIfExists(RenownCost(isEquipment ? MERCENARY_MYTHIC_UPGRADE_TYPE.EQUIPMENT :
                    MERCENARY_MYTHIC_UPGRADE_TYPE.ABILITY, ability.m_mythicModifier), lines);
            }
            return lines;
        }

        // A thing's name and what matters most about it, in the one line that's read as you move
        private static string With(string name, string state) => $"{name}, {state}";

        // The game's tutorial points at it
        private static string NextInTutorial(string name) => Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEXT_IN_TUTORIAL", "{0}, next in the tutorial", name);

        private string BuildSignature()
        {
            var parts = new List<string> { m_curState.ToString() };
            switch (m_curState)
            {
                case State.MERC_LIST:
                    parts.Add(SearchWords);
                    break;
                case State.DETAIL:
                    var merc = m_display.GetMercenaryDetailsDisplay()?.GetCurrentlyDisplayedMercenary();
                    if (merc != null)
                    {
                        parts.Add(merc.ID.ToString());
                        parts.Add(merc.m_currencyAmount.ToString());
                        parts.Add(merc.m_level.ToString());
                        parts.Add(merc.m_isFullyUpgraded.ToString());
                        if (HasMythic(merc)) parts.Add($"{merc.GetMythicModifier()}/{NetCache.Get().GetRenownBalance()}");
                        foreach (var a in merc.m_abilityList) parts.Add(a.m_tier.ToString());
                        foreach (var e in merc.m_equipmentList) parts.Add($"{e.m_tier}{e.Owned}{merc.GetSlottedEquipment() == e}");
                    }
                    parts.Add(PortraitsSignature());
                    break;
                case State.PORTRAITS:
                    parts.Add(PortraitsSignature());
                    break;
                case State.TEAM_EDIT:
                case State.TEAM_MERCS:
                case State.TEAM_ADD:
                    var team = CollectionManager.Get().GetEditingTeam();
                    if (team != null)
                    {
                        parts.Add(team.ID.ToString());
                        parts.Add(team.Name);
                        foreach (var m in team.GetMercs()) parts.Add(m.ID + LoadoutKey(team.GetLoadout(m)));
                    }
                    parts.Add(m_curState == State.TEAM_ADD ? SearchWords : "");
                    break;
                case State.RECRUIT:
                    parts.Add(SearchWords);
                    foreach (var r in GetRecruitable()) parts.Add($"{r.ID}{r.m_currencyAmount}{r.m_owned}");
                    break;
                case State.TEAM_LIST:
                case State.TEAM_EDIT_LIST:
                case State.TEAM_DELETE_LIST:
                    parts.Add(CanCreateTeam().ToString());
                    foreach (var t in CollectionManager.Get().GetTeams().Where(t => !t.IsBeingDeleted()))
                    {
                        parts.Add(t.ID + t.Name + t.GetMercCount() + t.Locked);
                    }
                    break;
            }
            return string.Join("|", parts);
        }

        private static string LoadoutKey(LettuceMercenary.Loadout loadout) =>
            loadout == null ? "" : $"/{loadout.m_equipmentRecord?.ID}/{loadout.m_artVariationRecord?.ID}/{loadout.m_artVariationPremium}";

        #endregion

        #region Menus

        private void ClearConfirmations()
        {
            m_renownQuote = null;
            m_pendingUpgrade = null;
            m_pendingRecruit = null;
            m_pendingForParties = null;
        }

        private void SetupMenu(bool read, bool returnToDelete = false)
        {
            if (read) ClearConfirmations();
            var old = m_menu;
            m_menu = null;
            switch (m_curState)
            {
                case State.MAIN:
                    SetupMainMenu();
                    break;
                case State.MERC_LIST:
                    SetupMercListMenu();
                    break;
                case State.TEAM_LIST:
                    SetupTeamManagementMenu(returnToDelete);
                    break;
                case State.TEAM_EDIT_LIST:
                case State.TEAM_DELETE_LIST:
                    SetupTeamListMenu(m_curState == State.TEAM_DELETE_LIST);
                    break;
                case State.DETAIL:
                    SetupDetailMenu();
                    break;
                case State.PORTRAITS:
                    SetupPortraitsMenu();
                    break;
                case State.TEAM_EDIT:
                    SetupTeamEditMenu();
                    break;
                case State.TEAM_MERCS:
                    SetupTeamMercsMenu();
                    break;
                case State.TEAM_ADD:
                    SetupTeamAddMenu();
                    break;
                case State.RECRUIT:
                    SetupRecruitMenu();
                    break;
            }
            m_signature = BuildSignature();
            if (m_menu == null)
            {
                return;
            }
            if (read || old == null)
            {
                m_menu.StartReading(); // (or it had nothing to show until now)
            }
            else
            {
                m_menu.ContinueFrom(old); // something on the screen changed
            }
        }

        private void GoToSubState(State state)
        {
            MercenariesSearch.Clear(SearchBox);
            m_lastMerc = 0;
            m_lastParty = 0;
            // Only Back from the Delete list should focus Delete again. A completed deletion
            // changes the game state separately and returns to the first available action.
            bool returnToDelete = state == State.TEAM_LIST && m_curState == State.TEAM_DELETE_LIST;
            m_mainSubState = state;
            m_curState = state;
            SetupMenu(true, returnToDelete);
        }

        private void SetupMainMenu()
        {
            m_menu = new MercenariesMenu(this, MercenariesGame.BuildingName(Assets.MercenaryBuilding.Mercenarybuildingtype.COLLECTION, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TAVERN", "Tavern")), LeaveTavern);
            AddTutorialLine();
            m_menu.AddOption(GameStrings.Get("GLUE_LETTUCE_MERC_COLLECTION"), () => GoToSubState(State.MERC_LIST));
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_YOUR_TEAMS", "Your parties"), () => GoToSubState(State.TEAM_LIST));
            var recruits = GetRecruitable();
            if (recruits.Count > 0)
            {
                int ready = recruits.FindAll(m => m.IsReadyForCrafting()).Count;
                m_menu.AddOption(ready > 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CRAFTING_READY", "{0}, {1} ready", GameStrings.Get("GLUE_LETTUCE_COLLECTION_CATALOGUE_MODE"), ready) : GameStrings.Get("GLUE_LETTUCE_COLLECTION_CATALOGUE_MODE"), () => GoToSubState(State.RECRUIT));
            }
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BACK_TO_VILLAGE", "Back to the village"), LeaveTavern);
        }

        // "Tutorial: ..." first in the tavern's menus while the tutorial wants an ability upgraded; Enter opens the
        // mercenary
        private void AddTutorialLine()
        {
            if (!TutorialActive)
            {
                return;
            }
            var merc = TutorialMerc();
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TUTORIAL", "Tutorial: {0}", TutorialText()), () =>
            {
                if (merc != null)
                {
                    OpenDetails(merc);
                }
            });
        }

        private void LeaveTavern()
        {
            ModLog.Detail("Mercenaries leaving tavern");
            Navigation.GoBack();
        }

        private static string MaxedGroup => Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MAXED_GROUP", "Maxed");

        private void SetupMercListMenu()
        {
            // Left and right between mercenaries, up and down through the one you're on, Tab through the roles,
            // Control+F to search; Backspace goes back
            m_menu = MercenariesMenu.ByRole(this, GameStrings.Get("GLUE_LETTUCE_MERC_COLLECTION"), () => GoToSubState(State.MAIN));
            m_menu.OnSearch = OpenSearch;
            AddTutorialLine();
            var tutorialMerc = TutorialActive ? TutorialMerc() : null;
            foreach (var merc in GetOwnedMercenaries(SearchWords))
            {
                var m = merc;
                var lines = MercLines(m, true);
                if (m == tutorialMerc)
                {
                    lines[0] = NextInTutorial(lines[0]);
                }
                m_menu.AddInGroup(GetRole(m), lines, () => OpenDetails(m));
                if (m.ID == m_lastMerc && tutorialMerc == null && !m_fromMaxed)
                {
                    m_menu.StartHere(); // back from its details
                }
                if (m.m_isFullyUpgraded)
                {
                    m_menu.AddInGroup(MaxedGroup, lines, () => { OpenDetails(m); m_fromMaxed = true; });
                    if (m_fromMaxed && m.ID == m_lastMerc && tutorialMerc == null) m_menu.StartHere();
                }
            }
        }

        private void OpenDetails(LettuceMercenary merc)
        {
            ModLog.Detail($"Mercenaries show details {merc.ID}");
            m_lastMerc = merc.ID;
            m_fromMaxed = false;
            m_display.ShowMercenaryDetailsDisplay(merc);
        }

        private void SetupDetailMenu()
        {
            var merc = m_display.GetMercenaryDetailsDisplay()?.GetCurrentlyDisplayedMercenary();
            if (merc == null)
            {
                return;
            }
            // Left and right between the abilities, the equipment and the portrait, up and down through the one you're on;
            // Backspace closes them
            var normal = LoadoutView(merc, false);
            var mythic = LoadoutView(merc, true);
            var title = MercLines(merc, false);
            if (normal?.Card != null && (normal.Card.Attack != merc.m_attack || normal.Card.Health != merc.m_health))
                title.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EQUIPPED_VALUES", "With equipment, {0} attack, {1} health", normal.Card.Attack, normal.Card.Health));
            if (mythic?.Card != null)
                title.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MYTHIC_VALUES", "Mythic level {0}, {1} attack, {2} health", mythic.MythicLevel, mythic.Card.Attack, mythic.Card.Health));
            m_menu = MercenariesMenu.Choice(this, SpokenText.CombineLines(title), CloseDetails);
            LettuceAbility tutorialAbility = null;
            if (TutorialActive)
            {
                foreach (var ability in merc.m_abilityList)
                {
                    if (merc.IsCardReadyForUpgrade(ability) && merc.m_level >= ability.m_unlockLevel)
                    {
                        tutorialAbility = ability;
                        break;
                    }
                }
                if (tutorialAbility != null)
                {
                    var target = tutorialAbility;
                    m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TUTORIAL_UPGRADE", "Tutorial: upgrade {0}", AbilityName(target)), () => UpgradeAbility(merc, target, false));
                }
            }
            foreach (var ability in merc.m_abilityList)
            {
                var a = ability;
                var lines = AbilityLines(merc, a, false, normal, mythic);
                if (a == tutorialAbility)
                {
                    lines[0] = NextInTutorial(lines[0]);
                }
                m_menu.AddOption(lines, () => UpgradeAbility(merc, a, false));
            }
            foreach (var equipment in merc.m_equipmentList)
            {
                var e = equipment;
                m_menu.AddOption(AbilityLines(merc, e, true, normal, mythic), () => ClickEquipment(merc, e));
            }
            var slotted = merc.GetSlottedEquipment();
            if (slotted != null)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_REMOVE_ITEM", "Unequip {0}", AbilityName(slotted)), () =>
                {
                    ClearConfirmations();
                    if (merc.GetSlottedEquipment() == slotted && merc.UnslotEquipment(slotted.ID))
                        Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ITEM_REMOVED", "Unequipped {0}", AbilityName(slotted)));
                });
            }
            AddMythicTreasures(merc, mythic);
            AddPortraitOption(merc);
        }

        // Closes only the details, as the game's own Back button on them does (going back leaves the whole tavern,
        // which the tutorial blocks). In a party being edited, a mercenary's details are a step of their own in the game's
        // history (CollectionMercenaryDetailDisplay.Show), so there going back is what closes them: hidden only, that step
        // would stay behind, and the party after it could never be left
        private void CloseDetails()
        {
            if (m_display == null || !m_display.IsMercenaryDetailsDisplayActive())
            {
                Navigation.GoBack();
            }
            else if (m_display.GetMercenaryDetailsDisplay().Field<LettuceTeam>("m_currentTeam") == null)
            {
                m_display.HideMercenaryDetailsDisplay();
            }
            else if (!Navigation.GoBack())
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT); // the game isn't ready for it yet
            }
        }

        private void UpgradeAbility(LettuceMercenary merc, LettuceAbility ability, bool isEquipment)
        {
            if (m_upgradeSent != null || m_renownRequest.HasValue)
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            if (!isEquipment && merc.m_level < ability.m_unlockLevel)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CANT_UPGRADE_LOCKED", "Unlocks at level {0}", ability.m_unlockLevel));
                return;
            }
            if (ability.m_tier >= ability.GetMaxTier())
            {
                UpgradeWithRenown(merc, isEquipment ? MERCENARY_MYTHIC_UPGRADE_TYPE.EQUIPMENT : MERCENARY_MYTHIC_UPGRADE_TYPE.ABILITY, ability.ID);
                return;
            }
            int cost = ability.GetNextUpgradeCost();
            if (merc.m_currencyAmount < cost)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEEDS_COINS", "Needs {0} coins, you have {1}", cost, merc.m_currencyAmount));
                return;
            }
            if (m_pendingUpgrade != ability || m_pendingTier != ability.m_tier || m_pendingCost != cost)
            {
                m_pendingUpgrade = ability;
                m_pendingTier = ability.m_tier;
                m_pendingCost = cost;
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONFIRM_UPGRADE", "Upgrade {0} to tier {1} for {2} coins? Press Enter again to confirm.", AbilityName(ability), ability.m_tier + 1, cost));
                return;
            }
            m_pendingUpgrade = null;
            ModLog.Detail($"Mercenaries upgrade {(isEquipment ? "equipment" : "ability")} {ability.ID} on {merc.ID} to tier {ability.m_tier + 1}");
            if (isEquipment)
            {
                Network.Get().UpgradeMercenaryEquipment(merc.ID, ability.ID, (uint)(ability.m_tier + 1));
            }
            else
            {
                Network.Get().UpgradeMercenaryAbility(merc.ID, ability.ID, (uint)(ability.m_tier + 1));
            }
            m_upgradeSent = ability;
            m_upgradeSentTier = ability.m_tier + 1;
            m_upgradeSentAt = Time.realtimeSinceStartup;
            Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_UPGRADING", "Upgrading"));
        }

        private void ClickEquipment(LettuceMercenary merc, LettuceAbility equipment)
        {
            if (!equipment.Owned)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NOT_OWNED_YET", "Not owned yet"));
                return;
            }
            var record = GameDbf.LettuceEquipment.GetRecord(equipment.ID);
            if (merc.GetSlottedEquipment() != equipment)
            {
                ModLog.Detail($"Mercenaries equip {equipment.ID} on {merc.ID}");
                m_display.GetMercenaryDetailsDisplay().SlotSelectedEquipment(equipment.GetCardId());
                SayEquipped(merc, equipment, loadout => loadout.m_equipmentRecord == record);
                return;
            }
            if (m_pendingForParties == equipment)
            {
                GiveToParties(merc, loadout => loadout.m_equipmentRecord == record, loadout => loadout.SetSlottedEquipment(record, markDirty: true));
                return;
            }
            UpgradeAbility(merc, equipment, true);
        }

        // Every party keeps its own copy of a mercenary's portrait and equipment, as they were when the mercenary joined it
        // (LettuceTeam.AddMerc), and fights use the party's. One picked here, outside a party, is for the parties it joins
        // from now on: the game leaves the others as they are, without a word. So they're named, and Enter again changes
        // them too. (While a party is edited, what's picked goes to that party.)
        private static List<LettuceTeam> PartiesWithAnother(LettuceMercenary merc, Func<LettuceMercenary.Loadout, bool> isIt)
        {
            var parties = CollectionManager.Get();
            return parties.GetEditingTeam() != null ? new List<LettuceTeam>()
                : parties.GetTeams().FindAll(team => !team.Locked && !team.IsBeingDeleted()
                    && team.GetLoadout(merc) is LettuceMercenary.Loadout loadout && !isIt(loadout));
        }

        private void SayEquipped(LettuceMercenary merc, object picked, Func<LettuceMercenary.Loadout, bool> isIt)
        {
            var others = PartiesWithAnother(merc, isIt);
            m_pendingForParties = others.Count > 0 ? picked : null;
            Ui.Output(this, others.Count == 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EQUIPPED", "Equipped")
                : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EQUIPPED_NOT_IN_PARTIES", "Equipped. Press Enter again to use it in {0} too.", Text.JoinAnd(others.ConvertAll(team => team.Name))));
        }

        private void GiveToParties(LettuceMercenary merc, Func<LettuceMercenary.Loadout, bool> isIt, Action<LettuceMercenary.Loadout> give)
        {
            m_pendingForParties = null;
            var parties = PartiesWithAnother(merc, isIt);
            foreach (var party in parties)
            {
                // As the game changes a party being edited, saved as its Done button does
                give(party.GetLoadout(merc));
                ModLog.Detail($"Mercenaries party {party.ID} changed for {merc.ID}, sent {party.SendChanges()}");
            }
            CollectionDeckTray.Get()?.GetTeamsContent()?.UpdateTeamTrayVisuals();
            Ui.Output(this, parties.Count == 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EQUIPPED", "Equipped")
                : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EQUIPPED_IN_PARTIES", "Equipped in {0}", Text.JoinAnd(parties.ConvertAll(team => team.Name))));
        }

        // A mercenary's portraits, as the game's Portraits panel lists them and in its order: the details' own list
        // (CollectionUtils.PopulateMercenaryDataModelArtVariations, made as the details open)
        private List<LettuceMercenaryArtVariationDataModel> GetPortraits()
        {
            var portraits = new List<LettuceMercenaryArtVariationDataModel>();
            var all = m_display?.GetMercenaryDetailsDisplay()?.GetMercenaryDisplayDataModel()?.ArtVariationList;
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i]?.Card != null)
                    {
                        portraits.Add(all[i]);
                    }
                }
            }
            return portraits;
        }

        // Normal, Golden or Diamond, and which art when there's more than one: every portrait has the mercenary's own
        // name, so they're told apart by these (art 1 is the first, the default one)
        private static string PortraitName(int mercId, string cardId, TAG_PREMIUM premium)
        {
            string name = GameStrings.Get(premium switch
            {
                TAG_PREMIUM.GOLDEN => "GLUE_STORE_PREMIUM_VARIATION_NAME_GOLDEN",
                TAG_PREMIUM.DIAMOND => "GLUE_STORE_PREMIUM_VARIATION_NAME_DIAMOND",
                TAG_PREMIUM.SIGNATURE => "GLUE_STORE_PREMIUM_VARIATION_NAME_SIGNATURE",
                _ => "GLUE_STORE_PREMIUM_VARIATION_NAME_NORMAL",
            });
            if (string.IsNullOrEmpty(cardId)) return name;
            var arts = LettuceMercenary.GetArtVariations(mercId)?.Where(art => art?.CardRecord != null && art.MercenaryArtVariationPremiums.Any(p => p.Collectible))
                .OrderBy(art => art.ID).Select(art => art.CardRecord.NoteMiniGuid).Distinct().ToList();
            int index = arts?.IndexOf(cardId) ?? -1;
            return index >= 0 && arts.Count > 1 ? With(name, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PORTRAIT_ART", "art {0}", index + 1)) : name;
        }

        internal static string PortraitLine(int mercId, string cardId, TAG_PREMIUM premium) =>
            Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PORTRAIT", "{0}: {1}", GameStrings.Get("GLUE_MERCENARY_LABEL_PORTRAIT"), PortraitName(mercId, cardId, premium));

        // The game's hint to equip Cariel's Golden portrait once she has one (the tutorial's task gives it), until a
        // portrait has been picked (MercenaryDetailDisplay.ShowAppearanceTutorialIfNeeded)
        private static bool PortraitTutorial(LettuceMercenary merc)
        {
            return merc != null && merc.ID == 18 && !Options.Get().GetBool(Option.HAS_SEEN_MERC_APPEARANCE_TUTORIAL, false) && merc.HasUnlockedGoldenOrBetter();
        }

        // "Portrait: Golden, art 2" (the one equipped), and how many are new; Enter opens the portraits
        private void AddPortraitOption(LettuceMercenary merc)
        {
            var portraits = GetPortraits();
            if (portraits.Count == 0)
            {
                return;
            }
            var equipped = portraits.Find(p => p.Selected);
            var lines = new List<string> { equipped == null ? GameStrings.Get("GLUE_LETTUCE_VANITY_TITLE") : PortraitLine(merc.ID, equipped.Card.CardId, equipped.Card.Premium) };
            int newPortraits = portraits.Count(p => p.Unlocked && p.NewlyUnlocked);
            if (newPortraits > 0)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEW_COUNT", "{0} new", newPortraits));
            }
            if (PortraitTutorial(merc))
            {
                lines[0] = NextInTutorial(lines[0]);
            }
            m_menu.AddOption(lines, () => OpenPortraits(merc));
            if (m_atPortrait)
            {
                m_menu.StartHere(); // back from the portraits
            }
        }

        // As the game's Portraits panel opening (its hint moves on to the portraits)
        private void OpenPortraits(LettuceMercenary merc)
        {
            ModLog.Detail($"Mercenaries portraits of {merc.ID}");
            DetailsEvent("APPEARANCE_SHOW_code");
            m_inPortraits = true;
            m_pendingForParties = null;
            m_curState = State.PORTRAITS;
            SetupMenu(true);
        }

        // As the panel closing: the new portraits have been seen, and the hint is put away. Back on the portrait.
        private void ClosePortraits()
        {
            DetailsEvent("APPEARANCE_HIDE_code");
            m_inPortraits = false;
            m_pendingForParties = null;
            m_curState = State.DETAIL;
            m_atPortrait = true;
            SetupMenu(true);
            m_atPortrait = false;
        }

        private void DetailsEvent(string eventName)
        {
            var details = m_display?.GetMercenaryDetailsDisplay();
            if (details != null)
            {
                Reflect.Call(details, "MercDetailsEventListener", eventName);
            }
        }

        // Each portrait, left and right: equipped, new or locked, then how a locked one is got (the game's words). It starts
        // on the one equipped; Enter equips another, Backspace goes back to the mercenary
        private void SetupPortraitsMenu()
        {
            var merc = m_display.GetMercenaryDetailsDisplay()?.GetCurrentlyDisplayedMercenary();
            if (merc == null)
            {
                return;
            }
            bool tutorial = PortraitTutorial(merc);
            m_menu = MercenariesMenu.Choice(this, GameStrings.Get("GLUE_LETTUCE_VANITY_TITLE"), ClosePortraits);
            foreach (var portrait in GetPortraits())
            {
                var p = portrait;
                string name = PortraitName(merc.ID, p.Card.CardId, p.Card.Premium);
                if (p.Selected)
                {
                    name = With(name, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EQUIPPED_STATUS", "equipped"));
                }
                if (!p.Unlocked)
                {
                    name = With(name, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LOCKED", "locked"));
                }
                else if (p.NewlyUnlocked)
                {
                    name = With(name, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEW", "new"));
                }
                // The hint's Golden portrait
                bool next = tutorial && p.Unlocked && !p.Selected && p.Card.Premium >= TAG_PREMIUM.GOLDEN;
                m_menu.AddOption(new List<string> { next ? NextInTutorial(name) : name, p.Unlocked ? null : p.LockedText }, () => EquipPortrait(merc, p));
                if (p.Selected)
                {
                    m_menu.StartHere();
                }
            }
        }

        // As the game's panel does when a portrait is picked (MercenaryDetailDisplay.OnAppearanceClicked)
        private void EquipPortrait(LettuceMercenary merc, LettuceMercenaryArtVariationDataModel portrait)
        {
            var details = m_display.GetMercenaryDetailsDisplay();
            var model = details?.GetMercenaryDisplayDataModel();
            if (model == null)
            {
                return;
            }
            if (!portrait.Unlocked)
            {
                Ui.Output(this, string.IsNullOrEmpty(portrait.LockedText) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LOCKED", "locked") : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LOCKED_REASON", "Locked. {0}", portrait.LockedText));
                return;
            }
            var record = GameDbf.MercenaryArtVariation.GetRecord(portrait.ArtVariationId);
            var premium = portrait.Card.Premium;
            bool IsIt(LettuceMercenary.Loadout loadout) => loadout.m_artVariationRecord == record && loadout.m_artVariationPremium == premium;
            if (portrait.Selected && m_pendingForParties == portrait)
            {
                GiveToParties(merc, IsIt, loadout => loadout.SetArtVariation(record, premium, markDirty: true));
                return;
            }
            if (!portrait.Selected)
            {
                ModLog.Info($"mercenaries: portrait {portrait.ArtVariationId} {portrait.Card.Premium} for mercenary {model.MercenaryId}");
                for (int i = 0; i < model.ArtVariationList.Count; i++)
                {
                    model.ArtVariationList[i].Selected = model.ArtVariationList[i] == portrait;
                }
                CollectionManager.Get().SendSelectedMercenaryArtVariation(model.MercenaryId, portrait.ArtVariationId, portrait.Card.Premium);
                if (!Options.Get().GetBool(Option.HAS_SEEN_MERC_APPEARANCE_TUTORIAL, false))
                {
                    details.HideHelpPopups();
                    Options.Get().SetBool(Option.HAS_SEEN_MERC_APPEARANCE_TUTORIAL, true);
                }
            }
            SayEquipped(merc, portrait, IsIt);
        }

        private string PortraitsSignature()
        {
            var merc = m_display.GetMercenaryDetailsDisplay()?.GetCurrentlyDisplayedMercenary();
            return PortraitTutorial(merc) + string.Join(",", GetPortraits().Select(p => $"{p.ArtVariationId}{p.Card.Premium}{p.Selected}{p.Unlocked}{p.NewlyUnlocked}"));
        }

        private static bool CanCreateTeam() => CollectionDeckTray.Get()?.GetTeamsContent()?.CanShowNewTeamButton() == true;

        private static string TeamActionTitle(bool deleting) => deleting
            ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_DELETE_PARTY", "Delete party")
            : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EDIT_PARTY", "Edit party");

        private void SetupTeamManagementMenu(bool returnToDelete)
        {
            m_menu = new MercenariesMenu(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_YOUR_TEAMS", "Your parties"), () => GoToSubState(State.MAIN));
            var teams = CollectionManager.Get().GetTeams().Where(team => !team.IsBeingDeleted()).ToList();
            if (teams.Count > 0)
            {
                m_menu.AddOption(TeamActionTitle(false), () => GoToSubState(State.TEAM_EDIT_LIST));
            }
            if (CanCreateTeam())
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CREATE_TEAM", "Create a new party"), CreateTeam);
            }
            if (teams.Any(team => !team.Locked))
            {
                m_menu.AddOption(TeamActionTitle(true), () => GoToSubState(State.TEAM_DELETE_LIST));
                if (returnToDelete) m_menu.StartHere();
            }
        }

        private void SetupTeamListMenu(bool deleting)
        {
            m_menu = MercenariesMenu.Choice(this, TeamActionTitle(deleting), () => GoToSubState(State.TEAM_LIST));
            foreach (var team in CollectionManager.Get().GetTeams())
            {
                if (team.IsBeingDeleted() || (deleting && team.Locked))
                {
                    continue;
                }
                m_menu.AddOption(MercenariesTravel.TeamLines(team, false), () =>
                {
                    if (WaitingForParty()) return;
                    m_lastParty = team.ID; // cancelling Delete must return to this party, too
                    if (deleting)
                    {
                        MercenariesPartyOptions.AskToDelete(team, () => m_mainSubState = State.TEAM_LIST);
                    }
                    else
                    {
                        EditTeam(team);
                    }
                }, name: team.Name);
                if (team.ID == m_lastParty)
                {
                    m_menu.StartHere();
                }
            }
        }

        // Both commands open the editor asynchronously. Ignore repeated Enter until the party
        // arrives, with a way to try again if the request was refused or the server timed out.
        private bool WaitingForParty()
        {
            if (Time.realtimeSinceStartup >= m_openingPartyUntil) return false;
            Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
            return true;
        }

        private void EditTeam(LettuceTeam team)
        {
            ModLog.Detail($"Mercenaries edit team {team.ID}");
            m_display.RequestContentsToShowTeam(team.ID);
            m_openingPartyUntil = Time.realtimeSinceStartup + 10f;
            Ui.Output(this, CommonWords.GLOBAL_LOADING);
        }

        private void CreateTeam()
        {
            if (WaitingForParty()) return;
            var tray = CollectionDeckTray.Get();
            var parties = tray?.GetTeamsContent();
            if (parties == null || tray.GetCurrentContentType() != DeckTray.DeckContentTypes.Teams)
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            // (while the list is there, only having enough of them takes the game's "New Party" away)
            if (!parties.CanShowNewTeamButton())
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TOO_MANY_PARTIES", "You have {0} parties, the most you can have", CollectionManager.Get().GetTeams().Count));
                return;
            }
            ModLog.Detail("Mercenaries create team");
            parties.CreateNewTeam();
            m_openingPartyUntil = Time.realtimeSinceStartup + 10f;
            Ui.Output(this, CommonWords.GLOBAL_LOADING);
        }

        // After "Yes" to a party on the clipboard (Copy, or a party code), the game adds its mercenaries one after the
        // other and takes no clicks meanwhile. It's read when they're all there.
        private bool IsBeingFilled => Time.realtimeSinceStartup < m_fillingUntil && CollectionManager.Get()?.GetEditingTeam() != null
            && GameUi.IsOn(m_display.m_inputBlocker?.gameObject);

        private static int GetMaxTeamSize()
        {
            return NetCache.Get().GetNetObject<NetCache.NetCacheFeatures>()?.MercenariesTeamMaxSize ?? 6;
        }

        // The party that's open: a menu like the one of a deck you're building (the player's choice, 23 December 2026)
        private void SetupTeamEditMenu()
        {
            var team = CollectionManager.Get().GetEditingTeam();
            if (team == null)
            {
                return;
            }
            m_lastParty = team.ID;
            int count = team.GetMercs().Count;
            bool hasRoom = count < GetMaxTeamSize();
            m_menu = new MercenariesMenu(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EDITING_TEAM", "Editing {0}, {1} of {2} mercenaries", team.Name, count, GetMaxTeamSize()), FinishTeam);
            if (hasRoom)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ADD_MERCENARY", "Add a mercenary"), () => GoToTeamSubState(State.TEAM_ADD));
            }
            if (count > 0)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SEE_PARTY", "See party"), () => GoToTeamSubState(State.TEAM_MERCS));
                if (m_teamMenuAt == State.TEAM_MERCS)
                {
                    m_menu.StartHere();
                }
            }
            MercenariesPartyOptions.AddTo(m_menu, this, m_display.gameObject, team, ReadPartyAgain);
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_DONE", "Done"), FinishTeam);
            if (m_teamMenuAt == State.TEAM_ADD && !hasRoom)
            {
                m_menu.StartHere(); // the last one has joined
            }
            m_teamMenuAt = State.TEAM_EDIT;
        }

        private void GoToTeamSubState(State state)
        {
            MercenariesSearch.Clear(SearchBox);
            m_lastMerc = 0;
            m_teamMenuAt = state == State.TEAM_EDIT ? m_teamSubState : State.TEAM_EDIT;
            m_teamSubState = state;
            m_curState = state;
            SetupMenu(true);
        }

        private void BackToTeamEdit() => GoToTeamSubState(State.TEAM_EDIT);

        // Left and right between its mercenaries: "Remove" and the name (Enter), then the rest, with the equipment and the
        // portrait it has in this party. Shift+Enter opens it, to change them, as a card in a deck you're building
        private void SetupTeamMercsMenu()
        {
            var team = CollectionManager.Get().GetEditingTeam();
            if (team == null)
            {
                return;
            }
            var mercs = team.GetMercs();
            m_menu = MercenariesMenu.Choice(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PARTY_COUNT", "{0} of {1} mercenaries", mercs.Count, GetMaxTeamSize()), BackToTeamEdit);
            m_menu.MoreHelp = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PARTY_MEMBER_HELP", "Press {0} on a mercenary to change its equipment or portrait", KeyBinding.EDIT_DECK_ENTER_CRAFTING_MODE);
            foreach (var merc in mercs)
            {
                var m = merc;
                var lines = MercLines(m, true);
                lines[0] = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_REMOVE_FROM_TEAM", "Remove {0}", lines[0]);
                AddLoadoutLines(lines, m);
                m_menu.AddOption(lines, () => RemoveFromTeam(m), () => OpenDetails(m));
                if (m.ID == m_lastMerc)
                {
                    m_menu.StartHere(); // back from its details
                }
            }
        }

        // From where you were in it: after its name was typed, or a question over it
        private void ReadPartyAgain()
        {
            m_lastMerc = 0;
            SetupMenu(false);
            m_menu?.StartReading();
        }

        // What it has in the party being edited: "Equipment: Righteous Seal", "Portrait: Golden"
        private static void AddLoadoutLines(List<string> lines, LettuceMercenary merc)
        {
            var equipment = merc.GetSlottedEquipment();
            if (equipment != null)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EQUIPMENT", "Equipment: {0}", AbilityName(equipment)));
            }
            var portrait = merc.GetEquippedArtVariation();
            if (portrait?.m_record != null && merc.m_artVariations.Count > 1) // there's another one to pick
            {
                lines.Add(PortraitLine(merc.ID, portrait.m_record.CardRecord.NoteMiniGuid, portrait.m_premium));
            }
        }

        private void SetupTeamAddMenu()
        {
            var team = CollectionManager.Get().GetEditingTeam();
            if (team == null)
            {
                return;
            }
            // As your mercenaries: by role; Backspace goes back to the team
            m_menu = MercenariesMenu.ByRole(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ADD_MERCENARY", "Add a mercenary"), BackToTeamEdit);
            m_menu.OnSearch = OpenSearch;
            foreach (var merc in GetOwnedMercenaries(SearchWords))
            {
                if (team.IsMercInTeam(merc.ID))
                {
                    continue;
                }
                var m = merc;
                m_menu.AddInGroup(GetRole(m), MercLines(m, true), () => AddToTeam(m));
            }
        }

        private void AddToTeam(LettuceMercenary merc)
        {
            var def = DefLoader.Get().GetEntityDef(merc.GetCardId());
            bool added = def != null && (CollectionDeckTray.Get()?.AddCardToTeam(def, playSound: true) ?? false);
            ModLog.Detail($"Mercenaries add {merc.ID} to team: {added}");
            Ui.Output(this, added ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ADDED_TO_TEAM", "Added {0}", GetMercName(merc)) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COULDNT_ADD", "Couldn't add that mercenary"));
            BackToTeamEdit();
        }

        private void RemoveFromTeam(LettuceMercenary merc)
        {
            ModLog.Detail($"Mercenaries remove {merc.ID} from team");
            CollectionDeckTray.Get()?.GetMercsContent()?.RemoveMerc(merc.ID, playSound: true);
            Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_REMOVED_FROM_TEAM", "Removed {0}", GetMercName(merc)));
            if (CollectionManager.Get().GetEditingTeam()?.GetMercs().Count == 0)
            {
                BackToTeamEdit();
                return;
            }
            // What's in its place now, so you know what the next Enter is for
            SetupMenu(false);
            m_menu?.ReadCurrent();
        }

        private void FinishTeam()
        {
            if (!Navigation.GoBack())
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT); // it has only just opened
            }
        }

        // Mercenaries you don't own yet that their coins can recruit (the game's crafting popup)
        private static List<LettuceMercenary> GetRecruitable(string search = null)
        {
            var all = CollectionManager.Get().FindMercenaries(string.IsNullOrEmpty(search) ? null : search, null, null, null, false).m_mercenaries ?? new List<LettuceMercenary>();
            return all.FindAll(m => !m.m_owned && m.IsAcquiredByCrafting());
        }

        private LettuceMercenary m_pendingRecruit;

        private LettuceMercenary m_recruitSent;
        private float m_recruitSentAt;

        private void SetupRecruitMenu()
        {
            m_pendingRecruit = null;
            // As your mercenaries: by role; Backspace goes back
            m_menu = MercenariesMenu.ByRole(this, GameStrings.Get("GLUE_LETTUCE_COLLECTION_CATALOGUE_MODE"), () => GoToSubState(State.MAIN));
            m_menu.OnSearch = OpenSearch;
            // The ones ready to recruit first, the rest in the game's order
            var recruits = GetRecruitable(SearchWords);
            var ordered = recruits.FindAll(m => m.IsReadyForCrafting());
            ordered.AddRange(recruits.FindAll(m => !m.IsReadyForCrafting()));
            foreach (var merc in ordered)
            {
                var m = merc;
                var parts = new List<string> { GetMercName(m) };
                var role = GetRole(m);
                if (!string.IsNullOrEmpty(role)) parts.Add(role);
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COINS_OF", "{0} of {1} coins", m.m_currencyAmount, m.GetCraftingCost()));
                if (m.IsReadyForCrafting()) parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_READY_TO_CRAFT", "ready to craft"));
                m_menu.AddInGroup(role, parts, () => Recruit(m));
            }
        }

        private void Recruit(LettuceMercenary merc)
        {
            if (m_recruitSent != null || merc.m_owned)
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            if (!merc.IsReadyForCrafting())
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEEDS_COINS", "Needs {0} coins, you have {1}", merc.GetCraftingCost(), merc.m_currencyAmount));
                return;
            }
            if (m_pendingRecruit != merc)
            {
                m_pendingRecruit = merc;
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONFIRM_CRAFT", "Craft {0} for {1} of their coins? Press Enter again to confirm.", GetMercName(merc), merc.GetCraftingCost()));
                return;
            }
            m_pendingRecruit = null;
            ModLog.Detail($"Mercenaries recruit {merc.ID}");
            // What the crafting popup's confirmation sends; its network handler marks the mercenary owned
            Network.Get().CraftMercenary(merc.ID);
            m_recruitSent = merc;
            m_recruitSentAt = Time.realtimeSinceStartup;
            Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CRAFTING_MERCENARY", "Crafting {0}", GetMercName(merc)));
        }

        #endregion

        public string GetHelp()
        {
            return m_menu?.GetHelp() ?? "";
        }

        public void OnGainedFocus()
        {
            if (m_display == null)
            {
                return;
            }
            m_fillingUntil = Time.realtimeSinceStartup + 5f; // (a question just closed, perhaps the one about the clipboard)
            var before = m_curState;
            m_curState = GetWantedState();
            if (m_curState == State.TEAM_EDIT && before == State.TEAM_EDIT)
            {
                ReadPartyAgain();
                return;
            }
            if (IsBeingFilled)
            {
                Ui.Output(this, CommonWords.GLOBAL_LOADING);
            }
            SetupMenu(true);
        }
    }
}
