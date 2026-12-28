using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using PlagueIncAccess.Plugin.Binders;
using UnityEngine;

namespace PlagueIncAccess.ScenarioCreator;

public enum SCFieldKind
{
	Heading,
	Section,
	Text,
	Button,
	Tick,
	Switch,
	Edit,
	List,
	OldList,
	Icons
}

// One thing on a Scenario Creator panel, with the row it sits in.
public sealed class SCField
{
	public SCFieldKind Kind;

	public Component Comp;

	public Transform At;

	public SCRow Row;

	public string Own;

	public string Tip;

	public string Label;

	public string Key => Kind + " " + ((Comp != null) ? Comp.GetInstanceID() : At.GetInstanceID());
}

public sealed class SCRow
{
	public Transform Root;

	public SCRow Parent;

	public string Tip;

	public int Controls;

	public readonly List<KeyValuePair<Transform, string>> Labels = new List<KeyValuePair<Transform, string>>();
}

// Every Creator panel is rows in tables: a name, a help button and a control. This reads them in the
// order they are drawn, whatever the panel, and leaves out the scroll bars and hidden drop-downs.
public static class SCFormReader
{
	private static readonly HashSet<string> Skipped = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"Scroll Bar", "ScrollBar", "ListScrollbar", "Scroller", "Scroller_Bottom", "Toggle_Minimize", "Max_Char_Indicator", "Header", "TitleHeader", "SubHeader", "FakeScrollbar", "Text_Selected_Title", "Plus", "Text_Plus", "Measurer"
	};

	private static readonly Regex s_picture = new Regex("Icon|Picture|Overlay|Numeral|Colou?r", RegexOptions.IgnoreCase);

	private static readonly Regex s_tag = new Regex(@"^(?:UI|FE|Help|IG|SC)_\w+$");

	private static readonly Dictionary<Type, HashSet<string>> s_names = new Dictionary<Type, HashSet<string>>();

	public static List<SCField> Read(Transform root, ICollection<Transform> leaveOut = null)
	{
		if (root == null)
		{
			return new List<SCField>();
		}
		List<SCField> fields = new List<SCField>();
		HashSet<Transform> skip = (leaveOut == null) ? new HashSet<Transform>() : new HashSet<Transform>(leaveOut);
		Walk(root, new SCRow { Root = root }, fields, skip);
		HashSet<Transform> used = new HashSet<Transform>();
		SCField last = null;
		string above = null;
		string pictured = null;
		foreach (SCField field in fields)
		{
			if (field.Kind != SCFieldKind.Text)
			{
				Name(field, used);
				// A grid of pictures belongs to its own row or the one above it.
				if (field.Kind == SCFieldKind.Icons)
				{
					string title = RowTitle(field.Row, used) ?? ((above != null && s_picture.IsMatch(above)) ? above : null) ?? pictured ?? above ?? "Picture";
					field.Label = title + ", picture";
					field.Tip = field.Tip ?? field.Row.Tip ?? last?.Row.Tip;
				}
				else
				{
					above = RowTitle(field.Row, used) ?? field.Label;
					pictured = s_picture.IsMatch(above) ? above : pictured;
				}
				last = field;
			}
			else if (field.Own.Length <= 45)
			{
				above = field.Own;
				last = field;
			}
		}
		for (int i = fields.Count - 1; i >= 0; i--)
		{
			SCField field = fields[i];
			if (field.Kind == SCFieldKind.Text && (used.Contains(field.At) || field.Own.Length < 2 || Regex.IsMatch(field.Own, @"^[\d\s/:.,+-]+$")))
			{
				fields.RemoveAt(i);
			}
			else if (field.Kind == SCFieldKind.Text)
			{
				field.Label = field.Own;
				if (field.Row.Controls == 0 && field.Own.Length <= 60 && ((field.Row.Labels.Count == 1 && IsHeadingRow(field.Row.Root)) || field.At.name.StartsWith("Title_")))
				{
					field.Kind = SCFieldKind.Heading;
				}
			}
		}
		foreach (SCField field in fields)
		{
			field.Label = field.Label.Replace(":,", ",").TrimEnd(':', ' ');
		}
		TellApart(fields);
		return fields;
	}

	private static bool IsHeadingRow(Transform row)
	{
		return row.name.IndexOf("Header", StringComparison.OrdinalIgnoreCase) >= 0 || row.Find("Div_Top") != null || row.Find("Dec") != null;
	}

	private static void Walk(Transform t, SCRow row, List<SCField> fields, HashSet<Transform> skip)
	{
		if (t == null || (!t.gameObject.activeSelf && t != row.Root) || skip.Contains(t) || Skipped.Contains(t.name) || t.name.EndsWith("Name_Header"))
		{
			return;
		}
		MonoBehaviour[] parts = t.GetComponents<MonoBehaviour>();
		MonoBehaviour toggle = null;
		MonoBehaviour button = null;
		MonoBehaviour tip = null;
		MonoBehaviour label = null;
		MonoBehaviour table = null;
		bool click = false;
		foreach (MonoBehaviour part in parts)
		{
			if (part == null)
			{
				continue;
			}
			HashSet<string> names = NamesOf(part.GetType());
			if (names.Contains("UIInput"))
			{
				Add(fields, row, SCFieldKind.Edit, part, t);
				return;
			}
			if (names.Contains("UIPopupList"))
			{
				Add(fields, row, SCFieldKind.OldList, part, t);
				return;
			}
			if (names.Contains("UIDropdownPopupList"))
			{
				row = Own(row, t);
				Add(fields, row, SCFieldKind.List, part, t);
				Leave(skip, part, "dropdownContainer", "toggleButton", "titleLabel");
			}
			else if (names.Contains("ToggleSelector"))
			{
				row = Own(row, t);
				Add(fields, row, SCFieldKind.Switch, part, t);
				Leave(skip, part, "on", "off");
			}
			else if (names.Contains("EventCatagoryHelper"))
			{
				row = Own(row, t);
				row.Tip = GameRef.Clean(Loc.Resolve("UI_Event_Category_" + GameRef.Get(part, "Catagory") + "_Desc"));
			}
			else if (names.Contains("EventDefaultsOverlay"))
			{
				// These only show what the mouse is over.
				Leave(skip, part, "nameTranslation", "descriptionTranslation");
			}
			else if (names.Contains("VariableSetter"))
			{
				row = Own(row, t);
			}
			else if (names.Contains("UIToggle"))
			{
				toggle = part;
			}
			else if (names.Contains("UIButton") || names.Contains("UIImageButton"))
			{
				button = button ?? part;
			}
			else if (names.Contains("TooltipObject"))
			{
				tip = part;
			}
			else if (names.Contains("UILabel"))
			{
				label = part;
			}
			else if (names.Contains("UITable") || names.Contains("UIGrid"))
			{
				table = part;
			}
			else if (names.Contains("ButtonSelectOverlay") || names.Contains("ButtonSelectScreen"))
			{
				click = true;
			}
		}
		if (tip != null && t.name.IndexOf("Help", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			string text = TipOf(tip);
			if (!string.IsNullOrEmpty(text))
			{
				row.Tip = (row.Tip == null || row.Tip == text) ? text : row.Tip + " " + text;
			}
			return;
		}
		// Some buttons are toggles only for their highlight.
		if (toggle != null && button != null && Count(button, "onClick") > 0 && Count(toggle, "onChange") == 0 && t.GetComponent("UIToggledObjects") == null)
		{
			toggle = null;
		}
		if (toggle != null && t.name.IndexOf("Header", StringComparison.OrdinalIgnoreCase) >= 0 && button == null)
		{
			Add(fields, row, SCFieldKind.Section, toggle, t, FirstLabel(t));
			return;
		}
		if (toggle != null && IsExpander(t))
		{
			return;
		}
		if (toggle != null)
		{
			Add(fields, row, SCFieldKind.Tick, toggle, t, FirstLabel(t), (tip == null) ? null : TipOf(tip));
			return;
		}
		if (button != null && (click || HasAction(button)))
		{
			Add(fields, row, SCFieldKind.Button, button, t, FirstLabel(t) ?? FirstLabel(t, hidden: true), (tip == null) ? null : TipOf(tip));
			return;
		}
		if (label != null)
		{
			string text = GameRef.Clean(Localise(GameRef.Get(label, "text") as string));
			if (!string.IsNullOrEmpty(text) && text.Trim(' ', ':').Length > 0)
			{
				row.Labels.Add(new KeyValuePair<Transform, string>(t, text));
				fields.Add(new SCField { Kind = SCFieldKind.Text, Comp = label, At = t, Row = row, Own = text });
			}
		}
		if (table != null)
		{
			List<Transform> children = Drawn(t);
			if (IsIconGrid(children))
			{
				Add(fields, row, SCFieldKind.Icons, table, t);
				return;
			}
			foreach (Transform child in children)
			{
				Walk(child, new SCRow { Root = child, Parent = row }, fields, skip);
			}
			return;
		}
		for (int i = 0; i < t.childCount; i++)
		{
			Walk(t.GetChild(i), row, fields, skip);
		}
	}

	// Opens a grid that is read whether it is open or not.
	private static bool IsExpander(Transform t)
	{
		Component tween = t.GetComponent("UIPlayTween");
		return tween != null && (!(GameRef.Get(tween, "tweenTarget") is GameObject target) || target == null || target.activeInHierarchy);
	}

	private static SCRow Own(SCRow row, Transform t)
	{
		return (row.Root == t || row.Controls == 0 && t.IsChildOf(row.Root) && row.Parent != null) ? row : new SCRow { Root = t, Parent = row };
	}

	private static void Add(List<SCField> fields, SCRow row, SCFieldKind kind, Component comp, Transform t, string own = null, string tip = null)
	{
		row.Controls++;
		fields.Add(new SCField { Kind = kind, Comp = comp, At = t, Row = row, Own = own, Tip = tip });
	}

	private static void Leave(HashSet<Transform> skip, object owner, params string[] members)
	{
		foreach (string member in members)
		{
			object value = GameRef.Get(owner, member);
			Transform t = (value as GameObject)?.transform ?? ((value is Component component && component != null) ? component.transform : null);
			if (t != null)
			{
				skip.Add(t);
			}
		}
	}

	// Children of a table from top to bottom and left to right, as the game laid them out.
	public static List<Transform> Drawn(Transform t)
	{
		List<Transform> list = new List<Transform>();
		for (int i = 0; i < t.childCount; i++)
		{
			Transform child = t.GetChild(i);
			if (child.gameObject.activeSelf)
			{
				list.Add(child);
			}
		}
		Dictionary<Transform, int> original = new Dictionary<Transform, int>();
		for (int i = 0; i < list.Count; i++)
		{
			original[list[i]] = i;
		}
		list.Sort(delegate(Transform a, Transform b)
		{
			int byRow = Mathf.RoundToInt(b.localPosition.y).CompareTo(Mathf.RoundToInt(a.localPosition.y));
			if (byRow != 0)
			{
				return byRow;
			}
			int byColumn = Mathf.RoundToInt(a.localPosition.x).CompareTo(Mathf.RoundToInt(b.localPosition.x));
			return (byColumn != 0) ? byColumn : original[a].CompareTo(original[b]);
		});
		return list;
	}

	private static bool IsIconGrid(List<Transform> children)
	{
		if (children.Count < 3)
		{
			return false;
		}
		foreach (Transform child in children)
		{
			if (child.GetComponent("UIToggle") == null || FirstLabel(child) != null || child.GetComponent("TooltipObject") != null)
			{
				return false;
			}
		}
		return true;
	}

	// The control's own words if it has any, else the nearest free label in its row, else the row above.
	private static void Name(SCField field, HashSet<Transform> used)
	{
		string title = RowTitle(field.Row, used);
		if (!string.IsNullOrEmpty(field.Own))
		{
			bool part = field.Kind == SCFieldKind.Button && title != null && field.Row.Labels.Count > 0 && title.IndexOf(field.Own, StringComparison.OrdinalIgnoreCase) < 0 && field.Own.IndexOf(title, StringComparison.OrdinalIgnoreCase) < 0;
			field.Label = part ? title + ", " + field.Own : field.Own;
			return;
		}
		if (title != null && field.Kind == SCFieldKind.Button && System.Text.RegularExpressions.Regex.IsMatch(field.At.name, "Remove|Reset|Clear|Delete", RegexOptions.IgnoreCase))
		{
			field.Label = (field.At.name.IndexOf("Delete", StringComparison.OrdinalIgnoreCase) >= 0 ? "Remove " : "Clear ") + title;
			return;
		}
		if (title != null && field.Kind == SCFieldKind.List && field.Row.Controls > 1 && Insertions(field.Comp))
		{
			field.Label = "Insert a name into " + title;
			return;
		}
		if (field.Kind == SCFieldKind.Button && Regex.IsMatch(field.At.name, "Cancel|Close|Exit", RegexOptions.IgnoreCase))
		{
			field.Label = "Close";
			return;
		}
		if (field.Kind == SCFieldKind.Button && field.At.name.IndexOf("Refresh", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			field.Label = "Refresh the list";
			return;
		}
		string near = null;
		SCRow around = (field.Row.Labels.Count == 0 && title == null && field.Row.Parent != null) ? field.Row.Parent : field.Row;
		int climbed = 0;
		for (Transform t = field.At; t != null && near == null; t = t.parent)
		{
			foreach (KeyValuePair<Transform, string> label in around.Labels)
			{
				if (label.Key != field.At && label.Key.IsChildOf(t) && !IsCounter(label.Value) && label.Key.name.IndexOf("Header", StringComparison.OrdinalIgnoreCase) < 0)
				{
					near = label.Value;
					used.Add(label.Key);
					break;
				}
			}
			Transform header = t.Find("Header");
			if (near == null && t != field.At && header != null)
			{
				near = GameRef.Clean(Localise(FirstLabel(header)));
			}
			if (t == around.Root || (around != field.Row && ++climbed > 2))
			{
				break;
			}
		}
		if (near == null && !string.IsNullOrEmpty(field.Tip) && field.Tip.Length <= 80)
		{
			near = field.Tip;
		}
		if (near == null)
		{
			near = title ?? Humanise(field.At.name);
		}
		field.Label = (title != null && near != title && field.Kind != SCFieldKind.Button) ? title + ", " + near : near;
	}

	// Lists of %C and the like, which add to the text beside them.
	public static bool Insertions(object list)
	{
		if (((Component)list).name.EndsWith("Tags"))
		{
			return true;
		}
		if (GameRef.Get(list, "elements") is IList elements && elements.Count > 0)
		{
			return (GameRef.Get(elements[0], "Value") as string ?? "").StartsWith("%");
		}
		return false;
	}

	private static bool IsCounter(string text)
	{
		return Regex.IsMatch(text, @"^[\d\s/:.,+-]*$");
	}

	private static string RowTitle(SCRow row, HashSet<Transform> used)
	{
		for (SCRow r = row; r != null && r.Root != null; r = r.Parent)
		{
			if (r.Parent == null)
			{
				return null;
			}
			foreach (KeyValuePair<Transform, string> label in r.Labels)
			{
				if (!IsCounter(label.Value) && label.Value.Length <= 45)
				{
					used.Add(label.Key);
					return label.Value;
				}
			}
			if (r != row && r.Controls > 0)
			{
				return null;
			}
		}
		return null;
	}

	// "Clear" twice on a panel says nothing, so such a button carries its row's name.
	private static void TellApart(List<SCField> fields)
	{
		Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		foreach (SCField field in fields)
		{
			if (field.Kind > SCFieldKind.Text)
			{
				counts.TryGetValue(field.Label, out int n);
				counts[field.Label] = n + 1;
			}
		}
		HashSet<Transform> scrap = new HashSet<Transform>();
		foreach (SCField field in fields)
		{
			if (field.Kind > SCFieldKind.Text && counts[field.Label] > 1)
			{
				string title = RowTitle(field.Row, scrap) ?? ((field.Row.Parent != null) ? RowTitle(field.Row.Parent, scrap) : null);
				if (!string.IsNullOrEmpty(title) && title != field.Label && !field.Label.StartsWith(title))
				{
					field.Label = title + ", " + field.Label;
				}
			}
		}
	}

	public static string FirstLabel(Transform t, bool hidden = false)
	{
		if (t == null || (!hidden && !t.gameObject.activeSelf))
		{
			return null;
		}
		Component label = t.GetComponent("UILabel");
		if (label != null)
		{
			string text = GameRef.Clean(Localise(GameRef.Get(label, "text") as string));
			if (!string.IsNullOrEmpty(text) && text.Length > 1 && !(hidden && IsCounter(text)))
			{
				return text;
			}
		}
		for (int i = 0; i < t.childCount; i++)
		{
			string text = FirstLabel(t.GetChild(i), hidden);
			if (text != null)
			{
				return text;
			}
		}
		return null;
	}

	public static string TipOf(object tooltip)
	{
		string text = GameRef.Clean(GameRef.TryCall(tooltip, "GetText") as string);
		return (text == null) ? null : Regex.Replace(text, @"\[\s*([^\[\]<]*?)\s*<->\s*([^\[\]]*?)\s*\]", "From $1 to $2");
	}

	public static string Localise(string text)
	{
		text = text?.Trim();
		if (string.IsNullOrEmpty(text) || !s_tag.IsMatch(text))
		{
			return text;
		}
		string found = Loc.Resolve(text);
		return (string.IsNullOrEmpty(found) || found == text) ? Humanise(text.Substring(text.IndexOf('_') + 1)) : found;
	}

	private static int Count(object owner, string list)
	{
		return (GameRef.Get(owner, list) as IList)?.Count ?? 0;
	}

	private static bool HasAction(MonoBehaviour button)
	{
		if (Count(button, "onClick") > 0)
		{
			return true;
		}
		foreach (MonoBehaviour part in button.GetComponents<MonoBehaviour>())
		{
			if (part == null)
			{
				continue;
			}
			HashSet<string> names = NamesOf(part.GetType());
			if (names.Contains("UIButtonMessage") || names.Contains("UIDropdownPopupElement") || names.Contains("TabItem") || names.Contains("ScenarioButton") || names.Contains("RouteHelper"))
			{
				return true;
			}
		}
		return false;
	}

	// A component answers for the game classes it is built on.
	public static HashSet<string> NamesOf(Type type)
	{
		if (!s_names.TryGetValue(type, out HashSet<string> names))
		{
			names = new HashSet<string>(StringComparer.Ordinal);
			for (Type t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
			{
				names.Add(t.Name);
			}
			s_names[type] = names;
		}
		return names;
	}

	public static string Humanise(string raw)
	{
		string text = Regex.Replace(raw ?? "", @"^\d+[A-Za-z]{0,2}_|\(Clone\)", "").Replace('_', ' ').Replace('-', ' ').Trim();
		StringBuilder all = new StringBuilder();
		for (int i = 0; i < text.Length; i++)
		{
			char c = text[i];
			bool starts = i > 0 && char.IsUpper(c) && char.IsLower(text[i - 1]);
			all.Append(starts ? " " : "").Append((i == 0) ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c));
		}
		return all.ToString();
	}
}
