namespace HearthstoneAccess
{
    // The keys of every catalog message and game text the screens say. The English wording is in ACCESSIBILITY.txt;
    // messages the catalog doesn't have are written where they're said (Text.Get).
    internal sealed partial class WordKey
    {
        // A key's spoken name, with the Unity key name filled in (Words.KeyName)
        internal const string INPUT_KEY_OVERRIDE_FORMAT = "ACCESSIBILITY_INPUT_KEY_OVERRIDE_{0}";

        internal static readonly WordKey WELCOME_TO_HEARTHSTONE = new WordKey("ACCESSIBILITY_WELCOME_TO_HEARTHSTONE");

        // Press key to
        internal static readonly WordKey PRESS_KEY_TO_START = new WordKey("ACCESSIBILITY_PRESS_KEY_TO_START");
        internal static readonly WordKey PRESS_KEY_TO_CONTINUE = new WordKey("ACCESSIBILITY_PRESS_KEY_TO_CONTINUE");
        internal static readonly WordKey PRESS_KEY_TO_FINISH = new WordKey("ACCESSIBILITY_PRESS_KEY_TO_FINISH");
        internal static readonly WordKey PRESS_KEY_TO_GO_BACK = new WordKey("ACCESSIBILITY_PRESS_KEY_TO_GO_BACK");
        internal static readonly WordKey PRESS_KEY_TO_READ_DETAILS = new WordKey("ACCESSIBILITY_PRESS_KEY_TO_READ_DETAILS");
        internal static readonly WordKey PRESS_KEY_TO_EXIT = new WordKey("ACCESSIBILITY_PRESS_KEY_TO_EXIT");
        internal static readonly WordKey PRESS_KEY_ONCE_DONE = new WordKey("ACCESSIBILITY_PRESS_KEY_ONCE_DONE");

        // Menus
        internal static readonly WordKey MENU_HELP_NO_BACK_BUTTON = new WordKey("ACCESSIBILITY_MENU_HELP_NO_BACK_BUTTON");
        internal static readonly WordKey MENU_HELP_WITH_BACK_BUTTON = new WordKey("ACCESSIBILITY_MENU_HELP_WITH_BACK_BUTTON");
        internal static readonly WordKey MENU_HORIZONTAL_HELP_NO_BACK_BUTTON = new WordKey("ACCESSIBILITY_MENU_HORIZONTAL_HELP_NO_BACK_BUTTON");
        internal static readonly WordKey MENU_HORIZONTAL_HELP_WITH_BACK_BUTTON = new WordKey("ACCESSIBILITY_MENU_HORIZONTAL_HELP_WITH_BACK_BUTTON");
        internal static readonly WordKey MENU_OPTION_FORMAT = new WordKey("ACCESSIBILITY_MENU_OPTION_FORMAT");
        internal static readonly WordKey MENU_NO_ITEMS = new WordKey("ACCESSIBILITY_LIST_NO_ITEMS");
        internal static readonly WordKey MENU_GAME_MENU_TITLE = new WordKey("GLOBAL_TOOLTIP_MENU_HEADER");
        internal static readonly WordKey OPTIONS_MENU_TITLE = new WordKey("ACCESSIBILITY_OPTIONS_MENU_TITLE");
        internal static readonly WordKey OPTIONS_MENU_GRAPHICS_QUALITY_OPTION = new WordKey("ACCESSIBILITY_OPTIONS_MENU_GRAPHICS_QUALITY_OPTION");
        internal static readonly WordKey OPTIONS_MENU_GRAPHICS_RESOLUTION_OPTION = new WordKey("ACCESSIBILITY_OPTIONS_MENU_GRAPHICS_RESOLUTION_OPTION");
        internal static readonly WordKey OPTIONS_MENU_DEBUG_LOGGING_OPTION = new WordKey("ACCESSIBILITY_OPTIONS_MENU_DEBUG_LOGGING_OPTION");
        internal static readonly WordKey OPTIONS_MENU_FRAME_RATE_OPTION = new WordKey("GLOBAL_OPTIONS_GRAPHICS_FPS_LABEL");
        internal static readonly WordKey SOUND_OPTIONS_MENU_TITLE = new WordKey("GLOBAL_OPTIONS_SOUND_OPTIONS_LABEL");
        internal static readonly WordKey SOUND_OPTIONS_MENU_MASTER_VOLUME_OPTION = new WordKey("GLOBAL_OPTIONS_SOUND_MASTER_VOLUME_LABEL");
        internal static readonly WordKey SOUND_OPTIONS_MENU_MUSIC_VOLUME_OPTION = new WordKey("GLOBAL_OPTIONS_SOUND_MUSIC_VOLUME_LABEL");
        internal static readonly WordKey SOUND_OPTIONS_AMBIENT_SOUNDS_VOLUME_OPTION = new WordKey("GLOBAL_OPTIONS_SOUND_AMBIENT_SOUNDS_VOLUME_LABEL");
        internal static readonly WordKey SOUND_OPTIONS_MENU_DIALOG_VOLUME_OPTION = new WordKey("GLOBAL_OPTIONS_SOUND_DIALOG_VOLUME_LABEL");
        internal static readonly WordKey SOUND_OPTIONS_MENU_SOUND_EFFECT_VOLUME_OPTION = new WordKey("GLOBAL_OPTIONS_SOUND_SOUND_EFFECT_VOLUME_LABEL");
        internal static readonly WordKey SOUND_OPTIONS_SOUND_MONO_OPTION = new WordKey("GLOBAL_OPTIONS_SOUND_MONO");
        internal static readonly WordKey SOUND_OPTIONS_MENU_SOUND_IN_BACKGROUND_OPTION = new WordKey("GLOBAL_OPTIONS_SOUND_IN_BACKGROUND");
        internal static readonly WordKey SOUND_OPTIONS_MENU_RESET_DEFAULTS_OPTION = new WordKey("GLOBAL_OPTIONS_SOUND_RESET_DEFAULTS");
        internal static readonly WordKey OPTIONS_MENU_FULLSCREEN_OPTION = new WordKey("GLOBAL_OPTIONS_GRAPHICS_FULLSCREEN_LABEL");
        internal static readonly WordKey OPTIONS_MENU_ALLOW_SPECTATORS_OPTION = new WordKey("GLOBAL_OPTIONS_SPECTATOR_OPEN_JOIN");
        internal static readonly WordKey OPTIONS_MENU_ENABLE_SCREEN_SHAKE_OPTION = new WordKey("GLOBAL_OPTIONS_SCREEN_SHAKE");
        internal static readonly WordKey OPTIONS_MENU_ADJUST_VOLUME = new WordKey("ACCESSIBILITY_OPTIONS_MENU_ADJUST_VOLUME");
        internal static readonly WordKey OPTIONS_MENU_CHECKBOX_LABEL = new WordKey("ACCESSIBILITY_OPTIONS_MENU_CHECKBOX_LABEL");
        internal static readonly WordKey OPTIONS_MENU_CHECKBOX_CHECKED = new WordKey("ACCESSIBILITY_OPTIONS_MENU_CHECKBOX_CHECKED");
        internal static readonly WordKey OPTIONS_MENU_CHECKBOX_NOT_CHECKED = new WordKey("ACCESSIBILITY_OPTIONS_MENU_CHECKBOX_NOT_CHECKED");
        internal static readonly WordKey OPTIONS_MENU_AUTO_ATTACK_SPEED = new WordKey("ACCESSIBILITY_OPTIONS_MENU_AUTO_ATTACK_SPEED");
        internal static readonly WordKey OPTIONS_MENU_AUTO_ATTACK_SPEED_SLOW = new WordKey("ACCESSIBILITY_OPTIONS_MENU_AUTO_ATTACK_SPEED_SLOW");
        internal static readonly WordKey OPTIONS_MENU_AUTO_ATTACK_SPEED_MEDIUM = new WordKey("ACCESSIBILITY_OPTIONS_MENU_AUTO_ATTACK_SPEED_MEDIUM");
        internal static readonly WordKey OPTIONS_MENU_AUTO_ATTACK_SPEED_FAST = new WordKey("ACCESSIBILITY_OPTIONS_MENU_AUTO_ATTACK_SPEED_FAST");
        internal static readonly WordKey OPTIONS_MENU_AUTO_ATTACK_SPEED_FASTEST = new WordKey("ACCESSIBILITY_OPTIONS_MENU_AUTO_ATTACK_SPEED_FASTEST");
        internal static readonly WordKey OPTIONS_MENU_SAVE_BATTLE_LOGS = new WordKey("ACCESSIBILITY_OPTIONS_MENU_SAVE_BATTLE_LOGS");

        // Hub
        internal static readonly WordKey HUB_MAIN_MENU_TITLE = new WordKey("ACCESSIBILITY_HUB_MAIN_MENU_TITLE");
        internal static readonly WordKey HUB_MAIN_MENU_OPTION_HELP = new WordKey("ACCESSIBILITY_HUB_MAIN_MENU_OPTION_HELP");

        // Global
        internal static readonly WordKey GLOBAL_ARENA = new WordKey("ACCESSIBILITY_MODES_ARENA");
        internal static readonly WordKey GLOBAL_BATTLEGROUNDS = new WordKey("GLUE_BACON");
        internal static readonly WordKey GLOBAL_GAME_MODES = new WordKey("GLUE_GAME_MODES");
        internal static readonly WordKey GLOBAL_CHOOSE_MODE = new WordKey("GLUE_GAME_MODES_POPUP_HEADER");
        internal static readonly WordKey GLOBAL_MY_COLLECTION = new WordKey("GLUE_MY_COLLECTION");
        internal static readonly WordKey GLOBAL_OPEN_PACKS = new WordKey("GLUE_OPEN_PACKS");
        internal static readonly WordKey GLOBAL_JOURNAL = new WordKey("GLUE_TOOLTIP_BUTTON_JOURNAL_HEADLINE");
        internal static readonly WordKey GLOBAL_SHOP = new WordKey("GLUE_STORE_HEADLINE");
        internal static readonly WordKey GLOBAL_HELP = new WordKey("GLOBAL_HELP");
        internal static readonly WordKey GLOBAL_GAME_LOADED = new WordKey("ACCESSIBILITY_GLOBAL_GAME_LOADED");
        internal static readonly WordKey GLOBAL_LOADING = new WordKey("ACCESSIBILITY_GLOBAL_LOADING");
        internal static readonly WordKey GLOBAL_GAME_QUEUE_WAIT_TIME = new WordKey("GLOBAL_GAME_QUEUE_WAIT_TIME");
        internal static readonly WordKey GLOBAL_GAME_QUEUE_TIME_IN_QUEUE = new WordKey("GLOBAL_GAME_QUEUE_TIME_IN_QUEUE");
        internal static readonly WordKey GLOBAL_PLEASE_WAIT = new WordKey("ACCESSIBILITY_GLOBAL_PLEASE_WAIT");
        internal static readonly WordKey GLOBAL_RECONNECTED = new WordKey("GLOBAL_RECONNECT_RECONNECTED_HEADER");
        internal static readonly WordKey GLOBAL_CARD = new WordKey("ACCESSIBILITY_GLOBAL_CARD");
        internal static readonly WordKey GLOBAL_CARD_PLURAL = new WordKey("ACCESSIBILITY_GLOBAL_CARD_PLURAL");
        internal static readonly WordKey GLOBAL_SECRET = new WordKey("ACCESSIBILITY_GLOBAL_SECRET");
        internal static readonly WordKey GLOBAL_GAME_SPEED = new WordKey("ACCESSIBILITY_GLOBAL_GAME_SPEED");
        internal static readonly WordKey GLOBAL_GAME_SPEED_CANNOT_ADJUST_VS_PLAYERS = new WordKey("ACCESSIBILITY_GLOBAL_GAME_SPEED_CANNOT_ADJUST_VS_PLAYERS");
        internal static readonly WordKey GLOBAL_OPTIONS = new WordKey("GLOBAL_OPTIONS");
        internal static readonly WordKey GLOBAL_CANNOT_DO_THAT = new WordKey("ACCESSIBILITY_GLOBAL_CANNOT_DO_THAT");
        internal static readonly WordKey GLOBAL_SWITCH_FORMAT = new WordKey("ACCESSIBILITY_GLOBAL_SWITCH_FORMAT");
        internal static readonly WordKey GLOBAL_CHOOSE_FORMAT = new WordKey("ACCESSIBILITY_GLOBAL_CHOOSE_FORMAT");
        internal static readonly WordKey GLOBAL_STANDARD = new WordKey("GLOBAL_STANDARD");
        internal static readonly WordKey GLOBAL_WILD = new WordKey("GLOBAL_WILD");
        internal static readonly WordKey GLUE_WINS = new WordKey("GLUE_WINS");

        // Global cont'd
        internal static readonly WordKey GLOBAL_ACCESSIBILITY_ON = new WordKey("ACCESSIBILITY_GLOBAL_ACCESSIBILITY_ON");
        internal static readonly WordKey GLOBAL_ACCESSIBILITY_OFF = new WordKey("ACCESSIBILITY_GLOBAL_ACCESSIBILITY_OFF");
        internal static readonly WordKey GLOBAL_STREAMER_MODE_ON = new WordKey("ACCESSIBILITY_GLOBAL_STREAMER_MODE_ON");
        internal static readonly WordKey GLOBAL_STREAMER_MODE_OFF = new WordKey("ACCESSIBILITY_GLOBAL_STREAMER_MODE_OFF");

        // Formatting
        internal static readonly WordKey FORMATTING_PERIOD = new WordKey("ACCESSIBILITY_FORMATTING_PERIOD");
        internal static readonly WordKey FORMATTING_SENTENCE_ENDING_CHARACTERS = new WordKey("ACCESSIBILITY_FORMATTING_SENTENCE_ENDING_CHARACTERS");
        internal static readonly WordKey FORMATTING_LIST_SEPARATOR = new WordKey("ACCESSIBILITY_FORMATTING_LIST_SEPARATOR");
        internal static readonly WordKey FORMATTING_LIST_FINAL_SEPARATOR = new WordKey("ACCESSIBILITY_FORMATTING_LIST_FINAL_SEPARATOR");

        // Orders
        internal static readonly WordKey FORMATTING_ORDINAL_NUMBER_1 = new WordKey("ACCESSIBILITY_FORMATTING_ORDINAL_NUMBER_1");
        internal static readonly WordKey FORMATTING_ORDINAL_NUMBER_2 = new WordKey("ACCESSIBILITY_FORMATTING_ORDINAL_NUMBER_2");
        internal static readonly WordKey FORMATTING_ORDINAL_NUMBER_3 = new WordKey("ACCESSIBILITY_FORMATTING_ORDINAL_NUMBER_3");
        internal static readonly WordKey FORMATTING_ORDINAL_NUMBER_4 = new WordKey("ACCESSIBILITY_FORMATTING_ORDINAL_NUMBER_4");
        internal static readonly WordKey FORMATTING_ORDINAL_NUMBER_5 = new WordKey("ACCESSIBILITY_FORMATTING_ORDINAL_NUMBER_5");
        internal static readonly WordKey FORMATTING_ORDINAL_NUMBER_6 = new WordKey("ACCESSIBILITY_FORMATTING_ORDINAL_NUMBER_6");
        internal static readonly WordKey FORMATTING_ORDINAL_NUMBER_7 = new WordKey("ACCESSIBILITY_FORMATTING_ORDINAL_NUMBER_7");
        internal static readonly WordKey FORMATTING_ORDINAL_NUMBER_8 = new WordKey("ACCESSIBILITY_FORMATTING_ORDINAL_NUMBER_8");
        internal static readonly WordKey FORMATTING_ORDINAL_NUMBER_9 = new WordKey("ACCESSIBILITY_FORMATTING_ORDINAL_NUMBER_9");
        internal static readonly WordKey FORMATTING_ORDINAL_NUMBER_10 = new WordKey("ACCESSIBILITY_FORMATTING_ORDINAL_NUMBER_10");

        // Input
        internal static readonly WordKey INPUT_COMMAND_WITH_MODIFIER_FORMAT = new WordKey("ACCESSIBILITY_INPUT_COMMAND_WITH_MODIFIER_FORMAT");
        internal static readonly WordKey INPUT_COMMAND_WITH_CTRL_FORMAT = new WordKey("ACCESSIBILITY_INPUT_COMMAND_WITH_CTRL_FORMAT");

        // Card reading
        internal static readonly WordKey READ_CARD_COST = new WordKey("ACCESSIBILITY_READ_CARD_COST");
        internal static readonly WordKey READ_CARD_ATK_HEALTH = new WordKey("ACCESSIBILITY_READ_CARD_ATK_HEALTH");
        internal static readonly WordKey READ_CARD_ATK_DURABILITY = new WordKey("ACCESSIBILITY_READ_CARD_ATK_DURABILITY");
        internal static readonly WordKey READ_CARD_DURABILITY = new WordKey("ACCESSIBILITY_READ_CARD_DURABILITY");
        internal static readonly WordKey READ_HERO_CARD_ATK = new WordKey("ACCESSIBILITY_READ_HERO_CARD_ATK");
        internal static readonly WordKey READ_HERO_CARD_HEALTH = new WordKey("ACCESSIBILITY_READ_HERO_CARD_HEALTH");
        internal static readonly WordKey READ_HERO_CARD_ARMOR = new WordKey("ACCESSIBILITY_READ_HERO_CARD_ARMOR");
        internal static readonly WordKey READ_CARD_N_COPIES = new WordKey("ACCESSIBILITY_READ_CARD_N_COPIES");
        internal static readonly WordKey READ_CARD_N_TRIAL_COPIES = new WordKey("ACCESSIBILITY_READ_CARD_N_TRIAL_COPIES");
        internal static readonly WordKey READ_COLLECTION_CARD_NAME_GOLDEN = new WordKey("ACCESSIBILITY_READ_COLLECTION_CARD_NAME_GOLDEN");
        internal static readonly WordKey READ_COLLECTION_CARD_NAME_DIAMOND = new WordKey("ACCESSIBILITY_READ_COLLECTION_CARD_NAME_DIAMOND");
        internal static readonly WordKey READ_COLLECTION_CARD_NAME_SIGNATURE = new WordKey("ACCESSIBILITY_READ_COLLECTION_CARD_NAME_SIGNATURE");

