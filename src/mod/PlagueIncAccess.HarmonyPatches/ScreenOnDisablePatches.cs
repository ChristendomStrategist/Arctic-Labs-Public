using System;
using System.Collections.Generic;
using System.Reflection;
using Accessibility;
using HarmonyLib;
using UnityEngine;

namespace PlagueIncAccess.HarmonyPatches;

[HarmonyPatch]
public static class ScreenOnDisablePatches
{
	private static IEnumerable<MethodBase> TargetMethods()
	{
		return PanelLifecycle.Find("OnDisable");
	}

	private static void Postfix(MonoBehaviour __instance)
	{
		try
		{
			AccessibilityMgr.OnScreenSetActive(__instance, active: false);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}
}
