using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class HowToPlayBinder : IScreenBinder
{
	private AccessibilityCore _core;

	private MonoBehaviour _gameScreen;

	private AccessibleScreen _screen;

	private int _lineCount;

	private int _sectionCount;

	private readonly string _title;

	public string TargetTypeName { get; }

	public HowToPlayBinder(string typeName = "CMainHowToPlaySubScreen", string title = "How to play")
	{
		TargetTypeName = typeName;
		_title = title;
	}

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_gameScreen = gameScreen;
		_screen = new AccessibleScreen(_title, core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		_screen.Context.Bind(104, LogicalAction.NextGroup);
		_screen.Context.BindShift(104, LogicalAction.PrevGroup);
		_screen.Context.Bind(278, LogicalAction.MoveFirst);
		_screen.Context.Bind(279, LogicalAction.MoveLast);
		Rebuild();
		core.SetActiveScreen(_screen);
		_core.Output(_title + ", " + _lineCount + " lines in " + _sectionCount + " sections. Up and Down read it line by line. H moves to the next section, Shift H the previous. Home and End jump to the start and end. Escape leaves.", SpeechPriority.UI, null, interrupt: true);
	}

	private void Rebuild()
	{
		if (_screen == null || _gameScreen == null)
		{
			return;
		}
		_screen.ClearItems();
		HashSet<string> hashSet = SectionTitles();
		List<string> list = CollectVisibleLines(ContentRoot());
		_lineCount = list.Count;
		_sectionCount = 0;
		if (list.Count == 0)
		{
			_screen.AddItem(new AccessibleItem("The guide text could not be read on this screen.", ItemRole.StaticText));
			return;
		}
		int num = 0;
		foreach (string item in list)
		{
			if (hashSet.Contains(item))
			{
				num++;
			}
		}
		bool flag = num > 0 && num < list.Count;
		string group = "How to play";
		foreach (string item2 in list)
		{
			if (flag && hashSet.Contains(item2))
			{
				group = item2;
				_sectionCount++;
				_screen.AddItem(new AccessibleItem(item2, ItemRole.GroupHeader)
				{
					Group = group
				});
			}
			else
			{
				_screen.AddItem(new AccessibleItem(item2, ItemRole.StaticText)
				{
					Group = group
				});
			}
		}
		if (_screen.HasFocusableItem())
		{
			return;
		}
		_screen.ClearItems();
		foreach (string item3 in list)
		{
			_screen.AddItem(new AccessibleItem(item3, ItemRole.StaticText));
		}
		_sectionCount = 0;
	}

	private HashSet<string> SectionTitles()
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		try
		{
			if (!(_gameScreen.GetType().GetField("buttons", BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen) is IList list))
			{
				return hashSet;
			}
			foreach (object item in list)
			{
				Component component = (Component)((item is Component) ? item : null);
				if (component == null)
				{
					continue;
				}
				foreach (string item2 in CollectVisibleLines(component.transform))
				{
					hashSet.Add(item2);
				}
			}
		}
		catch
		{
		}
		return hashSet;
	}

	public void Refresh()
	{
	}

	public void Unbind()
	{
		_screen = null;
		_gameScreen = null;
		_core = null;
	}

	private Transform ContentRoot()
	{
		try
		{
			object obj = _gameScreen.GetType().GetField("dragPanel", BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen);
			Component component = (Component)((obj is Component) ? obj : null);
			if (component != null)
			{
				return component.transform;
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		try
		{
			Stack<Transform> stack = new Stack<Transform>();
			stack.Push(_gameScreen.transform);
			while (stack.Count > 0)
			{
				Transform transform = stack.Pop();
				Component[] components = transform.GetComponents<Component>();
				foreach (Component component2 in components)
				{
					if (component2 != null && component2.GetType().Name == "UIDraggablePanel")
					{
						return transform;
					}
				}
				for (int num = transform.childCount - 1; num >= 0; num--)
				{
					stack.Push(transform.GetChild(num));
				}
			}
		}
		catch (Exception e2)
		{
			AccessibilityUtils.LogFatalError(e2);
		}
		return _gameScreen.transform;
	}

	private static List<string> CollectVisibleLines(Transform root)
	{
		List<string> list = new List<string>();
		if (root == null)
		{
			return list;
		}
		Stack<Transform> stack = new Stack<Transform>();
		stack.Push(root);
		bool flag = true;
		while (stack.Count > 0)
		{
			Transform transform = stack.Pop();
			if (!flag && !transform.gameObject.activeSelf)
			{
				continue;
			}
			flag = false;
			Component[] components = transform.GetComponents<Component>();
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
							list.Add(text2);
						}
					}
				}
				catch
				{
				}
			}
			for (int num = transform.childCount - 1; num >= 0; num--)
			{
				stack.Push(transform.GetChild(num));
			}
		}
		return list;
	}
}