        // Global keywords
        internal static readonly WordKey GLOBAL_TAUNT = new WordKey("GLOBAL_KEYWORD_TAUNT");
        internal static readonly WordKey GLOBAL_DEATHRATTLE = new WordKey("GLOBAL_KEYWORD_DEATHRATTLE");
        internal static readonly WordKey GLOBAL_BATTLECRY = new WordKey("GLOBAL_KEYWORD_BATTLECRY");
        internal static readonly WordKey GLOBAL_CHARGE = new WordKey("GLOBAL_KEYWORD_CHARGE");
        internal static readonly WordKey GLOBAL_LIFESTEAL = new WordKey("GLOBAL_KEYWORD_LIFESTEAL");
        internal static readonly WordKey GLOBAL_RUSH = new WordKey("GLOBAL_KEYWORD_RUSH");
        internal static readonly WordKey GLOBAL_WINDFURY = new WordKey("GLOBAL_KEYWORD_WINDFURY");
        internal static readonly WordKey GLOBAL_DIVINE_SHIELD = new WordKey("GLOBAL_KEYWORD_DIVINE_SHIELD");
        internal static readonly WordKey GLOBAL_FREEZE = new WordKey("GLOBAL_KEYWORD_FREEZE");
        internal static readonly WordKey GLOBAL_FROZEN = new WordKey("GLOBAL_KEYWORD_FROZEN");
        internal static readonly WordKey GLOBAL_POISONOUS = new WordKey("GLOBAL_KEYWORD_POISONOUS");
        internal static readonly WordKey GLOBAL_VENOMOUS = new WordKey("GLOBAL_KEYWORD_VENOMOUS");
        internal static readonly WordKey GLOBAL_STEALTH = new WordKey("GLOBAL_KEYWORD_STEALTH");
        internal static readonly WordKey GLOBAL_IMMUNE = new WordKey("GLOBAL_KEYWORD_IMMUNE");
        internal static readonly WordKey GLOBAL_DORMANT = new WordKey("GLOBAL_KEYWORD_DORMANT");
        internal static readonly WordKey GLOBAL_REBORN = new WordKey("GLOBAL_KEYWORD_REBORN");
        internal static readonly WordKey GLOBAL_RESILIENT = new WordKey("GLOBAL_KEYWORD_BACON_RESILIENT");
        internal static readonly WordKey GLOBAL_ENCHANTMENT = new WordKey("GLOBAL_CARDTYPE_ENCHANTMENT");
        internal static readonly WordKey GLOBAL_SILENCE = new WordKey("GLOBAL_KEYWORD_SILENCE");
        internal static readonly WordKey GLOBAL_CURSED = new WordKey("ACCESSIBILITY_GLOBAL_KEYWORD_CURSED");
        internal static readonly WordKey GLOBAL_READY = new WordKey("GAMEPLAY_LETTUCE_READY_BUTTON");
        internal static readonly WordKey GLOBAL_HAUNTED = new WordKey("ACCESSIBILITY_GLOBAL_KEYWORD_HAUNTED");
        internal static readonly WordKey GLOBAL_DARK_GIFT = new WordKey("GLOBAL_KEYWORD_DARKGIFT");
        internal static readonly WordKey GLOBAL_ELUSIVE = new WordKey("GLOBAL_KEYWORD_ELUSIVE");
        internal static readonly WordKey GLOBAL_TIMEWARP = new WordKey("GLOBAL_KEYWORD_BACON_TIMEWARP");

        // Gameplay
        internal static readonly WordKey GAMEPLAY_YOUR_TURN = new WordKey("GAMEPLAY_YOUR_TURN");
        internal static readonly WordKey GAMEPLAY_OPPONENT_TURN = new WordKey("ACCESSIBILITY_GAMEPLAY_OPPONENT_TURN");
        internal static readonly WordKey GAMEPLAY_TURN_ENDED = new WordKey("ACCESSIBILITY_GAMEPLAY_TURN_ENDED");
        internal static readonly WordKey GAMEPLAY_CHOICES_HIDDEN = new WordKey("ACCESSIBILITY_GAMEPLAY_CHOICES_HIDDEN");
        internal static readonly WordKey GAMEPLAY_QUERY_REWIND = new WordKey("ACCESSIBILITY_GAMEPLAY_QUERY_REWIND");
        internal static readonly WordKey GAMEPLAY_QUERY_ASSEMBLE = new WordKey("ACCESSIBILITY_GAMEPLAY_QUERY_ASSEMBLE");
        internal static readonly WordKey GAMEPLAY_ASSEMBLE_NO_SELECTION = new WordKey("ACCESSIBILITY_GAMEPLAY_ASSEMBLE_NO_SELECTION");
        internal static readonly WordKey GAMEPLAY_PLAYER_CARD_TRIGGERED = new WordKey("ACCESSIBILITY_GAMEPLAY_PLAYER_CARD_TRIGGERED");
        internal static readonly WordKey GAMEPLAY_OPPONENT_CARD_TRIGGERED_BIG_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_OPPONENT_CARD_TRIGGERED_BIG_CARD");
        internal static readonly WordKey GAMEPLAY_CARD_IN_ZONE_TRIGGERED = new WordKey("ACCESSIBILITY_GAMEPLAY_CARD_IN_ZONE_TRIGGERED");
        internal static readonly WordKey GAMEPLAY_PLAYER_PLAYED_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_PLAYER_PLAYED_CARD");
        internal static readonly WordKey GAMEPLAY_PLAYER_PLAYED_CARD_BIG_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_PLAYER_PLAYED_CARD_BIG_CARD");
        internal static readonly WordKey GAMEPLAY_OPPONENT_PLAYED_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_OPPONENT_PLAYED_CARD");
        internal static readonly WordKey GAMEPLAY_OPPONENT_PLAYED_CARD_BIG_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_OPPONENT_PLAYED_CARD_BIG_CARD");
        internal static readonly WordKey GAMEPLAY_PLAYER_SUMMONED_MINION = new WordKey("ACCESSIBILITY_GAMEPLAY_PLAYER_SUMMONED_MINION");
        internal static readonly WordKey GAMEPLAY_PLAYER_SUMMONED_MINION_BIG_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_PLAYER_SUMMONED_MINION_BIG_CARD");
        internal static readonly WordKey GAMEPLAY_OPPONENT_SUMMONED_MINION = new WordKey("ACCESSIBILITY_GAMEPLAY_OPPONENT_SUMMONED_MINION");
        internal static readonly WordKey GAMEPLAY_OPPONENT_SUMMONED_MINION_BIG_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_OPPONENT_SUMMONED_MINION_BIG_CARD");
        internal static readonly WordKey GAMEPLAY_PLAYER_TRADED_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_PLAYER_TRADED_CARD");
        internal static readonly WordKey GAMEPLAY_OPPONENT_TRADED_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_OPPONENT_TRADED_CARD");
        internal static readonly WordKey GAMEPLAY_PLAYER_EQUIPPED_WEAPON = new WordKey("ACCESSIBILITY_GAMEPLAY_PLAYER_EQUIPPED_WEAPON");
        internal static readonly WordKey GAMEPLAY_PLAYER_EQUIPPED_WEAPON_BIG_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_PLAYER_EQUIPPED_WEAPON_BIG_CARD");
        internal static readonly WordKey GAMEPLAY_OPPONENT_EQUIPPED_WEAPON = new WordKey("ACCESSIBILITY_GAMEPLAY_OPPONENT_EQUIPPED_WEAPON");
        internal static readonly WordKey GAMEPLAY_OPPONENT_EQUIPPED_WEAPON_BIG_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_OPPONENT_EQUIPPED_WEAPON_BIG_CARD");
        internal static readonly WordKey GAMEPLAY_PLAYER_USED_HERO_POWER = new WordKey("ACCESSIBILITY_GAMEPLAY_PLAYER_USED_HERO_POWER");
        internal static readonly WordKey GAMEPLAY_PLAYER_USED_HERO_POWER_BIG_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_PLAYER_USED_HERO_POWER_BIG_CARD");
        internal static readonly WordKey GAMEPLAY_OPPONENT_USED_HERO_POWER = new WordKey("ACCESSIBILITY_GAMEPLAY_OPPONENT_USED_HERO_POWER");
        internal static readonly WordKey GAMEPLAY_OPPONENT_USED_HERO_POWER_BIG_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_OPPONENT_USED_HERO_POWER_BIG_CARD");
        internal static readonly WordKey GAMEPLAY_PLAYER_CAST_SECRET = new WordKey("ACCESSIBILITY_GAMEPLAY_PLAYER_CAST_SECRET");
        internal static readonly WordKey GAMEPLAY_PLAYER_CAST_SECRET_BIG_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_PLAYER_CAST_SECRET_BIG_CARD");
        internal static readonly WordKey GAMEPLAY_OPPONENT_CAST_SECRET = new WordKey("ACCESSIBILITY_GAMEPLAY_OPPONENT_CAST_SECRET");
        internal static readonly WordKey GAMEPLAY_OPPONENT_CAST_N_SECRETS = new WordKey("ACCESSIBILITY_GAMEPLAY_OPPONENT_CAST_N_SECRETS");
        internal static readonly WordKey GAMEPLAY_PLAYER_PLAYED_LOCATION_BIG_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_PLAYER_PLAYED_LOCATION_BIG_CARD");
        internal static readonly WordKey GAMEPLAY_OPPONENT_PLAYED_LOCATION_BIG_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_OPPONENT_PLAYED_LOCATION_BIG_CARD");
        internal static readonly WordKey GAMEPLAY_PLAYER_DREW_CARD_FROM_EMPTY_DECK = new WordKey("ACCESSIBILITY_GAMEPLAY_PLAYER_DREW_CARD_FROM_EMPTY_DECK");
        internal static readonly WordKey GAMEPLAY_OPPONENT_DREW_CARD_FROM_EMPTY_DECK = new WordKey("ACCESSIBILITY_GAMEPLAY_OPPONENT_DREW_CARD_FROM_EMPTY_DECK");
        internal static readonly WordKey GAMEPLAY_PLAYER_DREW_CARD_BUT_BURNED = new WordKey("ACCESSIBILITY_GAMEPLAY_PLAYER_DREW_CARD_BUT_BURNED");
        internal static readonly WordKey GAMEPLAY_OPPONENT_DREW_CARD_BUT_BURNED = new WordKey("ACCESSIBILITY_GAMEPLAY_OPPONENT_DREW_CARD_BUT_BURNED");
        internal static readonly WordKey GAMEPLAY_ENTITY_ATTACKED = new WordKey("ACCESSIBILITY_GAMEPLAY_ENTITY_ATTACKED");
        internal static readonly WordKey GAMEPLAY_ENTITY_ATTACKED_OTHER = new WordKey("ACCESSIBILITY_GAMEPLAY_ENTITY_ATTACKED_OTHER");
        internal static readonly WordKey GAMEPLAY_JOUST_PLAYER_REVEALED_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_JOUST_PLAYER_REVEALED_CARD");
        internal static readonly WordKey GAMEPLAY_JOUST_OPPONENT_REVEALED_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_JOUST_OPPONENT_REVEALED_CARD");
        internal static readonly WordKey GAMEPLAY_JOUST_PLAYER_NO_VALID_CARDS = new WordKey("ACCESSIBILITY_GAMEPLAY_JOUST_PLAYER_NO_VALID_CARDS");
        internal static readonly WordKey GAMEPLAY_JOUST_OPPONENT_NO_VALID_CARDS = new WordKey("ACCESSIBILITY_GAMEPLAY_JOUST_OPPONENT_NO_VALID_CARDS");

        // Gameplay
        internal static readonly WordKey GAMEPLAY_PLAYER_TURN_START_READ_MANA = new WordKey("ACCESSIBILITY_GAMEPLAY_PLAYER_TURN_START_READ_MANA");
        internal static readonly WordKey GAMEPLAY_YOU_GO_FIRST = new WordKey("ACCESSIBILITY_GAMEPLAY_YOU_GO_FIRST");
        internal static readonly WordKey GAMEPLAY_OPPONENT_GOES_FIRST = new WordKey("ACCESSIBILITY_GAMEPLAY_OPPONENT_GOES_FIRST");
        internal static readonly WordKey GAMEPLAY_YOU_START_WITH_N_CARDS = new WordKey("ACCESSIBILITY_GAMEPLAY_YOU_START_WITH_N_CARDS");
        internal static readonly WordKey GAMEPLAY_PLAYER_DREW_CARDS = new WordKey("ACCESSIBILITY_GAMEPLAY_PLAYER_DREW_CARDS");
        internal static readonly WordKey GAMEPLAY_OPPONENT_DREW_CARDS = new WordKey("ACCESSIBILITY_GAMEPLAY_OPPONENT_DREW_CARDS");
        internal static readonly WordKey GAMEPLAY_PLAYER_DISCARDED_CARDS = new WordKey("ACCESSIBILITY_GAMEPLAY_PLAYER_DISCARDED_CARDS");
        internal static readonly WordKey GAMEPLAY_OPPONENT_DISCARDED_CARDS = new WordKey("ACCESSIBILITY_GAMEPLAY_OPPONENT_DISCARDED_CARDS");
        internal static readonly WordKey GAMEPLAY_YOU_GET_THE_COIN = new WordKey("ACCESSIBILITY_GAMEPLAY_YOU_GET_THE_COIN");
        internal static readonly WordKey GAMEPLAY_WAITING_FOR_OPPONENT = new WordKey("ACCESSIBILITY_GAMEPLAY_WAITING_FOR_OPPONENT");
        internal static readonly WordKey GAMEPLAY_QUERY_SUMMON_MINION = new WordKey("ACCESSIBILITY_GAMEPLAY_QUERY_SUMMON_MINION");
        internal static readonly WordKey GAMEPLAY_QUERY_SUMMON_MINION_OPPOSING_SIDE = new WordKey("ACCESSIBILITY_GAMEPLAY_QUERY_SUMMON_MINION_OPPOSING_SIDE");
        internal static readonly WordKey GAMEPLAY_QUERY_SUMMON_MINION_AT_THE_RIGHT = new WordKey("ACCESSIBILITY_GAMEPLAY_QUERY_SUMMON_MINION_AT_THE_RIGHT");
        internal static readonly WordKey GAMEPLAY_QUERY_SUMMON_MINION_AT_THE_RIGHT_OPPOSING_SIDE = new WordKey("ACCESSIBILITY_GAMEPLAY_QUERY_SUMMON_MINION_AT_THE_RIGHT_OPPOSING_SIDE");
        internal static readonly WordKey GAMEPLAY_QUERY_SUMMON_MINION_AT_THE_LEFT = new WordKey("ACCESSIBILITY_GAMEPLAY_QUERY_SUMMON_MINION_AT_THE_LEFT");
        internal static readonly WordKey GAMEPLAY_QUERY_SUMMON_MINION_AT_THE_LEFT_OPPOSING_SIDE = new WordKey("ACCESSIBILITY_GAMEPLAY_QUERY_SUMMON_MINION_AT_THE_LEFT_OPPOSING_SIDE");
        internal static readonly WordKey GAMEPLAY_QUERY_SUMMON_MINION_BETWEEN = new WordKey("ACCESSIBILITY_GAMEPLAY_QUERY_SUMMON_MINION_BETWEEN");
        internal static readonly WordKey GAMEPLAY_QUERY_SUMMON_MINION_BETWEEN_OPPOSING_SIDE = new WordKey("ACCESSIBILITY_GAMEPLAY_QUERY_SUMMON_MINION_BETWEEN_OPPOSING_SIDE");
        internal static readonly WordKey GAMEPLAY_QUERY_PLAY_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_QUERY_PLAY_CARD");
        internal static readonly WordKey GAMEPLAY_QUERY_TRADE_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_QUERY_TRADE_CARD");
        internal static readonly WordKey GAMEPLAY_QUERY_FORGE_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_QUERY_FORGE_CARD");
        internal static readonly WordKey GAMEPLAY_QUERY_PREPARE_CARD = new WordKey("ACCESSIBILITY_GAMEPLAY_QUERY_PREPARE_CARD");
        internal static readonly WordKey GAMEPLAY_QUERY_END_TURN_WHEN_VALID_PLAYS = new WordKey("ACCESSIBILITY_GAMEPLAY_QUERY_END_TURN_WHEN_VALID_PLAYS");
        internal static readonly WordKey GAMEPLAY_QUERY_END_TURN_WHEN_CAN_ATK = new WordKey("ACCESSIBILITY_GAMEPLAY_QUERY_END_TURN_WHEN_CAN_ATK");
        internal static readonly WordKey GAMEPLAY_QUERY_END_TURN_WHEN_CAN_USE_LOCATION = new WordKey("ACCESSIBILITY_GAMEPLAY_QUERY_END_TURN_WHEN_CAN_USE_LOCATION");
        internal static readonly WordKey GAMEPLAY_QUERY_END_TURN_WHEN_CAN_USE_HERO_POWER = new WordKey("ACCESSIBILITY_GAMEPLAY_QUERY_END_TURN_WHEN_CAN_USE_HERO_POWER");
        internal static readonly WordKey GAMEPLAY_SEND_TO_FACE_NO_MINIONS = new WordKey("ACCESSIBILITY_GAMEPLAY_SEND_TO_FACE_NO_MINIONS");
        internal static readonly WordKey GAMEPLAY_SEND_TO_FACE_HERO_CANT_BE_ATTACKED = new WordKey("ACCESSIBILITY_GAMEPLAY_SEND_TO_FACE_HERO_CANT_BE_ATTACKED");
        internal static readonly WordKey GAMEPLAY_SEND_TO_FACE_HERO_CANT_BE_TARGETED = new WordKey("ACCESSIBILITY_GAMEPLAY_SEND_TO_FACE_HERO_CANT_BE_TARGETED");
        internal static readonly WordKey GAMEPLAY_SEND_TO_FACE_HERO_NO_VALID_ATTACKERS = new WordKey("ACCESSIBILITY_GAMEPLAY_SEND_TO_FACE_HERO_NO_VALID_ATTACKERS");
        internal static readonly WordKey GAMEPLAY_SEND_TO_FACE_NOT_FRIENDLY_MINION = new WordKey("ACCESSIBILITY_GAMEPLAY_SEND_TO_FACE_NOT_FRIENDLY_MINION");
        internal static readonly WordKey GAMEPLAY_SEND_TO_FACE_NOT_MINION = new WordKey("ACCESSIBILITY_GAMEPLAY_SEND_TO_FACE_NOT_MINION");
        internal static readonly WordKey GAMEPLAY_SEND_TO_FACE_NOT_VALID_ATTACKER = new WordKey("ACCESSIBILITY_GAMEPLAY_SEND_TO_FACE_NOT_VALID_ATTACKER");
        internal static readonly WordKey GAMEPLAY_CHOOSE_TARGET = new WordKey("ACCESSIBILITY_GAMEPLAY_CHOOSE_TARGET");
        internal static readonly WordKey GAMEPLAY_CHOOSE_ONE = new WordKey("GAMEPLAY_CHOOSE_ONE");
        internal static readonly WordKey GAMEPLAY_N_SECONDS_REMAINING = new WordKey("ACCESSIBILITY_GAMEPLAY_N_SECONDS_REMAINING");
        internal static readonly WordKey GAMEPLAY_VS_PLAYER_ANNOUNCEMENT = new WordKey("ACCESSIBILITY_GAMEPLAY_VS_PLAYER_ANNOUNCEMENT");

