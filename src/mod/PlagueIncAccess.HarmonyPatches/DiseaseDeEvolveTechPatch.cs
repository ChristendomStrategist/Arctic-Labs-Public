using System;
using System.Reflection;
using Accessibility;
using HarmonyLib;
using UnityEngine;

namespace PlagueIncAccess.HarmonyPatches;

[HarmonyPatch]
public static class DiseaseDeEvolveTechPatch
{
	private static MethodBase TargetMethod()
	{
		Type type = FindGameType("Disease");
		if (type == null)
		{
			return null;
		}
		MethodInfo methodInfo = null;
		MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public);
		foreach (MethodInfo methodInfo2 in methods)
		{
			if (!(methodInfo2.Name != "DeEvolveTech"))
			{
				ParameterInfo[] parameters = methodInfo2.GetParameters();
				if (parameters.Length == 2 && !parameters[0].ParameterType.IsValueType && !(parameters[1].ParameterType != typeof(bool)))
				{
					methodInfo = methodInfo2;
					break;
				}
			}
		}
		if (methodInfo == null)
		{
			PIALog.Info("DiseaseDeEvolveTechPatch: DeEvolveTech(Technology, bool) not found — patch skipped.");
			throw new InvalidOperationException("DeEvolveTech target not found — patch skipped, other patches continue.");
		}
		PIALog.Info("DiseaseDeEvolveTechPatch: hooking " + methodInfo.DeclaringType.FullName + "." + methodInfo.Name);
		return methodInfo;
	}

	private static void Postfix(MonoBehaviour __instance, object[] __args)
	{
		try
		{
			if (__args != null && __args.Length != 0 && __args[0] != null)
			{
				AccessibilityMgr.OnDiseaseTechChanged(__instance, __args[0], devolve: true);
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
