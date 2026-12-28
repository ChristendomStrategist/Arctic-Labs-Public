using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Plugin.Binders;

namespace PlagueIncAccess.Windowless;

public sealed class WindowlessDiseaseScreen : WindowlessScreen
{
	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private readonly List<string> _tabs = new List<string>();

	private int _tabIndex;

	private bool _showEvolved;

	public Action<object> ExternalCommit;

	public override string Title => (CurrentTab ?? "Disease") + (_showEvolved ? ", evolved" : ", available");

	public string CurrentTab
	{
		get
		{
			if (_tabIndex < 0 || _tabIndex >= _tabs.Count)
			{
				return null;
			}
			return _tabs[_tabIndex];
		}
	}

	public IList<string> TabNames => _tabs;

	private static object Disease()
	{
		try
		{
			Type type = TypeCache.Resolve("CGameManager");
			object obj = type?.GetProperty("localPlayerInfo", BindingFlags.Static | BindingFlags.Public)?.GetValue(null, null) ?? type?.GetField("localPlayerInfo", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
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

	private static IList Technologies(object disease)
	{
		try
		{
			return disease?.GetType().GetField("technologies", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(disease) as IList;
		}
		catch
		{
			return null;
		}
	}

	private static bool Call1Bool(object disease, string method, object arg)
	{
		try
		{
			MethodInfo[] methods = disease.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo in methods)
			{
				if (!(methodInfo.Name != method))
				{
					ParameterInfo[] parameters = methodInfo.GetParameters();
					if (parameters.Length == 1 && parameters[0].ParameterType.IsInstanceOfType(arg))
					{
						return Convert.ToBoolean(methodInfo.Invoke(disease, new object[1] { arg }));
					}
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private static int CostOf(object disease, object tech, bool evolved = false)
	{
		if (disease == null || tech == null)
		{
			return 0;
		}
		string text = (evolved ? "GetDeEvolveCost" : "GetEvolveCost");
		try
		{
			MethodInfo[] methods = disease.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo in methods)
			{
				if (!(methodInfo.Name != text) && methodInfo.GetParameters().Length == 1)
				{
					return Convert.ToInt32(methodInfo.Invoke(disease, new object[1] { tech }));
				}
			}
		}
		catch
		{
		}
		int num = 0;
		try
		{
			num = Convert.ToInt32(tech.GetType().GetField("cost", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(tech) ?? ((object)0));
		}
		catch
		{
		}
		try
		{
			MethodInfo method = disease.GetType().GetMethod("GetTechCostMod", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (method != null)
			{
				num += Convert.ToInt32(method.Invoke(disease, new object[1] { tech }));
			}
		}
		catch
		{
		}
		if (num < 0)
		{
			return 0;
		}
		return num;
	}

	private static int Dna(object disease)
	{
		try
		{
			PropertyInfo property = disease.GetType().GetProperty("evoPoints", BindingFlags.Instance | BindingFlags.Public);
			return (property != null) ? Convert.ToInt32(property.GetValue(disease, null)) : (-1);
		}
		catch
		{
			return -1;
		}
	}

	private static string TechName(object tech)
	{
		try
		{
			string text = tech.GetType().GetField("name", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(tech) as string;
			if (string.IsNullOrEmpty(text))
			{
				return "Unknown";
			}
			string text2 = AccessibilityMgr.LocaliseGameKey(text);
			return string.IsNullOrEmpty(text2) ? text : text2;
		}
		catch
		{
			return "Unknown";
		}
	}

	private static string TechDescription(object tech)
	{
		try
		{
			string text = tech.GetType().GetProperty("LocalisedDescription", BindingFlags.Instance | BindingFlags.Public)?.GetValue(tech, null) as string;
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
			string text2 = tech.GetType().GetField("description", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(tech) as string;
			if (string.IsNullOrEmpty(text2))
			{
				return null;
			}
			string text3 = AccessibilityMgr.LocaliseGameKey(text2);
			return string.IsNullOrEmpty(text3) ? text2 : text3;
		}
		catch
		{
			return null;
		}
	}

	private static string TabOf(object tech)
	{
		try
		{
			object obj = tech.GetType().GetField("gridType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(tech);
			return (obj == null) ? null : Prettify(obj.ToString());
		}
		catch
		{
			return null;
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

	private void EnsureTabs(object disease)
	{
		if (_tabs.Count > 0)
		{
			return;
		}
		IList list = Technologies(disease);
		if (list == null)
		{
			return;
		}
		foreach (object item in list)
		{
			if (item != null)
			{
				string text = TabOf(item);
				if (!string.IsNullOrEmpty(text) && !_tabs.Contains(text))
				{
					_tabs.Add(text);
				}
			}
		}
		List<string> preferred = new List<string> { "Transmission", "Symptom", "Ability" };
		foreach (string name in preferred)
		{
			// A scenario may leave one out, and the screen's tabs keep their places.
			if (!_tabs.Contains(name))
			{
				_tabs.Add(name);
			}
		}
		_tabs.Sort(delegate(string a, string b)
		{
			int num = preferred.IndexOf(a);
			int num2 = preferred.IndexOf(b);
			if (num < 0)
			{
				num = int.MaxValue;
			}
			if (num2 < 0)
			{
				num2 = int.MaxValue;
			}
			return (num == num2) ? string.Compare(a, b, StringComparison.Ordinal) : num.CompareTo(num2);
		});
	}

	protected override void BuildRows(List<ModelRow> rows)
	{
		object obj = Disease();
		if (obj == null)
		{
			return;
		}
		EnsureTabs(obj);
		string currentTab = CurrentTab;
		IList list = Technologies(obj);
		if (list == null)
		{
			return;
		}
		int num = Dna(obj);
		foreach (object item in list)
		{
			if (item == null || (currentTab != null && !string.Equals(TabOf(item), currentTab, StringComparison.Ordinal)))
			{
				continue;
			}
			bool evolved = Call1Bool(obj, "IsTechEvolved", item);
			if (evolved != _showEvolved || (!_showEvolved && !Call1Bool(obj, "IsTechAvailable", item)))
			{
				continue;
			}
			object capturedTech = item;
			int cost = CostOf(obj, item, _showEvolved);
			string text = TechName(item);
			string text2;
			if (_showEvolved)
			{
				text2 = ((cost > 0) ? (text + ", devolve for " + cost + " DNA") : text);
			}
			else
			{
				text2 = text + ", " + cost + " DNA";
				if (num >= 0 && num < cost)
				{
					text2 += ", cannot afford";
				}
			}
			rows.Add(new ModelRow
			{
				Label = text2,
				Group = currentTab,
				Tag = capturedTech,
				Detail = () => BuildDetail(capturedTech, cost, evolved),
				Commit = delegate
				{
					if (ExternalCommit != null)
					{
						ExternalCommit(capturedTech);
					}
					else
					{
						Commit(capturedTech);
					}
				}
			});
		}
	}

	private string BuildDetail(object tech, int cost, bool evolved)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(TechName(tech));
		if (!evolved)
		{
			stringBuilder.Append(", ");
			stringBuilder.Append(cost);
			stringBuilder.Append(" DNA");
		}
		else
		{
			stringBuilder.Append(", already evolved");
		}
		string value = TechDescription(tech);
		if (!string.IsNullOrEmpty(value))
		{
			stringBuilder.Append(". ");
			stringBuilder.Append(value);
		}
		AppendEffect(stringBuilder, tech, "changeToInfectiousness", "infectiousness");
		AppendEffect(stringBuilder, tech, "changeToSeverity", "severity");
		AppendEffect(stringBuilder, tech, "changeToLethality", "lethality");
		return stringBuilder.ToString();
	}

	private static void AppendEffect(StringBuilder sb, object tech, string field, string label)
	{
		try
		{
			FieldInfo field2 = tech.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (!(field2 == null))
			{
				float num = Convert.ToSingle(field2.GetValue(tech));
				if (!(Math.Abs(num) < 0.0001f))
				{
					sb.Append((num > 0f) ? ". Increases " : ". Decreases ");
					sb.Append(label);
				}
			}
		}
		catch
		{
		}
	}

	private void Commit(object tech)
	{
		object obj = Disease();
		if (obj == null)
		{
			Say("No disease in play.", interrupt: true);
			return;
		}
		string text = TechName(tech);
		bool flag = Call1Bool(obj, "IsTechEvolved", tech);
		if (!flag)
		{
			int num = CostOf(obj, tech);
			int num2 = Dna(obj);
			if (num2 >= 0 && num2 < num)
			{
				Say($"Cannot evolve {text}. It needs {num} DNA and you have {num2}.", interrupt: true);
				return;
			}
		}
		try
		{
			MethodInfo method = obj.GetType().GetMethod(flag ? "DeEvolveTech" : "EvolveTech", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (method == null)
			{
				Say("Evolution is not reachable.", interrupt: true);
				return;
			}
			method.Invoke(obj, new object[2] { tech, false });
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			Say(text + " failed.", interrupt: true);
			return;
		}
		bool flag2 = Call1Bool(obj, "IsTechEvolved", tech);
		int num3 = Dna(obj);
		string text2 = ((num3 >= 0) ? $" {num3} DNA left." : "");
		if (flag2 && !flag)
		{
			Say(text + " evolved." + text2, interrupt: true);
		}
		else if (!flag2 && flag)
		{
			Say(text + " devolved." + text2, interrupt: true);
		}
		else
		{
			Say(text + " did not change.", interrupt: true);
		}
	}

	public void CycleTab(bool forward)
	{
		if (_tabs.Count == 0)
		{
			object obj = Disease();
			if (obj != null)
			{
				EnsureTabs(obj);
			}
		}
		if (_tabs.Count == 0)
		{
			Say("No tech categories loaded yet.", interrupt: true);
			return;
		}
		_tabIndex += (forward ? 1 : (-1));
		if (_tabIndex < 0)
		{
			_tabIndex = _tabs.Count - 1;
		}
		if (_tabIndex >= _tabs.Count)
		{
			_tabIndex = 0;
		}
		Refresh();
		AnnounceView();
	}

	public bool SetTabIndex(int index)
	{
		object obj = Disease();
		if (obj != null)
		{
			EnsureTabs(obj);
		}
		if (_tabs.Count == 0)
		{
			return false;
		}
		if (index < 0 || index >= _tabs.Count)
		{
			return false;
		}
		if (_tabIndex != index)
		{
			_tabIndex = index;
			Refresh();
		}
		return true;
	}

	public void ToggleEvolvedView()
	{
		SetEvolvedView(!_showEvolved);
		AnnounceView();
	}

	public void SetEvolvedView(bool showEvolved)
	{
		if (_showEvolved != showEvolved)
		{
			_showEvolved = showEvolved;
			Refresh();
		}
	}

	private void AnnounceView()
	{
		int count = base.Count;
		if (count == 0)
		{
			Say(Title + ". Nothing here.", interrupt: true);
			return;
		}
		ModelRow current = base.Current;
		Say(string.Format("{0}. {1} option{2}. {3}", Title, count, (count == 1) ? "" : "s", (current != null) ? current.Label : ""), interrupt: true);
	}
}
