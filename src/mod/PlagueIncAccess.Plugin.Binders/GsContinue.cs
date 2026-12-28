using System;
using System.Reflection;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

internal static class GsContinue
{
	public static Action ResolveContinue(MonoBehaviour subScreen)
	{
		if (subScreen == null)
		{
			return null;
		}
		MonoBehaviour cgs = ResolveCgsScreen(subScreen);
		if (cgs == null)
		{
			return null;
		}
		MethodInfo onClickNext = cgs.GetType().GetMethod("OnClickNext", BindingFlags.Instance | BindingFlags.Public);
		if (onClickNext == null)
		{
			return null;
		}
		return delegate
		{
			try
			{
				onClickNext.Invoke(cgs, null);
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		};
	}

	public static MonoBehaviour ResolveCgsScreen(MonoBehaviour subScreen)
	{
		if (subScreen == null)
		{
			return null;
		}
		try
		{
			object obj = (subScreen.GetType().GetField("gameSetupScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ?? subScreen.GetType().GetField("cgsScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))?.GetValue(subScreen);
			return (MonoBehaviour)((obj is MonoBehaviour) ? obj : null);
		}
		catch
		{
			return null;
		}
	}
}
