using System;
using System.Reflection;
using System.Text.RegularExpressions;
using PlagueIncAccess.Plugin.Binders;
using UnityEngine;

namespace PlagueIncAccess;

// Short reads and calls on the game's own objects by member name. A path walks through several:
// "currentScreen.title.text".
internal static class GameRef
{
	private static readonly Regex s_markup = new Regex(@"\[(?:[0-9A-Fa-f]{6}(?:[0-9A-Fa-f]{2})?|-|/?(?:b|i|u|s|url)(?:=[^\]]*)?)\]|</?[a-zA-Z][^>]*>");

	// Paragraphs that rely on the line break instead of a full stop.
	private static readonly Regex s_paragraph = new Regex(@"(?<=[^\r\n]{15}[\p{L}\p{N})%])[ \t]*[\r\n]+\s*(?=\p{Lu})");

	private static readonly Regex s_arrows = new Regex(@"(?:\s*[\u25b2\u25bc])+");

	private static readonly Regex s_space = new Regex(@"\s+");

	public static object Static(string typeName, string member)
	{
		Type type = TypeCache.Resolve(typeName);
		if (type == null)
		{
			return null;
		}
		const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
		try
		{
			PropertyInfo property = type.GetProperty(member, flags);
			return (property != null) ? property.GetValue(null, null) : type.GetField(member, flags)?.GetValue(null);
		}
		catch
		{
			return null;
		}
	}

	public static object Get(object obj, string path)
	{
		foreach (string name in path.Split('.'))
		{
			if (obj == null || (obj is UnityEngine.Object unity && unity == null))
			{
				return null;
			}
			obj = ReflCache.ReadMember(obj, name);
		}
		return obj;
	}

	public static int Int(object obj, string path, int fallback = 0)
	{
		try
		{
			object value = Get(obj, path);
			return (value == null) ? fallback : Convert.ToInt32(value);
		}
		catch
		{
			return fallback;
		}
	}

	public static bool Bool(object obj, string path)
	{
		return Get(obj, path) is bool value && value;
	}

	// Text as a player reads it: no colour codes, no line breaks.
	public static string Text(object obj, string path)
	{
		return Clean(Get(obj, path) as string);
	}

	public static string Clean(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return null;
		}
		// Rows of arrows show by how much something changes.
		text = s_arrows.Replace(text, m => ((m.Value.IndexOf('\u25b2') >= 0) ? " up " : " down ") + m.Value.Replace(" ", "").Trim().Length + ",");
		return s_space.Replace(s_paragraph.Replace(s_markup.Replace(text.Replace("\\n", "\n"), ""), ". "), " ").Trim().TrimEnd(',');
	}

	public static bool Shown(object obj, string path)
	{
		object value = Get(obj, path);
		GameObject go = (value as GameObject) ?? ((value is Component component && component != null) ? component.gameObject : null);
		return go != null && go.activeInHierarchy;
	}

	public static object Call(object obj, string method, params object[] args)
	{
		if (obj == null)
		{
			return null;
		}
		MethodInfo info = null;
		for (Type type = obj.GetType(); type != null && info == null; type = type.BaseType)
		{
			info = ReflCache.Method(type, method, args.Length);
		}
		if (info == null)
		{
			throw new MissingMethodException(obj.GetType().Name + "." + method);
		}
		return info.Invoke(obj, args);
	}

	// For words in a sentence: the value, or null if the game cannot give it.
	public static object TryCall(object obj, string method, params object[] args)
	{
		try
		{
			return Call(obj, method, args);
		}
		catch (Exception e)
		{
			PIALog.Info("GameRef: " + method + " failed: " + (e.InnerException ?? e).Message);
			return null;
		}
	}

	public static string DiseaseName(object diseaseType)
	{
		// There is a second one for Cure scenarios, so ask for this by its type.
		MethodInfo method = (diseaseType == null) ? null : TypeCache.Resolve("CGameManager")?.GetMethod("GetDiseaseNameLoc", BindingFlags.Static | BindingFlags.Public, null, new Type[1] { diseaseType.GetType() }, null);
		return Clean(method?.Invoke(null, new object[1] { diseaseType }) as string);
	}

	public static string Sentence(params string[] parts)
	{
		System.Text.StringBuilder all = new System.Text.StringBuilder();
		foreach (string part in parts)
		{
			string text = part?.Trim();
			if (string.IsNullOrEmpty(text))
			{
				continue;
			}
			if (all.Length > 0)
			{
				all.Append(' ');
			}
			all.Append(text);
			if (".!?:\u2026\u3002\uff01\uff1f".IndexOf(text[text.Length - 1]) < 0)
			{
				all.Append('.');
			}
		}
		return all.ToString();
	}

	public static string Count(int n, string one, string many = null)
	{
		return n + " " + ((n == 1) ? one : (many ?? (one + "s")));
	}
}
