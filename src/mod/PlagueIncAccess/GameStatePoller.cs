using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Accessibility;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace PlagueIncAccess;

public sealed class GameStatePoller : MonoBehaviour
{
	private const float TICK_INTERVAL = 0.5f;

	private float _nextTick;

	private int _lastDna = int.MinValue;

	private int _lastDay = int.MinValue;

	private int _lastCureMilestone = -1;

	private static readonly int[] CureMilestones = new int[5] { 10, 25, 50, 75, 90 };

	private readonly HashSet<string> _seenContinents = new HashSet<string>(StringComparer.Ordinal);

	private readonly HashSet<string> _destroyedCountries = new HashSet<string>(StringComparer.Ordinal);

	private bool _worldSnapshotSeeded;

	private readonly Dictionary<string, bool> _lastAirport = new Dictionary<string, bool>(StringComparer.Ordinal);

	private readonly Dictionary<string, bool> _lastPort = new Dictionary<string, bool>(StringComparer.Ordinal);

	private readonly Dictionary<string, bool> _lastBorder = new Dictionary<string, bool>(StringComparer.Ordinal);

	private readonly Dictionary<string, bool> _lastNuked = new Dictionary<string, bool>(StringComparer.Ordinal);

	private void Update()
	{
		if (Time.unscaledTime < _nextTick)
		{
			return;
		}
		_nextTick = Time.unscaledTime + 0.5f;
		try
		{
			Tick();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private void Tick()
	{
		Type type = Type.GetType("Accessibility.AccessibilityMgr", throwOnError: false);
		if (!((type?.GetField("s_core", BindingFlags.Static | BindingFlags.NonPublic))?.GetValue(null) is AccessibilityCore { Enabled: not false } accessibilityCore))
		{
			return;
		}
		object obj = Accessibility.AccessibilityMgr.QuietReplay ? null : ResolveDisease();
		if (obj == null)
		{
			return;
		}
		int num = SafeReadInt(obj, "evoPoints");
		if (_lastDna == int.MinValue)
		{
			_lastDna = num;
		}
		if (num != _lastDna)
		{
			_lastDna = num;
		}
		int num2 = ResolveDay();
		if (_lastDay == int.MinValue)
		{
			_lastDay = num2;
		}
		if (num2 != _lastDay)
		{
			_lastDay = num2;
		}
		float num3 = SafeReadFloat(obj, "cureCompletePercent");
		if (num3 == 0f)
		{
			num3 = SafeReadFloat(obj, "cureCompletePerc");
		}
		int num4 = (int)Math.Floor(num3 * 100f);
		int num5 = -1;
		int[] cureMilestones = CureMilestones;
		foreach (int num6 in cureMilestones)
		{
			if (num4 >= num6 && _lastCureMilestone < num6)
			{
				num5 = num6;
			}
		}
		if (num5 > 0 && _lastCureMilestone < num5)
		{
			_lastCureMilestone = num5;
			accessibilityCore.Output(PlagueIncAccess.Plugin.PopWords.Adjust("Cure progress " + num5 + " percent."), SpeechPriority.Critical, "cure-milestone", interrupt: true);
			PIALog.Info("Cure milestone " + num5 + "% crossed.");
			try
			{
				AccessibilityMgr.Notifications.Add(BufferKind.Cure, "Day " + _lastDay + ": cure " + num5 + "%.");
			}
			catch
			{
			}
		}
		TickWorldEvents(accessibilityCore);
	}

	private void TickWorldEvents(AccessibilityCore core)
	{
		try
		{
			object obj = FindType("World")?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			if (obj == null || !(obj.GetType().GetField("countries", BindingFlags.Instance | BindingFlags.Public)?.GetValue(obj) is IList list))
			{
				return;
			}
			bool flag = !_worldSnapshotSeeded;
			foreach (object item in list)
			{
				if (item == null)
				{
					continue;
				}
				string text = ReadStringField(item, "id");
				if (string.IsNullOrEmpty(text))
				{
					continue;
				}
				if (ReadBoolField(item, "isDestroyed"))
				{
					if (flag)
					{
						_destroyedCountries.Add(text);
					}
					else if (!_destroyedCountries.Contains(text))
					{
						_destroyedCountries.Add(text);
						string text2 = ResolveLocalisedCountryName(item) ?? text;
						core.Output(text2 + " has been wiped out.", SpeechPriority.Critical, "extinct:" + text);
						PIALog.Info("Country extinction: " + text2);
					}
				}
				if (ReadFloatField(item, "infectedPercent") > 0f)
				{
					string text3 = ReadEnumName(item, "continent");
					if (!string.IsNullOrEmpty(text3))
					{
						if (flag)
						{
							_seenContinents.Add(text3);
						}
						else if (!_seenContinents.Contains(text3))
						{
							_seenContinents.Add(text3);
							string text4 = ResolveLocalisedCountryName(item) ?? text;
							string text5 = HumaniseContinent(text3);
							core.Output("Plague reached " + text5 + " via " + text4 + ".", SpeechPriority.Gameplay, "continent:" + text3);
							PIALog.Info("First case in continent " + text5 + " via " + text4);
						}
					}
				}
				TickCountryFlip(item, text, "airportStatus", _lastAirport, flag, "airport");
				TickCountryFlip(item, text, "portStatus", _lastPort, flag, "port");
				TickCountryFlip(item, text, "borderStatus", _lastBorder, flag, "border");
				bool flag2 = ReadBoolField(item, "nuked");
				_lastNuked.TryGetValue(text, out var value);
				if (flag)
				{
					_lastNuked[text] = flag2;
				}
				else if (flag2 && !value)
				{
					_lastNuked[text] = true;
					string text6 = ResolveLocalisedCountryName(item) ?? text;
					string text7 = ReadStringField(item, "nukedBy");
					string text8 = (string.IsNullOrEmpty(text7) ? ("Nuke strike on " + text6 + ".") : (text7 + " nuked " + text6 + "."));
					core.Output(text8, SpeechPriority.Critical, "nuke:" + text, interrupt: true);
					try
					{
						AccessibilityMgr.Notifications.Add(BufferKind.Nukes, text8);
					}
					catch
					{
					}
					PIALog.Info("Nuke: " + text8);
				}
				else if (!flag2 && value)
				{
					_lastNuked[text] = false;
				}
			}
			_worldSnapshotSeeded = true;
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private void TickCountryFlip(object country, string id, string fieldName, Dictionary<string, bool> lastMap, bool seed, string transit)
	{
		bool flag = ReadBoolField(country, fieldName);
		bool value;
		bool flag2 = lastMap.TryGetValue(id, out value);
		if (seed || !flag2)
		{
			lastMap[id] = flag;
		}
		else if (flag != value)
		{
			lastMap[id] = flag;
			string text = ResolveLocalisedCountryName(country) ?? id;
			string text2 = (flag ? "reopened" : "closed");
			string text3 = text + " " + text2 + " " + transit + "s.";
			try
			{
				AccessibilityMgr.Notifications.Add(BufferKind.Closures, text3);
			}
			catch
			{
			}
		}
	}

	private static string HumaniseContinent(string raw)
	{
		if (string.IsNullOrEmpty(raw))
		{
			return raw;
		}
		string[] array = raw.Replace('_', ' ').ToLowerInvariant().Split(' ');
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].Length > 0)
			{
				array[i] = char.ToUpperInvariant(array[i][0]) + array[i].Substring(1);
			}
		}
		return string.Join(" ", array);
	}

	private static string ResolveLocalisedCountryName(object country)
	{
		try
		{
			string text = ReadStringField(country, "name");
			if (string.IsNullOrEmpty(text))
			{
				return null;
			}
			Type type = FindType("CLocalisationManager");
			if (type == null)
			{
				return text;
			}
			MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public);
			foreach (MethodInfo methodInfo in methods)
			{
				if (methodInfo.Name != "GetText")
				{
					continue;
				}
				ParameterInfo[] parameters = methodInfo.GetParameters();
				if (parameters.Length >= 1 && !(parameters[0].ParameterType != typeof(string)))
				{
					object[] array = new object[parameters.Length];
					array[0] = text;
					for (int j = 1; j < parameters.Length; j++)
					{
						array[j] = (parameters[j].ParameterType.IsValueType ? Activator.CreateInstance(parameters[j].ParameterType) : null);
					}
					try
					{
						return methodInfo.Invoke(null, array) as string;
					}
					catch
					{
					}
				}
			}
			return text;
		}
		catch
		{
			return null;
		}
	}

