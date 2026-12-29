namespace HearthstoneAccess
{
    // Single words and short texts many screens use, put into words each time (the player's language and phrases)
    internal static class CommonWords
    {
        // Menus
        internal static string GAME_MENU_TITLE => Words.Get(WordKey.MENU_GAME_MENU_TITLE);
        internal static string OPTIONS_MENU_ADJUST_VOLUME => Words.Get(WordKey.OPTIONS_MENU_ADJUST_VOLUME);
        internal static string MENU_NO_ITEMS => Words.Get(WordKey.MENU_NO_ITEMS);

        // Hub
        internal static string HUB_MAIN_MENU_TITLE => Words.Get(WordKey.HUB_MAIN_MENU_TITLE);
        internal static string HUB_BATTLEGROUNDS_OPTION => Words.Get(WordKey.GLOBAL_BATTLEGROUNDS);
        internal static string HUB_TAVERN_BRAWL_OPTION => GameStrings.Get("GLOBAL_TAVERN_BRAWL");
        internal static string HUB_GAME_MODES_OPTION => Words.Get(WordKey.GLOBAL_GAME_MODES);
        internal static string HUB_MY_COLLECTION_OPTION => Words.Get(WordKey.GLOBAL_MY_COLLECTION);
        internal static string HUB_HELP_OPTION => Words.Get(WordKey.GLOBAL_HELP);

        // Global
        internal static string GLOBAL_GAME_LOADED => Words.Get(WordKey.GLOBAL_GAME_LOADED);
        internal static string GLOBAL_LOADING => Words.Get(WordKey.GLOBAL_LOADING);
        internal static string GLOBAL_PLEASE_WAIT => Words.Get(WordKey.GLOBAL_PLEASE_WAIT);
        internal static string GLOBAL_CARD => Words.Get(WordKey.GLOBAL_CARD);
        internal static string GLOBAL_CARD_PLURAL => Words.Get(WordKey.GLOBAL_CARD_PLURAL);
        internal static string GLOBAL_RECONNECTED => Words.Get(WordKey.GLOBAL_RECONNECTED);
        internal static string GLOBAL_OPTIONS => Words.Get(WordKey.GLOBAL_OPTIONS);
        internal static string GLOBAL_PRESS_ENTER_TO_CONFIRM_OR_BACKSPACE_TO_CANCEL => Sayings.TUTORIAL_HOGGER_2_5.GetLocalizedText();

        // Global keywords
        internal static string GLOBAL_TAUNT => Words.Get(WordKey.GLOBAL_TAUNT);
        internal static string GLOBAL_DEATHRATTLE => Words.Get(WordKey.GLOBAL_DEATHRATTLE);
        internal static string GLOBAL_BATTLECRY => Words.Get(WordKey.GLOBAL_BATTLECRY);
        internal static string GLOBAL_CHARGE => Words.Get(WordKey.GLOBAL_CHARGE);
        internal static string GLOBAL_LIFESTEAL => Words.Get(WordKey.GLOBAL_LIFESTEAL);
        internal static string GLOBAL_RUSH => Words.Get(WordKey.GLOBAL_RUSH);
        internal static string GLOBAL_WINDFURY => Words.Get(WordKey.GLOBAL_WINDFURY);
        internal static string GLOBAL_DIVINE_SHIELD => Words.Get(WordKey.GLOBAL_DIVINE_SHIELD);
        internal static string GLOBAL_FREEZE => Words.Get(WordKey.GLOBAL_FREEZE);
        internal static string GLOBAL_FROZEN => Words.Get(WordKey.GLOBAL_FROZEN);
        internal static string GLOBAL_POISONOUS => Words.Get(WordKey.GLOBAL_POISONOUS);
        internal static string GLOBAL_VENOMOUS => Words.Get(WordKey.GLOBAL_VENOMOUS);
        internal static string GLOBAL_STEALTH => Words.Get(WordKey.GLOBAL_STEALTH);
        internal static string GLOBAL_IMMUNE => Words.Get(WordKey.GLOBAL_IMMUNE);
        internal static string GLOBAL_DORMANT => Words.Get(WordKey.GLOBAL_DORMANT);
        internal static string GLOBAL_REBORN => Words.Get(WordKey.GLOBAL_REBORN);
        internal static string GLOBAL_RESILIENT => Words.Get(WordKey.GLOBAL_RESILIENT);
        internal static string GLOBAL_ENCHANTMENT => Words.Get(WordKey.GLOBAL_ENCHANTMENT);
        internal static string GLOBAL_SILENCE => Words.Get(WordKey.GLOBAL_SILENCE);
        internal static string GLOBAL_DARK_GIFT => Words.Get(WordKey.GLOBAL_DARK_GIFT);
        internal static string GLOBAL_ELUSIVE => Words.Get(WordKey.GLOBAL_ELUSIVE);
        internal static string GLOBAL_TIMEWARP => Words.Get(WordKey.GLOBAL_TIMEWARP);

        // Gameplay
        internal static string GAMEPLAY_YOUR_TURN => Words.Get(WordKey.GAMEPLAY_YOUR_TURN);
        internal static string GAMEPLAY_OPPONENT_TURN => Words.Get(WordKey.GAMEPLAY_OPPONENT_TURN);
        internal static string GAMEPLAY_TURN_ENDED => Words.Get(WordKey.GAMEPLAY_TURN_ENDED);

        // UI
        internal static string UI_POPUP => Words.Get(WordKey.UI_POPUP);
        internal static string UI_REWARDS_TITLE => Words.Get(WordKey.UI_REWARDS_TITLE);

        // Screens
        internal static string SCREEN_GO_BACK => Words.Get(WordKey.SCREEN_GO_BACK);

        // Collectible cards
        internal static string COLLECTION_CARD_NEW => Words.Get(WordKey.COLLECTION_CARD_NEW).ToLower();

        // Tutorial
        internal static string TUTORIAL_LOADING_TUTORIAL => Words.Get(WordKey.TUTORIAL_LOADING_TUTORIAL);
    }
}
