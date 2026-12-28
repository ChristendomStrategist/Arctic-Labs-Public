using System;
using System.Collections;
using System.Collections.Generic;
using Accessibility;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Plugin;
using PlagueIncAccess.Plugin.Binders;
using UnityEngine;

namespace PlagueIncAccess.ScenarioCreator;

// An event reads as sentences: "If infected people is more than 1000, or ...". Enter on a line lists
// what can be done with it, in place of the game's toolbar, drag handles and right-click menu.
public abstract class SCLogicBinder : SCItemBinder
{
	// A line just added, taken out again if its editor is cancelled.
	private static Component s_fresh;

	protected SCLogicBinder(string typeName, string title)
		: base(typeName, title)
	{
	}

	protected static object Events => GameRef.Static("CEventScreen", "instance");

	protected static List<object> Blocks(object container)
	{
		List<object> blocks = new List<object>();
		foreach (object block in (GameRef.Get(container, "children") as IEnumerable) ?? new object[0])
		{
			if (Alive(block) != null)
			{
				blocks.Add(block);
			}
		}
		return blocks;
	}

	// A condition with no alternatives is kept in its container, not in the line itself.
	private static object HandleOf(object line)
	{
		object container = GameRef.Get(line, "Container");
		object inline = GameRef.Get(container, "inlineCondition");
		if (inline != null && Blocks(container).Count == 1)
		{
			return inline;
		}
		return GameRef.Get(line, "condition") ?? GameRef.Get(line, "effect");
	}

	protected static string Key(object component)
	{
		return "line " + ((Component)component).GetInstanceID();
	}

	protected override void OnBound()
	{
		base.OnBound();
		if (Alive(s_fresh) != null)
		{
			object handle = HandleOf(s_fresh);
			if (string.IsNullOrEmpty(SCWords.Describe(GameRef.Get(handle, "SyntaxTree"), inner: true)) || SCWords.IsNull(GameRef.Get(handle, "SyntaxTree")))
			{
				Remove(s_fresh);
				Save();
			}
		}
		s_fresh = null;
	}

	// Alternatives and tests inside outcomes belong to the game's advanced mode.
	protected static void Advanced()
	{
		object events = Events;
		if (GameRef.Bool(events, "isSimpleMode"))
		{
			ReflCache.Field(GameRef.Get(events, "CurrentEvent").GetType(), "advancedEvent")?.SetValue(GameRef.Get(events, "CurrentEvent"), true);
			GameRef.Call(events, "SetAdvancedMode");
		}
	}

	protected static void Save()
	{
		GameRef.Call(Events, "SaveCurrentEvent");
	}

	private static void Focus(object block)
	{
		GameRef.Call(Events, "BlockSelected", block);
	}

	protected string LogicSignature(object panel)
	{
		System.Text.StringBuilder all = new System.Text.StringBuilder();
		foreach (object block in Blocks(GameRef.Get(panel, "Blocks")))
		{
			AddTo(all, block);
		}
		return all.ToString();
	}

	private static void AddTo(System.Text.StringBuilder all, object block)
	{
		all.Append(Key(block));
		object tree = GameRef.Get(HandleOf(block), "SyntaxTree");
		if (tree != null)
		{
			all.Append(tree.GetHashCode());
		}
		foreach (string member in new string[3] { "Expressions", "Effects", "Elses" })
		{
			object container = GameRef.Get(block, member);
			if (container != null)
			{
				foreach (object child in Blocks(container))
				{
					AddTo(all, child);
				}
			}
		}
	}

	protected void AddConditions(object panel, string name, string help, bool country)
	{
		Group(name);
		List<object> all = Blocks(GameRef.Get(panel, "Blocks"));
		for (int i = 0; i < all.Count; i++)
		{
			object or = all[i];
			List<object> lines = Blocks(GameRef.Get(or, "Expressions"));
			for (int j = 0; j < lines.Count; j++)
			{
				object line = lines[j];
				object handle = HandleOf(line);
				string start = (j > 0) ? "or " : ((i > 0) ? "and " : "");
				string words = start + SCWords.Describe(GameRef.Get(handle, "SyntaxTree"));
				Row(Key(line), char.ToUpperInvariant(words[0]) + words.Substring(1), ItemRole.Button, () => ConditionMenu(panel, or, line, handle, country), () => "Enter lists what can be done with this condition.");
			}
		}
		if (all.Count == 0)
		{
			Text("none " + name, "No conditions here", () => help);
		}
		Row("add " + name, "Add a condition", ItemRole.Button, () => ConditionKinds("New condition", country, delegate
		{
			int before = all.Count;
			GameRef.Call(panel, "ClickedAddAnd");
			List<object> now = Blocks(GameRef.Get(panel, "Blocks"));
			if (now.Count <= before)
			{
				Say("This event has no room for more conditions.");
				return null;
			}
			return Fresh(Blocks(GameRef.Get(now[now.Count - 1], "Expressions"))[0]);
		}), () => help);
	}

