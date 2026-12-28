using System;
using System.Collections.Generic;
using System.Reflection;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Plugin;
using PlagueIncAccess.Plugin.Binders;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace PlagueIncAccess.ScenarioCreator;

public sealed class SCModalBinder : IScreenBinder
{
	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private readonly string _title;

	private AccessibilityCore _core;

	private MonoBehaviour _modal;

	private AccessibleScreen _screen;

	public string TargetTypeName { get; }

	public SCModalBinder(string typeName, string title)
	{
		TargetTypeName = typeName;
		_title = title;
	}

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_modal = gameScreen;
		_screen = new AccessibleScreen(_title, core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		Build();
		core.SetActiveScreen(_screen);
		string text = Read("Title");
		string text2 = Read("Content");
		string text3 = _title + ". " + (string.IsNullOrEmpty(text) ? "" : (text + ". ")) + (string.IsNullOrEmpty(text2) ? "" : (text2 + ". ")) + Choices();
		core.Output(text3, SpeechPriority.Critical, null, interrupt: true);
	}

	public void Refresh()
	{
		Build();
	}

	public void Unbind()
	{
		_screen = null;
		_modal = null;
		_core = null;
	}

	private void Build()
	{
		if (_screen == null || _modal == null)
		{
			return;
		}
		string text = _screen.Current?.Label;
		_screen.ClearItems();
		string text2 = Read("Title");
		string text3 = Read("Content");
		if (!string.IsNullOrEmpty(text2))
		{
			_screen.AddItem(new AccessibleItem(text2, ItemRole.StaticText));
		}
		if (!string.IsNullOrEmpty(text3))
		{
			_screen.AddItem(new AccessibleItem(text3, ItemRole.StaticText));
		}
		foreach (Component item in Buttons())
		{
			Component captured = item;
			string label = LabelOf(captured) ?? "Button";
			_screen.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
			{
				NguiClick.Click(captured);
			}));
		}
		if (_screen.ItemCount == 0)
		{
			_screen.AddItem(new AccessibleItem(_title, ItemRole.StaticText));
		}
		if (!string.IsNullOrEmpty(text))
		{
			_screen.TryFocusLabel(text);
		}
	}

	private string Choices()
	{
		List<string> list = new List<string>();
		foreach (Component item in Buttons())
		{
			string text = LabelOf(item);
			if (!string.IsNullOrEmpty(text))
			{
				list.Add(text);
			}
		}
		if (list.Count == 0)
		{
			return "No buttons found on this dialog.";
		}
		return "Choices: " + string.Join(", ", list.ToArray()) + ".";
	}

	private List<Component> Buttons()
	{
		List<Component> list = new List<Component>();
		try
		{
			Collect(_modal.transform, list);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		return list;
	}

	private static void Collect(Transform t, List<Component> outp)
	{
		if (!(t == null) && t.gameObject.activeSelf)
		{
			Component component = t.GetComponent("UIButton");
			if (component != null && !outp.Contains(component))
			{
				outp.Add(component);
			}
			for (int i = 0; i < t.childCount; i++)
			{
				Collect(t.GetChild(i), outp);
			}
		}
	}

	private static string LabelOf(Component button)
	{
		try
		{
			return FirstLabel(button.transform, 3)?.Trim();
		}
		catch
		{
			return null;
		}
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

	private string Read(string propertyName)
	{
		try
		{
			return _modal.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_modal, null) as string;
		}
		catch
		{
			return null;
		}
	}
}
