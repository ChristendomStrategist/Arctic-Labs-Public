using System;
using System.Reflection;
using Accessibility;
using HarmonyLib;
using UnityEngine;

namespace PlagueIncAccess.HarmonyPatches;

[HarmonyPatch]
public static class MpSpeedMessagePatch
{
	private static string s_last;

	private static MethodBase TargetMethod()
	{
		return SemanticPatchUtil.Find("CHUDScreen", "SetButtonState");
	}

	private static void Postfix(MonoBehaviour __instance)
	{
		try
		{
			string text = CurrentMessage(__instance);
			if (text != s_last)
			{
				s_last = text;
				if (!string.IsNullOrEmpty(text))
				{
					AccessibilityMgr.OnMpAction(text, speak: true);
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static string CurrentMessage(MonoBehaviour hud)
	{
		try
		{
			object obj = ReflCache.ReadMember(hud, "mpMessage");
			Component component = (Component)((obj is Component) ? obj : null);
			if (component == null || !component.gameObject.activeInHierarchy)
			{
				return null;
			}
			string text = ReflCache.ReadMember(ReflCache.ReadMember(obj, "title"), "text") as string;
			return string.IsNullOrEmpty(text) ? null : text.Trim();
		}
		catch
		{
			return null;
		}
	}
}
