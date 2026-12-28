using System;
using System.Collections.Generic;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class CreditsBinder : IScreenBinder
{
	private AccessibleScreen _screen;

	private MonoBehaviour _gameScreen;

	private AccessibilityCore _core;

	public string TargetTypeName => "CMainCreditsSubScreen";

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_gameScreen = gameScreen;
		_screen = new AccessibleScreen("Credits", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		BuildItems();
		core.SetActiveScreen(_screen);
		core.Output("Credits. " + _screen.ItemCount + " lines. Arrow keys to read.", SpeechPriority.UI, null, interrupt: true);
	}

	public void Unbind()
	{
		_screen = null;
		_gameScreen = null;
		_core = null;
	}

	public void Refresh()
	{
		if (_screen != null)
		{
			_screen.ClearItems();
			BuildItems();
		}
	}

	private void BuildItems()
	{
		List<(string, bool)> list = new List<(string, bool)>();
		Component component = null;
		string label = "Back";
		try
		{
			Component[] componentsInChildren = _gameScreen.GetComponentsInChildren<Component>(includeInactive: true);
			foreach (Component component2 in componentsInChildren)
			{
				if (component2 == null || component2.GetType().Name != "UILabel")
				{
					continue;
				}
				string name = component2.gameObject.name;
				string text = component2.GetType().GetProperty("text")?.GetValue(component2, null) as string;
				if (string.IsNullOrEmpty(text))
				{
					continue;
				}
				text = text.Replace("\n", " ").Replace("\r", " ").Trim();
				if (text.Length != 0)
				{
					if (name.IndexOf("Back", StringComparison.OrdinalIgnoreCase) >= 0)
					{
						label = text;
						component = FindButtonAncestor(component2.transform);
					}
					else if (name.IndexOf("Credits", StringComparison.OrdinalIgnoreCase) >= 0)
					{
						bool item = name.IndexOf("H1", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("H2", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0;
						list.Add((text, item));
					}
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		foreach (var (label2, flag) in list)
		{
			_screen.AddItem(new AccessibleItem(label2, flag ? ItemRole.GroupHeader : ItemRole.StaticText));
		}
		if (component != null)
		{
			Component cap = component;
			_screen.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
			{
				NguiClick.Click(cap);
			}));
			_screen.BackAction = delegate
			{
				NguiClick.Click(cap);
			};
		}
	}

	private static Component FindButtonAncestor(Transform t)
	{
		Transform transform = t;
		while (transform != null)
		{
			Component[] components = transform.GetComponents<Component>();
			foreach (Component component in components)
			{
				if (!(component == null))
				{
					switch (component.GetType().Name)
					{
					case "UIButton":
					case "UIImageButton":
					case "UIButtonMessage":
						return component;
					}
				}
			}
			transform = transform.parent;
		}
		return null;
	}
}
