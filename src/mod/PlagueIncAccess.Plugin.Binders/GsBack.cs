using System;
using System.Reflection;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

internal static class GsBack
{
	public static Action ResolveBack(MonoBehaviour subScreen)
	{
		if (subScreen == null)
		{
			return null;
		}
		MonoBehaviour cgs = GsContinue.ResolveCgsScreen(subScreen);
		if (cgs == null)
		{
			return null;
		}
		MethodInfo m = cgs.GetType().GetMethod("OnClickPrevious", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ?? cgs.GetType().GetMethod("OnClickBack", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		if (m == null)
		{
			return null;
		}
		return delegate
		{
			try
			{
				m.Invoke(cgs, null);
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		};
	}
}
