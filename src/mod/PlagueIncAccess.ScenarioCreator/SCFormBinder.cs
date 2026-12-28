using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Plugin;
using PlagueIncAccess.Plugin.Binders;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace PlagueIncAccess.ScenarioCreator;

// The Scenario Creator's panels and dialogs, read as forms.
public class SCFormBinder : SetupListBinder
{
	protected sealed class Choice
	{
		public string Name;

		public string Detail;

		public bool Current;

		public bool Taken;

		public Action Pick;
	}

	// Where the player was on each panel, for coming back from a dialog.
	private static readonly Dictionary<string, string> s_places = new Dictionary<string, string>();

	private static readonly HashSet<string> s_explained = new HashSet<string>();

	private readonly string _type;

	private readonly string _title;

	protected List<SCField> Fields = new List<SCField>();

	private string _choosing;

	private Func<List<Choice>> _choices;

	private bool _echo;

	private string _returnTo;

	private bool _placed;

	public SCFormBinder(string typeName, string title)
	{
		_type = typeName;
		_title = title;
	}

	public override string TargetTypeName => _type;

	public override string[] RequiredGameMembers => new string[0];

	protected override string Title => _title;

	protected override string[] GuardedActions => new string[0];

	protected bool Choosing => _choices != null;

	protected virtual Transform FormRoot => Target.transform;

	protected virtual ICollection<Transform> LeaveOut => null;

	private float _bound;

	// The game fills a screen in at the end of the frame that shows it.
	protected override bool Ready => Time.unscaledTime - _bound > 0.05f;

	protected override void OnBound()
	{
		_bound = Time.unscaledTime;
	}

	private static float s_slowest = 0.012f;

	protected override string Signature()
	{
		float began = Time.realtimeSinceStartup;
		string all = Read();
		float took = Time.realtimeSinceStartup - began;
		if (took > s_slowest)
		{
			s_slowest = took;
			PIALog.Info(_type + ": reading the screen took " + (took * 1000f).ToString("0") + " ms.");
		}
		return all;
	}

	private string Read()
	{
		StringBuilder all = new StringBuilder(_choosing ?? "");
		if (_choices == null)
		{
			Fields = SCFormReader.Read(FormRoot, LeaveOut);
			foreach (SCField field in Fields)
			{
				all.Append(field.Key).Append(field.Label).Append(Enabled(field) ? ";" : "x;");
				if (field.Kind == SCFieldKind.Section)
				{
					all.Append(GameRef.Bool(field.Comp, "value"));
				}
			}
		}
		return all.Append(ExtraSignature()).ToString();
	}

	protected virtual string ExtraSignature()
	{
		return "";
	}

	protected override Action ResolveBack()
	{
		return delegate
		{
			if (Choosing)
			{
				StopChoosing();
				return;
			}
			GoBack();
		};
	}

	protected virtual void GoBack()
	{
		SCField exit = ExitButton();
		if (exit != null)
		{
			NguiClick.Click(exit.Comp);
		}
		else if (SCScreenRouter.IsOverlay(Target))
		{
			SCScreenRouter.Hide(Target);
		}
		else
		{
			SCAppMenu.Open();
		}
	}