	private static object Fresh(object line)
	{
		s_fresh = line as Component;
		return HandleOf(line);
	}

	private void ConditionKinds(string title, bool country, Func<object> handle)
	{
		List<KeyValuePair<string, Action>> kinds = new List<KeyValuePair<string, Action>>();
		void Kind(string name, string method)
		{
			kinds.Add(new KeyValuePair<string, Action>(name, delegate
			{
				object target = handle();
				if (target != null)
				{
					GameRef.Call(target, method);
				}
			}));
		}
		Kind("Compare something in the game with a value", "ClickedExpressionPreset");
		Kind("Random chance", "ClickedRandomChancePreset");
		if (!country)
		{
			Kind("Other events have or have not happened", "ClickedEventTrigger");
			Kind("Traits are or are not evolved", "ClickedTechTrigger");
		}
		Choose(title, kinds, echo: false);
	}

	private void ConditionMenu(object panel, object or, object line, object handle, bool country)
	{
		List<object> lines = Blocks(GameRef.Get(or, "Expressions"));
		object whole = (lines.Count > 1) ? line : or;
		List<KeyValuePair<string, Action>> menu = new List<KeyValuePair<string, Action>>();
		if (!SCWords.IsNull(GameRef.Get(handle, "SyntaxTree")))
		{
			menu.Add(new KeyValuePair<string, Action>("Change it", () => GameRef.Call(handle, "ClickedEditCurrent")));
		}
		menu.Add(new KeyValuePair<string, Action>("Replace it with another kind", () => ConditionKinds("Kind of condition", country, () => handle)));
		menu.Add(new KeyValuePair<string, Action>("Add an alternative, this or something else", () => ConditionKinds("Alternative", country, delegate
		{
			Advanced();
			Focus(or);
			GameRef.Call(panel, "ClickedAddOr");
			List<object> now = Blocks(GameRef.Get(or, "Expressions"));
			if (now.Count <= lines.Count)
			{
				Say("This event has no room for more conditions.");
				return null;
			}
			return Fresh(now[now.Count - 1]);
		})));
		AddMoves(menu, whole, line);
		Choose("Condition", menu, echo: false);
	}

	protected void AddMoves(List<KeyValuePair<string, Action>> menu, object block, object line)
	{
		menu.Add(new KeyValuePair<string, Action>("Move up", () => Act(block, "ClickedMoveUp", "Moved up.")));
		menu.Add(new KeyValuePair<string, Action>("Move down", () => Act(block, "ClickedMoveDown", "Moved down.")));
		menu.Add(new KeyValuePair<string, Action>("Copy", () => Act(block, "ClickedDuplicate", "Copied.")));
		menu.Add(new KeyValuePair<string, Action>("Delete", delegate
		{
			Remove(line);
			Save();
			After("Deleted.");
		}));
	}

	// The last line of a statement takes the statement with it.
	private static void Remove(object line)
	{
		object block = line;
		while (true)
		{
			object parent = GameRef.Get(block, "Parent");
			object container = GameRef.Get(block, "Container");
			if (Alive(parent) == null || Blocks(container).Count > 1 || GameRef.Get(parent, "Elses") != null)
			{
				break;
			}
			block = parent;
		}
		GameRef.Call(block, "ClickedDelete");
	}

	private void Act(object block, string method, string said)
	{
		string before = ExtraSignature();
		GameRef.Call(block, method);
		Save();
		After((ExtraSignature() == before) ? "It cannot go any further, or there is no more room." : said);
	}

	protected void After(string said)
	{
		AccessibilityHost.RunNextFrame(delegate
		{
			if (Screen != null)
			{
				Rebuild();
				Say(GameRef.Sentence(said, Screen.Current?.ToSpeech()));
			}
		});
	}

