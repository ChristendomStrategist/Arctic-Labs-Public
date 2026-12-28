using System;
using System.Collections.Generic;
using System.Reflection;
using Accessibility;
using PlagueIncAccess.Plugin.Binders;
using UnityEngine;

namespace PlagueIncAccess.Plugin;

public static class GameplayCycle
{
	public enum HudView
	{
		Countries,
		News
	}

	public static HudView? PendingHudView;

	public static int PendingDiseaseTab = -1;

	public static int MapSection;

	public static int DiseaseTechView;

	public static float LastCountryArrivalAnnounce = -10f;

	private static Type s_hudType;

	private static FieldInfo s_hudInstanceField;

	private static MethodInfo s_goToDiseaseMethod;

	private static object s_goToDiseaseStartArg;

	private static readonly Dictionary<Type, MethodInfo> s_goToWorldByType = new Dictionary<Type, MethodInfo>();

	private static readonly Dictionary<Type, object> s_goToWorldStartByType = new Dictionary<Type, object>();

	public static void ResetMapSection()
	{
		MapSection = 0;
	}

	public static void ResetDiseaseTechView()
	{
		DiseaseTechView = 0;
	}

	public static bool OpenDiseaseScreen()
	{
		ResetDiseaseTechView();
		try
		{
			if (s_hudType == null)
			{
				s_hudType = TypeCache.Resolve("CHUDScreen");
			}
			if (s_hudType == null)
			{
				return false;
			}
			if (s_hudInstanceField == null)
			{
				s_hudInstanceField = s_hudType.GetField("instance", BindingFlags.Static | BindingFlags.Public);
			}
			object obj = s_hudInstanceField?.GetValue(null);
			MonoBehaviour monoBehaviour = (MonoBehaviour)((obj is MonoBehaviour) ? obj : null);
			if (monoBehaviour == null)
			{
				return false;
			}
			if (s_goToDiseaseMethod == null)
			{
				s_goToDiseaseMethod = s_hudType.GetMethod("GoToDisease", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (s_goToDiseaseMethod != null)
				{
					s_goToDiseaseStartArg = BuildStartArg(s_goToDiseaseMethod);
				}
			}
			if (s_goToDiseaseMethod == null)
			{
				return false;
			}
			bool num = InvokeCached(s_goToDiseaseMethod, monoBehaviour, s_goToDiseaseStartArg);
			if (num)
			{
				ScheduleFallbackRebind();
			}
			return num;
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[PIA] OpenDiseaseScreen: " + ex.Message);
			return false;
		}
	}

	public static bool CloseDiseaseScreen(MonoBehaviour diseaseScreen)
	{
		try
		{
			if (diseaseScreen == null)
			{
				return false;
			}
			Type type = diseaseScreen.GetType();
			if (!s_goToWorldByType.TryGetValue(type, out var value))
			{
				value = type.GetMethod("GoToWorld", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				s_goToWorldByType[type] = value;
				s_goToWorldStartByType[type] = ((value != null) ? BuildStartArg(value) : null);
			}
			if (value == null)
			{
				return false;
			}
			s_goToWorldStartByType.TryGetValue(type, out var value2);
			bool num = InvokeCached(value, diseaseScreen, value2);
			if (num)
			{
				ScheduleFallbackRebind();
			}
			return num;
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[PIA] CloseDiseaseScreen: " + ex.Message);
			return false;
		}
	}

	private static void ScheduleFallbackRebind()
	{
		try
		{
			try
			{
				AccessibilityMgr.ResetInputGateNow();
			}
			catch
			{
			}
			AccessibilityMgr.RunAfterDelay(0.1f, SafeResetAndRebind);
			AccessibilityMgr.RunAfterDelay(0.4f, SafeResetAndRebind);
		}
		catch
		{
		}
	}

	private static void SafeResetAndRebind()
	{
		try
		{
			AccessibilityMgr.ResetInputGateNow();
			if (!AccessibilityMgr.HasHealthyActiveScreen())
			{
				AccessibilityMgr.ForceRebindActiveScreen();
			}
		}
		catch (Exception ex)
		{
			Debug.LogWarning("[PIA] fallback reset+rebind: " + ex.Message);
		}
	}

	private static object BuildStartArg(MethodInfo m)
	{
		ParameterInfo[] parameters = m.GetParameters();
		if (parameters.Length == 0)
		{
			return null;
		}
		if (parameters.Length == 1)
		{
			return Enum.ToObject(parameters[0].ParameterType, 0);
		}
		return null;
	}

	private static bool InvokeCached(MethodInfo m, object target, object preBuiltArg)
	{
		ParameterInfo[] parameters = m.GetParameters();
		object[] parameters2;
		if (parameters.Length == 0)
		{
			parameters2 = null;
		}
		else
		{
			if (parameters.Length != 1)
			{
				return false;
			}
			parameters2 = new object[1] { preBuiltArg };
		}
		m.Invoke(target, parameters2);
		return true;
	}
}
