using System.Reflection;
using Accessibility;
using HarmonyLib;
using UnityEngine;

namespace PlagueIncAccess.HarmonyPatches;

[HarmonyPatch]
public static class ConfirmHiddenPatch
{
	private static MethodBase TargetMethod()
	{
		return SemanticPatchUtil.Find("CConfirmOverlay", "Hide");
	}

	private static void Postfix(object __instance)
	{
		AccessibilityMgr.OnSemanticOverlayHidden((MonoBehaviour)((__instance is MonoBehaviour) ? __instance : null));
	}
}
