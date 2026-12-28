using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Plugin.Binders;
using UnityEngine;

namespace PlagueIncAccess.Windowless;

public sealed class WindowlessGeneScreen : WindowlessScreen
{
	public sealed class LoadoutSlot
	{
		public string Category;

		public string Gene;

		public bool Filled => Gene != null;
	}

	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private const BindingFlags SF = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private const string LockedMessageKey = "FE_Disease_Gene_Locked_Message";

	private const string CureLockedMessage = "Unlock an advisor everytime you beat a disease in Cure Mode.";

	public object Host;

	public override string Title
	{
		get
		{
			if (!ScenarioLocksGenes())
			{
				return "Genetic code";
			}
			return "Genetic code, fixed by this scenario";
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

	private static object CUI()
	{
		try
		{
			return TypeOf("CUIManager")?.GetField("instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
		}
		catch
		{
			return null;
		}
	}

	private static bool StaticBool(string typeName, string propertyName)
	{
		try
		{
			PropertyInfo propertyInfo = TypeOf(typeName)?.GetProperty(propertyName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			return propertyInfo != null && Convert.ToBoolean(propertyInfo.GetValue(null, null));
		}
		catch
		{
			return false;
		}
	}

	private object CgsScreen()
	{
		if (Alive(Host))
		{
			try
			{
				if (Host.GetType().Name == "CGSScreen")
				{
					return Host;
				}
				object obj = (Host.GetType().GetField("gameSetupScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ?? Host.GetType().GetField("cgsScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))?.GetValue(Host);
				if (Alive(obj))
				{
					return obj;
				}
			}
			catch
			{
			}
		}
		object obj3 = CUI();
		if (obj3 != null)
		{
			try
			{
				object obj4 = obj3.GetType().GetMethod("GetCurrentScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null)?.Invoke(obj3, null);
				if (Alive(obj4) && obj4.GetType().Name == "CGSScreen")
				{
					return obj4;
				}
			}
			catch
			{
			}
			string text = (StaticBool("CGameManager", "IsCureGame") ? "GameSetupScreen_Cure" : (StaticBool("CGameManager", "IsOutbreakGame") ? "GameSetupScreen_Outbreak" : "GameSetupScreen"));
			try
			{
				object obj6 = obj3.GetType().GetMethod("GetScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { typeof(string) }, null)?.Invoke(obj3, new object[1] { text });
				if (Alive(obj6) && obj6.GetType().Name == "CGSScreen")
				{
					return obj6;
				}
			}
			catch
			{
			}
		}
		try
		{
			Type type = TypeOf("CGSScreen");
			if (type == null)
			{
				return null;
			}
			UnityEngine.Object @object = PlagueIncAccess.SceneFind.First(type);
			return Alive(@object) ? @object : null;
		}
		catch
		{
			return null;
		}
	}

	private static IList ListProp(object cgs, string name)
	{
		try
		{
			return cgs?.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(cgs, null) as IList;
		}
		catch
		{
			return null;
		}
	}

	private static IDictionary SelectedGenes(object cgs)
	{
		try
		{
			return cgs?.GetType().GetProperty("SelectedGenes", BindingFlags.Instance | BindingFlags.Public)?.GetValue(cgs, null) as IDictionary;
		}
		catch
		{
			return null;
		}
	}

	private static object CategoryOf(object gene)
	{
		try
		{
			return gene?.GetType().GetField("geneCategory", BindingFlags.Instance | BindingFlags.Public)?.GetValue(gene);
		}
		catch
		{
			return null;
		}
	}

	private static int CatIndex(object boxedCategory)
	{
		try
		{
			return (boxedCategory == null) ? (-1) : Convert.ToInt32(boxedCategory);
		}
		catch
		{
			return -1;
		}
	}

	private bool IsCureGeneUI()
	{
		try
		{
			if (Host == null)
			{
				return false;
			}
			FieldInfo field = Host.GetType().GetField("isCureUIElement", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			return field != null && Convert.ToBoolean(field.GetValue(Host));
		}
		catch
		{
			return false;
		}
	}

	private static string Str(object o, string field)
	{
		try
		{
			return o?.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public)?.GetValue(o) as string;
		}
		catch
		{
			return null;
		}
	}

	private static string Localise(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return null;
		}
		try
		{
			string text = AccessibilityMgr.LocaliseGameKey(key);
			return string.IsNullOrEmpty(text) ? key : text;
		}
		catch
		{
			return key;
		}
	}

	private static string GeneName(object gene)
	{
		string text = Localise(Str(gene, "geneName"));
		if (!string.IsNullOrEmpty(text))
		{
			return text;
		}
		return "Gene";
	}

	private static string GeneDescription(object gene)
	{
		return Localise(Str(gene, "geneDescription"));
	}

	private static string CategoryName(object boxedCategory)
	{
		if (boxedCategory == null)
		{
			return "Genes";
		}
		try
		{
			if (TypeOf("CGameManager")?.GetField("GeneCategoryNames", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) is IDictionary dictionary && dictionary.Contains(boxedCategory))
			{
				string text = Localise(dictionary[boxedCategory] as string);
				if (!string.IsNullOrEmpty(text))
				{
					return text;
				}
			}
		}
		catch
		{
		}
		return Humanise(boxedCategory.ToString());
	}

	private static string Humanise(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "Genes";
		}
		if (s.StartsWith("ALLELE_", StringComparison.Ordinal))
		{
			s = s.Substring("ALLELE_".Length);
		}
		s = s.Replace('_', ' ').Trim().ToLowerInvariant();
		if (s.Length == 0)
		{
			return "Genes";
		}
		return char.ToUpperInvariant(s[0]) + s.Substring(1);
	}

	private static bool ScenarioLocksGenes()
	{
		try
		{
			object obj = TypeOf("CGameManager")?.GetField("game", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
			if (obj == null)
			{
				return false;
			}
			object obj2 = obj.GetType().GetProperty("SetupParameters", BindingFlags.Instance | BindingFlags.Public)?.GetValue(obj, null);
			if (obj2 == null)
			{
				return false;
			}
			FieldInfo field = obj2.GetType().GetField("lockAllGenes", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			return field != null && Convert.ToBoolean(field.GetValue(obj2));
		}
		catch
		{
			return false;
		}
	}

	private static bool IsUnlocked(object gene, HashSet<object> unlockedSet)
	{
		if (unlockedSet != null)
		{
			return unlockedSet.Contains(gene);
		}
		try
		{
			object obj = TypeOf("CGameManager")?.GetField("localPlayerInfo", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
			if (obj == null)
			{
				return true;
			}
			MethodInfo[] methods = obj.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo in methods)
			{
				if (!(methodInfo.Name != "GetGeneUnlocked"))
				{
					ParameterInfo[] parameters = methodInfo.GetParameters();
					if (parameters.Length == 1 && parameters[0].ParameterType.IsInstanceOfType(gene))
					{
						return Convert.ToBoolean(methodInfo.Invoke(obj, new object[1] { gene }));
					}
				}
			}
		}
		catch
		{
		}
		return true;
	}

	private static HashSet<object> UnlockedSet(object cgs)
	{
		IList list = ListProp(cgs, "UnlockedGenes");
		if (list == null)
		{
			return null;
		}
		HashSet<object> hashSet = new HashSet<object>();
		foreach (object item in list)
		{
			if (item != null)
			{
				hashSet.Add(item);
			}
		}
		return hashSet;
	}

	private List<object> ApplicableCategories(object cgs)
	{
		try
		{
			object obj = cgs?.GetType().GetField("geneSubScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(cgs);
			if (!Alive(obj))
			{
				return null;
			}
			string text = ((!StaticBool("CGameManager", "IsCureGame")) ? (DiseaseTypeIndex(cgs) switch
			{
				8 => "necroaCategories", 
				9 => "simianCategories", 
				11 => "vampireCategories", 
				17 => "xenoLithCategories", 
				_ => "standardCategories", 
			}) : "cureCategories");
			string name = text;
			if (!(obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) is IEnumerable enumerable))
			{
				return null;
			}
			List<object> list = new List<object>();
			HashSet<int> hashSet = new HashSet<int>();
			foreach (object item in enumerable)
			{
				int num = CatIndex(item);
				if (num > 0 && hashSet.Add(num))
				{
					list.Add(item);
				}
			}
			return (list.Count > 0) ? list : null;
		}
		catch
		{
			return null;
		}
	}

	private static int DiseaseTypeIndex(object cgs)
	{
		try
		{
			object obj = cgs?.GetType().GetProperty("DiseaseType", BindingFlags.Instance | BindingFlags.Public)?.GetValue(cgs, null);
			return (obj == null) ? (-1) : Convert.ToInt32(obj);
		}
		catch
		{
			return -1;
		}
	}

	private static List<object> CategoriesInCatalogue(IList allGenes)
	{
		List<object> list = new List<object>();
		HashSet<int> hashSet = new HashSet<int>();
		foreach (object allGene in allGenes)
		{
			if (allGene != null)
			{
				object obj = CategoryOf(allGene);
				int num = CatIndex(obj);
				if (num > 0 && hashSet.Add(num))
				{
					list.Add(obj);
				}
			}
		}
		return list;
	}

	protected override void BuildRows(List<ModelRow> rows)
	{
		object obj = CgsScreen();
		if (obj == null)
		{
			return;
		}
		IList list = ListProp(obj, "AllGenes");
		if (list == null || list.Count == 0)
		{
			return;
		}
		HashSet<object> unlockedSet = UnlockedSet(obj);
		List<object> obj2 = ApplicableCategories(obj) ?? CategoriesInCatalogue(list);
		Dictionary<int, object> dictionary = PickedByCategory(obj);
		bool scenarioLocked = ScenarioLocksGenes();
		foreach (object item in obj2)
		{
			int num = CatIndex(item);
			string text = CategoryName(item);
			foreach (object item2 in list)
			{
				if (item2 == null || CatIndex(CategoryOf(item2)) != num)
				{
					continue;
				}
				object capturedGene = item2;
				object capturedCat = item;
				string capturedCatName = text;
				string value = GeneName(item2);
				dictionary.TryGetValue(num, out var value2);
				bool flag = value2 == item2;
				bool flag2 = IsUnlocked(item2, unlockedSet);
				if (flag2)
				{
					StringBuilder stringBuilder = new StringBuilder(value);
					if (flag)
					{
						stringBuilder.Append(", equipped");
					}
					if (!flag2)
					{
						stringBuilder.Append(", locked");
					}
					rows.Add(new ModelRow
					{
						Label = stringBuilder.ToString(),
						Group = text,
						Tag = capturedGene,
						Detail = () => BuildDetail(capturedGene, capturedCat, capturedCatName, scenarioLocked),
						Commit = delegate
						{
							Equip(capturedGene, capturedCat, capturedCatName);
						}
					});
				}
			}
		}
	}

	private static Dictionary<int, object> PickedByCategory(object cgs)
	{
		Dictionary<int, object> dictionary = new Dictionary<int, object>();
		try
		{
			IDictionary dictionary2 = SelectedGenes(cgs);
			if (dictionary2 == null)
			{
				return dictionary;
			}
			foreach (DictionaryEntry item in dictionary2)
			{
				int num = CatIndex(item.Key);
				if (num >= 0)
				{
					dictionary[num] = item.Value;
				}
			}
		}
		catch
		{
		}
		return dictionary;
	}

	private string BuildDetail(object gene, object category, string catName, bool scenarioLocked)
	{
		List<string> list = new List<string>
		{
			GeneName(gene),
			catName
		};
		object obj = CgsScreen();
		bool num = IsUnlocked(gene, UnlockedSet(obj));
		object obj2 = ((obj != null) ? SelectedGeneOf(obj, category) : null);
		if (!num)
		{
			list.Add("Locked");
		}
		else if (obj2 == gene)
		{
			list.Add("Equipped");
		}
		else if (obj2 != null)
		{
			list.Add(catName + " currently holds " + GeneName(obj2));
		}
		else
		{
			list.Add(catName + " is empty");
		}
		if (scenarioLocked)
		{
			list.Add("This scenario fixes the genetic code, so it cannot be changed");
		}
		string text = (num ? GeneDescription(gene) : Localise(IsCureGeneUI() ? "Unlock an advisor everytime you beat a disease in Cure Mode." : "FE_Disease_Gene_Locked_Message"));
		if (!string.IsNullOrEmpty(text))
		{
			list.Add(text);
		}
		return string.Join(". ", list.ToArray());
	}

	private static object SelectedGeneOf(object cgs, object boxedCategory)
	{
		if (cgs == null || boxedCategory == null)
		{
			return null;
		}
		try
		{
			MethodInfo method = cgs.GetType().GetMethod("GetSelectedGene", BindingFlags.Instance | BindingFlags.Public);
			if (method != null)
			{
				return method.Invoke(cgs, new object[1] { boxedCategory });
			}
		}
		catch
		{
		}
		try
		{
			IDictionary dictionary = SelectedGenes(cgs);
			if (dictionary != null && dictionary.Contains(boxedCategory))
			{
				return dictionary[boxedCategory];
			}
		}
		catch
		{
		}
		return null;
	}

	private void UnequipCategory(object cgs, object category, string catName, string geneName)
	{
		if (ScenarioLocksGenes())
		{
			Say("This scenario fixes the genetic code, so " + catName + " cannot be cleared.", interrupt: true);
			return;
		}
		try
		{
			MethodInfo method = cgs.GetType().GetMethod("ClearGene", BindingFlags.Instance | BindingFlags.Public);
			if (method == null)
			{
				Say("Clearing a gene is not reachable.", interrupt: true);
				return;
			}
			method.Invoke(cgs, new object[1] { category });
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			Say(geneName + " could not be un-picked.", interrupt: true);
			return;
		}
		ForgetPick(cgs, category);
		if (SelectedGeneOf(cgs, category) == null)
		{
			PIALog.Info("WindowlessGeneScreen: un-equipped " + geneName + " from " + catName);
			Say(geneName + " un-picked. " + catName + " is now empty.", interrupt: true);
		}
		else
		{
			PIALog.Warn("WindowlessGeneScreen: ClearGene did not take for " + catName);
			Say(geneName + " could not be un-picked.", interrupt: true);
		}
	}

	private void Equip(object gene, object category, string catName)
	{
		object obj = CgsScreen();
		string text = GeneName(gene);
		if (obj == null)
		{
			Say("The gene screen is not ready yet.", interrupt: true);
			return;
		}
		if (category == null)
		{
			Say(text + " has no category, so it cannot be equipped.", interrupt: true);
			return;
		}
		if (ScenarioLocksGenes())
		{
			Say(text + " cannot be equipped. This scenario fixes the genetic code.", interrupt: true);
			return;
		}
		if (!IsUnlocked(gene, UnlockedSet(obj)))
		{
			string text2 = Localise("FE_Disease_Gene_Locked_Message");
			Say(text + " is locked." + (string.IsNullOrEmpty(text2) ? "" : (" " + text2)), interrupt: true);
			return;
		}
		if (SelectedGeneOf(obj, category) == gene)
		{
			UnequipCategory(obj, category, catName, text);
			return;
		}
		try
		{
			MethodInfo method = obj.GetType().GetMethod("ChooseGene", BindingFlags.Instance | BindingFlags.Public);
			if (method == null)
			{
				Say("Gene selection is not reachable.", interrupt: true);
				return;
			}
			method.Invoke(obj, new object[1] { gene });
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			Say(text + " did not equip.", interrupt: true);
			return;
		}
		RememberPick(obj, gene, category);
		if (SelectedGeneOf(obj, category) == gene)
		{
			PIALog.Info("WindowlessGeneScreen: equipped " + text + " in " + catName);
			Say(text + " equipped in " + catName + ".", interrupt: true);
		}
		else
		{
			PIALog.Warn("WindowlessGeneScreen: ChooseGene did not take for " + text);
			Say(text + " did not equip.", interrupt: true);
		}
	}

	public void UnequipCurrentCategory()
	{
		ModelRow current = base.Current;
		if (current == null)
		{
			Say("Nothing focused.", interrupt: true);
			return;
		}
		object obj = CategoryOf(current.Tag);
		string text = CategoryName(obj);
		object obj2 = CgsScreen();
		if (obj2 == null || obj == null)
		{
			Say("The gene screen is not ready yet.", interrupt: true);
			return;
		}
		if (ScenarioLocksGenes())
		{
			Say("This scenario fixes the genetic code, so " + text + " cannot be cleared.", interrupt: true);
			return;
		}
		object obj3 = SelectedGeneOf(obj2, obj);
		if (obj3 == null)
		{
			Say(text + " is already empty.", interrupt: true);
			return;
		}
		string text2 = GeneName(obj3);
		try
		{
			MethodInfo method = obj2.GetType().GetMethod("ClearGene", BindingFlags.Instance | BindingFlags.Public);
			if (method == null)
			{
				Say("Clearing a gene is not reachable.", interrupt: true);
				return;
			}
			method.Invoke(obj2, new object[1] { obj });
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			Say(text + " could not be cleared.", interrupt: true);
			return;
		}
		ForgetPick(obj2, obj);
		if (SelectedGeneOf(obj2, obj) == null)
		{
			Say(text2 + " removed from " + text + ".", interrupt: true);
		}
		else
		{
			Say(text + " could not be cleared.", interrupt: true);
		}
		Refresh();
	}

	private static string PrefKey(object cgs, object boxedCategory)
	{
		try
		{
			object obj = cgs?.GetType().GetProperty("DiseaseType", BindingFlags.Instance | BindingFlags.Public)?.GetValue(cgs, null);
			if (obj == null || boxedCategory == null)
			{
				return null;
			}
			return "CGSGene-" + obj?.ToString() + "-" + boxedCategory;
		}
		catch
		{
			return null;
		}
	}

	private static void RememberPick(object cgs, object gene, object boxedCategory)
	{
		try
		{
			string text = PrefKey(cgs, boxedCategory);
			string value = Str(gene, "id");
			if (!string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(value))
			{
				PlayerPrefs.SetString(text, value);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static void ForgetPick(object cgs, object boxedCategory)
	{
		try
		{
			string text = PrefKey(cgs, boxedCategory);
			if (!string.IsNullOrEmpty(text))
			{
				PlayerPrefs.DeleteKey(text);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public IList<LoadoutSlot> ReadLoadout()
	{
		List<LoadoutSlot> list = new List<LoadoutSlot>();
		try
		{
			object obj = CgsScreen();
			if (obj == null)
			{
				return list;
			}
			IList list2 = ListProp(obj, "AllGenes");
			foreach (object item in ApplicableCategories(obj) ?? ((list2 != null) ? CategoriesInCatalogue(list2) : new List<object>()))
			{
				object obj2 = SelectedGeneOf(obj, item);
				list.Add(new LoadoutSlot
				{
					Category = CategoryName(item),
					Gene = ((obj2 != null) ? GeneName(obj2) : null)
				});
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		return list;
	}

	public string DescribeLoadout()
	{
		IList<LoadoutSlot> list = ReadLoadout();
		if (list.Count == 0)
		{
			return "No gene slots are available.";
		}
		int num = 0;
		foreach (LoadoutSlot item in list)
		{
			if (item.Filled)
			{
				num++;
			}
		}
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(num).Append(" of ").Append(list.Count)
			.Append((num == 1) ? " slot filled." : " slots filled.");
		foreach (LoadoutSlot item2 in list)
		{
			stringBuilder.Append(' ').Append(item2.Category).Append(", ");
			stringBuilder.Append(item2.Filled ? item2.Gene : "empty");
			stringBuilder.Append('.');
		}
		if (ScenarioLocksGenes())
		{
			stringBuilder.Append(" This scenario fixes the genetic code.");
		}
		return stringBuilder.ToString();
	}

	public void AnnounceLoadout()
	{
		Say(DescribeLoadout(), interrupt: true);
	}
}
