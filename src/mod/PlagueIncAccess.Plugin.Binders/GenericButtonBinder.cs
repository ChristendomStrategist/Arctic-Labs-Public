using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Accessibility;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class GenericButtonBinder : IOverlayBinder, IScreenBinder
{
	private sealed class Widget
	{
		public Transform T;

		public Component Toggle;

		public Component Button;

		public Component Input;

		public int Group;

		public string Label;
	}

	private readonly string _typeName;

	private readonly string _displayName;

	private readonly bool _asOverlay;

	private AccessibleScreen _screen;

	private AccessibilityCore _core;

	private MonoBehaviour _gameScreen;

	private bool _pushed;

	private readonly Dictionary<object, string> _fieldNames = new Dictionary<object, string>();

	private readonly Dictionary<AccessibleItem, string> _itemFieldNames = new Dictionary<AccessibleItem, string>();

	private const int MaxLabelChars = 60;

	private static readonly HashSet<string> ValueWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"on", "off", "yes", "no", "true", "false", "enable", "enabled", "disable", "disabled",
		"none", "auto", "default", "-", "...", "n/a"
	};

	private static readonly Regex s_tagShape = new Regex("^[A-Za-z][A-Za-z0-9]*(?:_[A-Za-z0-9]+)+$");

	// How the game's programmers mark a field's kind: mainChatBtn, muteChatTgl, exitButton.
	private static readonly Regex s_widgetSuffix = new Regex("(?<=[a-z0-9])(Btn|Button|Tgl|Toggle|Ipt|Input|Lbl|Label)$");

	private static readonly string[] ScrollChromeNames = new string[6] { "Scrollbar", "Foreground", "Background", "Thumb", "Slider", "Track" };

	public string TargetTypeName => _typeName;

	public bool BindsAsOverlay
	{
		get
		{
			if (_asOverlay)
			{
				return AccessibilityMgr.OverlayStackEnabled;
			}
			return false;
		}
	}

	public int ItemCount
	{
		get
		{
			if (_screen == null)
			{
				return 0;
			}
			return _screen.ItemCount;
		}
	}

	public GenericButtonBinder(string typeName, string displayName, bool asOverlay = false)
	{
		_typeName = typeName;
		_displayName = displayName;
		_asOverlay = asOverlay;
	}

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_gameScreen = gameScreen;
		_screen = new AccessibleScreen(_displayName, core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		Collect(gameScreen);
		_pushed = BindsAsOverlay;
		if (_pushed)
		{
			core.PushOverlayScreen(_screen);
		}
		else
		{
			core.SetActiveScreen(_screen);
		}
	}

	public void Refresh()
	{
		if (_screen != null && !(_gameScreen == null))
		{
			string text = _screen.Current?.Label;
			_screen.ClearItems();
			Collect(_gameScreen);
			if (!string.IsNullOrEmpty(text))
			{
				_screen.TryFocusLabel(text);
			}
		}
	}

	private void MapFieldNames(MonoBehaviour gameScreen)
	{
		_fieldNames.Clear();
		try
		{
			FieldInfo[] fields = gameScreen.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (FieldInfo fieldInfo in fields)
			{
				if (fieldInfo.FieldType == null)
				{
					continue;
				}
				object value = fieldInfo.GetValue(gameScreen);
				if (value == null)
				{
					continue;
				}
				if (IsWidgetType(fieldInfo.FieldType.Name))
				{
					_fieldNames[value] = fieldInfo.Name;
				}
				else
				{
					if (!fieldInfo.FieldType.IsArray || !IsWidgetType(fieldInfo.FieldType.GetElementType()?.Name) || !(value is Array array))
					{
						continue;
					}
					int num = 0;
					foreach (object item in array)
					{
						if (item != null)
						{
							Dictionary<object, string> fieldNames = _fieldNames;
							string value2;
							if (array.Length <= 1)
							{
								value2 = fieldInfo.Name;
							}
							else
							{
								string name = fieldInfo.Name;
								int num2 = ++num;
								value2 = name + " " + num2;
							}
							fieldNames[item] = value2;
						}
					}
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static bool IsWidgetType(string name)
	{
		if (name != "UIButton" && name != "UIImageButton" && name != "UIToggle")
		{
			return name == "UIInput";
		}
		return true;
	}

	private string FieldNameFor(object component)
	{
		if (component != null && _fieldNames.TryGetValue(component, out var value))
		{
			return HumanizeFieldName(value);
		}
		return null;
	}

	private void Collect(MonoBehaviour gameScreen)
	{
		MapFieldNames(gameScreen);
		_itemFieldNames.Clear();
		HashSet<object> hashSet = new HashSet<object>();
		FieldInfo[] fields = gameScreen.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		foreach (FieldInfo fieldInfo in fields)
		{
			if (fieldInfo.FieldType == null)
			{
				continue;
			}
			string name = fieldInfo.FieldType.Name;
			bool flag = name == "UIToggle";
			if (!(!(name != "UIButton") || !(name != "UIImageButton") || flag))
			{
				continue;
			}
			object value = fieldInfo.GetValue(gameScreen);
			if (value != null)
			{
				hashSet.Add(value);
				string text = null;
				Component component = (Component)((value is Component) ? value : null);
				// A field can hold a button the screen has hidden, or the arrows of a scroll bar.
				if (component == null || !IsShownUnder(component.transform, gameScreen.transform) || IsScrollButton(fieldInfo.Name, component.gameObject))
				{
					continue;
				}
				if (component != null)
				{
					text = ExtractLabelText(component.transform);
				}
				string label = (string.IsNullOrEmpty(text) ? HumanizeFieldName(fieldInfo.Name) : text.Trim());
				SplitLongLabel(ref label, out var description);
				if (component != null)
				{
					label = QualifyLabel(component.transform, label);
				}
				if (flag)
				{
					AddToggle(label, value, description);
				}
				else
				{
					AddButton(label, value, description);
				}
			}
		}
		CollectButtonsBeneath(gameScreen.transform, hashSet);
		DisambiguateLabels();
		if (_screen.ItemCount == 0)
		{
			_screen.AddItem(new AccessibleItem(_displayName, ItemRole.StaticText));
		}
	}

	public void Unbind()
	{
		if (_pushed && _screen != null)
		{
			try
			{
				_core?.PopOverlayScreen(_screen);
			}
			catch
			{
			}
		}
		_pushed = false;
		_screen = null;
		_gameScreen = null;
		_core = null;
	}

	private void CollectButtonsBeneath(Transform root, HashSet<object> seen)
	{
		List<Widget> list = new List<Widget>();
		Gather(root, seen, list);
		Emit(list);
	}

	private void Gather(Transform t, HashSet<object> seen, List<Widget> outp)
	{
		if (t == null || !t.gameObject.activeSelf)
		{
			return;
		}
		Component component = t.GetComponent("UIToggle");
		if (component != null && !HasDelegates(component, "onChange") && RespondsToClick(t))
		{
			component = null;
		}
		Component[] components;
		if (component != null && !seen.Contains(component))
		{
			seen.Add(component);
			components = t.GetComponents<Component>();
			foreach (Component component2 in components)
			{
				if (component2 != null)
				{
					string name = component2.GetType().Name;
					if (name == "UIButton" || name == "UIImageButton")
					{
						seen.Add(component2);
					}
				}
			}
			outp.Add(new Widget
			{
				T = t,
				Toggle = component,
				Group = ReadGroup(component),
				Label = ExtractLabelText(t)
			});
		}
		Component component3 = t.GetComponent("UIPopupList");
		if (component3 != null && !seen.Contains(component3))
		{
			seen.Add(component3);
			components = t.GetComponents<Component>();
			foreach (Component component4 in components)
			{
				if (component4 != null)
				{
					string name2 = component4.GetType().Name;
					if (name2 == "UIButton" || name2 == "UIImageButton")
					{
						seen.Add(component4);
					}
				}
			}
			AddPopup(NearbyLabelFor(t) ?? "Dropdown", component3);
		}
		Component component5 = t.GetComponent("UIInput");
		if (component5 != null && !seen.Contains(component5))
		{
			seen.Add(component5);
			components = t.GetComponents<Component>();
			foreach (Component component6 in components)
			{
				if (component6 != null)
				{
					string name3 = component6.GetType().Name;
					if (name3 == "UIButton" || name3 == "UIImageButton")
					{
						seen.Add(component6);
					}
				}
			}
			outp.Add(new Widget
			{
				T = t,
				Input = component5,
				Label = NearbyLabelFor(t)
			});
		}
		components = t.GetComponents<Component>();
		foreach (Component component7 in components)
		{
			if (!(component7 == null))
			{
				string name4 = component7.GetType().Name;
				if ((name4 == "UIButton" || name4 == "UIImageButton") && !seen.Contains(component7) && !IsScrollButton(null, t.gameObject))
				{
					seen.Add(component7);
					outp.Add(new Widget
					{
						T = t,
						Button = component7,
						Label = ExtractLabelText(t)
					});
				}
			}
		}
		for (int j = 0; j < t.childCount; j++)
		{
			Gather(t.GetChild(j), seen, outp);
		}
	}

	private void Emit(List<Widget> widgets)
	{
		HashSet<int> hashSet = new HashSet<int>();
		foreach (Widget w in widgets)
		{
			if (w.Toggle != null && w.Group != 0)
			{
				if (hashSet.Contains(w.Group))
				{
					continue;
				}
				hashSet.Add(w.Group);
				List<Widget> list = widgets.FindAll((Widget x) => x.Toggle != null && x.Group == w.Group);
				if (list.Count > 1)
				{
					AddRadioGroup(list);
					continue;
				}
			}
			object component = w.Input ?? w.Toggle ?? w.Button;
			string text = FieldNameFor(component);
			if (string.IsNullOrEmpty(w.Label))
			{
				if (string.IsNullOrEmpty(text))
				{
					if (w.Button != null && !IsScrollChrome(w.Button.gameObject))
					{
						PIALog.Info("GenericButtonBinder: skipping unlabelled button '" + w.Button.gameObject.name + "' on " + _displayName);
					}
					continue;
				}
				w.Label = text;
			}
			string label = Localise(w.Label);
			SplitLongLabel(ref label, out var description);
			label = ((string.IsNullOrEmpty(text) || (!ValueWords.Contains(label.Trim()) && (!(w.Input != null) || !IsValueOf(w.Input, label)))) ? QualifyLabel(w.T, label) : text);
			if (w.Input != null)
			{
				AddInput(label, w.Input, description);
			}
			else if (w.Toggle != null)
			{
				AddToggle(label, w.Toggle, description);
			}
			else
			{
				AddButton(label, w.Button, description);
			}
			RememberFieldName(text);
		}
	}

	private void RememberFieldName(string fieldName)
	{
		if (!string.IsNullOrEmpty(fieldName) && _screen.ItemCount > 0)
		{
			AccessibleItem itemAt = _screen.GetItemAt(_screen.ItemCount - 1);
			if (itemAt != null)
			{
				_itemFieldNames[itemAt] = fieldName;
			}
		}
	}

	private void AddRadioGroup(List<Widget> members)
	{
		string text = null;
		foreach (Widget member in members)
		{
			text = DescribingAncestorLabel(member.T);
			if (!string.IsNullOrEmpty(text))
			{
				break;
			}
		}
		if (string.IsNullOrEmpty(text))
		{
			text = "Setting";
		}
		List<Widget> captured = members;
		_screen.AddItem(new AccessibleItem(text, ItemRole.Toggle, delegate
		{
			AdvanceRadio(captured);
			AfterStateChange();
		})
		{
			ValueProvider = () => CurrentRadio(captured) ?? "not set",
			Description = "Options: " + string.Join(", ", OptionNames(captured)) + ". Enter moves to the next one."
		});
	}

	private static string[] OptionNames(List<Widget> members)
	{
		List<string> list = new List<string>();
		foreach (Widget member in members)
		{
			list.Add(string.IsNullOrEmpty(member.Label) ? "option" : member.Label.Trim());
		}
		return list.ToArray();
	}

	private static string CurrentRadio(List<Widget> members)
	{
		foreach (Widget member in members)
		{
			if (ReadToggle(member.Toggle))
			{
				return string.IsNullOrEmpty(member.Label) ? "set" : member.Label.Trim();
			}
		}
		return null;
	}

	private static void AdvanceRadio(List<Widget> members)
	{
		try
		{
			int num = -1;
			for (int i = 0; i < members.Count; i++)
			{
				if (ReadToggle(members[i].Toggle))
				{
					num = i;
					break;
				}
			}
			Widget widget = members[(num + 1) % members.Count];
			widget.Toggle.GetType().GetProperty("value")?.SetValue(widget.Toggle, true, null);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static string DescribingAncestorLabel(Transform widget)
	{
		if (widget == null)
		{
			return null;
		}
		Transform skip = widget;
		Transform parent = widget.parent;
		for (int i = 0; i < 4; i++)
		{
			if (!(parent != null))
			{
				break;
			}
			string text = FindDescribingLabel(parent, skip);
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
			skip = parent;
			parent = parent.parent;
		}
		return null;
	}

	private static bool HasDelegates(Component c, string listField)
	{
		try
		{
			return c.GetType().GetField(listField, BindingFlags.Instance | BindingFlags.Public)?.GetValue(c) is ICollection collection && collection.Count > 0;
		}
		catch
		{
			return false;
		}
	}

	private static bool RespondsToClick(Transform t)
	{
		try
		{
			Component[] components = t.GetComponents<Component>();
			foreach (Component component in components)
			{
				if (!(component == null))
				{
					Type type = component.GetType();
					string name = type.Name;
					if ((name == "UIButton" || name == "UIImageButton") && HasDelegates(component, "onClick"))
					{
						return true;
					}
					if (name != "UIToggle" && (type.GetMethod("OnClick", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null) != null || type.GetMethod("OnPress", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { typeof(bool) }, null) != null))
					{
						return true;
					}
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private static int ReadGroup(Component toggle)
	{
		try
		{
			object obj = toggle.GetType().GetField("group", BindingFlags.Instance | BindingFlags.Public)?.GetValue(toggle);
			return (obj is int) ? ((int)obj) : 0;
		}
		catch
		{
			return 0;
		}
	}

	private void AddButton(string label, object button, string description = null)
	{
		_screen.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
		{
			NguiClick.Click(button);
		})
		{
			Description = description
		});
	}

	private void AddToggle(string label, object toggle, string description = null)
	{
		_screen.AddItem(new AccessibleItem(label, ItemRole.Toggle, delegate
		{
			try
			{
				PropertyInfo property = toggle.GetType().GetProperty("value");
				if (property != null)
				{
					property.SetValue(toggle, !ReadToggle(toggle), null);
					AfterStateChange();
				}
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		})
		{
			ValueProvider = () => (!ReadToggle(toggle)) ? "not ticked" : "ticked",
			Description = description
		});
	}

	private void AfterStateChange()
	{
		if (_screen == null)
		{
			return;
		}
		int before = _screen.ItemCount;
		AccessibilityMgr.RunAfterDelay(0.15f, delegate
		{
			try
			{
				if (_screen != null && !(_gameScreen == null))
				{
					Refresh();
					int itemCount = _screen.ItemCount;
					if (itemCount > before)
					{
						_core?.Output(itemCount - before + " more options here now.");
					}
					else if (itemCount < before)
					{
						_core?.Output(before - itemCount + " options hidden.");
					}
				}
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		});
	}

	private void AddInput(string label, object input, string description = null)
	{
		_screen.AddItem(new AccessibleItem(string.IsNullOrEmpty(label) ? "Text field" : label, ItemRole.TextInput, delegate
		{
			try
			{
				input.GetType().GetProperty("selected")?.SetValue(input, true, null);
				_core?.Output("Editing. Type your text, then press Enter.", SpeechPriority.UI, null, interrupt: true);
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		})
		{
			ValueProvider = delegate
			{
				try
				{
					string text = input.GetType().GetProperty("value")?.GetValue(input, null) as string;
					return string.IsNullOrEmpty(text) ? "empty" : text;
				}
				catch
				{
					return "";
				}
			},
			Description = (description ?? "Enter starts editing this field.")
		});
	}

	private static string NearbyLabelFor(Transform t)
	{
		string text = DescribingAncestorLabel(t);
		if (!string.IsNullOrEmpty(text))
		{
			return text;
		}
		return HumanizeFieldName(t.gameObject.name);
	}

	private static string Localise(string text)
	{
		string text2 = text?.Trim();
		if (string.IsNullOrEmpty(text2) || !s_tagShape.IsMatch(text2))
		{
			return text;
		}
		try
		{
			string text3 = Loc.Resolve(text2);
			return string.IsNullOrEmpty(text3) ? HumanizeFieldName(text2) : text3;
		}
		catch
		{
			return text;
		}
	}

	private void AddPopup(string label, object popup)
	{
		_screen.AddItem(new AccessibleItem(label, ItemRole.Slider, delegate
		{
			CyclePopup(popup, 1);
		})
		{
			ValueProvider = () => PopupValue(popup) ?? "not set",
			OnLeft = delegate
			{
				CyclePopup(popup, -1);
			},
			OnRight = delegate
			{
				CyclePopup(popup, 1);
			},
			DescriptionProvider = delegate
			{
				List<string> list = PopupItems(popup);
				return (list.Count != 0) ? ("Left and Right arrows change it. Options: " + string.Join(", ", list.ToArray()) + ".") : "This dropdown has no options.";
			}
		});
	}

	private static string PopupValue(object popup)
	{
		try
		{
			return popup.GetType().GetProperty("value")?.GetValue(popup, null) as string;
		}
		catch
		{
			return null;
		}
	}

	private static List<string> PopupItems(object popup)
	{
		List<string> list = new List<string>();
		try
		{
			if (popup.GetType().GetField("items", BindingFlags.Instance | BindingFlags.Public)?.GetValue(popup) is IEnumerable enumerable)
			{
				foreach (object item2 in enumerable)
				{
					if (item2 is string item)
					{
						list.Add(item);
					}
				}
			}
		}
		catch
		{
		}
		return list;
	}

	private static void CyclePopup(object popup, int delta)
	{
		try
		{
			List<string> list = PopupItems(popup);
			if (list.Count != 0)
			{
				int num = list.IndexOf(PopupValue(popup) ?? "");
				int index = ((num >= 0) ? (((num + delta) % list.Count + list.Count) % list.Count) : 0);
				popup.GetType().GetProperty("value")?.SetValue(popup, list[index], null);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static bool IsValueOf(object input, string label)
	{
		try
		{
			string text = input.GetType().GetProperty("value")?.GetValue(input, null) as string;
			return !string.IsNullOrEmpty(text) && string.Equals(text.Trim(), label?.Trim(), StringComparison.OrdinalIgnoreCase);
		}
		catch
		{
			return false;
		}
	}

	private void DisambiguateLabels()
	{
		try
		{
			Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
			for (int i = 0; i < _screen.ItemCount; i++)
			{
				AccessibleItem itemAt = _screen.GetItemAt(i);
				if (itemAt != null && itemAt.Role != ItemRole.GroupHeader && !string.IsNullOrEmpty(itemAt.Label))
				{
					dictionary.TryGetValue(itemAt.Label, out var value);
					dictionary[itemAt.Label] = value + 1;
				}
			}
			for (int j = 0; j < _screen.ItemCount; j++)
			{
				AccessibleItem itemAt2 = _screen.GetItemAt(j);
				if (itemAt2 != null && !string.IsNullOrEmpty(itemAt2.Label) && dictionary.TryGetValue(itemAt2.Label, out var value2) && value2 >= 2)
				{
					string value3;
					string text = (_itemFieldNames.TryGetValue(itemAt2, out value3) ? value3 : null);
					if (!string.IsNullOrEmpty(text) && !itemAt2.Label.Equals(text, StringComparison.OrdinalIgnoreCase))
					{
						itemAt2.Label = text;
					}
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static bool ReadToggle(object toggle)
	{
		try
		{
			object obj = toggle.GetType().GetProperty("value")?.GetValue(toggle, null);
			return obj is bool && (bool)obj;
		}
		catch
		{
			return false;
		}
	}

	private static string QualifyLabel(Transform widget, string label)
	{
		if (string.IsNullOrEmpty(label) || widget == null)
		{
			return label;
		}
		if (!ValueWords.Contains(label.Trim()))
		{
			return label;
		}
		Transform skip = widget;
		Transform parent = widget.parent;
		for (int i = 0; i < 4; i++)
		{
			if (!(parent != null))
			{
				break;
			}
			string text = FindDescribingLabel(parent, skip);
			if (!string.IsNullOrEmpty(text))
			{
				return text + ", " + label;
			}
			skip = parent;
			parent = parent.parent;
		}
		return label;
	}

	private static string FindDescribingLabel(Transform parent, Transform skip)
	{
		for (int i = 0; i < parent.childCount; i++)
		{
			Transform child = parent.GetChild(i);
			if (child == skip || !child.gameObject.activeSelf)
			{
				continue;
			}
			string text = FirstLabel(child, 3);
			if (!string.IsNullOrEmpty(text))
			{
				string text2 = text.Trim();
				if (text2.Length >= 2 && text2.Length <= 60 && !ValueWords.Contains(text2))
				{
					return text2;
				}
			}
		}
		return null;
	}

	private static string FirstLabel(Transform t, int depth)
	{
		if (t == null || depth < 0 || !t.gameObject.activeSelf)
		{
			return null;
		}
		Component component = t.GetComponent("UILabel");
		if (component != null)
		{
			string text = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
		}
		for (int i = 0; i < t.childCount; i++)
		{
			string text2 = FirstLabel(t.GetChild(i), depth - 1);
			if (!string.IsNullOrEmpty(text2))
			{
				return text2;
			}
		}
		return null;
	}

	private static string ExtractLabelText(Transform root)
	{
		string fallback = null;
		return Search(root, ref fallback) ?? fallback;
	}

	private static string Search(Transform t, ref string fallback)
	{
		if (t == null)
		{
			return null;
		}
		Component component = t.GetComponent("UILabel");
		if (component != null)
		{
			string text = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
			if (!string.IsNullOrEmpty(text))
			{
				string text2 = text.Trim();
				if (text2.Length <= 60)
				{
					return text2;
				}
				if (fallback == null)
				{
					fallback = text2;
				}
			}
		}
		for (int i = 0; i < t.childCount; i++)
		{
			string text3 = Search(t.GetChild(i), ref fallback);
			if (!string.IsNullOrEmpty(text3))
			{
				return text3;
			}
		}
		return null;
	}

	private static void SplitLongLabel(ref string label, out string description)
	{
		description = null;
		if (!string.IsNullOrEmpty(label) && label.Length > 60)
		{
			description = label;
			int num = label.IndexOf(". ", StringComparison.Ordinal);
			label = ((num > 0 && num <= 60) ? label.Substring(0, num + 1) : (label.Substring(0, 60).TrimEnd() + "…"));
		}
	}

	private static bool IsShownUnder(Transform t, Transform root)
	{
		for (; t != null && t != root; t = t.parent)
		{
			if (!t.gameObject.activeSelf)
			{
				return false;
			}
		}
		return true;
	}

	private static bool IsScrollButton(string fieldName, GameObject go)
	{
		return (fieldName ?? "").StartsWith("scroll", StringComparison.OrdinalIgnoreCase) || (go != null && go.name.IndexOf("ScrollBar", StringComparison.OrdinalIgnoreCase) >= 0) || IsScrollChrome(go);
	}

	private static bool IsScrollChrome(GameObject go)
	{
		if (go == null)
		{
			return false;
		}
		string name = go.name;
		string[] scrollChromeNames = ScrollChromeNames;
		foreach (string b in scrollChromeNames)
		{
			if (string.Equals(name, b, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}

	private static string HumanizeFieldName(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return name;
		}
		if (name.StartsWith("m_"))
		{
			name = name.Substring(2);
		}
		if (name.StartsWith("button"))
		{
			name = name.Substring(6);
		}
		name = s_widgetSuffix.Replace(name, "");
		name = name.Replace('_', ' ').Trim();
		if (name.Length == 0)
		{
			return "Button";
		}
		StringBuilder stringBuilder = new StringBuilder(name.Length + 4);
		stringBuilder.Append(char.ToUpperInvariant(name[0]));
		for (int i = 1; i < name.Length; i++)
		{
			char c = name[i];
			if (char.IsUpper(c) && !char.IsUpper(name[i - 1]))
			{
				stringBuilder.Append(' ');
			}
			stringBuilder.Append(c);
		}
		return stringBuilder.ToString();
	}
}