	protected void AddOutcomes(object panel)
	{
		Group("Outcomes");
		List<object> all = Blocks(GameRef.Get(panel, "Blocks"));
		foreach (object block in all)
		{
			AddOutcome(panel, block, block, "If ");
		}
		if (all.Count == 0)
		{
			Text("none outcomes", "No outcomes, so nothing happens yet");
		}
		Row("add outcome", "Add an outcome", ItemRole.Button, delegate
		{
			List<KeyValuePair<string, Action>> menu = new List<KeyValuePair<string, Action>>();
			foreach (KeyValuePair<string, string> kind in EffectKinds)
			{
				string method = kind.Value;
				menu.Add(new KeyValuePair<string, Action>(kind.Key, delegate
				{
					object added = AddBlock(panel, "ClickedAddAlways");
					if (added != null)
					{
						GameRef.Call(Fresh(Blocks(GameRef.Get(added, "Effects"))[0]), method);
					}
				}));
			}
			menu.Add(new KeyValuePair<string, Action>("Something with a condition of its own", delegate
			{
				Advanced();
				object added = AddBlock(panel, "ClickedAddIf");
				if (added != null)
				{
					s_fresh = added as Component;
					GameRef.Call(GameRef.Get(added, "condition"), "ClickedEdit");
				}
			}));
			Choose("New outcome", menu, echo: false);
		}, () => "What happens in the game when every condition above is met.");
	}

	private object AddBlock(object panel, string method)
	{
		int before = Blocks(GameRef.Get(panel, "Blocks")).Count;
		GameRef.Call(panel, method);
		List<object> now = Blocks(GameRef.Get(panel, "Blocks"));
		if (now.Count <= before)
		{
			Say("This event has no room for more outcomes.");
			return null;
		}
		return now[now.Count - 1];
	}

	private static readonly Dictionary<string, string> EffectKinds = new Dictionary<string, string>
	{
		{ "Change something in the game", "ClickedAssignment" },
		{ "Show news or a pop-up", "ClickedSetNews" }
	};

	private void AddOutcome(object panel, object block, object top, string start)
	{
		object condition = GameRef.Get(block, "condition");
		bool always = block.GetType().Name == "AlwaysBlock";
		if (condition != null)
		{
			string words = SCWords.Describe(GameRef.Get(condition, "SyntaxTree"));
			Row(Key(block), start + (string.IsNullOrEmpty(words) ? "condition not set" : words), ItemRole.Button, () => TestMenu(panel, block, top, condition), () => "Enter lists what can be done with this test. The lines below it happen when it is true.");
		}
		else if (!always)
		{
			Row(Key(block), "Otherwise", ItemRole.Button, () => TestMenu(panel, block, top, null), () => "The lines below happen when none of the tests above are true.");
		}
		foreach (object line in Blocks(GameRef.Get(block, "Effects")))
		{
			object handle = GameRef.Get(line, "effect");
			string words = SCWords.Describe(GameRef.Get(handle, "SyntaxTree"), effect: true);
			Row(Key(line), (always ? "Always " : "Then ") + words, ItemRole.Button, () => EffectMenu(block, line, handle, always), () => "Enter lists what can be done with this outcome.");
		}
		object elses = GameRef.Get(block, "Elses");
		if (elses != null)
		{
			foreach (object child in Blocks(elses))
			{
				AddOutcome(panel, child, top, "Or else, if ");
			}
		}
	}

	private void EffectMenu(object block, object line, object handle, bool always)
	{
		List<KeyValuePair<string, Action>> menu = new List<KeyValuePair<string, Action>>();
		if (!SCWords.IsNull(GameRef.Get(handle, "SyntaxTree")))
		{
			menu.Add(new KeyValuePair<string, Action>("Change it", () => GameRef.Call(handle, "ClickedEditCurrent")));
		}
		AddKinds(menu, "Replace it: ", () => handle);
		if (!always)
		{
			AddKinds(menu, "Add another here: ", () => NewEffect(block));
		}
		AddMoves(menu, always ? block : line, line);
		Choose("Outcome", menu, echo: false);
	}

	private object NewEffect(object block)
	{
		object container = GameRef.Get(block, "Effects");
		int before = Blocks(container).Count;
		GameRef.Call(GameRef.Get(Blocks(container)[0], "effect"), "ClickedAddEffect");
		List<object> now = Blocks(container);
		if (now.Count <= before)
		{
			Say("This event has no room for more outcomes.");
			return null;
		}
		return Fresh(now[now.Count - 1]);
	}

