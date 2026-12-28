using System;
using System.Collections.Generic;
using System.Reflection;
using PlagueIncAccess.Plugin.Binders;

namespace PlagueIncAccess;

public static class BinderSelfTest
{
	private const BindingFlags AnyMember = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private static bool HasMember(Type t, string name)
	{
		if (t == null || string.IsNullOrEmpty(name))
		{
			return false;
		}
		Type type = t;
		while (type != null)
		{
			try
			{
				MethodInfo[] methods = type.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				for (int i = 0; i < methods.Length; i++)
				{
					if (methods[i].Name == name)
					{
						return true;
					}
				}
				FieldInfo[] fields = type.GetFields(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				for (int i = 0; i < fields.Length; i++)
				{
					if (fields[i].Name == name)
					{
						return true;
					}
				}
				PropertyInfo[] properties = type.GetProperties(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				for (int i = 0; i < properties.Length; i++)
				{
					if (properties[i].Name == name)
					{
						return true;
					}
				}
			}
			catch
			{
			}
			type = type.BaseType;
		}
		return false;
	}

	public static int Run(IEnumerable<KeyValuePair<string, IScreenBinder>> binders, Func<string, Type> resolveType, AccessibilityCore core, bool speakSummary)
	{
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		List<string> list = new List<string>();
		foreach (KeyValuePair<string, IScreenBinder> binder in binders)
		{
			num++;
			string key = binder.Key;
			IScreenBinder value = binder.Value;
			Type type = null;
			try
			{
				type = resolveType(key);
			}
			catch
			{
			}
			if (type == null)
			{
				num2++;
				list.Add("MISSING TYPE: " + key + " (binder " + value?.GetType().Name + ")");
			}
			else
			{
				if (!(value is IBinderContract binderContract))
				{
					continue;
				}
				string[] array;
				try
				{
					array = binderContract.RequiredGameMembers ?? new string[0];
				}
				catch
				{
					continue;
				}
				string[] array2 = array;
				foreach (string text in array2)
				{
					if (string.IsNullOrEmpty(text))
					{
						continue;
					}
					int num5 = text.LastIndexOf('.');
					if (num5 <= 0 || num5 == text.Length - 1)
					{
						list.Add("BAD CONTRACT ENTRY '" + text + "' on " + value.GetType().Name);
						continue;
					}
					string text2 = text.Substring(0, num5);
					string name = text.Substring(num5 + 1);
					num3++;
					Type type2 = null;
					try
					{
						type2 = resolveType(text2);
					}
					catch
					{
					}
					if (type2 == null)
					{
						num4++;
						list.Add("MISSING TYPE: " + text2 + " (required by " + value.GetType().Name + ")");
					}
					else if (!HasMember(type2, name))
					{
						num4++;
						list.Add("MISSING MEMBER: " + text + " (required by " + value.GetType().Name + ")");
					}
				}
			}
		}
		foreach (string issue in ModHealth.Issues)
		{
			list.Add(issue);
		}
		int num6 = num2 + num4 + ModHealth.Issues.Count;
		PIALog.Info($"=== BINDER SELF-TEST: {num} binders, {num3} contract members checked, " + $"{num2} missing types, {num4} missing members ===");
		foreach (string item in list)
		{
			PIALog.Warn("  SELF-TEST " + item);
		}
		if (num6 == 0)
		{
			PIALog.Info("  SELF-TEST all clear.");
		}
		if (speakSummary && core != null)
		{
			core.Output(num6 switch
			{
				1 => $"Self test found 1 problem across {num} binders. Details are in the log.", 
				0 => $"Self test passed. {num} binders, {num3} game members verified.", 
				_ => $"Self test found {num6} problems across {num} binders. Details are in the log.", 
			});
		}
		else if (num6 > 0)
		{
			core?.Output(((num6 == 1) ? "Warning. The mod found 1 mismatch with this game version. " : $"Warning. The mod found {num6} mismatches with this game version. ") + "Some features may not work. Press F12 and share the log.");
		}
		return num6;
	}
}
