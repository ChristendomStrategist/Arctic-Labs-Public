using System.Collections;
using System.Reflection;
using HarmonyLib;
using PlagueIncAccess.Plugin;
using UnityEngine;

namespace PlagueIncAccess.HarmonyPatches;

[HarmonyPatch]
public static class ChatTogglePatch
{
	private static MethodBase TargetMethod()
	{
		return SemanticPatchUtil.Find("CChatOverlay", "Toggle");
	}

	private static bool Prefix(object __instance, object[] __args)
	{
		return MpChat.AllowToggle(__instance as MonoBehaviour, __args.Length > 0 && __args[0] is bool fromMouse && fromMouse);
	}
}

[HarmonyPatch]
public static class ChatOpenedPatch
{
	private static MethodBase TargetMethod()
	{
		return SemanticPatchUtil.Find("CChatOverlay", "Open");
	}

	private static void Postfix(object __instance)
	{
		MpChat.Opened(__instance as MonoBehaviour);
	}
}

[HarmonyPatch]
public static class ChatSentPatch
{
	private static MethodBase TargetMethod()
	{
		return SemanticPatchUtil.Find("CChatOverlay", "SubmitChat");
	}

	private static void Prefix()
	{
		MpChat.Sent();
	}
}

[HarmonyPatch]
public static class ChatClosedPatch
{
	private static MethodBase TargetMethod()
	{
		return SemanticPatchUtil.Find("CChatOverlay", "Hide");
	}

	private static void Prefix(object __instance, out bool __state)
	{
		__state = ReflCache.ReadMember(__instance, "isOpen") is bool open && open;
	}

	private static void Postfix(bool __state)
	{
		if (__state)
		{
			MpChat.Closed();
		}
	}
}

// The lobby puts the text cursor in the disease name box as soon as a match is found, after which
// arrows and Enter type into it instead of moving. The name is an item in the list instead.
[HarmonyPatch]
public static class LobbyNameFocusPatch
{
	private static MethodBase TargetMethod()
	{
		return SemanticPatchUtil.Find("MultiplayerLobbyScreen", "AutoFocusTextfieldCo");
	}

	private static bool Prefix(ref IEnumerator __result)
	{
		__result = new object[0].GetEnumerator();
		return false;
	}
}
