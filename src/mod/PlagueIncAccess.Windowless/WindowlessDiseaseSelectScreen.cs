using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Plugin.Binders;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace PlagueIncAccess.Windowless;

public sealed class WindowlessDiseaseSelectScreen : WindowlessScreen
{
	private struct Gate
	{
		public bool Ok;

		public string Reason;

		public static Gate Yes()
		{
			Gate result = default(Gate);
			result.Ok = true;
			result.Reason = null;
			return result;
		}

		public static Gate No(string why)
		{
			Gate result = default(Gate);
			result.Ok = false;
			result.Reason = why;
			return result;
		}
	}

	private sealed class DiseaseEntry
	{
		public string EnumName;

		public string FallbackName;

		public object Boxed;

		public bool BoxedResolved;
	}

	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private const BindingFlags SF = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private const BindingFlags PubStatic = BindingFlags.Static | BindingFlags.Public;

	private readonly Dictionary<string, DiseaseEntry> _entries = new Dictionary<string, DiseaseEntry>(StringComparer.Ordinal);

	private static readonly Dictionary<string, string> FallbackNames = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		{ "BACTERIA", "Bacteria" },
		{ "VIRUS", "Virus" },
		{ "FUNGUS", "Fungus" },
		{ "PARASITE", "Parasite" },
		{ "PRION", "Prion" },
		{ "NANO_VIRUS", "Nano-Virus" },
		{ "BIO_WEAPON", "Bio-Weapon" },
		{ "NEURAX", "Neurax Worm" },
		{ "NECROA", "Necroa Virus" },
		{ "SIMIAN_FLU", "Simian Flu" },
		{ "VAMPIRE", "Shadow Plague" },
		{ "FROZEN_VIRUS", "Frozen Virus" },
		{ "DISEASEX", "Disease X" },
		{ "XENOLITH_TYPE", "Xenolith" },
		{ "CURE", "Cure" },
		{ "TUTORIAL", "Tutorial" },
		{ "CURETUTORIAL", "Cure tutorial" },
		{ "FAKE_NEWS", "Fake News" }
	};

	private static readonly string[] FallbackOrder = new string[12]
	{
		"BACTERIA", "VIRUS", "FUNGUS", "NEURAX", "PARASITE", "PRION", "NECROA", "NANO_VIRUS", "BIO_WEAPON", "SIMIAN_FLU",
		"VAMPIRE", "XENOLITH_TYPE"
	};

	private static readonly string[] FallbackOrderCure = new string[9] { "BACTERIA", "VIRUS", "PARASITE", "FUNGUS", "PRION", "NANO_VIRUS", "BIO_WEAPON", "FROZEN_VIRUS", "DISEASEX" };

	private static readonly string[] CompletionWords = new string[4] { "Casual", "Normal", "Brutal", "Mega Brutal" };

	private MonoBehaviour _sub;

	public override string Title => "Disease type";

	public void UseSubScreen(MonoBehaviour sub)
	{
		if (Alive(sub))
		{
			_sub = sub;
		}
	}

	private object SubScreen()
	{
		if (Alive(_sub))
		{
			return _sub;
		}
		return FindInScene("CGSDiseaseSubScreen");
	}

	private object CgsScreen()
	{
		try
		{
			object obj = SubScreen();
			if (obj != null)
			{
				object obj2 = obj.GetType().GetField("gameSetupScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
				if (Alive(obj2))
				{
					return obj2;
				}
			}
		}
		catch
		{
		}
		return FindInScene("CGSScreen");
	}

	private bool IsCureFlow()
	{
		try
		{
			PropertyInfo propertyInfo = TypeOf("CGameManager")?.GetProperty("IsCureGame", BindingFlags.Static | BindingFlags.Public);
			if (propertyInfo != null)
			{
				return Convert.ToBoolean(propertyInfo.GetValue(null, null));
			}
		}
		catch
		{
		}
		try
		{
			object obj2 = SubScreen();
			object obj3 = obj2?.GetType().GetField("isCureScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj2);
			return obj3 is bool && (bool)obj3;
		}
		catch
		{
			return false;
		}
	}

	protected override void BuildRows(List<ModelRow> rows)
	{
		Type type = DiseaseEnum();
		if (type == null)
		{
			return;
		}
		foreach (object item in TypeList(type))
		{
			if (item == null)
			{
				continue;
			}
			string text = null;
			try
			{
				text = Enum.GetName(type, item);
			}
			catch
			{
			}
			if (string.IsNullOrEmpty(text))
			{
				continue;
			}
			DiseaseEntry diseaseEntry = EntryFor(text);
			if (diseaseEntry != null)
			{
				DiseaseEntry captured = diseaseEntry;
				rows.Add(new ModelRow
				{
					Label = SpokenName(captured),
					Tag = captured,
					Detail = () => Describe(captured),
					Commit = delegate
					{
						CommitDisease(captured);
					}
				});
			}
		}
	}

	public void RefreshFromGame()
	{
		Refresh();
		SyncCursorFromGame();
	}

	private void SyncCursorFromGame()
	{
		object obj = SelectedTypeInGame();
		if (obj == null)
		{
			return;
		}
		string text = null;
		try
		{
			text = Enum.GetName(DiseaseEnum(), obj);
		}
		catch
		{
		}
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		for (int i = 0; i < base.Rows.Count; i++)
		{
			if (base.Rows[i].Tag is DiseaseEntry diseaseEntry && diseaseEntry.EnumName == text)
			{
				MoveTo(i);
				break;
			}
		}
	}

	public string Header()
	{
		int count = base.Count;
		if (count == 0)
		{
			return "Disease type. No diseases available.";
		}
		int num = 0;
		foreach (ModelRow row in base.Rows)
		{
			if (row.Tag is DiseaseEntry e && !Evaluate(e).Ok)
			{
				num++;
			}
		}
		string text = "Disease type. " + count + ((count == 1) ? " disease." : " diseases.");
		if (num > 0)
		{
			text = text + " " + num + ((num == 1) ? " is locked." : " are locked.") + " Locked ones are still listed and say why.";
		}
		return text + " Up and Down arrows navigate, Enter picks, Space reads the details.";
	}

	private IEnumerable<object> TypeList(Type enumType)
	{
		bool flag = IsCureFlow();
		try
		{
			object obj = SubScreen();
			if (obj != null && obj.GetType().GetProperty("allDiseases", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj, null) is IEnumerable enumerable)
			{
				List<object> list = new List<object>();
				foreach (object item in enumerable)
				{
					if (item != null)
					{
						list.Add(item);
					}
				}
				if (list.Count > 0)
				{
					return list;
				}
			}
		}
		catch
		{
		}
		try
		{
			if ((TypeOf("CGameManager")?.GetField(flag ? "ActiveDiseases_Cure" : "ActiveDiseases", BindingFlags.Static | BindingFlags.Public))?.GetValue(null) is IEnumerable enumerable2)
			{
				List<object> list2 = new List<object>();
				foreach (object item2 in enumerable2)
				{
					if (item2 != null)
					{
						list2.Add(item2);
					}
				}
				if (list2.Count > 0)
				{
					return list2;
				}
			}
		}
		catch
		{
		}
		List<object> list3 = new List<object>();
		string[] array = (flag ? FallbackOrderCure : FallbackOrder);
		foreach (string name in array)
		{
			object obj4 = Boxed(enumType, name);
			if (obj4 != null)
			{
				list3.Add(obj4);
			}
		}
		return list3;
	}

	private DiseaseEntry EntryFor(string enumName)
	{
		if (_entries.TryGetValue(enumName, out var value))
		{
			return value;
		}
		if (!FallbackNames.TryGetValue(enumName, out var value2))
		{
			value2 = Prettify(enumName);
		}
		value = new DiseaseEntry
		{
			EnumName = enumName,
			FallbackName = value2
		};
		_entries[enumName] = value;
		return value;
	}

	private string SpokenName(DiseaseEntry e)
	{
		string text = NameOf(e);
		Gate gate = Evaluate(e);
		if (!gate.Ok)
		{
			return text + ", locked, " + (gate.Reason ?? "not available yet");
		}
		return text;
	}

	private string Describe(DiseaseEntry e)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(NameOf(e)).Append(". ");
		Gate gate = Evaluate(e);
		if (!gate.Ok)
		{
			stringBuilder.Append("Locked: ").Append(gate.Reason ?? "not available yet").Append(". ");
			stringBuilder.Append("Enter will explain rather than select it. ");
		}
		string value = CompletionNote(e);
		if (!string.IsNullOrEmpty(value))
		{
			stringBuilder.Append(value);
			stringBuilder.Append(' ');
		}
		if (IsSelectedInGame(e))
		{
			stringBuilder.Append("This is the disease currently selected. ");
		}
		return stringBuilder.ToString().TrimEnd();
	}

	private string NameOf(DiseaseEntry e)
	{
		string text = DiseaseTag(e.EnumName);
		if (!string.IsNullOrEmpty(text) && e.EnumName != "BACTERIA")
		{
			string text2 = DiseaseTag("BACTERIA");
			if (!string.IsNullOrEmpty(text2) && text == text2)
			{
				text = null;
			}
		}
		return Localise(text, e.FallbackName);
	}

	private string DiseaseTag(string enumName)
	{
		try
		{
			Type type = DiseaseEnum();
			object obj = Boxed(type, enumName);
			if (obj == null)
			{
				return null;
			}
			MethodInfo methodInfo = TypeOf("CGameManager")?.GetMethod("GetDiseaseName", BindingFlags.Static | BindingFlags.Public, null, new Type[1] { type }, null);
			return (methodInfo == null) ? null : (methodInfo.Invoke(null, new object[1] { obj }) as string);
		}
		catch
		{
			return null;
		}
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
		if (string.IsNullOrEmpty(text))
		{
			return fallback;
		}
		if (text.IndexOf(' ') < 0 && text.IndexOf('_') >= 0)
		{
			return fallback;
		}
		return text;
	}

	private static string Prettify(string enumName)
	{
		if (string.IsNullOrEmpty(enumName))
		{
			return "Unknown";
		}
		string text = enumName.Replace('_', ' ').ToLowerInvariant();
		return char.ToUpperInvariant(text[0]) + text.Substring(1);
	}

	private Gate Evaluate(DiseaseEntry e)
	{
		try
		{
			return Available(e);
		}
		catch (Exception e2)
		{
			PIALog.Error("WindowlessDiseaseSelect gate " + e.EnumName, e2);
			return Gate.Yes();
		}
	}

	private Gate Available(DiseaseEntry e)
	{
		object obj = BoxedOf(e);
		if (obj == null)
		{
			return Gate.No("this version of the game does not have it");
		}
		ICollection collection = AllowedDiseaseTypes();
		if (collection != null && !Contains(collection, obj))
		{
			return Gate.No("this scenario does not offer it");
		}
		ICollection collection2 = UnlockedDiseaseTypes();
		if (collection2 != null)
		{
			if (Contains(collection2, obj))
			{
				return Gate.Yes();
			}
			return Gate.No(UnlockHint(e));
		}
		bool? flag = HasUnlockedDisease(obj);
		if (flag.HasValue)
		{
			if (!flag.Value)
			{
				return Gate.No(UnlockHint(e));
			}
			return Gate.Yes();
		}
		return Gate.Yes();
	}

	private ICollection UnlockedDiseaseTypes()
	{
		try
		{
			object obj = CgsScreen();
			if (obj == null)
			{
				return null;
			}
			return obj.GetType().GetProperty("DiseaseTypesUnlocked", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj, null) as ICollection;
		}
		catch
		{
			return null;
		}
	}

	private static ICollection AllowedDiseaseTypes()
	{
		try
		{
			object obj = GameObj();
			if (obj == null)
			{
				return null;
			}
			object obj2 = obj.GetType().GetProperty("SetupParameters", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj, null) ?? obj.GetType().GetField("SetupParameters", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
			if (obj2 == null)
			{
				return null;
			}
			return obj2.GetType().GetField("allowedDiseaseTypes", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj2) as ICollection;
		}
		catch
		{
			return null;
		}
	}

	private static bool? HasUnlockedDisease(object boxedType)
	{
		try
		{
			object obj = LocalPlayerInfo();
			if (obj == null)
			{
				return null;
			}
			MethodInfo method = obj.GetType().GetMethod("HasUnlockedDisease", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { boxedType.GetType() }, null);
			if (method == null)
			{
				return null;
			}
			return Convert.ToBoolean(method.Invoke(obj, new object[1] { boxedType }));
		}
		catch
		{
			return null;
		}
	}

	private string UnlockHint(DiseaseEntry e)
	{
		if (e.EnumName == "XENOLITH_TYPE")
		{
			return "it needs the Xenolith expansion";
		}
		string text = PreviousInChain(e);
		if (!string.IsNullOrEmpty(text))
		{
			return "complete " + text + " on Normal difficulty or higher to unlock it";
		}
		return "you have not unlocked it yet";
	}

	private string PreviousInChain(DiseaseEntry e)
	{
		object obj = BoxedOf(e);
		if (obj == null)
		{
			return null;
		}
		Type type = TypeOf("CGameManager");
		if (type == null)
		{
			return null;
		}
		if (IsCureFlow())
		{
			try
			{
				object obj2 = type.GetMethod("GetCureScenarioType", BindingFlags.Static | BindingFlags.Public, null, new Type[1] { obj.GetType() }, null)?.Invoke(null, new object[1] { obj });
				IList list = type.GetField("CureUnlockOrder", BindingFlags.Static | BindingFlags.Public)?.GetValue(null) as IList;
				if (obj2 != null && list != null)
				{
					int num = list.IndexOf(obj2);
					if (num > 0)
					{
						object obj3 = list[num - 1];
						object obj4 = type.GetMethod("GetCureDiseaseType", BindingFlags.Static | BindingFlags.Public, null, new Type[1] { obj3.GetType() }, null)?.Invoke(null, new object[1] { obj3 });
						if (obj4 != null)
						{
							return NameOfBoxed(obj4);
						}
					}
				}
			}
			catch
			{
			}
			return null;
		}
		try
		{
			object obj6 = type.GetMethod("GetDiseasePrev", BindingFlags.Static | BindingFlags.Public, null, new Type[1] { obj.GetType() }, null)?.Invoke(null, new object[1] { obj });
			if (obj6 == null)
			{
				return null;
			}
			return NameOfBoxed(obj6);
		}
		catch
		{
			return null;
		}
	}

	private string NameOfBoxed(object boxedType)
	{
		try
		{
			string name = Enum.GetName(DiseaseEnum(), boxedType);
			return string.IsNullOrEmpty(name) ? null : NameOf(EntryFor(name));
		}
		catch
		{
			return null;
		}
	}

	private string CompletionNote(DiseaseEntry e)
	{
		object obj = BoxedOf(e);
		if (obj == null)
		{
			return null;
		}
		try
		{
			object obj2 = LocalPlayerInfo();
			if (obj2 == null)
			{
				return null;
			}
			Type type = TypeOf("CGameManager");
			int num;
			if (IsCureFlow())
			{
				object obj3 = (type?.GetMethod("GetCureScenarioType", BindingFlags.Static | BindingFlags.Public, null, new Type[1] { obj.GetType() }, null))?.Invoke(null, new object[1] { obj });
				if (obj3 == null)
				{
					return null;
				}
				MethodInfo method = obj2.GetType().GetMethod("GetCureCompletion", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { obj3.GetType() }, null);
				if (method == null)
				{
					return null;
				}
				num = Convert.ToInt32(method.Invoke(obj2, new object[1] { obj3 }));
			}
			else
			{
				MethodInfo method2 = obj2.GetType().GetMethod("GetDiseaseCompletion", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { obj.GetType() }, null);
				if (method2 == null)
				{
					return null;
				}
				num = Convert.ToInt32(method2.Invoke(obj2, new object[1] { obj }));
			}
			if (num < 0)
			{
				return "You have not beaten this one yet.";
			}
			if (num < CompletionWords.Length)
			{
				return "Best completed on " + CompletionWords[num] + ".";
			}
			return null;
		}
		catch
		{
			return null;
		}
	}

	private void CommitDisease(DiseaseEntry e)
	{
		string text = NameOf(e);
		Gate gate = Evaluate(e);
		if (!gate.Ok)
		{
			Say(text + " is locked. " + Capitalise(gate.Reason ?? "It is not available yet") + ".");
			return;
		}
		object obj = SubScreen();
		if (obj == null)
		{
			Say("The disease screen is not ready yet.");
			return;
		}
		object obj2 = BoxedOf(e);
		if (obj2 == null)
		{
			Say(text + " is not in this version of the game.");
			return;
		}
		object obj3 = null;
		try
		{
			obj3 = obj.GetType().GetMethod("GetButton", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { obj2.GetType() }, null)?.Invoke(obj, new object[1] { obj2 });
		}
		catch (Exception e2)
		{
			AccessibilityUtils.LogFatalError(e2);
		}
		bool flag = false;
		if (Alive(obj3))
		{
			try
			{
				MethodInfo methodInfo = MethodByArity(obj.GetType(), "SelectDisease", 3);
				if (methodInfo != null)
				{
					methodInfo.Invoke(obj, new object[3] { obj3, false, false });
					flag = true;
				}
			}
			catch (Exception e3)
			{
				AccessibilityUtils.LogFatalError(e3);
			}
		}
		if (!flag)
		{
			try
			{
				(obj.GetType().GetMethod("SetDiseaseType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[2]
				{
					obj2.GetType(),
					typeof(bool)
				}, null) ?? MethodByArity(obj.GetType(), "SetDiseaseType", 2))?.Invoke(obj, new object[2] { obj2, false });
			}
			catch (Exception e4)
			{
				AccessibilityUtils.LogFatalError(e4);
			}
		}
		bool num = SameType(SelectedTypeInGame(), obj2);
		bool flag2 = SameType(CgsDiseaseType(), obj2);
		if (num && flag2)
		{
			if (flag)
			{
				Say(text + " selected.");
			}
			else
			{
				Say(text + " selected, but the game's Continue button may not accept it. If Continue does nothing, press Enter on " + text + " again.");
			}
		}
		else
		{
			string text2 = NameOfBoxed(SelectedTypeInGame() ?? CgsDiseaseType());
			Say(string.IsNullOrEmpty(text2) ? (text + " could not be selected.") : (text + " could not be selected. The game still has " + text2 + "."));
		}
	}

	private object SelectedTypeInGame()
	{
		try
		{
			object obj = SubScreen();
			return obj?.GetType().GetField("selectedType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
		}
		catch
		{
			return null;
		}
	}

	private object CgsDiseaseType()
	{
		try
		{
			object obj = CgsScreen();
			return obj?.GetType().GetProperty("DiseaseType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj, null);
		}
		catch
		{
			return null;
		}
	}

	public bool IsSelectedInGame(object tag)
	{
		if (!(tag is DiseaseEntry e))
		{
			return false;
		}
		object obj = BoxedOf(e);
		if (obj == null)
		{
			return false;
		}
		if (!SameType(CgsDiseaseType(), obj))
		{
			return SameType(SelectedTypeInGame(), obj);
		}
		return true;
	}

	private static bool SameType(object a, object b)
	{
		if (a == null || b == null)
		{
			return false;
		}
		try
		{
			return Convert.ToInt32(a) == Convert.ToInt32(b);
		}
		catch
		{
			return false;
		}
	}

	private static Type DiseaseEnum()
	{
		try
		{
			Type type = TypeOf("Disease")?.GetNestedType("EDiseaseType", BindingFlags.Public | BindingFlags.NonPublic);
			if (type != null && type.IsEnum)
			{
				return type;
			}
		}
		catch
		{
		}
		try
		{
			Type type2 = (TypeOf("CGameManager")?.GetField("ActiveDiseases", BindingFlags.Static | BindingFlags.Public)?.FieldType)?.GetElementType();
			if (type2 != null && type2.IsEnum)
			{
				return type2;
			}
		}
		catch
		{
		}
		return null;
	}

	private object BoxedOf(DiseaseEntry e)
	{
		if (e.BoxedResolved)
		{
			return e.Boxed;
		}
		e.BoxedResolved = true;
		e.Boxed = Boxed(DiseaseEnum(), e.EnumName);
		return e.Boxed;
	}

	private static object Boxed(Type enumType, string name)
	{
		try
		{
			if (enumType == null || !enumType.IsEnum)
			{
				return null;
			}
			if (!Enum.IsDefined(enumType, name))
			{
				return null;
			}
			return Enum.Parse(enumType, name);
		}
		catch
		{
			return null;
		}
	}

	private static bool Contains(ICollection collection, object boxed)
	{
		try
		{
			int num = Convert.ToInt32(boxed);
			foreach (object item in collection)
			{
				if (item == null)
				{
					continue;
				}
				try
				{
					if (Convert.ToInt32(item) == num)
					{
						return true;
					}
				}
				catch
				{
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private static object GameObj()
	{
		try
		{
			object obj = TypeOf("CGameManager")?.GetField("game", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			return Alive(obj) ? obj : null;
		}
		catch
		{
			return null;
		}
	}

	private static object LocalPlayerInfo()
	{
		try
		{
			object obj = TypeOf("CGameManager")?.GetField("localPlayerInfo", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			if (obj != null)
			{
				return obj;
			}
		}
		catch
		{
		}
		try
		{
			object obj3 = TypeOf("CNetworkManager")?.GetField("network", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
			if (!Alive(obj3))
			{
				return null;
			}
			return obj3.GetType().GetProperty("LocalPlayerInfo", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj3, null);
		}
		catch
		{
			return null;
		}
	}

	private static Type TypeOf(string name)
	{
		try
		{
			return TypeCache.Resolve(name);
		}
		catch
		{
			return null;
		}
	}

	private static MethodInfo MethodByArity(Type t, string name, int argc)
	{
		if (t == null)
		{
			return null;
		}
		MethodInfo methodInfo = null;
		try
		{
			MethodInfo[] methods = t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo2 in methods)
			{
				if (!(methodInfo2.Name != name) && methodInfo2.GetParameters().Length == argc)
				{
					if (methodInfo != null)
					{
						return null;
					}
					methodInfo = methodInfo2;
				}
			}
			return methodInfo;
		}
		catch
		{
			return null;
		}
	}

	private static object FindInScene(string typeName)
	{
		try
		{
			Type type = TypeOf(typeName);
			if (type == null)
			{
				return null;
			}
			UnityEngine.Object @object = PlagueIncAccess.SceneFind.First(type);
			return (@object == null) ? null : @object;
		}
		catch
		{
			return null;
		}
	}

	private static bool Alive(object o)
	{
		if (o == null)
		{
			return false;
		}
		UnityEngine.Object @object = (UnityEngine.Object)((o is UnityEngine.Object) ? o : null);
		if (@object != null)
		{
			return @object != null;
		}
		return true;
	}

	private static string Capitalise(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return s;
		}
		return char.ToUpperInvariant(s[0]) + s.Substring(1);
	}

	private void Say(string text)
	{
		try
		{
			Core?.Output(text, SpeechPriority.UI, "select", interrupt: true);
		}
		catch
		{
		}
	}
}
