using System.Reflection;
using Accessibility;
using HarmonyLib;
using UnityEngine;

namespace PlagueIncAccess.HarmonyPatches;

[HarmonyPatch]
public static class ConfirmShownPatch
{
	private static MethodBase TargetMethod()
	{
		return SemanticPatchUtil.Find("CConfirmOverlay", "ShowLocalised");
	}

	private static void Postfix(object __instance)
	{
		AccessibilityMgr.OnSemanticOverlayShown((MonoBehaviour)((__instance is MonoBehaviour) ? __instance : null));
	}
}
