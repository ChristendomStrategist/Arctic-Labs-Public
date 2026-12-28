using System;
using System.Reflection;
using System.Text;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class ResultScreenBinder : IScreenBinder
{
	private AccessibleScreen _screen;

	private MonoBehaviour _target;

	public string TargetTypeName => "CResultScreen";

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		PIALog.Info("ResultScreenBinder.Bind: entered. Game type: " + ((gameScreen != null) ? gameScreen.GetType().FullName : "<null>"));
		_target = gameScreen;
		_screen = new AccessibleScreen("Game Over", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		string text = ReadLabel("resultTitle") ?? "Game over";
		string text2 = ReadLabel("resultDescription") ?? "";
		PIALog.Info("ResultScreenBinder.Bind: read labels title='" + text + "' desc='" + text2 + "'");
		_screen.AddItem(new AccessibleItem(JoinNonEmpty(text, text2), ItemRole.StaticText));
		Component contButton = ResolveField<Component>("continueButton");
		if (contButton != null)
		{
			_screen.AddItem(new AccessibleItem("Continue to stats", ItemRole.Button, delegate
			{
				try
				{
					NguiClick.Click(contButton);
				}
				catch (Exception e)
				{
					AccessibilityUtils.LogFatalError(e);
				}
			}));
		}
		else
		{
			_screen.AddItem(new AccessibleItem("Continue to stats", ItemRole.Button, delegate
			{
				try
				{
					gameScreen.GetType().GetMethod("GoToEndScreen", BindingFlags.Instance | BindingFlags.Public)?.Invoke(gameScreen, null);
				}
				catch (Exception e2)
				{
					AccessibilityUtils.LogFatalError(e2);
				}
			}));
		}
		core.SetActiveScreen(_screen);
		string text3 = GameRef.Sentence(text, text2, "Down then Enter goes on to the statistics");
		core.Output(text3, SpeechPriority.Critical, null, interrupt: true);
		PIALog.Info("ResultScreenBinder bound. Title='" + text + "' Desc='" + text2 + "'");
	}

	public void Unbind()
	{
		_screen = null;
		_target = null;
	}

	public void Refresh()
	{
	}

	private T ResolveField<T>(string name) where T : class
	{
		try
		{
			return _target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_target) as T;
		}
		catch
		{
			return null;
		}
	}

	private string ReadLabel(string fieldName)
	{
		try
		{
			object obj = _target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_target);
			Component component = (Component)((obj is Component) ? obj : null);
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