	private SCField ExitButton()
	{
		SCField found = null;
		foreach (SCField field in Fields)
		{
			if (field.Kind == SCFieldKind.Button)
			{
				string name = field.At.name + " " + field.Label;
				if (name.IndexOf("Cancel", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Close", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Exit", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Back", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					found = field;
				}
			}
		}
		return found;
	}

	protected override string Header()
	{
		Place();
		int settings = Screen?.ControlCount ?? 0;
		string intro = Intro();
		bool first = s_explained.Add("keys");
		return GameRef.Sentence(_title, (settings == 0) ? null : GameRef.Count(settings, "item"), intro, first ? "Enter changes an item, Left and Right step through its choices, Space explains it, Tab moves to the next section, F10 opens the menu" : null, Screen?.Current?.ToSpeech());
	}

	// Text at the top of a dialog that the player needs before the controls.
	protected virtual string Intro()
	{
		List<string> lines = new List<string>();
		if (SCScreenRouter.IsOverlay(Target))
		{
			foreach (SCField field in Fields)
			{
				if (field.Kind > SCFieldKind.Text)
				{
					break;
				}
				lines.Add(field.Label);
			}
			// Long texts are for reading line by line.
			if (string.Join(" ", lines.ToArray()).Length > 300)
			{
				lines.Clear();
			}
		}
		return GameRef.Sentence(lines.ToArray());
	}

	protected override void AddRows()
	{
		if (Choosing)
		{
			AddChoices();
			return;
		}
		AddFields();
	}

	private void Place()
	{
		if (_placed || Choosing || Screen == null)
		{
			return;
		}
		_placed = true;
		if (Screen.FocusedIndex < 0 && !(s_places.TryGetValue(_type, out string key) && FocusKey(key)))
		{
			Screen.TryFocusIndex(FirstRow());
		}
	}

	private int FirstRow()
	{
		// A long text is read from its start.
		if (Fields.Count > 0 && Fields.FindAll(f => f.Kind == SCFieldKind.Text && f.Label.Length > 150).Count > 1)
		{
			return 0;
		}
		for (int i = 0; i < Screen.ItemCount; i++)
		{
			ItemRole role = Screen.GetItemAt(i).Role;
			if (role != ItemRole.GroupHeader && role != ItemRole.StaticText)
			{
				return i;
			}
		}
		return 0;
	}

	protected virtual void AddFields()
	{
		if (SCScreenRouter.IsOverlay(Target))
		{
			ButtonsLast();
		}
		foreach (SCField field in Fields)
		{
			AddField(field);
		}
		if (Fields.Count == 0)
		{
			Text("empty", "Nothing to change here");
		}
	}

	// Dialogs list their buttons first. What they ask comes before.
	private void ButtonsLast()
	{
		// The small cross says no more than the Cancel button.
		if (Fields.Exists(f => f.Kind == SCFieldKind.Button && f.Label != "Close" && IsCancel(f)))
		{
			Fields.RemoveAll(f => f.Kind == SCFieldKind.Button && f.Label == "Close" && string.IsNullOrEmpty(f.Own));
		}
		int first = Fields.FindIndex(f => f.Kind != SCFieldKind.Button);
		if (first <= 0)
		{
			return;
		}
		List<SCField> buttons = Fields.GetRange(0, first).FindAll(f => f.Kind == SCFieldKind.Button);
		buttons.Sort((a, b) => IsCancel(a).CompareTo(IsCancel(b)));
		Fields.RemoveAll(buttons.Contains);
		Fields.AddRange(buttons);
	}

	private static bool IsCancel(SCField field)
	{
		return field.Label.IndexOf("Cancel", StringComparison.OrdinalIgnoreCase) >= 0 || field.Label.IndexOf("Close", StringComparison.OrdinalIgnoreCase) >= 0;
	}

	protected void AddField(SCField field)
	{
		if (field.Kind == SCFieldKind.Heading)
		{
			Group(field.Label);
			return;
		}
		if (field.Kind == SCFieldKind.Section)
		{
			Group(field.Label);
			if (!GameRef.Bool(field.Comp, "value"))
			{
				Row(field.Key, "Open " + field.Label, ItemRole.Button, () => Tick(field));
			}
			return;
		}
		AccessibleItem item = null;
		string label = field.Label;
		switch (field.Kind)
		{
		case SCFieldKind.Text:
			item = Text(field.Key, label);
			break;
		case SCFieldKind.Button:
			item = Row(field.Key, label, ItemRole.Button, () => Press(field), () => Detail(field, null));
			break;
		case SCFieldKind.Tick:
			item = Row(field.Key, label, ItemRole.Toggle, () => Tick(field), () => Detail(field, null));
			item.ValueProvider = () => TickValue(field);
			break;
		case SCFieldKind.Switch:
			item = Row(field.Key, label, ItemRole.Toggle, () => Flip(field), () => Detail(field, null));
			item.ValueProvider = () => SwitchValue(field.Comp);
			break;
		case SCFieldKind.Edit:
			item = Row(field.Key, label, ItemRole.TextInput, () => Edit(field), () => Detail(field, EditHint(field)));
			item.ValueProvider = () => EditValue(field.Comp);
			break;
		case SCFieldKind.List when SCFormReader.Insertions(field.Comp):
			item = Row(field.Key, label, ItemRole.Button, () => Choose(label, () => ListChoices(field.Comp).ConvertAll(c => new Choice { Name = c.Name, Pick = c.Pick })), () => Detail(field, "Enter lists what can be put in. The game fills in the real name"));
			break;
		case SCFieldKind.List:
			item = Row(field.Key, label, ItemRole.Slider, () => Choose(label, () => ListChoices(field.Comp)), () => Detail(field, "Enter lists the choices"));
			item.ValueProvider = () => ListValue(field.Comp);
			item.OnLeft = () => Step(ListChoices(field.Comp), -1);
			item.OnRight = () => Step(ListChoices(field.Comp), 1);
			break;
		case SCFieldKind.OldList:
			item = Row(field.Key, label, ItemRole.Slider, () => Choose(label, () => OldListChoices(field.Comp)), () => Detail(field, "Enter lists the choices"));
			item.ValueProvider = () => GameRef.Clean(SCFormReader.Localise(GameRef.Get(field.Comp, "value") as string)) ?? "not set";
			item.OnLeft = () => Step(OldListChoices(field.Comp), -1);
			item.OnRight = () => Step(OldListChoices(field.Comp), 1);
			break;
		case SCFieldKind.Icons:
			item = Row(field.Key, label, ItemRole.Slider, () => Choose(label, () => IconChoices(field.At)), () => Detail(field, "Enter lists the pictures by name"));
			item.ValueProvider = () => IconValue(field.At);
			item.OnLeft = () => Step(IconChoices(field.At), -1);
			item.OnRight = () => Step(IconChoices(field.At), 1);
			break;
		}
		if (item != null && !Enabled(field))
		{
			item.IsDisabled = false;
			item.Label = label + ", not available now";
			item.OnActivate = () => Say(GameRef.Sentence(label + " is not available now", field.Tip ?? field.Row.Tip));
		}
	}

	private static string Detail(SCField field, string hint)
	{
		string tip = field.Tip ?? field.Row.Tip;
		return GameRef.Sentence((tip == field.Label) ? null : tip, hint);
	}

	private static bool Enabled(SCField field)
	{
		if (field.Comp == null)
		{
			return true;
		}
		if (field.Kind == SCFieldKind.List)
		{
			return !GameRef.Bool(field.Comp, "Locked");
		}
		if (field.Kind == SCFieldKind.Button)
		{
			return !(GameRef.Get(field.Comp, "isEnabled") is bool enabled) || enabled;
		}
		if (field.Kind == SCFieldKind.Tick)
		{
			Component button = field.Comp.GetComponent("UIButton");
			return button == null || !(GameRef.Get(button, "isEnabled") is bool usable) || usable;
		}
		return true;
	}

	protected virtual void Press(SCField field)
	{
		NguiClick.Click(field.Comp);
	}

	private void Tick(SCField field)
	{
		bool on = GameRef.Bool(field.Comp, "value");
		int group = GameRef.Int(field.Comp, "group");
		if (on && group != 0 && !GameRef.Bool(field.Comp, "optionCanBeNone"))
		{
			Say(field.Label + ", already chosen.");
			return;
		}
		ReflCache.Prop(field.Comp.GetType(), "value").SetValue(field.Comp, !on, null);
		Say(field.Label + ", " + TickValue(field) + ".");
	}

	private static string TickValue(SCField field)
	{
		bool on = GameRef.Bool(field.Comp, "value");
		if (GameRef.Int(field.Comp, "group") != 0)
		{
			return on ? "chosen" : "not chosen";
		}
		if (field.At.GetComponent("UIPlayTween") != null)
		{
			return on ? "open" : "closed";
		}
		return on ? "ticked" : "not ticked";
	}

	private void Flip(SCField field)
	{
		// Pressing the side that is off runs the game's own handlers.
		bool on = (bool)GameRef.Call(field.Comp, "GetState");
		GameRef.Call(field.Comp, "SetState", !on);
		Say(field.Label + ", " + SwitchValue(field.Comp) + ".");
	}

	private static string SwitchValue(object selector)
	{
		bool on = GameRef.TryCall(selector, "GetState") is bool state && state;
		Component side = GameRef.Get(selector, on ? "on" : "off") as Component;
		return ((side == null) ? null : SCFormReader.FirstLabel(side.transform)) ?? (on ? "on" : "off");
	}

	private static string EditValue(object input)
	{
		string text = GameRef.Clean(SCFormReader.Localise(GameRef.Get(input, "value") as string));
		if (string.IsNullOrEmpty(text))
		{
			// A number left alone is only drawn, not held.
			string drawn = GameRef.Clean(GameRef.Get(input, "label.text") as string);
			return (drawn != null && double.TryParse(drawn, out _)) ? drawn : "empty";
		}
		return text.StartsWith(".") ? "0" + text : text;
	}

	private static string EditHint(SCField field)
	{
		int limit = GameRef.Int(field.Comp, "characterLimit");
		int length = (GameRef.Get(field.Comp, "value") as string ?? "").Length;
		return GameRef.Sentence((limit > 0) ? length + " of " + limit + " characters" : null, "Enter starts typing, Enter again finishes");
	}

	private void Edit(SCField field)
	{
		string value = GameRef.Get(field.Comp, "value") as string;
		(ReflCache.Prop(field.Comp.GetType(), "isSelected") ?? ReflCache.Prop(field.Comp.GetType(), "selected")).SetValue(field.Comp, true, null);
		Say("Typing " + field.Label + ". " + (string.IsNullOrEmpty(value) ? "Empty now" : "Now " + value) + ". Enter finishes.");
	}

	protected static string ListValue(object list)
	{
		return GameRef.Clean(SCFormReader.Localise(GameRef.Get(list, "titleLabel.text") as string ?? GameRef.Get(list, "titleLabelTranslate.label.text") as string ?? GameRef.Get(list, "thisCurrent.elementText") as string)) ?? "not set";
	}

	protected static List<Choice> ListChoices(object list)
	{
		// Some lists are only filled in as they open.
		object opening = GameRef.Get(list, "onShow");
		if (opening != null)
		{
			GameRef.TryCall(opening, "Invoke", list);
		}
		List<KeyValuePair<Transform, object>> drawn = new List<KeyValuePair<Transform, object>>();
		List<Choice> choices = new List<Choice>();
		object current = GameRef.Get(list, "thisCurrent");
		if (GameRef.Get(list, "elements") is IEnumerable elements)
		{
			foreach (object element in elements)
			{
				string text = GameRef.Get(element, "elementText") as string;
				string name = GameRef.Bool(list, "autoTranslate") ? Loc.Resolve(text) : null;
				object target = element;
				choices.Add(new Choice
				{
					Name = GameRef.Clean(SCFormReader.Localise(string.IsNullOrEmpty(name) ? text : name)) ?? "blank",
					Current = ReferenceEquals(element, current),
					Taken = GameRef.Get(element, "IsActive") is bool active && !active,
					Pick = () => GameRef.Call(list, "OnSelectElement", target)
				});
			}
		}
		return choices;
	}

	private static List<Choice> OldListChoices(object list)
	{
		List<Choice> choices = new List<Choice>();
		string current = GameRef.Get(list, "value") as string;
		foreach (object item in (GameRef.Get(list, "items") as IEnumerable) ?? new object[0])
		{
			string text = item as string;
			choices.Add(new Choice
			{
				Name = GameRef.Clean(SCFormReader.Localise(text)) ?? "blank",
				Current = text == current,
				Pick = () => ReflCache.Prop(list.GetType(), "value").SetValue(list, text, null)
			});
		}
		return choices;
	}

	private static List<Choice> IconChoices(Transform grid)
	{
		List<Choice> choices = new List<Choice>();
		foreach (Transform icon in SCFormReader.Drawn(grid))
		{
			Component toggle = icon.GetComponent("UIToggle");
			if (toggle == null)
			{
				continue;
			}
			choices.Add(new Choice
			{
				Name = IconName(icon) ?? "Picture " + (choices.Count + 1),
				Current = GameRef.Bool(toggle, "value"),
				Pick = () => ReflCache.Prop(toggle.GetType(), "value").SetValue(toggle, true, null)
			});
		}
		return choices;
	}

	private static string IconName(Transform icon)
	{
		if (icon.GetComponent("HexBackgroundHelper") != null)
		{
			return SCFormReader.Humanise(icon.name);
		}
		foreach (string type in new string[2] { "UISprite", "UITexture" })
		{
			for (int i = -1; i < icon.childCount; i++)
			{
				Component picture = ((i < 0) ? icon : icon.GetChild(i)).GetComponent(type);
				string name = (GameRef.Get(picture, "spriteName") as string) ?? (GameRef.Get(picture, "mainTexture") as Texture)?.name;
				string lower = name?.ToLowerInvariant() ?? "";
				if (name != null && !lower.Contains("background") && !lower.Contains("frame") && !lower.Contains("highlight") && !lower.Contains("select"))
				{
					return SCFormReader.Humanise(System.Text.RegularExpressions.Regex.Replace(name, "^(?:popup|icon|tech|scenario|ui)_", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase));
				}
			}
		}
		return null;
	}

	private static string IconValue(Transform grid)
	{
		List<Choice> icons = IconChoices(grid);
		int at = icons.FindIndex(c => c.Current);
		return (at < 0) ? "none, " + icons.Count + " to choose from" : icons[at].Name + ", " + (at + 1) + " of " + icons.Count;
	}

	private static void Step(List<Choice> choices, int by)
	{
		int at = choices.FindIndex(c => c.Current);
		for (int i = at + by; i >= 0 && i < choices.Count; i += by)
		{
			if (!choices[i].Taken)
			{
				choices[i].Pick();
				return;
			}
		}
		if (at < 0 && by < 0 && choices.Count > 0)
		{
			choices[0].Pick();
		}
	}

	protected void Choose(string label, Func<List<Choice>> choices)
	{
		StartChoosing(label, choices);
	}

	protected void Choose(string label, List<KeyValuePair<string, Action>> options, int current = -1, bool echo = true)
	{
		List<Choice> choices = new List<Choice>();
		foreach (KeyValuePair<string, Action> option in options)
		{
			choices.Add(new Choice { Name = option.Key, Pick = option.Value, Current = choices.Count == current });
		}
		StartChoosing(label, () => choices);
		_echo = echo;
	}

	private void StartChoosing(string label, Func<List<Choice>> choices)
	{
		_returnTo = Choosing ? _returnTo : CurrentKey;
		_echo = true;
		_choosing = label;
		_choices = choices;
		Rebuild();
		List<Choice> now = choices();
		int at = Math.Max(0, now.FindIndex(c => c.Current));
		Screen.TryFocusIndex(at);
		Say(label + ". " + GameRef.Count(now.Count, "choice") + ". " + (Screen.Current?.ToSpeech() ?? "Nothing to choose") + ". Enter chooses, Backspace keeps what was set.");
	}

	private void AddChoices()
	{
		int i = 0;
		foreach (Choice choice in _choices())
		{
			Choice picked = choice;
			AccessibleItem item = Row("choice " + i++, choice.Name + (choice.Taken ? ", not available" : ""), ItemRole.ListItem, delegate
			{
				if (picked.Taken)
				{
					Say(picked.Name + " is not available here, or already used.");
					return;
				}
				string label = _choosing;
				bool echo = _echo;
				Func<List<Choice>> asked = _choices;
				picked.Pick();
				if (_choices != asked)
				{
					return;
				}
				EndChoosing();
				if (echo)
				{
					Say(label + ", " + picked.Name + ".");
				}
			}, () => picked.Detail);
			item.IsSelected = choice.Current;
		}
	}

	private void StopChoosing()
	{
		EndChoosing();
		Say(Screen?.Current?.ToSpeech());
	}

	private void EndChoosing()
	{
		_choices = null;
		_choosing = null;
		if (Screen != null)
		{
			Rebuild();
			FocusKey(_returnTo);
		}
	}

	protected override void OnRowsChanged()
	{
		string key = CurrentKey;
		if (key != null && !Choosing)
		{
			Remember(key);
		}
	}

	// A dialog left by one of its buttons starts afresh.
	private void Remember(string key)
	{
		if (key == "ok" || key == "cancel" || (key.StartsWith("Button ") && SCScreenRouter.IsOverlay(Target)))
		{
			s_places.Remove(_type);
		}
		else
		{
			s_places[_type] = key;
		}
	}

	public override void Unbind()
	{
		if (!Choosing && CurrentKey != null)
		{
			Remember(CurrentKey);
		}
		base.Unbind();
	}
}
