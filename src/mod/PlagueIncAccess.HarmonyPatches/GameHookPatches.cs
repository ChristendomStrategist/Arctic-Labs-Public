using System;
using System.Collections.Generic;
using System.Reflection;
using Accessibility;
using HarmonyLib;
using PlagueIncAccess.Plugin.Binders;
using UnityEngine;

namespace PlagueIncAccess.HarmonyPatches;

[HarmonyPatch]
public static class GameHookPatches
{
	private static readonly string[,] Targets = new string[30, 3]
	{
		{ "CDiseaseScreen", "TabLeft", "1" },
		{ "CDiseaseScreen", "TabRight", "1" },
		{ "CDiseaseScreen", "EvolveDisease", "4" },
		{ "CDiseaseScreen", "PreviewTech", "1" },
		{ "CUpgradeSubScreen", "SetUpgrade", "3" },
		{ "CUIManager", "SetSubScreen", "1" },
		{ "IGameScreen", "SetActiveSubScreen", "1" },
		{ "CHUDScreen", "SetDay", "1" },
		{ "CHUDScreen", "SetDNAPoints", "1" },
		{ "CHUDScreen", "OnCountryClick", "3" },
		{ "CWorldScreen", "SetCountryList", "0" },
		{ "AbilityButton", "SetAbility", "-1" },
		{ "CHUDAbilitySubScreen", "AddAbility", "2" },
		{ "CHUDAbilitySubScreen", "StartAbility", "1" },
		{ "CHUDAbilitySubScreen", "UseAbility", "1" },
		{ "CHUDGemSubScreen", "StartAbility", "1" },
		{ "CHUDGemSubScreen", "UseAbility", "1" },
		{ "CInterfaceManager", "ShowAchievement", "1" },
		{ "World", "AddNewsItem", "1" },
		{ "CHUDPopupSubScreen", "SetMessage", "-1" },
		{ "CPopupOverlay", "SetMessage", "-1" },
		{ "PIETutorialSystem", "TutorialHighlightSetActive", "2" },
		{ "TutorialPopupOverlay", "SetMessage", "1" },
		{ "CGSDifficultySubScreen", "ChooseDifficulty", "-1" },
		{ "CGSDiseaseSubScreen", "SelectDisease", "-1" },
		{ "CGSDifficultySubScreen", "OnFocusDifficulty", "1" },
		{ "CGSDiseaseSubScreen", "OnFocusDiseaseButton", "1" },
		{ "LobbyPlagueEditorUI", "Show", "0" },
		{ "LobbyPlagueEditorUI", "Hide", "0" },
		{ "CCountrySelect", "SetMPMessage", "1" }
	};

	private static List<MethodBase> s_targets;

