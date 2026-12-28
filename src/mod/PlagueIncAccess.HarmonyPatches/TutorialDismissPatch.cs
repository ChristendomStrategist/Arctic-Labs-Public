using System;
using System.Reflection;
using Accessibility;
using HarmonyLib;
using UnityEngine;

namespace PlagueIncAccess.HarmonyPatches;

[HarmonyPatch]
public static class TutorialDismissPatch
{
	private static MethodBase TargetMethod()
	{
		return SemanticPatchUtil.Find("TutorialPopupOverlay", "DoClick");
	}

	private static void Prefix(MonoBehaviour __instance)
	{
		try
		{
			AccessibilityMgr.OnTutorialPopupDismissed(__instance);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}
}