        // Gameplay read zones
        internal static readonly WordKey GAMEPLAY_SEE_ZONE_PLAYER_HAND_EMPTY = new WordKey("ACCESSIBILITY_GAMEPLAY_SEE_ZONE_PLAYER_HAND_EMPTY");
        internal static readonly WordKey GAMEPLAY_SEE_ZONE_PLAYER_MINIONS_EMPTY = new WordKey("ACCESSIBILITY_GAMEPLAY_SEE_ZONE_PLAYER_MINIONS_EMPTY");
        internal static readonly WordKey GAMEPLAY_SEE_ZONE_OPPONENT_MINIONS_EMPTY = new WordKey("ACCESSIBILITY_GAMEPLAY_SEE_ZONE_OPPONENT_MINIONS_EMPTY");
        internal static readonly WordKey GAMEPLAY_SEE_ZONE_PLAYER_SECRETS_EMPTY = new WordKey("ACCESSIBILITY_GAMEPLAY_SEE_ZONE_PLAYER_SECRETS_EMPTY");
        internal static readonly WordKey GAMEPLAY_SEE_ZONE_OPPONENT_SECRETS_EMPTY = new WordKey("ACCESSIBILITY_GAMEPLAY_SEE_ZONE_OPPONENT_SECRETS_EMPTY");
        internal static readonly WordKey GAMEPLAY_SEE_ZONE_PLAYER_HERO_POWER_EMPTY = new WordKey("ACCESSIBILITY_GAMEPLAY_SEE_ZONE_PLAYER_HERO_POWER_EMPTY");
        internal static readonly WordKey GAMEPLAY_SEE_ZONE_OPPONENT_HERO_POWER_EMPTY = new WordKey("ACCESSIBILITY_GAMEPLAY_SEE_ZONE_OPPONENT_HERO_POWER_EMPTY");
        internal static readonly WordKey GAMEPLAY_SEE_ZONE_PLAYER_WEAPON_EMPTY = new WordKey("ACCESSIBILITY_GAMEPLAY_SEE_ZONE_PLAYER_WEAPON_EMPTY");
        internal static readonly WordKey GAMEPLAY_SEE_ZONE_OPPONENT_WEAPON_EMPTY = new WordKey("ACCESSIBILITY_GAMEPLAY_SEE_ZONE_OPPONENT_WEAPON_EMPTY");
        internal static readonly WordKey GAMEPLAY_READ_PLAYER_MANA_CURRENT_AND_TOTAL = new WordKey("ACCESSIBILITY_GAMEPLAY_READ_PLAYER_MANA_CURRENT_AND_TOTAL");
        internal static readonly WordKey GAMEPLAY_READ_PLAYER_MANA = new WordKey("ACCESSIBILITY_GAMEPLAY_READ_PLAYER_MANA");
        internal static readonly WordKey GAMEPLAY_READ_OPPONENT_MANA_CURRENT_AND_TOTAL = new WordKey("ACCESSIBILITY_GAMEPLAY_READ_OPPONENT_MANA_CURRENT_AND_TOTAL");
        internal static readonly WordKey GAMEPLAY_READ_OPPONENT_MANA = new WordKey("ACCESSIBILITY_GAMEPLAY_READ_OPPONENT_MANA");
        internal static readonly WordKey GAMEPLAY_READ_CORPSES = new WordKey("ACCESSIBILITY_GAMEPLAY_READ_CORPSES");
        internal static readonly WordKey GAMEPLAY_READ_STARSHIP_LAUNCH_COST = new WordKey("ACCESSIBILITY_GAMEPLAY_READ_STARSHIP_LAUNCH_COST");
        internal static readonly WordKey GAMEPLAY_READ_CORPSES_EMPTY = new WordKey("ACCESSIBILITY_GAMEPLAY_READ_CORPSES_EMPTY");
        internal static readonly WordKey GAMEPLAY_READ_OPPONENT_HAND = new WordKey("ACCESSIBILITY_GAMEPLAY_READ_OPPONENT_HAND");
        internal static readonly WordKey GAMEPLAY_READ_PLAYER_DECK = new WordKey("ACCESSIBILITY_GAMEPLAY_READ_PLAYER_DECK");
        internal static readonly WordKey GAMEPLAY_READ_OPPONENT_DECK = new WordKey("ACCESSIBILITY_GAMEPLAY_READ_OPPONENT_DECK");
        internal static readonly WordKey GAMEPLAY_NO_VALID_PLAYS = new WordKey("ACCESSIBILITY_GAMEPLAY_NO_VALID_PLAYS");
        internal static readonly WordKey GAMEPLAY_READ_PLAYER_OVERLOADED_MANA = new WordKey("GAMEPLAY_TOOLTIP_MANA_OVERLOAD_DESCRIPTION");
        internal static readonly WordKey GAMEPLAY_READ_PLAYER_LOCKED_MANA = new WordKey("GAMEPLAY_TOOLTIP_MANA_LOCKED_DESCRIPTION");
        internal static readonly WordKey GAMEPLAY_READ_OPPONENT_OVERLOADED_MANA = new WordKey("GAMEPLAY_TOOLTIP_ENEMYOVERLOAD_DESC");

        // Gameplay game over
        internal static readonly WordKey GAMEPLAY_GAME_OVER_WON = new WordKey("ACCESSIBILITY_GAMEPLAY_GAME_OVER_WON");
        internal static readonly WordKey GAMEPLAY_GAME_OVER_LOST = new WordKey("ACCESSIBILITY_GAMEPLAY_GAME_OVER_LOST");
        internal static readonly WordKey GAMEPLAY_GAME_OVER_TIED = new WordKey("ACCESSIBILITY_GAMEPLAY_GAME_OVER_TIED");
        internal static readonly WordKey GAMEPLAY_GAME_OVER_GENERIC = new WordKey("ACCESSIBILITY_GAMEPLAY_GAME_OVER_GENERIC");

        // Gameplay zones
        internal static readonly WordKey GAMEPLAY_ZONE_PLAYER_HERO = new WordKey("ACCESSIBILITY_GAMEPLAY_ZONE_PLAYER_HERO");
        internal static readonly WordKey GAMEPLAY_ZONE_OPPONENT_HERO = new WordKey("ACCESSIBILITY_GAMEPLAY_ZONE_OPPONENT_HERO");
        internal static readonly WordKey GAMEPLAY_ZONE_PLAYER_HERO_POWER = new WordKey("ACCESSIBILITY_GAMEPLAY_ZONE_PLAYER_HERO_POWER");
        internal static readonly WordKey GAMEPLAY_ZONE_OPPONENT_HERO_POWER = new WordKey("ACCESSIBILITY_GAMEPLAY_ZONE_OPPONENT_HERO_POWER");
        internal static readonly WordKey GAMEPLAY_ZONE_PLAYER_WEAPON = new WordKey("ACCESSIBILITY_GAMEPLAY_ZONE_PLAYER_WEAPON");
        internal static readonly WordKey GAMEPLAY_ZONE_OPPONENT_WEAPON = new WordKey("ACCESSIBILITY_GAMEPLAY_ZONE_OPPONENT_WEAPON");
        internal static readonly WordKey GAMEPLAY_ZONE_PLAYER_HAND = new WordKey("ACCESSIBILITY_GAMEPLAY_ZONE_PLAYER_HAND");
        internal static readonly WordKey GAMEPLAY_ZONE_OPPONENT_HAND = new WordKey("ACCESSIBILITY_GAMEPLAY_ZONE_OPPONENT_HAND");
        internal static readonly WordKey GAMEPLAY_ZONE_PLAYER_MINIONS = new WordKey("ACCESSIBILITY_GAMEPLAY_ZONE_PLAYER_MINIONS");
        internal static readonly WordKey GAMEPLAY_ZONE_OPPONENT_MINIONS = new WordKey("ACCESSIBILITY_GAMEPLAY_ZONE_OPPONENT_MINIONS");
        internal static readonly WordKey GAMEPLAY_ZONE_PLAYER_SECRETS = new WordKey("ACCESSIBILITY_GAMEPLAY_ZONE_PLAYER_SECRETS");
        internal static readonly WordKey GAMEPLAY_ZONE_OPPONENT_SECRETS = new WordKey("ACCESSIBILITY_GAMEPLAY_ZONE_OPPONENT_SECRETS");

        // Gameplay diff zones
        internal static readonly WordKey GAMEPLAY_DIFF_ZONE_PLAYER_HAND = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ZONE_PLAYER_HAND");
        internal static readonly WordKey GAMEPLAY_DIFF_ZONE_OPPONENT_HAND = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ZONE_OPPONENT_HAND");
        internal static readonly WordKey GAMEPLAY_DIFF_ZONE_PLAYER_BATTLEFIELD = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ZONE_PLAYER_BATTLEFIELD");
        internal static readonly WordKey GAMEPLAY_DIFF_ZONE_OPPONENT_BATTLEFIELD = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ZONE_OPPONENT_BATTLEFIELD");
        internal static readonly WordKey GAMEPLAY_DIFF_ZONE_PLAYER_SECRETS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ZONE_PLAYER_SECRETS");
        internal static readonly WordKey GAMEPLAY_DIFF_ZONE_OPPONENT_SECRETS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ZONE_OPPONENT_SECRETS");
        internal static readonly WordKey GAMEPLAY_DIFF_ZONE_PLAYER_DECK = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ZONE_PLAYER_DECK");
        internal static readonly WordKey GAMEPLAY_DIFF_ZONE_OPPONENT_DECK = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ZONE_OPPONENT_DECK");
        internal static readonly WordKey GAMEPLAY_DIFF_ZONE_PLAYER_GRAVEYARD = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ZONE_PLAYER_GRAVEYARD");
        internal static readonly WordKey GAMEPLAY_DIFF_ZONE_OPPONENT_GRAVEYARD = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ZONE_OPPONENT_GRAVEYARD");

