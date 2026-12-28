using System;
using System.Collections.Generic;
using System.Reflection;
using Accessibility;
using HarmonyLib;
using PlagueIncAccess.Plugin.Binders;

namespace PlagueIncAccess.HarmonyPatches;

[HarmonyPatch]
public static class MpEventAnnouncePatches
{
	private static List<MethodBase> s_targets;

	private static IEnumerable<MethodBase> TargetMethods()
	{
		if (s_targets != null)
		{
			return s_targets;
		}
		List<MethodBase> list = new List<MethodBase>();
		Type type = TypeCache.Resolve("MultiplayerEventsPopup");
		if (type == null)
		{
			PIALog.Info("MpEventAnnouncePatches: MultiplayerEventsPopup type not found (DLC not installed?), skipping patch.");
			return list;
		}
		MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public);
		foreach (MethodInfo methodInfo in methods)
		{
			if (methodInfo.Name == "SendPopupMessage")
			{
				list.Add(methodInfo);
				PIALog.Info("MpEventAnnouncePatches: hooking SendPopupMessage with " + methodInfo.GetParameters().Length + " parameter(s).");
			}
		}
		if (list.Count == 0)
		{
			PIALog.Info("MpEventAnnouncePatches: SendPopupMessage not found.");
		}
		s_targets = list;
		return list;
	}

	private static void Postfix(object[] __args)
	{
		try
		{
			if (__args == null || __args.Length == 0)
			{
				return;
			}
			if (__args.Length == 1)
			{
				AccessibilityMgr.OnMpEventReceived(__args[0]);
				return;
			}
			string a = ((__args.Length > 1) ? (__args[1] as string) : null);
			string b = ((__args.Length > 3) ? (__args[3] as string) : null);
			string text = JoinNonEmpty(a, b);
			if (!string.IsNullOrEmpty(text))
			{
				AccessibilityMgr.OnMpAction(text, speak: true);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static string JoinNonEmpty(string a, string b)
	{
		if (string.IsNullOrEmpty(a))
		{
			return b;
		}
		if (string.IsNullOrEmpty(b))
		{
			return a;
		}
		return a + ". " + b;
	}
}
