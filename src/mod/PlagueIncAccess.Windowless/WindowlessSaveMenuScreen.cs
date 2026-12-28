using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Plugin.Binders;

namespace PlagueIncAccess.Windowless;

public sealed class WindowlessSaveMenuScreen : WindowlessScreen
{
	private sealed class EmptySlotTag
	{
		public readonly int Slot;

		public EmptySlotTag(int s)
		{
			Slot = s;
		}
	}

	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private const BindingFlags SF = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private const int CurrentSaveVersion = 3;

	private const int MaxSlotsToEnumerate = 200;

	private readonly Dictionary<int, EmptySlotTag> _emptyTags = new Dictionary<int, EmptySlotTag>();

	private static readonly object NoSavesTag = new object();

	private int _armedSlot = -1;

	private DateTime _armedAtUtc;

	private static readonly TimeSpan ArmWindow = TimeSpan.FromSeconds(12.0);

	public override string Title => "Saved games";

	public void ClearConfirm()
	{
		_armedSlot = -1;
	}

	protected override void BuildRows(List<ModelRow> rows)
	{
		IEnumerable enumerable = SavedGames();
		Dictionary<int, object> dictionary = new Dictionary<int, object>();
		List<object> list = new List<object>();
		int num = int.MaxValue;
		int num2 = int.MinValue;
		if (enumerable != null)
		{
			foreach (object item in enumerable)
			{
				if (item == null)
				{
					continue;
				}
				int num3 = MetaInt(item, "saveSlot");
				if (dictionary.ContainsKey(num3))
				{
					list.Add(item);
					continue;
				}
				dictionary[num3] = item;
				if (num3 < num)
				{
					num = num3;
				}
				if (num3 > num2)
				{
					num2 = num3;
				}
			}
		}
		if (dictionary.Count == 0 && list.Count == 0)
		{
			rows.Add(new ModelRow
			{
				Label = "No saved games",
				Tag = NoSavesTag,
				Detail = () => "There are no saved games. Saves are created from the pause menu during a game.",
				Commit = delegate
				{
					Say("There is nothing to load.", interrupt: true);
				}
			});
			return;
		}
		int num4 = Math.Min(1, (num == int.MaxValue) ? 1 : num);
		int num5 = ((num2 != int.MinValue) ? num2 : 0);
		if (num5 - num4 < 200)
		{
			for (int i = num4; i <= num5; i++)
			{
				if (dictionary.TryGetValue(i, out var value))
				{
					rows.Add(SaveRow(value, i));
				}
				else
				{
					rows.Add(EmptyRow(i));
				}
			}
		}
		else
		{
			List<int> list2 = new List<int>(dictionary.Keys);
			list2.Sort();
			foreach (int item2 in list2)
			{
				rows.Add(SaveRow(dictionary[item2], item2));
			}
		}
		foreach (object item3 in list)
		{
			rows.Add(SaveRow(item3, MetaInt(item3, "saveSlot")));
		}
	}

	private ModelRow EmptyRow(int slot)
	{
		if (!_emptyTags.TryGetValue(slot, out var value))
		{
			value = new EmptySlotTag(slot);
			_emptyTags[slot] = value;
		}
		int captured = slot;
		return new ModelRow
		{
			Label = $"Slot {captured}, empty",
			Group = "Empty",
			Tag = value,
			Detail = () => $"Slot {captured} is empty. Slot numbers are assigned when a save is made and are never reused, so a deleted save leaves a permanent gap.",
			Commit = delegate
			{
				Say($"Slot {captured} is empty. There is nothing to load.", interrupt: true);
			}
		};
	}

	private ModelRow SaveRow(object meta, int slot)
	{
		object captured = meta;
		int capturedSlot = slot;
		bool loadable = IsLoadable(meta);
		return new ModelRow
		{
			Label = ComposeLabel(meta, slot, loadable),
			Group = (GameModeName(meta) ?? "Saved game"),
			Tag = captured,
			Detail = () => ComposeDetail(captured, capturedSlot),
			Commit = delegate
			{
				Commit(captured, capturedSlot);
			}
		};
	}