        // Gameplay entity diffs
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_DIED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_DIED");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_DIED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_DIED");
        internal static readonly WordKey GAMEPLAY_DIFF_WEAPON_BROKE = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_WEAPON_BROKE");
        internal static readonly WordKey GAMEPLAY_DIFF_AURA_FADED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_AURA_FADED");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_AURAS_FADED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_AURAS_FADED");
        internal static readonly WordKey GAMEPLAY_DIFF_LOCATION_WAS_DESTROYED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_LOCATION_WAS_DESTROYED");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_LOCATIONS_WERE_DESTROYED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_LOCATIONS_WERE_DESTROYED");
        internal static readonly WordKey GAMEPLAY_DIFF_LOCATION_REOPENED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_LOCATION_REOPENED");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_LOCATIONS_REOPENED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_LOCATIONS_REOPENED");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_TRANSFORMED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_TRANSFORMED");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_TRANSFORMED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_TRANSFORMED");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_TOOK_N_DAMAGE = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_TOOK_N_DAMAGE");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_TOOK_N_DAMAGE = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_TOOK_N_DAMAGE");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_N_DURABILITY = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_N_DURABILITY");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_N_ATTACK = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_N_ATTACK");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_N_HEALTH = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_N_HEALTH");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_N_ARMOR = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_N_ARMOR");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_RECOVERED_N_HEALTH = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_RECOVERED_N_HEALTH");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_RECOVERED_N_HEALTH = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_RECOVERED_N_HEALTH");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_BECAME_INVULNERABLE = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_BECAME_INVULNERABLE");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_INVULNERABLE = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_INVULNERABLE");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_WAS_CURSED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_WAS_CURSED");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_WERE_CURSED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_WERE_CURSED");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_BECAME_SILENCED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_BECAME_SILENCED");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_SILENCED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_SILENCED");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_BECAME_DORMANT = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_BECAME_DORMANT");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_WAS_HAUNTED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_WAS_HAUNTED");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_WERE_HAUNTED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_WERE_HAUNTED");

        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_DORMANT = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_DORMANT");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_NO_LONGER_DORMANT = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_NO_LONGER_DORMANT");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_DORMANT = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_DORMANT");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_BECAME_FROZEN = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_BECAME_FROZEN");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_FROZEN = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_FROZEN");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_NO_LONGER_FROZEN = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_NO_LONGER_FROZEN");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_FROZEN = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_FROZEN");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_BECAME_IMMUNE = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_BECAME_IMMUNE");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_IMMUNE = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_IMMUNE");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_NO_LONGER_IMMUNE = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_NO_LONGER_IMMUNE");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_IMMUNE = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_IMMUNE");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_BECAME_MAGNETIC = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_BECAME_MAGNETIC");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_MAGNETIC = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_MAGNETIC");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_NO_LONGER_MAGNETIC = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_NO_LONGER_MAGNETIC");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_MAGNETIC = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_MAGNETIC");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_BECAME_POISONOUS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_BECAME_POISONOUS");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_POISONOUS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_POISONOUS");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_NO_LONGER_POISONOUS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_NO_LONGER_POISONOUS");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_POISONOUS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_POISONOUS");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_BECAME_STEALTHED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_BECAME_STEALTHED");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_STEALTHED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_STEALTHED");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_GAINED_STATS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_GAINED_STATS");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_GAINED_STATS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_GAINED_STATS");
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_LOST_STATS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_LOST_STATS");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES_LOST_STATS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES_LOST_STATS");

        // Speeches
        internal static readonly WordKey GAMEPLAY_DIFF_ENTITY_SPEECHES_FORMAT = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_SPEECHES_FORMAT");

        // Gameplay entity naming
        internal static readonly WordKey GAMEPLAY_DIFF_PLAYER_ENTITY_FULL_NAME = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_PLAYER_ENTITY_FULL_NAME");
        internal static readonly WordKey GAMEPLAY_DIFF_OPPONENT_ENTITY_FULL_NAME = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_OPPONENT_ENTITY_FULL_NAME");
        internal static readonly WordKey GAMEPLAY_DIFF_PLAYER_ENTITY_FULL_NAME_IN_LIST = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_PLAYER_ENTITY_FULL_NAME_IN_LIST");
        internal static readonly WordKey GAMEPLAY_DIFF_OPPONENT_ENTITY_FULL_NAME_IN_LIST = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_OPPONENT_ENTITY_FULL_NAME_IN_LIST");
        internal static readonly WordKey GAMEPLAY_DIFF_MULTIPLE_ENTITIES = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MULTIPLE_ENTITIES");

        // Gameplay entity groups
        internal static readonly WordKey GAMEPLAY_DIFF_GROUP_EVERYONE = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_GROUP_EVERYONE");
        internal static readonly WordKey GAMEPLAY_DIFF_GROUP_EVERYONE_ELSE = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_GROUP_EVERYONE_ELSE");
        internal static readonly WordKey GAMEPLAY_DIFF_GROUP_ALL_MINIONS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_GROUP_ALL_MINIONS");
        internal static readonly WordKey GAMEPLAY_DIFF_GROUP_ALL_OTHER_MINIONS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_GROUP_ALL_OTHER_MINIONS");
        internal static readonly WordKey GAMEPLAY_DIFF_GROUP_BOTH_HEROES = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_GROUP_BOTH_HEROES");
        internal static readonly WordKey GAMEPLAY_DIFF_GROUP_ENEMIES = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_GROUP_ENEMIES");
        internal static readonly WordKey GAMEPLAY_DIFF_GROUP_OTHER_ENEMIES = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_GROUP_OTHER_ENEMIES");
        internal static readonly WordKey GAMEPLAY_DIFF_GROUP_FRIENDLY_CHARACTERS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_GROUP_FRIENDLY_CHARACTERS");
        internal static readonly WordKey GAMEPLAY_DIFF_GROUP_OTHER_FRIENDLY_CHARACTERS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_GROUP_OTHER_FRIENDLY_CHARACTERS");
        internal static readonly WordKey GAMEPLAY_DIFF_GROUP_OPPONENT_MINIONS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_GROUP_OPPONENT_MINIONS");
        internal static readonly WordKey GAMEPLAY_DIFF_GROUP_OTHER_OPPONENT_MINIONS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_GROUP_OTHER_OPPONENT_MINIONS");
        internal static readonly WordKey GAMEPLAY_DIFF_GROUP_FRIENDLY_MINIONS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_GROUP_FRIENDLY_MINIONS");
        internal static readonly WordKey GAMEPLAY_DIFF_GROUP_OTHER_FRIENDLY_MINIONS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_GROUP_OTHER_FRIENDLY_MINIONS");
        internal static readonly WordKey GAMEPLAY_DIFF_GROUP_FRIENDLY_SAME_NAME_ENTITIES = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_GROUP_FRIENDLY_SAME_NAME_ENTITIES");
        internal static readonly WordKey GAMEPLAY_DIFF_GROUP_OPPONENT_SAME_NAME_ENTITIES = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_GROUP_OPPONENT_SAME_NAME_ENTITIES");

        // Gameplay movements
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_OPPONENT_EQUIPPED_WEAPON = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_OPPONENT_EQUIPPED_WEAPON");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_PLAYER_HERO_CHANGED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_PLAYER_HERO_CHANGED");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_OPPONENT_HERO_CHANGED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_OPPONENT_HERO_CHANGED");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_PLAYER_HERO_POWER_CHANGED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_PLAYER_HERO_POWER_CHANGED");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_OPPONENT_HERO_POWER_CHANGED = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_OPPONENT_HERO_POWER_CHANGED");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_ENTITY_RETURNED_TO_PLAYER_HAND = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_ENTITY_RETURNED_TO_PLAYER_HAND");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_RETURNED_TO_PLAYER_HAND = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_RETURNED_TO_PLAYER_HAND");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_ENTITY_RETURNED_TO_OPPONENT_HAND = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_ENTITY_RETURNED_TO_OPPONENT_HAND");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_RETURNED_TO_OPPONENT_HAND = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_RETURNED_TO_OPPONENT_HAND");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_FROM_ZONE_TO_ZONE = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_FROM_ZONE_TO_ZONE");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_MOVED_FROM_ZONE_TO_ZONE = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_MOVED_FROM_ZONE_TO_ZONE");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_TO_ZONE = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_TO_ZONE");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_MOVED_TO_ZONE = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_MOVED_TO_ZONE");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_ZONES_GENERIC = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_ZONES_GENERIC");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_MOVED_ZONES_GENERIC = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_MOVED_ZONES_GENERIC");

        // Gameplay movements continued
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_PLAYER_HAND = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_PLAYER_HAND");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_PLAYER_HAND = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_PLAYER_HAND");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_OPPONENT_HAND = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_OPPONENT_HAND");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_OPPONENT_HAND = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_OPPONENT_HAND");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_PLAYER_DECK = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_PLAYER_DECK");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_PLAYER_DECK = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_PLAYER_DECK");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_OPPONENT_DECK = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_OPPONENT_DECK");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_OPPONENT_DECK = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_OPPONENT_DECK");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_PLAYER_BATTLEFIELD = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_PLAYER_BATTLEFIELD");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_PLAYER_BATTLEFIELD = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_PLAYER_BATTLEFIELD");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_OPPONENT_BATTLEFIELD = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_OPPONENT_BATTLEFIELD");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_OPPONENT_BATTLEFIELD = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_OPPONENT_BATTLEFIELD");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_CARDS_TAKEN_CONTROL_BY_PLAYER = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARDS_TAKEN_CONTROL_BY_PLAYER");
        internal static readonly WordKey GAMEPLAY_DIFF_MOVEMENT_CARDS_TAKEN_CONTROL_BY_OPPONENT = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARDS_TAKEN_CONTROL_BY_OPPONENT");

        // Gameplay spell damage
        internal static readonly WordKey GAMEPLAY_DIFF_PLAYER_GAINED_SPELL_DAMAGE = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_PLAYER_GAINED_SPELL_DAMAGE");
        internal static readonly WordKey GAMEPLAY_DIFF_PLAYER_LOST_SPELL_DAMAGE = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_PLAYER_LOST_SPELL_DAMAGE");
        internal static readonly WordKey GAMEPLAY_DIFF_OPPONENT_GAINED_SPELL_DAMAGE = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_OPPONENT_GAINED_SPELL_DAMAGE");
        internal static readonly WordKey GAMEPLAY_DIFF_OPPONENT_LOST_SPELL_DAMAGE = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_OPPONENT_LOST_SPELL_DAMAGE");

        // Gameplay mana crystals
        internal static readonly WordKey GAMEPLAY_DIFF_PLAYER_GAINED_MANA = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_PLAYER_GAINED_MANA");
        internal static readonly WordKey GAMEPLAY_DIFF_OPPONENT_GAINED_MANA = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_OPPONENT_GAINED_MANA");
        internal static readonly WordKey GAMEPLAY_DIFF_PLAYER_GAINED_MANA_AND_EMPTY_MANA_CRYSTALS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_PLAYER_GAINED_MANA_AND_EMPTY_MANA_CRYSTALS");
        internal static readonly WordKey GAMEPLAY_DIFF_OPPONENT_GAINED_MANA_AND_EMPTY_MANA_CRYSTALS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_OPPONENT_GAINED_MANA_AND_EMPTY_MANA_CRYSTALS");
        internal static readonly WordKey GAMEPLAY_DIFF_PLAYER_GAINED_EMPTY_MANA_CRYSTALS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_PLAYER_GAINED_EMPTY_MANA_CRYSTALS");
        internal static readonly WordKey GAMEPLAY_DIFF_OPPONENT_GAINED_EMPTY_MANA_CRYSTALS = new WordKey("ACCESSIBILITY_GAMEPLAY_DIFF_OPPONENT_GAINED_EMPTY_MANA_CRYSTALS");

        // Gameplay help
        internal static readonly WordKey GAMEPLAY_SEE_PLAYER_HERO_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_SEE_PLAYER_HERO_HELP");
        internal static readonly WordKey GAMEPLAY_SEE_OPPONENT_HERO_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_SEE_OPPONENT_HERO_HELP");
        internal static readonly WordKey GAMEPLAY_PRESS_ENTER_TO_SUMMON_THIS_MINION = new WordKey("ACCESSIBILITY_GAMEPLAY_PRESS_ENTER_TO_SUMMON_THIS_MINION");
        internal static readonly WordKey GAMEPLAY_CONFIRM_END_TURN_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_CONFIRM_END_TURN_HELP");
        internal static readonly WordKey GAMEPLAY_TRY_AGAIN = new WordKey("ACCESSIBILITY_GAMEPLAY_TRY_AGAIN");
        internal static readonly WordKey GAMEPLAY_SEE_VALID_OPTIONS = new WordKey("ACCESSIBILITY_GAMEPLAY_SEE_VALID_OPTIONS");
        internal static readonly WordKey GAMEPLAY_SEE_PLAYER_HAND_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_SEE_PLAYER_HAND_HELP");
        internal static readonly WordKey GAMEPLAY_COUNT_OPPONENT_HAND_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_COUNT_OPPONENT_HAND_HELP");
        internal static readonly WordKey GAMEPLAY_SEE_PLAYER_MINIONS_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_SEE_PLAYER_MINIONS_HELP");
        internal static readonly WordKey GAMEPLAY_SEE_OPPONENT_MINIONS_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_SEE_OPPONENT_MINIONS_HELP");
        internal static readonly WordKey GAMEPLAY_SEE_PLAYER_SECRETS_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_SEE_PLAYER_SECRETS_HELP");
        internal static readonly WordKey GAMEPLAY_COUNT_OPPONENT_SECRETS_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_COUNT_OPPONENT_SECRETS_HELP");
        internal static readonly WordKey GAMEPLAY_READ_PLAYER_HERO_POWER_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_READ_PLAYER_HERO_POWER_HELP");
        internal static readonly WordKey GAMEPLAY_READ_OPPONENT_HERO_POWER_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_READ_OPPONENT_HERO_POWER_HELP");
        internal static readonly WordKey GAMEPLAY_COUNT_PLAYER_DECK_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_COUNT_PLAYER_DECK_HELP");
        internal static readonly WordKey GAMEPLAY_COUNT_OPPONENT_DECK_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_COUNT_OPPONENT_DECK_HELP");
        internal static readonly WordKey GAMEPLAY_READ_PLAYER_MANA_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_READ_PLAYER_MANA_HELP");
        internal static readonly WordKey GAMEPLAY_READ_OPPONENT_MANA_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_READ_OPPONENT_MANA_HELP");
        internal static readonly WordKey GAMEPLAY_READ_CARD_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_READ_CARD_HELP");
        internal static readonly WordKey GAMEPLAY_READ_CARD_TOOLTIP_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_READ_CARD_TOOLTIP_HELP");
        internal static readonly WordKey GAMEPLAY_PLAY_CARD_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_PLAY_CARD_HELP");
        internal static readonly WordKey GAMEPLAY_TRADE_CARD_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_TRADE_CARD_HELP");
        internal static readonly WordKey GAMEPLAY_FORGE_CARD_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_FORGE_CARD_HELP");
        internal static readonly WordKey GAMEPLAY_PREPARE_CARD_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_PREPARE_CARD_HELP");
        internal static readonly WordKey GAMEPLAY_SUMMON_MINION_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_SUMMON_MINION_HELP");
        internal static readonly WordKey GAMEPLAY_POSITION_LOCATION_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_POSITION_LOCATION_HELP");
        internal static readonly WordKey GAMEPLAY_CHOICE_MODE_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_CHOICE_MODE_HELP");
        internal static readonly WordKey GAMEPLAY_HIDDEN_CHOICE_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_HIDDEN_CHOICE_HELP");
        internal static readonly WordKey GAMEPLAY_REWIND_MODE_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_REWIND_MODE_HELP");
        internal static readonly WordKey GAMEPLAY_ASSEMBLE_PARTS_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_ASSEMBLE_PARTS_HELP");
        internal static readonly WordKey GAMEPLAY_ASSEMBLE_TARGET_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_ASSEMBLE_TARGET_HELP");
        internal static readonly WordKey GAMEPLAY_ASSEMBLE_CONFIRM_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_ASSEMBLE_CONFIRM_HELP");
        internal static readonly WordKey GAMEPLAY_REROLL_CHOICE_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_REROLL_CHOICE_HELP");
        internal static readonly WordKey GAMEPLAY_CHOOSE_TARGET_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_CHOOSE_TARGET_HELP");
        internal static readonly WordKey GAMEPLAY_ATTACK_WITH_MINION_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_ATTACK_WITH_MINION_HELP");
        internal static readonly WordKey GAMEPLAY_ATTACK_WITH_HERO_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_ATTACK_WITH_HERO_HELP");
        internal static readonly WordKey GAMEPLAY_USE_HERO_POWER_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_USE_HERO_POWER_HELP");
        internal static readonly WordKey GAMEPLAY_CANCEL_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_CANCEL_HELP");
        internal static readonly WordKey GAMEPLAY_OPEN_HISTORY_LOG_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_OPEN_HISTORY_LOG_HELP");
        internal static readonly WordKey GAMEPLAY_READ_HISTORY_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_READ_HISTORY_HELP");
        internal static readonly WordKey GAMEPLAY_END_TURN_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_END_TURN_HELP");

        // Gameplay History Log
        internal static readonly WordKey GAMEPLAY_HISTORY_LOG_EMPTY = new WordKey("ACCESSIBILITY_GAMEPLAY_HISTORY_LOG_EMPTY");
        internal static readonly WordKey GAMEPLAY_HISTORY_LOG_ENTRY_FORMAT = new WordKey("ACCESSIBILITY_GAMEPLAY_HISTORY_LOG_ENTRY_FORMAT");
        internal static readonly WordKey GAMEPLAY_HISTORY_LOG_CLOSE = new WordKey("ACCESSIBILITY_GAMEPLAY_HISTORY_LOG_CLOSE");

        // Gameplay special events
        internal static readonly WordKey GAMEPLAY_SPECIAL_STARTING_PLAYER_BATTLEFIELD = new WordKey("ACCESSIBILITY_GAMEPLAY_SPECIAL_STARTING_PLAYER_BATTLEFIELD"); // See BoH Jaina 6
        internal static readonly WordKey GAMEPLAY_SPECIAL_STARTING_OPPONENT_BATTLEFIELD = new WordKey("ACCESSIBILITY_GAMEPLAY_SPECIAL_STARTING_OPPONENT_BATTLEFIELD"); // See BoH Rexxar 3

        // Mulligan
        internal static readonly WordKey GAMEPLAY_MULLIGAN_WILL_BE_REPLACED = new WordKey("ACCESSIBILITY_GAMEPLAY_MULLIGAN_WILL_BE_REPLACED");
        internal static readonly WordKey GAMEPLAY_MULLIGAN_WILL_NOT_BE_REPLACED = new WordKey("ACCESSIBILITY_GAMEPLAY_MULLIGAN_WILL_NOT_BE_REPLACED");
        internal static readonly WordKey GAMEPLAY_MULLIGAN = new WordKey("GAMEPLAY_MULLIGAN_STARTING_HAND");
        internal static readonly WordKey GAMEPLAY_MULLIGAN_KEEP_OR_REPLACE_CARDS = new WordKey("GAMEPLAY_MULLIGAN_SUBTITLE");
        internal static readonly WordKey GAMEPLAY_MULLIGAN_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_MULLIGAN_HELP");
        internal static readonly WordKey GAMEPLAY_MULLIGAN_HELP_WAITING_FOR_GAME_TO_START = new WordKey("ACCESSIBILITY_GAMEPLAY_MULLIGAN_HELP_WAITING_FOR_GAME_TO_START");

        // Starships
        internal static readonly WordKey GAMEPLAY_STARSHIP_HUD_INTRO = new WordKey("ACCESSIBILITY_GAMEPLAY_STARSHIP_HUD_INTRO");
        internal static readonly WordKey GAMEPLAY_STARSHIP_HUD_HELP = new WordKey("ACCESSIBILITY_GAMEPLAY_STARSHIP_HUD_HELP");

        // Battlegrounds
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_READ_CARD_TIER = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_READ_CARD_TIER");
        internal static readonly WordKey BATTLEGROUNDS_PARTY_PLAYER_JOINED = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_PARTY_PLAYER_JOINED");
        internal static readonly WordKey BATTLEGROUNDS_PARTY_PLAYER_DECLINED_INVITE = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_PARTY_PLAYER_DECLINED_INVITE");
        internal static readonly WordKey BATTLEGROUNDS_PARTY_PLAYER_LEFT = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_PARTY_PLAYER_LEFT");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_READ_CARD_COST = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_READ_CARD_COST");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_READ_CARD_CHRONUM_COST = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_READ_CARD_CHRONUM_COST");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_DARKMOON_TICKET = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_DARKMOON_TICKET");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_READ_CARD_PREMIUM_GOLDEN = new WordKey("GLUE_MASS_DISENCHANT_PREMIUM_TITLE");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_RECRUIT_PHASE = new WordKey("GLUE_BACON_INFO_POPUP_RECRUIT");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE = new WordKey("GLUE_BACON_INFO_POPUP_COMBAT");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_RECRUIT_PHASE_START_DESCRIBE = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_RECRUIT_PHASE_START_DESCRIBE");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_START_DESCRIBE = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_START_DESCRIBE");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_START_DESCRIBE_INCLUDE_ARMOR = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_START_DESCRIBE_INCLUDE_ARMOR");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_START_DESCRIBE_AGAINST_DEAD_PLAYER = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_START_DESCRIBE_AGAINST_DEAD_PLAYER");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_GOLD_CURRENT_AND_TOTAL = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_GOLD_CURRENT_AND_TOTAL");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_GOLD = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_GOLD");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_CHRONUM = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_CHRONUM");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_READ_REMAINING_GOLD = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_READ_REMAINING_GOLD");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_ZONE_MINIONS_FOR_SALE = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_ZONE_MINIONS_FOR_SALE");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_ZONE_PLAYER_TRINKETS = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_ZONE_PLAYER_TRINKETS");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_ZONE_OPPONENT_TRINKETS = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_ZONE_OPPONENT_TRINKETS");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_SEE_ZONE_MINIONS_FOR_SALE_EMPTY = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_SEE_ZONE_MINIONS_FOR_SALE_EMPTY");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_QUERY_BUY_MINION = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_QUERY_BUY_MINION");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_QUERY_SELL_MINION = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_QUERY_SELL_MINION");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_QUERY_FREEZE_TAVERN = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_QUERY_FREEZE_TAVERN");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_QUERY_FREEZE_TAVERN_FOR_N_GOLD = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_QUERY_FREEZE_TAVERN_FOR_N_GOLD");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_QUERY_UNFREEZE_TAVERN = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_QUERY_UNFREEZE_TAVERN");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_QUERY_REFRESH_TAVERN_FOR_N_GOLD = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_QUERY_REFRESH_TAVERN_FOR_N_GOLD");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_QUERY_UPGRADE_TAVERN_FOR_N_GOLD = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_QUERY_UPGRADE_TAVERN_FOR_N_GOLD");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_QUERY_BUY_DARK_GIFT = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_QUERY_BUY_DARK_GIFT");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_QUERY_REROLL_HERO = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_QUERY_REROLL_HERO");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_TOKENS = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_TOKENS");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_BUY_TRINKET = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_BUY_TRINKET");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_READ_ANOMALY = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_READ_ANOMALY");

        // Battlegrounds cont'd
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_QUERY_MOVE_MINION_TO_LAST_POSITION = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_QUERY_MOVE_MINION_TO_LAST_POSITION");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_QUERY_MOVE_MINION_TO_FIRST_POSITION = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_QUERY_MOVE_MINION_TO_FIRST_POSITION");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_QUERY_MOVE_MINION_BETWEEN = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_QUERY_MOVE_MINION_BETWEEN");

        // Battlegrounds in-game stats
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_LEADERBOARD_STATS_PLAYER_TRIPLES_CREATED = new WordKey("GLUE_BACON_STATS_LABEL_TRIPLES");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_LEADERBOARDS_PLAYER_STATS_DEALT_DAMAGE = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_LEADERBOARDS_PLAYER_STATS_DEALT_DAMAGE");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_LEADERBOARDS_PLAYER_STATS_TOOK_DAMAGE = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_LEADERBOARDS_PLAYER_STATS_TOOK_DAMAGE");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_LEADERBOARDS_PLAYER_STATS_TIED = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_LEADERBOARDS_PLAYER_STATS_TIED");

        // Battlegrounds diffs
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_TAVERN = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_TAVERN");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_TAVERN = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_TAVERN");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_HAND = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_HAND");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_HAND = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_HAND");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_DIFF_BARTENDER_ENTITY_FULL_NAME = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_DIFF_BARTENDER_ENTITY_FULL_NAME");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_DIFF_BARTENDER_ENTITY_FULL_NAME_IN_LIST = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_DIFF_BARTENDER_ENTITY_FULL_NAME_IN_LIST");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_DIFF_GROUP_BARTENDER_MINIONS = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_DIFF_GROUP_BARTENDER_MINIONS");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_DIFF_GROUP_OTHER_BARTENDER_MINIONS = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_DIFF_GROUP_OTHER_BARTENDER_MINIONS");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_DIFF_GROUP_BARTENDER_SAME_NAME_ENTITIES = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_DIFF_GROUP_BARTENDER_SAME_NAME_ENTITIES");

        // Battlegrounds cont'd
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_ENDED_PLAYER_WON = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_ENDED_PLAYER_WON");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_ENDED_OPPONENT_WON = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_ENDED_OPPONENT_WON");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_ENDED_N_PLAYERS_DIED = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_ENDED_N_PLAYERS_DIED");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_ENDED_N_PLAYERS_REMAINING = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_ENDED_N_PLAYERS_REMAINING");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_ZONE_HERO_BUDDY = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_ZONE_HERO_BUDDY");

        // Battlegrounds help messages
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_GOLD_HELP = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_GOLD_HELP");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_READ_TAVERN_INFORMATION_HELP = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_READ_TAVERN_INFORMATION_HELP");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_READ_HERO_BUDDY_HELP = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_READ_HERO_BUDDY_HELP");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_TRINKETS_HELP = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_TRINKETS_HELP");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_READ_NEXT_OPPONENT_STATS_HELP = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_READ_NEXT_OPPONENT_STATS_HELP");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_READ_LEADERBOARD_HELP = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_READ_LEADERBOARD_HELP");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_READ_MY_STATS_HELP = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_READ_MY_STATS_HELP");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_READ_RACES_IN_GAME_HELP = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_READ_RACES_IN_GAME_HELP");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_HERO_REROLL_HELP = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_HERO_REROLL_HELP");
        internal static readonly WordKey BATTLEGROUNDS_TIMEWARPED_TAVERN_HELP = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_TIMEWARPED_TAVERN_HELP");

        // Battlegrounds Duos
        internal static readonly WordKey BATTLEGROUNDS_DUOS_GAMEPLAY_QUERY_PASS_CARD = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_DUOS_GAMEPLAY_QUERY_PASS_CARD");
        internal static readonly WordKey BATTLEGROUNDS_DUOS_GAMEPLAY_SWITCH_TO_TEAMMATES_BOARD = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_DUOS_GAMEPLAY_SWITCH_TO_TEAMMATES_BOARD");
        internal static readonly WordKey BATTLEGROUNDS_DUOS_GAMEPLAY_SWITCH_TO_PLAYERS_BOARD = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_DUOS_GAMEPLAY_SWITCH_TO_PLAYERS_BOARD");
        internal static readonly WordKey BATTLEGROUNDS_DUOS_GAMEPLAY_TEAMMATE_CHOSE_HERO = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_DUOS_GAMEPLAY_TEAMMATE_CHOSE_HERO");

        internal static readonly WordKey BATTLEGROUNDS_DUOS_GAMEPLAY_NO_PING = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_DUOS_GAMEPLAY_NO_PING");
        internal static readonly WordKey BATTLEGROUNDS_DUOS_GAMEPLAY_ENTITY_PINGED = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_DUOS_GAMEPLAY_ENTITY_PINGED");
        internal static readonly WordKey BATTLEGROUNDS_GAMEPLAY_CARD_PINGED_LINE = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_GAMEPLAY_CARD_PINGED_LINE");
        internal static readonly WordKey BATTLEGROUNDS_DUOS_GAMEPLAY_TEAMMATES_ENTITY_FULL_NAME = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_DUOS_GAMEPLAY_TEAMMATES_ENTITY_FULL_NAME");
        internal static readonly WordKey BATTLEGROUNDS_DUOS_GAMEPLAY_PING_EXCLAMATION = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_DUOS_GAMEPLAY_PING_EXCLAMATION");
        internal static readonly WordKey BATTLEGROUNDS_DUOS_GAMEPLAY_PING_CHECK = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_DUOS_GAMEPLAY_PING_CHECK");
        internal static readonly WordKey BATTLEGROUNDS_DUOS_GAMEPLAY_PING_CROSS = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_DUOS_GAMEPLAY_PING_CROSS");
        internal static readonly WordKey BATTLEGROUNDS_DUOS_GAMEPLAY_PING_WARP = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_DUOS_GAMEPLAY_PING_WARP");
        internal static readonly WordKey BATTLEGROUNDS_DUOS_GAMEPLAY_PING_QUESTION = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_DUOS_GAMEPLAY_PING_QUESTION");

        // UI
        internal static readonly WordKey UI_POPUP = new WordKey("ACCESSIBILITY_UI_POPUP");
        internal static readonly WordKey UI_REWARDS_TITLE = new WordKey("ACCESSIBILITY_UI_REWARDS_TITLE");
        internal static readonly WordKey UI_UNKNOWN_POPUP = new WordKey("ACCESSIBILITY_UI_UNKNOWN_POPUP");

        // Alert Popup
        internal static readonly WordKey UI_ALERT_POPUP_TITLE = new WordKey("ACCESSIBILITY_UI_ALERT_POPUP_TITLE");

        // Reward scroll
        internal static readonly WordKey UI_REWARD_SCROLL_HELP = new WordKey("ACCESSIBILITY_UI_REWARD_SCROLL_HELP");

        // Quest notification popup
        internal static readonly WordKey UI_QUEST_NOTIFICATION_POPUP_HELP = new WordKey("ACCESSIBILITY_UI_QUEST_NOTIFICATION_POPUP_HELP");

        // Welcome quests
        internal static readonly WordKey UI_WELCOME_QUESTS_HELP = new WordKey("ACCESSIBILITY_UI_WELCOME_QUESTS_HELP");

        // Reward
        internal static readonly WordKey UI_REWARD_TITLE = new WordKey("ACCESSIBILITY_UI_REWARD_TITLE");
        internal static readonly WordKey UI_REWARD_HELP = new WordKey("ACCESSIBILITY_UI_REWARD_HELP");

        // Ranked intro popup
        internal static readonly WordKey UI_RANKED_INTRO_POPUP = new WordKey("ACCESSIBILITY_UI_RANKED_INTRO_POPUP");

        // Ranked bonus stars popup
        internal static readonly WordKey UI_RANKED_BONUS_STARS_POPUP = new WordKey("ACCESSIBILITY_UI_RANKED_BONUS_STARS_POPUP");

        // Set rotation rotated boosters popup
        internal static readonly WordKey UI_SET_ROTATION_ROTATED_BOOSTERS_POPUP_TITLE = new WordKey("GLUE_ROTATED_SETS_DIALOG");

        // Reconnect helper dialog
        internal static readonly WordKey UI_RECONNECT_HELPER_DIALOG_RECONNECTING = new WordKey("GLOBAL_RECONNECT_RECONNECTING_HEADER");
        internal static readonly WordKey UI_RECONNECT_HELPER_DIALOG_TITLE = new WordKey("ACCESSIBILITY_UI_RECONNECT_HELPER_DIALOG_TITLE");
        internal static readonly WordKey UI_RECONNECT_HELPER_DIALOG_OFFLINE = new WordKey("GLUE_RECONNECT_HELPER_HEADER");
        internal static readonly WordKey UI_RECONNECT_HELPER_DIALOG_RECONNECT_REQUIRED = new WordKey("GLUE_RECONNECT_HELPER_BODY");
        internal static readonly WordKey UI_RECONNECT_HELPER_DIALOG_RECONNECT_FAILED = new WordKey("GLUE_RECONNECT_HELPER_FAILED_HEADER");
        internal static readonly WordKey UI_RECONNECT_HELPER_DIALOG_NO_INTERNET = new WordKey("GLUE_RECONNECT_HELPER_ACCESS_DISABLED_BODY");
        internal static readonly WordKey UI_RECONNECT_HELPER_DIALOG_BAD_VERSION_HEADER = new WordKey("GLUE_RECONNECT_HELPER_BAD_VERSION_HEADER");
        internal static readonly WordKey UI_RECONNECT_HELPER_DIALOG_BAD_VERSION_RESET_BODY = new WordKey("GLUE_RECONNECT_HELPER_BAD_VERSION_RESET_BODY");
        internal static readonly WordKey UI_RECONNECT_HELPER_DIALOG_INACTIVE_TIMEOUT = new WordKey("GLUE_RECONNECT_HELPER_INACTIVE_TIMEOUT_BODY");
        internal static readonly WordKey UI_RECONNECT_HELPER_DIALOG_RESTART_REQUIRED = new WordKey("GLUE_RECONNECT_HELPER_RESET_REQUIRED_BODY");

        // Season end dialog
        internal static readonly WordKey UI_SEASON_END_DIALOG_RANK_EARNED = new WordKey("ACCESSIBILITY_UI_SEASON_END_DIALOG_RANK_EARNED");
        internal static readonly WordKey UI_SEASON_END_DIALOG_CHEST_EARNED = new WordKey("ACCESSIBILITY_UI_SEASON_END_DIALOG_CHEST_EARNED");
        internal static readonly WordKey UI_SEASON_END_DIALOG_CHEST_EARNED_HELP = new WordKey("ACCESSIBILITY_UI_SEASON_END_DIALOG_CHEST_EARNED_HELP");
        internal static readonly WordKey UI_SEASON_END_DIALOG_SEASON_WELCOME = new WordKey("ACCESSIBILITY_UI_SEASON_END_DIALOG_SEASON_WELCOME");
        internal static readonly WordKey UI_SEASON_END_DIALOG_REDUCED_WELCOME = new WordKey("ACCESSIBILITY_UI_SEASON_END_DIALOG_REDUCED_WELCOME");
        internal static readonly WordKey UI_SEASON_END_DIALOG_REMINDER_CHEST = new WordKey("ACCESSIBILITY_UI_SEASON_END_DIALOG_REMINDER_CHEST");
        internal static readonly WordKey UI_SEASON_END_DIALOG_REMINDER_CARDBACK = new WordKey("ACCESSIBILITY_UI_SEASON_END_DIALOG_REMINDER_CARDBACK");

        // Card list popup
        internal static readonly WordKey UI_CARD_LIST_POPUP_HELP = new WordKey("ACCESSIBILITY_UI_CARD_LIST_POPUP_HELP");

        // Chest reward display
        internal static readonly WordKey UI_CHEST_REWARD_DISPLAY_TITLE = new WordKey("ACCESSIBILITY_UI_CHEST_REWARD_DISPLAY_TITLE");
        internal static readonly WordKey UI_CHEST_REWARD_DISPLAY_HELP = new WordKey("ACCESSIBILITY_UI_CHEST_REWARD_DISPLAY_HELP");

        // Reward boxes display
        internal static readonly WordKey UI_REWARD_BOXES_DISPLAY_TITLE = new WordKey("ACCESSIBILITY_UI_REWARD_BOXES_DISPLAY_TITLE");
        internal static readonly WordKey UI_REWARD_BOXES_DISPLAY_HELP = new WordKey("ACCESSIBILITY_UI_REWARD_BOXES_DISPLAY_HELP");

        // Quests (via QuestItem)
        internal static readonly WordKey UI_QUEST_NO_NAME_XP_ONLY = new WordKey("ACCESSIBILITY_UI_QUEST_NO_NAME_XP_ONLY");
        internal static readonly WordKey UI_QUEST_REWARD_DESCRIPTION = new WordKey("ACCESSIBILITY_UI_QUEST_REWARD_DESCRIPTION");
        internal static readonly WordKey UI_QUEST_REWARD_CHOOSE_ONE_DESCRIPTION = new WordKey("ACCESSIBILITY_UI_QUEST_REWARD_CHOOSE_ONE_DESCRIPTION");

        // Quest log
        internal static readonly WordKey UI_QUEST_LOG_NO_QUESTS = new WordKey("ACCESSIBILITY_UI_QUEST_LOG_NO_QUESTS");
        internal static readonly WordKey UI_QUEST_LOG_ABANDON_QUEST = new WordKey("ACCESSIBILITY_UI_QUEST_LOG_ABANDON_QUEST");
        internal static readonly WordKey UI_QUEST_LOG_REROLL_QUEST = new WordKey("ACCESSIBILITY_UI_QUEST_LOG_REROLL_QUEST");

        // Rewards track XP gains
        internal static readonly WordKey UI_TRACK_REWARD_LEVEL_UP = new WordKey("ACCESSIBILITY_UI_TRACK_REWARD_LEVEL_UP");
        internal static readonly WordKey UI_TRACK_REWARD_XP_GAIN = new WordKey("ACCESSIBILITY_UI_TRACK_REWARD_XP_GAIN");
        internal static readonly WordKey UI_TRACK_REWARD_XP_GAIN_FROM_QUEST = new WordKey("ACCESSIBILITY_UI_TRACK_REWARD_XP_GAIN_FROM_QUEST");

        // Rank changes
        internal static readonly WordKey UI_RANK_CHANGE_UI_CURRENT_RANK = new WordKey("ACCESSIBILITY_UI_RANK_CHANGE_UI_CURRENT_RANK");
        internal static readonly WordKey UI_RANK_CHANGE_UI_NEW_RANK = new WordKey("ACCESSIBILITY_UI_RANK_CHANGE_UI_NEW_RANK");
        internal static readonly WordKey UI_RANK_CHANGE_UI_CURRENT_STARS = new WordKey("ACCESSIBILITY_UI_RANK_CHANGE_UI_CURRENT_STARS");
        internal static readonly WordKey UI_RANK_CHANGE_UI_EARNED_STARS = new WordKey("ACCESSIBILITY_UI_RANK_CHANGE_UI_EARNED_STARS");
        internal static readonly WordKey UI_RANK_CHANGE_UI_LOST_STARS = new WordKey("ACCESSIBILITY_UI_RANK_CHANGE_UI_LOST_STARS");
        internal static readonly WordKey UI_RANK_CHANGE_UI_STAR_BONUS_MULT = new WordKey("ACCESSIBILITY_UI_RANK_CHANGE_UI_STAR_BONUS_MULT");
        internal static readonly WordKey UI_RANK_CHANGE_UI_WIN_STREAK_MULT = new WordKey("ACCESSIBILITY_UI_RANK_CHANGE_UI_WIN_STREAK_MULT");

        // Battlegrounds UI stuff
        internal static readonly WordKey UI_BATTLEGROUNDS_RATING_CHANGE_INCREASED = new WordKey("ACCESSIBILITY_UI_BATTLEGROUNDS_RATING_CHANGE_INCREASED");
        internal static readonly WordKey UI_BATTLEGROUNDS_RATING_CHANGE_DECREASED = new WordKey("ACCESSIBILITY_UI_BATTLEGROUNDS_RATING_CHANGE_DECREASED");
        internal static readonly WordKey UI_BATTLEGROUNDS_RATING_CHANGE_NEW_RATING = new WordKey("ACCESSIBILITY_UI_BATTLEGROUNDS_RATING_CHANGE_NEW_RATING");
        internal static readonly WordKey UI_BATTLEGROUNDS_RATING_NO_CHANGE = new WordKey("ACCESSIBILITY_UI_BATTLEGROUNDS_RATING_NO_CHANGE");
        internal static readonly WordKey UI_BATTLEGROUNDS_MULLIGAN_PLAYERS_READY = new WordKey("ACCESSIBILITY_UI_BATTLEGROUNDS_MULLIGAN_PLAYERS_READY");

        // Rewards
        internal static readonly WordKey UI_REWARD_TYPE_REWARD_PACKAGE = new WordKey("ACCESSIBILITY_UI_REWARD_TYPE_REWARD_PACKAGE");
        internal static readonly WordKey UI_REWARD_TYPE_ARCANE_DUST = new WordKey("GLUE_CRAFTING_ARCANEDUST");
        internal static readonly WordKey UI_REWARD_TYPE_ONE_CARD_PACK = new WordKey("ACCESSIBILITY_UI_REWARD_TYPE_ONE_CARD_PACK");
        internal static readonly WordKey UI_REWARD_TYPE_ONE_CARD = new WordKey("ACCESSIBILITY_UI_REWARD_TYPE_ONE_CARD");
        internal static readonly WordKey UI_REWARD_TYPE_ONE_CARD_BACK = new WordKey("ACCESSIBILITY_UI_REWARD_TYPE_ONE_CARD_BACK");
        internal static readonly WordKey UI_REWARD_TYPE_GOLD = new WordKey("GLUE_TOOLTIP_GOLD_HEADER");
        internal static readonly WordKey UI_REWARD_TYPE_ONE_MOUNT = new WordKey("ACCESSIBILITY_UI_REWARD_TYPE_ONE_MOUNT");
        internal static readonly WordKey UI_REWARD_TYPE_ARCANE_ORBS = new WordKey("GLUE_TOOLTIP_BOOSTER_CURRENCY_HEADER");
        internal static readonly WordKey UI_REWARD_TYPE_ONE_MINI_SET = new WordKey("ACCESSIBILITY_UI_REWARD_TYPE_ONE_MINI_SET");
        internal static readonly WordKey UI_REWARD_TYPE_UNKNOWN = new WordKey("ACCESSIBILITY_UI_REWARD_TYPE_UNKNOWN");
        internal static readonly WordKey UI_REWARD_N_TICKETS = new WordKey("ACCESSIBILITY_UI_REWARD_N_TICKETS");
        internal static readonly WordKey UI_REWARD_MINI_SET_WITH_N_CARDS = new WordKey("ACCESSIBILITY_UI_REWARD_MINI_SET_WITH_N_CARDS");
        internal static readonly WordKey UI_REWARD_N_ARCANE_ORBS = new WordKey("ACCESSIBILITY_UI_REWARD_N_ARCANE_ORBS");
        internal static readonly WordKey UI_REWARD_N_ARCANE_DUST = new WordKey("ACCESSIBILITY_UI_REWARD_N_ARCANE_DUST");
        internal static readonly WordKey UI_REWARD_N_CARD_PACKS = new WordKey("ACCESSIBILITY_UI_REWARD_N_CARD_PACKS");
        internal static readonly WordKey UI_REWARD_N_GOLD = new WordKey("ACCESSIBILITY_UI_REWARD_N_GOLD");
        internal static readonly WordKey UI_REWARD_CARD_FROM_CLASS = new WordKey("ACCESSIBILITY_UI_REWARD_CARD_FROM_CLASS");
        internal static readonly WordKey UI_REWARD_CORE_CARD_FROM_CLASS = new WordKey("ACCESSIBILITY_UI_REWARD_CORE_CARD_FROM_CLASS");
        internal static readonly WordKey UI_REWARD_GOLDEN_HERO = new WordKey("ACCESSIBILITY_UI_REWARD_GOLDEN_HERO");
        internal static readonly WordKey UI_REWARD_CLASS_HERO = new WordKey("ACCESSIBILITY_UI_REWARD_CLASS_HERO");
        internal static readonly WordKey UI_REWARD_CLASS_UNLOCK_PROGRESS = new WordKey("ACCESSIBILITY_UI_REWARD_CLASS_UNLOCK_PROGRESS");
        internal static readonly WordKey UI_REWARD_NEW_CLASS_UNLOCKED = new WordKey("GLUE_CLASS_UNLOCKED_CLASS");
        internal static readonly WordKey UI_REWARD_CARD = new WordKey("ACCESSIBILITY_UI_REWARD_CARD");
        internal static readonly WordKey UI_REWARD_N_HERO_SKINS = new WordKey("ACCESSIBILITY_UI_REWARD_N_HERO_SKINS");
        internal static readonly WordKey UI_REWARD_N_CARD_BACKS = new WordKey("ACCESSIBILITY_UI_REWARD_N_CARD_BACKS");
        internal static readonly WordKey UI_REWARD_N_ARENA_TICKETS = new WordKey("ACCESSIBILITY_UI_REWARD_N_ARENA_TICKETS");
        internal static readonly WordKey UI_REWARD_N_RUNESTONES = new WordKey("ACCESSIBILITY_UI_REWARD_N_RUNESTONES");
        internal static readonly WordKey UI_REWARD_N_ADVENTURES = new WordKey("ACCESSIBILITY_UI_REWARD_N_ADVENTURES");
        internal static readonly WordKey UI_REWARD_N_TAVERN_BRAWL_TICKETS = new WordKey("ACCESSIBILITY_UI_REWARD_N_TAVERN_BRAWL_TICKETS");
        internal static readonly WordKey UI_REWARD_N_CUSTOM_COINS = new WordKey("ACCESSIBILITY_UI_REWARD_N_CUSTOM_COINS");
        internal static readonly WordKey UI_REWARD_XP_BOOST = new WordKey("ACCESSIBILITY_UI_REWARD_XP_BOOST");
        internal static readonly WordKey UI_REWARD_N_MINI_SETS = new WordKey("ACCESSIBILITY_UI_REWARD_N_MINI_SETS");
        internal static readonly WordKey UI_REWARD_N_BATTLEGROUNDS_HERO_SKINS = new WordKey("ACCESSIBILITY_UI_REWARD_N_BATTLEGROUNDS_HERO_SKINS");
        internal static readonly WordKey UI_REWARD_N_BATTLEGROUNDS_GUIDE_SKINS = new WordKey("ACCESSIBILITY_UI_REWARD_N_BATTLEGROUNDS_GUIDE_SKINS");
        internal static readonly WordKey UI_REWARD_N_BATTLEGROUNDS_EMOTES = new WordKey("ACCESSIBILITY_UI_REWARD_N_BATTLEGROUNDS_EMOTES");
        internal static readonly WordKey UI_REWARD_N_BATTLEGROUNDS_STRIKES = new WordKey("ACCESSIBILITY_UI_REWARD_N_BATTLEGROUNDS_STRIKES");
        internal static readonly WordKey UI_REWARD_DECK = new WordKey("ACCESSIBILITY_UI_REWARD_DECK");
        internal static readonly WordKey UI_REWARD_LOANER_DECKS = new WordKey("ACCESSIBILITY_UI_REWARD_LOANER_DECKS");
        internal static readonly WordKey UI_REWARD_GAME_MODE = new WordKey("ACCESSIBILITY_UI_REWARD_GAME_MODE");
        internal static readonly WordKey UI_REWARD_NEW_CLASS_STRENGTHS = new WordKey("ACCESSIBILITY_UI_REWARD_NEW_CLASS_STRENGTHS");
        internal static readonly WordKey UI_REWARD_NEW_CLASS_WEAKNESSES = new WordKey("ACCESSIBILITY_UI_REWARD_NEW_CLASS_WEAKNESSES");
        internal static readonly WordKey UI_REWARD_N_BATTLEGROUNDS_TOKENS = new WordKey("ACCESSIBILITY_UI_REWARD_N_BATTLEGROUNDS_TOKENS");

        // Choose free deck UI
        internal static readonly WordKey UI_CHOOSE_FREE_DECK_TITLE = new WordKey("GLUE_FREE_DECK_POPUP_TITLE");

        // Social
        internal static readonly WordKey UI_SOCIAL_MENU_NAME = new WordKey("ACCESSIBILITY_UI_SOCIAL_MENU_NAME");
        internal static readonly WordKey UI_SOCIAL_BATTLETAG_COPIED_TO_CLIPBOARD = new WordKey("ACCESSIBILITY_UI_SOCIAL_BATTLETAG_COPIED_TO_CLIPBOARD");
        internal static readonly WordKey UI_SOCIAL_CHAT_MESSAGE_RECEIVED = new WordKey("ACCESSIBILITY_UI_SOCIAL_CHAT_MESSAGE_RECEIVED");
        internal static readonly WordKey UI_SOCIAL_CHAT_MESSAGE_SENT = new WordKey("ACCESSIBILITY_UI_SOCIAL_CHAT_MESSAGE_SENT");
        internal static readonly WordKey UI_SOCIAL_CHAT_SEND_MESSAGE = new WordKey("ACCESSIBILITY_UI_SOCIAL_CHAT_SEND_MESSAGE");
        internal static readonly WordKey UI_SOCIAL_CHAT_TYPE_MESSAGE_PROMPT = new WordKey("ACCESSIBILITY_UI_SOCIAL_CHAT_TYPE_MESSAGE_PROMPT");
        internal static readonly WordKey UI_SOCIAL_INVITE_TO_BRAWL = new WordKey("ACCESSIBILITY_UI_SOCIAL_INVITE_TO_BRAWL");
        internal static readonly WordKey UI_SOCIAL_INVITE_FRIEND_TO_BG = new WordKey("ACCESSIBILITY_UI_SOCIAL_INVITE_FRIEND_TO_BG");
        internal static readonly WordKey UI_SOCIAL_FRIEND_NO_CHALLENGE = new WordKey("ACCESSIBILITY_UI_SOCIAL_FRIEND_NO_CHALLENGE");

        // Reporting popup
        internal static readonly WordKey UI_REPORTING_POPUP_NO_SUBCOMPLAINTS_SELECTED = new WordKey("ACCESSIBILITY_UI_REPORTING_POPUP_NO_SUBCOMPLAINTS_SELECTED");

        // Rewards Track
        internal static readonly WordKey UI_REWARDS_TRACK_READ_LEVEL = new WordKey("ACCESSIBILITY_UI_REWARDS_TRACK_READ_LEVEL");
        internal static readonly WordKey UI_REWARDS_TRACK_XP_PROGRESS = new WordKey("ACCESSIBILITY_UI_REWARDS_TRACK_XP_PROGRESS");
        internal static readonly WordKey UI_REWARDS_TRACK_CLAIM_REWARDS = new WordKey("ACCESSIBILITY_UI_REWARDS_TRACK_CLAIM_REWARDS");
        internal static readonly WordKey UI_REWARDS_TRACK_CLAIM_REWARDS_NO_REWARDS = new WordKey("ACCESSIBILITY_UI_REWARDS_TRACK_CLAIM_REWARDS_NO_REWARDS");
        internal static readonly WordKey UI_REWARDS_TRACK_DECK_CHOICE_CONFIRMATION_PROMPT = new WordKey("ACCESSIBILITY_UI_REWARDS_TRACK_DECK_CHOICE_CONFIRMATION_PROMPT");
        internal static readonly WordKey UI_REWARDS_TRACK_BROWSE_DECK_HELP = new WordKey("ACCESSIBILITY_UI_REWARDS_TRACK_BROWSE_DECK_HELP");

        // Shop
        internal static readonly WordKey UI_SHOP_READ_GOLD = new WordKey("ACCESSIBILITY_UI_SHOP_READ_GOLD");
        internal static readonly WordKey UI_SHOP_READ_RUNESTONES = new WordKey("ACCESSIBILITY_UI_SHOP_READ_RUNESTONES");
        internal static readonly WordKey UI_SHOP_READ_ARCANE_ORBS = new WordKey("ACCESSIBILITY_UI_SHOP_READ_ARCANE_ORBS");
        internal static readonly WordKey UI_SHOP_ITEM_READ_DESCRIPTION = new WordKey("ACCESSIBILITY_UI_SHOP_ITEM_READ_DESCRIPTION");
        internal static readonly WordKey UI_SHOP_ITEM_BUY_FOR_N_GOLD = new WordKey("ACCESSIBILITY_UI_SHOP_ITEM_BUY_FOR_N_GOLD");
        internal static readonly WordKey UI_SHOP_ITEM_BUY_FOR_N_RUNESTONES = new WordKey("ACCESSIBILITY_UI_SHOP_ITEM_BUY_FOR_N_RUNESTONES");
        internal static readonly WordKey UI_SHOP_ITEM_BUY_FOR_N_ARCANE_ORBS = new WordKey("ACCESSIBILITY_UI_SHOP_ITEM_BUY_FOR_N_ARCANE_ORBS");
        internal static readonly WordKey UI_SHOP_ITEM_GET_FOR_FREE = new WordKey("ACCESSIBILITY_UI_SHOP_ITEM_GET_FOR_FREE");
        internal static readonly WordKey UI_SHOP_READ_CARDS = new WordKey("ACCESSIBILITY_UI_SHOP_READ_CARDS");
        internal static readonly WordKey UI_SHOP_READ_CARDS_HELP = new WordKey("ACCESSIBILITY_UI_SHOP_READ_CARDS_HELP");
        internal static readonly WordKey UI_SHOP_PURCHASE_COMPLETE_GOLD_REMAINING = new WordKey("ACCESSIBILITY_UI_SHOP_PURCHASE_COMPLETE_GOLD_REMAINING");
        internal static readonly WordKey UI_SHOP_PURCHASE_COMPLETE_RUNESTONES_REMAINING = new WordKey("ACCESSIBILITY_UI_SHOP_PURCHASE_COMPLETE_RUNESTONES_REMAINING");
        internal static readonly WordKey UI_SHOP_PURCHASE_COMPLETE_ARCANE_ORBS_REMAINING = new WordKey("ACCESSIBILITY_UI_SHOP_PURCHASE_COMPLETE_ARCANE_ORBS_REMAINING");
        internal static readonly WordKey UI_SHOP_NOT_ENOUGH_RUNESTONES = new WordKey("ACCESSIBILITY_UI_SHOP_NOT_ENOUGH_RUNESTONES");
        internal static readonly WordKey UI_SHOP_NOT_ENOUGH_ARCANE_ORBS = new WordKey("ACCESSIBILITY_UI_SHOP_NOT_ENOUGH_ARCANE_ORBS");
        internal static readonly WordKey UI_SHOP_CURRENCY_CONVERSION_PAGE_HELP = new WordKey("ACCESSIBILITY_UI_SHOP_CURRENCY_CONVERSION_PAGE_HELP");
        internal static readonly WordKey UI_SHOP_CURRENCY_CONVERSION_PAGE_MAX_AMOUNT = new WordKey("ACCESSIBILITY_UI_SHOP_CURRENCY_CONVERSION_PAGE_MAX_AMOUNT");

        // Screens
        internal static readonly WordKey SCREEN_GO_BACK = new WordKey("ACCESSIBILITY_SCREEN_GO_BACK");

        // Fatal error screen
        internal static readonly WordKey SCREEN_FATAL_ERROR_SCREEN_TITLE = new WordKey("ACCESSIBILITY_SCREEN_FATAL_ERROR_SCREEN_TITLE");

        // End game screen
        internal static readonly WordKey SCREEN_END_GAME_SCREEN_HERO_LEVEL_UP = new WordKey("ACCESSIBILITY_SCREEN_END_GAME_SCREEN_HERO_LEVEL_UP");

        // Coose adventurer screen
        internal static readonly WordKey SCREEN_CHOOSE_ADVENTURER_SCREEN_TITLE = new WordKey("ACCESSIBILITY_SCREEN_CHOOSE_ADVENTURER_SCREEN_TITLE");
        internal static readonly WordKey SCREEN_CHOOSE_ADVENTURER_SCREEN_HERO_CHOSEN_HELP = new WordKey("ACCESSIBILITY_SCREEN_CHOOSE_ADVENTURER_SCREEN_HERO_CHOSEN_HELP");

        // Adventure screen
        internal static readonly WordKey SCREEN_ADVENTURE_SCREEN_TITLE = new WordKey("ACCESSIBILITY_SCREEN_ADVENTURE_SCREEN_TITLE");
        internal static readonly WordKey SCREEN_ADVENTURE_SCREEN_CHOOSE_ADVENTURER_TITLE = new WordKey("GLUE_CHOOSE_YOUR_HERO");
        internal static readonly WordKey SCREEN_ADVENTURE_SCREEN_CHOOSE_CHAPTER_TITLE = new WordKey("ACCESSIBILITY_SCREEN_CHOOSE_CHAPTER_TITLE");
        internal static readonly WordKey SCREEN_ADVENTURE_SCREEN_CHOOSE_MISSION_TITLE = new WordKey("ACCESSIBILITY_SCREEN_CHOOSE_MISSION_TITLE");
        internal static readonly WordKey SCREEN_ADVENTURE_SCREEN_CHOOSE_MISSION_OPTION = new WordKey("ACCESSIBILITY_SCREEN_CHOOSE_MISSION_OPTION");
        internal static readonly WordKey SCREEN_ADVENTURE_SCREEN_MISSION_LOCKED = new WordKey("ACCESSIBILITY_SCREEN_MISSION_LOCKED");
        internal static readonly WordKey SCREEN_ADVENTURE_SCREEN_MISSION_AVAILABLE = new WordKey("ACCESSIBILITY_SCREEN_MISSION_AVAILABLE");
        internal static readonly WordKey SCREEN_ADVENTURE_SCREEN_MISSION_COMPLETED = new WordKey("ACCESSIBILITY_SCREEN_MISSION_COMPLETED");
        internal static readonly WordKey SCREEN_ADVENTURE_SCREEN_PLAYING_MISSION_LOCKED = new WordKey("ACCESSIBILITY_SCREEN_PLAYING_LOCKED_MISSION");
        internal static readonly WordKey SCREEN_ADVENTURE_SCREEN_ADVENTURE_MENU_TITLE = new WordKey("ACCESSIBILITY_SCREEN_ADVENTURE_SCREEN_ADVENTURE_MENU_TITLE");
        internal static readonly WordKey SCREEN_ADVENTURE_SCREEN_ADVENTURE_MENU_PLAY_OPTION = new WordKey("ACCESSIBILITY_SCREEN_ADVENTURE_SCREEN_ADVENTURE_MENU_PLAY_OPTION");
        internal static readonly WordKey SCREEN_ADVENTURE_SCREEN_ADVENTURE_MENU_READ_DECK_OPTION = new WordKey("ACCESSIBILITY_SCREEN_ADVENTURE_SCREEN_ADVENTURE_MENU_READ_DECK_OPTION");
        internal static readonly WordKey SCREEN_ADVENTURE_SCREEN_ADVENTURE_MENU_RETIRE_OPTION = new WordKey("ACCESSIBILITY_SCREEN_ADVENTURE_SCREEN_ADVENTURE_MENU_RETIRE_OPTION");
        internal static readonly WordKey SCREEN_ADVENTURE_SCREEN_WAITING_FOR_VO_HELP = new WordKey("ACCESSIBILITY_SCREEN_ADVENTURE_SCREEN_WAITING_FOR_VO_HELP");
        internal static readonly WordKey SCREEN_ADVENTURE_SCREEN_READING_DECK_HELP = new WordKey("ACCESSIBILITY_SCREEN_ADVENTURE_SCREEN_READING_DECK_HELP");
        internal static readonly WordKey SCREEN_ADVENTURE_SCREEN_CANT_READ_DECK = new WordKey("ACCESSIBILITY_SCREEN_ADVENTURE_SCREEN_CANT_READ_DECK");
        internal static readonly WordKey SCREEN_ADVENTURE_SCREEN_ADVENTURE_COMPLETE = new WordKey("ACCESSIBILITY_SCREEN_ADVENTURE_SCREEN_ADVENTURE_COMPLETE");
        internal static readonly WordKey SCREEN_ADVENTURE_SCREEN_PROGRESS_MESSAGE = new WordKey("ACCESSIBILITY_SCREEN_ADVENTURE_SCREEN_PROGRESS_MESSAGE");

        // Choose adventure screen
        internal static readonly WordKey SCREEN_CHOOSE_ADVENTURE_SCREEN_MENU_TITLE = new WordKey("ACCESSIBILITY_SCREEN_CHOOSE_ADVENTURE_SCREEN_MENU_TITLE");

        // Choose opponent menu
        internal static readonly WordKey SCREEN_CHOOSE_OPPONENT_MENU_TITLE = new WordKey("GLUE_CHOOSE_OPPONENT");
        internal static readonly WordKey SCREEN_CHOOSE_OPPONENT_MENU_UNDEFEATED_OPPONENT_LABEL = new WordKey("ACCESSIBILITY_SCREEN_CHOOSE_OPPONENT_MENU_UNDEFEATED_OPPONENT_LABEL");

        // Choose deck screen
        internal static readonly WordKey SCREEN_CHOOSE_DECK_TITLE = new WordKey("GLUE_CHOOSE_YOUR_DECK");
        internal static readonly WordKey SCREEN_CHOOSE_DECK_HERO_LEVEL = new WordKey("GLOBAL_PROGRESSION_TOOLTIP_CLASS_DEFAULT_DESC");
        internal static readonly WordKey SCREEN_CHOOSE_DECK_COLLECTION_AVAILABLE = new WordKey("ACCESSIBILITY_CHOOSE_DECK_COLLECTION_AVAILABLE");

        // My collection screen
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_BROWSE_COLLECTION = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_BROWSE_COLLECTION");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_MY_DECKS = new WordKey("GLUE_COLLECTION_MY_DECKS");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_NEW_DECK = new WordKey("GLUE_COLLECTION_NEW_DECK");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_EDIT_DECK");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_DELETE_DECK = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_DELETE_DECK");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_RECIPE_OWNED_CARDS_COUNT = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_RECIPE_OWNED_CARDS_COUNT");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_RECIPE_CHOOSE_HELP = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_RECIPE_CHOOSE_HELP");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_CUSTOM_DECK_CHOOSE_HELP = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_CUSTOM_DECK_CHOOSE_HELP");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_ADD_CARDS_OPTION = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_ADD_CARDS_OPTION");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_SEE_DECK_OPTION = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_SEE_DECK_OPTION");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_SEE_SIDEBOARD_OPTION = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_SEE_SIDEBOARD_OPTION");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_LOAD_SAVED_VERSION_OPTION = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_LOAD_SAVED_VERSION_OPTION");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_BACK_TO_DECK_OPTION = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_BACK_TO_DECK_OPTION");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_SEE_DECK_OPTION_EMPTY_DECK = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_SEE_DECK_OPTION_EMPTY_DECK");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_SEE_DECK_OPTION_EMPTY_SIDEBOARD = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_SEE_DECK_OPTION_EMPTY_SIDEBOARD");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK_INVALID_CARD = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_EDIT_DECK_INVALID_CARD");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK_SIDEBOARD = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_EDIT_DECK_SIDEBOARD");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_RENAME_DECK_OPTION = new WordKey("GLUE_COLLECTION_DECK_RENAME");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_COPY_DECK_OPTION = new WordKey("GLUE_COLLECTION_DECK_COPY_TOOLTIP_HEADLINE");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK_CARDS_IN_DECK = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_EDIT_DECK_CARDS_IN_DECK");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK_COST_OF_MINIONS_IN_DECK = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_EDIT_DECK_COST_OF_MINIONS_IN_DECK");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK_CARDS_IN_SIDEBOARD = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_EDIT_DECK_CARDS_IN_SIDEBOARD");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK_FORMAT_CHANGED = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_EDIT_DECK_FORMAT_CHANGED");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_COLLECTION_PAGE_NUM = new WordKey("GLUE_COLLECTION_PAGE_NUM");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_READ_COLLECTION_HELP = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_READ_COLLECTION_HELP");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_READ_COLLECTION_FILTERS_HELP = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_READ_COLLECTION_FILTERS_HELP");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_READ_COINS_HELP = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_READ_COINS_HELP");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_READ_CARD_BACKS_HELP = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_READ_CARD_BACKS_HELP");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_READ_HERO_SKINS_HELP = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_READ_HERO_SKINS_HELP");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_READ_BATTLEGROUNDS_HERO_SKINS_HELP = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_READ_BATTLEGROUNDS_HERO_SKINS_HELP");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK_ADD_CARD_HELP = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_EDIT_DECK_ADD_CARD_HELP");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK_REMOVE_CARD_HELP = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_EDIT_DECK_REMOVE_CARD_HELP");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK_CRAFT_CARD_HELP = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_EDIT_DECK_CRAFT_CARD_HELP");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_EDIT_DECK_RENAME_DECK_PROMPT = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_EDIT_DECK_RENAME_DECK_PROMPT");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_SEARCH_PROMPT = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_SEARCH_PROMPT");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_MANA_FILTER_ON = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_MANA_FILTER_ON");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_MANA_FILTER_OFF = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_MANA_FILTER_OFF");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_CHANGE_SET = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_CHANGE_SET");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_FAVORITE_HERO_SKIN_SET = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_FAVORITE_HERO_SKIN_SET");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_FAVORITE_BATTLEGROUNDS_GUIDE_SKIN_SET = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_FAVORITE_BATTLEGROUNDS_GUIDE_SKIN_SET");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_FAVORITE_BATTLEGROUNDS_FINISHER_SET = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_FAVORITE_BATTLEGROUNDS_FINISHER_SET");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_FAVORITE_CARD_BACK_SET = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_FAVORITE_CARD_BACK_SET");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_FAVORITE_COIN_SET = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_FAVORITE_COIN_SET");

        // Crafting
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARDS = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARDS");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_CRAFTING_READ_DUST = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_CRAFTING_READ_DUST");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_CRAFTING_MASS_DISENCHANT_FOR_N_DUST = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_CRAFTING_MASS_DISENCHANT_FOR_N_DUST");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_CRAFTING_READ_CARD = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_CRAFTING_READ_CARD");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_CRAFTING_READ_RELATED_CARDS = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_CRAFTING_READ_RELATED_CARDS");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_CRAFTING_READ_FLAVOR = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_CRAFTING_READ_FLAVOR");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARD_FOR_N_DUST = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARD_FOR_N_DUST");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_CRAFTING_DISENCHANT_CARD_FOR_N_DUST = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_CRAFTING_DISENCHANT_CARD_FOR_N_DUST");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARD_ERROR_NOT_ENOUGH_DUST = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARD_ERROR_NOT_ENOUGH_DUST");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARD_ERROR_CARD_LIMIT_REACHED = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARD_ERROR_CARD_LIMIT_REACHED");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARD_DONE = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARD_DONE");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_CRAFTING_DISENCHANT_DONE = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_CRAFTING_DISENCHANT_DONE");

        // Battlegrounds collection
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_BROWSE_HERO_SKINS = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_BROWSE_HERO_SKINS");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_BROWSE_GUIDE_SKINS = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_BROWSE_GUIDE_SKINS");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_BROWSE_FINISHERS = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_BROWSE_FINISHERS");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_HERO_SKIN_FILTER_MODE_OWNED = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_HERO_SKIN_FILTER_MODE_OWNED");
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_HERO_SKIN_FILTER_MODE_ALL = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_HERO_SKIN_FILTER_MODE_ALL");

        // Pack opening screen
        internal static readonly WordKey SCREEN_PACK_OPENING_OPEN_CARDS_HELP = new WordKey("ACCESSIBILITY_SCREEN_PACK_OPENING_OPEN_CARDS_HELP");
        internal static readonly WordKey SCREEN_PACK_OPENING_MASS_PACK_OPENING_HELP = new WordKey("ACCESSIBILITY_SCREEN_PACK_OPENING_MASS_PACK_OPENING_HELP");
        internal static readonly WordKey SCREEN_PACK_OPENING_CATCHUP_PACK_OPENING_HELP = new WordKey("ACCESSIBILITY_SCREEN_PACK_OPENING_CATCHUP_PACK_OPENING_HELP");
        internal static readonly WordKey SCREEN_PACK_OPENING_NO_CARD_PACKS = new WordKey("ACCESSIBILITY_SCREEN_PACK_OPENING_NO_CARD_PACKS");

        // Mass pack opening
        internal static readonly WordKey MASS_PACK_OPENING_QUANTITY_PROMPT = new WordKey("ACCESSIBILITY_MASS_PACK_OPENING_QUANTITY_PROMPT");
        internal static readonly WordKey MASS_PACK_OPENING_QUANTITY_PROMPT_ERROR = new WordKey("ACCESSIBILITY_MASS_PACK_OPENING_QUANTITY_PROMPT_ERROR");

        internal static readonly WordKey MASS_PACK_OPENING_SUMMARY_LEGENDARY_COUNT = new WordKey("ACCESSIBILITY_MASS_PACK_OPENING_SUMMARY_LEGENDARY_COUNT");
        internal static readonly WordKey MASS_PACK_OPENING_SUMMARY_EPIC_COUNT = new WordKey("ACCESSIBILITY_MASS_PACK_OPENING_SUMMARY_EPIC_COUNT");
        internal static readonly WordKey MASS_PACK_OPENING_SUMMARY_RARE_COUNT = new WordKey("ACCESSIBILITY_MASS_PACK_OPENING_SUMMARY_RARE_COUNT");
        internal static readonly WordKey MASS_PACK_OPENING_SUMMARY_COMMON_COUNT = new WordKey("ACCESSIBILITY_MASS_PACK_OPENING_SUMMARY_COMMON_COUNT");
        internal static readonly WordKey MASS_PACK_OPENING_SUMMARY_CLASS_COUNT = new WordKey("ACCESSIBILITY_MASS_PACK_OPENING_SUMMARY_CLASS_COUNT");
        internal static readonly WordKey MASS_PACK_OPENING_SUMMARY_HELP = new WordKey("ACCESSIBILITY_MASS_PACK_OPENING_SUMMARY_HELP");

        // Deck picker
        internal static readonly WordKey SCREEN_DECK_PICKER_TRAY_DISPLAY_LOANER_DECK = new WordKey("ACCESSIBILITY_SCREEN_DECK_PICKER_TRAY_DISPLAY_LOANER_DECK");

        // Hearthstone/Play screen
        internal static readonly WordKey SCREEN_HEARTHSTONE_RANKED_READ_RANK = new WordKey("ACCESSIBILITY_SCREEN_HEARTHSTONE_RANKED_READ_RANK");
        internal static readonly WordKey SCREEN_HEARTHSTONE_RANKED_READ_RANK_CURRENT_STARS = new WordKey("ACCESSIBILITY_SCREEN_HEARTHSTONE_RANKED_READ_RANK_CURRENT_STARS");
        internal static readonly WordKey SCREEN_HEARTHSTONE_RANKED_READ_RANK_CURRENT_STAR_BONUS = new WordKey("ACCESSIBILITY_SCREEN_HEARTHSTONE_RANKED_READ_RANK_CURRENT_STAR_BONUS");

        // Hearthstone (virtual) menu
        internal static readonly WordKey SCREEN_HEARTHSTONE_PLAY_RANKED = new WordKey("GLOBAL_PLAY_RANKED");
        internal static readonly WordKey SCREEN_HEARTHSTONE_PLAY_CASUAL = new WordKey("GLUE_PLAY_CASUAL");
        internal static readonly WordKey SCREEN_HEARTHSTONE_PLAY_HEARTHSTONE = new WordKey("ACCESSIBILITY_SCREEN_HEARTHSTONE_PLAY_HEARTHSTONE");
        internal static readonly WordKey SCREEN_HEARTHSTONE_PLAY_STANDARD = new WordKey("GLOBAL_PLAY_STANDARD");
        internal static readonly WordKey SCREEN_HEARTHSTONE_PLAY_WILD = new WordKey("GLOBAL_PLAY_WILD");

        // Battlegrounds screen menus
        internal static readonly WordKey SCREEN_BATTLEGROUNDS_SEE_PARTY = new WordKey("ACCESSIBILITY_SCREEN_BATTLEGROUNDS_SEE_PARTY");
        internal static readonly WordKey SCREEN_BATTLEGROUNDS_READ_STATS = new WordKey("ACCESSIBILITY_SCREEN_BATTLEGROUNDS_READ_STATS");
        internal static readonly WordKey SCREEN_BATTLEGROUNDS_OPTIONS_NARRATE_ATTACKS = new WordKey("ACCESSIBILITY_SCREEN_BATTLEGROUNDS_OPTIONS_NARRATE_ATTACKS");
        internal static readonly WordKey SCREEN_BATTLEGROUNDS_SWITCH_TO_DUOS = new WordKey("ACCESSIBILITY_SCREEN_BATTLEGROUNDS_SWITCH_TO_DUOS");
        internal static readonly WordKey SCREEN_BATTLEGROUNDS_SWITCH_TO_SOLO = new WordKey("ACCESSIBILITY_SCREEN_BATTLEGROUNDS_SWITCH_TO_SOLO");

        //Battlegrounds party screen
        internal static readonly WordKey SCREEN_BATTLEGROUNDS_PARTY_MEMBER_WAITING = new WordKey("ACCESSIBILITY_SCREEN_BATTLEGROUNDS_PARTY_MEMBER_WAITING");
        internal static readonly WordKey SCREEN_BATTLEGROUNDS_PARTY_MEMBER_READY = new WordKey("ACCESSIBILITY_SCREEN_BATTLEGROUNDS_PARTY_MEMBER_READY");
        internal static readonly WordKey SCREEN_BATTLEGROUNDS_PARTY_MEMBER_LEADER = new WordKey("ACCESSIBILITY_SCREEN_BATTLEGROUNDS_PARTY_MEMBER_LEADER");
        internal static readonly WordKey SCREEN_BATTLEGROUNDS_PARTY_MEMBER_NOT_READY = new WordKey("ACCESSIBILITY_SCREEN_BATTLEGROUNDS_PARTY_MEMBER_NOT_READY");
        internal static readonly WordKey SCREEN_BATTLEGROUNDS_PARTY_MEMBER_SPECTATE = new WordKey("ACCESSIBILITY_SCREEN_BATTLEGROUNDS_PARTY_MEMBER_SPECTATE");

        // Dungeon Run uses these original message IDs for translations and player wording.
        internal static readonly WordKey DUELS_CHOOSE_HERO_POWER_HELP = new WordKey("ACCESSIBILITY_DUELS_CHOOSE_HERO_POWER_HELP");
        internal static readonly WordKey DUELS_CHOOSE_STARTER_TREASURE_HELP = new WordKey("ACCESSIBILITY_DUELS_CHOOSE_STARTER_TREASURE_HELP");
        internal static readonly WordKey DUELS_CHOOSE_TREASURE_REWARD_HELP = new WordKey("ACCESSIBILITY_DUELS_CHOOSE_TREASURE_REWARD_HELP");
        internal static readonly WordKey DUELS_CHOOSE_LOOT_HELP = new WordKey("ACCESSIBILITY_DUELS_CHOOSE_LOOT_HELP");

        // Quest progress toast
        internal static readonly WordKey TOAST_QUEST_PROGRESS_TOAST_TITLE = new WordKey("ACCESSIBILITY_TOAST_QUEST_PROGRESS_TOAST_TITLE");
        internal static readonly WordKey TOAST_QUEST_PROGRESS_TOAST_PROGRESS = new WordKey("ACCESSIBILITY_TOAST_QUEST_PROGRESS_TOAST_PROGRESS");

        // Quest toast
        internal static readonly WordKey TOAST_QUEST_TOAST_TITLE = new WordKey("ACCESSIBILITY_TOAST_QUEST_TOAST_TITLE");

        // Collectible cards
        internal static readonly WordKey COLLECTION_CARD_NEW = new WordKey("GLUE_COLLECTION_CARD_NEW");

        // Death knight runes
        internal static readonly WordKey READ_CARD_RUNE_BLOOD = new WordKey("ACCESSIBILITY_READ_CARD_RUNE_BLOOD");
        internal static readonly WordKey READ_CARD_RUNE_FROST = new WordKey("ACCESSIBILITY_READ_CARD_RUNE_FROST");
        internal static readonly WordKey READ_CARD_RUNE_UNHOLY = new WordKey("ACCESSIBILITY_READ_CARD_RUNE_UNHOLY");

        // Tutorial
        internal static readonly WordKey TUTORIAL_LOADING_TUTORIAL = new WordKey("ACCESSIBILITY_TUTORIAL_LOADING_TUTORIAL");
        internal static readonly WordKey TUTORIAL_WELCOME_BACK = new WordKey("ACCESSIBILITY_TUTORIAL_WELCOME_BACK");
        internal static readonly WordKey NEW_TUTORIAL_DEFEATED_REXXAR = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_DEFEATED_REXXAR");
        internal static readonly WordKey NEW_TUTORIAL_DEFEATED_GARROSH = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_DEFEATED_GARROSH");
        internal static readonly WordKey NEW_TUTORIAL_DEFEATED_LICH_KING = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_DEFEATED_LICH_KING");
        internal static readonly WordKey NEW_TUTORIAL_NEXT_REXXAR = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_NEXT_REXXAR");
        internal static readonly WordKey NEW_TUTORIAL_NEXT_GARROSH = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_NEXT_GARROSH");
        internal static readonly WordKey NEW_TUTORIAL_NEXT_LICH_KING = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_NEXT_LICH_KING");

        // Tutorial generic narrator speeches
        internal static readonly WordKey NEW_TUTORIAL_NARRATOR_INTRO = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_NARRATOR_INTRO");
        internal static readonly WordKey TUTORIAL_NARRATOR_HELP_KEYS = new WordKey("ACCESSIBILITY_TUTORIAL_NARRATOR_HELP_KEYS");
        internal static readonly WordKey TUTORIAL_NICE_JOB = new WordKey("ACCESSIBILITY_TUTORIAL_NICE_JOB");
        internal static readonly WordKey TUTORIAL_NICE_ONE = new WordKey("ACCESSIBILITY_TUTORIAL_NICE_ONE");
        internal static readonly WordKey TUTORIAL_NO_ENDTURN_ATK = new WordKey("TUTORIAL_NO_ENDTURN_ATK");
        internal static readonly WordKey TUTORIAL_NO_ENDTURN = new WordKey("TUTORIAL_NO_ENDTURN");

        // Tutorial Hogger
        internal static readonly WordKey TUTORIAL01_HELP_07 = new WordKey("TUTORIAL01_HELP_07");
        internal static readonly WordKey TUTORIAL01_HELP_08 = new WordKey("TUTORIAL01_HELP_08");
        internal static readonly WordKey TUTORIAL_HOGGER_2_0 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_2_0");
        internal static readonly WordKey TUTORIAL_HOGGER_2_1 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_2_1");
        internal static readonly WordKey TUTORIAL_HOGGER_2_2B = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_2_2B");
        internal static readonly WordKey TUTORIAL_HOGGER_2_3 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_2_3");
        internal static readonly WordKey TUTORIAL_HOGGER_2_4 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_2_4");
        internal static readonly WordKey TUTORIAL_HOGGER_2_5 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_2_5");
        internal static readonly WordKey TUTORIAL_HOGGER_2_6 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_2_6");
        internal static readonly WordKey TUTORIAL_HOGGER_3_2 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_3_2");
        internal static readonly WordKey TUTORIAL_HOGGER_3_4 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_3_4");
        internal static readonly WordKey TUTORIAL_HOGGER_3_5 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_3_5");
        internal static readonly WordKey TUTORIAL_HOGGER_3_5_HELP = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_3_5_HELP");
        internal static readonly WordKey TUTORIAL_HOGGER_3_6 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_3_6");
        internal static readonly WordKey TUTORIAL_HOGGER_3_7 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_3_7");
        internal static readonly WordKey TUTORIAL_HOGGER_4_2 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_4_2");
        internal static readonly WordKey TUTORIAL_HOGGER_4_5 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_4_5");
        internal static readonly WordKey TUTORIAL_HOGGER_4_9 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_4_9");
        internal static readonly WordKey TUTORIAL_HOGGER_4_11_HELP = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_4_11_HELP");
        internal static readonly WordKey TUTORIAL_HOGGER_6_1 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_6_1");
        internal static readonly WordKey TUTORIAL_HOGGER_6_2 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_6_2");
        internal static readonly WordKey TUTORIAL_HOGGER_6_4 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_6_4");
        internal static readonly WordKey TUTORIAL_HOGGER_6_5 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_6_5");
        internal static readonly WordKey TUTORIAL_HOGGER_6_6 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_6_6");
        internal static readonly WordKey TUTORIAL_HOGGER_6_7 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_6_7");
        internal static readonly WordKey TUTORIAL_HOGGER_6_8 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_6_8");
        internal static readonly WordKey TUTORIAL_HOGGER_6_10 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_6_10");
        internal static readonly WordKey TUTORIAL_HOGGER_6_12 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_6_12");
        internal static readonly WordKey TUTORIAL_HOGGER_6_12_HELP = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_6_12_HELP");
        internal static readonly WordKey TUTORIAL_HOGGER_6_13 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_6_13");
        internal static readonly WordKey TUTORIAL_HOGGER_6_13_HELP = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_6_13_HELP");
        internal static readonly WordKey TUTORIAL_HOGGER_8_1 = new WordKey("ACCESSIBILITY_TUTORIAL_HOGGER_8_1");

        // Tutorial Millhouse Manastorm
        internal static readonly WordKey TUTORIAL02_HELP_01 = new WordKey("TUTORIAL02_HELP_01");
        internal static readonly WordKey TUTORIAL02_HELP_03 = new WordKey("TUTORIAL02_HELP_03");
        internal static readonly WordKey TUTORIAL02_HELP_06 = new WordKey("TUTORIAL02_HELP_06");
        internal static readonly WordKey TUTORIAL02_HELP_07 = new WordKey("TUTORIAL02_HELP_07");
        internal static readonly WordKey TUTORIAL_RAID_LEADER_DESCRIPTION = new WordKey("TUTORIAL_RAID_LEADER_DESCRIPTION");
        internal static readonly WordKey TUTORIAL_ARCANE_INTELLECT_DESCRIPTION = new WordKey("TUTORIAL_ARCANE_INTELLECT_DESCRIPTION");
        internal static readonly WordKey TUTORIAL_MILLHOUSE_SEE_MANA_HELP = new WordKey("ACCESSIBILITY_TUTORIAL_MILLHOUSE_SEE_MANA_HELP");
        internal static readonly WordKey TUTORIAL06_HELP_03 = new WordKey("TUTORIAL06_HELP_03");

        // Tutorial Lorewalker Cho
        internal static readonly WordKey TUTORIAL06_HELP_04 = new WordKey("TUTORIAL06_HELP_04");

        // Tutorial King Mukla
        internal static readonly WordKey TUTORIAL_MUKLA_START = new WordKey("ACCESSIBILITY_TUTORIAL_MUKLA_START");
        internal static readonly WordKey TUTORIAL_MUKLA_START_B = new WordKey("ACCESSIBILITY_TUTORIAL_MUKLA_START_B");
        internal static readonly WordKey TUTORIAL_MUKLA_START_C = new WordKey("ACCESSIBILITY_TUTORIAL_MUKLA_START_C");
        internal static readonly WordKey TUTORIAL_MUKLA_TAUNT_HELP_B = new WordKey("ACCESSIBILITY_TUTORIAL_MUKLA_TAUNT_HELP_B");
        internal static readonly WordKey TUTORIAL_MUKLA_TAUNT_HELP_C = new WordKey("ACCESSIBILITY_TUTORIAL_MUKLA_TAUNT_HELP_C");
        internal static readonly WordKey TUTORIAL04_HELP_14 = new WordKey("TUTORIAL04_HELP_14");
        internal static readonly WordKey TUTORIAL04_HELP_15 = new WordKey("TUTORIAL04_HELP_15");
        internal static readonly WordKey TUTORIAL04_HELP_16 = new WordKey("TUTORIAL04_HELP_16");
        internal static readonly WordKey TUTORIAL04_HELP_02 = new WordKey("TUTORIAL04_HELP_02");
        internal static readonly WordKey TUTORIAL04_HELP_03 = new WordKey("TUTORIAL04_HELP_03");

        // Tutorial Hemet Nesingwary
        internal static readonly WordKey TUTORIAL_HEMET_HERO_POWER_HELP = new WordKey("ACCESSIBILITY_TUTORIAL_HEMET_HERO_POWER_HELP");
        internal static readonly WordKey TUTORIAL_HEMET_HERO_POWER_HELP_B = new WordKey("ACCESSIBILITY_TUTORIAL_HEMET_HERO_POWER_HELP_B");
        internal static readonly WordKey TUTORIAL_HEMET_HERO_POWER_HELP_C = new WordKey("ACCESSIBILITY_TUTORIAL_HEMET_HERO_POWER_HELP_C");

        // Tutorial Illidan Stormrage
        internal static readonly WordKey TUTORIAL05_HELP_03 = new WordKey("TUTORIAL05_HELP_03");
        internal static readonly WordKey TUTORIAL05_HELP_04 = new WordKey("TUTORIAL05_HELP_04");
        internal static readonly WordKey TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP = new WordKey("ACCESSIBILITY_TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP");
        internal static readonly WordKey TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_B = new WordKey("ACCESSIBILITY_TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_B");
        internal static readonly WordKey TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_C = new WordKey("ACCESSIBILITY_TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_C");
        internal static readonly WordKey TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_D = new WordKey("ACCESSIBILITY_TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_D");
        internal static readonly WordKey TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_G = new WordKey("ACCESSIBILITY_TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_G");
        internal static readonly WordKey TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_H = new WordKey("ACCESSIBILITY_TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_H");

        // New tutorial Rexxar
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_START = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_START");
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_2_2 = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_2_2");
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_2_2D = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_2_2D");
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_3_0 = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_3_0");
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_3_2 = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_3_2");
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_3_4 = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_3_4");
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_3_5 = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_3_5");
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_4_0 = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_4_0");
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_4_1 = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_4_1");
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_4_2 = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_4_2");
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_4_2_HELP = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_4_2_HELP");
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_4_3 = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_4_3");
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_4_5 = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_4_5");
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_4_9 = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_4_9");
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_4_10 = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_4_10");
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_4_10_HELP = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_4_10_HELP");
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_4_11 = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_4_11");
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_6_3 = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_6_3");
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_6_9 = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_6_9");
        internal static readonly WordKey NEW_TUTORIAL_REXXAR_7_0 = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_REXXAR_7_0");

        // New tutorial Garrosh
        internal static readonly WordKey NEW_TUTORIAL_GARROSH_TAUNT_HELP = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_GARROSH_TAUNT_HELP");

        // New tutorial Lich King
        internal static readonly WordKey NEW_TUTORIAL_LICH_KING_WEAPON_EQUIPPED_HELP_E = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_LICH_KING_WEAPON_EQUIPPED_HELP_E");
        internal static readonly WordKey NEW_TUTORIAL_LICH_KING_WEAPON_EQUIPPED_HELP_F = new WordKey("ACCESSIBILITY_NEW_TUTORIAL_LICH_KING_WEAPON_EQUIPPED_HELP_F");

        // In-game tutorial first time mulligan
        internal static readonly WordKey IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME = new WordKey("ACCESSIBILITY_IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME");
        internal static readonly WordKey IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_B = new WordKey("ACCESSIBILITY_IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_B");
        internal static readonly WordKey IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_C = new WordKey("ACCESSIBILITY_IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_C");
        internal static readonly WordKey IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_D = new WordKey("ACCESSIBILITY_IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_D");
        internal static readonly WordKey IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_E = new WordKey("ACCESSIBILITY_IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_E");

        // Tutorials in the collection manager. Currently just E.T.C.
        internal static readonly WordKey SCREEN_COLLECTION_MANAGER_ETC_TUTORIAL = new WordKey("ACCESSIBILITY_SCREEN_COLLECTION_MANAGER_ETC_TUTORIAL");

        // Battlegrounds tutorial
        internal static readonly WordKey BATTLEGROUNDS_TUTORIAL_DRAGBUY_TUTORIAL_OVERRIDE = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_TUTORIAL_DRAGBUY_TUTORIAL_OVERRIDE");
        internal static readonly WordKey BATTLEGROUNDS_TUTORIAL_DRAGBUY_BODY_TUTORIAL_OVERRIDE = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_TUTORIAL_DRAGBUY_BODY_TUTORIAL_OVERRIDE");
        internal static readonly WordKey BATTLEGROUNDS_TUTORIAL_DRAGSELL_TUTORIAL_OVERRIDE = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_TUTORIAL_DRAGSELL_TUTORIAL_OVERRIDE");
        internal static readonly WordKey BATTLEGROUNDS_TUTORIAL_DRAGSELL_BODY_TUTORIAL_OVERRIDE = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_TUTORIAL_DRAGSELL_BODY_TUTORIAL_OVERRIDE");
        internal static readonly WordKey BATTLEGROUNDS_TUTORIAL_MINION_MOVE_TUTORIAL_OVERRIDE = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_TUTORIAL_MINION_MOVE_TUTORIAL_OVERRIDE");
        internal static readonly WordKey BATTLEGROUNDS_TUTORIAL_MINION_UPGRADE_TAVERN_TUTORIAL_OVERRIDE = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_TUTORIAL_MINION_UPGRADE_TAVERN_TUTORIAL_OVERRIDE");
        internal static readonly WordKey BATTLEGROUNDS_TUTORIAL_REFRESH_TUTORIAL_OVERRIDE = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_TUTORIAL_REFRESH_TUTORIAL_OVERRIDE");
        internal static readonly WordKey BATTLEGROUNDS_TUTORIAL_FREEZE_TUTORIAL_OVERRIDE = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_TUTORIAL_FREEZE_TUTORIAL_OVERRIDE");
        internal static readonly WordKey BATTLEGROUNDS_TUTORIAL_READ_TIME_REMAINING = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_TUTORIAL_READ_TIME_REMAINING");
        internal static readonly WordKey BATTLEGROUNDS_TUTORIAL_SUMMON_MINION_HELP = new WordKey("ACCESSIBILITY_BATTLEGROUNDS_TUTORIAL_SUMMON_MINION_HELP");

        //arena
        internal static readonly WordKey ARENA_DRAFT_SWITCH_HELP = new WordKey("ACCESSIBILITY_ARENA_DRAFT_SWITCH_HELP");
        internal static readonly WordKey ARENA_WINS_LOSSES = new WordKey("ACCESSIBILITY_ARENA_WINS_LOSSES");
        internal static readonly WordKey ARENA_RATING = new WordKey("ACCESSIBILITY_ARENA_RATING");
        internal static readonly WordKey ARENA_TICKETS_COUNT = new WordKey("ACCESSIBILITY_ARENA_TICKETS_COUNT");
        internal static readonly WordKey ARENA_START_NORMAL_RUN = new WordKey("ACCESSIBILITY_ARENA_BEGIN_NEW_NORMAL_RUN");
        internal static readonly WordKey ARENA_START_UNDERGROUND_RUN = new WordKey("ACCESSIBILITY_ARENA_BEGIN_NEW_UNDERGROUND_RUN");
        internal static readonly WordKey ARENA_RETIRE_BUTTON = new WordKey("ACCESSIBILITY_ARENA_RETIRE_BUTTON");
        internal static readonly WordKey ARENA_DRAFT_HERO_CONFIRM_HELP = new WordKey("ACCESSIBILITY_ARENA_HELP_DRAFTING_HERO");
        internal static readonly WordKey ARENA_DRAFT_HERO_CONFIRM_PROMPT = new WordKey("ACCESSIBILITY_ARENA_HERO_SELECTED_PROMPT");
        internal static readonly WordKey ARENA_DRAFT_HERO_POWER_CONFIRM_HELP = new WordKey("ACCESSIBILITY_ARENA_HELP_DRAFTING_HERO_POWER");
        internal static readonly WordKey ARENA_DRAFT_HERO_POWER_CONFIRM_PROMPT = new WordKey("ACCESSIBILITY_ARENA_HERO_POWER_SELECTED_PROMPT");
        internal static readonly WordKey ARENA_MENU_WELCOME = new WordKey("ACCESSIBILITY_ARENA_MENU_TITLE_WELCOME");
        internal static readonly WordKey ARENA_MENU_WELCOME_BACK = new WordKey("ACCESSIBILITY_ARENA_MENU_TITLE_WELCOME_BACK");
        internal static readonly WordKey ARENA_MENU_RUN_COMPLETE = new WordKey("ACCESSIBILITY_ARENA_MENU_TITLE_RUN_COMPLETE");
        internal static readonly WordKey ARENA_CLAIM_REWARDS = new WordKey("ACCESSIBILITY_ARENA_CLAIM_REWARDS");
        internal static readonly WordKey ARENA_SWITCH_TO_NORMAL_MODE = new WordKey("ACCESSIBILITY_ARENA_CHANGE_TO_NORMAL_MODE");
        internal static readonly WordKey ARENA_SWITCH_TO_UNDERGROUND_MODE = new WordKey("ACCESSIBILITY_ARENA_CHANGE_TO_UNDERGROUND_MODE");
        internal static readonly WordKey ARENA_DRAFT_PACKAGE_HELP = new WordKey("ACCESSIBILITY_ARENA_DRAFT_PACKAGE_HELP");
        internal static readonly WordKey ARENA_EMPTY_DECK = new WordKey("ACCESSIBILITY_ARENA_EMPTY_DECK");
        internal static readonly WordKey ARENA_VIEW_DECK = new WordKey("ACCESSIBILITY_ARENA_VIEW_DECK_BUTTON");
        internal static readonly WordKey ARENA_REDRAFT_EMPTY_SLOT = new WordKey("ACCESSIBILITY_ARENA_REDRAFT_EMPTY_SLOT");
        internal static readonly WordKey ARENA_REDRAFT_ALREADY_DRAGGING_FROM_SLOT = new WordKey("ACCESSIBILITY_ARENA_REDRAFT_ALREADY_DRAGGING_FROM_SLOT");
        internal static readonly WordKey ARENA_REDRAFT_ALREADY_DRAGGING_FROM_DECK = new WordKey("ACCESSIBILITY_ARENA_REDRAFT_ALREADY_DRAGGING_FROM_DECK");
        internal static readonly WordKey ARENA_REDRAFT_SLOT_EMPTY_ERROR = new WordKey("ACCESSIBILITY_ARENA_REDRAFT_SLOT_EMPTY_ERROR");
        internal static readonly WordKey ARENA_REDRAFT_PROMPT_SWAP_SLOT = new WordKey("ACCESSIBILITY_ARENA_REDRAFT_PROMPT_SWAP_SLOT");
        internal static readonly WordKey ARENA_REDRAFT_DRAG_CANCELLED = new WordKey("ACCESSIBILITY_ARENA_REDRAFT_DRAG_CANCELLED");
        internal static readonly WordKey ARENA_REDRAFT_PROMPT_SWAP_DECK = new WordKey("ACCESSIBILITY_ARENA_REDRAFT_PROMPT_SWAP_DECK");
        internal static readonly WordKey ARENA_REDRAFT_DECK_HELP = new WordKey("ACCESSIBILITY_ARENA_REDRAFT_DECK_HELP");
        internal static readonly WordKey ARENA_REDRAFT_SLOT_HELP = new WordKey("ACCESSIBILITY_ARENA_REDRAFT_SLOT_HELP");
        internal static readonly WordKey ARENA_REDRAFT_GENERAL_HELP = new WordKey("ACCESSIBILITY_ARENA_REDRAFT_GENERAL_HELP");
        internal static readonly WordKey ARENA_REDRAFT_DECK_COUNT = new WordKey("ACCESSIBILITY_ARENA_REDRAFT_DECK_COUNT");
        internal static readonly WordKey ARENA_EXIT_REDRAFT_CONFIRM = new WordKey("ACCESSIBILITY_ARENA_EXIT_EDIT_DECK_CONFIRM");

        //journal
        internal static readonly WordKey ACHIEVEMENT_CATEGORY_TITLE = new WordKey("ACCESSIBILITY_ACHIEVEMENT_CATEGORY_TITLE");
        internal static readonly WordKey ACHIEVEMENT_CATEGORY_RECENT = new WordKey("ACCESSIBILITY_ACHIEVEMENT_CATEGORY_RECENT");
        internal static readonly WordKey ACHIEVEMENT_CATEGORY_ITEM = new WordKey("ACCESSIBILITY_ACHIEVEMENT_CATEGORY_ITEM");
        internal static readonly WordKey ACHIEVEMENT_SHOWING_INCOMPLETE = new WordKey("ACCESSIBILITY_ACHIEVEMENT_SHOWING_INCOMPLETE");
        internal static readonly WordKey ACHIEVEMENT_LIST_HELP = new WordKey("ACCESSIBILITY_ACHIEVEMENT_LIST_HELP");
        internal static readonly WordKey ACHIEVEMENT_VIEW_TIER = new WordKey("ACCESSIBILITY_ACHIEVEMENT_VIEW_TIER");
        internal static readonly WordKey ACHIEVEMENT_VIEW_PROGRESS = new WordKey("ACCESSIBILITY_ACHIEVEMENT_VIEW_PROGRESS");
        internal static readonly WordKey ACHIEVEMENT_CLAIMABLE = new WordKey("ACCESSIBILITY_ACHIEVEMENT_CLAIMABLE");
        internal static readonly WordKey ACCESSIBILITY_JOURNAL_EVENT_REWARD_TRACK_PREVIEW = new WordKey("ACCESSIBILITY_JOURNAL_EVENT_REWARD_TRACK_PREVIEW");
        internal static readonly WordKey ACCESSIBILITY_JOURNAL_EVENT_REWARD_TRACK_DESC = new WordKey("ACCESSIBILITY_JOURNAL_EVENT_REWARD_TRACK_DESC");

        internal static readonly WordKey TAVERN_GUIDE_QUEST_COMPLETED = new WordKey("ACCESSIBILITY_TAVERN_GUIDE_QUEST_COMPLETED");
        internal static readonly WordKey TAVERN_GUIDE_QUEST_UNLOCK_REQUIREMENT = new WordKey("ACCESSIBILITY_TAVERN_GUIDE_QUEST_UNLOCK_REQUIREMENT");
        internal static readonly WordKey TAVERN_GUIDE_QUEST_SET_LABEL = new WordKey("ACCESSIBILITY_TAVERN_GUIDE_QUEST_SET_LABEL");
        internal static readonly WordKey TAVERN_GUIDE_QUEST_RECOMMENDED_CLASSES = new WordKey("ACCESSIBILITY_TAVERN_GUIDE_QUEST_RECOMMENDED_CLASSES");
        internal static readonly WordKey TAVERN_GUIDE_CLAIM_REWARD = new WordKey("ACCESSIBILITY_TAVERN_GUIDE_CLAIM_REWARD");

        internal static readonly WordKey APPRENTICE_REWARD_REMINDER = new WordKey("ACCESSIBILITY_APPRENTICE_REWARD_REMINDER");
    }
}
