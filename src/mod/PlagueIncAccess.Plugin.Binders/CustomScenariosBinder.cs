using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using PlagueIncAccess.Menu;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

// Unofficial scenarios: the ones players share, and the ones made on this computer.
public sealed class CustomScenariosBinder : SetupListBinder
{
	private static readonly string[] s_tabFields = new string[5] { "featuredTabToggle", "allTabToggle", "newFilesTabToggle", "subscribedTabToggle", "localfilesTabToggle" };

	private static readonly string[] s_tabNames = new string[5] { "Featured", "All", "New", "Subscribed", "On this computer" };

	// Results come from two servers, one after the other, so a list counts as loaded once it has
	// stopped changing.
	private const int SettledPolls = 2;

	private bool _announce;

	private bool _toFirst;

	private string _seen;

	private int _still;

	private object _awaiting;

	private bool _awaitedState;

	private string _awaitedName;

	private float _awaitUntil;

	public override string TargetTypeName => "CMainCustomSubScreen";

	public override string[] RequiredGameMembers => new string[]
	{
		"CMainCustomSubScreen.scenarioButtons", "CMainCustomSubScreen.isLoading", "CMainCustomSubScreen.OnTabClick", "CMainCustomSubScreen.SelectScenarioElement", "CMainCustomSubScreen.OnSubscribePlayButtonClick", "CMainCustomSubScreen.OnUnsubscribeButtonClick", "CMainCustomSubScreen.OnShowMoreFromAuthorButtonClick", "CMainCustomSubScreen.OnReportScenarioButtonClick", "CMainCustomSubScreen.OnRateUp", "CMainCustomSubScreen.OnRateDown", "CMainCustomSubScreen.OnNextNavigationButtonClick", "CMainCustomSubScreen.OnPreviousNavigationButtonClick", "CMainCustomSubScreen.OnRefreshTableViewButtonClick", "CMainCustomSubScreen.OnUseEditorTabButtonClick", "CMainCustomSubScreen.OnClearSearch",
		"CMainCustomSubScreen.featuredTabToggle", "CMainCustomSubScreen.allTabToggle", "CMainCustomSubScreen.newFilesTabToggle", "CMainCustomSubScreen.subscribedTabToggle", "CMainCustomSubScreen.localfilesTabToggle", "CMainCustomSubScreen.categoryDropdown", "CMainCustomSubScreen.languageTagDropdown", "CMainCustomSubScreen.searchInputField", "CMainCustomSubScreen.selectedScenarioElement", "CMainCustomSubScreen.steamUGCHandler", "CMainCustomSubScreen.scenarioDetailViews",
		"UICustomScenarioTableElement.scenarioNameLabel", "UICustomScenarioTableElement.isSubscribed", "UICustomScenarioTableElement.metadata", "UICustomScenarioTableElement.scenarioInformation", "UICustomScenarioTableElement.publishedFileID", "UICustomScenarioTableElement.ratingObject", "UIDropdownPopupList.elements", "UIDropdownPopupList.OnSelectElement", "UIDropdownPopupElement.elementText"
	};

	protected override string Title => "Custom scenarios";

	// The game also turns pages on its Continue key and changes tab on its own tab keys.
	protected override string[] GuardedActions => new string[7] { "INPUT_ACCEPT", "INPUT_GOBACK", "INPUT_CONTINUE", "INPUT_EXIT", "INPUT_WORLD", "SC_INPUT_TAB_LEFT", "SC_INPUT_TAB_RIGHT" };

	private bool Loading => GameRef.Bool(Target, "isLoading");

	private IList Elements => GameRef.Get(Target, "scenarioButtons") as IList;

	private object Selected
	{
		get
		{
			object element = GameRef.Get(Target, "selectedScenarioElement");
			return (element as UnityEngine.Object == null) ? null : element;
		}
	}

	protected override bool Ready => !Loading && _still >= SettledPolls;

	private int Tab
	{
		get
		{
			for (int i = 0; i < s_tabFields.Length; i++)
			{
				if (GameRef.Bool(Target, s_tabFields[i] + ".value"))
				{
					return i;
				}
			}
			return 0;
		}
	}

	private bool CanFilter => Tab == 1 || Tab == 2;

