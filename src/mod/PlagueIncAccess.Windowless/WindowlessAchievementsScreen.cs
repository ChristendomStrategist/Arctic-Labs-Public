using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Plugin.Binders;

namespace PlagueIncAccess.Windowless;

public sealed class WindowlessAchievementsScreen : WindowlessScreen
{
	private sealed class Entry
	{
		public readonly AchievementId Id;

		public readonly string Name;

		public readonly string Description;

		public readonly bool Unlocked;

		public Entry(AchievementId id, string name, string description, bool unlocked)
		{
			Id = id;
			Name = name;
			Description = description;
			Unlocked = unlocked;
		}
	}

	private const BindingFlags PublicStatic = BindingFlags.Static | BindingFlags.Public;

	private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private AchievementView _view;

	private int _totalUnlocked;

	private int _totalActive;

	private bool _stateReadable;

	private bool _statsLoaded;

	private static readonly Dictionary<int, AchievementId> _ids = new Dictionary<int, AchievementId>();

	public override string Title => _view switch
	{
		AchievementView.Unlocked => "Achievements, unlocked", 
		AchievementView.Locked => "Achievements, locked", 
		_ => "Achievements", 
	};

	public AchievementView View => _view;

	public string ViewName => _view switch
	{
		AchievementView.Unlocked => "Unlocked", 
		AchievementView.Locked => "Locked", 
		_ => "All", 
	};

	public void ToggleView()
	{
		switch (_view)
		{
		case AchievementView.All:
			_view = AchievementView.Unlocked;
			break;
		case AchievementView.Unlocked:
			_view = AchievementView.Locked;
			break;
		default:
			_view = AchievementView.All;
			break;
		}
		Refresh();
	}

	public void SetView(AchievementView view)
	{
		if (_view != view)
		{
			_view = view;
			Refresh();
		}
	}

	public string ViewHeader()
	{
		if (_totalActive <= 0)
		{
			return "Achievements unavailable. The game has not loaded its achievement table yet.";
		}
		string text = $"{_totalUnlocked} of {_totalActive} unlocked, " + $"{(int)Math.Round(100.0 * (double)_totalUnlocked / (double)_totalActive)} percent";
		if (base.Count == 0)
		{
			string text2 = ((_view == AchievementView.Unlocked) ? "Nothing unlocked yet. Win a game to open some." : ((_view == AchievementView.Locked) ? "Nothing left to unlock. Every achievement is yours." : "No achievements listed."));
			return ViewName + ". " + text2 + " " + text + "." + Caveat();
		}
		return string.Format("{0}. {1} achievement{2} listed. {3}.{4}", ViewName, base.Count, (base.Count == 1) ? "" : "s", text, Caveat());
	}

	private string Caveat()
	{
		if (!_stateReadable)
		{
			return " Unlock state could not be read; every achievement is being reported as locked.";
		}
		if (_totalUnlocked == 0 && !_statsLoaded)
		{
			return " Steam has not sent your stats yet, so this may be showing everything as locked. Try again in a moment.";
		}
		return "";
	}

	protected override void BuildRows(List<ModelRow> rows)
	{
		_totalUnlocked = 0;
		_totalActive = 0;
		_stateReadable = false;
		_statsLoaded = false;
		Type type = null;
		Type type2 = null;
		try
		{
			type = TypeCache.Resolve("CGameManager");
			type2 = TypeCache.Resolve("EAchievement");
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		if (type == null || type2 == null)
		{
			return;
		}
		MethodInfo methodInfo = null;
		MethodInfo getTitle = null;
		MethodInfo getDesc = null;
		try
		{
			methodInfo = type.GetMethod("IsAchievementActive", BindingFlags.Static | BindingFlags.Public);
			getTitle = type.GetMethod("GetAchievementTitle", BindingFlags.Static | BindingFlags.Public);
			getDesc = type.GetMethod("GetAchievementDescription", BindingFlags.Static | BindingFlags.Public);
		}
		catch (Exception e2)
		{
			AccessibilityUtils.LogFatalError(e2);
		}
		bool flag = methodInfo != null;
		object obj = LocalPlayerInfo();
		MethodInfo methodInfo2 = ResolveGetAchievement(obj);
		_stateReadable = obj != null && methodInfo2 != null;
		_statsLoaded = ReadStatsLoaded(obj);
		Array values;
		try
		{
			values = Enum.GetValues(type2);
		}
		catch (Exception e3)
		{
			AccessibilityUtils.LogFatalError(e3);
			return;
		}
		List<Entry> list = new List<Entry>();
		List<Entry> list2 = new List<Entry>();
		foreach (object item2 in values)
		{
			if (item2 == null)
			{
				continue;
			}
			int ordinal;
			try
			{
				ordinal = Convert.ToInt32(item2);
			}
			catch
			{
				continue;
			}
			AchievementId achievementId = IdFor(item2, ordinal);
			if (achievementId.EnumName == "None" || (flag && !InvokeBool(methodInfo, null, achievementId.Value, fallback: false)))
			{
				continue;
			}
			_totalActive++;
			bool flag2 = _stateReadable && InvokeBool(methodInfo2, obj, achievementId.Value, fallback: false);
			if (flag2)
			{
				_totalUnlocked++;
			}
			if ((_view != AchievementView.Unlocked || flag2) && !(_view == AchievementView.Locked && flag2))
			{
				string name = TitleOf(getTitle, achievementId);
				string description = DescriptionOf(getDesc, achievementId);
				Entry item = new Entry(achievementId, name, description, flag2);
				if (flag2)
				{
					list.Add(item);
				}
				else
				{
					list2.Add(item);
				}
			}
		}
		list.Sort(CompareByName);
		list2.Sort(CompareByName);
		foreach (Entry item3 in list)
		{
			rows.Add(RowFor(item3));
		}
		foreach (Entry item4 in list2)
		{
			rows.Add(RowFor(item4));
		}
	}

	private static int CompareByName(Entry a, Entry b)
	{
		int num = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
		if (num == 0)
		{
			return a.Id.Ordinal.CompareTo(b.Id.Ordinal);
		}
		return num;
	}

	private ModelRow RowFor(Entry e)
	{
		return new ModelRow
		{
			Label = e.Name + (e.Unlocked ? ", unlocked" : ", locked"),
			Group = (e.Unlocked ? "Unlocked" : "Locked"),
			Tag = e.Id,
			Detail = () => DetailOf(e)
		};
	}

	private static string DetailOf(Entry entry)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(entry.Name).Append(". ");
		stringBuilder.Append(entry.Unlocked ? "Unlocked. " : "Locked. ");
		stringBuilder.Append(string.IsNullOrEmpty(entry.Description) ? "No description available." : entry.Description);
		return stringBuilder.ToString();
	}

