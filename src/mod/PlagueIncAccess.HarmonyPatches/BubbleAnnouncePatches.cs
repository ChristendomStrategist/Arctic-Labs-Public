using System;
using System.Reflection;
using Accessibility;
using HarmonyLib;
using UnityEngine;

namespace PlagueIncAccess.HarmonyPatches;

[HarmonyPatch]
public static class BubbleAnnouncePatches
{
	private static MethodBase TargetMethod()
	{
		Type type = FindGameType("World");
		if (type == null)
		{
			PIALog.Info("BubbleAnnouncePatches: World type not found, skipping patch.");
			return null;
		}
		Type type2 = FindGameType("BonusIcon");
		if (type2 == null)
		{
			PIALog.Info("BubbleAnnouncePatches: BonusIcon type not found, skipping patch.");
			return null;
		}
		MethodInfo method = type.GetMethod("AddBonusIcon", BindingFlags.Instance | BindingFlags.Public, null, new Type[1] { type2 }, null);
		if (method == null)
		{
			PIALog.Info("BubbleAnnouncePatches: World.AddBonusIcon(BonusIcon) not found.");
			return null;
		}
		PIALog.Info("BubbleAnnouncePatches: hooking " + method.DeclaringType.FullName + "." + method.Name);
		return method;
	}

	private static void Postfix(MonoBehaviour __instance, object[] __args)
	{
		try
		{
			if (__args != null && __args.Length != 0 && __args[0] != null)
			{
				AccessibilityMgr.OnBonusIconSpawned(__instance, __args[0]);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static Type FindGameType(string name)
	{
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		foreach (Assembly assembly in assemblies)
		{
			Type[] types;
			try
			{
				types = assembly.GetTypes();
			}
			catch (ReflectionTypeLoadException ex)
			{
				types = ex.Types;
			}
			catch
			{
				continue;
			}
			if (types == null)
			{
				continue;
			}
			Type[] array = types;
			foreach (Type type in array)
			{
				if (type != null && type.Name == name)
				{
					return type;
				}
			}
		}
		return null;
	}
}
