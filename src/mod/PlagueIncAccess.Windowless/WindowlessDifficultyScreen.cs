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

public sealed class WindowlessDifficultyScreen : WindowlessScreen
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

	private sealed class DifficultyEntry
	{
		public int Index;

		public string Id;

		public string FallbackName;

		public string FallbackDesc;
	}

	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private const BindingFlags PubInstance = BindingFlags.Instance | BindingFlags.Public;

	private const BindingFlags PubStatic = BindingFlags.Static | BindingFlags.Public;

	private readonly List<DifficultyEntry> _entries = new List<DifficultyEntry>();

	private static readonly string[] FallbackNames = new string[4] { "Casual", "Normal", "Brutal", "Mega Brutal" };

	private static readonly string[] FallbackIds = new string[4] { "casual", "normal", "brutal", "mega-brutal" };

	private static readonly string[] FallbackDescs = new string[4] { "Humans barely react to your disease. Recommended for a first run with a new plague type.", "The standard game. Doctors and governments respond at normal rates.", "Humans react faster, hygiene is better and scientists work harder.", "The hardest setting. Genetic re-shuffles can undo your progress." };

	private MonoBehaviour _sub;

	public override string Title => "Difficulty";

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
		return FindInScene("CGSDifficultySubScreen");
	}

	private object CgsScreen()
	{
		try
		{
			object obj = SubScreen();
			if (obj != null)
			{
				Type type = obj.GetType();
				object obj2 = type.GetField("cgsScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) ?? type.GetField("gameSetupScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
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

	private bool IsCureUi()
	{
		try
		{
			object obj = SubScreen();
			if (obj?.GetType().GetField("isCureUI", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) is bool result)
			{
				return result;
			}
		}
		catch
		{
		}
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
		return false;
	}

	protected override void BuildRows(List<ModelRow> rows)
	{
		SyncEntriesWithGame();
		foreach (DifficultyEntry entry in _entries)
		{
			DifficultyEntry e = entry;
			rows.Add(new ModelRow
			{
				Label = SpokenName(e),
				Tag = e,
				Detail = () => Describe(e),
				Commit = delegate
				{
					CommitDifficulty(e);
				}
			});
		}
	}

	private void SyncEntriesWithGame()
	{
		IList list = DifficultyIds();
		int num = ((list != null && list.Count > 0) ? list.Count : FallbackNames.Length);
		for (int i = _entries.Count; i < num; i++)
		{
			string text = null;
			try
			{
				if (list != null && i < list.Count)
				{
					text = list[i] as string;
				}
			}
			catch
			{
			}
			if (string.IsNullOrEmpty(text))
			{
				text = ((i < FallbackIds.Length) ? FallbackIds[i] : ("difficulty-" + i));
			}
			_entries.Add(new DifficultyEntry
			{
				Index = i,
				Id = text,
				FallbackName = ((i < FallbackNames.Length) ? FallbackNames[i] : ("Difficulty " + (i + 1))),
				FallbackDesc = ((i < FallbackDescs.Length) ? FallbackDescs[i] : null)
			});
		}
	}

	private static IList DifficultyIds()
	{
		try
		{
			return TypeOf("CGameManager")?.GetField("Difficulties", BindingFlags.Static | BindingFlags.Public)?.GetValue(null) as IList;
		}
		catch
		{
			return null;
		}
	}

	public void RefreshFromGame()
	{
		Refresh();
		SyncCursorFromGame();
	}

	private void SyncCursorFromGame()
	{
		int num = CommittedIndex();
		if (num < 0)
		{
			return;
		}
		for (int i = 0; i < base.Rows.Count; i++)
		{
			if (base.Rows[i].Tag is DifficultyEntry difficultyEntry && difficultyEntry.Index == num)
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
			return "Difficulty. No difficulties available.";
		}
		string text = "Difficulty. " + count + ((count == 1) ? " level." : " levels.");
		string text2 = CommittedName();
		if (!string.IsNullOrEmpty(text2))
		{
			text = text + " Currently " + text2 + ".";
		}
		return text + " Up and Down arrows navigate, Enter picks, Space reads what it changes.";
	}

	private string SpokenName(DifficultyEntry e)
	{
		string text = NameOf(e);
		Gate gate = Evaluate(e);
		if (!gate.Ok)
		{
			return text + ", unavailable, " + (gate.Reason ?? "not allowed here");
		}
		if (CommittedIndex() != e.Index)
		{
			return text;
		}
		return text + ", selected";
	}

	private string Describe(DifficultyEntry e)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(NameOf(e)).Append(". ");
		Gate gate = Evaluate(e);
		if (!gate.Ok)
		{
			stringBuilder.Append("Unavailable: ").Append(gate.Reason ?? "not allowed here").Append(". ");
		}
		string value = DescriptionOf(e);
		if (!string.IsNullOrEmpty(value))
		{
			stringBuilder.Append(value);
			stringBuilder.Append(' ');
		}
		if (CommittedIndex() == e.Index)
		{
			stringBuilder.Append("This is the difficulty the game currently has. ");
		}
		return stringBuilder.ToString().TrimEnd();
	}

	private string NameOf(DifficultyEntry e)
	{
		try
		{
			MethodInfo methodInfo = TypeOf("CGameManager")?.GetMethod("GetDifficultyLocalisedString", BindingFlags.Static | BindingFlags.Public, null, new Type[2]
			{
				typeof(int),
				typeof(bool)
			}, null);
			if (methodInfo != null)
			{
				string text = methodInfo.Invoke(null, new object[2] { e.Index, false }) as string;
				if (!string.IsNullOrEmpty(text) && !LooksLikeKey(text))
				{
					return text;
				}
			}
		}
		catch
		{
		}
		return Localise(KeyFromDict("DifficultyNames", e.Index), e.FallbackName);
	}

	private string DescriptionOf(DifficultyEntry e)
	{
		if (IsCureUi())
		{
			string text = CureDescription(e.Index);
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
		}
		string text2 = KeyFromDict("DifficultyDescriptions", e.Index);
		string text3 = (string.IsNullOrEmpty(text2) ? null : LocaliseRaw(text2));
		if (string.IsNullOrEmpty(text3) || LooksLikeKey(text3))
		{
			return e.FallbackDesc;
		}
		StringBuilder stringBuilder = new StringBuilder();
		string[] array = text3.Split('\n');
		for (int i = 0; i < array.Length; i++)
		{
			string text4 = array[i].Trim();
			if (text4.Length != 0)
			{
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append(". ");
				}
				stringBuilder.Append(text4);
			}
		}
		if (stringBuilder.Length == 0)
		{
			return e.FallbackDesc;
		}
		if (stringBuilder[stringBuilder.Length - 1] != '.')
		{
			stringBuilder.Append('.');
		}
		return stringBuilder.ToString();
	}

	private static string CureDescription(int index)
	{
		try
		{
			Type type = TypeOf("CGameManager");
			if (type == null)
			{
				return null;
			}
			IList list = type.GetField("CureDifficultyLabel", BindingFlags.Static | BindingFlags.Public)?.GetValue(null) as IList;
			IList list2 = type.GetField("CureDifficultyBullets", BindingFlags.Static | BindingFlags.Public)?.GetValue(null) as IList;
			StringBuilder stringBuilder = new StringBuilder();
			if (list != null && index >= 0 && index < list.Count)
			{
				string text = LocaliseRaw(list[index] as string) ?? (list[index] as string);
				if (!string.IsNullOrEmpty(text))
				{
					stringBuilder.Append(text.Replace('\n', ' ').Trim()).Append('.');
				}
			}
			if (list2 != null && index >= 0 && index < list2.Count && list2[index] is IList list3)
			{
				foreach (object item in list3)
				{
					string text2 = item as string;
					if (!string.IsNullOrEmpty(text2))
					{
						string text3 = LocaliseRaw(text2) ?? text2;
						if (stringBuilder.Length > 0)
						{
							stringBuilder.Append(' ');
						}
						stringBuilder.Append(text3.Trim());
						if (text3.Length > 0 && text3[text3.Length - 1] != '.')
						{
							stringBuilder.Append('.');
						}
					}
				}
			}
			return (stringBuilder.Length == 0) ? null : stringBuilder.ToString();
		}
		catch
		{
			return null;
		}
	}

	private static string KeyFromDict(string fieldName, int index)
	{
		try
		{
			if (!(TypeOf("CGameManager")?.GetField(fieldName, BindingFlags.Static | BindingFlags.Public)?.GetValue(null) is IDictionary dictionary) || index < 0)
			{
				return null;
			}
			object key = (uint)index;
			return dictionary.Contains(key) ? (dictionary[key] as string) : null;
		}
		catch
		{
			return null;
		}
	}

	private static string Localise(string key, string fallback)
	{
		string text = LocaliseRaw(key);
		if (string.IsNullOrEmpty(text) || LooksLikeKey(text))
		{
			return fallback;
		}
		return text;
	}

	private static string LocaliseRaw(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return null;
		}
		try
		{
			return AccessibilityMgr.LocaliseGameKey(key);
		}
		catch
		{
			return null;
		}
	}

	private static bool LooksLikeKey(string s)
	{
		if (!string.IsNullOrEmpty(s) && s.IndexOf(' ') < 0)
		{
			return s.IndexOf('_') >= 0;
		}
		return false;
	}

	private Gate Evaluate(DifficultyEntry e)
	{
		try
		{
			return Available(e);
		}
		catch (Exception e2)
		{
			PIALog.Error("WindowlessDifficulty gate " + e.Id, e2);
			return Gate.Yes();
		}
	}

	private Gate Available(DifficultyEntry e)
	{
		object obj = SetupParameters();
		if (obj == null)
		{
			return Gate.Yes();
		}
		bool flag;
		try
		{
			object obj2 = obj.GetType().GetField("lockDifficulty", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
			flag = obj2 is bool && (bool)obj2;
		}
		catch
		{
			return Gate.Yes();
		}
		if (!flag)
		{
			return Gate.Yes();
		}
		string text = null;
		try
		{
			text = obj.GetType().GetField("difficulty", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) as string;
		}
		catch
		{
		}
		if (string.IsNullOrEmpty(text))
		{
			return Gate.Yes();
		}
		string[] array = text.Replace(" ", "").Split(',');
		for (int i = 0; i < array.Length; i++)
		{
			if (string.Equals(array[i], e.Id, StringComparison.OrdinalIgnoreCase))
			{
				return Gate.Yes();
			}
		}
		return Gate.No("this scenario fixes the difficulty");
	}

	private static object SetupParameters()
	{
		try
		{
			object obj = GameObj();
			if (obj == null)
			{
				return null;
			}
			return obj.GetType().GetProperty("SetupParameters", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj, null) ?? obj.GetType().GetField("SetupParameters", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
		}
		catch
		{
			return null;
		}
	}

	private void CommitDifficulty(DifficultyEntry e)
	{
		string text = NameOf(e);
		Gate gate = Evaluate(e);
		if (!gate.Ok)
		{
			Say(text + " is not available. " + Capitalise(gate.Reason ?? "It is not allowed here") + ".");
			return;
		}
		object obj = SubScreen();
		if (obj == null)
		{
			Say("The difficulty screen is not ready yet.");
			return;
		}
		bool flag = false;
		object obj2 = FindButton(obj, e.Index);
		if (Alive(obj2))
		{
			try
			{
				MethodInfo methodInfo = obj.GetType().GetMethod("ChooseDifficulty", BindingFlags.Instance | BindingFlags.Public, null, new Type[2]
				{
					obj2.GetType(),
					typeof(bool)
				}, null) ?? MethodByArity(obj.GetType(), "ChooseDifficulty", 2);
				if (methodInfo != null)
				{
					methodInfo.Invoke(obj, new object[2] { obj2, false });
					flag = true;
				}
			}
			catch (Exception e2)
			{
				AccessibilityUtils.LogFatalError(e2);
			}
		}
		if (!flag)
		{
			WriteDifficultyDirect(e.Index);
		}
		int num = CommittedIndex();
		if (num == e.Index)
		{
			Say(text + " selected.");
			return;
		}
		string text2 = NameOfIndex(num);
		Say(string.IsNullOrEmpty(text2) ? (text + " could not be selected.") : (text + " could not be selected. The game still has " + text2 + "."));
	}

	private static object FindButton(object sub, int index)
	{
		try
		{
			if (!(sub.GetType().GetField("buttons", BindingFlags.Instance | BindingFlags.Public)?.GetValue(sub) is IList list))
			{
				return null;
			}
			foreach (object item in list)
			{
				if (item == null)
				{
					continue;
				}
				try
				{
					FieldInfo field = item.GetType().GetField("difficulty", BindingFlags.Instance | BindingFlags.Public);
					if (field != null && Convert.ToInt32(field.GetValue(item)) == index)
					{
						return item;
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
		return null;
	}

	private void WriteDifficultyDirect(int index)
	{
		try
		{
			object obj = CgsScreen();
			obj?.GetType().GetProperty("Difficulty", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(obj, (uint)index, null);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		try
		{
			PlayerPrefs.SetInt("CGSDifficulty-last", index);
		}
		catch
		{
		}
	}

	public int CommittedIndex()
	{
		try
		{
			object obj = CgsScreen();
			object obj2 = obj?.GetType().GetProperty("Difficulty", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj, null);
			if (obj2 != null)
			{
				return Convert.ToInt32(obj2);
			}
		}
		catch
		{
		}
		return -1;
	}

	public string CommittedName()
	{
		return NameOfIndex(CommittedIndex());
	}

	private string NameOfIndex(int index)
	{
		if (index < 0)
		{
			return null;
		}
		foreach (DifficultyEntry entry in _entries)
		{
			if (entry.Index == index)
			{
				return NameOf(entry);
			}
		}
		return null;
	}

	public int GameDifficultyOrMinusOne()
	{
		try
		{
			object obj = GameObj();
			object obj2 = obj?.GetType().GetProperty("Difficulty", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj, null);
			if (obj2 != null)
			{
				return Convert.ToInt32(obj2);
			}
		}
		catch
		{
		}
		return -1;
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
