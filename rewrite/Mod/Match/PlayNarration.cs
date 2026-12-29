using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;
using static HearthstoneAccess.EntityNames;

namespace HearthstoneAccess
{
    class PlayNarration
    {
        private static PlayNarration s_instance;

        private HashSet<PowerTaskList> m_describedTaskLists = new HashSet<PowerTaskList>();

        // The attack said while it was only proposed (see GetAttackText): the first task list of its block, and who
        // attacked whom
        private int m_proposedOrigin;
        private int m_proposedAttacker;
        private int m_proposedDefender;

        private PlayNarration() { }

        internal static PlayNarration Get()
        {
            if (s_instance == null)
            {
                s_instance = new PlayNarration();
            }

            return s_instance;
        }

        internal void Reset()
        {
            m_describedTaskLists.Clear();
            m_proposedOrigin = 0;
            m_proposedAttacker = 0;
            m_proposedDefender = 0;
        }

        private bool ShouldCalloutTrigger(Entity entity)
        {
            if (entity == null)
            {
                return false;
            }

            if (entity.IsHero())
            {
                return false; // a hero's triggers are the mission's own events
            }

            if (entity.IsCharacter() || entity.IsWeapon() || entity.IsSecret() || entity.IsQuest() || entity.IsQuestline() || entity.IsSideQuest() || entity.IsHeroPower())
            {
                return true;
            }

            return false;
        }

        private bool ShouldOutputTrigger(Entity card)
        {
            if (!MatchGame.IsPlayingBattlegrounds())
            {
                return true;
            }

            // Battlegrounds exceptions
            if (card.IsHeroPower() && BattlegroundsGame.IsShopPhase())
            {
                return false;
            }

            return true;
        }

        internal string OnCardTriggered(PowerTaskList taskList)
        {
            var card = taskList.GetSourceEntity()?.CopyForSpeech();

            if (card == null || m_describedTaskLists.Contains(taskList) || card.IsGame()) // Game entity triggers can reveal passive treasures.
            {
                return null;
            }

            m_describedTaskLists.Add(taskList);

            // Some triggers (e.g. Battlegrounds Hero Powers in shop phase) are annoying
            if (!ShouldOutputTrigger(card))
            {
                return null;
            }

            if (ShouldShowTriggeredBigCard(card, taskList))
            {
                return GetBigCardTriggeredText(card);
            }

            // Restoring the boards can trigger a power several times before the game reports the shop phase.
            // Skip the generic "HeroPower triggered" but leave the block available for a named reveal.
            if (card.IsHeroPower() && MatchGame.IsPlayingBattlegrounds() && MatchPlay.Get() is BattlegroundsPlay bg && bg.CombatResolved)
            {
                m_describedTaskLists.Remove(taskList);
                return null;
            }

            if (!ShouldCalloutTrigger(card))
            {
                return null;
            }

            var fullCardName = EntityNames.GetFullNameInZone(card);

            // Not really a play but the card itself may be useful if the player wants to read it
            var play = Words.Format(WordKey.GAMEPLAY_CARD_IN_ZONE_TRIGGERED, fullCardName);
            return play;
        }

