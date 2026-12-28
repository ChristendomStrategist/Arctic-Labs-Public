using System;
using System.Text;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class SettingsOverlayBinder : IScreenBinder
{
	private AccessibleScreen _screen;

	private MonoBehaviour _overlay;

	private AccessibilityCore _core;

	public string TargetTypeName => "CSettingsOverlay";

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_overlay = gameScreen;
		_screen = new AccessibleScreen("Settings confirmation", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		string text = FindText("Text_Header");
		string text2 = FindText("Text_Timer_Content");
		string text3 = FindText("Text_Time");
		string text4 = JoinNonEmpty(text, text2, text3);
		if (!string.IsNullOrEmpty(text4))
		{
			_screen.AddItem(new AccessibleItem(text4, ItemRole.StaticText));
		}
		GameObject gameObject = FindChild("Button_Action_A");
		string textA = ((gameObject != null) ? ReadLabel(gameObject) : null) ?? "Confirm";
		if (gameObject != null)
		{
			GameObject cap = gameObject;
			_screen.AddItem(new AccessibleItem(textA, ItemRole.Button, delegate
			{
				ClickAndAnnounce(cap, textA);
			}));
		}
		GameObject gameObject2 = FindChild("Button_Action_B");
		string textB = ((gameObject2 != null) ? ReadLabel(gameObject2) : null) ?? "Cancel";
		if (gameObject2 != null)
		{
			GameObject cap2 = gameObject2;
			_screen.AddItem(new AccessibleItem(textB, ItemRole.Button, delegate
			{
				ClickAndAnnounce(cap2, textB);
			}));
		}
		if (gameObject2 != null)
		{
			GameObject cap3 = gameObject2;
			_screen.BackAction = delegate
			{
				ClickAndAnnounce(cap3, textB);
			};
		}
		core.SetActiveScreen(_screen);
		StringBuilder stringBuilder = new StringBuilder();
		if (!string.IsNullOrEmpty(text4))
		{
			stringBuilder.Append(text4);
			stringBuilder.Append(". ");
		}
		stringBuilder.Append(textA);
		stringBuilder.Append(" or ");
		stringBuilder.Append(textB);
		stringBuilder.Append(". Arrow keys to navigate, Enter to choose.");
		core.Output(stringBuilder.ToString(), SpeechPriority.Critical, null, interrupt: true);
		PIALog.Info("SettingsOverlayBinder bound. A='" + textA + "' B='" + textB + "'");
	}

	public void Unbind()
	{
		_screen = null;
		_overlay = null;
		_core = null;
	}

	public void Refresh()
	{
	}

	private void ClickAndAnnounce(GameObject button, string label)
	{
		try
		{
			NguiClick.Click(button);
			PIALog.Info("SettingsOverlayBinder: clicked " + label);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private GameObject FindChild(string name)
	{
		try
		{
			return (_overlay == null) ? null : FindDescendant(_overlay.transform, name);
		}
		catch
		{
			return null;
		}
	}

	private static GameObject FindDescendant(Transform root, string name)
	{
		if (root == null)
		{
			return null;
		}
		for (int i = 0; i < root.childCount; i++)
		{
			Transform child = root.GetChild(i);
			if (!(child == null))
			{
				if (child.gameObject.name == name)
				{
					return child.gameObject;
				}
				GameObject gameObject = FindDescendant(child, name);
				if (gameObject != null)
				{
					return gameObject;
				}
			}
		}
		return null;
	}

	private string FindText(string goName)
	{
		GameObject gameObject = FindChild(goName);
		if (!(gameObject != null))
		{
			return null;
		}
		return ReadLabel(gameObject);
	}

	private static string ReadLabel(GameObject go)
	{
		try
		{
			Component[] componentsInChildren = go.GetComponentsInChildren<Component>(includeInactive: true);
			foreach (Component component in componentsInChildren)
			{
				if (!(component == null) && !(component.GetType().Name != "UILabel"))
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
		return null;
	}

	private static string JoinNonEmpty(params string[] parts)
	{
		StringBuilder stringBuilder = new StringBuilder();
		foreach (string value in parts)
		{
			if (!string.IsNullOrEmpty(value))
			{
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append(". ");
				}
				stringBuilder.Append(value);
			}
		}
		return stringBuilder.ToString();
	}
}
