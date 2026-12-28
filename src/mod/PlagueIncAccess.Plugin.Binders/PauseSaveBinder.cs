using System;
using System.Collections.Generic;
using System.Reflection;
using PlagueIncAccess.Menu;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class PauseSaveBinder : IScreenBinder
{
	private AccessibleScreen _screen;

	public string TargetTypeName => "CPauseSaveSubScreen";

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_screen = new AccessibleScreen("Save game", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		_screen.BackAction = BackButtonHelper.ResolveClickBack(gameScreen);
		HashSet<object> seen = new HashSet<object>();
		CollectButtonsBeneath(gameScreen.transform, seen);
		MethodInfo confirm = gameScreen.GetType().GetMethod("OnClickConfirm", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		if (confirm != null)
		{
			_screen.AddItem(new AccessibleItem("Save game", ItemRole.Button, delegate
			{
				try
				{
					confirm.Invoke(gameScreen, null);
				}
				catch (Exception e)
				{
					AccessibilityUtils.LogFatalError(e);
				}
			}));
		}
		if (_screen.ItemCount == 0)
		{
			_screen.AddItem(new AccessibleItem("Save game panel.", ItemRole.StaticText));
		}
		core.SetActiveScreen(_screen);
		core.Output("Save game. " + _screen.ItemCount + " options.");
	}

	public void Refresh()
	{
	}

	public void Unbind()
	{
		_screen = null;
	}

	private void CollectButtonsBeneath(Transform root, HashSet<object> seen)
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
			Component[] components = transform.GetComponents<Component>();
			foreach (Component component in components)
			{
				if (component == null)
				{
					continue;
				}
				string name = component.GetType().Name;
				if ((!(name != "UIButton") || !(name != "UIImageButton")) && !seen.Contains(component))
				{
					seen.Add(component);
					string label = ExtractLabelText(transform) ?? component.gameObject.name;
					Component captured = component;
					_screen.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
					{
						NguiClick.Click(captured);
					}));
				}
			}
			for (int j = 0; j < transform.childCount; j++)
			{
				stack.Push(transform.GetChild(j));
			}
		}
	}

	private static string ExtractLabelText(Transform root)
	{
		Component component = root.GetComponent("UILabel");
		if (component != null)
		{
			string text = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
		}
		Stack<Transform> stack = new Stack<Transform>();
		for (int i = 0; i < root.childCount; i++)
		{
			stack.Push(root.GetChild(i));
		}
		while (stack.Count > 0)
		{
			Transform transform = stack.Pop();
			Component component2 = transform.GetComponent("UILabel");
			if (component2 != null)
			{
				string text2 = component2.GetType().GetProperty("text")?.GetValue(component2, null) as string;
				if (!string.IsNullOrEmpty(text2))
				{
					return text2;
				}
			}
			for (int j = 0; j < transform.childCount; j++)
			{
				stack.Push(transform.GetChild(j));
			}
		}
		return null;
	}
}