	private void AddKinds(List<KeyValuePair<string, Action>> menu, string start, Func<object> handle)
	{
		foreach (KeyValuePair<string, string> kind in EffectKinds)
		{
			string method = kind.Value;
			menu.Add(new KeyValuePair<string, Action>(start + char.ToLowerInvariant(kind.Key[0]) + kind.Key.Substring(1), delegate
			{
				object target = handle();
				if (target == null)
				{
					return;
				}
				if (method == "ClickedSetNews" && !GameRef.Bool(target, "NewsValid"))
				{
					Say("There is already news here. Only one is allowed for each outcome.");
					if (Alive(s_fresh) != null)
					{
						Remove(s_fresh);
						s_fresh = null;
					}
					return;
				}
				GameRef.Call(target, method);
			}));
		}
	}

	private void TestMenu(object panel, object block, object top, object condition)
	{
		List<KeyValuePair<string, Action>> menu = new List<KeyValuePair<string, Action>>();
		if (condition != null)
		{
			menu.Add(new KeyValuePair<string, Action>("Change the condition", () => GameRef.Call(condition, "ClickedEdit")));
		}
		AddKinds(menu, "Add an outcome here: ", () => NewEffect(block));
		menu.Add(new KeyValuePair<string, Action>("Add another test for when this is false, else if", delegate
		{
			Focus(top);
			GameRef.Call(panel, "ClickedAddElseIf");
			Save();
			After("Added.");
		}));
		if (Alive(GameRef.Get(top, "Else")) == null)
		{
			menu.Add(new KeyValuePair<string, Action>("Add what happens otherwise, else", delegate
			{
				Focus(top);
				GameRef.Call(panel, "ClickedAddElse");
				Save();
				After("Added.");
			}));
		}
		menu.Add(new KeyValuePair<string, Action>("Move up", () => Act(block, "ClickedMoveUp", "Moved up.")));
		menu.Add(new KeyValuePair<string, Action>("Move down", () => Act(block, "ClickedMoveDown", "Moved down.")));
		menu.Add(new KeyValuePair<string, Action>("Copy", () => Act(block, "ClickedDuplicate", "Copied.")));
		menu.Add(new KeyValuePair<string, Action>("Delete this test and its outcomes", () => Act(block, "ClickedDelete", "Deleted.")));
		Choose("Test", menu, echo: false);
	}
}

public sealed class SCEventsBinder : SCLogicBinder
{
	public SCEventsBinder(string typeName, string title)
		: base(typeName, title)
	{
	}

	protected override string Noun => "event";

	private object List => GameRef.Get(Target, "eventList");

	protected override Transform FormRoot => (GameRef.Get(Target, "advancedScreen") as Component)?.transform;

	protected override List<Entry> Entries()
	{
		return SCActionsBinder.ListEntries(List);
	}

	protected override int CurrentEntry(List<Entry> entries)
	{
		return IndexOf(entries, Alive(GameRef.Get(List, "Selected")));
	}

	// The plagues are fixed once the scenario has a disease of its own.
	protected override void AddFields()
	{
		int fixedFrom = Fields.FindIndex(f => f.Kind == SCFieldKind.Tick && f.Comp.GetComponent("UIButton") is Component button && GameRef.Get(button, "isEnabled") is bool usable && !usable);
		if (fixedFrom >= 0)
		{
			int heading = Fields.FindLastIndex(fixedFrom, f => f.Kind == SCFieldKind.Heading);
			if (heading >= 0)
			{
				Fields.RemoveRange(heading, Fields.Count - heading);
			}
		}
		base.AddFields();
	}

	protected override string ExtraSignature()
	{
		string all = base.ExtraSignature();
		if (Alive(GameRef.Get(List, "Selected")) != null)
		{
			foreach (string panel in new string[3] { "globalConditionsPanel", "localConditionsPanel", "outcomesPanel" })
			{
				all += LogicSignature(GameRef.Get(Target, panel));
			}
		}
		return all;
	}

