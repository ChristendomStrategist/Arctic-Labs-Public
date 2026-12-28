using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace PlagueIncAccess;

public static class Loc
{
	private static readonly Dictionary<string, string> _override = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	private static readonly Dictionary<string, string> English = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		{ "common.of", "{0} of {1}" },
		{ "common.infected_dead", "{0} infected, {1} dead" },
		{ "tech.available", "Available" },
		{ "tech.purchased", "Purchased" },
		{ "tech.none_evolved_back_avail", "Nothing evolved in this tab yet. Press Tab to return to Available." },
		{ "tech.none_available_see_purch", "No upgrades available right now. Press Tab to see Purchased." },
		{ "tech.purchased_none_evolved", "Purchased. Nothing evolved in this tab yet. Press Tab for Available." },
		{ "tech.evolved_cannot_devolve", ", evolved, cannot devolve" },
		{ "tech.evolved_refunds", ", evolved, devolving refunds {0} DNA" },
		{ "tech.evolved_costs", ", evolved, devolving costs {0} DNA" },
		{ "tech.evolved_enter_devolve", ", evolved, Enter asks to devolve" }
	};

	private static MethodInfo s_getText;

	private static bool s_getTextResolved;

	private static readonly Dictionary<string, string> s_resolved = new Dictionary<string, string>(StringComparer.Ordinal);

	public static string Lang { get; private set; } = "English";

	public static void Init()
	{
		try
		{
			Lang = DetectGameLanguage() ?? "English";
			LoadOverrideFile(Lang);
			PIALog.Info("Loc: active language = " + Lang + " (" + _override.Count + " overrides loaded)");
		}
		catch (Exception ex)
		{
			PIALog.Info("Loc.Init failed: " + ex.Message);
		}
	}

	public static void Reload()
	{
		Init();
	}

	public static string T(string key, params object[] args)
	{
		if ((!_override.TryGetValue(key, out var value) || string.IsNullOrEmpty(value)) && !English.TryGetValue(key, out value))
		{
			value = key;
		}
		if (args != null && args.Length != 0)
		{
			try
			{
				value = string.Format(value, args);
			}
			catch
			{
			}
		}
		return value;
	}

	public static string Resolve(string tag)
	{
		if (string.IsNullOrEmpty(tag))
		{
			return tag;
		}
		if (s_resolved.TryGetValue(tag, out var value))
		{
			return value;
		}
		string text = null;
		try
		{
			MethodInfo textMethod = GetTextMethod();
			if (textMethod != null)
			{
				ParameterInfo[] parameters = textMethod.GetParameters();
				object[] array = new object[parameters.Length];
				array[0] = tag;
				for (int i = 1; i < parameters.Length; i++)
				{
					array[i] = (parameters[i].ParameterType.IsValueType ? Activator.CreateInstance(parameters[i].ParameterType) : null);
				}
				text = textMethod.Invoke(null, array) as string;
			}
		}
		catch
		{
		}
		if (string.IsNullOrEmpty(text) || text == tag)
		{
			text = null;
		}
		s_resolved[tag] = text;
		return text;
	}

	private static MethodInfo GetTextMethod()
	{
		if (s_getTextResolved)
		{
			return s_getText;
		}
		s_getTextResolved = true;
		try
		{
			Type type = FindType("CLocalisationManager");
			if (type == null)
			{
				return null;
			}
			MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public);
			foreach (MethodInfo methodInfo in methods)
			{
				if (methodInfo.Name == "GetText" && methodInfo.ReturnType == typeof(string))
				{
					ParameterInfo[] parameters = methodInfo.GetParameters();
					if (parameters.Length != 0 && parameters[0].ParameterType == typeof(string))
					{
						s_getText = methodInfo;
						break;
					}
				}
			}
			if (s_getText == null)
			{
				PIALog.Warn("Loc: CLocalisationManager.GetText(string, ...) not found; localisation tags will be spoken as words.");
			}
		}
		catch
		{
		}
		return s_getText;
	}

	public static string Game(string tag)
	{
		try
		{
			return Resolve(tag) ?? tag;
		}
		catch
		{
			return tag;
		}
	}

	private static string DetectGameLanguage()
	{
		try
		{
			return (FindType("CLocalisationManager")?.GetProperty("ActiveLanguage", BindingFlags.Static | BindingFlags.Public))?.GetValue(null, null) as string;
		}
		catch
		{
			return null;
		}
	}

	private static Type FindType(string name)
	{
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		foreach (Assembly assembly in assemblies)
		{
			try
			{
				Type type = assembly.GetType(name);
				if (type != null)
				{
					return type;
				}
			}
			catch
			{
			}
		}
		return null;
	}

	private static void LoadOverrideFile(string lang)
	{
		_override.Clear();
		if (string.Equals(lang, "English", StringComparison.OrdinalIgnoreCase))
		{
			return;
		}
		try
		{
			string path = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? ".";
			string[] array = new string[2]
			{
				Path.Combine(path, "Strings", lang + ".txt"),
				Path.Combine(Directory.GetCurrentDirectory(), "Strings", lang + ".txt")
			};
			foreach (string path2 in array)
			{
				if (!File.Exists(path2))
				{
					continue;
				}
				string[] array2 = File.ReadAllLines(path2, Encoding.UTF8);
				foreach (string text in array2)
				{
					if (string.IsNullOrWhiteSpace(text) || text.TrimStart().StartsWith("#"))
					{
						continue;
					}
					int num = text.IndexOf('\t');
					if (num > 0)
					{
						string text2 = text.Substring(0, num).Trim();
						string text3 = text.Substring(num + 1).Trim();
						if (text2.Length > 0 && text3.Length > 0)
						{
							_override[text2] = text3;
						}
					}
				}
				break;
			}
		}
		catch (Exception ex)
		{
			PIALog.Info("Loc override load failed: " + ex.Message);
		}
	}
}
