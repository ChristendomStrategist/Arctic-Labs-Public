using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using PlagueIncAccess.Plugin.Binders;
using PlagueIncAccess.ScenarioCreator;

namespace PlagueIncAccess.HarmonyPatches;

[HarmonyPatch]
public static class SCUIManagerPatches
{
	private static IEnumerable<MethodBase> TargetMethods()
	{
		List<MethodBase> list = new List<MethodBase>();
		Type type = TypeCache.Resolve("CUIManager");
		if (type == null)
		{
			PIALog.Info("SCUIManagerPatches: CUIManager not found, skipping (not the Scenario Creator?).");
			return list;
		}
		string[] array = new string[5] { "SetActiveScreen", "SetInitialScreen", "ShowOverlay", "HideOverlay", "CloseOverlay" };
		foreach (string text in array)
		{
			try
			{
				MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				foreach (MethodInfo methodInfo in methods)
				{
					if (methodInfo.Name == text && !methodInfo.IsAbstract && !list.Contains(methodInfo))
					{
						list.Add(methodInfo);
					}
				}
			}
			catch (Exception ex)
			{
				PIALog.Info("SCUIManagerPatches: lookup of " + text + " failed: " + ex.Message);
			}
		}
		PIALog.Info("SCUIManagerPatches: hooking " + list.Count + " CUIManager method(s).");
		return list;
	}

	private static void Postfix(MethodBase __originalMethod)
	{
		try
		{
			SCScreenRouter.OnScreenChanged(__originalMethod.Name);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}
}
