using System.Collections.Generic;
using System.Reflection;
using PlagueIncAccess.Menu;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class HelpBinder : IScreenBinder
{
	private AccessibleScreen _screen;

	private MonoBehaviour _gameScreen;

	public string TargetTypeName => "CMainHelpSubScreen";

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_gameScreen = gameScreen;
		_screen = new AccessibleScreen("Help", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		AddButton("Start tutorial", "buttonTutorial", "Begins the interactive tutorial. You will be asked to confirm Yes or No.");
		AddButton("How to play", "buttonHowToPlay", "Opens the how to play guide. Arrow to the page items and press Enter to read each section.");
		if (_screen.ItemCount == 0)
		{
			CollectAnyButtons(gameScreen.transform);
		}
		AddButton("Back", "buttonBack", "Returns to the previous menu. Backspace does the same thing.");
		core.SetActiveScreen(_screen);
	}

	public void Unbind()
	{
		_screen = null;
		_gameScreen = null;
	}

	public void Refresh()
	{
	}

	private void AddButton(string label, string fieldName, string description)
	{
		Component btn = null;
		ref Component reference = ref btn;
		object obj = _gameScreen.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen);
		reference = (Component)((obj is Component) ? obj : null);
		if (!(btn == null))
		{
			_screen.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
			{
				NguiClick.Click(btn);
			})
			{
				Description = description
			});
		}
	}

	private void CollectAnyButtons(Transform root)
	{
		if (root == null)
		{
			return;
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
			foreach (Component c in components)
			{
				if (c == null)
				{
					continue;
				}
				string name = c.GetType().Name;
				if (!(name != "UIButton") || !(name != "UIImageButton"))
				{
					string label = ExtractLabel(transform) ?? c.gameObject.name;
					_screen.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
					{
						NguiClick.Click(c);
					}));
				}
			}
			for (int j = 0; j < transform.childCount; j++)
			{
				stack.Push(transform.GetChild(j));
			}
		}
		if (_screen.ItemCount == 0)
		{
			_screen.AddItem(new AccessibleItem("Help", ItemRole.StaticText));
		}
	}

	private static string ExtractLabel(Transform root)
	{
		Stack<Transform> stack = new Stack<Transform>();
		stack.Push(root);
		while (stack.Count > 0)
		{
			Transform transform = stack.Pop();
			Component component = transform.GetComponent("UILabel");
			if (component != null)
			{
				string text = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
				if (!string.IsNullOrEmpty(text))
				{
					return text.Trim();
				}
			}
			for (int i = 0; i < transform.childCount; i++)
			{
				stack.Push(transform.GetChild(i));
			}
		}
		return null;
	}
}