	protected override void AddCommands(bool chosen)
	{
		Command("new", "New event", delegate
		{
			GameRef.Call(List, "ClickedCreate");
			FocusKey("chooser");
		}, "Asks for a name.");
		if (!chosen)
		{
			return;
		}
		Command("rename", "Rename this event", () => GameRef.Call(GameRef.TryCall(GameRef.Static("CUIManager", "instance"), "GetOverlay", "Edit_Name_Modal"), "Show", GameRef.Get(List, "Selected")));
		Command("copy", "Copy this event", delegate
		{
			GameRef.Call(List, "ClickedDuplicate");
			After("Copied.");
		});
		Command("delete", "Delete this event", delegate
		{
			GameRef.Call(List, "ClickedDelete");
			After("Deleted.");
		}, "Deletes at once, without asking.");
		AddConditions(GameRef.Get(Target, "globalConditionsPanel"), "World conditions", "The event only happens on a day when all of these are true for the whole world.", country: false);
		AddConditions(GameRef.Get(Target, "localConditionsPanel"), "Country conditions", "The event only happens if the game finds a country that meets all of these.", country: true);
		AddOutcomes(GameRef.Get(Target, "outcomesPanel"));
	}

	protected override void AddLast(bool chosen)
	{
		Group("All events");
		Command("defaults", "Choose which of the game's events to keep", () => SCScreenRouter.Show("Select_Default_Events_Overlay"));
		Command("clear", "Delete all events", () => GameRef.Call(List, "ClickedDeleteAll"), "Asks first.");
	}
}

public sealed class SCConditionBinder : SCLogicBinder
{
	public SCConditionBinder(string typeName, string title)
		: base(typeName, title)
	{
	}

	protected override string Noun => "condition";

	protected override Transform FormRoot => null;

	protected override List<Entry> Entries()
	{
		return new List<Entry>();
	}

	protected override int CurrentEntry(List<Entry> entries)
	{
		return -1;
	}

	protected override void AddCommands(bool chosen)
	{
	}

	protected override string ExtraSignature()
	{
		return LogicSignature(GameRef.Get(Target, "globalConditionsPanel")) + LogicSignature(GameRef.Get(Target, "localConditionsPanel")) + GameRef.Bool(Target, "okButton.isEnabled");
	}

	protected override void AddFields()
	{
		AddConditions(GameRef.Get(Target, "globalConditionsPanel"), "World conditions", "All of these must be true for the whole world.", country: false);
		AddConditions(GameRef.Get(Target, "localConditionsPanel"), "Country conditions", "All of these must be true for the country the event is about.", country: true);
		Group("Finish");
		Command("ok", "Use these conditions", () => GameRef.Call(Target, "ClickedApply"));
		Command("cancel", "Cancel", GoBack);
	}

	protected override void GoBack()
	{
		GameRef.Call(Target, "ClickedClose");
	}
}

// One comparison or one change: what, how, and to what value.
public sealed class SCExpressionBinder : SCFormBinder
{
	public SCExpressionBinder(string typeName, string title)
		: base(typeName, title)
	{
	}

	private bool Outcome => TargetTypeName == "OutcomeExpressionEditorOverlay";

	private bool Numeric => GameRef.Int(Target, "EditState") == 0;

	protected override Transform FormRoot => null;

	protected override string ExtraSignature()
	{
		System.Text.StringBuilder all = new System.Text.StringBuilder(Numeric ? "n" : "t");
		all.Append(GameRef.Bool(Target, "okButton.isEnabled"));
		if (Numeric)
		{
			foreach (string side in Sides())
			{
				foreach (object row in Terms(side))
				{
					all.Append(((Component)row).GetInstanceID()).Append(GameRef.Int(row, "variable.Mode")).Append(GameRef.Int(row, "openBracket.Limit")).Append(GameRef.Int(row, "closeBracket.Limit")).Append(';');
				}
			}
		}
		else
		{
			all.Append(GameRef.Int(Target, "nonNumericExpression.EditState"));
		}
		return all.ToString();
	}

	private string[] Sides()
	{
		return Outcome ? new string[1] { "expression" } : new string[2] { "leftExpression", "rightExpression" };
	}

	private List<object> Terms(string side)
	{
		List<object> rows = new List<object>();
		foreach (object row in (GameRef.Get(Target, side + ".rows") as IEnumerable) ?? new object[0])
		{
			if (row is Component component && component != null)
			{
				rows.Add(row);
			}
		}
		return rows;
	}

	protected override string Intro()
	{
		return char.ToUpperInvariant(Words()[0]) + Words().Substring(1);
	}

	private string Words()
	{
		string words = SCWords.Describe(GameRef.Get(Target, "SyntaxTree"), effect: Outcome);
		return string.IsNullOrEmpty(words) ? "not set" : words;
	}

