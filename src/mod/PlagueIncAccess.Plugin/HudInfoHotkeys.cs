using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Plugin.Binders;
using PlagueIncAccess.Speech;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlagueIncAccess.Plugin;

public sealed class HudInfoHotkeys
{
	private enum SpeedOp
	{
		Toggle,
		Up,
		Down
	}

	private enum OpponentDetail
	{
		Points,
		Spread,
		Cure
	}

	private readonly AccessibilityCore _core;

	private readonly Action<string> _log;

	private readonly InputContext _global;

	public HudInfoHotkeys(AccessibilityCore core, Action<string> log = null)
	{
		_core = core;
		_log = log;
		_global = new InputContext("Global HUD")
		{
			FallThrough = true
		};
		_global.Bind(283, LogicalAction.ReadDnaPoints);
		_global.Bind(284, LogicalAction.ReadStats);
		_global.Bind(285, LogicalAction.ReadCureProgress);
		_global.Bind(286, LogicalAction.ReadLatestNews);
		_global.Bind(287, LogicalAction.ReadDay);
		_global.Bind(288, LogicalAction.ReadDiseaseSummary);
		_global.Bind(289, LogicalAction.ToggleAccessibility);
		_global.Bind(290, LogicalAction.ListAbilities);
		_global.Bind(291, LogicalAction.ToggleMpChat);
		_global.Bind(47, LogicalAction.ToggleMpChat);
		_global.Bind(293, LogicalAction.DumpState);
		_global.Bind(282, LogicalAction.PopBubbles);
		_global.Bind(292, LogicalAction.ToggleHelp);
		_global.Bind(new KeyChord(282, shift: false, ctrl: false, alt: true), LogicalAction.GameTogglePause);
		_global.Bind(new KeyChord(283, shift: false, ctrl: false, alt: true), LogicalAction.GameSlowDown);
		_global.Bind(new KeyChord(284, shift: false, ctrl: false, alt: true), LogicalAction.GameSpeedUp);
		_global.Bind(91, LogicalAction.BufferCycleTypePrev);
		_global.Bind(93, LogicalAction.BufferCycleTypeNext);
		_global.Bind(44, LogicalAction.BufferPrev);
		_global.Bind(46, LogicalAction.BufferNext);
		_global.Bind(new KeyChord(44, shift: true), LogicalAction.BufferToBeginning);
		_global.Bind(new KeyChord(46, shift: true), LogicalAction.BufferToEnd);
		_global.Bind(new KeyChord(282, shift: true), LogicalAction.TutorialReadStep);
		_global.Bind(new KeyChord(282, shift: true, ctrl: true), LogicalAction.TutorialSkipAll);
		_global.Bind(new KeyChord(282, shift: false, ctrl: true), LogicalAction.ToggleAutoPop);
		_global.Bind(new KeyChord(293, shift: true), LogicalAction.SelfHeal);
		_global.Bind(new KeyChord(293, shift: false, ctrl: true, alt: true), LogicalAction.DeepStateDump);
		_global.Bind(new KeyChord(32, shift: false, ctrl: true), LogicalAction.ToggleMpMapView);
		_global.Bind(new KeyChord(283, shift: true), LogicalAction.ReadOpponentPoints);
		_global.Bind(new KeyChord(284, shift: true), LogicalAction.ReadOpponentStats);
		_global.Bind(new KeyChord(285, shift: true), LogicalAction.ReadOpponentCure);
		_core.Input.Push(_global);
		_core.Input.OnAction += OnAction;
	}

	public void Shutdown()
	{
		_core.Input.OnAction -= OnAction;
	}