	protected override void OnBound()
	{
		_announce = false;
		_toFirst = false;
		_seen = null;
		_typing = false;
		_offered = null;
		_still = 0;
		_awaiting = null;
	}

	protected override string Signature()
	{
		StringBuilder all = new StringBuilder().Append(Tab).Append(Loading).Append(PageLine());
		if (!Loading && Elements != null)
		{
			foreach (object element in Elements)
			{
				all.Append(Id(element)).Append(GameRef.Bool(element, "isSubscribed")).Append(',');
			}
		}
		return all.ToString();
	}

	private static string Id(object element)
	{
		object id = GameRef.Get(element, "metadata.Id") ?? GameRef.Get(element, "publishedFileID");
		return IsLocal(element) ? (GameRef.Get(element, "scenarioInformation.fileName") as string) : id?.ToString();
	}

	private static bool IsLocal(object element)
	{
		return GameRef.TryCall(element, "IsLocal") is bool local && local;
	}

	// While the search box is open nothing may speak over it or move the focus. Once it closes,
	// the results of a new search are read, and otherwise that it closed.
	private bool _typing;

	private string _searchedFor;

	public void CloseSearch(bool submit)
	{
		object input = GameRef.Get(Target, "searchInputField");
		if (submit)
		{
			Guarded(() => GameRef.Call(Target, "OnSearchInputFieldValueChange"));
		}
		else
		{
			ReflCache.Prop(input.GetType(), "value")?.SetValue(input, SearchText ?? "", null);
		}
		ReflCache.Prop(input.GetType(), "isSelected")?.SetValue(input, false, null);
	}

	private bool StillTyping()
	{
		if (!_typing)
		{
			return false;
		}
		if (GameRef.Bool(Target, "searchInputField.isSelected"))
		{
			return true;
		}
		_typing = false;
		if ((SearchText ?? "") != _searchedFor || Loading)
		{
			Expect(toFirst: true);
		}
		else
		{
			Say("Search closed.");
		}
		return false;
	}

	protected override void OnPoll()
	{
		if (StillTyping())
		{
			return;
		}
		string now = Signature();
		_still = (now == _seen) ? (_still + 1) : 0;
		_seen = now;
		_moved |= now != _before;
		if (_announce && Ready && (_moved || Time.realtimeSinceStartup > _expectedUntil))
		{
			_announce = false;
			Say(Results());
			if (_toFirst && Elements != null && Elements.Count > 0)
			{
				FocusKey("scenario " + Id(Elements[0]));
			}
			_toFirst = false;
		}
		if (_awaiting == null)
		{
			return;
		}
		if (GameRef.Bool(_awaiting, "isSubscribed") == _awaitedState)
		{
			Say(_awaitedState ? ("Subscribed to " + _awaitedName + ". Press Enter on it to play.") : ("Unsubscribed from " + _awaitedName + "."));
			_awaiting = null;
		}
		else if (Time.realtimeSinceStartup > _awaitUntil)
		{
			Say(_awaitedState ? "The scenario could not be subscribed to. Check that you are online and try again." : "The subscription could not be removed.");
			_awaiting = null;
		}
	}

	private string Results()
	{
		int count = Elements?.Count ?? 0;
		string tab = s_tabNames[Tab];
		if (count == 0)
		{
			switch (Tab)
			{
			case 3:
				return "Subscribed. You are not subscribed to any scenarios.";
			case 4:
				return "On this computer. No scenarios here yet. The ones you make in the Scenario Creator are listed here.";
			default:
				return tab + ". No scenarios found.";
			}
		}
		string page = PageLine();
		return tab + ". " + GameRef.Count(count, "scenario") + ((page == null) ? "" : (", " + page)) + ".";
	}

	protected override string Header()
	{
		_announce = !Ready;
		return "Custom scenarios. " + (_announce ? "Still loading the list. " : (Results() + " ")) + "Up and Down move through the scenarios, Enter plays or subscribes, Space reads the description. Tab moves to the list to show, the search, and what you can do with a scenario.";
	}

