using System.Collections;
using UnityEngine;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The spoken walkthrough of the three tutorial fights. Each part runs at the end of the game's script for a turn, a
    // mission event or a played card (TutorialHooks.cs), in the same coroutine, so the game waits for it. The pauses
    // are in real seconds: the game's own clock can run faster than the speech.
    internal static class TutorialFights
    {
        private static void Speak(WordKey key) => Speak(Words.Get(key));

        private static void Speak(WordKey key, params object[] args) => Speak(Words.Format(key, args));

        internal static void Speak(string text) => Ui.Output(MatchPlay.Get(), text);

        private static void SpeakAndSetHelp(WordKey key)
        {
            string text = Words.Get(key);
            Speak(text);
            Ui.OverrideHelpSpeech(text);
        }

        private static void SpeakAndSetHelp(WordKey key, params object[] args)
        {
            string text = Words.Format(key, args);
            Speak(text);
            Ui.OverrideHelpSpeech(text);
        }

        // The first fight: what it waits for (reset for each game)
        internal static bool m_waitingForCardRead;
        internal static bool m_waitingForMinionSummoned;
        internal static bool m_waitingForMinionKilled;
        internal static bool m_waitingForOpponentHeroAttacked;
        private static bool m_hasSeenChargeHint;
        // The second fight: the Frostwolf Warlord's taunt help, once
        private static bool m_hasSpokenTauntHelp;

        internal static void Reset()
        {
            FinishGarroshIntro();
            m_waitingForCardRead = m_waitingForMinionSummoned = m_waitingForMinionKilled = m_waitingForOpponentHeroAttacked = false;
            m_hasSeenChargeHint = m_hasSpokenTauntHelp = false;
        }

        // ---------- Tutorial_Fight_001 (Rexxar) ----------

        // The end of HandleStartOfTurnWithTiming's case for this turn
        internal static IEnumerator Fight1StartOfTurn(int turn)
        {
            switch (turn)
            {
                case 1:
                    return Fight1Turn1();
                case 3:
                    return Fight1Turn3();
                case 5:
                    return Fight1Turn5();
            }
            return null;
        }

        private static IEnumerator Fight1Turn1()
        {
            Speak(WordKey.TUTORIAL_HOGGER_2_0); // When a turn starts, you always begin by drawing a card from your deck. Let's see the one we just drew
            SpeakAndSetHelp(WordKey.TUTORIAL_HOGGER_2_1, KeyBinding.SEE_PLAYER_HAND);   // Press C to look at the cards in your hand

            var ManaWyrm = GameState.Get().GetFriendlySidePlayer().GetHandZone().GetFirstCard();
            CardItem manaWyrmItem = null;
            bool waitingForCardSelected = true;

            MatchPlay.Get().RegisterCardSelectedListener(ManaWyrm, delegate (CardItem ac)
            {
                manaWyrmItem = ac;
                waitingForCardSelected = false;
            });
            yield return new WaitWhile(() => waitingForCardSelected);
            yield return new WaitForSecondsRealtime(3f);

            SpeakAndSetHelp(WordKey.GAMEPLAY_READ_CARD_HELP);   // Use the up and down arrow keys to read this card
            m_waitingForCardRead = true;
            manaWyrmItem.RegisterFinishReadListener(delegate
            {
                m_waitingForCardRead = false;
            });
            yield return new WaitWhile(() => m_waitingForCardRead);
            yield return new WaitForSecondsRealtime(1f);

            Speak(WordKey.NEW_TUTORIAL_REXXAR_2_2); // Ok, so... This card is a minion named Mana Wyrm
            Speak(WordKey.TUTORIAL_HOGGER_2_2B);    // Minions are creatures that you can summon onto the battlefield to fight for your Hero
            Speak(WordKey.NEW_TUTORIAL_REXXAR_2_2D);    // This one has 1 attack and 2 health
            Speak(WordKey.TUTORIAL_HOGGER_2_3); // Let's start by summoning this minion
            Speak(WordKey.TUTORIAL_HOGGER_2_4, KeyBinding.CONFIRM); // Press Enter to do so
            Ui.OverrideHelpSpeech(Words.Format(WordKey.GAMEPLAY_PRESS_ENTER_TO_SUMMON_THIS_MINION, KeyBinding.CONFIRM));

            bool waitingForStartSummon = true;
            MatchPlay.Get().RegisterSummoningCardListener(ManaWyrm, delegate
            {
                waitingForStartSummon = false;
            });
            yield return new WaitWhile(() => waitingForStartSummon);
            yield return new WaitForSecondsRealtime(1f);

            SpeakAndSetHelp(WordKey.TUTORIAL_HOGGER_2_5, KeyBinding.CONFIRM, KeyBinding.BACK);  // Press Enter to confirm or Backspace to cancel
            m_waitingForMinionSummoned = true;
            yield return new WaitWhile(() => m_waitingForMinionSummoned);
            yield return new WaitForSecondsRealtime(1f);
            Speak(WordKey.TUTORIAL_HOGGER_2_6); // Minions must wait a turn to attack once they're summoned, so we have nothing left to do
            SpeakAndSetHelp(WordKey.GAMEPLAY_END_TURN_HELP, KeyBinding.END_TURN);   // Press E to end your turn
        }

        private static IEnumerator Fight1Turn3()
        {
            Speak(WordKey.NEW_TUTORIAL_REXXAR_4_0); // You've got another card! Can you find out what it does?
            Ui.OverrideHelpSpeech(Words.Format(WordKey.GAMEPLAY_SEE_PLAYER_HAND_HELP, KeyBinding.SEE_PLAYER_HAND));
            bool waitingForArcaneBoltRead = true;
            MatchPlay.Get().RegisterCardSelectedListener(GameState.Get().GetFriendlySidePlayer().GetHandZone().GetFirstCard(), delegate (CardItem ac)
            {
                Ui.OverrideHelpSpeech(Words.Get(WordKey.GAMEPLAY_READ_CARD_HELP));
                ac.RegisterFinishReadListener(delegate
                {
                    waitingForArcaneBoltRead = false;
                });
            });
            yield return new WaitWhile(() => waitingForArcaneBoltRead);
            yield return new WaitForSecondsRealtime(1f);

            Speak(WordKey.NEW_TUTORIAL_REXXAR_4_1, KeyBinding.CONFIRM); // This spell is perfect for dealing with Huffer! Press enter to play it
            Ui.OverrideHelpSpeech(Words.Format(WordKey.GAMEPLAY_PLAY_CARD_HELP, KeyBinding.CONFIRM));
            yield return new WaitUntil(GameState.Get().IsInTargetMode);
            yield return new WaitForSecondsRealtime(1f);
            Speak(WordKey.NEW_TUTORIAL_REXXAR_4_2, KeyBinding.CONFIRM); // Select the enemy minion and press enter to target it
            Ui.OverrideHelpSpeech(Words.Format(WordKey.NEW_TUTORIAL_REXXAR_4_2_HELP, KeyBinding.SEE_OPPONENT_MINIONS, KeyBinding.CONFIRM));
            m_waitingForMinionKilled = true;
            yield return new WaitWhile(() => m_waitingForMinionKilled);
            Ui.ResetHelpSpeech();
            yield return new WaitForSecondsRealtime(3f);

            Speak(WordKey.TUTORIAL_NICE_JOB);
            Speak(WordKey.NEW_TUTORIAL_REXXAR_4_3); // Now, let's learn how to check your health
            SpeakAndSetHelp(WordKey.GAMEPLAY_SEE_PLAYER_HERO_HELP, KeyBinding.SEE_PLAYER_HERO);
            bool waitingForFriendlyHeroSelected = true;
            bool waitingForFriendlyHeroRead = true;
            MatchPlay.Get().RegisterCardSelectedListener(GameState.Get().GetFriendlySidePlayer().GetHeroCard(), delegate (CardItem ac)
            {
                waitingForFriendlyHeroSelected = false;
                ac.RegisterFinishReadListener(delegate
                {
                    waitingForFriendlyHeroRead = false;
                });
            });
            yield return new WaitWhile(() => waitingForFriendlyHeroSelected);
            yield return new WaitForSecondsRealtime(1f);

            SpeakAndSetHelp(WordKey.TUTORIAL_HOGGER_3_2);   // Use the up and down arrow keys to read your hero card
            yield return new WaitWhile(() => waitingForFriendlyHeroRead);
            yield return new WaitForSecondsRealtime(1f);
            Speak(WordKey.NEW_TUTORIAL_REXXAR_4_5); // If your Hero runs out of health, you lose
            Speak(WordKey.TUTORIAL_HOGGER_3_4, KeyBinding.SEE_OPPONENT_HERO);   // Let's look at your opponent's hero now. Press F
            Ui.OverrideHelpSpeech(Words.Format(WordKey.GAMEPLAY_SEE_OPPONENT_HERO_HELP, KeyBinding.SEE_OPPONENT_HERO));
            bool waitingForOpponentHeroSelected = true;
            bool waitingForOpponentHeroRead = true;
            MatchPlay.Get().RegisterCardSelectedListener(GameState.Get().GetOpposingSidePlayer().GetHeroCard(), delegate (CardItem ac)
            {
                waitingForOpponentHeroSelected = false;
                ac.RegisterFinishReadListener(delegate
                {
                    waitingForOpponentHeroRead = false;
                });
            });
            yield return new WaitWhile(() => waitingForOpponentHeroSelected);
            yield return new WaitForSecondsRealtime(1f);

            Speak(WordKey.TUTORIAL_HOGGER_3_5); // Can you find how much health he has?
            Ui.OverrideHelpSpeech(Words.Get(WordKey.TUTORIAL_HOGGER_3_5_HELP));
            yield return new WaitWhile(() => waitingForOpponentHeroRead);
            yield return new WaitForSecondsRealtime(1f);
            Speak(WordKey.TUTORIAL_HOGGER_3_6); // Once your opponent's Hero runs out of health, you win
            Ui.ResetHelpSpeech();
            yield return new WaitForSecondsRealtime(3f);

            Speak(WordKey.NEW_TUTORIAL_REXXAR_4_9, KeyBinding.CONFIRM); // Your mana wyrm is now ready to attack. Select it and press enter.
            Ui.OverrideHelpSpeech(Words.Format(WordKey.TUTORIAL_HOGGER_4_11_HELP, KeyBinding.SEE_PLAYER_MINIONS, KeyBinding.CONFIRM));
            yield return new WaitUntil(GameState.Get().IsInTargetMode);
            yield return new WaitForSecondsRealtime(1f);
            Speak(WordKey.NEW_TUTORIAL_REXXAR_4_10);    // Can you attack your opponent's hero?
            Ui.OverrideHelpSpeech(Words.Format(WordKey.NEW_TUTORIAL_REXXAR_4_10_HELP, KeyBinding.SEE_OPPONENT_HERO, KeyBinding.CONFIRM));
            m_waitingForOpponentHeroAttacked = true;
            yield return new WaitWhile(() => m_waitingForOpponentHeroAttacked);
            yield return new WaitForSecondsRealtime(3f);
            Speak(WordKey.TUTORIAL_NICE_ONE);
            Speak(WordKey.NEW_TUTORIAL_REXXAR_4_11);    // Remember how to end your turn?
            Ui.OverrideHelpSpeech(Words.Format(WordKey.GAMEPLAY_END_TURN_HELP, KeyBinding.END_TURN));
        }

        private static IEnumerator Fight1Turn5()
        {
            Speak(WordKey.TUTORIAL_HOGGER_6_1); // Looks like you got another minion
            Speak(WordKey.TUTORIAL_HOGGER_6_2); // This means you have two possible options right now
            Speak(WordKey.NEW_TUTORIAL_REXXAR_6_3); // You can either summon the minion you just got, or use the one you already have on the batlefield to launch an attack
            Speak(WordKey.TUTORIAL_HOGGER_6_4, KeyBinding.SEE_PLAYER_HAND, KeyBinding.SEE_PLAYER_MINIONS);  // One way to do this would be using keys such as C to look at your hand or B to look at your summoned minions
            Speak(WordKey.TUTORIAL_HOGGER_6_5); // However, there's an easier way to do it
            SpeakAndSetHelp(WordKey.TUTORIAL_HOGGER_6_6, KeyBinding.READ_NEXT_VALID_ITEM);  // Press tab

            bool waitingForArcaneServantSelected = true;
            Card arcaneServant = GameState.Get().GetFriendlySidePlayer().GetHandZone().GetFirstCard();
            MatchPlay.Get().RegisterCardSelectedListener(arcaneServant, delegate (CardItem ac)
            {
                waitingForArcaneServantSelected = false;
            });
            yield return new WaitWhile(() => waitingForArcaneServantSelected);
            yield return new WaitForSecondsRealtime(3f);

            Speak(WordKey.TUTORIAL_HOGGER_6_7); // You're now looking at your first option, which would be to summon the minion you just got
            Speak(WordKey.TUTORIAL_HOGGER_6_8, KeyBinding.READ_NEXT_VALID_ITEM);    // Try pressing tab again
            bool waitingForManaWyrmSelected = true;
            MatchPlay.Get().RegisterCardSelectedListener(GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone().GetFirstCard(), delegate (CardItem ac)
            {
                waitingForManaWyrmSelected = false;
            });
            yield return new WaitWhile(() => waitingForManaWyrmSelected);
            yield return new WaitForSecondsRealtime(3f);

            Speak(WordKey.NEW_TUTORIAL_REXXAR_6_9); // You're now looking at your second option, which would be to attack with the minion you have on the battlefield
            Speak(WordKey.TUTORIAL_HOGGER_6_10, KeyBinding.READ_NEXT_VALID_ITEM);   // You can always use tab to go through your valid options, so make sure to remember this key!
            Ui.ResetHelpSpeech();
            yield return new WaitForSecondsRealtime(3f);

            Speak(WordKey.TUTORIAL_HOGGER_6_12);    // Alright. Let's begin by summoning the minion we just got
            bool waitingForSummoningMinion = true;
            Ui.OverrideHelpSpeech(Words.Format(WordKey.TUTORIAL_HOGGER_6_12_HELP, KeyBinding.READ_NEXT_VALID_ITEM, KeyBinding.SEE_PLAYER_HAND, KeyBinding.CONFIRM));
            MatchPlay.Get().RegisterSummoningCardListener(arcaneServant, delegate
            {
                waitingForSummoningMinion = false;
                Ui.ResetHelpSpeech();
            });
            yield return new WaitWhile(() => waitingForSummoningMinion);
            yield return new WaitForSecondsRealtime(1f);
            Speak(WordKey.TUTORIAL_HOGGER_4_2); // When you already have minions on the battlefield, you can use the left and right arrow keys to select where the new minion will be placed
            m_waitingForMinionSummoned = true;
            yield return new WaitWhile(() => m_waitingForMinionSummoned);
            yield return new WaitForSecondsRealtime(3f);

            Speak(WordKey.TUTORIAL_HOGGER_6_13);    // Let's try to attack with our other minion now
            Ui.OverrideHelpSpeech(Words.Format(WordKey.TUTORIAL_HOGGER_6_13_HELP, KeyBinding.READ_NEXT_VALID_ITEM, KeyBinding.SEE_PLAYER_MINIONS, KeyBinding.CONFIRM));
            m_waitingForOpponentHeroAttacked = true;
            yield return new WaitWhile(() => m_waitingForOpponentHeroAttacked);
            Ui.ResetHelpSpeech();
            yield return new WaitForSecondsRealtime(3f);

            Speak(WordKey.TUTORIAL_HOGGER_8_1); // I'll let you continue playing by yourself. Just let me know if you need anything
        }

        // After the game's own response to a played card
        internal static IEnumerator Fight1CardPlayed(Entity entity)
        {
            if (entity.GetCardId() == "TUTR_NEW1_034")
            {
                return DoBattlefieldTutorial(entity.GetCard());
            }
            if (entity.GetCardId() == "TUTR_CS2_171t2" && !m_hasSeenChargeHint)
            {
                return DoChargeHint();
            }
            return null;
        }

        private static IEnumerator DoBattlefieldTutorial(Card huffer)
        {
            GameState.Get().SetBusy(busy: true);
            yield return new WaitForSecondsRealtime(1f);
            Speak(WordKey.NEW_TUTORIAL_REXXAR_3_0); // Your opponent has summoned a minion of his own
            Speak(WordKey.TUTORIAL_HOGGER_4_5); // Let's learn how to navigate the battlefield
            Speak(WordKey.NEW_TUTORIAL_REXXAR_3_2, KeyBinding.SEE_OPPONENT_MINIONS);    // Press G to look at your opponent's minions
            Ui.OverrideHelpSpeech(Words.Format(WordKey.NEW_TUTORIAL_REXXAR_3_2, KeyBinding.SEE_OPPONENT_MINIONS));
            bool waitingForHufferSelected = true;
            CardItem hufferItem = null;
            MatchPlay.Get().RegisterCardSelectedListener(huffer, delegate (CardItem ac)
            {
                waitingForHufferSelected = false;
                hufferItem = ac;
            });
            yield return new WaitWhile(() => waitingForHufferSelected);
            Ui.ResetHelpSpeech();
            yield return new WaitForSecondsRealtime(3f);

            Speak(WordKey.TUTORIAL_HOGGER_4_9); // Can you read this minion by yourself?
            Ui.OverrideHelpSpeech(Words.Get(WordKey.GAMEPLAY_READ_CARD_HELP));
            bool waitingForCardRead = true;
            hufferItem.RegisterFinishReadListener(delegate
            {
                waitingForCardRead = false;
            });
            yield return new WaitWhile(() => waitingForCardRead);
            Ui.ResetHelpSpeech();
            yield return new WaitForSecondsRealtime(1f);

            Speak(WordKey.NEW_TUTORIAL_REXXAR_3_4, KeyBinding.SEE_PLAYER_MINIONS);  // Now let's look at your minions. Press B to do so
            Ui.OverrideHelpSpeech(Words.Format(WordKey.NEW_TUTORIAL_REXXAR_3_4, KeyBinding.SEE_PLAYER_MINIONS));
            bool waitingForManaWyrmSelected = true;
            MatchPlay.Get().RegisterCardSelectedListener(GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone().GetFirstCard(), delegate (CardItem ac)
            {
                waitingForManaWyrmSelected = false;
            });
            yield return new WaitWhile(() => waitingForManaWyrmSelected);
            Ui.ResetHelpSpeech();
            yield return new WaitForSecondsRealtime(3f);
            Speak(WordKey.NEW_TUTORIAL_REXXAR_3_5); // When there is more than one minion, you can use the left and right arrow keys to move between them
            yield return new WaitForSecondsRealtime(3f);
            Speak(WordKey.TUTORIAL_HOGGER_3_7); // Let's carry on
            GameState.Get().SetBusy(busy: false);
        }

        private static IEnumerator DoChargeHint()
        {
            GameState.Get().SetBusy(busy: true);
            yield return new WaitForSecondsRealtime(1f);
            Speak(WordKey.NEW_TUTORIAL_REXXAR_7_0);
            yield return new WaitForSecondsRealtime(3f);
            m_hasSeenChargeHint = true;
            GameState.Get().SetBusy(busy: false);
        }

        // ---------- Tutorial_Fight_002 (Garrosh) ----------

        // Mission event 651: the hero power (its popup is left out, TutorialHooks.cs)
        internal static void Fight2HeroPower()
        {
            Speak(WordKey.TUTORIAL_HEMET_HERO_POWER_HELP);  // From now on, your Hero and your opponent's Hero will normally have a Hero Power
            Speak(WordKey.TUTORIAL_HEMET_HERO_POWER_HELP_B);    // Every Hero has its own Hero Power and you can use it once per turn
            Speak(WordKey.TUTORIAL_HEMET_HERO_POWER_HELP_C, KeyBinding.SEE_PLAYER_HERO_POWER, KeyBinding.SEE_OPPONENT_HERO_POWER);
        }

        // The first turn: after the mana popup
        internal static void Fight2SeeMana()
        {
            Speak(WordKey.TUTORIAL_MILLHOUSE_SEE_MANA_HELP, KeyBinding.SEE_PLAYER_MANA);
        }

        // The opponent's Frostwolf Warlord, the first time
        internal static IEnumerator Fight2CardPlayed(Entity entity)
        {
            if (entity.GetCardId() != "TUTR_OG_218" || m_hasSpokenTauntHelp)
            {
                return null;
            }
            m_hasSpokenTauntHelp = true;
            return Fight2TauntHelp();
        }

        private static IEnumerator Fight2TauntHelp()
        {
            GameState.Get().SetBusy(busy: true);
            yield return new WaitForSecondsRealtime(3f);
            Speak(WordKey.NEW_TUTORIAL_GARROSH_TAUNT_HELP); // This frostwolf warmaster your opponent just summoned has an ability named Taunt
            Speak(WordKey.TUTORIAL_MUKLA_TAUNT_HELP_B); // Minions with Taunt must always be killed before you can attack anyone else
            Speak(WordKey.TUTORIAL_MUKLA_TAUNT_HELP_C); // Taunt is an important ability as it can be used to protect your Hero
            yield return new WaitForSecondsRealtime(7f);
            GameState.Get().SetBusy(busy: false);
        }

        // Skip can arrive during the pause or while Enter belongs to this introduction.
        private static GameState s_garroshIntro;
        internal static bool InGarroshIntro => s_garroshIntro != null;

        internal static void FinishGarroshIntro()
        {
            Ui.ClearForcedKey(FinishGarroshIntro);
            var state = s_garroshIntro;
            s_garroshIntro = null;
            if (state != null && state == GameState.Get()) state.SetBusy(busy: false);
        }

        internal static IEnumerator DoGarroshIntro()
        {
            var state = GameState.Get();
            s_garroshIntro = state;
            state.SetBusy(busy: true);
            yield return new WaitForSecondsRealtime(10f);
            // The match cannot speak over a popup. Save the prompt for when it can be heard.
            while (Ui.HasFocusedUI && state == s_garroshIntro && state == GameState.Get()) yield return null;
            if (state == null || state != s_garroshIntro || state != GameState.Get()) yield break;
            Speak(WordKey.TUTORIAL_MUKLA_START);    // In this game, you'll see some cards with abilities you haven't seen before
            Speak(WordKey.TUTORIAL_MUKLA_START_B, KeyBinding.READ_TOOLTIP);  // If you run into something you don't understand when reading a card such as Charge or Taunt, press {0} to get more information
            Speak(WordKey.TUTORIAL_MUKLA_START_C, KeyBinding.CONFIRM);   // Press enter whenever you're ready to start
            Ui.WaitForForcedKey(KeyBinding.CONFIRM, FinishGarroshIntro);
        }

        // ---------- Tutorial_Fight_003 (the Lich King) ----------

        // After the game's own response to a played card: a weapon
        internal static IEnumerator Fight3CardPlayed(Entity entity)
        {
            return entity.GetCardType() == TAG_CARDTYPE.WEAPON ? Fight3Weapon() : null;
        }

        private static IEnumerator Fight3Weapon()
        {
            GameState.Get().SetBusy(busy: true);
            yield return new WaitForSecondsRealtime(3f);
            Speak(WordKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP);   // It looks like your opponent equipped a weapon
            Speak(WordKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_B); // Weapons are special cards which can be equipped by heroes
            Speak(WordKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_C); // Each weapon has some attack and some durability
            Speak(WordKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_D); // Once equipped, heroes can attack other characters during their turn
            Speak(WordKey.NEW_TUTORIAL_LICH_KING_WEAPON_EQUIPPED_HELP_E);   // Your opponent equipped Frostmourne, a weapon with 3 attack and 5 durability
            Speak(WordKey.NEW_TUTORIAL_LICH_KING_WEAPON_EQUIPPED_HELP_F);   // This means your opponent's Hero will have 3 attack during his turn, and will be able to attack any of your characters
            Speak(WordKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_G); // Mages don't often use weapons, but you'll be able to play with some later on once you've unlocked other classes
            Speak(WordKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_H, KeyBinding.SEE_PLAYER_WEAPON, KeyBinding.SEE_OPPONENT_WEAPON);   // You can press W at any time to see your weapon or Shift+W to see your opponent's one
            yield return new WaitForSecondsRealtime(17f);
            GameState.Get().SetBusy(busy: false);
        }
    }
}
