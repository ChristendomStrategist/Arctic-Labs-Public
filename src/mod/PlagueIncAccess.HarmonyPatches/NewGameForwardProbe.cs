using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using HarmonyLib;

namespace PlagueIncAccess.HarmonyPatches;

[HarmonyPatch]
public static class NewGameForwardProbe
{
	private static IEnumerable<MethodBase> TargetMethods()
	{
		List<MethodBase> list = new List<MethodBase>();
		Type type = FindGameType("CMainNewSubScreen");
		if (type == null)
		{
			PIALog.Info("NewGameForwardProbe: CMainNewSubScreen not found, skipping patch.");
			return list;
		}
		try
		{
			MethodInfo method = type.GetMethod("Forward", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
			if (method != null)
			{
				list.Add(method);
			}
			MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo in methods)
			{
				if (methodInfo.Name == "SetGameType" && methodInfo.GetParameters().Length == 1)
				{
					list.Add(methodInfo);
					break;
				}
			}
		}
		catch (Exception ex)
		{
			PIALog.Info("NewGameForwardProbe: target lookup failed: " + ex.Message);
		}
		PIALog.Info("NewGameForwardProbe: hooking " + list.Count + " method(s) on CMainNewSubScreen.");
		return list;
	}

	private static void Prefix(MethodBase __originalMethod, object[] __args)
	{
		try
		{
			string text = ((__args != null && __args.Length != 0 && __args[0] != null) ? __args[0].ToString() : "");
			PIALog.Info("PROBE " + __originalMethod.Name + "(" + text + ") gameType=" + ReadGameType() + " calledFrom:" + Callers());
		}
		catch
		{
		}
	}

	private static string Callers()
	{
		try
		{
			StackTrace stackTrace = new StackTrace(2, fNeedFileInfo: false);
			StringBuilder stringBuilder = new StringBuilder();
			int num = Math.Min(stackTrace.FrameCount, 10);
			for (int i = 0; i < num; i++)
			{
				MethodBase methodBase = stackTrace.GetFrame(i)?.GetMethod();
				if (methodBase != null)
				{
					stringBuilder.Append(" <- ").Append(methodBase.DeclaringType?.Name ?? "?").Append('.')
						.Append(methodBase.Name);
				}
			}
			return stringBuilder.ToString();
		}
		catch
		{
			return " <unavailable>";
		}
	}

	private static string ReadGameType()
	{
		try
		{
			return FindGameType("CGameManager")?.GetField("gameType", BindingFlags.Static | BindingFlags.Public)?.GetValue(null)?.ToString() ?? "?";
		}
		catch
		{
			return "?";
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
