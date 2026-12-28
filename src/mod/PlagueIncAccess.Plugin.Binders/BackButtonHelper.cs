using System;
using System.Reflection;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

internal static class BackButtonHelper
{
	private static readonly string[] s_fieldNames = new string[12]
	{
		"buttonBack", "backButton", "back", "buttonExit", "exit", "buttonClose", "closeButton", "close", "buttonCancel", "cancelButton",
		"backToMenuButton", "buttonMainMenu"
	};

	public static Action ResolveClickBack(MonoBehaviour screen)
	{
		if (screen == null)
		{
			return null;
		}
		Type type = screen.GetType();
		string[] array = s_fieldNames;
		foreach (string name in array)
		{
			try
			{
				object obj = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(screen);
				if (obj == null)
				{
					continue;
				}
				object captured = obj;
				return delegate
				{
					try
					{
						NguiClick.Click(captured);
					}
					catch (Exception e)
					{
						AccessibilityUtils.LogFatalError(e);
					}
				};
			}
			catch
			{
			}
		}
		return null;
	}
}
