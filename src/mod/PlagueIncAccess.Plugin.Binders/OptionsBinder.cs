using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class OptionsBinder : IScreenBinder
{
	private sealed class CategoryDef
	{
		public readonly string Toggle;

		public readonly string Panel;

		public readonly string Label;

		public readonly string[] Groups;

		public CategoryDef(string toggle, string panel, string label, string[] groups)
		{
			Toggle = toggle;
			Panel = panel;
			Label = label;
			Groups = groups ?? new string[0];
		}
	}

	private enum View
	{
		Categories,
		Settings
	}

	private sealed class OptionsAccessibleScreen : AccessibleScreen
	{
		public bool SuppressNudgeEcho { get; set; }

		public OptionsAccessibleScreen(string name, SpeechMgr speech, InputMgr input)
			: base(name, speech, input)
		{
		}

		public override void HandleAction(LogicalAction action)
		{
			if (SuppressNudgeEcho && (action == LogicalAction.NudgeLeft || action == LogicalAction.NudgeRight))
			{
				if (base.Input.IsBlocked && !base.IsOverlay)
				{
					return;
				}
				AccessibleItem current = base.Current;
				Action action2 = ((action == LogicalAction.NudgeLeft) ? current?.OnLeft : current?.OnRight);
				if (action2 != null)
				{
					try
					{
						action2();
						return;
					}
					catch (Exception e)
					{
						AccessibilityUtils.LogFatalError(e);
						return;
					}
				}
			}
			base.HandleAction(action);
		}
	}

	private static readonly WindowlessOptionsScreen Model = new WindowlessOptionsScreen();

	private OptionsAccessibleScreen _screen;

	private MonoBehaviour _gameScreen;

	private static readonly CategoryDef[] Categories = new CategoryDef[5]
	{
		new CategoryDef("toggleGameplay", "catagoryGameplay", "Gameplay", new string[1] { "Gameplay" }),
		new CategoryDef("toggleAudio", "catagoryAudio", "Audio", new string[1] { "Audio" }),
		new CategoryDef("toggleVideo", "catagoryVideo", "Video", new string[1] { "Video" }),
		new CategoryDef("toggleControls", "catagoryControls", "Controls", new string[0]),
		new CategoryDef("toggleAccessability", "catagoryAccessability", "Accessibility", new string[2] { "Language", "Accessibility" })
	};

	private View _view;

	private CategoryDef _open;

	private bool _openIsModelBacked;

	private AccessibilityCore _core;

	private Action _defaultBack;

	public string TargetTypeName => "CMainOptionsSubScreen";

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_gameScreen = gameScreen;
		_view = View.Categories;
		_open = null;
		_openIsModelBacked = false;
		_screen = new OptionsAccessibleScreen("Options", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		Model.Attach(core);
		_screen.Context.Bind(276, LogicalAction.NudgeLeft);
		_screen.Context.Bind(275, LogicalAction.NudgeRight);
		_defaultBack = _screen.BackAction;
		_screen.BackAction = OnBackPressed;
		Rebuild();
		core.SetActiveScreen(_screen);
		core.Output("Options. " + _screen.ItemCount + " categories. Up and Down to choose, Enter to open.");
	}

	public void Refresh()
	{
		Rebuild();
	}

	public void Unbind()
	{
		_screen = null;
		_gameScreen = null;
		_core = null;
		_defaultBack = null;
	}

	private void OnBackPressed()
	{
		if (_view == View.Settings)
		{
			LeaveSettings();
			return;
		}
		try
		{
			_defaultBack?.Invoke();
		}
		catch
		{
		}
	}

	private void LeaveSettings()
	{
		if (_openIsModelBacked)
		{
			try
			{
				Model.Persist();
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		}
		_view = View.Categories;
		_open = null;
		_openIsModelBacked = false;
		Rebuild();
		_core?.Output("Categories. " + _screen.ItemCount + " items.", SpeechPriority.UI, null, interrupt: true);
	}

	private void Rebuild()
	{
		if (_screen == null || _gameScreen == null)
		{
			return;
		}
		_screen.ClearItems();
		if (_view == View.Categories)
		{
			CategoryDef[] categories = Categories;
			foreach (CategoryDef cat in categories)
			{
				AddCategoryItem(cat);
			}
			AddButtonItem("Reset all settings", "generalReset");
			return;
		}
		List<ModelRow> list = CollectModelRows(_open);
		_openIsModelBacked = list.Count > 0;
		_screen.SuppressNudgeEcho = _openIsModelBacked;
		_screen.AddItem(new AccessibleItem("Back to categories", ItemRole.Button, LeaveSettings));
		if (_openIsModelBacked)
		{
			foreach (ModelRow item in list)
			{
				AddModelSetting(item);
			}
			return;
		}
		GameObject gameObject = ResolveActiveCategory();
		if (gameObject != null)
		{
			EnumerateInteractables(gameObject.transform);
		}
		AddButtonItem("Apply video settings", "videoApplySettings");
		AddButtonItem("Apply controls", "controlsApplyButton");
		AddButtonItem("Reset controls", "controlsResetButton");
	}

	private static List<ModelRow> CollectModelRows(CategoryDef cat)
	{
		List<ModelRow> list = new List<ModelRow>();
		if (cat == null || cat.Groups.Length == 0)
		{
			return list;
		}
		try
		{
			Model.Refresh();
			foreach (ModelRow row in Model.Rows)
			{
				if (row != null && row.Tag is OptionSetting && GroupMatches(row.Group, cat.Groups))
				{
					list.Add(row);
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			list.Clear();
		}
		return list;
	}

	private static bool GroupMatches(string group, string[] wanted)
	{
		if (string.IsNullOrEmpty(group))
		{
			return false;
		}
		foreach (string text in wanted)
		{
			if (!string.IsNullOrEmpty(text))
			{
				if (string.Equals(group, text, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
				if (group.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return true;
				}
				if (text.IndexOf(group, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return true;
				}
			}
		}
		return false;
	}

	private void AddModelSetting(ModelRow row)
	{
		if (!(row.Tag is OptionSetting optionSetting))
		{
			return;
		}
		OptionSetting s = optionSetting;
		_screen.AddItem(new AccessibleItem(s.Name, RoleFor(s.Kind))
		{
			ValueProvider = () => LiveValue(s),
			DescriptionProvider = () => LiveDetail(s),
			OnActivate = delegate
			{
				if (FocusModelOn(s))
				{
					Model.Toggle();
				}
			},
			OnLeft = delegate
			{
				if (FocusModelOn(s))
				{
					Model.Adjust(-1);
				}
			},
			OnRight = delegate
			{
				if (FocusModelOn(s))
				{
					Model.Adjust(1);
				}
			}
		});
	}

	private static ItemRole RoleFor(SettingKind kind)
	{
		return kind switch
		{
			SettingKind.Percent => ItemRole.Slider, 
			SettingKind.Choice => ItemRole.Toggle, 
			_ => ItemRole.Button, 
		};
	}

	private static ModelRow LiveRow(OptionSetting s)
	{
		try
		{
			IList<ModelRow> rows = Model.Rows;
			for (int i = 0; i < rows.Count; i++)
			{
				if (rows[i].Tag == s)
				{
					return rows[i];
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static bool FocusModelOn(OptionSetting s)
	{
		try
		{
			IList<ModelRow> rows = Model.Rows;
			for (int i = 0; i < rows.Count; i++)
			{
				if (rows[i].Tag == s)
				{
					return Model.MoveTo(i);
				}
			}
			Model.Refresh();
			rows = Model.Rows;
			for (int j = 0; j < rows.Count; j++)
			{
				if (rows[j].Tag == s)
				{
					return Model.MoveTo(j);
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		return false;
	}

	private static string LiveValue(OptionSetting s)
	{
		string text = LiveRow(s)?.Label;
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		string text2 = s.Name + ", ";
		if (s.Name != null && text.Length > text2.Length && text.StartsWith(text2, StringComparison.Ordinal))
		{
			return text.Substring(text2.Length);
		}
		return text;
	}

	private static string LiveDetail(OptionSetting s)
	{
		ModelRow modelRow = LiveRow(s);
		if (modelRow == null || modelRow.Detail == null)
		{
			return null;
		}
		try
		{
			return modelRow.Detail();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			return null;
		}
	}

	private void AddCategoryItem(CategoryDef cat)
	{
		Component toggle = null;
		ref Component reference = ref toggle;
		object obj = _gameScreen.GetType().GetField(cat.Toggle, BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen);
		reference = (Component)((obj is Component) ? obj : null);
		if (!(toggle == null) || cat.Groups.Length != 0)
		{
			_screen.AddItem(new AccessibleItem(cat.Label, ItemRole.Button, delegate
			{
				OpenCategory(cat, toggle);
			})
			{
				Description = "Enter opens the " + cat.Label + " settings."
			});
		}
	}

	private void OpenCategory(CategoryDef cat, Component toggle)
	{
		try
		{
			toggle?.GetType().GetProperty("value")?.SetValue(toggle, true, null);
		}
		catch
		{
		}
		_view = View.Settings;
		_open = cat;
		AccessibilityHost.RunNextFrame(delegate
		{
			try
			{
				if (_screen != null && !(_gameScreen == null))
				{
					Rebuild();
					int num = ((_screen.ItemCount > 0) ? (_screen.ItemCount - 1) : 0);
					_core?.Output(cat.Label + ". " + num + " settings. Up and Down to navigate, Left and Right to adjust. Space describes a setting. Backspace returns to categories.", SpeechPriority.UI, null, interrupt: true);
				}
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		});
	}

	private GameObject ResolveActiveCategory()
	{
		if (_open != null)
		{
			object obj = _gameScreen.GetType().GetField(_open.Panel, BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen);
			GameObject gameObject = (GameObject)((obj is GameObject) ? obj : null);
			if (gameObject != null && gameObject.activeInHierarchy)
			{
				return gameObject;
			}
		}
		CategoryDef[] categories = Categories;
		foreach (CategoryDef categoryDef in categories)
		{
			object obj2 = _gameScreen.GetType().GetField(categoryDef.Panel, BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen);
			GameObject gameObject2 = (GameObject)((obj2 is GameObject) ? obj2 : null);
			if (gameObject2 != null && gameObject2.activeInHierarchy)
			{
				return gameObject2;
			}
		}
		return null;
	}

	private void EnumerateInteractables(Transform root)
	{
		if (root == null)
		{
			return;
		}
		Stack<Transform> stack = new Stack<Transform>();
		stack.Push(root);
		while (stack.Count > 0)
		{
			Transform transform = stack.Pop();
			if (transform.gameObject.activeInHierarchy && !TryAddInteractable(transform))
			{
				for (int num = transform.childCount - 1; num >= 0; num--)
				{
					stack.Push(transform.GetChild(num));
				}
			}
		}
	}

	private bool TryAddInteractable(Transform t)
	{
		Component[] components = t.GetComponents<Component>();
		foreach (Component component in components)
		{
			if (!(component == null))
			{
				string name = component.GetType().Name;
				string text = RowDisplayName(t);
				switch (name)
				{
				case "UISlider":
				case "PercentageSlider":
					AddSliderItem(component, text ?? CleanName(t.name));
					return true;
				case "OptionsSelector":
					AddSelectorItem(component, text ?? CleanName(t.name));
					return true;
				case "UIDropdownPopupList":
					AddDropdownItem(component, text ?? CleanName(t.name));
					return true;
				case "UIToggle":
					AddToggleControlItem(component, text ?? CleanName(t.name));
					return true;
				case "UIButton":
				case "UIImageButton":
					return false;
				}
			}
		}
		return false;
	}

	private void AddSliderItem(Component slider, string label)
	{
		bool isPct = slider.GetType().Name == "PercentageSlider";
		_screen.AddItem(new AccessibleItem(label, ItemRole.Slider)
		{
			ValueProvider = Live,
			Description = "Left and Right arrows adjust by 5 percent.",
			OnLeft = delegate
			{
				NudgeSlider(slider, isPct, -0.05f);
			},
			OnRight = delegate
			{
				NudgeSlider(slider, isPct, 0.05f);
			}
		});
		string Live()
		{
			try
			{
				Component component = InnerUISlider(slider, isPct);
				if (component == null)
				{
					return "";
				}
				if (component.GetType().GetProperty("value")?.GetValue(component, null) is float value)
				{
					return (int)Math.Round(Mathf.Clamp01(value) * 100f) + " percent";
				}
			}
			catch
			{
			}
			return "";
		}
	}

	private static Component InnerUISlider(Component slider, bool isPct)
	{
		if (!isPct)
		{
			return slider;
		}
		try
		{
			object obj = slider.GetType().GetField("slider", BindingFlags.Instance | BindingFlags.Public)?.GetValue(slider);
			return (Component)((obj is Component) ? obj : null);
		}
		catch
		{
			return null;
		}
	}

	private static void NudgeSlider(Component slider, bool isPct, float delta)
	{
		try
		{
			Component component = InnerUISlider(slider, isPct);
			if (component == null)
			{
				return;
			}
			PropertyInfo property = component.GetType().GetProperty("value");
			if (property == null)
			{
				return;
			}
			float num = 0f;
			if (property.GetValue(component, null) is float num2)
			{
				num = num2;
			}
			float num3 = Mathf.Clamp01(num + delta);
			if (isPct)
			{
				MethodInfo method = slider.GetType().GetMethod("SetValue", BindingFlags.Instance | BindingFlags.Public, null, new Type[1] { typeof(float) }, null);
				if (method != null)
				{
					method.Invoke(slider, new object[1] { num3 });
					return;
				}
			}
			property.SetValue(component, num3, null);
		}
		catch
		{
		}
	}

	private static string ReadLabelText(Component c)
	{
		if (c == null)
		{
			return null;
		}
		try
		{
			string text = c.GetType().GetProperty("text")?.GetValue(c, null) as string;
			if (!string.IsNullOrEmpty(text))
			{
				return text.Trim();
			}
			Component[] componentsInChildren = c.GetComponentsInChildren<Component>(includeInactive: true);
			foreach (Component component in componentsInChildren)
			{
				if (!(component == null) && !(component.GetType().Name != "UILabel"))
				{
					string text2 = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
					if (!string.IsNullOrEmpty(text2))
					{
						return text2.Trim();
					}
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private void AddSelectorItem(Component selector, string label)
	{
		_screen.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
		{
			StepSelector(selector, next: true);
		})
		{
			ValueProvider = Live,
			Description = "Left and Right arrows change this setting.",
			OnLeft = delegate
			{
				StepSelector(selector, next: false);
			},
			OnRight = delegate
			{
				StepSelector(selector, next: true);
			}
		});
		string Live()
		{
			try
			{
				object obj = selector.GetType().GetField("optionCurrent", BindingFlags.Instance | BindingFlags.Public)?.GetValue(selector);
				string text = ReadLabelText((Component)((obj is Component) ? obj : null));
				if (!string.IsNullOrEmpty(text))
				{
					return text;
				}
				return NearestLabelText(selector.transform) ?? "";
			}
			catch
			{
				return "";
			}
		}
	}

	private static void StepSelector(Component selector, bool next)
	{
		try
		{
			string name = (next ? "optionNext" : "optionPrev");
			object obj = selector.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(selector);
			Component component = (Component)((obj is Component) ? obj : null);
			if (component != null)
			{
				NguiClick.Click(component);
			}
		}
		catch
		{
		}
	}

	private void AddDropdownItem(Component dropdown, string label)
	{
		_screen.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
		{
			StepDropdown(dropdown, next: true);
		})
		{
			ValueProvider = Live,
			Description = "Left and Right arrows change this option. Then activate Apply video settings to confirm.",
			OnLeft = delegate
			{
				StepDropdown(dropdown, next: false);
			},
			OnRight = delegate
			{
				StepDropdown(dropdown, next: true);
			}
		});
		string Live()
		{
			try
			{
				object obj = dropdown.GetType().GetField("titleLabel", BindingFlags.Instance | BindingFlags.Public)?.GetValue(dropdown);
				string text = ReadLabelText((Component)((obj is Component) ? obj : null));
				if (!string.IsNullOrEmpty(text))
				{
					return text;
				}
				object obj2 = dropdown.GetType().GetField("titleLabelTranslate", BindingFlags.Instance | BindingFlags.Public)?.GetValue(dropdown);
				return ReadLabelText((Component)((obj2 is Component) ? obj2 : null)) ?? "";
			}
			catch
			{
				return "";
			}
		}
	}

	private static void StepDropdown(Component dropdown, bool next)
	{
		try
		{
			Type type = dropdown.GetType();
			if (!(type.GetField("elements", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(dropdown) is IList { Count: not 0 } list))
			{
				return;
			}
			object obj = type.GetField("titleLabel", BindingFlags.Instance | BindingFlags.Public)?.GetValue(dropdown);
			string text = ReadLabelText((Component)((obj is Component) ? obj : null));
			int num = -1;
			for (int i = 0; i < list.Count; i++)
			{
				object obj2 = list[i];
				if (obj2 != null)
				{
					string text2 = obj2.GetType().GetField("elementText", BindingFlags.Instance | BindingFlags.Public)?.GetValue(obj2) as string;
					if (!string.IsNullOrEmpty(text2) && !string.IsNullOrEmpty(text) && string.Equals(text2.Trim(), text.Trim(), StringComparison.OrdinalIgnoreCase))
					{
						num = i;
						break;
					}
				}
			}
			if (num < 0)
			{
				num = 0;
			}
			int num2 = (next ? (num + 1) : (num - 1));
			if (num2 < 0)
			{
				num2 = list.Count - 1;
			}
			if (num2 >= list.Count)
			{
				num2 = 0;
			}
			object obj3 = list[num2];
			string text3 = (obj3?.GetType().GetField("value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))?.GetValue(obj3) as string;
			MethodInfo method = type.GetMethod("SetByValue", BindingFlags.Instance | BindingFlags.Public, null, new Type[1] { typeof(string) }, null);
			if (method != null && text3 != null)
			{
				method.Invoke(dropdown, new object[1] { text3 });
			}
		}
		catch
		{
		}
	}

	private void AddToggleControlItem(Component toggle, string label)
	{
		_screen.AddItem(new AccessibleItem(label, ItemRole.Toggle, delegate
		{
			try
			{
				PropertyInfo property = toggle.GetType().GetProperty("value");
				if (property?.GetValue(toggle, null) is bool flag)
				{
					property.SetValue(toggle, !flag, null);
				}
			}
			catch
			{
			}
		})
		{
			ValueProvider = delegate
			{
				try
				{
					object obj2 = toggle.GetType().GetProperty("value")?.GetValue(toggle, null);
					bool flag2 = false;
					int num;
					if (obj2 is bool)
					{
						flag2 = (bool)obj2;
						num = 1;
					}
					else
					{
						num = 0;
					}
					return (((uint)num & (flag2 ? 1u : 0u)) != 0) ? "on" : "off";
				}
				catch
				{
					return "";
				}
			}
		});
	}

	private void AddButtonItem(string label, string fieldName)
	{
		Component btn = null;
		ref Component reference = ref btn;
		object obj = _gameScreen.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen);
		reference = (Component)((obj is Component) ? obj : null);
		if (!(btn == null) && btn.gameObject.activeInHierarchy)
		{
			_screen.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
			{
				NguiClick.Click(btn);
			}));
		}
	}

	private static string RowDisplayName(Transform t)
	{
		if (t == null)
		{
			return null;
		}
		try
		{
			Component[] componentsInChildren = t.GetComponentsInChildren<Component>(includeInactive: true);
			foreach (Component component in componentsInChildren)
			{
				if (!(component == null) && !(component.GetType().Name != "UILabel") && component.gameObject.name.IndexOf("SubScreen", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					string text = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
					if (!string.IsNullOrEmpty(text))
					{
						return text.Trim();
					}
				}
			}
		}
		catch
		{
		}
		return NearestLabelText(t);
	}

	private static string CleanName(string raw)
	{
		if (string.IsNullOrEmpty(raw))
		{
			return "option";
		}
		string text = raw;
		string[] array = new string[6] { "Options_General_", "Options_Video_", "Options_Audio_", "Options_Controls_", "Options_Accessibility_", "Options_" };
		foreach (string text2 in array)
		{
			if (text.StartsWith(text2, StringComparison.OrdinalIgnoreCase))
			{
				text = text.Substring(text2.Length);
				break;
			}
		}
		text = text.Replace('_', ' ');
		StringBuilder stringBuilder = new StringBuilder();
		for (int j = 0; j < text.Length; j++)
		{
			char c = text[j];
			if (j > 0 && char.IsUpper(c) && text[j - 1] != ' ' && !char.IsUpper(text[j - 1]))
			{
				stringBuilder.Append(' ');
			}
			stringBuilder.Append(c);
		}
		return stringBuilder.ToString().Trim();
	}

	private static string NearestLabelText(Transform t)
	{
		if (t == null)
		{
			return null;
		}
		Transform parent = t.parent;
		if (parent == null)
		{
			return null;
		}
		for (int i = 0; i < parent.childCount; i++)
		{
			Transform child = parent.GetChild(i);
			if (child == t)
			{
				continue;
			}
			Component[] components = child.GetComponents<Component>();
			foreach (Component component in components)
			{
				if (component == null || component.GetType().Name != "UILabel")
				{
					continue;
				}
				try
				{
					string text = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
					if (!string.IsNullOrEmpty(text))
					{
						return text;
					}
				}
				catch
				{
				}
			}
		}
		return null;
	}
}
