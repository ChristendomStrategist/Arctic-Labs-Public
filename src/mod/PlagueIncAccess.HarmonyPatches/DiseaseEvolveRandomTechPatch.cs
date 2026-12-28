using System;
using System.Reflection;
using Accessibility;
using HarmonyLib;

namespace PlagueIncAccess.HarmonyPatches;

[HarmonyPatch]
public static class DiseaseEvolveRandomTechPatch
{
	private static MethodBase TargetMethod()
	{
		Type type = FindGameType("Disease");
		if (type == null)
		{
			PIALog.Info("DiseaseEvolveRandomTechPatch: Disease type not found.");
			return null;
		}
		MethodInfo methodInfo = null;
		MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public);
		foreach (MethodInfo methodInfo2 in methods)
		{
			if (!(methodInfo2.Name != "EvolveRandomTech"))
			{
				ParameterInfo[] parameters = methodInfo2.GetParameters();
				if (parameters.Length == 1 && parameters[0].ParameterType == typeof(string[]))
				{
					methodInfo = methodInfo2;
					break;
				}
			}
		}
		if (methodInfo == null)
		{
			PIALog.Info("DiseaseEvolveRandomTechPatch: EvolveRandomTech(string[]) not found.");
			throw new InvalidOperationException("EvolveRandomTech(string[]) target not found — patch skipped.");
		}
		PIALog.Info("DiseaseEvolveRandomTechPatch: hooking " + methodInfo.DeclaringType.FullName + "." + methodInfo.Name + "(string[])");
		return methodInfo;
	}

	private static void Postfix(object __result)
	{
		try
		{
			if (__result != null)
			{
				AccessibilityMgr.OnRandomMutation(__result);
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