        private bool ShouldShowTriggeredBigCard(Entity card, PowerTaskList taskList)
        {
            if (BigCards.ShowsTriggered(card))
            {
                return true;
            }

            if (card.GetController() != null && card.IsControlledByOpposingSidePlayer())
            {
                // card.GetController() is needed due to potential NPEs in some triggers
                // e.g. Baku the Mooneater
                foreach (var task in taskList.GetTaskList())
                {
                    if (task.IsShowStartOfGameCard())
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        internal string OnCardPlayed(PowerTaskList taskList)
        {
            var played = taskList.GetSourceEntity();
            var card = played?.CopyForSpeech();
            var blockStart = taskList.GetBlockStart();

            ModLog.Detail($"OnCardPlayed taskList ID: {taskList.GetId()}");

            if (card == null || m_describedTaskLists.Contains(taskList))
            {
                return null;
            }

            m_describedTaskLists.Add(taskList);

            // A play can reach the task-list reader before the game's large card.
            if (FaceDownAction(card) is string action) return action;

            // An ability used from the board (a titan's, or another activatable minion's such as Y'Shaarj, Titan
            // Bane): the play's source is the minion, and the block's sub option picks the ability, as in the game's own
            // history. Said like a hero power ("You used Gaze of Y'Shaarj"), not as the minion summoned again. When the
            // game shows a big card for it, the card is the ability's.
            var ability = UsedAbility(played, blockStart)?.CopyForSpeech();
            if (ability != null)
            {
                var shown = BigCards.ShowsPlayed(played, blockStart) ? GetBigCardPlayedText(ability, taskList) : "";
                if (shown.Length > 0)
                {
                    return shown;
                }
                return Words.Format(card.IsControlledByFriendlySidePlayer() ? WordKey.GAMEPLAY_PLAYER_USED_HERO_POWER : WordKey.GAMEPLAY_OPPONENT_USED_HERO_POWER, GetEntityName(ability));
            }

            // Activate reuses a PLAY block for a minion already on the battlefield.
            // A minion being bought from Bob is on the opposite side in the earlier state.
            if (MatchGame.IsPlayingBattlegrounds() && card.IsMinion())
            {
                var previous = TaskListNarration.Get().GetLastDescribedState()?.GetEntity(card.GetEntityId());
                if (previous?.GetZone() == TAG_ZONE.PLAY && previous.GetController() == card.GetController())
                    return card.IsControlledByFriendlySidePlayer()
                        ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_ACTIVATE", "You activated {0}", GetEntityName(card))
                        : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_THEIR_ACTIVATION", "Your opponent activated {0}", GetEntityName(card));
            }

            if (BigCards.ShowsPlayed(card, blockStart))
            {
                var text = GetBigCardPlayedText(card, taskList);

                if (text.Length > 0)
                {
                    return text; // We ignore some things like hero powers
                }
            }

            bool isFriendlySide = card.IsControlledByFriendlySidePlayer();
            var cardName = GetEntityName(card);
            string play;

            if (IsBlacklistedCard(card))
            {
                // e.g. BG cards such as "Drag to Buy, Refresh, etc"
                return null;
            }
            else if (IsCardTrade(taskList))
            {
                if (isFriendlySide)
                {
                    play = Words.Format(WordKey.GAMEPLAY_PLAYER_TRADED_CARD, cardName);
                }
                else
                {
                    play = Words.Format(WordKey.GAMEPLAY_OPPONENT_TRADED_CARD, cardName);
                }
            }
            else if (card.IsMinion())
            {
                if (isFriendlySide)
                {
                    play = Words.Format(WordKey.GAMEPLAY_PLAYER_SUMMONED_MINION, cardName);
                }
                else
                {
                    play = Words.Format(WordKey.GAMEPLAY_OPPONENT_SUMMONED_MINION, cardName);
                }
            }
            else if (card.IsWeapon())
            {
                if (isFriendlySide)
                {
                    play = Words.Format(WordKey.GAMEPLAY_PLAYER_EQUIPPED_WEAPON, cardName);
                }
                else
                {
                    play = Words.Format(WordKey.GAMEPLAY_OPPONENT_EQUIPPED_WEAPON, cardName);
                }
            }
            else if (card.IsHeroPower())
            {
                if (isFriendlySide)
                {
                    play = Words.Format(WordKey.GAMEPLAY_PLAYER_USED_HERO_POWER, cardName);
                }
                else
                {
                    play = Words.Format(WordKey.GAMEPLAY_OPPONENT_USED_HERO_POWER, cardName);
                }
            }
            else if (card.IsSecret())
            {
                if (isFriendlySide)
                {
                    play = Words.Format(WordKey.GAMEPLAY_PLAYER_CAST_SECRET, cardName);
                }
                else
                {
                    var cardClass = GameStrings.GetClassName(card.GetClass());
                    play = Words.Format(WordKey.GAMEPLAY_OPPONENT_CAST_SECRET, cardClass);
                }
            }
            else
            {
                if (isFriendlySide)
                {
                    play = Words.Format(WordKey.GAMEPLAY_PLAYER_PLAYED_CARD, cardName);
                }
                else
                {
                    play = Words.Format(WordKey.GAMEPLAY_OPPONENT_PLAYED_CARD, cardName);
                }
            }

            return WithDetails(card, play);
        }

        // The ability an activatable minion used, from the play's sub option, as the game's history finds it
        // (PowerProcessor, PLAY blocks; a starship's launch isn't one); null for any other play. -1 is no sub option.
        private static Entity UsedAbility(Entity source, Network.HistBlockStart blockStart)
        {
            if (source == null || blockStart == null || blockStart.SubOption < 0 || !source.IsActivatableMinion())
            {
                return null;
            }

            var ability = source.GetSubCard(blockStart.SubOption);
            return ability != null && !ability.IsStarshipLaunchAbility() ? ability : null;
        }

        private bool IsBlacklistedCard(Entity card)
        {
            return BattlegroundsGame.IsTavernButton(card);
        }

        private bool IsCardTrade(PowerTaskList taskList)
        {
            if (taskList == null || !taskList.IsOrigin() || !taskList.IsTradeBlock())
            {
                return false;
            }

            var source = taskList.GetSourceEntity();

            if (source == null)
            {
                return false;
            }

            foreach (var task in taskList.GetTaskList())
            {
                if (task.IsCardTrade(source.GetEntityId()))
                {
                    return true;
                }
            }

            return false;
        }

        private static string FaceDownAction(Entity card)
        {
            if (card.IsHiddenForge()) return GameStrings.Get("GAMEPLAY_FORGE_DESC");
            if (card.IsHiddenShatter()) return GameStrings.Get("GAMEPLAY_SHATTER_DESC");
            if (card.IsHiddenPrepare()) return GameStrings.Get("GAMEPLAY_PREPARE_DESC");
            return null;
        }

        private static string ShownText(Entity card)
        {
            var builder = card.GetCardTextBuilder();
            if (card.IsHistoryDupe() && card.GetCardTextHistoryData() != null)
                return builder.BuildCardTextInHistory(card);
            // On an opponent's play we may have the public description but no history
            // snapshot. Don't fill its conditions from the local player's counters.
            if (!card.IsControlledByFriendlySidePlayer() && card.GetEntityDef() != null &&
                (builder is PlayerTagThresholdCardTextBuilder || builder is EntityTagThresholdCardTextBuilder))
                return card.GetEntityDef().GetCardTextInHand();
            return builder.BuildCardTextInHand(card);
        }

        private static string WithDetails(Entity card, string play)
        {
            if (card.IsControlledByFriendlySidePlayer() || card.IsSecret() || card.IsHeroPower() ||
                MatchGame.IsPlayingBattlegrounds() || MercenariesWords.IsPlayingMercenaries()) return play;
            var printed = card.GetEntityDef();
            if (printed != null && !CardWords.HasHiddenStats(card) && !card.HasTag(GAME_TAG.HIDE_COST) &&
                card.GetCost() != printed.GetCost())
                play = SpokenText.CombineSentences(play, CardWords.CostWords(card, card.GetCost()));
            var creator = card.GetDisplayedCreatorName();
            return string.IsNullOrEmpty(creator) ? play : SpokenText.CombineSentences(play, GameStrings.Format("GAMEPLAY_HISTORY_CREATED_BY", creator));
        }

        private string GetBigCardPlayedText(Entity card, PowerTaskList taskList)
        {
            if (FaceDownAction(card) is string action) return action;
            if (card.IsSecret() && !card.IsControlledByFriendlySidePlayer())
                return Words.Format(WordKey.GAMEPLAY_OPPONENT_CAST_SECRET, GameStrings.GetClassName(card.GetClass()));
            var cardName = GetEntityName(card);
            var cardText = ShownText(card);
            var isFriendlySide = card.IsControlledByFriendlySidePlayer();
            string play;

            if (IsCardTrade(taskList))
            {
                if (isFriendlySide)
                {
                    play = Words.Format(WordKey.GAMEPLAY_PLAYER_TRADED_CARD, cardName);
                }
                else
                {
                    play = Words.Format(WordKey.GAMEPLAY_OPPONENT_TRADED_CARD, cardName);
                }
            }
            else if (card.IsMinion())
            {
                var atk = card.GetATK();
                var hp = card.GetHealth();

                if (isFriendlySide)
                {
                    play = Words.Format(WordKey.GAMEPLAY_PLAYER_SUMMONED_MINION_BIG_CARD, cardName, atk, hp, cardText);
                }
                else
                {
                    if (!CardWords.HasHiddenStats(card))
                    {
                        play = Words.Format(WordKey.GAMEPLAY_OPPONENT_SUMMONED_MINION_BIG_CARD, cardName, atk, hp, cardText);
                    }
                    else
                    {
                        // e.g. BoH Valeera 08 (Silent Shadows)
                        play = Words.Format(WordKey.GAMEPLAY_OPPONENT_SUMMONED_MINION_BIG_CARD, cardName, "", "", cardText);
                    }
                }
            }
            else if ((card.IsSpell() && !card.IsSecret()) || card.IsHero())
            {
                if (isFriendlySide)
                {
                    play = Words.Format(WordKey.GAMEPLAY_PLAYER_PLAYED_CARD_BIG_CARD, cardName, cardText);
                }
                else
                {
                    play = Words.Format(WordKey.GAMEPLAY_OPPONENT_PLAYED_CARD_BIG_CARD, cardName, cardText);
                }
            }
            else if (card.IsHeroPower()) // This is tricky as it would fire after ptldescriber + we probably don't want to repeat this all the time
            {
                // (Hero powers are short, so their text is read each time)

                if (isFriendlySide)
                {
                    play = Words.Format(WordKey.GAMEPLAY_PLAYER_USED_HERO_POWER_BIG_CARD, cardName, cardText);
                }
                else
                {
                    play = Words.Format(WordKey.GAMEPLAY_OPPONENT_USED_HERO_POWER_BIG_CARD, cardName, cardText);
                }
            }
            else if (card.IsWeapon())
            {
                var atk = card.GetATK();
                var durability = card.GetHealth();

                if (isFriendlySide)
                {
                    play = Words.Format(WordKey.GAMEPLAY_PLAYER_EQUIPPED_WEAPON_BIG_CARD, cardName, atk, durability, cardText);
                }
                else
                {
                    play = Words.Format(WordKey.GAMEPLAY_OPPONENT_EQUIPPED_WEAPON_BIG_CARD, cardName, atk, durability, cardText);
                }
            }
            else if (card.IsSecret())
            {
                if (isFriendlySide)
                {
                    play = Words.Format(WordKey.GAMEPLAY_PLAYER_CAST_SECRET_BIG_CARD, cardName, cardText);
                }
                else
                {
                    var cardClass = GameStrings.GetClassName(card.GetClass());
                    play = Words.Format(WordKey.GAMEPLAY_OPPONENT_CAST_SECRET, cardClass);
                }
            }
            else if (card.GetCardType() == TAG_CARDTYPE.ENCHANTMENT)
            {
                if (isFriendlySide)
                {
                    play = Words.Format(WordKey.GAMEPLAY_PLAYER_PLAYED_CARD_BIG_CARD, cardName, cardText);
                }
                else
                {
                    play = Words.Format(WordKey.GAMEPLAY_OPPONENT_PLAYED_CARD_BIG_CARD, cardName, cardText);
                }
            }
            else if (card.IsLocation())
            {
                var durability = card.GetHealth();
                if (isFriendlySide)
                {
                    play = Words.Format(WordKey.GAMEPLAY_PLAYER_PLAYED_LOCATION_BIG_CARD, cardName, durability, cardText);
                }
                else
                {
                    play = Words.Format(WordKey.GAMEPLAY_OPPONENT_PLAYED_LOCATION_BIG_CARD, cardName, durability, cardText);
                }
            }

            else
            {
                ModLog.Debug($"GetBigCardPlayedText unknown type: {card.GetName()} / type = {card.GetCardType()}");
                return "";
            }

            return WithDetails(card, play);
        }

        private string GetBigCardTriggeredText(Entity card)
        {
            if (FaceDownAction(card) is string action) return action;
            var cardName = GetEntityName(card);
            var cardText = ShownText(card);
            string play;

            if (card.IsControlledByFriendlySidePlayer())
            {
                // This might be the one that shows up for things like random spells and whatnot - confirm this
                play = Words.Format(WordKey.GAMEPLAY_PLAYER_CARD_TRIGGERED, cardName);
            }
            else
            {
                play = Words.Format(WordKey.GAMEPLAY_OPPONENT_CARD_TRIGGERED_BIG_CARD, cardName, cardText);
            }

            return play;
        }

        // The game goes on while these are said (what happens next is said after them: TaskListNarration waits for that)
        private static void Say(string play)
        {
            Ui.OutputAndWait(play, null, null);
            PlayHistory.Get().AddEntry(play);
        }

        internal void OnBigCardPlayed(PowerTaskList taskList, Entity card, Entity transformed = null)
        {
            if (taskList == null)
            {
                ModLog.Detail($"OnBigCardPlayed called with null taskList");
            }

            // (Splendiferous Whizbang shows its deck as part of its own start of game trigger, which is already marked
            // as described)
            if (card == null || (taskList != null && m_describedTaskLists.Contains(taskList) && !taskList.IsTriggerBlock()))
            {
                return;
            }

            var text = GetBigCardPlayedText(card, taskList);

            if (text.Length == 0)
            {
                return;
            }

            if (transformed != null && !transformed.IsHidden() && !card.IsSecret() && !transformed.IsSecret() &&
                FaceDownAction(card) == null && !string.IsNullOrEmpty(transformed.GetCardId()) &&
                transformed.GetCardId() != card.GetCardId())
            {
                var result = GetEntityName(transformed);
                if (!CardWords.HasHiddenStats(transformed) && (transformed.IsMinion() || transformed.IsWeapon()))
                    result += $" {transformed.GetATK()}/{transformed.GetHealth()}";
                text = SpokenText.CombineSentences(text, Text.Get("ACCESSIBILITY_REWRITE_PLAY_TRANSFORMED", "It became {0}", result));
                text = SpokenText.CombineSentences(text, ShownText(transformed) ?? "");
            }
            m_describedTaskLists.Add(taskList);
            Say(text);
        }

        internal void OnBigCardTriggered(PowerTaskList taskList, Entity card)
        {
            if (taskList == null)
            {
                ModLog.Detail($"OnBigCardTriggered called with null curTaskList - dropping");
            }

            if (card == null || m_describedTaskLists.Contains(taskList))
            {
                return;
            }

            // Some triggers (e.g. Battlegrounds Hero Powers in shop phase) are annoying
            if (!ShouldOutputTrigger(card))
            {
                return;
            }

            var text = GetBigCardTriggeredText(card);

            if (text.Length == 0)
            {
                return;
            }

            m_describedTaskLists.Add(taskList);
            Say(text);
        }

        internal string OnFatigue(PowerTaskList taskList)
        {
            var source = taskList.GetSourceEntity();

            if (source == null)
            {
                ModLog.Debug("Fatigue had null source");
                return null;
            }

            var side = source.GetControllerSide();
            string play;

            if (side == Player.Side.FRIENDLY)
            {
                play = Words.Get(WordKey.GAMEPLAY_PLAYER_DREW_CARD_FROM_EMPTY_DECK);
            }
            else
            {
                play = Words.Get(WordKey.GAMEPLAY_OPPONENT_DREW_CARD_FROM_EMPTY_DECK);
            }

            return play;
        }

        internal List<string> OnCardsBurned(List<Entity> burnedCards, PowerTaskList taskList = null)
        {
            var ret = new List<string>();

            // A card that draws from the other player's deck (its text says "opponent's deck"), if one caused this
            Entity stealer = null;
            for (var list = taskList; list != null && stealer == null; list = list.GetParent())
            {
                var source = list.GetSourceEntity(warnIfNull: false);
                var text = source?.GetEntityDef()?.GetCardTextInHand();
                if (text != null && text.IndexOf("opponent's deck", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    stealer = source;
                }
            }

            foreach (var card in burnedCards)
            {
                var cardName = GetEntityName(card);
                string play;

                if (stealer != null && stealer.GetControllerId() != card.GetControllerId())
                {
                    play = stealer.IsControlledByFriendlySidePlayer()
                        ? Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_DREW_FROM_OPPONENTS_DECK_BURNED", "You drew {0} from your opponent's deck, but it burned", cardName)
                        : Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_OPPONENT_DREW_FROM_YOUR_DECK_BURNED", "Your opponent drew {0} from your deck, but it burned", cardName);
                }
                else if (card.IsControlledByFriendlySidePlayer())
                {
                    play = Words.Format(WordKey.GAMEPLAY_PLAYER_DREW_CARD_BUT_BURNED, cardName);
                }
                else
                {
                    play = Words.Format(WordKey.GAMEPLAY_OPPONENT_DREW_CARD_BUT_BURNED, cardName);
                }

                ret.Add(play);
            }

            return ret;
        }

        internal void OnAttack(PowerTaskList taskList)
        {
            if (MatchGame.IsPlayingBattlegrounds())
            {
                BattlegroundsOnAttack(taskList);
            }
            else
            {
                NormalOnAttack(taskList);
            }
        }

        // The game caches a missing attacker or defender at launch. At task end the actual attack tags
        // can identify them again. The block's target alone is unsafe because an attack can be redirected.
        internal static Entity AttackParticipant(PowerTaskList taskList, GAME_TAG role)
        {
            var entity = role == GAME_TAG.ATTACKING ? taskList.GetAttacker() : taskList.GetDefender();
            if (entity != null || !MatchGame.IsPlayingBattlegrounds()) return entity;
            foreach (var task in taskList.GetTaskList())
            {
                if (task.GetPower() is Network.HistTagChange change && change.Tag == (int)role && change.Value == 1)
                    return GameState.Get().GetEntity(change.Entity);
            }
            return null;
        }

        internal void BattlegroundsOnAttack(PowerTaskList taskList)
        {
            if (BattlegroundsGame.IsCombatPhase())
            {
                if (AttackParticipant(taskList, GAME_TAG.ATTACKING)?.IsHero() == true)
                {
                    TaskListNarration.Get().OnBattlegroundsHeroAttackPhase();
                }
                else if (BattlegroundsGame.NarrateAttacks())
                {
                    NormalOnAttack(taskList);
                }
            }
            else
            {
                NormalOnAttack(taskList);
            }
        }

        private void NormalOnAttack(PowerTaskList taskList)
        {
            var text = GetAttackText(taskList);

            if (text != null)
            {
                Say(text);
            }
        }

        internal string GetAttackText(PowerTaskList taskList)
        {
            if (m_describedTaskLists.Contains(taskList))
            {
                return null;
            }

            var attacker = AttackParticipant(taskList, GAME_TAG.ATTACKING);
            var defender = AttackParticipant(taskList, GAME_TAG.DEFENDING);
            var proposedDefender = taskList.GetProposedDefender();

            // LaunchAttack can run before both entities exist. Leave the list for the task-end fallback then.
            if (attacker == null || defender == null)
            {
                return null;
            }

            m_describedTaskLists.Add(taskList);

            // An attack with an effect of its own (Rally, "whenever this attacks") reaches the game in two parts of one
            // block: the attack proposed, then, after the effect, the attack itself (PowerTaskList.DetermineAttackType),
            // and the game launches both. It's said once, when it's proposed; a different target is still said, and
            // so is any attack of another block (after a proposed attack was called off).
            var attackType = taskList.GetAttackType();
            int origin = taskList.GetOrigin()?.GetId() ?? 0;
            bool saidWhenProposed = attackType == AttackType.REGULAR && origin == m_proposedOrigin
                && attacker.GetEntityId() == m_proposedAttacker && defender.GetEntityId() == m_proposedDefender;
            bool proposed = attackType == AttackType.PROPOSED;
            m_proposedOrigin = proposed ? origin : 0;
            m_proposedAttacker = proposed ? attacker.GetEntityId() : 0;
            m_proposedDefender = proposed ? defender.GetEntityId() : 0;
            if (saidWhenProposed)
            {
                return null;
            }

            if (MatchGame.IsPlayingBattlegrounds() &&
                (attacker.IsHero() || !BattlegroundsGame.NarrateAttacks()))
            {
                return null;
            }

            string play;

            if (proposedDefender != null && proposedDefender.GetEntityId() != defender.GetEntityId())
            {
                var attackerName = GetFullNameInZone(attacker);
                var proposedDefenderName = GetFullNameInZone(proposedDefender);
                var defenderName = GetFullNameInZone(defender);

                play = Words.Format(WordKey.GAMEPLAY_ENTITY_ATTACKED_OTHER, attackerName, proposedDefenderName, defenderName);
            }
            else
            {
                var attackerName = GetFullNameInZone(attacker);
                var defenderName = GetFullNameInZone(defender);

                play = Words.Format(WordKey.GAMEPLAY_ENTITY_ATTACKED, attackerName, defenderName);
            }

            return play;
        }
    }
}
