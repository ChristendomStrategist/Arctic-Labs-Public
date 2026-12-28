using System;
using System.Collections.Generic;
using System.Reflection;
using Accessibility;
using HarmonyLib;
using UnityEngine;

namespace PlagueIncAccess.HarmonyPatches;

[HarmonyPatch]
public static class ScreenOnEnablePatches
{
	private static IEnumerable<MethodBase> TargetMethods()
	{
		return PanelLifecycle.Find("OnEnable");
	}

	private static void Postfix(MonoBehaviour __instance)
	{
		try
		{
			AccessibilityMgr.OnScreenSetActive(__instance, active: true);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}
}