	private string ComposeLabel(object meta, int slot, bool loadable)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("Slot ").Append(slot);
		string value = MetaStr(meta, "diseaseName");
		if (!string.IsNullOrEmpty(value))
		{
			stringBuilder.Append(", ").Append(value);
		}
		int num = MetaInt(meta, "gameTurn");
		if (num > 0)
		{
			stringBuilder.Append(", day ").Append(num);
		}
		string value2 = DifficultyName(meta);
		if (!string.IsNullOrEmpty(value2))
		{
			stringBuilder.Append(", ").Append(value2);
		}
		string value3 = GameModeName(meta);
		if (!string.IsNullOrEmpty(value3) && !IsPlainClassic(meta))
		{
			stringBuilder.Append(", ").Append(value3);
		}
		if (!loadable)
		{
			stringBuilder.Append(", cannot be loaded");
		}
		return stringBuilder.ToString();
	}

	private string ComposeDetail(object meta, int slot)
	{
		if (meta == null)
		{
			return $"Slot {slot} is empty.";
		}
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("Slot ").Append(slot).Append(". ");
		string value = GameModeName(meta);
		if (!string.IsNullOrEmpty(value))
		{
			stringBuilder.Append(value).Append(". ");
		}
		string value2 = PlagueTypeName(meta);
		if (!string.IsNullOrEmpty(value2))
		{
			stringBuilder.Append("Plague: ").Append(value2).Append(". ");
		}
		string value3 = MetaStr(meta, "diseaseName");
		if (!string.IsNullOrEmpty(value3))
		{
			stringBuilder.Append("Named ").Append(value3).Append(". ");
		}
		string value4 = DifficultyName(meta);
		if (!string.IsNullOrEmpty(value4))
		{
			stringBuilder.Append(value4).Append(". ");
		}
		int num = MetaInt(meta, "gameTurn");
		if (num > 0)
		{
			stringBuilder.Append("Day ").Append(num).Append(". ");
		}
		stringBuilder.Append(MetaInt(meta, "infectedPercent")).Append("% infected, ");
		stringBuilder.Append(MetaInt(meta, "deadPercent")).Append("% dead, ");
		stringBuilder.Append(MetaInt(meta, "curePercent")).Append("% cure. ");
		string text = MetaStr(meta, "scenario");
		if (!string.IsNullOrEmpty(text))
		{
			stringBuilder.Append("Scenario: ").Append(text.StartsWith("NDEMIC:", StringComparison.Ordinal) ? text.Substring(7) : text).Append(". ");
		}
		string value5 = MetaStr(meta, "scenScenarioDate");
		if (!string.IsNullOrEmpty(value5))
		{
			stringBuilder.Append("Scenario date ").Append(value5).Append(". ");
		}
		string value6 = SavedWhen(meta);
		if (!string.IsNullOrEmpty(value6))
		{
			stringBuilder.Append("Saved ").Append(value6).Append(". ");
		}
		if (!IsLoadable(meta))
		{
			int value7 = MetaInt(meta, "saveVersion");
			stringBuilder.Append("This save cannot be loaded: it is save version ").Append(value7).Append(" and the game now uses version ")
				.Append(3)
				.Append(". Loading it from the game's own screen would delete it, so this screen leaves it alone.");
		}
		else if (GameInProgress())
		{
			stringBuilder.Append("A game is in progress; loading this will abandon it.");
		}
		return stringBuilder.ToString();
	}

	private void Commit(object meta, int slot)
	{
		object obj = GetMetaData(slot) ?? meta;
		if (obj == null)
		{
			Say($"Slot {slot} is empty. There is nothing to load.", interrupt: true);
			_armedSlot = -1;
			return;
		}
		if (!IsLoadable(obj))
		{
			Say($"Slot {slot} was made by an older version of the game and cannot be loaded. " + "It has been left untouched.", interrupt: true);
			_armedSlot = -1;
			return;
		}
		string text = MetaStr(obj, "diseaseName");
		string text2 = (string.IsNullOrEmpty(text) ? $"slot {slot}" : $"slot {slot}, {text}");
		if (GameInProgress() && !IsArmed(slot))
		{
			_armedSlot = slot;
			_armedAtUtc = DateTime.UtcNow;
			Say("Loading " + text2 + " will abandon the game in progress. Press Enter again to confirm.", interrupt: true);
			return;
		}
		_armedSlot = -1;
		bool customGame;
		bool reachable;
		bool flag = InvokeLoadGame(slot, out customGame, out reachable);
		if (!reachable)
		{
			Say("The game's load method could not be reached. Nothing was loaded.", interrupt: true);
		}
		else if (StaticValue("CGameManager", "game") != null)
		{
			object obj2 = LiveDisease();
			string value = ((obj2 != null) ? (StrField(obj2, "name") ?? text) : text);
			int num = ((obj2 != null) ? IntProp(obj2, "turnNumber") : MetaInt(obj, "gameTurn"));
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.Append("Loaded slot ").Append(slot);
			if (!string.IsNullOrEmpty(value))
			{
				stringBuilder.Append(", ").Append(value);
			}
			if (num > 0)
			{
				stringBuilder.Append(", day ").Append(num);
			}
			stringBuilder.Append('.');
			Say(stringBuilder.ToString(), interrupt: true);
		}
		else if (flag || customGame)
		{
			Say("Loading " + text2 + ". This save uses a custom scenario, which loads in the background, so I cannot confirm from the game's data that it finished.", interrupt: true);
		}
		else
		{
			Say("Loading " + text2 + " failed. The game did not start.", interrupt: true);
		}
	}

	private bool IsArmed(int slot)
	{
		if (_armedSlot == slot)
		{
			return DateTime.UtcNow - _armedAtUtc <= ArmWindow;
		}
		return false;
	}

	private static bool InvokeLoadGame(int slot, out bool customGame, out bool reachable)
	{
		customGame = false;
		reachable = false;
		try
		{
			Type type = TypeCache.Resolve("CGameManager");
			if (type == null)
			{
				return false;
			}
			MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo in methods)
			{
				if (methodInfo.Name != "LoadGame")
				{
					continue;
				}
				ParameterInfo[] parameters = methodInfo.GetParameters();
				if (parameters.Length == 2 && !(parameters[0].ParameterType != typeof(int)) && parameters[1].ParameterType.IsByRef)
				{
					object[] array = new object[2] { slot, false };
					reachable = true;
					bool result = Convert.ToBoolean(methodInfo.Invoke(null, array));
					if (array[1] is bool flag)
					{
						customGame = flag;
					}
					return result;
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		return false;
	}

	private static object Saves()
	{
		return StaticValue("CGameManager", "saves");
	}

	private static IEnumerable SavedGames()
	{
		try
		{
			object obj = Saves();
			if (obj == null)
			{
				return null;
			}
			MethodInfo method = obj.GetType().GetMethod("GetSavedGames", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			return (method == null) ? null : (method.Invoke(obj, null) as IEnumerable);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			return null;
		}
	}

	private static object GetMetaData(int slot)
	{
		try
		{
			object obj = Saves();
			return obj?.GetType().GetMethod("GetMetaData", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { typeof(int) }, null)?.Invoke(obj, new object[1] { slot });
		}
		catch
		{
			return null;
		}
	}

	private static bool GameInProgress()
	{
		try
		{
			return StaticValue("CGameManager", "game") != null;
		}
		catch
		{
			return false;
		}
	}

	private static object LiveDisease()
	{
		try
		{
			object obj = StaticValue("CGameManager", "localPlayerInfo");
			if (obj == null)
			{
				return null;
			}
			return obj.GetType().GetField("disease", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) ?? obj.GetType().GetProperty("disease", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj, null);
		}
		catch
		{
			return null;
		}
	}

	private static bool IsLoadable(object meta)
	{
		if (meta == null)
		{
			return false;
		}
		try
		{
			FieldInfo field = meta.GetType().GetField("valid", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (field == null)
			{
				return true;
			}
			object value = field.GetValue(meta);
			bool flag = false;
			int num;
			if (value is bool)
			{
				flag = (bool)value;
				num = 0;
			}
			else
			{
				num = 1;
			}
			return (byte)(num | (flag ? 1 : 0)) != 0;
		}
		catch
		{
			return true;
		}
	}

	private static string GameModeName(object meta)
	{
		object obj = MetaValue(meta, "gameType");
		if (obj == null)
		{
			return null;
		}
		try
		{
			if (TypeCache.Resolve("CGameManager")?.GetField("GameTypeNames", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) is IDictionary dictionary && dictionary.Contains(obj))
			{
				string text = dictionary[obj] as string;
				string text2 = AccessibilityMgr.LocaliseGameKey(text);
				if (!string.IsNullOrEmpty(text2))
				{
					return text2;
				}
				if (!string.IsNullOrEmpty(text))
				{
					return text;
				}
			}
		}
		catch
		{
		}
		return Prettify(obj.ToString());
	}

	private static bool IsPlainClassic(object meta)
	{
		object obj = MetaValue(meta, "gameType");
		if (obj != null)
		{
			return string.Equals(obj.ToString(), "Classic", StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}

	private static string PlagueTypeName(object meta)
	{
		object obj = MetaValue(meta, "diseaseType");
		if (obj == null)
		{
			return null;
		}
		try
		{
			if (string.Equals(obj.ToString(), "CURE", StringComparison.OrdinalIgnoreCase))
			{
				string arg = MetaStr(meta, "scenario");
				object obj2 = InvokeStatic1("CGameManager", "GetCureScenarioType", arg);
				object obj3 = ((obj2 == null) ? null : InvokeStatic1("CGameManager", "GetCureDiseaseType", obj2));
				string text = ((obj3 == null) ? null : DiseaseDisplayName(obj3));
				if (!string.IsNullOrEmpty(text))
				{
					return MetaBool(meta, "isDiseaseX") ? (text + " Disease X") : text;
				}
			}
			string text2 = MetaStr(meta, "diseaseTypeGui");
			if (!string.IsNullOrEmpty(text2) && IsValidScenarioText(text2))
			{
				string text3 = AccessibilityMgr.LocaliseGameKey(text2);
				return string.IsNullOrEmpty(text3) ? text2 : text3;
			}
			string text4 = DiseaseDisplayName(obj);
			if (!string.IsNullOrEmpty(text4))
			{
				return MetaBool(meta, "isDiseaseX") ? (text4 + " Disease X") : text4;
			}
		}
		catch
		{
		}
		return Prettify(obj.ToString());
	}

	private static string DiseaseDisplayName(object diseaseTypeEnum)
	{
		string text = InvokeStatic1("CGameManager", "GetDiseaseNameLoc", diseaseTypeEnum) as string;
		if (!string.IsNullOrEmpty(text))
		{
			return text;
		}
		string text2 = InvokeStatic1("CGameManager", "GetDiseaseName", diseaseTypeEnum) as string;
		if (string.IsNullOrEmpty(text2))
		{
			return null;
		}
		string text3 = AccessibilityMgr.LocaliseGameKey(text2);
		if (!string.IsNullOrEmpty(text3))
		{
			return text3;
		}
		return text2;
	}

	private static string DifficultyName(object meta)
	{
		int num = MetaInt(meta, "difficulty");
		try
		{
			string text = (TypeCache.Resolve("CGameManager")?.GetMethod("GetDifficultyLocalisedString", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[2]
			{
				typeof(int),
				typeof(bool)
			}, null))?.Invoke(null, new object[2] { num, false }) as string;
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
		}
		catch
		{
		}
		if (num <= 0)
		{
			return null;
		}
		return "Difficulty " + num;
	}

	private static bool IsValidScenarioText(string s)
	{
		try
		{
			MethodInfo methodInfo = TypeCache.Resolve("CUtils")?.GetMethod("IsValidScenarioText", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { typeof(string) }, null);
			if (methodInfo == null)
			{
				return !string.IsNullOrEmpty(s);
			}
			return Convert.ToBoolean(methodInfo.Invoke(null, new object[1] { s }));
		}
		catch
		{
			return false;
		}
	}

	private static string SavedWhen(object meta)
	{
		try
		{
			object obj = MetaValue(meta, "date");
			if (obj == null)
			{
				return null;
			}
			if (obj is DateTime dateTime)
			{
				return (dateTime.Year <= 1) ? null : dateTime.ToString("g");
			}
			return obj.ToString();
		}
		catch
		{
			return null;
		}
	}

	private static object StaticValue(string typeName, string member)
	{
		try
		{
			Type type = TypeCache.Resolve(typeName);
			if (type == null)
			{
				return null;
			}
			return type.GetField(member, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) ?? type.GetProperty(member, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null, null);
		}
		catch
		{
			return null;
		}
	}

	private static object InvokeStatic1(string typeName, string method, object arg)
	{
		if (arg == null)
		{
			return null;
		}
		try
		{
			Type type = TypeCache.Resolve(typeName);
			if (type == null)
			{
				return null;
			}
			MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo in methods)
			{
				if (!(methodInfo.Name != method))
				{
					ParameterInfo[] parameters = methodInfo.GetParameters();
					if (parameters.Length == 1 && parameters[0].ParameterType.IsInstanceOfType(arg))
					{
						return methodInfo.Invoke(null, new object[1] { arg });
					}
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static object MetaValue(object meta, string field)
	{
		if (meta == null)
		{
			return null;
		}
		try
		{
			return meta.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(meta);
		}
		catch
		{
			return null;
		}
	}

	private static int MetaInt(object meta, string field)
	{
		try
		{
			object obj = MetaValue(meta, field);
			return (obj != null) ? Convert.ToInt32(obj) : 0;
		}
		catch
		{
			return 0;
		}
	}

	private static string MetaStr(object meta, string field)
	{
		try
		{
			return MetaValue(meta, field) as string;
		}
		catch
		{
			return null;
		}
	}

	private static bool MetaBool(object meta, string field)
	{
		try
		{
			object obj = MetaValue(meta, field);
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

	private static string StrField(object o, string field)
	{
		if (o == null)
		{
			return null;
		}
		try
		{
			return o.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(o) as string;
		}
		catch
		{
			return null;
		}
	}

	private static int IntProp(object o, string prop)
	{
		if (o == null)
		{
			return 0;
		}
		try
		{
			object obj = o.GetType().GetProperty(prop, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(o, null);
			return (obj != null) ? Convert.ToInt32(obj) : 0;
		}
		catch
		{
			return 0;
		}
	}

	private static string Prettify(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return s;
		}
		s = s.Replace('_', ' ').Trim();
		if (s.Length == 1)
		{
			return s.ToUpperInvariant();
		}
		return char.ToUpperInvariant(s[0]) + s.Substring(1).ToLowerInvariant();
	}
}