	private static string TitleOf(MethodInfo getTitle, AchievementId id)
	{
		return Localise(InvokeString(getTitle, null, id.Value), PrettifyEnumName(id.EnumName));
	}

	private static string DescriptionOf(MethodInfo getDesc, AchievementId id)
	{
		return Localise(InvokeString(getDesc, null, id.Value), null);
	}

	private static string Localise(string key, string fallback)
	{
		if (string.IsNullOrEmpty(key))
		{
			return fallback;
		}
		string text = null;
		try
		{
			text = AccessibilityMgr.LocaliseGameKey(key);
		}
		catch
		{
		}
		if (!string.IsNullOrEmpty(text) && !string.Equals(text, key, StringComparison.Ordinal))
		{
			return text;
		}
		if (key.IndexOf(' ') >= 0)
		{
			return key;
		}
		return fallback;
	}

	private static string PrettifyEnumName(string enumName)
	{
		if (string.IsNullOrEmpty(enumName))
		{
			return "Unknown achievement";
		}
		string text = enumName;
		if (text.Length > 2 && text[0] == 'A' && text[1] == '_')
		{
			text = text.Substring(2);
		}
		text = text.Replace('_', ' ');
		StringBuilder stringBuilder = new StringBuilder(text.Length + 8);
		for (int i = 0; i < text.Length; i++)
		{
			char c = text[i];
			if (i > 0 && char.IsUpper(c) && !char.IsUpper(text[i - 1]) && text[i - 1] != ' ')
			{
				stringBuilder.Append(' ');
			}
			stringBuilder.Append(c);
		}
		string text2 = stringBuilder.ToString().Trim();
		if (text2.Length == 0)
		{
			return "Unknown achievement";
		}
		return char.ToUpperInvariant(text2[0]) + text2.Substring(1);
	}

	private static AchievementId IdFor(object boxedValue, int ordinal)
	{
		if (_ids.TryGetValue(ordinal, out var value))
		{
			return value;
		}
		string text = null;
		try
		{
			text = boxedValue.ToString();
		}
		catch
		{
		}
		value = new AchievementId(boxedValue, ordinal, text ?? ordinal.ToString());
		_ids[ordinal] = value;
		return value;
	}

	private static object LocalPlayerInfo()
	{
		try
		{
			object obj = TypeCache.Resolve("CNetworkManager")?.GetField("network", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
			if (obj != null)
			{
				object obj2 = obj.GetType().GetProperty("LocalPlayerInfo", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj, null);
				if (obj2 != null)
				{
					return obj2;
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		try
		{
			return TypeCache.Resolve("CGameManager")?.GetField("localPlayerInfo", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
		}
		catch (Exception e2)
		{
			AccessibilityUtils.LogFatalError(e2);
		}
		return null;
	}

	private static MethodInfo ResolveGetAchievement(object player)
	{
		if (player == null)
		{
			return null;
		}
		try
		{
			MethodInfo[] methods = player.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo in methods)
			{
				if (!(methodInfo.Name != "GetAchievement"))
				{
					ParameterInfo[] parameters = methodInfo.GetParameters();
					if (parameters.Length == 1 && parameters[0].ParameterType.IsEnum)
					{
						return methodInfo;
					}
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		return null;
	}

	private static bool ReadStatsLoaded(object player)
	{
		if (player == null)
		{
			return false;
		}
		try
		{
			object obj = player.GetType().GetField("statsLoaded", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(player);
			bool flag = false;
			int num;
			if (obj is bool)
			{
				flag = (bool)obj;
				num = 1;
			}
			else
			{
				num = 0;
			}
			return (byte)(num & (flag ? 1 : 0)) != 0;
		}
		catch
		{
			return false;
		}
	}

	private static bool InvokeBool(MethodInfo m, object target, object arg, bool fallback)
	{
		if (m == null)
		{
			return fallback;
		}
		try
		{
			return Convert.ToBoolean(m.Invoke(target, new object[1] { arg }));
		}
		catch
		{
			return fallback;
		}
	}

	private static string InvokeString(MethodInfo m, object target, object arg)
	{
		if (m == null)
		{
			return null;
		}
		try
		{
			return m.Invoke(target, new object[1] { arg }) as string;
		}
		catch
		{
			return null;
		}
	}
}
