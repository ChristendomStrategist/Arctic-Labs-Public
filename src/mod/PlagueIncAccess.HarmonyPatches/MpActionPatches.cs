using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Accessibility;
using HarmonyLib;
using PlagueIncAccess.Plugin;
using PlagueIncAccess.Plugin.Binders;

namespace PlagueIncAccess.HarmonyPatches;

[HarmonyPatch]
public static class MpActionPatches
{
	private static List<MethodBase> s_targets;

	private static int s_bubbles;

	// Everything either player does ends up in the game's own record of the match, whoever hosts it,
	// and only once it has worked. Hooking the network messages instead missed every move of the
	// other player when hosting. Gems are the one thing the record leaves out.
	private static IEnumerable<MethodBase> TargetMethods()
	{
		if (s_targets != null)
		{
			return s_targets;
		}
		List<MethodBase> list = new List<MethodBase>();
		Add(list, "ReplayData", "AddEvent");
		foreach (string game in new string[2] { "MultiplayerGame", "CooperativeGame" })
		{
			Add(list, game, "RPCCreateGem", "RPCTryCreateGem", "RPCMoveGem", "RPCTryMoveGem");
		}
		PIALog.Info("MpActionPatches: hooking " + list.Count + " multiplayer actions.");
		s_targets = list;
		return list;
	}

	private static void Add(List<MethodBase> list, string typeName, params string[] names)
	{
		Type type = TypeCache.Resolve(typeName);
		if (type == null)
		{
			PIALog.Info("MpActionPatches: " + typeName + " not found, skipping.");
			return;
		}
		foreach (MethodInfo method in type.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public))
		{
			if (Array.IndexOf(names, method.Name) >= 0 && !method.IsAbstract)
			{
				list.Add(method);
			}
		}
	}

	private static void Postfix(MethodBase __originalMethod, object[] __args)
	{
		try
		{
			if (!MpInfo.IsMultiplayer || GameRef.Bool(MpInfo.Game(), "IsReplayActive"))
			{
				return;
			}
			if (__originalMethod.Name == "AddEvent")
			{
				Recorded(__args[0].ToString(), __args[3], __args[4]);
				return;
			}
			if (__originalMethod.Name.EndsWith("MoveGem"))
			{
				AccessibilityMgr.OnMpAction("A gem moved to " + CountryName(Str(__args, 1)) + ".", speak: true);
				return;
			}
			object player = FindPlayerInfo(__args);
			Tell(MpInfo.DiseaseOf(player), "used " + AbilityName(Str(__args, 0)) + " in " + CountryName(Str(__args, 1)));
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static void Recorded(string kind, object disease, object detail)
	{
		if (disease == null)
		{
			return;
		}
		string text = detail as string;
		string[] parts = (text ?? "").Split(':');
		string place = CountryName(parts[0]);
		string target = (parts.Length > 1) ? CountryName(parts[1]) : null;
		switch (kind)
		{
		case "TECH_EVOLVED":
			Tell(disease, "evolved " + TechName(disease, text));
			break;
		case "TECH_DEEVOLVED":
			Tell(disease, "devolved " + TechName(disease, text));
			break;
		case "UNSCHEDULED_FLIGHT":
			Tell(disease, "sent an unscheduled flight from " + place + " to " + target);
			break;
		case "NUKE_LAUNCH":
			Tell(disease, "launched a nuke from " + place + " at " + target);
			break;
		case "NUKE_STRIKE":
			Tell(disease, "called a nuclear strike on " + place);
			break;
		case "IMMUNE_SHOCK":
			Tell(disease, "used immune shock in " + place);
			break;
		case "BENIGN_MIMIC":
			Tell(disease, "used benign mimic in " + place);
			break;
		case "INFECT_BOOST":
			Tell(disease, "used infect boost in " + place);
			break;
		case "LETHAL_BOOST":
			Tell(disease, "used lethal boost in " + place);
			break;
		case "BONUS_ICON_PRESSED":
			// The computer's bubbles are not on the map at all.
			if (disease != MpInfo.MyDisease() && !(GameRef.Static("CGameManager", "IsAIGame") is bool ai && ai))
			{
				BubblePopped(disease);
			}
			break;
		}
	}

	// A player pops one every few seconds, so they are gathered into one line.
	private static void BubblePopped(object disease)
	{
		if (++s_bubbles > 1)
		{
			return;
		}
		AccessibilityMgr.RunAfterDelay(10f, delegate
		{
			int count = s_bubbles;
			s_bubbles = 0;
			if (count > 0 && MpInfo.IsMultiplayer && !GameRef.Bool(MpInfo.Game(), "IsReplayActive"))
			{
				Tell(disease, "popped " + ((count == 1) ? "a bubble" : (count + " bubbles")));
			}
		});
	}

	private static void Tell(object disease, string did)
	{
		bool mine = disease != null && disease == MpInfo.MyDisease();
		AccessibilityMgr.OnMpAction(MpInfo.ActorForDisease(disease) + " " + did + ".", !mine);
	}

	private static object FindPlayerInfo(object[] args)
	{
		foreach (object obj in args)
		{
			for (Type type = obj?.GetType(); type != null; type = type.BaseType)
			{
				if (type.Name == "IPlayerInfo")
				{
					return obj;
				}
			}
		}
		return null;
	}

	private static string Str(object[] args, int index)
	{
		return (index < args.Length) ? args[index] as string : null;
	}

	private static string TechName(object disease, string techId)
	{
		if (string.IsNullOrEmpty(techId))
		{
			return "a trait";
		}
		try
		{
			string text = ReflCache.ReadMember(ReflCache.Method(disease?.GetType(), "GetTechnology", 1)?.Invoke(disease, new object[1] { techId }), "name") as string;
			if (!string.IsNullOrEmpty(text))
			{
				return MpInfo.Localise(text);
			}
		}
		catch
		{
		}
		return MpInfo.Localise(techId);
	}

	private static string AbilityName(string gemType)
	{
		if (string.IsNullOrEmpty(gemType))
		{
			return "an ability";
		}
		return MpInfo.Localise(gemType).Replace('_', ' ');
	}

	private static string CountryName(string countryId)
	{
		if (string.IsNullOrEmpty(countryId))
		{
			return "an unknown country";
		}
		try
		{
			if (ReflCache.ReadMember(TypeCache.Resolve("World")?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null), "countries") is IEnumerable enumerable)
			{
				foreach (object item in enumerable)
				{
					if (item != null && string.Equals(ReflCache.ReadMember(item, "id") as string, countryId, StringComparison.OrdinalIgnoreCase))
					{
						string text = ReflCache.ReadMember(item, "name") as string;
						if (!string.IsNullOrEmpty(text))
						{
							return MpInfo.Localise(text);
						}
					}
				}
			}
		}
		catch
		{
		}
		return MpInfo.Localise(countryId);
	}
}