	// Only worth saying when the list does not fit on one page.
	private string PageLine()
	{
		bool more = GameRef.Shown(Target, "navigationTableNextButton");
		bool less = GameRef.Shown(Target, "navigationTablePreviousButton");
		if (!more && !less)
		{
			return null;
		}
		return GameRef.Text(Target, "fromTableCellValueLabel.text") + " to " + GameRef.Text(Target, "toTableCellValueLabel.text") + " of " + GameRef.Text(Target, "totalTableCellsValueLabel.text");
	}

	protected override void AddRows()
	{
		Group("Scenarios");
		if (Loading)
		{
			Text("loading", "Loading scenarios");
		}
		else if (Elements == null || Elements.Count == 0)
		{
			Text("empty", "No scenarios in this list");
		}
		else
		{
			foreach (object found in Elements)
			{
				AddScenario(found);
			}
			if (GameRef.Shown(Target, "navigationTableNextButton"))
			{
				Row("next", "Next page", ItemRole.Button, () => Load("OnNextNavigationButtonClick"));
			}
			if (GameRef.Shown(Target, "navigationTablePreviousButton"))
			{
				Row("previous", "Previous page", ItemRole.Button, () => Load("OnPreviousNavigationButtonClick"));
			}
		}
		Group("Which scenarios");
		AccessibleItem tab = Row("tab", "List", ItemRole.Slider, () => Say("Left and Right change the list."), () => "Left and Right change which scenarios are listed: featured, all, new, the ones you subscribe to, or the ones on this computer.");
		tab.ValueProvider = () => s_tabNames[Tab];
		tab.OnLeft = delegate
		{
			ChangeTab(-1);
		};
		tab.OnRight = delegate
		{
			ChangeTab(1);
		};
		if (CanFilter)
		{
			AddDropdown("category", "Category", "categoryDropdown");
			AddDropdown("language", "Language", "languageTagDropdown");
		}
		if (Tab == 1)
		{
			Row("search", "Search", ItemRole.TextInput, Search, () => "Enter opens the search box. Type some words and press Enter to search, or Escape to leave the box.").ValueProvider = () => string.IsNullOrEmpty(SearchText) ? "empty" : SearchText;
			if (!string.IsNullOrEmpty(SearchText))
			{
				Row("clear", "Clear the search", ItemRole.Button, () => Load("OnClearSearch"));
			}
		}
		Row("refresh", "Refresh the list", ItemRole.Button, () => Load("OnRefreshTableViewButtonClick"));
		Group("The scenario you last moved to");
		AddAction("play", "Play or subscribe", () => Act(Selected));
		AddAction("details", "Read its description", () => Say(Detail(Selected)));
		AddAction("up", "Rate it up", () => Rate("OnRateUp", "Rated up."));
		AddAction("down", "Rate it down", () => Rate("OnRateDown", "Rated down."));
		AddAction("author", "More scenarios by its author", MoreByAuthor);
		AddAction("unsubscribe", "Unsubscribe", Unsubscribe);
		AddAction("report", "Report it on its web page", Report);
		Group("Make your own");
		Row("creator", "Open the Scenario Creator", ItemRole.Button, () => GameRef.Call(Target, "OnUseEditorTabButtonClick"), () => "Starts the program that makes scenarios, after asking. PIE Access reads it too.");
	}

	private string SearchText => GameRef.Get(Target, "currentSearch") as string;

	private void AddScenario(object element)
	{
		AccessibleItem item = Row("scenario " + Id(element), Name(element), ItemRole.ListItem, () => Act(element), () => Detail(element));
		item.ValueProvider = () => Summary(element);
		item.OnFocus = delegate
		{
			Select(element);
		};
	}

	private void AddAction(string key, string label, Action act)
	{
		Row(key, label, ItemRole.Button, delegate
		{
			if (Selected == null)
			{
				Say("Move to a scenario in the list first.");
				return;
			}
			act();
		}).ValueProvider = () => (Selected == null) ? "no scenario chosen" : Name(Selected);
	}

	private void AddDropdown(string key, string label, string field)
	{
		AccessibleItem item = Row(key, label, ItemRole.Slider, null, () => "Left and Right change it. The list reloads each time.");
		item.ValueProvider = () => GameRef.Text(Target, field + ".titleLabel.text");
		item.OnLeft = delegate
		{
			ChangeDropdown(field, -1);
		};
		item.OnRight = delegate
		{
			ChangeDropdown(field, 1);
		};
	}

