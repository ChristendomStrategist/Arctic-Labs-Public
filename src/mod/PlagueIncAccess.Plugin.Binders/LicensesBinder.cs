using System;
using System.Collections.Generic;
using System.Reflection;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class LicensesBinder : IScreenBinder
{
	private readonly string _targetTypeName;

	private AccessibilityCore _core;

	private MonoBehaviour _gameScreen;

	private AccessibleScreen _screen;

	private string _title = "Licences";

	private int _lineCount;

	public string TargetTypeName => _targetTypeName;

	public LicensesBinder(string targetTypeName = "CMainSubScreen")
	{
		_targetTypeName = targetTypeName;
	}

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_gameScreen = gameScreen;
		_title = ResolveTitle(gameScreen);
		_screen = new AccessibleScreen(_title, core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		Action action = ResolveBackInvoke(gameScreen);
		if (action != null)
		{
			_screen.BackAction = action;
		}
		Rebuild();
		core.SetActiveScreen(_screen);
		core.Output(_title + ", " + _lineCount + " lines. Up and Down read it line by line. Home and End jump to the start and end. Backspace goes back.", SpeechPriority.UI, null, interrupt: true);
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
			Rebuild();
		}
	}

	private void Rebuild()
	{
		if (_screen == null || _gameScreen == null)
		{
			return;
		}
		_screen.ClearItems();
		_lineCount = 0;
		List<KeyValuePair<string, Component>> list = new List<KeyValuePair<string, Component>>();
		List<string> list2 = new List<string>();
		try
		{
			CollectButtons(_gameScreen.transform, isRoot: true, list);
			CollectLines(_gameScreen.transform, isRoot: true, list2);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		bool flag = false;
		foreach (string item in list2)
		{
			if (!flag && string.Equals(item, _title, StringComparison.OrdinalIgnoreCase))
			{
				flag = true;
				continue;
			}
			_screen.AddItem(new AccessibleItem(item, ItemRole.StaticText));
			_lineCount++;
		}
		foreach (KeyValuePair<string, Component> item2 in list)
		{
			Component cap = item2.Value;
			_screen.AddItem(new AccessibleItem(item2.Key, ItemRole.Button, delegate
			{
				NguiClick.Click(cap);
			}));
		}
		if (_lineCount != 0 && _screen.HasFocusableItem())
		{
			return;
		}
		PIALog.Warn("LicensesBinder: no readable text under " + _gameScreen.gameObject.name);
		_screen.ClearItems();
		_screen.AddItem(new AccessibleItem(_title + ". The text on this page could not be read. Press Backspace to go back, and please report it.", ItemRole.StaticText));
		foreach (KeyValuePair<string, Component> item3 in list)
		{
			Component cap2 = item3.Value;
			_screen.AddItem(new AccessibleItem(item3.Key, ItemRole.Button, delegate
			{
				NguiClick.Click(cap2);
			}));
		}
	}

	private static void CollectLines(Transform t, bool isRoot, List<string> outp)
	{
		if (t == null || (!isRoot && !t.gameObject.activeSelf) || (!isRoot && FindButton(t) != null))
		{
			return;
		}
		Component[] components = t.GetComponents<Component>();
		foreach (Component component in components)
		{
			if (component == null || component.GetType().Name != "UILabel")
			{
				continue;
			}
			try
			{
				string text = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
				if (string.IsNullOrEmpty(text))
				{
					continue;
				}
				string[] array = text.Split('\n');
				for (int j = 0; j < array.Length; j++)
				{
					string text2 = array[j].Trim();
					if (text2.Length >= 2)
					{
						outp.Add(text2);
					}
				}
			}
			catch
			{
			}
		}
		foreach (Transform item in ChildrenInReadingOrder(t))
		{
			CollectLines(item, isRoot: false, outp);
		}
	}

	private static void CollectButtons(Transform t, bool isRoot, List<KeyValuePair<string, Component>> outp)
	{
		if (t == null || (!isRoot && !t.gameObject.activeSelf))
		{
			return;
		}
		Component component = (isRoot ? null : FindButton(t));
		if (component != null)
		{
			string text = FirstLabelText(t);
			if (!string.IsNullOrEmpty(text))
			{
				outp.Add(new KeyValuePair<string, Component>(text.Trim(), component));
			}
			return;
		}
		foreach (Transform item in ChildrenInReadingOrder(t))
		{
			CollectButtons(item, isRoot: false, outp);
		}
	}

	private static List<Transform> ChildrenInReadingOrder(Transform t)
	{
		List<Transform> list = new List<Transform>();
		try
		{
			for (int i = 0; i < t.childCount; i++)
			{
				list.Add(t.GetChild(i));
			}
			Component component = FindComponentNamed(t, "UITable");
			if (component != null)
			{
				object obj = component.GetType().GetField("sorted", BindingFlags.Instance | BindingFlags.Public)?.GetValue(component);
				if (obj is bool && (bool)obj)
				{
					list.Sort((Transform a, Transform b) => string.CompareOrdinal(a.name, b.name));
				}
			}
		}
		catch
		{
		}
		return list;
	}

	private static Component FindComponentNamed(Transform t, string typeName)
	{
		try
		{
			Component[] components = t.GetComponents<Component>();
			foreach (Component component in components)
			{
				if (component != null && component.GetType().Name == typeName)
				{
					return component;
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static Component FindButton(Transform t)
	{
		try
		{
			Component[] components = t.GetComponents<Component>();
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
		}
		catch
		{
		}
		return null;
	}

	private static string FirstLabelText(Transform root)
	{
		try
		{
			Stack<Transform> stack = new Stack<Transform>();
			stack.Push(root);
			while (stack.Count > 0)
			{
				Transform transform = stack.Pop();
				Component[] components = transform.GetComponents<Component>();
				foreach (Component component in components)
				{
					if (!(component == null) && !(component.GetType().Name != "UILabel"))
					{
						string text = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
						if (!string.IsNullOrEmpty(text))
						{
							return text;
						}
					}
				}
				for (int num = transform.childCount - 1; num >= 0; num--)
				{
					stack.Push(transform.GetChild(num));
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static string ResolveTitle(MonoBehaviour screen)
	{
		string result = Humanise((screen != null) ? screen.gameObject.name : null);
		try
		{
			string text = FindHeaderLabel(screen.transform, isRoot: true);
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
		}
		catch
		{
		}
		return result;
	}

	private static string FindHeaderLabel(Transform t, bool isRoot)
	{
		if (t == null)
		{
			return null;
		}
		if (!isRoot && !t.gameObject.activeSelf)
		{
			return null;
		}
		if (!isRoot && FindComponentNamed(t, "UITable") != null)
		{
			return null;
		}
		if (!isRoot && FindButton(t) != null)
		{
			return null;
		}
		string text = t.gameObject.name ?? string.Empty;
		if (text.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("Header", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			string text2 = FirstLabelText(t);
			if (!string.IsNullOrEmpty(text2))
			{
				text2 = text2.Replace("\n", " ").Trim();
				if (text2.Length > 1 && text2 == text2.ToUpperInvariant())
				{
					text2 = text2.Substring(0, 1) + text2.Substring(1).ToLowerInvariant();
				}
				if (text2.Length > 1)
				{
					return text2;
				}
			}
		}
		for (int i = 0; i < t.childCount; i++)
		{
			string text3 = FindHeaderLabel(t.GetChild(i), isRoot: false);
			if (!string.IsNullOrEmpty(text3))
			{
				return text3;
			}
		}
		return null;
	}

	private static string Humanise(string goName)
	{
		if (string.IsNullOrEmpty(goName))
		{
			return "Information";
		}
		string text = goName;
		string[] array = new string[4] { "Menu_Sub_", "Main_Sub_", "Menu_", "Main_" };
		foreach (string text2 in array)
		{
			if (text.StartsWith(text2, StringComparison.OrdinalIgnoreCase))
			{
				text = text.Substring(text2.Length);
				break;
			}
		}
		text = text.Replace('_', ' ').Trim();
		if (text.Length != 0)
		{
			return text;
		}
		return "Information";
	}

	private static Action ResolveBackInvoke(MonoBehaviour screen)
	{
		if (screen == null)
		{
			return null;
		}
		try
		{
			MethodInfo m = screen.GetType().GetMethod("Back", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
			if (m == null)
			{
				return null;
			}
			MonoBehaviour captured = screen;
			return delegate
			{
				try
				{
					m.Invoke(captured, null);
				}
				catch (Exception e)
				{
					AccessibilityUtils.LogFatalError(e);
				}
			};
		}
		catch (Exception e2)
		{
			AccessibilityUtils.LogFatalError(e2);
		}
		return null;
	}
}
