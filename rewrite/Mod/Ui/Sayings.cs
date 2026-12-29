using System;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A message with the keys it names, put into words when it's said (the player's language and phrases can change
    // meanwhile). The tutorial's lines and the help of a match are kept as these.
    internal sealed class Saying
    {
        private readonly WordKey m_key;
        private readonly object[] m_args;

        internal Saying(WordKey key, params object[] args)
        {
            m_key = key;
            m_args = args;
        }

        internal string GetLocalizedText() => m_args.Length == 0 ? Words.Get(m_key) : Words.Format(m_key, m_args);
    }

    // What the mod says in many places: how to go on or back, the menus' positions and help, a match's help, and the
    // tutorial
    internal static class Sayings
    {
        internal static string PRESS_ENTER_TO_START => Words.Format(WordKey.PRESS_KEY_TO_START, KeyBinding.CONFIRM);
        internal static string PRESS_ENTER_TO_CONTINUE => Words.Format(WordKey.PRESS_KEY_TO_CONTINUE, KeyBinding.CONFIRM);
        internal static string PRESS_CONFIRM_ONCE_DONE => Words.Format(WordKey.PRESS_KEY_ONCE_DONE, KeyBinding.CONFIRM);
        internal static string PRESS_BACK_ONCE_DONE => Words.Format(WordKey.PRESS_KEY_ONCE_DONE, KeyBinding.BACK);
        internal static string PRESS_BACK_TO_GO_BACK => Words.Format(WordKey.PRESS_KEY_TO_GO_BACK, KeyBinding.BACK);

        private static string MENU_HELP_NO_BACK_BUTTON => Words.Format(WordKey.MENU_HELP_NO_BACK_BUTTON, KeyBinding.CONFIRM);
        private static string MENU_HELP_WITH_BACK_BUTTON => Words.Format(WordKey.MENU_HELP_WITH_BACK_BUTTON, KeyBinding.CONFIRM, KeyBinding.BACK);
        private static string MENU_HORIZONTAL_HELP_NO_BACK_BUTTON => Words.Format(WordKey.MENU_HORIZONTAL_HELP_NO_BACK_BUTTON, KeyBinding.CONFIRM);
        internal static string MENU_ACHIEVEMENT_HELP => Words.Format(WordKey.ACHIEVEMENT_LIST_HELP, KeyBinding.CONFIRM, KeyBinding.BACK, KeyBinding.READ_NEXT_VALID_MENU_OPTION);
        private static string MENU_HORIZONTAL_HELP_WITH_BACK_BUTTON => Words.Format(WordKey.MENU_HORIZONTAL_HELP_WITH_BACK_BUTTON, KeyBinding.CONFIRM, KeyBinding.BACK);
        internal static string MENU_HELP(bool hasBackButton) => hasBackButton ? MENU_HELP_WITH_BACK_BUTTON : MENU_HELP_NO_BACK_BUTTON;
        internal static string MENU_HORIZONTAL_HELP(bool hasBackButton) => hasBackButton ? MENU_HORIZONTAL_HELP_WITH_BACK_BUTTON : MENU_HORIZONTAL_HELP_NO_BACK_BUTTON;
        internal static string MENU_OPTION(string optionName, int optionNumber, int optionsCount) => Words.Format(WordKey.MENU_OPTION_FORMAT, optionName, optionNumber, optionsCount);
        internal static string MENU_NO_ITEMS_HELP => SpokenText.CombineSentences(CommonWords.MENU_NO_ITEMS, PRESS_BACK_TO_GO_BACK);
        internal static string OPTIONS_SCROLLBAR_STATE(float val) => $"{(int)Math.Round(val * 100)}";

        // F1 in a match
        internal static readonly Saying GAMEPLAY_SEE_PLAYER_HERO_HELP = new Saying(WordKey.GAMEPLAY_SEE_PLAYER_HERO_HELP, KeyBinding.SEE_PLAYER_HERO);
        internal static readonly Saying GAMEPLAY_SEE_OPPONENT_HERO_HELP = new Saying(WordKey.GAMEPLAY_SEE_OPPONENT_HERO_HELP, KeyBinding.SEE_OPPONENT_HERO);
        internal static readonly Saying GAMEPLAY_OPPONENT_TURN_VOICE = new Saying(WordKey.GAMEPLAY_OPPONENT_TURN);
        internal static readonly Saying GAMEPLAY_CONFIRM_END_TURN_HELP = new Saying(WordKey.GAMEPLAY_CONFIRM_END_TURN_HELP, KeyBinding.CONFIRM, KeyBinding.END_TURN);
        internal static readonly Saying GAMEPLAY_SEE_VALID_OPTIONS = new Saying(WordKey.GAMEPLAY_SEE_VALID_OPTIONS, KeyBinding.READ_NEXT_VALID_ITEM);
        internal static readonly Saying GAMEPLAY_SEE_PLAYER_HAND_HELP = new Saying(WordKey.GAMEPLAY_SEE_PLAYER_HAND_HELP, KeyBinding.SEE_PLAYER_HAND);
        internal static readonly Saying GAMEPLAY_COUNT_OPPONENT_HAND_HELP = new Saying(WordKey.GAMEPLAY_COUNT_OPPONENT_HAND_HELP, KeyBinding.SEE_OPPONENT_HAND);
        internal static readonly Saying GAMEPLAY_SEE_PLAYER_MINIONS_HELP = new Saying(WordKey.GAMEPLAY_SEE_PLAYER_MINIONS_HELP, KeyBinding.SEE_PLAYER_MINIONS);
        internal static readonly Saying GAMEPLAY_SEE_OPPONENT_MINIONS_HELP = new Saying(WordKey.GAMEPLAY_SEE_OPPONENT_MINIONS_HELP, KeyBinding.SEE_OPPONENT_MINIONS);
        internal static readonly Saying GAMEPLAY_SEE_PLAYER_SECRETS_HELP = new Saying(WordKey.GAMEPLAY_SEE_PLAYER_SECRETS_HELP, KeyBinding.SEE_PLAYER_SECRETS);
        internal static readonly Saying GAMEPLAY_COUNT_OPPONENT_SECRETS_HELP = new Saying(WordKey.GAMEPLAY_COUNT_OPPONENT_SECRETS_HELP, KeyBinding.SEE_OPPONENT_SECRETS);
        internal static readonly Saying GAMEPLAY_READ_PLAYER_HERO_POWER_HELP = new Saying(WordKey.GAMEPLAY_READ_PLAYER_HERO_POWER_HELP, KeyBinding.SEE_PLAYER_HERO_POWER);
        internal static readonly Saying GAMEPLAY_READ_OPPONENT_HERO_POWER_HELP = new Saying(WordKey.GAMEPLAY_READ_OPPONENT_HERO_POWER_HELP, KeyBinding.SEE_OPPONENT_HERO_POWER);
        internal static readonly Saying GAMEPLAY_COUNT_PLAYER_DECK_HELP = new Saying(WordKey.GAMEPLAY_COUNT_PLAYER_DECK_HELP, KeyBinding.SEE_PLAYER_DECK);
        internal static readonly Saying GAMEPLAY_COUNT_OPPONENT_DECK_HELP = new Saying(WordKey.GAMEPLAY_COUNT_OPPONENT_DECK_HELP, KeyBinding.SEE_OPPONENT_DECK);
        internal static readonly Saying GAMEPLAY_READ_PLAYER_MANA_HELP = new Saying(WordKey.GAMEPLAY_READ_PLAYER_MANA_HELP, KeyBinding.SEE_PLAYER_MANA);
        internal static readonly Saying GAMEPLAY_READ_OPPONENT_MANA_HELP = new Saying(WordKey.GAMEPLAY_READ_OPPONENT_MANA_HELP, KeyBinding.SEE_OPPONENT_MANA);
        internal static readonly Saying GAMEPLAY_READ_CARD_HELP = new Saying(WordKey.GAMEPLAY_READ_CARD_HELP);
        internal static readonly Saying GAMEPLAY_READ_CARD_TOOLTIP_HELP = new Saying(WordKey.GAMEPLAY_READ_CARD_TOOLTIP_HELP, KeyBinding.READ_TOOLTIP);
        internal static readonly Saying GAMEPLAY_PLAY_CARD_HELP = new Saying(WordKey.GAMEPLAY_PLAY_CARD_HELP, KeyBinding.CONFIRM);
        internal static readonly Saying GAMEPLAY_TRADE_CARD_HELP = new Saying(WordKey.GAMEPLAY_TRADE_CARD_HELP, KeyBinding.PERFORM_DECK_ACTION);
        internal static readonly Saying GAMEPLAY_FORGE_CARD_HELP = new Saying(WordKey.GAMEPLAY_FORGE_CARD_HELP, KeyBinding.PERFORM_DECK_ACTION);
        internal static readonly Saying GAMEPLAY_PREPARE_CARD_HELP = new Saying(WordKey.GAMEPLAY_PREPARE_CARD_HELP, KeyBinding.PERFORM_DECK_ACTION);
        internal static readonly Saying GAMEPLAY_SUMMON_MINION_HELP = new Saying(WordKey.GAMEPLAY_SUMMON_MINION_HELP, KeyBinding.CONFIRM);
        internal static readonly Saying GAMEPLAY_POSITION_LOCATION_HELP = new Saying(WordKey.GAMEPLAY_POSITION_LOCATION_HELP, KeyBinding.CONFIRM);
        internal static readonly Saying GAMEPLAY_CHOICE_MODE_HELP = new Saying(WordKey.GAMEPLAY_CHOICE_MODE_HELP, KeyBinding.CONFIRM, KeyBinding.READ_NEXT_VALID_ITEM);
        internal static readonly Saying GAMEPLAY_CHOOSE_TARGET_HELP = new Saying(WordKey.GAMEPLAY_CHOOSE_TARGET_HELP, KeyBinding.READ_NEXT_VALID_ITEM, KeyBinding.CONFIRM, KeyBinding.BACK);
        internal static readonly Saying GAMEPLAY_ATTACK_WITH_MINION_HELP = new Saying(WordKey.GAMEPLAY_ATTACK_WITH_MINION_HELP, KeyBinding.CONFIRM);
        internal static readonly Saying GAMEPLAY_ATTACK_WITH_HERO_HELP = new Saying(WordKey.GAMEPLAY_ATTACK_WITH_HERO_HELP, KeyBinding.CONFIRM);
        internal static readonly Saying GAMEPLAY_USE_HERO_POWER_HELP = new Saying(WordKey.GAMEPLAY_USE_HERO_POWER_HELP, KeyBinding.CONFIRM);
        internal static readonly Saying GAMEPLAY_OPEN_HISTORY_LOG_HELP = new Saying(WordKey.GAMEPLAY_OPEN_HISTORY_LOG_HELP, KeyBinding.SEE_HISTORY);
        internal static readonly Saying GAMEPLAY_READ_HISTORY_HELP = new Saying(WordKey.GAMEPLAY_READ_HISTORY_HELP, KeyBinding.BACK);
        internal static readonly Saying GAMEPLAY_END_TURN_HELP = new Saying(WordKey.GAMEPLAY_END_TURN_HELP, KeyBinding.END_TURN);

        // "Press Enter to confirm or Backspace to cancel", first said in the tutorial
        internal static readonly Saying TUTORIAL_HOGGER_2_5 = new Saying(WordKey.TUTORIAL_HOGGER_2_5, KeyBinding.CONFIRM, KeyBinding.BACK);

        // The first mulligan ever
        internal static readonly Saying IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME = new Saying(WordKey.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME);
        internal static readonly Saying IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_B = new Saying(WordKey.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_B);
        internal static readonly Saying IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_C = new Saying(WordKey.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_C, KeyBinding.READ_NEXT_VALID_ITEM);
        internal static readonly Saying IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_D = new Saying(WordKey.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_D, KeyBinding.MULLIGAN_MARK_CARD);
        internal static readonly Saying IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_E = new Saying(WordKey.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_E, KeyBinding.CONFIRM);
    }
}
