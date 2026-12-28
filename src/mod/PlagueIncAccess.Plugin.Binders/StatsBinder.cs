using System.Reflection;
using PlagueIncAccess.Menu;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class StatsBinder : IScreenBinder
{
	private AccessibilityCore _core;

	private MonoBehaviour _gameScreen;

	private AccessibleScreen _screen;

	public string TargetTypeName => "CMainStatsSubScreen";

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_gameScreen = gameScreen;
		_screen = new AccessibleScreen("Stats", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		Rebuild();
		core.SetActiveScreen(_screen);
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
	}

	private void Rebuild()
	{
		if (_screen == null || _gameScreen == null)
		{
			return;
		}
		_screen.ClearItems();
		_screen.AddItem(new AccessibleItem("Filter", ItemRole.GroupHeader));
		AddToggleItem("Single Player", "toggleSP");
		AddToggleItem("Versus", "toggleVS");
		AddToggleItem("Coop", "toggleCoop");
		AddToggleItem("Global", "toggleGlobal");
		_screen.AddItem(new AccessibleItem("Statistics", ItemRole.GroupHeader));
		object obj = _gameScreen.GetType().GetField("statsTable", BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen);
		Component component = (Component)((obj is Component) ? obj : null);
		if (!(component != null))
		{
			return;
		}
		int num = 0;
		foreach (Transform item2 in component.transform)
		{
			if (item2 == null || !item2.gameObject.activeInHierarchy)
			{
				continue;
			}
			Component component2 = item2.GetComponent("CStatsObject");
			if (!(component2 == null))
			{
				string text = ReadLabel(component2, "stat");
				string value = ReadLabel(component2, "value");
				if (!string.IsNullOrEmpty(text) || !string.IsNullOrEmpty(value))
				{
					AccessibleItem item = new AccessibleItem(text ?? "Stat", ItemRole.StaticText)
					{
						Value = value
					};
					_screen.AddItem(item);
					num++;
				}
			}
		}
		if (num == 0)
		{
			_screen.AddItem(new AccessibleItem("No stats available.", ItemRole.StaticText));
		}
	}

	private void AddToggleItem(string label, string fieldName)
	{
		Component toggle = null;
		ref Component reference = ref toggle;
		object obj = _gameScreen.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen);
		reference = (Component)((obj is Component) ? obj : null);
		if (toggle == null)
		{
			return;
		}
		AccessibleItem item = new AccessibleItem(label, ItemRole.Button, delegate
		{
			try
			{
				toggle.GetType().GetProperty("value")?.SetValue(toggle, true, null);
			}
			catch
			{
			}
			Rebuild();
		})
		{
			ValueProvider = LiveStatus
		};
		_screen.AddItem(item);
		string LiveStatus()
		{
			try
			{
				object obj3 = toggle.GetType().GetProperty("value")?.GetValue(toggle, null);
				bool flag = false;
				int num;
				if (obj3 is bool)
				{
					flag = (bool)obj3;
					num = 1;
				}
				else
				{
					num = 0;
				}
				return (((uint)num & (flag ? 1u : 0u)) != 0) ? "selected" : null;
			}
			catch
			{
				return null;
			}
		}
	}

	private static string ReadLabel(object obj, string fieldName)
	{
		if (obj == null)
		{
			return null;
		}
		try
		{
			object obj2 = obj.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
			Component component = (Component)((obj2 is Component) ? obj2 : null);
			if (component == null)
			{
				return null;
			}
			return component.GetType().GetProperty("text")?.GetValue(component, null) as string;
		}
		catch
		{
			return null;
		}
	}
}
