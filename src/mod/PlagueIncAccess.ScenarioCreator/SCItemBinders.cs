using System;
using System.Collections;
using System.Collections.Generic;
using Accessibility;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Plugin;
using PlagueIncAccess.Plugin.Binders;
using UnityEngine;

namespace PlagueIncAccess.ScenarioCreator;

// The panels where one thing out of many is edited: a chooser first, what can be done with the
// choice, then its settings.
public abstract class SCItemBinder : SCFormBinder
{
	public sealed class Entry
	{
		public string Name;

		public object Item;

		public Action Pick;
	}

	protected SCItemBinder(string typeName, string title)
		: base(typeName, title)
	{
	}

	protected abstract string Noun { get; }

	protected abstract List<Entry> Entries();

	protected abstract int CurrentEntry(List<Entry> entries);

	protected abstract void AddCommands(bool chosen);

	protected override string ExtraSignature()
	{
		List<Entry> entries = Entries();
		int at = CurrentEntry(entries);
		return entries.Count + "@" + at;
	}

	protected override void AddFields()
	{
		List<Entry> entries = Entries();
		int at = CurrentEntry(entries);
		string plural = Noun.EndsWith("y") ? Noun.Substring(0, Noun.Length - 1) + "ies" : Noun + "s";
		Group(char.ToUpperInvariant(Noun[0]) + Noun.Substring(1));
		AccessibleItem item = Row("chooser", "Choose " + (("aeiou".IndexOf(Noun[0]) >= 0) ? "an " : "a ") + Noun, ItemRole.Slider, delegate
		{
			List<Entry> now = Entries();
			List<KeyValuePair<string, Action>> options = new List<KeyValuePair<string, Action>>();
			foreach (Entry entry in now)
			{
				Entry picked = entry;
				options.Add(new KeyValuePair<string, Action>(entry.Name, () => PickEntry(picked)));
			}
			if (options.Count == 0)
			{
				Say("There are no " + plural + " yet.");
				return;
			}
			Choose(char.ToUpperInvariant(Noun[0]) + Noun.Substring(1), options, CurrentEntry(now));
		}, () => "Enter lists all " + GameRef.Count(Entries().Count, Noun, plural) + ", Left and Right step through them. The settings below are for the one chosen here.");
		item.ValueProvider = delegate
		{
			List<Entry> now = Entries();
			int i = ShownEntry(now);
			return (now.Count == 0) ? "none yet" : ((i < 0) ? "none chosen, " + now.Count + " to choose from" : now[i].Name + ", " + (i + 1) + " of " + now.Count);
		};
		item.OnLeft = () => StepEntry(-1);
		item.OnRight = () => StepEntry(1);
		AddCommands(at >= 0);
		foreach (SCField field in Fields)
		{
			if (at >= 0)
			{
				AddField(field);
			}
		}
		AddLast(at >= 0);
	}

	protected virtual void AddLast(bool chosen)
	{
	}

	// The game takes a frame or two to load a choice.
	private Entry _picked;

	private float _pickedAt;

	private void PickEntry(Entry entry)
	{
		_picked = entry;
		_pickedAt = Time.unscaledTime;
		entry.Pick();
	}

	private int ShownEntry(List<Entry> entries)
	{
		if (_picked != null && Time.unscaledTime - _pickedAt < 0.5f)
		{
			int at = entries.FindIndex(e => Equals(e.Item, _picked.Item));
			if (at >= 0)
			{
				return at;
			}
		}
		return CurrentEntry(entries);
	}

	private void StepEntry(int by)
	{
		List<Entry> entries = Entries();
		int at = ShownEntry(entries);
		int to = (at < 0) ? ((by > 0) ? 0 : entries.Count - 1) : at + by;
		if (to >= 0 && to < entries.Count)
		{
			PickEntry(entries[to]);
		}
	}

	protected void Command(string key, string label, Action act, string detail = null)
	{
		Row(key, label, ItemRole.Button, act, () => detail);
	}

	protected static int IndexOf(List<Entry> entries, object item)
	{
		return (item == null) ? (-1) : entries.FindIndex(e => ReferenceEquals(e.Item, item));
	}