	private static string Name(object element)
	{
		return GameRef.Text(element, "scenarioNameLabel.text") ?? "Untitled scenario";
	}

	private static string Summary(object element)
	{
		if (IsLocal(element))
		{
			return null;
		}
		string rating = Rating(element);
		string state = GameRef.Bool(element, "isSubscribed") ? "subscribed" : "not subscribed";
		return (rating == null) ? state : (state + ", " + rating);
	}

	private static string Rating(object element)
	{
		GameObject stars = GameRef.Get(element, "ratingObject") as GameObject;
		if (stars == null)
		{
			return null;
		}
		int lit = 0;
		foreach (Transform star in stars.transform)
		{
			lit += star.gameObject.activeSelf ? 1 : 0;
		}
		return (lit == 0) ? null : ("rated " + lit + " of " + stars.transform.childCount);
	}

	private string Detail(object element)
	{
		if (element == null)
		{
			return null;
		}
		string author;
		string about;
		string tags = null;
		if (GameRef.Get(element, "metadata") != null)
		{
			author = GameRef.Text(element, "metadata.Author");
			about = GameRef.Text(element, "metadata.Description");
			tags = Join(GameRef.Get(element, "metadata.Tags"));
		}
		else if (IsLocal(element))
		{
			author = GameRef.Text(element, "scenarioInformation.scenAuthorName");
			about = GameRef.Text(element, "scenarioInformation.scenDescription");
		}
		else
		{
			object handler = GameRef.Get(Target, "steamUGCHandler");
			object id = GameRef.Get(element, "publishedFileID");
			about = GameRef.Clean(GameRef.TryCall(handler, "GetCachedUGCFileDescription", id) as string);
			tags = Join(GameRef.TryCall(handler, "GetCachedUGCTags", id));
			author = ReferenceEquals(element, Selected) ? AuthorShown() : null;
		}
		bool play = IsLocal(element) || GameRef.Bool(element, "isSubscribed");
		return GameRef.Sentence(Name(element), string.IsNullOrEmpty(author) ? null : ("By " + author), string.IsNullOrEmpty(about) ? "No description" : about, string.IsNullOrEmpty(tags) ? null : ("Tags: " + tags), Summary(element), play ? "Enter plays it" : "Enter twice subscribes, which downloads it so you can play");
	}

	private string AuthorShown()
	{
		GameObject view = (GameRef.Get(Target, "scenarioDetailViews") is GameObject[] views && views.Length > 1) ? views[1] : null;
		return (view == null) ? null : GameRef.Text(view.GetComponent("UIScenarioDetails"), "authorNameLabel.text");
	}

	private static string Join(object tags)
	{
		List<string> all = new List<string>();
		foreach (object tag in tags as IEnumerable ?? new object[0])
		{
			all.Add(tag as string);
		}
		return string.Join(", ", all.ToArray());
	}

	private void Select(object element)
	{
		if (!Loading && element as UnityEngine.Object != null && !ReferenceEquals(element, Selected))
		{
			GameRef.TryCall(Target, "SelectScenarioElement", element);
		}
	}

	private bool Busy()
	{
		if (Loading)
		{
			Say("Still loading the list.");
			return true;
		}
		return false;
	}

	// Subscribing changes the player's Steam account, so it takes a second Enter.
	private string _offered;

	private float _offeredUntil;

	private void Act(object element)
	{
		if (Busy())
		{
			return;
		}
		Select(element);
		bool play = IsLocal(element) || GameRef.Bool(element, "isSubscribed");
		if (!play)
		{
			if (_awaiting != null)
			{
				Say("Still working on " + _awaitedName + ".");
				return;
			}
			if (_offered != Id(element) || Time.realtimeSinceStartup > _offeredUntil)
			{
				_offered = Id(element);
				_offeredUntil = Time.realtimeSinceStartup + 15f;
				Say("Press Enter again to subscribe to " + Name(element) + ", which downloads it.");
				return;
			}
			_offered = null;
			Await(element, true);
		}
		Say((play ? "Loading " : "Subscribing to ") + Name(element) + ".");
		GameRef.Call(Target, "OnSubscribePlayButtonClick");
	}