	protected override void AddFields()
	{
		Text("words", "So far").ValueProvider = Words;
		if (Outcome && Numeric)
		{
			Variable("what", "What to change", GameRef.Get(Target, "variable"));
			Comparison("How to change it", SCWords.Assignments, SCWords.Assignment);
			AddSide("expression", "New value");
		}
		else if (Numeric)
		{
			AddSide("leftExpression", "Left side");
			Comparison("Comparison", SCWords.Comparators, SCWords.Operator);
			AddSide("rightExpression", "Right side");
		}
		else
		{
			object sub = GameRef.Get(Target, "nonNumericExpression");
			Variable("what", Outcome ? "What to change" : "What to test", GameRef.Get(sub, "variableDropdown"));
			if (!Outcome)
			{
				Comparison("Comparison", new string[2] { "=", "≠" }, SCWords.Operator);
			}
			switch (GameRef.Get(sub, "EditState")?.ToString())
			{
			case "Boolean":
				AddField(Field(SCFieldKind.Switch, GameRef.Get(sub, "expressionToggle"), Outcome ? "New value" : "Value"));
				break;
			case "Enumeration":
				AddField(Field(SCFieldKind.List, GameRef.Get(sub, "expressionList"), Outcome ? "New value" : "Value"));
				break;
			}
		}
		Group("Finish");
		bool ready = GameRef.Bool(Target, "okButton.isEnabled");
		Row("ok", ready ? "Use this" : "Use this, not ready yet", ItemRole.Button, delegate
		{
			if (GameRef.Bool(Target, "okButton.isEnabled"))
			{
				GameRef.Call(Target, "ClickedApply");
			}
			else
			{
				Say("Something is still not set. " + Words() + ".");
			}
		});
		Row("cancel", "Cancel", ItemRole.Button, GoBack);
	}

	private static SCField Field(SCFieldKind kind, object comp, string label, string tip = null)
	{
		Component component = comp as Component;
		return new SCField
		{
			Kind = kind,
			Comp = component,
			At = component?.transform,
			Row = new SCRow(),
			Label = label,
			Tip = tip
		};
	}

	private void Variable(string key, string label, object handle)
	{
		Row(key, label, ItemRole.Button, () => OpenVariables(handle), () => GameRef.Sentence(VariableHelp(handle), "Enter lists everything the game keeps track of")).ValueProvider = () => VariableName(handle);
	}

	private static string VariableName(object handle)
	{
		object tree = GameRef.Get(handle, "SyntaxTree");
		return SCWords.IsNull(tree) ? "not chosen" : SCWords.Describe(tree);
	}

	private static string VariableHelp(object handle)
	{
		object tooltip = GameRef.Get(handle, "tooltip");
		return string.IsNullOrEmpty(GameRef.Get(tooltip, "localisationTag") as string) ? null : SCFormReader.TipOf(tooltip);
	}

	private static void OpenVariables(object handle)
	{
		if (handle.GetType().Name == "VariableHandle")
		{
			GameRef.Call(handle, "ClickedVariable");
		}
		else
		{
			GameRef.Call(handle, "OnClick");
		}
	}

	private void Comparison(string label, string[] symbols, Func<string, string> word)
	{
		AccessibleItem item = Row("how", label, ItemRole.Slider, delegate
		{
			List<KeyValuePair<string, Action>> options = new List<KeyValuePair<string, Action>>();
			foreach (string symbol in symbols)
			{
				string chosen = symbol;
				options.Add(new KeyValuePair<string, Action>(Capital(word(symbol)), () => GameRef.Call(Target, "SelectedComparator", chosen)));
			}
			Choose(label, options, Array.IndexOf(symbols, Symbol()));
		});
		item.ValueProvider = () => word(Symbol()).ToLowerInvariant();
		item.OnLeft = () => StepComparison(symbols, -1);
		item.OnRight = () => StepComparison(symbols, 1);
	}

	private static string Capital(string text)
	{
		return char.ToUpperInvariant(text[0]) + text.Substring(1);
	}

	private string Symbol()
	{
		return (Numeric ? null : GameRef.Get(Target, "nonNumericExpression.comparator") as string) ?? GameRef.Get(Target, "_comparator") as string ?? "=";
	}

