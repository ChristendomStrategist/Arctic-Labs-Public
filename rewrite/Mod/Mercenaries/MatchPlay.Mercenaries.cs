using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Mercenaries battles. Enter on one of your mercenaries opens its abilities (the game's ability tray), and they're
    // a choice as a Discover's cards are (HandleMercenariesAbilityChoice): left and right go through them, Enter picks
    // one, then you choose a target as usual. Tab sets them aside to inspect the board; Tab or R comes back.
    partial class MatchPlay
    {
        private VirtualZone m_mercAbilityZone;

        private Entity m_mercAbilitySource;

        private int m_mercAbilityZoneCount;

        // What was chosen when "All mercenaries ready" was said (0: not everyone is ready). Said again once you've
        // changed or taken back a choice and everyone is ready again.
        private int m_mercAllReadyFor;

        // You've moved or read something since your last action (Enter, E, Backspace or R). The game opens the next
        // mercenary's abilities by itself, about half a second after you choose an ability or a target and when a
        // round's preparation starts; they take your place only if you haven't, or if nothing is focused. Otherwise a G
        // pressed in that half second would be undone: you hear whose abilities are open, and R or Tab goes there.
        private bool m_mercBrowsedSinceAction;

        // The ability you were on last in each mercenary's abilities this turn (mercenary id, ability id), so the
        // choice comes back to it (MercenariesChoiceCard). Noted as the focus lands on it
        // (NoteMercenariesAbilityFocus), forgotten when the turn changes; a new game has a new MatchPlay.
        private readonly Dictionary<int, int> m_mercLastAbility = new Dictionary<int, int>();
        private int m_mercLastAbilityTurn = -1;

        // Tab set the abilities aside (nothing is focused then): abilities the game opens by itself wait too, until you
        // come back to them or the turn changes
        private bool m_mercSetAside;

        // Where the mercenary stands whose abilities opened last this round (0: none yet). The game goes on to the
        // next one to the right, and past the last one back to the first who has none yet
        // (LettuceMissionEntity.AutoSelectNextPendingMercenary).
        private int m_mercLastOpenedPosition;

        // The mercenary you pressed Enter on, until its abilities open or you press something else. The game refuses
        // for a moment after you've chosen something, and then opens the next one's by itself: yours is asked for as
        // soon as it takes input again.
        private Card m_mercWanted;
        private bool m_mercWantedRefused;
        private float m_mercWantedUntil;

        // The chosen ability you pressed Enter on, until the game has taken the choice back
        private Entity m_mercTakenBack;
        private float m_mercTakenBackUntil;

        private bool IsMercenariesAbilityZone(IZone zone)
        {
            return zone != null && m_mercAbilityZone != null && zone == m_mercAbilityZone;
        }

        private void ClearMercenariesAbilityZone()
        {
            m_mercAbilityZone?.SetCards(new Card[0]);
            m_mercAbilityZone = null;
            m_mercAbilitySource = null;
            m_mercAbilityZoneCount = 0;
        }

        private GameState m_mercResultGame;

        private void UpdateMercenariesAbilityZone()
        {
            if (!MercenariesWords.IsPlayingMercenaries())
            {
                if (m_mercAbilityZone != null)
                {
                    ClearMercenariesAbilityZone();
                }
                return;
            }

            try
            {
                // There is no mulligan in this mode, so the usual game-start
                // listener isn't installed. The game deduplicates this on reconnect.
                var current = GameState.Get();
                if (current != null && current != m_mercResultGame)
                {
                    current.RegisterGameOverListener(OnGameOver);
                    m_mercResultGame = current;
                }
                ResetMercenariesChoiceOnNewTurn();
                AnnounceTakenBack();

                var zoneMgr = ZoneMgr.Get();
                OpenWantedMercenary(zoneMgr);
                Entity source = zoneMgr?.GetLettuceAbilitiesSourceEntity();
                List<Card> cards = zoneMgr?.GetDisplayedLettuceAbilityCards();
                // The tray can contain cards of a later choice in set-aside. Don't
                // alter the game's list or allocate another one for the common case.
                if (cards?.Exists(LaterChoice) == true) cards = cards.FindAll(card => !LaterChoice(card));
                bool trayShown = source != null && cards != null && cards.Count > 0 && zoneMgr.IsMercenariesAbilityTrayVisible();

                if (!trayShown)
                {
                    if (m_mercAbilityZone != null)
                    {
                        ClearMercenariesAbilityZone();
                    }
                }
                else if (source != m_mercAbilitySource || cards.Count != m_mercAbilityZoneCount)
                {
                    ClearMercenariesAbilityZone();
                    m_mercAbilityZone = new VirtualZone();
                    m_mercAbilityZone.SetCards(cards);
                    m_mercAbilitySource = source;
                    m_mercAbilityZoneCount = cards.Count;

                    bool byYou = m_mercWanted != null && m_mercWanted == source.GetCard();
                    bool wentBack = !byYou && source.GetZonePosition() < m_mercLastOpenedPosition;
                    m_mercLastOpenedPosition = source.GetZonePosition();
                    m_mercWanted = null;

                    ModLog.Detail($"Mercenaries ability tray for {source.GetName()} ({cards.Count} abilities, by you {byYou}, went back {wentBack})");

                    // A spectator can't choose, so the player's prompts aren't said (nor "All mercenaries ready" and
                    // the bench's); Enter on a mercenary reads its abilities
                    if (GameMgr.Get().IsSpectator())
                    {
                        if (byYou)
                        {
                            TrySeeMercenariesAbilities();
                        }
                    }
                    else if (source.IsControlledByFriendlySidePlayer() && GameState.Get().IsInMainOptionMode() && m_heldCard == null)
                    {
                        // With nothing focused, there's no place to lose, unless Tab set the abilities aside. And when
                        // you began with another than the first, the game goes back to the first at the end: you chose
                        // the order, so you aren't taken there.
                        if (wentBack || m_mercBrowsedSinceAction && (m_cardBeingRead != null || m_mercSetAside))
                        {
                            Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CHOOSE_ABILITY_WITH_KEY", "{0}, choose an ability with {1}", source.GetName(), KeyBinding.SEE_PLAYER_HERO_POWER));
                        }
                        else
                        {
                            Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CHOOSE_ABILITY", "{0}, choose an ability", source.GetName()));
                            var toFocus = MercenariesChoiceCard(false);
                            if (toFocus != null)
                            {
                                FocusOnCard(toFocus, false);
                            }
                        }
                    }
                }

                AnnounceChoosingFromBenchIfNeeded();
                AnnounceAllMercenariesReadyIfNeeded();
                AnnounceWatchedChoices();
            }
            catch (Exception e)
            {
                ModLog.Error(e);
                ClearMercenariesAbilityZone();
            }
        }

        // Enter on one of your mercenaries, or on its chosen ability
        private void OnMercenariesCardClicked(Card card)
        {
            var entity = card?.GetEntity();
            if (entity == null)
            {
                return;
            }
            if (MercenaryClicks.IsChosen(entity))
            {
                m_mercTakenBack = GameMgr.Get().IsSpectator() ? null : entity;
                m_mercTakenBackUntil = UnityEngine.Time.realtimeSinceStartup + 5f;
            }
            else if (entity.IsMercenary() && entity == m_mercAbilitySource && m_mercAbilityZone != null)
            {
                TrySeeMercenariesAbilities(); // open already: straight to them
            }
            else if (IsYourMercenaryInPlay(entity))
            {
                m_mercWanted = card;
                m_mercWantedRefused = !TakesInput();
                m_mercWantedUntil = UnityEngine.Time.realtimeSinceStartup + 3f;
            }
        }

        private static bool IsYourMercenaryInPlay(Entity entity)
        {
            return entity != null && entity.IsMercenary() && entity.GetZone() == TAG_ZONE.PLAY && entity.IsControlledByFriendlySidePlayer();
        }

        // Whether the game takes a choice now (not while it's busy with your last one, or during a round's banner)
        private static bool TakesInput()
        {
            var gameState = GameState.Get();
            return gameState.IsInMainOptionMode() && !gameState.IsResponsePacketBlocked();
        }

        // Enter on one of your mercenaries while the game is busy: true when it was one (OpenWantedMercenary)
        private bool HandleMercenariesEnterWhileBusy()
        {
            if ((m_curState != MatchMode.UNKNOWN && m_curState != MatchMode.WAITING) || m_cardBeingRead == null
                || !KeyBinding.CONFIRM.IsPressed() || !MercenariesWords.IsPlayingMercenaries() || IsChoosingFromBench()
                || !IsYourMercenaryInPlay(m_cardBeingRead.GetCard()?.GetEntity()))
            {
                return false;
            }
            OnMercenariesCardClicked(m_cardBeingRead.GetCard());
            return true;
        }

        // Each frame: the mercenary you pressed Enter on while the game was busy, once it isn't
        private void OpenWantedMercenary(ZoneMgr zoneMgr)
        {
            if (m_mercWanted == null)
            {
                return;
            }
            if (UnityEngine.Time.realtimeSinceStartup > m_mercWantedUntil || GameState.Get().IsInTargetMode() || IsChoosingFromBench())
            {
                m_mercWanted = null;
            }
            else if (m_mercWantedRefused && TakesInput() && zoneMgr != null)
            {
                m_mercWantedRefused = false;
                if (zoneMgr.GetLettuceAbilitiesSourceEntity() != m_mercWanted.GetEntity())
                {
                    MercenaryClicks.Click(InputManager.Get(), m_mercWanted);
                }
            }
        }

        // Each frame: once the game has taken back the choice you pressed Enter on. It opens that mercenary's abilities
        // again right after.
        private void AnnounceTakenBack()
        {
            if (m_mercTakenBack == null)
            {
                return;
            }
            if (!MercenaryClicks.IsChosen(m_mercTakenBack))
            {
                Ui.Output(this, AbilityCancelled(m_mercTakenBack));
                m_mercTakenBack = null;
            }
            else if (UnityEngine.Time.realtimeSinceStartup > m_mercTakenBackUntil)
            {
                m_mercTakenBack = null;
            }
        }

        private static string AbilityCancelled(Entity ability)
        {
            return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_CANCELLED", "{0} cancelled", EntityNames.SpokenName(ability));
        }

        // Keys that don't count as moving or reading: modifiers alone (Control silences VoiceOver) and mouse buttons
        private static readonly UnityEngine.KeyCode[] s_mercNeutralKeys =
        {
            UnityEngine.KeyCode.LeftShift, UnityEngine.KeyCode.RightShift, UnityEngine.KeyCode.LeftControl,
            UnityEngine.KeyCode.RightControl, UnityEngine.KeyCode.LeftAlt, UnityEngine.KeyCode.RightAlt,
            UnityEngine.KeyCode.AltGr, UnityEngine.KeyCode.LeftCommand, UnityEngine.KeyCode.RightCommand,
            UnityEngine.KeyCode.LeftWindows, UnityEngine.KeyCode.RightWindows, UnityEngine.KeyCode.CapsLock,
            UnityEngine.KeyCode.Mouse0, UnityEngine.KeyCode.Mouse1, UnityEngine.KeyCode.Mouse2,
        };

        // Each frame of a Mercenaries battle, before the abilities are checked: Enter, E, Backspace and R are actions
        // (after them the next abilities the game opens take your place); any other key moves or reads
        private void TrackMercenariesBrowsing()
        {
            if (!Platform.UnityKeys.AnyKeyDown || !MercenariesWords.IsPlayingMercenaries())
            {
                return;
            }
            if (UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Return) || UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.KeypadEnter)
                || UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.E) || UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Backspace)
                || UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.R))
            {
                m_mercBrowsedSinceAction = false;
                return;
            }
            foreach (var key in s_mercNeutralKeys)
            {
                if (UnityEngine.Input.GetKeyDown(key))
                {
                    return;
                }
            }
            m_mercBrowsedSinceAction = true;
            m_mercWanted = null;
        }

        // Each frame, first: a new turn forgets the abilities you were on and whether they were set aside (the one
        // you're on, if any, is noted again)
        private void ResetMercenariesChoiceOnNewTurn()
        {
            int turn = GameState.Get()?.GetTurn() ?? m_mercLastAbilityTurn;
            if (turn == m_mercLastAbilityTurn)
            {
                return;
            }
            m_mercLastAbility.Clear();
            m_mercLastAbilityTurn = turn;
            m_mercSetAside = false;
            m_mercLastOpenedPosition = 0;
            if (IsInsideMercenariesChoice())
            {
                NoteMercenariesAbilityFocus(m_cardBeingRead.GetCard());
            }
        }

        // The focus landed on a card (SetCardBeingRead): an open ability is the one to come back to
        private void NoteMercenariesAbilityFocus(Card card)
        {
            var ability = card?.GetEntity();
            if (ability != null && m_mercAbilitySource != null && IsMercenariesAbilityZone(m_curZone))
            {
                m_mercLastAbility[m_mercAbilitySource.GetEntityId()] = ability.GetEntityId();
                m_mercSetAside = false;
            }
        }

        // The ability the choice puts you on (Core/AbilityChoice). When the abilities open (your Enter on the
        // mercenary, or the game opening the next one): its chosen ability, which Enter takes back; else the one you
        // were on this turn (after Backspace while choosing a target); else the first ready one; else the first. Coming
        // back to them (Tab, R, Enter on the mercenary): the one you were on first.
        private Card MercenariesChoiceCard(bool comingBack)
        {
            if (m_mercAbilityZone == null || m_mercAbilitySource == null)
            {
                return null;
            }
            ReadMercenariesAbilities(out var ids, out var ready);
            int chosen = m_mercAbilitySource.GetSelectedLettuceAbilityID(); // 0 when none is chosen
            m_mercLastAbility.TryGetValue(m_mercAbilitySource.GetEntityId(), out int wasOn);
            int at = comingBack
                ? AbilityChoice.OpenAt(ids, ready, wasOn, chosen)
                : AbilityChoice.OpenAt(ids, ready, chosen, wasOn);
            return at >= 0 ? m_mercAbilityZone.GetCardAtSlot(at + 1) : null;
        }

        // The open abilities in order: each one's entity id (0: none) and whether it can be chosen now
        private void ReadMercenariesAbilities(out List<int> ids, out List<bool> ready)
        {
            var gameState = GameState.Get();
            ids = new List<int>();
            ready = new List<bool>();
            for (int i = 1; i <= m_mercAbilityZone.GetCardCount(); i++)
            {
                var entity = m_mercAbilityZone.GetCardAtSlot(i)?.GetEntity();
                ids.Add(entity != null ? entity.GetEntityId() : 0);
                ready.Add(entity != null && gameState.IsValidOption(entity));
            }
        }

        // Your mercenary's open abilities, as a Discover's cards (HandleChoiceMode). Left and right go through them, up
        // and down read one, Enter chooses it, E still fights. The keys for the rest of the board (C, B, G, S, F, V)
        // don't take you out: they say to press Tab. Tab sets the abilities aside to inspect the board, as a Discover's
        // Tab hides its cards, and Tab or R comes back to the ability you were on. Shift+Tab goes to the ready ability
        // before. Backspace goes back to the mercenary; Enter on it opens its abilities again. True when the key was
        // answered here.
        private bool HandleMercenariesAbilityChoice()
        {
            // Every key below is one pressed this frame
            if (!Platform.UnityKeys.AnyKeyDown || !IsMercenariesChoiceOpen())
            {
                return false;
            }
            if (!IsInsideMercenariesChoice())
            {
                // Set aside (Tab, Backspace, or the game opened them while you were reading): Tab comes back
                return KeyBinding.READ_NEXT_VALID_ITEM.IsPressed() && TrySeeMercenariesAbilities();
            }
            if (KeyBinding.READ_NEXT_VALID_ITEM.IsPressed())
            {
                SetMercenariesAbilitiesAside();
                return true;
            }
            if (KeyBinding.READ_PREV_VALID_ITEM.IsPressed())
            {
                ReadMercenariesAbilities(out _, out var ready);
                ReadCardInZone(AbilityChoice.PreviousReady(ready, GetCardBeingReadPosition() - 1) + 1);
                return true;
            }
            if (KeyBinding.BACK.IsPressed())
            {
                var merc = m_mercAbilitySource.GetCard();
                if (merc != null && merc.GetRow() != null)
                {
                    FocusOnCard(merc, true);
                }
                else
                {
                    SetMercenariesAbilitiesAside();
                }
                return true;
            }
            if (IsBoardZoneKeyPressed() && !IsKeyMercenariesHasNoUseFor())
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TAB_FOR_BOARD", "Press {0} to inspect the board", KeyBinding.READ_NEXT_VALID_ITEM));
                return true;
            }
            return false;
        }

        // Tab (or Backspace once the mercenary is gone): the abilities set aside, as a Discover's Tab hides its cards
        private void SetMercenariesAbilitiesAside()
        {
            OnChoicesHidden();
            m_mercSetAside = true;
        }

        // Your mercenary's abilities are open and can be chosen from now. Not while choosing a target, placing a
        // mercenary, watching someone else's game, or while the game asks for mercenaries from your bench: no ability
        // can be chosen then, and C goes to the bench as "Choose 3 mercenaries from your bench with C" says.
        private bool IsMercenariesChoiceOpen()
        {
            if (!MercenariesWords.IsPlayingMercenaries() || m_mercAbilityZone == null || m_mercAbilityZone.GetCardCount() == 0
                || m_mercAbilitySource == null || !m_mercAbilitySource.IsControlledByFriendlySidePlayer() || m_heldCard != null
                || GameMgr.Get().IsSpectator() || IsChoosingFromBench())
            {
                return false;
            }
            return m_curState == MatchMode.MAIN_OPTION_MODE || m_curState == MatchMode.WAITING
                || m_curState == MatchMode.UNKNOWN;
        }

        // You're on one of the open abilities
        private bool IsInsideMercenariesChoice()
        {
            return m_cardBeingRead != null && IsMercenariesAbilityZone(m_curZone);
        }

        // The keys that go to another part of the board (HandleZoneSelection). Not R (the abilities), nor Shift+R, W
        // and Shift+W, which do nothing in Mercenaries (HandleMercenariesZoneKeys).
        private bool IsBoardZoneKeyPressed()
        {
            return KeyBinding.SEE_PLAYER_HAND.IsPressed() || KeyBinding.SEE_PLAYER_MINIONS.IsPressed()
                || KeyBinding.SEE_OPPONENT_MINIONS.IsPressed() || IsSeePlayerSecretsPressed() || IsSeeOpponentSecretsPressed()
                || KeyBinding.SEE_PLAYER_HERO.IsPressed() || IsSeeOpponentHeroPressed();
        }

        // The ability one of your mercenaries has chosen: Enter on it takes the choice back, as the game's click does
        private static bool IsChosenFriendlyAbility(Entity entity)
        {
            return MercenaryClicks.IsChosen(entity) && entity.GetLettuceAbilityOwner().IsControlledByFriendlySidePlayer();
        }

        private static string CancelAbilityHelp()
        {
            return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CANCEL_ABILITY_HELP", "Press {0} to cancel this choice", KeyBinding.CONFIRM);
        }

        private void AnnounceAllMercenariesReadyIfNeeded()
        {
            var gameState = GameState.Get();
            if (!gameState.IsInMainOptionMode() || !gameState.IsFriendlySidePlayerTurn())
            {
                return;
            }
            // Only where abilities are chosen, and only while the game takes input: while mercenaries are placed from
            // the bench, or a round's opening banner is up, no ability can be chosen either, and it isn't because
            // they're ready. At least one ability must have been chosen, too.
            if (!gameState.IsActionStep() || gameState.GetActionStepType() != ACTION_STEP_TYPE.DEFAULT || gameState.IsResponsePacketBlocked())
            {
                return;
            }

            if (GameMgr.Get().IsSpectator())
            {
                return; // not the spectator's to fight (see the ability prompt)
            }

            int chosen = 0;
            foreach (var card in gameState.GetFriendlySidePlayer().GetBattlefieldZone().GetCards())
            {
                var entity = card.GetEntity();
                if (entity == null || !entity.IsMercenary())
                {
                    continue;
                }
                if (entity.HasSelectedLettuceAbility())
                {
                    chosen = unchecked(((chosen * 31 + entity.GetEntityId()) * 31 + entity.GetSelectedLettuceAbilityID()) * 31
                        + entity.GetTag(GAME_TAG.LETTUCE_SELECTED_TARGET));
                }
                else if (HasValidAbilityOption(entity))
                {
                    chosen = 0;
                    break;
                }
            }
            if (chosen == m_mercAllReadyFor)
            {
                return;
            }
            m_mercAllReadyFor = chosen;
            if (chosen == 0)
            {
                return;
            }
            Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ALL_READY", "All mercenaries ready. Press {0} to fight.", KeyBinding.END_TURN));
        }

        private static bool LaterChoice(Card card) => card?.GetEntity() == null || card.GetEntity().GetZone() == TAG_ZONE.SETASIDE;

        private static bool HasValidAbilityOption(Entity merc)
        {
            var gameState = GameState.Get();
            foreach (var id in merc.GetLettuceAbilityEntityIDs())
            {
                var ability = gameState.GetEntity(id);
                if (ability != null && ability.GetZone() != TAG_ZONE.SETASIDE && !ability.IsLettuceEquipment() && gameState.IsValidOption(ability))
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsMercenaryNeedingAbility(Entity entity)
        {
            if (entity == null || !MercenariesWords.IsPlayingMercenaries())
            {
                return false;
            }
            if (!entity.IsMercenary() || !entity.IsControlledByFriendlySidePlayer() || entity.GetZone() != TAG_ZONE.PLAY)
            {
                return false;
            }
            return !entity.HasSelectedLettuceAbility() && HasValidAbilityOption(entity);
        }

        private void AddMercenariesCandidates(List<Card> playerEntities)
        {
            if (m_mercAbilityZone == null || !MercenariesWords.IsPlayingMercenaries())
            {
                return;
            }
            for (int i = m_mercAbilityZone.GetCardCount(); i >= 1; i--)
            {
                var card = m_mercAbilityZone.GetCardAtSlot(i);
                if (card != null && !playerEntities.Contains(card))
                {
                    playerEntities.Insert(0, card);
                }
            }
        }

        private bool TrySeeMercenariesAbilities()
        {
            if (!MercenariesWords.IsPlayingMercenaries())
            {
                return false;
            }

            var card = MercenariesChoiceCard(true);
            if (card != null)
            {
                if (m_mercAbilitySource != null)
                {
                    Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITIES_OF", "{0} abilities", m_mercAbilitySource.GetName()));
                }
                FocusOnCard(card, true);
            }
            else if (m_mercFighting)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_ABILITIES_NOW", "No abilities open"));
            }
            else
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_ABILITIES_OPEN", "No abilities open. Choose a mercenary with {0} and press Enter.", KeyBinding.SEE_PLAYER_MINIONS));
            }
            return true;
        }

        // ---- Watching someone else's fight

        private struct WatchedChoice
        {
            internal int Ability, Target;
            internal float Since; // when it was first seen, for one that hasn't been said yet
        }

        // What the player you watch has chosen for each mercenary this round (by its id): what was said, and what's
        // there now
        private readonly Dictionary<int, WatchedChoice> m_mercWatchedSaid = new Dictionary<int, WatchedChoice>();
        private readonly Dictionary<int, WatchedChoice> m_mercWatchedNow = new Dictionary<int, WatchedChoice>();

        // The abilities are being used: nothing is chosen until the next round's banner
        private bool m_mercFighting;

        // The game's banner for a part of the round ("Command", "Combat", "Fatigue"), and what it's called there. In
        // your own fight the prompts tell you where you are; "Fatigue" is news to you too.
        internal void OnMercenariesPhase(string state)
        {
            m_mercFighting = state == "Combat";
            m_mercWatchedSaid.Clear();
            m_mercWatchedNow.Clear();
            m_mercLastOpenedPosition = 0;
            string name;
            switch (state)
            {
                case "Prep":
                    name = "GAMEPLAY_LETTUCE_PREP_PHASE_NAME";
                    break;
                case "Combat":
                    name = "GAMEPLAY_LETTUCE_COMBAT_PHASE_NAME";
                    break;
                case "Fatigue":
                    name = "GAMEPLAY_LETTUCE_FATIGUE_PHASE";
                    break;
                default:
                    return;
            }
            if (state == "Fatigue" || GameMgr.Get().IsSpectator())
            {
                Ui.Output(this, GameStrings.Get(name));
            }
        }

        // Each frame, for a spectator: an ability the player you watch has chosen, or taken back, once it hasn't
        // changed for a moment (the ability and its target arrive one after the other)
        private void AnnounceWatchedChoices()
        {
            var gameState = GameState.Get();
            if (m_mercFighting || !GameMgr.Get().IsSpectator() || !gameState.IsActionStep()
                || gameState.GetActionStepType() != ACTION_STEP_TYPE.DEFAULT || gameState.IsResponsePacketBlocked())
            {
                return;
            }
            float now = UnityEngine.Time.realtimeSinceStartup;
            foreach (var card in gameState.GetFriendlySidePlayer().GetBattlefieldZone().GetCards())
            {
                var merc = card?.GetEntity();
                if (merc == null || !merc.IsMercenary())
                {
                    continue;
                }
                int id = merc.GetEntityId();
                var choice = new WatchedChoice
                {
                    Ability = merc.GetSelectedLettuceAbilityID(),
                    Target = merc.GetTag(GAME_TAG.LETTUCE_SELECTED_TARGET),
                    Since = now,
                };
                m_mercWatchedNow.TryGetValue(id, out var seen);
                if (seen.Ability != choice.Ability || seen.Target != choice.Target)
                {
                    m_mercWatchedNow[id] = choice;
                    continue;
                }
                m_mercWatchedSaid.TryGetValue(id, out var said);
                if (said.Ability == choice.Ability && said.Target == choice.Target || now - seen.Since < 0.2f)
                {
                    continue;
                }
                m_mercWatchedSaid[id] = seen;
                var ability = gameState.GetEntity(choice.Ability != 0 ? choice.Ability : said.Ability);
                if (ability == null)
                {
                    continue;
                }
                Ui.Output(this, choice.Ability == 0 ? AbilityCancelled(ability) : MercenariesWords.MercenaryWillUse(merc, ability, gameState.GetEntity(choice.Target)));
            }
        }

        // 0: nothing said in this bench step yet, 1: "choose from your bench" said, 2: "press E when you're ready" said
        private int m_mercBenchPrompt;

        // A deadline can survive into combat. Deployment after combat can start
        // without a new banner, so check the game's selection step first.
        private bool HasMercenariesDecision(GameState state) =>
            m_curPhase == MatchPhase.PLAYING && GameUi.IsMercenariesVsPlayer()
            && !GameMgr.Get().IsSpectator() && state.IsActionStep()
            && (IsChoosingFromBench() || !m_mercFighting) && !state.IsResponsePacketBlocked();

        private static bool IsChoosingFromBench()
        {
            var gameState = GameState.Get();
            return gameState != null && gameState.IsActionStep() && gameState.GetActionStepType() == ACTION_STEP_TYPE.LETTUCE_MERCENARY_SELECTION;
        }

        private static int CountFriendlyMercenaries(List<Card> cards)
        {
            int count = 0;
            foreach (var card in cards)
            {
                var entity = card?.GetEntity();
                if (entity != null && entity.IsMercenary() && entity.IsControlledByFriendlySidePlayer())
                {
                    count++;
                }
            }
            return count;
        }

        // How many more mercenaries the game wants from your bench: its own count (LettuceMissionEntity's button text),
        // up to the most that can be in play, if the bench has that many
        private static int MercenariesLeftToChoose()
        {
            var gameState = GameState.Get();
            var player = gameState.GetFriendlySidePlayer();
            var local = gameState.GetLocalSidePlayer();
            if (player == null || local == null)
            {
                return 0;
            }
            int inPlay = CountFriendlyMercenaries(player.GetBattlefieldZone().GetCards());
            int onBench = CountFriendlyMercenaries(player.GetHandZone().GetCards());
            int most = local.GetTag(GAME_TAG.LETTUCE_MAX_IN_PLAY_MERCENARIES);
            return Math.Max(0, Math.Min(inPlay + onBench, most) - inPlay);
        }

        // At the start of a battle, and after a mercenary dies, the game asks for mercenaries from the bench (its
        // button says "0/3 selected", then "Ready"). Said once the game takes input, and again when enough are in play.
        private void AnnounceChoosingFromBenchIfNeeded()
        {
            if (!IsChoosingFromBench() || GameMgr.Get().IsSpectator()) // not the spectator's to choose
            {
                m_mercBenchPrompt = 0;
                return;
            }
            var gameState = GameState.Get();
            if (m_mercBenchPrompt == 2 || !gameState.IsInMainOptionMode() || !gameState.IsFriendlySidePlayerTurn() || gameState.IsResponsePacketBlocked() || m_heldCard != null)
            {
                return;
            }
            int left = MercenariesLeftToChoose();
            if (m_mercBenchPrompt == 0 && left > 0)
            {
                m_mercBenchPrompt = 1;
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CHOOSE_FROM_BENCH", "Choose {0} |4(mercenary,mercenaries) from your bench with {1}", left, KeyBinding.SEE_PLAYER_HAND));
            }
            else if (m_mercBenchPrompt == 1 && left == 0)
            {
                m_mercBenchPrompt = 2;
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BENCH_DONE", "Mercenaries chosen. Press {0} when you're ready.", KeyBinding.END_TURN));
            }
        }

        // The zone said when you move into the bench or the mercenaries in play
        private bool TryReadMercenariesZoneName(IZone toZone)
        {
            if (toZone == null || !MercenariesWords.IsPlayingMercenaries())
            {
                return false;
            }
            string name;
            if (toZone == GetPlayerHand() || IsMercenariesBench(toZone))
            {
                name = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ZONE_BENCH", "Bench");
            }
            else if (toZone == GetPlayerMinions())
            {
                name = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ZONE_MERCENARIES", "Mercenaries");
            }
            else if (toZone == GetOpponentMinions())
            {
                name = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ZONE_OPPONENT_MERCENARIES", "Opponent's mercenaries");
            }
            else
            {
                return false;
            }
            Ui.Output(this, name);
            return true;
        }

        // Your bench is in the hand while you choose from it, and in the deck during the rest of the round (the game
        // shows it there: "Your Bench", MercenariesBenchVisualController)
        private static IZone MercenariesBenchInDeck()
        {
            return GameZone.Of(GameState.Get().GetFriendlySidePlayer().GetDeckZone());
        }

        private static bool IsMercenariesBench(IZone zone)
        {
            return zone != null && MercenariesWords.IsPlayingMercenaries() && zone == MercenariesBenchInDeck();
        }

        // How many a player has on the bench (LettuceMissionEntity's tooltip counts them the same way)
        private static int CountBench(Player player)
        {
            return player.GetHandZone().GetCardCount() + player.GetDeckZone().GetCardCount();
        }

        // C with the bench in the deck, C, B and G with nothing there, and the keys for what Mercenaries doesn't have
        // (hero powers, weapons, secrets and heroes), which say nothing: true when the key was answered here
        private bool HandleMercenariesZoneKeys(bool minionsAndHeroesOnly)
        {
            if (!MercenariesWords.IsPlayingMercenaries())
            {
                return false;
            }
            // With mercenaries there, the traditional keys go to them (the zone's name is TryReadMercenariesZoneName's)
            if (KeyBinding.SEE_PLAYER_HAND.IsPressed() && !minionsAndHeroesOnly && GetPlayerHand().GetCardCount() == 0)
            {
                if (MercenariesBenchInDeck().GetCardCount() > 0)
                {
                    SeeZone(MercenariesBenchInDeck());
                }
                else
                {
                    Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BENCH_EMPTY", "Your bench is empty"));
                }
            }
            else if (KeyBinding.SEE_PLAYER_MINIONS.IsPressed() && GetPlayerMinions().GetCardCount() == 0)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NONE_IN_PLAY", "You have no mercenaries in play"));
            }
            else if (KeyBinding.SEE_OPPONENT_MINIONS.IsPressed() && GetOpponentMinions().GetCardCount() == 0)
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_OPPONENT_NONE_IN_PLAY", "Your opponent has no mercenaries in play"));
            }
            else
            {
                return IsKeyMercenariesHasNoUseFor();
            }
            return true;
        }

        private bool IsKeyMercenariesHasNoUseFor()
        {
            return IsSeeOpponentHeroPowerPressed()
                || KeyBinding.SEE_PLAYER_WEAPON.IsPressed() || KeyBinding.SEE_OPPONENT_WEAPON.IsPressed()
                || KeyBinding.SEE_PLAYER_HERO.IsPressed() && GetPlayerHero() == null
                || IsSeeOpponentHeroPressed() && GetOpponentHero() == null
                || IsSeePlayerSecretsPressed() && GetPlayerSecrets().GetCardCount() == 0
                || IsSeeOpponentSecretsPressed() && GetOpponentSecrets().GetCardCount() == 0;
        }

        // Shift+C, and A, Shift+A, D and Shift+D, which say nothing: true when the key was answered here
        private bool HandleMercenariesStatusKeys()
        {
            if (!MercenariesWords.IsPlayingMercenaries())
            {
                return false;
            }
            if (KeyBinding.SEE_OPPONENT_HAND.IsPressed())
            {
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_OPPONENT_BENCH", "Opponent's bench. {0} |4(mercenary,mercenaries)", CountBench(GameState.Get().GetOpposingSidePlayer())));
                return true;
            }
            return KeyBinding.SEE_PLAYER_MANA.IsPressed() || KeyBinding.SEE_OPPONENT_MANA.IsPressed()
                || KeyBinding.SEE_PLAYER_DECK.IsPressed() || KeyBinding.SEE_OPPONENT_DECK.IsPressed();
        }

        // E before everything is done: what's left (null outside Mercenaries)
        private string GetMercenariesEndTurnQuestion()
        {
            if (!MercenariesWords.IsPlayingMercenaries())
            {
                return null;
            }
            if (IsChoosingFromBench())
            {
                return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_QUERY_END_TURN_BENCH", "You can still play mercenaries from your bench. Are you sure?");
            }
            var waiting = new List<string>();
            foreach (var card in GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone().GetCards())
            {
                var entity = card?.GetEntity();
                if (!IsMercenaryNeedingAbility(entity)) continue;
                string name = entity.GetName();
                if (string.IsNullOrWhiteSpace(name))
                {
                    return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_QUERY_END_TURN_ABILITIES", "Some mercenaries have no ability chosen. Are you sure?");
                }
                waiting.Add(name);
            }
            if (waiting.Count > 0)
            {
                return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_QUERY_END_TURN_NAMED", "No ability chosen for {0}. Are you sure?", string.Join(", ", waiting));
            }
            return Words.Get(WordKey.GAMEPLAY_QUERY_END_TURN_WHEN_VALID_PLAYS);
        }

        // F1 in a Mercenaries battle: on your turn, and when there's nothing to choose (canAct false: during the fight,
        // or watching someone else's) only what can be read
        private string GetMercenariesMainOptionHelp(bool canAct)
        {
            var gameState = GameState.Get();
            var player = gameState.GetFriendlySidePlayer();
            bool choosingFromBench = IsChoosingFromBench();
            bool hasOptions = canAct && PlayerHasValidOptions();
            string endTurn = choosingFromBench
                ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_READY_HELP", "Press {0} when you're ready", KeyBinding.END_TURN)
                : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_FIGHT_HELP", "Press {0} to fight", KeyBinding.END_TURN);

            // On the open abilities: a Discover's help, then what's different here
            bool abilitiesOpen = canAct && IsMercenariesChoiceOpen();
            if (abilitiesOpen && IsInsideMercenariesChoice())
            {
                var choice = new List<string> { GetOrNarrateHelpSpeech(Sayings.GAMEPLAY_CHOICE_MODE_HELP) };
                if (IsChosenFriendlyAbility(m_cardBeingRead.GetCard()?.GetEntity()))
                {
                    choice.Add(CancelAbilityHelp());
                }
                choice.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BACK_TO_MERCENARY_HELP", "Press {0} to go back to {1}", KeyBinding.BACK, m_mercAbilitySource.GetName()));
                choice.Add(endTurn);
                return SpokenText.CombineLines(choice);
            }

            var lines = new List<string>();
            // Abilities set aside to inspect the board: a Discover's help for its hidden cards (Tab comes back)
            if (abilitiesOpen)
            {
                lines.Add(GetHiddenChoiceHelp());
            }
            if (canAct && !hasOptions)
            {
                lines.Add(endTurn);
            }
            var entity = m_cardBeingRead?.GetCard()?.GetEntity();
            if (entity != null)
            {
                lines.Add(GetOrNarrateHelpSpeech(Sayings.GAMEPLAY_READ_CARD_HELP));
                if (!canAct)
                {
                    // Someone who watches can still look at what a mercenary has to choose from
                    if (GameMgr.Get().IsSpectator() && !m_mercFighting && !choosingFromBench && IsYourMercenaryInPlay(entity))
                    {
                        lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LOOK_AT_ABILITIES_HELP", "Press {0} to look at its abilities", KeyBinding.CONFIRM));
                    }
                }
                else if (IsChosenFriendlyAbility(entity))
                {
                    lines.Add(CancelAbilityHelp());
                }
                else if (entity.IsLettuceAbility() && gameState.IsValidOption(entity))
                {
                    lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CHOOSE_ABILITY_HELP", "Press {0} to choose this ability", KeyBinding.CONFIRM));
                }
                else if (entity.IsMercenary() && entity.IsControlledByFriendlySidePlayer() && entity.GetZone() == TAG_ZONE.HAND && choosingFromBench)
                {
                    lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PLAY_MERCENARY_HELP", "Press {0} to play this mercenary", KeyBinding.CONFIRM));
                }
                else if (entity.IsMercenary() && entity.IsControlledByFriendlySidePlayer() && entity.GetZone() == TAG_ZONE.PLAY && !choosingFromBench)
                {
                    lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_OPEN_ABILITIES_HELP", "Press {0} to choose its ability", KeyBinding.CONFIRM));
                }
            }
            if (hasOptions && !abilitiesOpen) // with abilities open, Tab goes back to them
            {
                lines.Add(GetOrNarrateHelpSpeech(Sayings.GAMEPLAY_SEE_VALID_OPTIONS));
            }
            if (CountBench(player) > 0)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SEE_BENCH_HELP", "Press {0} to look at your bench", KeyBinding.SEE_PLAYER_HAND));
            }
            if (player.GetBattlefieldZone().GetCardCount() > 0)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SEE_MERCENARIES_HELP", "Press {0} to look at your mercenaries", KeyBinding.SEE_PLAYER_MINIONS));
            }
            if (!choosingFromBench && (canAct || m_mercAbilityZone != null))
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SEE_ABILITIES_HELP", "Press {0} to go to the open abilities", KeyBinding.SEE_PLAYER_HERO_POWER));
            }
            if (gameState.GetOpposingSidePlayer().GetBattlefieldZone().GetCardCount() > 0)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SEE_OPPONENT_MERCENARIES_HELP", "Press {0} to look at your opponent's mercenaries", KeyBinding.SEE_OPPONENT_MINIONS));
            }
            lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COUNT_OPPONENT_BENCH_HELP", "Press {0} to count your opponent's bench", KeyBinding.SEE_OPPONENT_HAND));
            if (hasOptions)
            {
                lines.Add(endTurn);
            }
            lines.Add(GetOrNarrateHelpSpeech(Sayings.GAMEPLAY_OPEN_HISTORY_LOG_HELP));
            return SpokenText.CombineLines(lines);
        }

        // F1 while placing a mercenary from the bench
        private string GetMercenariesSummoningHelp()
        {
            return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PLAY_MERCENARY_HELP", "Press {0} to play this mercenary", KeyBinding.CONFIRM);
        }
    }
}
