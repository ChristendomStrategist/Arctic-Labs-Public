using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using PlagueIncAccess.Menu;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class EvolutionHistoryBinder : IScreenBinder
{
	private readonly string _typeName;

	private AccessibleScreen _screen;

	public string TargetTypeName => _typeName;

	public EvolutionHistoryBinder(string typeName)
	{
		_typeName = typeName;
	}

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_screen = new AccessibleScreen("Evolution history", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		_screen.BackAction = BackButtonHelper.ResolveClickBack(gameScreen);
		BuildItems(gameScreen);
		core.SetActiveScreen(_screen);
		core.Output("Evolution history. " + _screen.ItemCount + " entries.");
	}

	public void Refresh()
	{
	}

	public void Unbind()
	{
		_screen = null;
	}

	private void BuildItems(MonoBehaviour gameScreen)
	{
		IList list = null;
		try
		{
			FieldInfo[] fields = gameScreen.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (FieldInfo fieldInfo in fields)
			{
				object value;
				try
				{
					value = fieldInfo.GetValue(gameScreen);
				}
				catch
				{
					continue;
				}
				if (value is IList { Count: >0 } list2 && (list == null || list2.Count > list.Count))
				{
					list = list2;
					_ = fieldInfo.Name;
				}
			}
		}
		catch
		{
		}
		if (list != null && list.Count > 0)
		{
			int lastDay = 0;
			{
				foreach (object item in list)
				{
					if (item != null)
					{
						string label = ExtractTechLabel(item, ref lastDay);
						_screen.AddItem(new AccessibleItem(label, ItemRole.ListItem));
					}
				}
				return;
			}
		}
		List<string> list3 = new List<string>();
		CollectLabelText(gameScreen.transform, list3);
		foreach (string item2 in list3)
		{
			if (!string.IsNullOrEmpty(item2))
			{
				_screen.AddItem(new AccessibleItem(item2, ItemRole.ListItem));
			}
		}
		if (_screen.ItemCount == 0)
		{
			_screen.AddItem(new AccessibleItem("No evolutions recorded yet. Spend DNA on the Disease screen to fill this list.", ItemRole.StaticText));
		}
	}

	private static string ExtractTechLabel(object entry, ref int lastDay)
	{
		Type type = entry.GetType();
		string text = null;
		int num = 0;
		int num2 = 0;
		bool flag = false;
		try
		{
			text = type.GetField("name", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(entry) as string;
		}
		catch
		{
		}
		if (string.IsNullOrEmpty(text))
		{
			FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (FieldInfo fieldInfo in fields)
			{
				object value;
				try
				{
					value = fieldInfo.GetValue(entry);
				}
				catch
				{
					continue;
				}
				if (value == null)
				{
					continue;
				}
				FieldInfo field = value.GetType().GetField("name", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (field != null)
				{
					string text2 = field.GetValue(value) as string;
					if (!string.IsNullOrEmpty(text2))
					{
						text = text2;
						break;
					}
				}
			}
		}
		try
		{
			num = Convert.ToInt32(type.GetField("day", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(entry) ?? ((object)0));
		}
		catch
		{
		}
		try
		{
			num2 = Convert.ToInt32(type.GetField("cost", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(entry) ?? ((object)0));
		}
		catch
		{
		}
		try
		{
			if ((type.GetField("devolved", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(entry) ?? type.GetField("devolve", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(entry)) is bool flag2)
			{
				flag = flag2;
			}
		}
		catch
		{
		}
		if (string.IsNullOrEmpty(text))
		{
			text = entry.ToString();
		}
		if (num > 0)
		{
			lastDay = num;
		}
		string text3 = (flag ? "Devolved" : "Evolved");
		if (num > 0 && num2 > 0)
		{
			return $"Day {num}: {text3} {text} for {num2} DNA";
		}
		if (num > 0)
		{
			return $"Day {num}: {text3} {text}";
		}
		return text3 + " " + text;
	}

	private static void CollectLabelText(Transform root, List<string> result)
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
			if (!transform.gameObject.activeInHierarchy)
			{
				continue;
			}
			Component component = transform.GetComponent("UILabel");
			if (component != null)
			{
				string text = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
				if (!string.IsNullOrEmpty(text))
				{
					result.Add(text);
				}
			}
			for (int i = 0; i < transform.childCount; i++)
			{
				stack.Push(transform.GetChild(i));
			}
		}
	}
}
