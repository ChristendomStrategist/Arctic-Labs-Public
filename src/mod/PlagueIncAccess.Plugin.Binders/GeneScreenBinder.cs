using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Accessibility;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class GeneScreenBinder : IScreenBinder
{
	private AccessibleScreen _screen;

	private MonoBehaviour _gameScreen;

	private MonoBehaviour _cgsScreen;

	private CActionMgrGuard _guard;

	private AccessibilityCore _core;

	private int _totalCategories;

	private static readonly WindowlessGeneScreen Model = new WindowlessGeneScreen();

	public string TargetTypeName => "CGSGeneSubScreen";

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_gameScreen = gameScreen;
		_cgsScreen = ResolveCgsScreen(gameScreen);
		_screen = new AccessibleScreen("Genes", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen, tabCyclesGroups: true, horizontalArrows: true);
		_screen.BackAction = GsBack.ResolveBack(gameScreen);
		try
		{
			_guard = new CActionMgrGuard();
			_guard.Detach(new string[4] { "INPUT_ACCEPT", "INPUT_GOBACK", "INPUT_CONTINUE", "INPUT_EXIT" });
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		BuildItems();
		Action action = GsContinue.ResolveContinue(_gameScreen);
		if (action != null)
		{
			_screen.AddItem(new AccessibleItem("Continue", ItemRole.Button, action)
			{
				ValueProvider = () => CountPicked() + " of " + _totalCategories + " categories chosen"
			});
		}
		core.SetActiveScreen(_screen);
		AccessibleScreen bound = _screen;
		AccessibilityHost.RunNextFrame(delegate
		{
			if (_screen != bound)
			{
				// A retry only passes through here.
				return;
			}
			try
			{
				int num = CountPicked();
				string text = num + " of " + _totalCategories + " gene " + ((_totalCategories == 1) ? "category" : "categories") + " chosen";
				core.Output("Genes screen. " + text + ". One gene from each category. Enter picks a gene, or takes a picked one out again. Tab moves by category. Continue works with some left empty.");
			}
			catch (Exception e2)
			{
				AccessibilityUtils.LogFatalError(e2);
			}
		});
	}

	public void Refresh()
	{
	}

	public void Unbind()
	{
		try
		{
			_guard?.Restore();
		}
		catch
		{
		}
		_guard = null;
		_screen = null;
		_gameScreen = null;
		_cgsScreen = null;
		_core = null;
		_totalCategories = 0;
	}

	private bool TryBuildFromData()
	{
		try
		{
			Model.Host = _cgsScreen ?? _gameScreen;
			Model.Attach(_core);
			Model.Refresh();
			if (Model.Count == 0)
			{
				return false;
			}
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (ModelRow row in Model.Rows)
			{
				ModelRow captured = row;
				if (!string.IsNullOrEmpty(captured.Group))
				{
					hashSet.Add(captured.Group);
				}
				_screen.AddItem(new AccessibleItem(captured.Label)
				{
					Group = captured.Group,
					DescriptionProvider = () => (captured.Detail == null) ? null : captured.Detail(),
					OnActivate = delegate
					{
						if (captured.Commit != null)
						{
							captured.Commit();
						}
					}
				});
			}
			_totalCategories = hashSet.Count;
			return true;
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			return false;
		}
	}

	private void BuildItems()
	{
		_screen.ClearItems();
		if (TryBuildFromData())
		{
			return;
		}
		if (_cgsScreen == null)
		{
			_screen.AddItem(new AccessibleItem("Gene screen unavailable.", ItemRole.StaticText));
			return;
		}
		if (!(_cgsScreen.GetType().GetProperty("UnlockedGenes", BindingFlags.Instance | BindingFlags.Public)?.GetValue(_cgsScreen, null) is IList { Count: not 0 } list))
		{
			_screen.AddItem(new AccessibleItem("No genes available.", ItemRole.StaticText));
			_totalCategories = 0;
			return;
		}
		IDictionary dictionary = _cgsScreen.GetType().GetProperty("SelectedGenes", BindingFlags.Instance | BindingFlags.Public)?.GetValue(_cgsScreen, null) as IDictionary;
		HashSet<object> hashSet = new HashSet<object>();
		List<(string, string, string, bool, object, object)> list2 = new List<(string, string, string, bool, object, object)>();
		foreach (object item6 in list)
		{
			if (item6 == null)
			{
				continue;
			}
			Type type = item6.GetType();
			string item = Loc(type.GetField("geneName", BindingFlags.Instance | BindingFlags.Public)?.GetValue(item6) as string) ?? "Gene";
			string item2 = Loc(type.GetField("geneDescription", BindingFlags.Instance | BindingFlags.Public)?.GetValue(item6) as string) ?? "";
			object obj = type.GetField("geneCategory", BindingFlags.Instance | BindingFlags.Public)?.GetValue(item6);
			string item3 = HumaniseCategory(obj);
			if (obj != null)
			{
				hashSet.Add(obj);
			}
			bool item4 = false;
			if (dictionary != null && obj != null)
			{
				try
				{
					if (dictionary.Contains(obj))
					{
						item4 = dictionary[obj] == item6;
					}
				}
				catch
				{
				}
			}
			list2.Add((item3, item, item2, item4, item6, obj));
		}
		_totalCategories = hashSet.Count;
		list2.Sort(delegate((string category, string name, string description, bool selected, object gene, object categoryEnum) a, (string category, string name, string description, bool selected, object gene, object categoryEnum) b)
		{
			int num = string.Compare(a.category, b.category, StringComparison.Ordinal);
			return (num == 0) ? string.Compare(a.name, b.name, StringComparison.Ordinal) : num;
		});
		IDictionary selDict = dictionary;
		foreach (var item7 in list2)
		{
			object captured = item7.Item5;
			object capturedCat = item7.Item6;
			string capturedName = item7.Item2;
			string capturedCatLabel = item7.Item1;
			AccessibleItem item5 = new AccessibleItem(item7.Item2, ItemRole.ListItem, delegate
			{
				ToggleChooseGene(captured, capturedCat, capturedName, capturedCatLabel);
			})
			{
				Group = item7.Item1 + " genes",
				Description = item7.Item3,
				IsSelectedProvider = delegate
				{
					try
					{
						if (selDict == null || capturedCat == null)
						{
							return false;
						}
						if (!selDict.Contains(capturedCat))
						{
							return false;
						}
						return selDict[capturedCat] == captured;
					}
					catch
					{
						return false;
					}
				},
				ValueProvider = delegate
				{
					try
					{
						if (selDict == null || capturedCat == null)
						{
							return (string)null;
						}
						if (!selDict.Contains(capturedCat))
						{
							return capturedCatLabel + ": not picked";
						}
						object obj4 = selDict[capturedCat];
						if (obj4 == captured)
						{
							return capturedCatLabel + ": this is your current pick";
						}
						string text = (obj4?.GetType().GetField("geneName", BindingFlags.Instance | BindingFlags.Public)?.GetValue(obj4) as string) ?? "(unknown)";
						return capturedCatLabel + " currently picks " + text;
					}
					catch
					{
						return (string)null;
					}
				}
			};
			_screen.AddItem(item5);
		}
	}

	private static string Loc(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return key;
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

	private static string HumaniseCategory(object catEnum)
	{
		if (catEnum == null)
		{
			return "Genes";
		}
		string text = catEnum.ToString();
		if (string.IsNullOrEmpty(text))
		{
			return "Genes";
		}
		if (text.StartsWith("ALLELE_"))
		{
			text = text.Substring("ALLELE_".Length);
		}
		text = text.Replace('_', ' ').ToLowerInvariant();
		if (text.Length > 0)
		{
			text = char.ToUpperInvariant(text[0]) + text.Substring(1);
		}
		return text;
	}

	private void ToggleChooseGene(object gene, object categoryEnum, string geneName, string categoryLabel)
	{
		if (_cgsScreen == null || gene == null)
		{
			_core?.Output("Gene selection unavailable.", SpeechPriority.UI, null, interrupt: true);
			return;
		}
		try
		{
			bool flag = false;
			if (_cgsScreen.GetType().GetProperty("SelectedGenes", BindingFlags.Instance | BindingFlags.Public)?.GetValue(_cgsScreen, null) is IDictionary dictionary && categoryEnum != null && dictionary.Contains(categoryEnum))
			{
				flag = dictionary[categoryEnum] == gene;
			}
			if (flag)
			{
				MethodInfo method = _cgsScreen.GetType().GetMethod("ClearGene", BindingFlags.Instance | BindingFlags.Public);
				if (method != null && categoryEnum != null)
				{
					method.Invoke(_cgsScreen, new object[1] { categoryEnum });
					_core?.Output(geneName + " deselected. " + CountPicked() + " of " + _totalCategories + " chosen.", SpeechPriority.UI, null, interrupt: true);
					PIALog.Info("GeneScreenBinder: Deselected " + geneName + " (" + categoryLabel + ")");
				}
				else
				{
					_core?.Output(geneName + " already selected. Cannot deselect.", SpeechPriority.UI, null, interrupt: true);
				}
				return;
			}
			MethodInfo method2 = _cgsScreen.GetType().GetMethod("ChooseGene", BindingFlags.Instance | BindingFlags.Public);
			if (method2 != null)
			{
				method2.Invoke(_cgsScreen, new object[1] { gene });
				_core?.Output(geneName + " selected for " + categoryLabel + ". " + CountPicked() + " of " + _totalCategories + " chosen.", SpeechPriority.UI, null, interrupt: true);
				PIALog.Info("GeneScreenBinder: Selected " + geneName + " (" + categoryLabel + ")");
			}
			else
			{
				PIALog.Warn("GeneScreenBinder: ChooseGene method not found");
				_core?.Output("Gene pick failed: method missing.", SpeechPriority.Critical, null, interrupt: true);
			}
		}
		catch (Exception ex)
		{
			AccessibilityUtils.LogFatalError(ex);
			_core?.Output("Gene pick failed: " + ex.Message, SpeechPriority.Critical, null, interrupt: true);
		}
	}

	private int CountPicked()
	{
		try
		{
			return (_cgsScreen?.GetType().GetProperty("SelectedGenes", BindingFlags.Instance | BindingFlags.Public)?.GetValue(_cgsScreen, null) is IDictionary dictionary) ? dictionary.Count : 0;
		}
		catch
		{
			return 0;
		}
	}

	private static MonoBehaviour ResolveCgsScreen(MonoBehaviour gameScreen)
	{
		return GsContinue.ResolveCgsScreen(gameScreen);
	}
}