	private void StepComparison(string[] symbols, int by)
	{
		int to = Array.IndexOf(symbols, Symbol()) + by;
		if (to >= 0 && to < symbols.Length)
		{
			GameRef.Call(Target, "SelectedComparator", symbols[to]);
		}
	}

	private void AddSide(string side, string name)
	{
		Group(name);
		List<object> rows = Terms(side);
		for (int i = 0; i < rows.Count; i++)
		{
			object row = rows[i];
			object handle = GameRef.Get(row, "variable");
			string which = (rows.Count > 1) ? " " + (i + 1) : "";
			string key = side + ((Component)row).GetInstanceID();
			if (i > 0)
			{
				object dropdown = GameRef.Get(row, "operator_.dropdown");
				string[] signs = new string[4] { "+", "-", "*", "/" };
				AccessibleItem sign = Row(key + "sign", "Joined by", ItemRole.Slider, null, () => "Left and Right change it.");
				sign.ValueProvider = () => SCWords.Operator(GameRef.Get(dropdown, "value") as string ?? "");
				Action<int> step = delegate(int by)
				{
					int to = Array.IndexOf(signs, GameRef.Get(dropdown, "value") as string) + by;
					if (to >= 0 && to < signs.Length)
					{
						ReflCache.Prop(dropdown.GetType(), "value").SetValue(dropdown, signs[to], null);
					}
				};
				sign.OnLeft = () => step(-1);
				sign.OnRight = () => step(1);
			}
			Bracket(key + "open", "Brackets opening before value" + which, GameRef.Get(row, "openBracket"));
			AccessibleItem term = Row(key, "Value" + which, ItemRole.Button, delegate
			{
				Choose("Kind of value", new List<KeyValuePair<string, Action>>
				{
					new KeyValuePair<string, Action>("Something in the game", () => GameRef.Call(handle, "ClickedVariable")),
					new KeyValuePair<string, Action>("A number", () => Typed(handle, "ClickedLiteral", "literalEditor.input")),
					new KeyValuePair<string, Action>("A random number", () => Typed(handle, "ClickedRandom", "randomEditor.minimum"))
				}, GameRef.Get(handle, "Mode")?.ToString() switch
				{
					"Literal" => 1, 
					"Random" => 2, 
					_ => 0
				}, echo: false);
			}, () => GameRef.Sentence(VariableHelp(handle), "Enter chooses a number or something in the game"));
			term.ValueProvider = () => (GameRef.Get(handle, "Mode")?.ToString()) switch
			{
				"Literal" => "a number", 
				"Random" => "a random number", 
				_ => VariableName(handle)
			};
			switch (GameRef.Get(handle, "Mode")?.ToString())
			{
			case "Literal":
				AddField(Field(SCFieldKind.Edit, GameRef.Get(handle, "literalEditor.input"), "Number" + which));
				break;
			case "Random":
				AddField(Field(SCFieldKind.Edit, GameRef.Get(handle, "randomEditor.minimum"), "Random from" + which));
				AddField(Field(SCFieldKind.Edit, GameRef.Get(handle, "randomEditor.maximum"), "Random to" + which));
				break;
			}
			Bracket(key + "close", "Brackets closing after value" + which, GameRef.Get(row, "closeBracket"));
			if (rows.Count > 1)
			{
				Row(key + "remove", "Remove value" + which, ItemRole.Button, delegate
				{
					GameRef.Call(row, "ClickedDeleteRow");
					Rebuild();
					Say("Removed. " + Words() + ".");
				});
			}
		}
		Row(side + "add", "Add something to work out, such as times 2", ItemRole.Button, delegate
		{
			int before = Terms(side).Count;
			GameRef.Call(GameRef.Get(Target, side), "ClickedNewRow");
			Rebuild();
			Say((Terms(side).Count > before) ? "Value " + (before + 1) + " added." : "No more values fit here.");
		});
	}

	private void Typed(object handle, string method, string input)
	{
		GameRef.Call(handle, method);
		AccessibilityHost.RunNextFrame(delegate
		{
			if (Screen != null && GameRef.Get(handle, input) is Component field)
			{
				Rebuild();
				FocusKey(Field(SCFieldKind.Edit, field, null).Key);
				Say(Screen.Current?.ToSpeech());
			}
		});
	}