	protected static void SortByName(List<Entry> entries)
	{
		entries.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
	}

	protected static object Alive(object item)
	{
		return (item is UnityEngine.Object unity && unity == null) ? null : item;
	}
}

// Country data, air routes and sea routes.
public sealed class SCCountryBinder : SCItemBinder
{
	public SCCountryBinder(string typeName, string title)
		: base(typeName, title)
	{
	}

	protected override string Noun => "country";

	protected override ICollection<Transform> LeaveOut
	{
		get
		{
			List<Transform> skip = new List<Transform>();
			for (int i = 0; i < Target.transform.childCount; i++)
			{
				Transform top = Target.transform.GetChild(i).Find("Top");
				if (top != null)
				{
					skip.Add(top);
				}
			}
			return skip;
		}
	}

	protected override List<Entry> Entries()
	{
		List<Entry> entries = new List<Entry>();
		foreach (object item in (GameRef.Get(Target, "countryButtons") as IEnumerable) ?? new object[0])
		{
			GameObject button = item as GameObject;
			if (button == null)
			{
				continue;
			}
			entries.Add(new Entry
			{
				Name = SCFormReader.FirstLabel(button.transform) ?? button.name,
				Item = button.name,
				Pick = () => ReflCache.Prop(button.GetComponent("UIToggle").GetType(), "value").SetValue(button.GetComponent("UIToggle"), true, null)
			});
		}
		SortByName(entries);
		return entries;
	}

	protected override int CurrentEntry(List<Entry> entries)
	{
		string id = GameRef.Get(Target, "CurrentCountry.id") as string;
		return (id == null) ? (-1) : entries.FindIndex(e => (string)e.Item == id);
	}

	protected override void AddCommands(bool chosen)
	{
		if (chosen)
		{
			Command("reset", "Reset this country", delegate
			{
				NguiClick.Click(GameRef.Get(Target, "countryResetButton"));
				Say("Country reset to the game's own values.");
			}, "Puts back everything the game sets for this country, on all three country panels.");
		}
	}
}

// Government actions.
public sealed class SCActionsBinder : SCItemBinder
{
	public SCActionsBinder(string typeName, string title)
		: base(typeName, title)
	{
	}

	protected override string Noun => "action";

	private object List => GameRef.Get(Target, "actionsList");

	protected override ICollection<Transform> LeaveOut => new Transform[1] { (List as Component)?.transform };

	protected override List<Entry> Entries()
	{
		return ListEntries(List);
	}

	internal static List<Entry> ListEntries(object list)
	{
		List<Entry> entries = new List<Entry>();
		foreach (object item in (GameRef.Get(list, "elements") as IEnumerable) ?? new object[0])
		{
			object element = item;
			entries.Add(new Entry
			{
				Name = GameRef.Clean(SCFormReader.Localise(GameRef.Get(element, "Name") as string)) ?? "no name",
				Item = element,
				Pick = () => GameRef.Call(list, "Select", element)
			});
		}
		SortByName(entries);
		return entries;
	}

	protected override int CurrentEntry(List<Entry> entries)
	{
		return IndexOf(entries, Alive(GameRef.Get(List, "Selected")));
	}

	protected override void AddCommands(bool chosen)
	{
		Command("new", "New action", delegate
		{
			GameRef.Call(List, "ClickedCreate");
			Rebuild();
			Say("New action made and chosen. Give it a name below.");
		});
		if (chosen)
		{
			Command("copy", "Copy this action", delegate
			{
				GameRef.Call(List, "ClickedDuplicate");
				Rebuild();
				Say("Copied. " + (GameRef.Get(List, "Selected.Name") as string) + " is chosen.");
			});
			Command("delete", "Delete this action", delegate
			{
				string name = GameRef.Get(List, "Selected.Name") as string;
				GameRef.Call(List, "ClickedDelete");
				Rebuild();
				Say(name + " deleted.");
			}, "Deletes at once, without asking.");
		}
	}