	private void Await(object element, bool state)
	{
		_awaiting = element;
		_awaitedState = state;
		_awaitedName = Name(element);
		_awaitUntil = Time.realtimeSinceStartup + 30f;
	}

	private void Unsubscribe()
	{
		if (IsLocal(Selected))
		{
			Say("This scenario is on your computer, so there is no subscription to remove.");
		}
		else if (!GameRef.Bool(Selected, "isSubscribed"))
		{
			Say("You are not subscribed to this scenario.");
		}
		else
		{
			Await(Selected, false);
			GameRef.Call(Target, "OnUnsubscribeButtonClick");
		}
	}

	private void Rate(string method, string done)
	{
		if (IsLocal(Selected))
		{
			Say("Scenarios on your computer cannot be rated.");
			return;
		}
		GameRef.Call(Target, method);
		Say(done);
	}

	// The game can only look these up for scenarios that live on the Steam Workshop.
	private void MoreByAuthor()
	{
		if (IsLocal(Selected) || GameRef.Get(Selected, "metadata") != null)
		{
			Say("The game can only do this for Steam Workshop scenarios.");
			return;
		}
		Load("OnShowMoreFromAuthorButtonClick");
	}

	private void Report()
	{
		if (IsLocal(Selected) || GameRef.Get(Selected, "metadata") != null)
		{
			Say("Only Steam Workshop scenarios have a web page to report them on.");
			return;
		}
		GameRef.Call(Target, "OnReportScenarioButtonClick");
	}

	private void Load(string method)
	{
		if (Busy())
		{
			return;
		}
		Say("Loading.");
		Expect(toFirst: true);
		GameRef.Call(Target, method);
	}

	private void ChangeTab(int step)
	{
		if (Busy())
		{
			return;
		}
		int from = Tab;
		int to = (from + step + s_tabFields.Length) % s_tabFields.Length;
		Guarded(delegate
		{
			// Whichever toggle the game hears from first starts the search, so the new one goes on first.
			SetToggle(s_tabFields[to], true);
			SetToggle(s_tabFields[from], false);
			Expect(toFirst: false);
			if (!Loading)
			{
				GameRef.Call(Target, "OnTabClick");
			}
		});
	}

	// The old list stays up for a moment after a request, so results are read once something has
	// changed, or when nothing does.
	private string _before;

	private bool _moved;

	private float _expectedUntil;

	private void Expect(bool toFirst)
	{
		_announce = true;
		_toFirst = toFirst;
		_still = 0;
		_before = Signature();
		_moved = false;
		_expectedUntil = Time.realtimeSinceStartup + 4f;
	}

	private void SetToggle(string field, bool value)
	{
		object toggle = GameRef.Get(Target, field);
		ReflCache.Prop(toggle?.GetType(), "value")?.SetValue(toggle, value, null);
	}

	private void ChangeDropdown(string field, int step)
	{
		if (Busy())
		{
			return;
		}
		object dropdown = GameRef.Get(Target, field);
		if (!(GameRef.Get(dropdown, "elements") is IList elements) || elements.Count == 0)
		{
			Say("Nothing to choose from.");
			return;
		}
		string shown = GameRef.Get(dropdown, "titleLabel.text") as string;
		int index = 0;
		for (int i = 0; i < elements.Count; i++)
		{
			if (GameRef.Get(elements[i], "elementText") as string == shown || ReferenceEquals(elements[i], GameRef.Get(dropdown, "lastSelected")))
			{
				index = i;
			}
		}
		int next = (index + step + elements.Count) % elements.Count;
		Expect(toFirst: false);
		Guarded(() => GameRef.Call(dropdown, "OnSelectElement", elements[next]));
	}

	private void Search()
	{
		if (Busy())
		{
			return;
		}
		object input = GameRef.Get(Target, "searchInputField");
		ReflCache.Prop(input?.GetType(), "value")?.SetValue(input, SearchText ?? "", null);
		ReflCache.Prop(input?.GetType(), "selected")?.SetValue(input, true, null);
		_typing = true;
		_searchedFor = SearchText ?? "";
		Say("Search. Type some words, then press Enter.");
	}
}
