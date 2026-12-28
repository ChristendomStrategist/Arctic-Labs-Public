using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using PlagueIncAccess.Plugin.Binders;
using PlagueIncAccess.ScenarioCreator;
using UnityEngine;

namespace PlagueIncAccess.HarmonyPatches;

[HarmonyPatch]
public static class SCModalPatches
{
	private static List<MethodBase> s_targets;

	private static IEnumerable<MethodBase> TargetMethods()
	{
		if (s_targets != null)
		{
			return s_targets;
		}
		List<MethodBase> list = new List<MethodBase>();
		Type type = TypeCache.Resolve("ModalMessageBox");
		if (type == null)
		{
			PIALog.Info("SCModalPatches: ModalMessageBox not found, skipping (not the Scenario Creator?).");
			return list;
		}
		try
		{
			MethodInfo method = type.GetMethod("EnableModal", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { typeof(bool) }, null);
			if (method != null)
			{
				list.Add(method);
			}
		}
		catch (Exception ex)
		{
			PIALog.Info("SCModalPatches: lookup failed: " + ex.Message);
		}
		PIALog.Info("SCModalPatches: hooking " + list.Count + " modal method(s).");
		s_targets = list;
		return list;
	}

	private static void Postfix(object __instance, bool state)
	{
		try
		{
			MonoBehaviour monoBehaviour = (MonoBehaviour)((__instance is MonoBehaviour) ? __instance : null);
			if (!(monoBehaviour == null))
			{
				if (state)
				{
					SCScreenRouter.OnModalShown(monoBehaviour);
				}
				else
				{
					SCScreenRouter.OnModalHidden(monoBehaviour);
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}
}