	protected override void AddLast(bool chosen)
	{
		Group("All actions");
		Command("import", "Copy an action from another disease type", () => GameRef.Call(Target, "StartImportAction"));
		Command("defaults", "Reset all actions", () => GameRef.Call(Target, "ResetActions"), "Asks first, then puts back the game's own actions.");
		Command("clear", "Delete all actions", () => GameRef.Call(List, "ClickedDeleteAll"), "Asks first.");
	}
}

// Transmissions, symptoms and abilities: a honeycomb of 55 places.
public sealed class SCTraitsBinder : SCItemBinder
{
	public SCTraitsBinder(string typeName, string title)
		: base(typeName, title)
	{
	}

	protected override string Noun => "trait";

	private object Tree => GameRef.Get(Target, "techTree");

	private object Hex => Alive(GameRef.Get(Target, "selectedHex"));

	protected override ICollection<Transform> LeaveOut
	{
		get
		{
			List<Transform> skip = new List<Transform>();
			foreach (string member in new string[6] { "TechGrid", "AddTechHexButton", "RemoveTechHexButton", "clearButton", "defaultButton", "TechSelectedName" })
			{
				Transform t = (GameRef.Get(Target, member) as Component)?.transform;
				if (t != null)
				{
					skip.Add((member == "TechGrid") ? t.parent : t);
				}
			}
			foreach (string member in new string[2] { "sidebarDefaultTechContainer", "noTraitSelectedObject" })
			{
				Transform t = (GameRef.Get(Target, member) as GameObject)?.transform;
				if (t != null)
				{
					skip.Add(t);
				}
			}
			return skip;
		}
	}

	private List<Entry> Hexes(bool filled)
	{
		List<Entry> entries = new List<Entry>();
		if (!(GameRef.Get(Tree, "hexes") is IDictionary hexes))
		{
			return entries;
		}
		for (int i = 1; i <= hexes.Count; i++)
		{
			object hex = hexes[i];
			if ((GameRef.Get(hex, "tech") != null) != filled)
			{
				continue;
			}
			entries.Add(new Entry
			{
				Name = filled ? TraitName(hex) + ", " + Place(i) : Place(i),
				Item = hex,
				Pick = () => Select(hex)
			});
		}
		return entries;
	}

	private static string TraitName(object hex)
	{
		string name = GameRef.Get(hex, "tech.name") as string;
		string found = string.IsNullOrEmpty(name) ? null : Loc.Resolve(name);
		return GameRef.Clean(string.IsNullOrEmpty(found) ? name : found) ?? "no name";
	}

	// Columns of six and five places in turn, the shorter ones half a step lower.
	private static string Place(int position)
	{
		int n = position - 1;
		n += n / 11;
		return "column " + (n / 6 + 1) + ", row " + (n % 6 + 1);
	}

	private void Select(object hex)
	{
		object old = Hex;
		if (old != null)
		{
			GameRef.Call(old, "SetSelected", false);
		}
		GameRef.Call(Target, "SetTechInfo", hex);
		GameRef.Call(hex, "SetSelected", true);
	}

	protected override List<Entry> Entries()
	{
		return Hexes(filled: true);
	}

	protected override int CurrentEntry(List<Entry> entries)
	{
		return IndexOf(entries, Hex);
	}

	protected override void AddCommands(bool chosen)
	{
		Command("new", "New trait", () => ChoosePlace("Place for the new trait", delegate(object hex)
		{
			Select(hex);
			GameRef.Call(Target, "OnAddTechHexClicked");
			AfterChange("New trait made and chosen. Its settings are below.");
		}), "Asks where it goes. A trait can lead to the ones next to it.");
		Command("newDefault", "Add one of the game's traits", () => ChoosePlace("Place for the trait", delegate(object hex)
		{
			Select(hex);
			AccessibilityHost.RunNextFrame(ChooseDefault);
		}), "Asks where it goes, then which of the game's traits to copy there.");
		if (!chosen)
		{
			return;
		}
		AccessibleItem place = Row("place", "Place in the grid", ItemRole.Slider, () => ChoosePlace("New place", MoveTo), () => GameRef.Sentence("Next to it: " + Neighbours(), "Enter moves the trait to an empty place"));
		place.ValueProvider = () => Place(GameRef.Int(Hex, "gridID"));
		Command("delete", "Delete this trait", delegate
		{
			string name = TraitName(Hex);
			GameRef.Call(Target, "OnRemoveTechHexClicked");
			AfterChange(name + " deleted.");
		}, "Deletes at once, without asking.");
	}

