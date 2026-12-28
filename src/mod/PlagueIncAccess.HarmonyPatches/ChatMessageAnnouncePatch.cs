using System;
using System.Collections;
using System.Reflection;
using Accessibility;
using HarmonyLib;
using PlagueIncAccess.Plugin;
using PlagueIncAccess.Plugin.Binders;

namespace PlagueIncAccess.HarmonyPatches;

// Taken as the message joins the conversation, not as the chat box draws it: more than one box can
// be listening, or none, and drawing can fail.
[HarmonyPatch]
public static class ChatMessageAnnouncePatch
{
	private static MethodBase TargetMethod()
	{
		return SemanticPatchUtil.Find("IGame", "AddChatMessage");
	}

	private static void Prefix(object __instance, out int __state)
	{
		__state = History(__instance)?.Count ?? 0;
	}

	// Runs even when the chat box throws. A muted message never joins the conversation.
	private static void Finalizer(object __instance, int __state)
	{
		try
		{
			IList history = History(__instance);
			if (history != null && history.Count > __state)
			{
				AccessibilityMgr.OnChatMessageReceived(history[history.Count - 1]);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static IList History(object game)
	{
		return ReflCache.ReadMember(game, "chatHistory") as IList;
	}
}
