using System;
using System.Reflection;
using PlagueIncAccess.Plugin.Binders;

namespace PlagueIncAccess.HarmonyPatches;

internal static class SemanticPatchUtil
{
	internal static MethodBase Find(string typeName, string methodName)
	{
		Type type = TypeCache.Resolve(typeName);
		if (type == null)
		{
			PIALog.Info("OverlaySemanticPatches: " + typeName + " not found, skipping " + methodName + " hook.");
			return null;
		}
		MethodInfo method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		if (method == null)
		{
			PIALog.Info("OverlaySemanticPatches: " + typeName + "." + methodName + " not found, skipping.");
		}
		else
		{
			PIALog.Info("OverlaySemanticPatches: hooking " + typeName + "." + methodName);
		}
		return method;
	}
}
