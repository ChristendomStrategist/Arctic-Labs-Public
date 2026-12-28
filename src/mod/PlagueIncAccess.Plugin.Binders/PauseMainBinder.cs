using System.Reflection;
using PlagueIncAccess.Menu;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class PauseMainBinder : IScreenBinder
{
	private AccessibleScreen _screen;

	private MonoBehaviour _gameScreen;

	public string TargetTypeName => "CPauseMainSubScreen";

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_gameScreen = gameScreen;
		_screen = new AccessibleScreen("Pause", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		AddButton("Save", "buttonSave");
		AddButton("Load", "buttonLoad");
		AddButton("Restart", "buttonRestart");
		AddButton("Quit to menu", "buttonQuit");
		core.SetActiveScreen(_screen);
	}

	public void Refresh()
	{
	}

	public void Unbind()
	{
		_screen = null;
		_gameScreen = null;
	}

	private void AddButton(string label, string fieldName)
	{
		Component btn = null;
		ref Component reference = ref btn;
		object obj = _gameScreen.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen);
		reference = (Component)((obj is Component) ? obj : null);
		if (btn == null)
		{
			return;
		}
		AccessibleItem accessibleItem = new AccessibleItem(label, ItemRole.Button, delegate
		{
			NguiClick.Click(btn);
		})
		{
			ValueProvider = delegate
			{
				try
				{
					object obj2 = btn.GetType().GetProperty("isEnabled")?.GetValue(btn, null);
					if (obj2 is bool && !(bool)obj2)
					{
						return "disabled";
					}
				}
				catch
				{
				}
				return (string)null;
			}
		};
		try
		{
			if (btn.GetType().GetProperty("isEnabled")?.GetValue(btn, null) is bool flag)
			{
				accessibleItem.IsDisabled = !flag;
			}
		}
		catch
		{
		}
		_screen.AddItem(accessibleItem);
	}
}
