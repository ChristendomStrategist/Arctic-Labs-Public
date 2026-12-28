using System.Globalization;

namespace PlagueIncAccess.Speech;

public static class AccessibleSpeech
{
	public const string BOOT_LOADING = "Loading Plague Inc Evolved, please wait";

	public const string GAME_READY = "Game ready";

	public const string SCREEN_READER_FAILED = "Screen reader unavailable";

	public const string PRESS_DOWN_TO_NAVIGATE = "Press down arrow to navigate";

	public const string ROLE_BUTTON = "button";

	public const string ROLE_TOGGLE = "toggle";

	public const string ROLE_TAB = "tab";

	public const string ROLE_LIST_ITEM = "item";

	public const string ROLE_GROUP = "group";

	public const string ROLE_SLIDER = "slider";

	public const string ROLE_TEXT_INPUT = "edit";

	public const string ROLE_STATIC = "text";

	public const string ROLE_LINK = "link";

	public const string STATE_DISABLED = "disabled";

	public const string STATE_SELECTED = "selected";

	public const string STATE_LOCKED = "locked";

	public const string STATE_CHECKED = "checked";

	public const string STATE_UNCHECKED = "unchecked";

	public const string SCREEN_EMPTY = "Empty";

	public const string NEWS_NONE = "No recent news";

	public const string DNA_NOT_AVAILABLE = "Not available yet";

	public const string TYPEAHEAD_NO_MATCH = "No match";

	public const string SILENCE = "";

	public const string MENU_HELP = "Up and Down move between options. Enter or Space activate the option. Backspace or Escape go back. Type a letter to jump to a matching option. Shift Down reads a long description. F1 repeats this help.";

	public const string MENU_HELP_TYPEAHEAD = "Tab moves between groups. Home goes to the first option. End goes to the last option.";

	public const string WORLDMAP_HELP = "Tab and Shift Tab move between continents. Up and Down move between countries. Enter selects the focused country. Shift Down reads country statistics. F2 reads DNA, plus the extra meters your mode has such as authority in cure mode or your speed run pace, F3 world stats, F4 cure progress, F5 latest news, F6 day, F7 disease summary. Left Control silences speech.";

	public const string COUNTRY_SCREEN_HELP = "This is the country detail panel. Up and Down move between statistics. Backspace returns to the world map. Shift Down reads the long description.";

	public const string DISEASE_SELECT_HELP = "Up and Down move between disease types. Enter selects. Shift Down reads the disease description.";

	public const string DIFFICULTY_SELECT_HELP = "Up and Down move between difficulties. Enter selects. Shift Down reads the difficulty description.";

	public const string PAUSE_HELP = "Game paused. Up and Down move between pause options. Enter activates. Escape resumes the game.";

	public const string GAME_OVER_HELP = "Game over screen. Use the menu to continue, retry, or return to the main menu.";

	public const string PRESS_ENTER_TO_CONTINUE = "Press Enter to continue.";

	public const string LOADING = "Loading. Please wait.";

	public const string TUTORIAL_LOADING = "Loading tutorial. Please wait.";

	public static string MENU_OPTION(string label, int oneBasedIndex, int total)
	{
		return string.Format(CultureInfo.CurrentCulture, "{0}, {1} of {2}", label, oneBasedIndex, total);
	}

	public static string SCREEN_HEADER(string screenName, int enabledCount)
	{
		string text = ((enabledCount == 1) ? " 1 option." : (" " + enabledCount + " options."));
		return screenName + "." + text;
	}

	public static string GROUP_PREFIXED(string groupName, string body)
	{
		return groupName + ": " + body;
	}

	public static string DNA_POINTS(int amount)
	{
		return amount + " DNA";
	}

	public static string DAY(int turn)
	{
		return "Day " + turn;
	}

	public static string CURE_PROGRESS(float percent)
	{
		return string.Format(CultureInfo.CurrentCulture, "Cure {0:0.0} percent complete", percent);
	}

	public static string WORLD_INFECTED(float percent)
	{
		return string.Format(CultureInfo.CurrentCulture, "{0:0.0} percent infected worldwide", percent);
	}

	public static string DISEASE_SUMMARY(string name, float infectiousness, float severity, float lethality)
	{
		return string.Format(CultureInfo.CurrentCulture, "{0}. Infectiousness {1:0.0}, severity {2:0.0}, lethality {3:0.0}.", name, infectiousness, severity, lethality);
	}
}