	private void OnAction(LogicalAction action)
	{
		PIALog.Info("HudInfoHotkeys.OnAction: " + action);
		try
		{
			switch (action)
			{
			case LogicalAction.ReadDnaPoints:
				SpeakDnaPoints();
				break;
			case LogicalAction.ReadStats:
				SpeakWorldStats();
				break;
			case LogicalAction.ReadCureProgress:
				SpeakCureProgress();
				break;
			case LogicalAction.ReadDay:
				SpeakDay();
				break;
			case LogicalAction.ReadDiseaseSummary:
				SpeakDiseaseSummary();
				break;
			case LogicalAction.ReadLatestNews:
				SpeakLatestNews();
				break;
			case LogicalAction.ListAbilities:
				SpeakAbilityList();
				break;
			case LogicalAction.ToggleMpChat:
				MpChat.Toggle();
				break;
			case LogicalAction.ToggleMpMapView:
				ToggleMpMapView();
				break;
			case LogicalAction.ReadOpponentPoints:
				SpeakOpponent(OpponentDetail.Points);
				break;
			case LogicalAction.ReadOpponentStats:
				SpeakOpponent(OpponentDetail.Spread);
				break;
			case LogicalAction.ReadOpponentCure:
				SpeakOpponent(OpponentDetail.Cure);
				break;
			case LogicalAction.ToggleAccessibility:
				_core.ToggleEnabled();
				break;
			case LogicalAction.DumpState:
				SpeakDiagnosticState();
				break;
			case LogicalAction.PopBubbles:
				PopBubblesAndAnnounce();
				break;
			case LogicalAction.ToggleAutoPop:
				ToggleAutoPop();
				break;
			case LogicalAction.SelfHeal:
				SelfHeal();
				break;
			case LogicalAction.GameTogglePause:
				ChangeSpeed(SpeedOp.Toggle);
				break;
			case LogicalAction.GameSlowDown:
				ChangeSpeed(SpeedOp.Down);
				break;
			case LogicalAction.GameSpeedUp:
				ChangeSpeed(SpeedOp.Up);
				break;
			case LogicalAction.BufferCycleTypePrev:
				SpeakBuffer(AccessibilityMgr.Notifications.CycleType(forward: false));
				break;
			case LogicalAction.BufferCycleTypeNext:
				SpeakBuffer(AccessibilityMgr.Notifications.CycleType(forward: true));
				break;
			case LogicalAction.BufferPrev:
				SpeakBuffer(AccessibilityMgr.Notifications.Previous());
				break;
			case LogicalAction.BufferNext:
				SpeakBuffer(AccessibilityMgr.Notifications.Next());
				break;
			case LogicalAction.BufferToBeginning:
				SpeakBuffer(AccessibilityMgr.Notifications.JumpToOldest());
				break;
			case LogicalAction.BufferToEnd:
				SpeakBuffer(AccessibilityMgr.Notifications.JumpToNewest());
				break;
			case LogicalAction.TutorialReadStep:
				ReadTutorialStep();
				break;
			case LogicalAction.TutorialSkipAll:
				SkipTutorialAll();
				break;
			case LogicalAction.DeepStateDump:
				DeepStateDump();
				break;
			case LogicalAction.CollectAllDnaBubbles:
			case LogicalAction.JumpToInfectedCountry:
			case LogicalAction.JumpToHotspot:
			case LogicalAction.TogglePause:
			case LogicalAction.ReviewLog:
			case LogicalAction.NudgeLeft:
			case LogicalAction.NudgeRight:
			case LogicalAction.FireAbility1:
			case LogicalAction.FireAbility2:
			case LogicalAction.FireAbility3:
			case LogicalAction.FireAbility4:
			case LogicalAction.FireAbility5:
			case LogicalAction.OpenGemList:
			case LogicalAction.DescribeArmedAbility:
			case LogicalAction.CancelArmedAbility:
			case LogicalAction.ReadMpStatus:
			case LogicalAction.OpenAppMenu:
				break;
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private object GetWorldInstance()
	{
		try
		{
			return TypeCache.Resolve("World")?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
		}
		catch
		{
			return null;
		}
	}

	private static long WorldCountLong(object w, string method)
	{
		try
		{
			if (w == null)
			{
				return -1L;
			}
			MethodInfo method2 = w.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
			if (method2 == null)
			{
				return -1L;
			}
			return Convert.ToInt64(method2.Invoke(w, null));
		}
		catch
		{
			return -1L;
		}
	}

	private object GetPlayerDisease()
	{
		try
		{
			object obj = MpInfo.MyDisease();
			if (obj != null)
			{
				return obj;
			}
			object worldInstance = GetWorldInstance();
			if (worldInstance == null)
			{
				return null;
			}
			if (!(worldInstance.GetType().GetField("diseases", BindingFlags.Instance | BindingFlags.Public)?.GetValue(worldInstance) is IList { Count: not 0 } list))
			{
				return null;
			}
			return list[0];
		}
		catch
		{
			return null;
		}
	}

	private void SpeakOpponent(OpponentDetail detail)
	{
		if (!MpInfo.IsMultiplayer)
		{
			_core.Speech.Speak("There is no other plague in this game.", SpeechPriority.UI, null, interrupt: true);
			return;
		}
		try
		{
			StringBuilder stringBuilder = new StringBuilder();
			AppendOpponent(stringBuilder, detail);
			string text = stringBuilder.ToString().Trim();
			if (text.Length == 0)
			{
				text = "The other plague's figures are not available yet.";
			}
			_core.Speech.Speak(text, SpeechPriority.UI, null, interrupt: true);
		}
		catch (Exception ex)
		{
			PIALog.Info("SpeakOpponent failed: " + ex.Message);
			_core.Speech.Speak("Could not read the other plague.", SpeechPriority.UI, null, interrupt: true);
		}
	}

	private void AppendOpponent(StringBuilder sb, OpponentDetail detail)
	{
		try
		{
			if (!MpInfo.IsMultiplayer)
			{
				return;
			}
			object obj = MpInfo.TheirDisease();
			if (obj == null)
			{
				return;
			}
			string value = MpInfo.Capitalise(MpInfo.OtherWord);
			string value2 = MpInfo.DiseaseName(obj);
			sb.Append(' ').Append(value);
			if (!string.IsNullOrEmpty(value2))
			{
				sb.Append(", ").Append(value2).Append(',');
			}
			switch (detail)
			{
			case OpponentDetail.Points:
			{
				int @int = GetInt(obj, "evoPoints");
				sb.Append(' ').Append(@int).Append(IsCureGame(obj) ? " resources." : " DNA.");
				break;
			}
			case OpponentDetail.Spread:
			{
				long num = InfectedOf(obj);
				long @long = GetLong(obj, "totalKilled");
				sb.Append($" {num:N0} infected, {@long:N0} dead.");
				string value3 = DominanceLine(obj);
				if (!string.IsNullOrEmpty(value3))
				{
					sb.Append(' ').Append(value3);
				}
				break;
			}
			case OpponentDetail.Cure:
			{
				float @float = GetFloat(obj, "cureCompletePercent");
				if (@float == 0f)
				{
					@float = GetFloat(obj, "cureCompletePerc");
				}
				sb.Append($" cured {@float * 100f:0.0} percent.");
				if (MpInfo.IsCoop)
				{
					sb.Append(string.Format(" Labs destroyed: you {0}, {1} {2}.", GetInt(GetPlayerDisease(), "coopLabsDestroyed"), MpInfo.OtherWord, GetInt(obj, "coopLabsDestroyed")));
				}
				break;
			}
			}
		}
		catch (Exception ex)
		{
			PIALog.Info("AppendOpponent failed: " + ex.Message);
		}
	}

	private string DominanceLine(object theirDisease)
	{
		if (!MpInfo.IsVersus)
		{
			return null;
		}
		long num = InfectedOf(GetPlayerDisease());
		long num2 = InfectedOf(theirDisease);
		long num3 = num + num2;
		if (num3 <= 0)
		{
			return null;
		}
		float num4 = (float)num * 100f / (float)num3;
		return $"Genetic dominance {num4:0.0} percent to you, {100f - num4:0.0} to them.";
	}

	private long InfectedOf(object disease)
	{
		if (disease == null)
		{
			return 0L;
		}
		object obj = CallNoArg(disease, "GetCurrentTotalInfected");
		if (obj != null)
		{
			try
			{
				return Convert.ToInt64(obj);
			}
			catch
			{
			}
		}
		return GetLong(disease, "totalInfected");
	}

	private void SpeakDnaPoints()
	{
		object playerDisease = GetPlayerDisease();
		if (playerDisease == null)
		{
			_core.Speech.Speak("DNA not available", SpeechPriority.UI, null, interrupt: true);
			return;
		}
		try
		{
			int @int = GetInt(playerDisease, "evoPoints");
			if (@int == 0 && ReflCache.ReadMember(playerDisease, "evoPoints") == null)
			{
				@int = GetInt(playerDisease, "evo_points");
			}
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.Append(@int).Append(IsCureGame(playerDisease) ? " resources." : " DNA.");
			AppendModeStats(stringBuilder, playerDisease);
			_core.Speech.Speak(stringBuilder.ToString(), SpeechPriority.UI, null, interrupt: true);
		}
		catch (Exception ex)
		{
			PIALog.Info("SpeakDnaPoints failed: " + ex.Message);
			_core.Speech.Speak("DNA read failed", SpeechPriority.UI, null, interrupt: true);
		}
	}

	private void AppendModeStats(StringBuilder sb, object disease)
	{
		try
		{
			if (IsCureGame(disease))
			{
				AppendCureStats(sb, disease);
			}
			else
			{
				switch (GetDlcModeName(disease))
				{
				case "NECROA":
					AppendNecroaStats(sb, disease);
					break;
				case "SIMIAN_FLU":
					AppendSimianStats(sb, disease);
					break;
				case "VAMPIRE":
					AppendVampireStats(sb, disease);
					break;
				case "XENOLITH_TYPE":
					AppendXenolithStats(sb, disease);
					break;
				}
			}
			AppendSpeedRunStats(sb, disease);
		}
		catch (Exception ex)
		{
			PIALog.Info("AppendModeStats failed: " + ex.Message);
		}
	}

	private void AppendCureStats(StringBuilder sb, object disease)
	{
		int value = Mathf.RoundToInt(Mathf.Max(0f, GetFloat(disease, "authority") * 100f));
		int num = Mathf.RoundToInt(GetFloat(disease, "authorityWeekly"));
		sb.Append(" Authority ").Append(value).Append(" percent, ");
		if (num > 0)
		{
			sb.Append("up ").Append(num).Append(" a week.");
		}
		else if (num < 0)
		{
			sb.Append("down ").Append(-num).Append(" a week.");
		}
		else
		{
			sb.Append("steady.");
		}
		int value2 = Mathf.RoundToInt(Mathf.Clamp((1f - GetFloat(disease, "globalAvgCompliance")) * 100f, 0f, 100f));
		sb.Append(" Non-compliance ").Append(value2).Append(" percent.");
		AppendVaccineStats(sb, disease);
	}

	private void AppendVaccineStats(StringBuilder sb, object disease)
	{
		string text = ReflCache.ReadMember(disease, "vaccineStage")?.ToString() ?? "";
		float num = ((text == "VACCINE_KNOWLEDGE" || text == "VACCINE_KNOWLEDGE_FULL") ? GetFloat(disease, "vaccineKnowledge") : GetFloat(disease, "cureCompletePercent"));
		string value = Localise(CallString(disease, "GetVaccineStage"));
		sb.Append(" Vaccine");
		if (!string.IsNullOrEmpty(value))
		{
			sb.Append(' ').Append(value);
		}
		sb.Append($" {Mathf.Clamp(num * 100f, 0f, 100f):0.0} percent.");
		if (text == "VACCINE_DEVELOPMENT" || text == "VACCINE_MANUFACTURE")
		{
			float @float = GetFloat(disease, "researchWeekly");
			if (Mathf.Abs(@float) >= 0.01f)
			{
				sb.Append(" Research rate ").Append((@float > 0f) ? "up " : "down ").Append($"{Mathf.Abs(@float):0.#} percent this week.");
			}
		}
	}

	private void AppendSpeedRunStats(StringBuilder sb, object disease)
	{
		if (!IsSpeedRun(disease))
		{
			return;
		}
		int @int = GetInt(disease, "turnNumber");
		if (@int <= 0)
		{
			return;
		}
		sb.Append(" Day ").Append(@int).Append('.');
		object diseaseType = ReflCache.ReadMember(disease, "diseaseType");
		int num = SpeedrunScore(diseaseType, @int);
		if (num < 0)
		{
			return;
		}
		sb.Append(' ').Append(num).Append(" of 5 biohazards at this pace.");
		if (num > 0)
		{
			int num2 = DaysUntilBiohazardDrop(diseaseType, @int, num);
			if (num2 > 0)
			{
				sb.Append(' ').Append(num2).Append((num2 == 1) ? " day" : " days")
					.Append(" before that drops to ")
					.Append(num - 1)
					.Append('.');
			}
		}
	}

	private static int SpeedrunScore(object diseaseType, long day)
	{
		try
		{
			if (diseaseType == null)
			{
				return -1;
			}
			MethodInfo methodInfo = ReflCache.Method(TypeCache.Resolve("CGameManager"), "GetSpeedrunScore", 2);
			if (methodInfo == null)
			{
				return -1;
			}
			return Convert.ToInt32(methodInfo.Invoke(null, new object[2] { diseaseType, day }));
		}
		catch
		{
			return -1;
		}
	}

	private static int DaysUntilBiohazardDrop(object diseaseType, int day, int rating)
	{
		int num = day;
		int num2 = day + 2000;
		if (SpeedrunScore(diseaseType, num2) >= rating)
		{
			return 0;
		}
		while (num2 - num > 1)
		{
			int num3 = num + (num2 - num) / 2;
			if (SpeedrunScore(diseaseType, num3) >= rating)
			{
				num = num3;
			}
			else
			{
				num2 = num3;
			}
		}
		return num2 - day;
	}

	private void AppendNecroaStats(StringBuilder sb, object disease)
	{
		float num = GetFloat(disease, "globalZombiePercent") * 100f;
		if (num > 0f)
		{
			sb.Append(" Zombies " + PlagueIncAccess.Windowless.WindowlessCountryScanner.Share(num).Replace("%", " percent") + " of the world.");
		}
		float @float = GetFloat(disease, "zombieCombatStrength");
		if (@float > 0f)
		{
			sb.Append($" Zombie combat strength {@float:0.#}.");
		}
		AppendForts(sb, "Z Com");
	}

	private void AppendSimianStats(StringBuilder sb, object disease)
	{
		int @int = GetInt(disease, "apeTotalColonies");
		int int2 = GetInt(disease, "apeMaxColonies");
		sb.Append(" Ape colonies ").Append(@int);
		if (int2 > 0)
		{
			sb.Append(" of ").Append(int2);
		}
		sb.Append('.');
		int int3 = GetInt(disease, "apeTotalLabs");
		int int4 = GetInt(disease, "apeTotalDestroyedLabs");
		sb.Append(" Labs ").Append(int3).Append(" active");
		if (int4 > 0)
		{
			sb.Append(", ").Append(int4).Append(" destroyed");
		}
		sb.Append('.');
		long num = (long)GetFloat(disease, "apeTotalAliveGlobal");
		if (num > 0)
		{
			sb.Append($" {num:N0} apes alive.");
		}
	}

	private void AppendVampireStats(StringBuilder sb, object disease)
	{
		int num = 0;
		float num2 = -1f;
		try
		{
			if (ReflCache.ReadMember(disease, "vampires") is IList list)
			{
				num = list.Count;
				foreach (object item in list)
				{
					float @float = GetFloat(item, "vampireHealth");
					float float2 = GetFloat(item, "vampireHealthMax");
					if (float2 > 0f)
					{
						float num3 = @float / float2;
						if (num2 < 0f || num3 < num2)
						{
							num2 = num3;
						}
					}
				}
			}
		}
		catch
		{
		}
		if (num2 < 0f)
		{
			num2 = GetFloat(disease, "weakestGlobalVampireHealth");
		}
		if (num > 0)
		{
			sb.Append(' ').Append(num).Append((num == 1) ? " vampire" : " vampires");
			if (num2 >= 0f)
			{
				sb.Append((num == 1) ? ", health " : ", weakest health ").Append($"{Mathf.Clamp01(num2) * 100f:0} percent");
			}
			sb.Append('.');
		}
		sb.Append(" Lairs ").Append(GetInt(disease, "castleNumber")).Append('.');
		AppendForts(sb, "Templars");
	}

	private void AppendXenolithStats(StringBuilder sb, object disease)
	{
		float value = GetFloat(disease, "crystalTerrainWeightedAvg") * 100f;
		sb.Append($" Planet {Mathf.Clamp(value, 0f, 100f):0.0} percent transformed.");
		object obj = CallNoArg(disease, "GetXenolithResearchBarParameters");
		if (obj == null)
		{
			return;
		}
		object obj2 = ReflCache.ReadMember(obj, "isVisible");
		if (obj2 is bool && !(bool)obj2)
		{
			sb.Append(" Not noticed yet.");
			return;
		}
		string value2 = Localise(ReflCache.ReadMember(obj, "displayText") as string);
		string text = ReflCache.ReadMember(obj, "valueText") as string;
		if (!string.IsNullOrEmpty(value2))
		{
			sb.Append(" Humans ").Append(value2);
			if (!string.IsNullOrEmpty(text))
			{
				sb.Append(' ').Append(text.Replace("%", " percent"));
			}
			sb.Append('.');
		}
	}

	private void AppendVersusStats(StringBuilder sb, object disease)
	{
		try
		{
			Type type = TypeCache.Resolve("CGameManager");
			object obj = ReadStatic(type, "IsVersusMPGame");
			if (obj is bool && (bool)obj && ReflCache.ReadMember(GetWorldInstance(), "diseases") is IList { Count: >=2 } list)
			{
				object obj2 = ReflCache.ReadMember(ReadStatic(type, "localPlayerInfo"), "disease") ?? disease;
				object obj3 = ((list[0] == obj2) ? list[1] : list[0]);
				sb.Append(string.Format(" Your infected {0:N0}, rival {1:N0}.", GetLong(obj2, "totalInfected"), GetLong(obj3, "totalInfected")));
			}
		}
		catch (Exception ex)
		{
			PIALog.Info("AppendVersusStats failed: " + ex.Message);
		}
	}

	private static bool IsCureGame(object disease)
	{
		try
		{
			object obj = ReadStatic(TypeCache.Resolve("CGameManager"), "IsCureGame");
			if (obj is bool)
			{
				return (bool)obj;
			}
		}
		catch
		{
		}
		return GetBool(disease, "isCure");
	}

	private static bool IsSpeedRun(object disease)
	{
		try
		{
			if (ReadStatic(TypeCache.Resolve("CGameManager"), "gameType")?.ToString() == "SpeedRun")
			{
				return true;
			}
		}
		catch
		{
		}
		return GetBool(disease, "isSpeedRun");
	}

	private void AppendForts(StringBuilder sb, string label)
	{
		if (!CountForts(out var alive, out var destroyed))
		{
			return;
		}
		if (alive == 0 && destroyed == 0)
		{
			sb.Append(" No ").Append(label).Append(" bases yet.");
			return;
		}
		sb.Append(' ').Append(label).Append(": ")
			.Append(alive)
			.Append((alive == 1) ? " base standing" : " bases standing");
		if (destroyed > 0)
		{
			sb.Append(", ").Append(destroyed).Append(" destroyed");
		}
		sb.Append('.');
	}

	private bool CountForts(out int alive, out int destroyed)
	{
		alive = 0;
		destroyed = 0;
		try
		{
			if (!(ReflCache.ReadMember(GetWorldInstance(), "countries") is IList list))
			{
				return false;
			}
			foreach (object item in list)
			{
				string text = ReflCache.ReadMember(item, "fortState")?.ToString();
				if (!(text == "FORT_ALIVE"))
				{
					if (text == "FORT_DESTROYED")
					{
						destroyed++;
					}
				}
				else
				{
					alive++;
				}
			}
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static object ReadStatic(Type type, string name)
	{
		try
		{
			if (type == null)
			{
				return null;
			}
			PropertyInfo property = type.GetProperty(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null && property.GetGetMethod(nonPublic: true) != null)
			{
				return property.GetValue(null, null);
			}
			return type.GetField(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
		}
		catch
		{
			return null;
		}
	}

	private static object CallNoArg(object target, string method)
	{
		try
		{
			return ReflCache.Method(target?.GetType(), method, 0)?.Invoke(target, null);
		}
		catch
		{
			return null;
		}
	}

	private static string CallString(object target, string method)
	{
		return CallNoArg(target, method) as string;
	}

	private static string Localise(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return key;
		}
		try
		{
			Type type = TypeCache.Resolve("CLocalisationManager");
			if (type == null)
			{
				return key;
			}
			MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public);
			foreach (MethodInfo methodInfo in methods)
			{
				if (methodInfo.Name != "GetText")
				{
					continue;
				}
				ParameterInfo[] parameters = methodInfo.GetParameters();
				if (parameters.Length != 0 && !(parameters[0].ParameterType != typeof(string)))
				{
					object[] array = new object[parameters.Length];
					array[0] = key;
					for (int j = 1; j < parameters.Length; j++)
					{
						array[j] = (parameters[j].ParameterType.IsValueType ? Activator.CreateInstance(parameters[j].ParameterType) : null);
					}
					if (methodInfo.Invoke(null, array) is string text && !string.IsNullOrEmpty(text))
					{
						return text;
					}
				}
			}
		}
		catch
		{
		}
		return key;
	}

	private static int GetInt(object obj, string name)
	{
		try
		{
			object obj2 = ReflCache.ReadMember(obj, name);
			return (obj2 != null) ? Convert.ToInt32(obj2) : 0;
		}
		catch
		{
			return 0;
		}
	}

	private static long GetLong(object obj, string name)
	{
		try
		{
			object obj2 = ReflCache.ReadMember(obj, name);
			return (obj2 == null) ? 0 : Convert.ToInt64(obj2);
		}
		catch
		{
			return 0L;
		}
	}

	private void SpeakWorldStats()
	{
		object playerDisease = GetPlayerDisease();
		object worldInstance = GetWorldInstance();
		if (playerDisease == null || worldInstance == null)
		{
			_core.Speech.Speak("Stats not available", SpeechPriority.UI, null, interrupt: true);
			return;
		}
		try
		{
			string dlcModeName = GetDlcModeName(playerDisease);
			long num = 0L;
			try
			{
				FieldInfo field = worldInstance.GetType().GetField("totalPopulation", BindingFlags.Instance | BindingFlags.Public);
				if (field != null)
				{
					num = Convert.ToInt64(field.GetValue(worldInstance));
				}
			}
			catch
			{
			}
			if (IsCureGame(playerDisease))
			{
				dlcModeName = "CURE";
			}
			switch (dlcModeName)
			{
			case "SIMIAN_FLU":
			{
				float num12 = GetFloat(playerDisease, "globalInfectedPercent") * 100f;
				float num13 = GetFloat(playerDisease, "apeTotalInfectedPerc") * 100f;
				float num14 = GetFloat(playerDisease, "apeTotalHealthyPerc") * 100f;
				int num15 = (int)GetFloat(playerDisease, "apeIntelligence");
				string text4 = ApeTotals(playerDisease);
				SpeakWorld($"{PercentText(num12)} of humans infected, {WorldCountLong(worldInstance, "GetTotalDead"):N0} dead. {num13:0.0} percent apes infected, {num14:0.0} percent healthy. Ape intelligence {num15}." + ((text4 == null) ? "" : (" " + text4)));
				break;
			}
			case "NECROA":
			{
				bool @bool = GetBool(playerDisease, "zdayOrDone");
				float num5 = GetFloat(playerDisease, "globalInfectedPercent") * 100f;
				long num6 = (long)GetFloat(playerDisease, "GetCurrentTotalZombie");
				if (num6 == 0L)
				{
					try
					{
						MethodInfo method = playerDisease.GetType().GetMethod("GetCurrentTotalZombie", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
						if (method != null)
						{
							num6 = Convert.ToInt64(method.Invoke(playerDisease, null));
						}
					}
					catch
					{
					}
				}
				string text2 = (@bool ? $"Z-Day active, {num6:N0} zombies, " : "");
				SpeakWorld(text2 + $"{PercentText(num5)} infected, {WorldCountLong(worldInstance, "GetTotalInfected"):N0} people. {WorldCountLong(worldInstance, "GetTotalDead"):N0} dead. World population {num:N0}.");
				break;
			}
			case "CURE":
			{
				int num7 = (int)GetFloat(playerDisease, "numCountriesIntel");
				long recovered = GetLong(playerDisease, "totalHealthyRecoveredIntelGUI");
				string text3 = $"{GetLong(playerDisease, "totalInfectedIntelGUI"):N0} known infected, {GetLong(playerDisease, "totalDeadIntelGUI"):N0} dead";
				if (recovered > 0)
				{
					text3 += $", {recovered:N0} recovered";
				}
				string reasons = AuthorityLosses(playerDisease);
				SpeakWorld($"{text3}. Intelligence on {num7} {((num7 == 1) ? "country" : "countries")}.{reasons} World population {num:N0}.");
				break;
			}
			default:
			{
				float num2 = GetFloat(playerDisease, "globalInfectedPercent") * 100f;
				long num3 = WorldCountLong(worldInstance, "GetTotalInfected");
				long num4 = WorldCountLong(worldInstance, "GetTotalDead");
				string text = "";
				if (num3 >= 0)
				{
					text += $" {num3:N0} infected.";
				}
				if (num4 >= 0)
				{
					text += $" {num4:N0} dead.";
				}
				long extra = GetLong(playerDisease, "totalZombie");
				if (extra > 0 || PopWords.ExtraName != null)
				{
					text += $" {extra:N0} zombies.";
				}
				SpeakWorld(PopWords.Adjust($"{PercentText(num2)} infected.{text}") + $" World population {num:N0}.");
				break;
			}
			}
		}
		catch
		{
			_core.Speech.Speak("Stats read failed", SpeechPriority.UI, null, interrupt: true);
		}
	}

	private static string PercentText(float percent)
	{
		return (percent > 0f && percent < 0.1f) ? "Under 0.1 percent" : $"{percent:0.0} percent";
	}

	/// <summary>Why authority is falling, as the cure world screen lists it.</summary>
	private static string AuthorityLosses(object disease)
	{
		try
		{
			if (!(ReflCache.Method(disease.GetType(), "GetTopAuthorityLossReasons", 1)?.Invoke(disease, new object[1] { 3 }) is IEnumerable enumerable))
			{
				return "";
			}
			List<string> list = new List<string>();
			foreach (object item in enumerable)
			{
				list.Add(item.ToString());
			}
			return (list.Count == 0) ? "" : (" Authority lost to " + string.Join(", ", list.ToArray()) + ".");
		}
		catch
		{
			return "";
		}
	}

	private void SpeakCureProgress()
	{
		object playerDisease = GetPlayerDisease();
		if (playerDisease == null)
		{
			_core.Speech.Speak("Cure progress not available", SpeechPriority.UI, null, interrupt: true);
			return;
		}
		try
		{
			StringBuilder stringBuilder = new StringBuilder();
			string dlcModeName = GetDlcModeName(playerDisease);
			if (IsCureGame(playerDisease))
			{
				AppendVaccineStats(stringBuilder, playerDisease);
				AppendCureDetail(stringBuilder, playerDisease);
				_core.Speech.Speak(PopWords.Adjust(stringBuilder.ToString().TrimStart()), SpeechPriority.UI, null, interrupt: true);
				return;
			}
			if (dlcModeName == "XENOLITH_TYPE")
			{
				AppendXenolithStats(stringBuilder, playerDisease);
				AppendCureDetail(stringBuilder, playerDisease);
				_core.Speech.Speak(PopWords.Adjust(stringBuilder.ToString().TrimStart()), SpeechPriority.UI, null, interrupt: true);
				return;
			}
			float @float = GetFloat(playerDisease, "cureCompletePercent");
			if (@float == 0f)
			{
				@float = GetFloat(playerDisease, "cureCompletePerc");
			}
			@float *= 100f;
			if (GetBool(playerDisease, "cureFlag"))
			{
				stringBuilder.Append("Cure complete.");
			}
			else
			{
				stringBuilder.Append($"Cure {@float:0.0} percent complete.");
			}
			if (dlcModeName == "NEURAX")
			{
				stringBuilder.Append(" Transcendence: ").Append(GetBool(playerDisease, "transcendenceFlag") ? "achieved" : "not yet").Append('.');
			}
			AppendCureDetail(stringBuilder, playerDisease);
			_core.Speech.Speak(PopWords.Adjust(stringBuilder.ToString()), SpeechPriority.UI, null, interrupt: true);
		}
		catch
		{
			_core.Speech.Speak("Cure read failed", SpeechPriority.UI, null, interrupt: true);
		}
	}

	private void AppendCureDetail(StringBuilder sb, object disease)
	{
		try
		{
			float @float = GetFloat(disease, "cureResearchAllocationAverage");
			sb.Append(" Research priority ").Append((@float > 0.4f) ? "high" : ((@float > 0.1f) ? "medium" : ((@float > 0f) ? "low" : "none"))).Append('.');
			long daily = GetLong(disease, "globalCureResearchThisTurn");
			if (daily > 0 && @float > 0f && GetBool(disease, "isXenolithType"))
			{
				sb.Append($" Daily research {daily:N0}.");
			}
			int @int = GetInt(disease, "CureDaysRemaining");
			if (@int > 0)
			{
				sb.Append(' ').Append(@int).Append((@int == 1) ? " day" : " days")
					.Append(" left at the current rate.");
			}
			else if (@float > 0f)
			{
				sb.Append(" Time remaining unknown.");
			}
			string value = TopCureContributors(disease);
			if (!string.IsNullOrEmpty(value))
			{
				sb.Append(" Leading research: ").Append(value).Append('.');
			}
		}
		catch (Exception ex)
		{
			PIALog.Info("AppendCureDetail failed: " + ex.Message);
		}
	}

	private static string TopCureContributors(object disease)
	{
		try
		{
			if (!(CallNoArg(disease, "GetTopCureContributors") is IEnumerable enumerable))
			{
				return null;
			}
			List<string> list = new List<string>();
			foreach (object item in enumerable)
			{
				if (item != null)
				{
					string text = Localise(ReflCache.ReadMember(item, "name") as string);
					if (!string.IsNullOrEmpty(text) && !list.Contains(text))
					{
						list.Add(text);
					}
				}
			}
			return (list.Count == 0) ? null : string.Join(", ", list.ToArray());
		}
		catch
		{
			return null;
		}
	}

	private string RouteTotals()
	{
		try
		{
			if (!(ReflCache.ReadMember(GetWorldInstance(), "countries") is IEnumerable enumerable))
			{
				return null;
			}
			int num = 0;
			int num2 = 0;
			int num3 = 0;
			int num4 = 0;
			int num5 = 0;
			int num6 = 0;
			foreach (object item in enumerable)
			{
				if (item == null)
				{
					continue;
				}
				if (GetBool(item, "borderStatus"))
				{
					num++;
				}
				else
				{
					num2++;
				}
				if (GetBool(item, "hasAirport"))
				{
					if (GetBool(item, "airportStatus"))
					{
						num3++;
					}
					else
					{
						num4++;
					}
				}
				if (GetBool(item, "hasPorts"))
				{
					if (GetBool(item, "portStatus"))
					{
						num5++;
					}
					else
					{
						num6++;
					}
				}
			}
			if (num + num2 == 0)
			{
				return null;
			}
			return $"Land borders {num} open, {num2} closed. Airports {num3} open, {num4} closed. Ports {num5} open, {num6} closed.";
		}
		catch
		{
			return null;
		}
	}

	private string ApeTotals(object playerDisease)
	{
		try
		{
			long @long = GetLong(GetWorldInstance(), "apeTotalPopulation");
			long num = ToLong(CallNoArg(playerDisease, "GetCurrentTotalInfectedApes"));
			long num2 = ToLong(CallNoArg(playerDisease, "GetCurrentTotalDeadApes"));
			long num3 = Math.Max(0L, @long - num - num2);
			if (@long <= 1)
			{
				return null;
			}
			return $"{@long:N0} apes: {num3:N0} wild, {num:N0} intelligent, {num2:N0} dead.";
		}
		catch
		{
			return null;
		}
	}

	private static long ToLong(object o)
	{
		try
		{
			return (o == null) ? 0 : Convert.ToInt64(o);
		}
		catch
		{
			return 0L;
		}
	}

	private static string GameDate()
	{
		try
		{
			return ReflCache.Method(TypeCache.Resolve("CGameManager"), "GetDisplayDate", 0)?.Invoke(null, null) as string;
		}
		catch
		{
			return null;
		}
	}

	private void SpeakWorld(string body)
	{
		StringBuilder stringBuilder = new StringBuilder(body);
		string value = RouteTotals();
		if (!string.IsNullOrEmpty(value))
		{
			stringBuilder.Append(' ').Append(value);
		}
		body = stringBuilder.ToString();
		string text = WorldStatusLine();
		_core.Speech.Speak(string.IsNullOrEmpty(text) ? body : (text + ". " + body), SpeechPriority.UI, null, interrupt: true);
	}

	private static string WorldStatusLine()
	{
		try
		{
			return (ReflCache.Method(TypeCache.Resolve("CGameManager"), "GetWorldDefconText", 0)?.Invoke(null, null) as string)?.TrimEnd('.', ' ');
		}
		catch
		{
			return null;
		}
	}

	private static string GetDlcModeName(object disease)
	{
		try
		{
			return ReflCache.ReadMember(disease, "diseaseType")?.ToString();
		}
		catch
		{
			return null;
		}
	}

	private static bool GetBool(object obj, string name)
	{
		try
		{
			object obj2 = ReflCache.ReadMember(obj, name);
			if (obj2 != null)
			{
				return Convert.ToBoolean(obj2);
			}
		}
		catch
		{
		}
		return false;
	}

	private void ToggleMpMapView()
	{
		if (!MpInfo.IsMultiplayer)
		{
			_core.Speech.Speak("The map view switch is only available in multiplayer.", SpeechPriority.UI, null, interrupt: true);
			return;
		}
		try
		{
			Type type = TypeCache.Resolve("CWorldScreenMP");
			object obj = type?.GetField("InstanceMP", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			if (obj == null)
			{
				_core.Speech.Speak("The multiplayer map is not ready yet.", SpeechPriority.UI, null, interrupt: true);
				return;
			}
			MethodInfo methodInfo = ReflCache.Method(type, "ToggleCountryListRight", 0);
			if (methodInfo == null)
			{
				_core.Speech.Speak("This build has no map view switch.", SpeechPriority.UI, null, interrupt: true);
				return;
			}
			methodInfo.Invoke(obj, null);
			string text = MapViewName(obj);
			PIALog.Info("ToggleMpMapView -> " + text);
			_core.Speech.Speak("Map view: " + text + ".", SpeechPriority.UI, null, interrupt: true);
			RefreshBoundScreen();
		}
		catch (Exception ex)
		{
			PIALog.Info("ToggleMpMapView failed: " + ex.Message);
			_core.Speech.Speak("Could not switch the map view.", SpeechPriority.UI, null, interrupt: true);
		}
	}

	private string MapViewName(object screen)
	{
		return GetInt(screen, "stateToggleState") switch
		{
			1 => "your plague", 
			2 => MpInfo.OtherWord + "'s plague", 
			3 => "both plagues", 
			_ => "unknown", 
		};
	}

	private void RefreshBoundScreen()
	{
		try
		{
			Type.GetType("Accessibility.AccessibilityMgr", throwOnError: false)?.GetMethod("RefreshActiveBinder", BindingFlags.Static | BindingFlags.Public)?.Invoke(null, null);
		}
		catch (Exception ex)
		{
			PIALog.Info("RefreshBoundScreen failed: " + ex.Message);
		}
	}

	private void SpeakDay()
	{
		object worldInstance = GetWorldInstance();
		if (worldInstance == null)
		{
			_core.Speech.Speak("Day not available", SpeechPriority.UI, null, interrupt: true);
			return;
		}
		try
		{
			PropertyInfo property = worldInstance.GetType().GetProperty("DiseaseTurn", BindingFlags.Instance | BindingFlags.Public);
			int num = ((property != null) ? Convert.ToInt32(property.GetValue(worldInstance, null)) : 0);
			string text = GameDate();
			_core.Speech.Speak(string.IsNullOrEmpty(text) ? ("Day " + num) : ("Day " + num + ", " + text), SpeechPriority.UI, null, interrupt: true);
		}
		catch
		{
			_core.Speech.Speak("Day read failed", SpeechPriority.UI, null, interrupt: true);
		}
	}

	private void SpeakLatestNews()
	{
		try
		{
			if (!((Type.GetType("Accessibility.AccessibilityMgr", throwOnError: false)?.GetMethod("GetRecentNews", BindingFlags.Static | BindingFlags.Public))?.Invoke(null, null) is IEnumerable enumerable))
			{
				_core.Speech.Speak("No recent news.", SpeechPriority.UI, null, interrupt: true);
				return;
			}
			foreach (object item in enumerable)
			{
				string text = item?.GetType().GetField("Text")?.GetValue(item) as string;
				int num = (int)(item?.GetType().GetField("Day")?.GetValue(item) ?? ((object)0));
				if (!string.IsNullOrEmpty(text))
				{
					string text2 = ((num > 0) ? ("Day " + num + ": " + text) : text);
					_core.Speech.Speak(text2, SpeechPriority.UI, null, interrupt: true);
					return;
				}
			}
			_core.Speech.Speak("No recent news.", SpeechPriority.UI, null, interrupt: true);
		}
		catch
		{
			_core.Speech.Speak("News read failed.", SpeechPriority.UI, null, interrupt: true);
		}
	}

	private void SpeakAbilityList()
	{
		_core.Speech.Speak(AbilityTargeting.List(), SpeechPriority.UI, null, interrupt: true);
	}

	private void SpeakDiagnosticState()
	{
		try
		{
			StringBuilder stringBuilder = new StringBuilder();
			AccessibleScreen activeScreen = _core.ActiveScreen;
			if (activeScreen == null)
			{
				stringBuilder.Append("No active screen. Try F8 to toggle accessibility, or press Backspace to back out.");
			}
			else
			{
				stringBuilder.Append(activeScreen.Name);
				AccessibleItem current = activeScreen.Current;
				stringBuilder.Append((current != null) ? (", focus " + (current.Label ?? "unlabeled")) : ", no focus");
				InputMgr input = _core.Input;
				if (input != null && input.IsBlocked)
				{
					stringBuilder.Append(", BLOCKED");
				}
				stringBuilder.Append('.');
			}
			string text = stringBuilder.ToString();
			_core.Speech.Speak(text, SpeechPriority.Critical, null, interrupt: true);
			PIALog.Info("F12 STATE: " + text);
		}
		catch (Exception e)
		{
			_core.Speech.Speak("Diagnostic failed.", SpeechPriority.UI, null, interrupt: true);
			PIALog.Error("SpeakDiagnosticState", e);
		}
	}

	private void DeepStateDump()
	{
		try
		{
			PIALog.Info("==================== DEEP STATE DUMP ====================");
			PIALog.Info("PIE access version: " + PlagueIncAccessConstants.PIA_VERSION);
			PIALog.Info("Speech backend: " + (_core?.Reader?.Name ?? "<null>"));
			AccessibleScreen accessibleScreen = _core?.ActiveScreen;
			if (accessibleScreen == null)
			{
				PIALog.Info("ActiveScreen: <null>");
			}
			else
			{
				PIALog.Info("ActiveScreen: '" + accessibleScreen.Name + "' (Type=" + accessibleScreen.GetType().Name + ")");
				PIALog.Info("  ItemCount: " + accessibleScreen.ItemCount);
				AccessibleItem current = accessibleScreen.Current;
				PIALog.Info("  Current: " + ((current == null) ? "<null>" : ("'" + current.Label + "' (role=" + current.Role.ToString() + ")")));
				for (int i = 0; i < accessibleScreen.ItemCount; i++)
				{
					AccessibleItem itemAt = accessibleScreen.GetItemAt(i);
					if (itemAt == null)
					{
						PIALog.Info("  [" + i + "] <null>");
						continue;
					}
					PIALog.Info("  [" + i + "] '" + itemAt.Label + "' role=" + itemAt.Role.ToString() + " disabled=" + itemAt.IsDisabled + " onActivate=" + (itemAt.OnActivate != null) + " onFocus=" + (itemAt.OnFocus != null) + " onLeft=" + (itemAt.OnLeft != null) + " onRight=" + (itemAt.OnRight != null) + " hasDesc=" + (!string.IsNullOrEmpty(itemAt.Description) || itemAt.DescriptionProvider != null) + " group=" + (itemAt.Group ?? "-"));
				}
			}
			try
			{
				Type type = Type.GetType("Accessibility.AccessibilityMgr", throwOnError: false);
				if (type != null)
				{
					FieldInfo field = type.GetField("s_activeBinder", BindingFlags.Static | BindingFlags.NonPublic);
					FieldInfo field2 = type.GetField("s_activeInstance", BindingFlags.Static | BindingFlags.NonPublic);
					FieldInfo field3 = type.GetField("s_backgroundBinder", BindingFlags.Static | BindingFlags.NonPublic);
					FieldInfo field4 = type.GetField("s_backgroundInstance", BindingFlags.Static | BindingFlags.NonPublic);
					FieldInfo field5 = type.GetField("s_binders", BindingFlags.Static | BindingFlags.NonPublic);
					object obj = field?.GetValue(null);
					object obj2 = field2?.GetValue(null);
					object obj3 = field3?.GetValue(null);
					object obj4 = field4?.GetValue(null);
					PIALog.Info("AccessibilityMgr.s_activeBinder: " + (obj?.GetType().Name ?? "<null>"));
					PIALog.Info("AccessibilityMgr.s_activeInstance: " + (obj2?.GetType().Name ?? "<null>"));
					PIALog.Info("AccessibilityMgr.s_backgroundBinder: " + (obj3?.GetType().Name ?? "<null>"));
					PIALog.Info("AccessibilityMgr.s_backgroundInstance: " + (obj4?.GetType().Name ?? "<null>"));
					PIALog.Info("AccessibilityMgr.s_binders: " + ((field5?.GetValue(null) as IDictionary)?.Count ?? 0) + " registered");
				}
			}
			catch (Exception e)
			{
				PIALog.Error("dump AccessibilityMgr", e);
			}
			PIALog.Info("InputContext.IsBlocked: " + _core?.Input?.IsBlocked);
			PIALog.Info("InputContext.Top: " + (_core?.Input?.Top?.Name ?? "<null>"));
			try
			{
				Type type2 = Type.GetType("HarmonyLib.Harmony, 0Harmony", throwOnError: false);
				if (type2 != null)
				{
					IEnumerable enumerable = type2.GetMethod("GetAllPatchedMethods", BindingFlags.Static | BindingFlags.Public)?.Invoke(null, null) as IEnumerable;
					int num = 0;
					if (enumerable != null)
					{
						foreach (object item in enumerable)
						{
							_ = item;
							num++;
						}
					}
					PIALog.Info("Harmony: " + num + " methods patched total.");
				}
				else
				{
					PIALog.Info("Harmony: not loaded");
				}
			}
			catch (Exception e2)
			{
				PIALog.Error("dump Harmony", e2);
			}
			try
			{
				object obj5 = TypeCache.Resolve("World")?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
				PIALog.Info("World.instance: " + ((obj5 != null) ? "alive" : "<null>"));
				object playerDisease = GetPlayerDisease();
				if (playerDisease != null)
				{
					string text = (playerDisease.GetType().GetField("name", BindingFlags.Instance | BindingFlags.Public)?.GetValue(playerDisease) as string) ?? "?";
					PIALog.Info("Player disease: name='" + text + "' type=" + ((playerDisease.GetType().GetField("diseaseType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(playerDisease))?.ToString() ?? "?"));
				}
			}
			catch (Exception e3)
			{
				PIALog.Error("dump game state", e3);
			}
			try
			{
				Type type3 = Type.GetType("UnityExplorer.ExplorerStandalone, UnityExplorer.STANDALONE.Mono", throwOnError: false);
				PIALog.Info("UnityExplorer loaded: " + (type3 != null));
			}
			catch
			{
			}
			PIALog.Info("================== END DEEP STATE DUMP ==================");
			_core?.Speech?.Speak("State dump written to log.", SpeechPriority.Critical, null, interrupt: true);
		}
		catch (Exception ex)
		{
			AccessibilityUtils.LogFatalError(ex);
			_core?.Speech?.Speak("Dump failed: " + ex.Message, SpeechPriority.Critical, null, interrupt: true);
		}
	}

	public void DumpScreenTree()
	{
		try
		{
			PIALog.Info("==================== SCREEN TREE DUMP ====================");
			PIALog.Info("PIE access " + PlagueIncAccessConstants.PIA_VERSION);
			AccessibleScreen accessibleScreen = _core?.ActiveScreen;
			PIALog.Info("Mod ActiveScreen: " + ((accessibleScreen == null) ? "<null>" : ("'" + accessibleScreen.Name + "' items=" + accessibleScreen.ItemCount + " current='" + (accessibleScreen.Current?.Label ?? "<none>") + "'")));
			int nodes = 0;
			int sceneCount = SceneManager.sceneCount;
			for (int i = 0; i < sceneCount; i++)
			{
				if (nodes >= 4000)
				{
					break;
				}
				Scene sceneAt = SceneManager.GetSceneAt(i);
				if (!sceneAt.isLoaded)
				{
					continue;
				}
				GameObject[] rootGameObjects = sceneAt.GetRootGameObjects();
				foreach (GameObject gameObject in rootGameObjects)
				{
					if (!(gameObject == null) && gameObject.activeInHierarchy)
					{
						WalkNode(gameObject.transform, 0, 20, ref nodes, 4000);
						if (nodes >= 4000)
						{
							break;
						}
					}
				}
			}
			PIALog.Info("==================== END SCREEN TREE (" + nodes + " nodes" + ((nodes >= 4000) ? ", TRUNCATED" : "") + ") ====================");
			_core?.Speech?.Speak("Screen tree dumped to log.", SpeechPriority.Critical, null, interrupt: true);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			_core?.Speech?.Speak("Screen dump failed.", SpeechPriority.Critical, null, interrupt: true);
		}
	}

	private static void WalkNode(Transform t, int depth, int maxDepth, ref int nodes, int maxNodes)
	{
		if (t == null || nodes >= maxNodes || depth > maxDepth)
		{
			return;
		}
		GameObject gameObject = t.gameObject;
		if (gameObject == null || !gameObject.activeInHierarchy)
		{
			return;
		}
		string text = new string(' ', depth * 2);
		string text2 = ExtractText(gameObject);
		string text3 = ExtractTags(gameObject);
		string text4 = ExtractScripts(gameObject);
		string text5 = text + gameObject.name;
		if (!string.IsNullOrEmpty(text4))
		{
			text5 = text5 + "  script=" + text4;
		}
		if (!string.IsNullOrEmpty(text2))
		{
			text5 = text5 + "  text=\"" + text2 + "\"";
		}
		if (!string.IsNullOrEmpty(text3))
		{
			text5 = text5 + "  [" + text3 + "]";
		}
		PIALog.Info(text5);
		nodes++;
		int childCount = t.childCount;
		for (int i = 0; i < childCount; i++)
		{
			if (nodes >= maxNodes)
			{
				break;
			}
			WalkNode(t.GetChild(i), depth + 1, maxDepth, ref nodes, maxNodes);
		}
	}

	private static string ExtractScripts(GameObject go)
	{
		try
		{
			StringBuilder stringBuilder = null;
			Component[] components = go.GetComponents<Component>();
			foreach (Component component in components)
			{
				if (component == null)
				{
					continue;
				}
				string name = component.GetType().Name;
				if (name.EndsWith("Screen") || name.EndsWith("SubScreen") || name.EndsWith("Overlay") || name.EndsWith("Menu") || name.EndsWith("Manager") || name.EndsWith("Controller") || name.EndsWith("Panel") || name.EndsWith("Popup") || name.EndsWith("UI") || name.Contains("Multiplayer") || name.Contains("Lobby") || name.Contains("Coop") || name.Contains("GameMode"))
				{
					if (stringBuilder == null)
					{
						stringBuilder = new StringBuilder();
					}
					if (stringBuilder.Length > 0)
					{
						stringBuilder.Append(',');
					}
					stringBuilder.Append(name);
				}
			}
			return stringBuilder?.ToString();
		}
		catch
		{
			return null;
		}
	}

	private static string ExtractText(GameObject go)
	{
		try
		{
			Component[] components = go.GetComponents<Component>();
			foreach (Component component in components)
			{
				if (component == null)
				{
					continue;
				}
				string name = component.GetType().Name;
				switch (name)
				{
				default:
					if (!name.Contains("Label") && !name.Contains("Text"))
					{
						continue;
					}
					break;
				case "UILabel":
				case "UIInput":
				case "UI2DSprite":
					break;
				}
				string text = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
				if (!string.IsNullOrEmpty(text))
				{
					return text.Replace("\n", " ").Replace("\r", " ").Trim();
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static string ExtractTags(GameObject go)
	{
		try
		{
			StringBuilder stringBuilder = new StringBuilder();
			Component[] components = go.GetComponents<Component>();
			foreach (Component component in components)
			{
				if (component == null)
				{
					continue;
				}
				string name = component.GetType().Name;
				string text = null;
				switch (name)
				{
				case "UIButton":
				case "UIButtonMessage":
				case "UIImageButton":
					text = "button";
					break;
				case "UIToggle":
					text = "toggle";
					break;
				case "UISlider":
					text = "slider";
					break;
				case "UIInput":
					text = "input";
					break;
				case "UIWidgetContainer":
					text = "widget";
					break;
				default:
					if (name.Contains("Collider"))
					{
						text = "clickable";
					}
					break;
				}
				if (text != null)
				{
					if (stringBuilder.Length > 0)
					{
						stringBuilder.Append(',');
					}
					stringBuilder.Append(text);
				}
			}
			return stringBuilder.ToString();
		}
		catch
		{
			return null;
		}
	}

	private void SelfHeal()
	{
		try
		{
			MethodInfo methodInfo = Type.GetType("Accessibility.AccessibilityMgr", throwOnError: false)?.GetMethod("ForceRebindActiveScreen", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (methodInfo != null)
			{
				methodInfo.Invoke(null, null);
				_core.Speech.Speak("Reset. Re-bound active screen.", SpeechPriority.Critical, null, interrupt: true);
			}
			else
			{
				_core.Speech.Speak("Self-heal unavailable.", SpeechPriority.Critical, null, interrupt: true);
			}
		}
		catch (Exception ex)
		{
			AccessibilityUtils.LogFatalError(ex);
			_core.Speech.Speak("Self-heal failed: " + ex.Message, SpeechPriority.Critical, null, interrupt: true);
		}
	}

	private void ChangeSpeed(SpeedOp op)
	{
		PIALog.Info("ChangeSpeed op=" + op.ToString() + " — Alt+F-key dispatched.");
		try
		{
			Type type = TypeCache.Resolve("CHUDScreen");
			if (type == null)
			{
				PIALog.Warn("ChangeSpeed: CHUDScreen type not resolved.");
				_core.Speech.Speak("Time controls only work in gameplay.", SpeechPriority.UI, null, interrupt: true);
				return;
			}
			object obj = type.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			if (obj == null)
			{
				PIALog.Warn("ChangeSpeed: CHUDScreen.instance is null (between screens?).");
				_core.Speech.Speak("Game not running.", SpeechPriority.UI, null, interrupt: true);
				return;
			}
			string text = op switch
			{
				SpeedOp.Up => "IncreaseSpeed", 
				SpeedOp.Toggle => "ToggleSpeed", 
				_ => "DecreaseSpeed", 
			};
			MethodInfo method = type.GetMethod(text, BindingFlags.Instance | BindingFlags.NonPublic);
			if (method == null)
			{
				PIALog.Warn("ChangeSpeed: " + text + " method not found.");
				_core.Speech.Speak("Speed control unavailable.", SpeechPriority.UI, null, interrupt: true);
				return;
			}
			Type parameterType = method.GetParameters()[0].ParameterType;
			object obj2 = null;
			try
			{
				obj2 = Enum.Parse(parameterType, "START");
			}
			catch
			{
				obj2 = Enum.ToObject(parameterType, 1);
			}
			int num = ReadCurrentSpeed();
			method.Invoke(obj, new object[1] { obj2 });
			int num2 = ReadCurrentSpeed();
			PIALog.Info("ChangeSpeed " + op.ToString() + ": " + num + " → " + num2);
			if (num == num2 && op != 0 && num >= 0)
			{
				int num3 = ((op == SpeedOp.Up) ? Math.Min(3, num + 1) : Math.Max(0, num - 1));
				if (num3 != num)
				{
					MethodInfo method2 = type.GetMethod("SetSpeed", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { typeof(int) }, null);
					if (method2 != null)
					{
						method2.Invoke(obj, new object[1] { num3 });
						PIALog.Info("ChangeSpeed fallback SetSpeed(" + num3 + ") applied.");
					}
					else
					{
						PIALog.Warn("ChangeSpeed: SetSpeed(int) not found for fallback.");
					}
				}
			}
			AnnounceCurrentSpeed();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			_core.Speech.Speak("Speed control failed.", SpeechPriority.UI, null, interrupt: true);
		}
	}

	internal static int ReadCurrentSpeed()
	{
		try
		{
			object obj = (TypeCache.Resolve("CGameManager")?.GetField("game", BindingFlags.Static | BindingFlags.Public))?.GetValue(null);
			if (obj == null)
			{
				return -1;
			}
			PropertyInfo property = obj.GetType().GetProperty("WantedSpeed", BindingFlags.Instance | BindingFlags.Public);
			if (property == null)
			{
				return -1;
			}
			return Convert.ToInt32(property.GetValue(obj, null));
		}
		catch
		{
			return -1;
		}
	}

	private void ReadTutorialStep()
	{
		try
		{
			Type type = TypeCache.Resolve("TutorialSystem");
			if (type == null)
			{
				_core.Speech.Speak("No tutorial system found.", SpeechPriority.UI, null, interrupt: true);
				return;
			}
			MethodInfo method = type.GetMethod("IsModuleActive", BindingFlags.Static | BindingFlags.Public, null, new Type[1] { typeof(string) }, null);
			if (!(method != null) || !(bool)method.Invoke(null, new object[1] { "" }))
			{
				_core.Speech.Speak("No tutorial step currently active.", SpeechPriority.UI, null, interrupt: true);
				return;
			}
			string text = type.GetMethod("GetActiveModuleName", BindingFlags.Static | BindingFlags.Public)?.Invoke(null, null) as string;
			if (string.IsNullOrEmpty(text))
			{
				text = "(unnamed)";
			}
			_core.Speech.Speak("Tutorial active. Module: " + text + ".", SpeechPriority.UI, null, interrupt: true);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			_core.Speech.Speak("Tutorial read failed.", SpeechPriority.UI, null, interrupt: true);
		}
	}

	private void SkipTutorialAll()
	{
		try
		{
			Type type = TypeCache.Resolve("TutorialSystem");
			if (type == null)
			{
				_core.Speech.Speak("Cannot find tutorial system.", SpeechPriority.Critical, null, interrupt: true);
				return;
			}
			MethodInfo method = type.GetMethod("DisableTutorial", BindingFlags.Static | BindingFlags.Public);
			if (method == null)
			{
				_core.Speech.Speak("Tutorial skip unavailable.", SpeechPriority.UI, null, interrupt: true);
				return;
			}
			method.Invoke(null, null);
			_core.Speech.Speak("Tutorial disabled. All remaining tutorial popups skipped.", SpeechPriority.Critical, null, interrupt: true);
			PIALog.Info("TutorialSkipAll: TutorialSystem.DisableTutorial() invoked.");
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			_core.Speech.Speak("Tutorial skip failed.", SpeechPriority.UI, null, interrupt: true);
		}
	}

	private void SpeakBuffer(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		try
		{
			_core.Speech.Speak(text, SpeechPriority.UI, null, interrupt: true);
		}
		catch
		{
		}
	}

	private void AnnounceCurrentSpeed()
	{
		try
		{
			object obj = (TypeCache.Resolve("CGameManager")?.GetField("game", BindingFlags.Static | BindingFlags.Public))?.GetValue(null);
			if (obj == null)
			{
				_core.Speech.Speak("Game speed unknown.", SpeechPriority.UI, null, interrupt: true);
				return;
			}
			PropertyInfo property = obj.GetType().GetProperty("WantedSpeed", BindingFlags.Instance | BindingFlags.Public);
			int num = ((property != null) ? Convert.ToInt32(property.GetValue(obj, null)) : (-1));
			string text = num switch
			{
				3 => "Speed very fast", 
				2 => "Speed fast", 
				1 => "Speed normal", 
				0 => "Game paused", 
				_ => "Speed " + num, 
			};
			_core.Speech.Speak(text + ".", SpeechPriority.Critical, null, interrupt: true);
		}
		catch
		{
		}
	}

	private void ToggleAutoPop()
	{
		try
		{
			Type.GetType("Accessibility.AccessibilityMgr", throwOnError: false)?.GetMethod("ToggleAutoPopBubbles", BindingFlags.Static | BindingFlags.Public)?.Invoke(null, null);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			_core.Speech.Speak("Toggle failed.", SpeechPriority.UI, null, interrupt: true);
		}
	}

	private void PopBubblesAndAnnounce()
	{
		AccessibilityMgr.PopBubbles();
	}

	private void SpeakDiseaseSummary()
	{
		object playerDisease = GetPlayerDisease();
		if (playerDisease == null)
		{
			_core.Speech.Speak("Disease not available", SpeechPriority.UI, null, interrupt: true);
			return;
		}
		try
		{
			string text = (playerDisease.GetType().GetField("name", BindingFlags.Instance | BindingFlags.Public)?.GetValue(playerDisease) as string) ?? "Disease";
			if (IsCureGame(playerDisease))
			{
				string known = "No new disease discovered yet.";
				if (GetBool(playerDisease, "diseaseNoticed"))
				{
					known = $"{text}. Estimated fatality rate {GetFloat(playerDisease, "estimatedDeathRate") * 100f:0.0} percent. Average change, infections {Mathf.Max(0f, GetFloat(playerDisease, "infectedWeekly")):0.#} percent, deaths {Mathf.Max(0f, GetFloat(playerDisease, "deadWeekly")):0.#} percent.";
				}
				_core.Speech.Speak(PopWords.Adjust(known), SpeechPriority.UI, null, interrupt: true);
				return;
			}
			float @float = GetFloat(playerDisease, "globalInfectiousness");
			float float2 = GetFloat(playerDisease, "globalSeverity");
			float float3 = GetFloat(playerDisease, "globalLethality");
			float float4 = GetFloat(playerDisease, "globalAirRate");
			float float5 = GetFloat(playerDisease, "globalSeaRate");
			float float6 = GetFloat(playerDisease, "globalLandRate");
			_core.Speech.Speak(PopWords.Adjust($"{text}. Infectiousness {@float:0.0}, severity {float2:0.0}, lethality {float3:0.0}. Air {float4:0.0}, sea {float5:0.0}, land {float6:0.0}."), SpeechPriority.UI, null, interrupt: true);
		}
		catch
		{
			_core.Speech.Speak("Disease read failed", SpeechPriority.UI, null, interrupt: true);
		}
	}

	private static float GetFloat(object obj, string propName)
	{
		try
		{
			object obj2 = ReflCache.ReadMember(obj, propName);
			return (obj2 == null) ? 0f : Convert.ToSingle(obj2);
		}
		catch
		{
			return 0f;
		}
	}

	private static string FindAnyUILabel(Transform root, bool mustBeActive)
	{
		if (root == null)
		{
			return null;
		}
		Stack<Transform> stack = new Stack<Transform>();
		stack.Push(root);
		while (stack.Count > 0)
		{
			Transform transform = stack.Pop();
			if (mustBeActive && !transform.gameObject.activeInHierarchy)
			{
				continue;
			}
			Component[] components = transform.GetComponents<Component>();
			foreach (Component component in components)
			{
				if (component == null || component.GetType().Name != "UILabel")
				{
					continue;
				}
				try
				{
					string text = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
					if (!string.IsNullOrEmpty(text) && text.Trim().Length > 1)
					{
						return text;
					}
				}
				catch
				{
				}
			}
			for (int j = 0; j < transform.childCount; j++)
			{
				stack.Push(transform.GetChild(j));
			}
		}
		return null;
	}
}