	private void AfterChange(string words)
	{
		AccessibilityHost.RunNextFrame(delegate
		{
			if (Screen != null)
			{
				Rebuild();
				FocusKey("chooser");
				Say(words);
			}
		});
	}

	private void ChoosePlace(string label, Action<object> act)
	{
		List<KeyValuePair<string, Action>> options = new List<KeyValuePair<string, Action>>();
		foreach (Entry entry in Hexes(filled: false))
		{
			object hex = entry.Item;
			string near = NeighboursOf(hex);
			options.Add(new KeyValuePair<string, Action>(entry.Name + ((near == null) ? "" : ", next to " + near), () => act(hex)));
		}
		if (options.Count == 0)
		{
			Say("All 55 places are taken.");
			return;
		}
		Choose(label, options);
	}

	private void ChooseDefault()
	{
		Guarded(delegate
		{
			object list = GameRef.Get(Target, "sidebarDefaultTechList");
			GameRef.TryCall(GameRef.Get(list, "onShow"), "Invoke", list);
			List<KeyValuePair<string, Action>> options = new List<KeyValuePair<string, Action>>();
			foreach (object element in (GameRef.Get(list, "elements") as IEnumerable) ?? new object[0])
			{
				object chosen = element;
				string name = GameRef.Get(element, "elementText") as string;
				string found = string.IsNullOrEmpty(name) ? null : Loc.Resolve(name);
				options.Add(new KeyValuePair<string, Action>(GameRef.Clean(string.IsNullOrEmpty(found) ? name : found) ?? "no name", delegate
				{
					GameRef.Call(list, "OnSelectElement", chosen);
					AfterChange("Added. Its settings are below.");
				}));
			}
			options.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.CurrentCultureIgnoreCase));
			Choose("Trait to copy", options);
		});
	}

	private void MoveTo(object hex)
	{
		int from = GameRef.Int(Hex, "gridID");
		int to = GameRef.Int(hex, "gridID");
		GameRef.Call(Tree, "SwitchHexesByID", from, to);
		foreach (Entry entry in Entries())
		{
			if (GameRef.Int(entry.Item, "gridID") == to)
			{
				entry.Pick();
			}
		}
		AfterChange("Moved to " + Place(to) + ".");
	}

	private string Neighbours()
	{
		return NeighboursOf(Hex) ?? "nothing";
	}

	private string NeighboursOf(object hex)
	{
		if (!(hex is Component here))
		{
			return null;
		}
		List<string> names = new List<string>();
		float reach = float.MaxValue;
		List<Entry> filled = Hexes(filled: true);
		foreach (Entry entry in Hexes(filled: false))
		{
			filled.Add(entry);
		}
		foreach (Entry entry in filled)
		{
			float distance = Vector3.Distance(((Component)entry.Item).transform.localPosition, here.transform.localPosition);
			if (distance > 0.1f && distance < reach)
			{
				reach = distance;
			}
		}
		foreach (Entry entry in Hexes(filled: true))
		{
			float distance = Vector3.Distance(((Component)entry.Item).transform.localPosition, here.transform.localPosition);
			if (distance > 0.1f && distance < reach * 1.35f)
			{
				names.Add(TraitName(entry.Item));
			}
		}
		return (names.Count == 0) ? null : string.Join(", ", names.ToArray());
	}

	protected override void AddLast(bool chosen)
	{
		Group("All traits");
		Command("defaults", "Reset all traits", () => NguiClick.Click(GameRef.Get(Target, "defaultButton")), "Asks first, then puts back the game's own traits.");
		Command("clear", "Remove all traits", () => NguiClick.Click(GameRef.Get(Target, "clearButton")), "Asks first.");
	}
}