	private static string ReadStringField(object obj, string name)
	{
		try
		{
			return obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) as string;
		}
		catch
		{
			return null;
		}
	}

	private static bool ReadBoolField(object obj, string name)
	{
		try
		{
			FieldInfo field = obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (field != null)
			{
				return Convert.ToBoolean(field.GetValue(obj));
			}
			PropertyInfo property = obj.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
			if (property != null)
			{
				return Convert.ToBoolean(property.GetValue(obj, null));
			}
		}
		catch
		{
		}
		return false;
	}

	private static float ReadFloatField(object obj, string name)
	{
		try
		{
			PropertyInfo property = obj.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
			if (property != null)
			{
				return Convert.ToSingle(property.GetValue(obj, null));
			}
			FieldInfo field = obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (field != null)
			{
				return Convert.ToSingle(field.GetValue(obj));
			}
		}
		catch
		{
		}
		return 0f;
	}

	private static string ReadEnumName(object obj, string name)
	{
		try
		{
			FieldInfo field = obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (field != null)
			{
				return field.GetValue(obj)?.ToString();
			}
			PropertyInfo property = obj.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
			if (property != null)
			{
				return property.GetValue(obj, null)?.ToString();
			}
		}
		catch
		{
		}
		return null;
	}

	private static object ResolveDisease()
	{
		try
		{
			object obj = FindType("CGameManager")?.GetField("localPlayerInfo", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
			return obj?.GetType().GetField("disease", BindingFlags.Instance | BindingFlags.Public)?.GetValue(obj);
		}
		catch
		{
			return null;
		}
	}

	private static int ResolveDay()
	{
		try
		{
			object obj = FindType("World")?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			if (obj == null)
			{
				return 0;
			}
			PropertyInfo property = obj.GetType().GetProperty("DiseaseTurn", BindingFlags.Instance | BindingFlags.Public);
			if (property != null)
			{
				return Convert.ToInt32(property.GetValue(obj, null));
			}
		}
		catch
		{
		}
		return 0;
	}

	private static int SafeReadInt(object obj, string name)
	{
		try
		{
			PropertyInfo property = obj.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
			if (property != null)
			{
				return Convert.ToInt32(property.GetValue(obj, null));
			}
			FieldInfo field = obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (field != null)
			{
				return Convert.ToInt32(field.GetValue(obj));
			}
		}
		catch
		{
		}
		return 0;
	}

	private static float SafeReadFloat(object obj, string name)
	{
		try
		{
			PropertyInfo property = obj.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
			if (property != null)
			{
				return Convert.ToSingle(property.GetValue(obj, null));
			}
		}
		catch
		{
		}
		return 0f;
	}

	private static Type FindType(string name)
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