	private static IEnumerable<MethodBase> TargetMethods()
	{
		if (s_targets != null)
		{
			return s_targets;
		}
		List<MethodBase> list = new List<MethodBase>();
		int num = 0;
		for (int i = 0; i < Targets.GetLength(0); i++)
		{
			string text = Targets[i, 0];
			string text2 = Targets[i, 1];
			int num2 = int.Parse(Targets[i, 2]);
			Type type = TypeCache.Resolve(text);
			if (type == null)
			{
				PIALog.Info("GameHookPatches: type " + text + " not found, skipping " + text2 + ".");
				ModHealth.Report("MISSING TYPE: " + text + " (hook " + text2 + ")");
				num++;
				continue;
			}
			bool flag = false;
			MethodInfo[] methods = type.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo in methods)
			{
				if (!(methodInfo.Name != text2) && !methodInfo.IsAbstract && (num2 < 0 || methodInfo.GetParameters().Length == num2) && !list.Contains(methodInfo))
				{
					list.Add(methodInfo);
					flag = true;
				}
			}
			if (!flag)
			{
				PIALog.Warn("GameHookPatches: " + text + "." + text2 + " not found — that announcement will be missing.");
				ModHealth.Report("MISSING HOOK: " + text + "." + text2);
				num++;
			}
		}
		PIALog.Info($"GameHookPatches: hooking {list.Count} game methods ({num} not found).");
		s_targets = list;
		return list;
	}

	private static void Postfix(MethodBase __originalMethod, object __instance, object[] __args)
	{
		try
		{
			Dispatch(__originalMethod, __instance as MonoBehaviour, __args ?? new object[0]);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static void Dispatch(MethodBase m, MonoBehaviour self, object[] args)
	{
		string text = (m?.DeclaringType?.Name ?? "?") + "." + (m?.Name ?? "?");
		if (text == "CCountrySelect.SetMPMessage")
		{
			AccessibilityMgr.OnCountryPickMessage(Arg(args, 0) as string);
			return;
		}
		if (text == null)
		{
			return;
		}
		switch (text.Length)
		{
		default:
			return;
		case 23:
		{
			char c = text[1];
			if (c != 'D')
			{
				switch (c)
				{
				default:
					return;
				case 'U':
					break;
				case 'H':
					if (text == "CHUDScreen.SetDNAPoints")
					{
						AccessibilityMgr.OnDnaChanged(self, Int(args, 0));
					}
					return;
				}
				if (!(text == "CUIManager.SetSubScreen"))
				{
					return;
				}
				goto IL_046d;
			}
			if (!(text == "CDiseaseScreen.TabRight"))
			{
				return;
			}
			goto IL_040f;
		}
		case 28:
			switch (text[1])
			{
			case 'D':
				if (text == "CDiseaseScreen.EvolveDisease")
				{
					AccessibilityMgr.OnTechEvolved(self, Arg(args, 0) as MonoBehaviour, Arg(args, 1), Bool(args, 2), Int(args, 3));
				}
				break;
			case 'U':
				if (text == "CUpgradeSubScreen.SetUpgrade")
				{
					AccessibilityMgr.OnUpgradePanel(self, Arg(args, 0) as MonoBehaviour, Arg(args, 1), Arg(args, 2));
				}
				break;
			}
			return;
		case 17:
			switch (text[0])
			{
			case 'C':
				if (text == "CHUDScreen.SetDay")
				{
					AccessibilityMgr.OnDayChanged(self, Int(args, 0));
				}
				break;
			case 'W':
				if (text == "World.AddNewsItem")
				{
					AccessibilityMgr.OnNewsItem(Arg(args, 0));
				}
				break;
			}
			return;
		case 25:
			switch (text[1])
			{
			case 'H':
				if (text == "CHUDScreen.OnCountryClick")
				{
					AccessibilityMgr.OnCountryClicked(self, Arg(args, 0) as MonoBehaviour);
				}
				break;
			case 'C':
				break;
			}
			return;
		case 27:
			switch (text[1])
			{
			case 'W':
				if (text == "CWorldScreen.SetCountryList")
				{
					AccessibilityMgr.OnCountryListReady(self);
				}
				break;
			case 'H':
				if (text == "CHUDGemSubScreen.UseAbility")
				{
					AccessibilityMgr.OnGemUsed(self);
				}
				break;
			}
			return;
		case 24:
			switch (text[20])
			{
			default:
				return;
			case 'l':
				if (text == "AbilityButton.SetAbility")
				{
				}
				return;
			case 's':
				break;
			case 'S':
				if (text == "LobbyPlagueEditorUI.Show")
				{
					AccessibilityMgr.OnUiShown(self);
				}
				return;
			case 'H':
				if (text == "LobbyPlagueEditorUI.Hide")
				{
					AccessibilityMgr.OnUiHidden(self);
				}
				return;
			}
			if (!(text == "CPopupOverlay.SetMessage"))
			{
				return;
			}
			goto IL_0557;
		case 31:
			switch (text[21])
			{
			case 'A':
				if (text == "CHUDAbilitySubScreen.AddAbility")
				{
					AccessibilityMgr.OnAbilityAvailable(self, Int(args, 0), Arg(args, 1));
				}
				break;
			case 'U':
				if (text == "CHUDAbilitySubScreen.UseAbility")
				{
				}
				break;
			case 'S':
				if (text == "TutorialPopupOverlay.SetMessage")
				{
					AccessibilityMgr.OnTutorialPopupShown(self, Arg(args, 0) as string);
				}
				break;
			}
			return;
		case 33:
			switch (text[1])
			{
			default:
				return;
			case 'H':
				break;
			case 'I':
				if (text == "CInterfaceManager.ShowAchievement")
				{
					AccessibilityMgr.OnAchievementUnlocked(Int(args, 0));
				}
				return;
			case 'G':
				if (text == "CGSDiseaseSubScreen.SelectDisease")
				{
					AccessibilityMgr.OnDiseaseSelected(self, Arg(args, 0) as MonoBehaviour);
				}
				return;
			}
			if (!(text == "CHUDAbilitySubScreen.StartAbility"))
			{
				return;
			}
			goto IL_0515;
		case 29:
		{
			char c = text[4];
			if (c != 'G')
			{
				if (c != 'P' || !(text == "CHUDPopupSubScreen.SetMessage"))
				{
					return;
				}
				goto IL_0557;
			}
			if (!(text == "CHUDGemSubScreen.StartAbility"))
			{
				return;
			}
			goto IL_0515;
		}
		case 40:
			switch (text[5])
			{
			default:
				return;
			case 'f':
				if (!(text == "CGSDifficultySubScreen.OnFocusDifficulty"))
				{
					return;
				}
				break;
			case 's':
				if (!(text == "CGSDiseaseSubScreen.OnFocusDiseaseButton"))
				{
					return;
				}
				break;
			}
			break;
		case 22:
			if (!(text == "CDiseaseScreen.TabLeft"))
			{
				return;
			}
			goto IL_040f;
		case 26:
			if (text == "CDiseaseScreen.PreviewTech")
			{
				AccessibilityMgr.OnTechPreviewed(self, Arg(args, 0));
			}
			return;
		case 30:
			if (!(text == "IGameScreen.SetActiveSubScreen"))
			{
				return;
			}
			goto IL_046d;
		case 38:
			if (!(text == "CHUDContextSubScreen.SetContextCountry"))
			{
				return;
			}
			goto IL_04ae;
		case 32:
			if (!(text == "CCountrySelect.SetContextCountry"))
			{
				return;
			}
			goto IL_04ae;
		case 44:
			if (text == "PIETutorialSystem.TutorialHighlightSetActive")
			{
				AccessibilityMgr.OnTutorialHighlight(Arg(args, 0) as string, Bool(args, 1));
			}
			return;
		case 39:
			if (text == "CGSDifficultySubScreen.ChooseDifficulty")
			{
				AccessibilityMgr.OnDifficultySelected(self, Arg(args, 0) as MonoBehaviour);
			}
			return;
		case 18:
		case 19:
		case 20:
		case 21:
		case 34:
		case 35:
		case 36:
		case 37:
		case 41:
		case 42:
		case 43:
			return;
			IL_0557:
			AccessibilityMgr.OnPopupMessage(self, Arg(args, 0) as string, Arg(args, 1) as string);
			return;
			IL_04ae:
			return;
			IL_046d:
			AccessibilityMgr.OnSubScreenRequested(Arg(args, 0) as MonoBehaviour);
			return;
			IL_0515:
			AccessibilityMgr.OnAbilityStarted(self, Arg(args, 0) as MonoBehaviour);
			return;
			IL_040f:
			AccessibilityMgr.OnTabSwitched(self);
			return;
		}
		AccessibilityMgr.OnFocusGameItem(self, Arg(args, 0) as MonoBehaviour);
	}

	private static object Arg(object[] args, int i)
	{
		if (args == null || i < 0 || i >= args.Length)
		{
			return null;
		}
		return args[i];
	}

	private static int Int(object[] args, int i)
	{
		try
		{
			object obj = Arg(args, i);
			return (obj != null) ? Convert.ToInt32(obj) : 0;
		}
		catch
		{
			return 0;
		}
	}

	private static float Float(object[] args, int i)
	{
		try
		{
			object obj = Arg(args, i);
			return (obj == null) ? 0f : Convert.ToSingle(obj);
		}
		catch
		{
			return 0f;
		}
	}

	private static bool Bool(object[] args, int i)
	{
		try
		{
			object obj = Arg(args, i);
			return obj != null && Convert.ToBoolean(obj);
		}
		catch
		{
			return false;
		}
	}
}