	private void Bracket(string key, string label, object bracket)
	{
		if (GameRef.Int(bracket, "Limit") <= 0)
		{
			return;
		}
		AccessibleItem item = Row(key, label, ItemRole.Slider, null, () => "Left and Right change how many. The game keeps the brackets in pairs.");
		item.ValueProvider = () => GameRef.Int(bracket, "Count").ToString();
		Action<int> step = delegate(int by)
		{
			object dropdown = GameRef.Get(bracket, "dropdown");
			IList items = GameRef.Get(dropdown, "items") as IList;
			int to = items.IndexOf(GameRef.Get(dropdown, "value")) + by;
			if (to >= 0 && to < items.Count)
			{
				ReflCache.Prop(dropdown.GetType(), "value").SetValue(dropdown, items[to], null);
			}
		};
		item.OnLeft = () => step(-1);
		item.OnRight = () => step(1);
	}

	protected override void GoBack()
	{
		GameRef.Call(Target, "ClickedClose");
	}
}

// Everything the game keeps track of, by category.
public sealed class SCVariableBinder : SCFormBinder
{
	public SCVariableBinder(string typeName, string title)
		: base(typeName, title)
	{
	}

	private static readonly string[] Levels = new string[3] { "toggleBasic", "toggleAdvanced", "toggleSuperAdvanced" };

	protected override Transform FormRoot => null;

	protected override string ExtraSignature()
	{
		int n = 0;
		int hash = 17;
		foreach (object row in Rows())
		{
			n++;
			hash = hash * 31 + ((Component)row).GetInstanceID();
		}
		return n + "/" + hash;
	}

	private IEnumerable<object> Rows()
	{
		foreach (object row in (GameRef.Get(Target, "tableRows") as IEnumerable) ?? new object[0])
		{
			if (GameRef.Bool(row, "IsScope") && GameRef.Bool(row, "IsType"))
			{
				yield return row;
			}
		}
	}

	protected override string Intro()
	{
		int n = 0;
		foreach (object row in Rows())
		{
			n++;
		}
		string chosen = SCWords.IsNull(GameRef.Get(Target, "SyntaxTree")) ? null : "Now " + SCWords.Describe(GameRef.Get(Target, "SyntaxTree"));
		return GameRef.Sentence(GameRef.Count(n, "thing") + " to choose from", chosen, "Tab moves by category, letters jump, Space explains, Enter chooses");
	}

	protected override void AddFields()
	{
		Group("Narrow the list");
		object filter = GameRef.Get(Target, "textFilter");
		Component component = filter as Component;
		AddField(new SCField { Kind = SCFieldKind.Edit, Comp = component, At = component.transform, Row = new SCRow(), Label = "Search", Tip = "Only shows names with these letters in them" });
		string[] names = new string[3] { "Show basic things", "Show advanced things", "Show very advanced things" };
		for (int i = 0; i < Levels.Length; i++)
		{
			Component toggle = GameRef.Get(Target, Levels[i]) as Component;
			AddField(new SCField { Kind = SCFieldKind.Tick, Comp = toggle, At = toggle.transform, Row = new SCRow(), Label = names[i] });
		}
		string category = null;
		foreach (object item in Rows())
		{
			object row = item;
			object variable = GameRef.Get(row, "variable");
			string now = GameRef.Get(variable, "category") as string ?? "Other";
			if (now != category)
			{
				category = now;
				string title = Loc.Resolve("UI_Event_Variable_Category_" + now.Replace(" ", "_"));
				Group(string.IsNullOrEmpty(title) || title.StartsWith("UI_") ? now : title);
			}
			string name = GameRef.Get(variable, "variableString") as string;
			AccessibleItem line = Row("variable " + ((Component)row).GetInstanceID(), GameRef.Clean(SCFormReader.Localise(name)) ?? "no name", ItemRole.ListItem, () => Pick(row), () => SCFormReader.TipOf(GameRef.Get(row, "tooltip")));
			line.IsSelectedProvider = () => ReferenceEquals(GameRef.Get(Target, "currentVariable"), variable);
		}
		Group("Finish");
		Row("cancel", "Cancel", ItemRole.Button, GoBack);
	}

	private void Pick(object row)
	{
		System.Reflection.FieldInfo current = ReflCache.Field(row.GetType(), "current");
		current.SetValue(null, row);
		GameRef.Call(Target, "VariableRowSelected");
		current.SetValue(null, null);
		GameRef.Call(Target, "ClickedApply");
	}

	protected override void GoBack()
	{
		GameRef.Call(Target, "ClickedClose");
	}
}
