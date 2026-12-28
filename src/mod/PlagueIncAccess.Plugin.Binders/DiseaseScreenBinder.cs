using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class DiseaseScreenBinder : IScreenBinder
{
	private enum TechView
	{
		Available,
		Purchased
	}

	private AccessibilityCore _core;

	private MonoBehaviour _gameScreen;

	private AccessibleScreen _screen;

	private MonoBehaviour _activeTab;

	private MonoBehaviour _upgradePanel;

	private int _currentTabIndex = -1;

	private CActionMgrGuard _guard;

	private DateTime _lastCrossCycleAt = DateTime.MinValue;

	private static readonly string[] TabNames = new string[5] { "Overview", "Transmissions", "Symptoms", "Abilities", "Genetic Code" };

	private static readonly string[] CureTabNames = new string[4] { "Control", "Quarantine", "Response", "Operation" };

	private static readonly WindowlessDiseaseStatsScreen Stats = new WindowlessDiseaseStatsScreen();

	private static readonly WindowlessDiseaseScreen Model = new WindowlessDiseaseScreen();

	public string TargetTypeName => "CDiseaseScreen";

	private TechView _techView
	{
		get
		{
			return (TechView)GameplayCycle.DiseaseTechView;
		}
		set
		{
			GameplayCycle.DiseaseTechView = (int)value;
		}
	}

	/// <summary>The tab as this mode's screen names it.</summary>
	private static string TabName(int index)
	{
		if (WindowlessCountryScanner.IsCureGame() && index < CureTabNames.Length)
		{
			return CureTabNames[index];
		}
		if (index == 3 && ReflCache.ReadMember(WindowlessCountryScanner.PlayerDisease(), "diseaseType")?.ToString() == "VAMPIRE")
		{
			return "Vampires";
		}
		string key = (index == 1) ? "Transmission" : (index == 2) ? "Symptoms" : (index == 3) ? "Abilities" : null;
		return ((key == null) ? null : PopWords.Renamed(key)) ?? TabNames[index];
	}

	private string Options(int count)
	{
		if (count == 0 || _screen.GetItemAt(0).Role == ItemRole.StaticText)
		{
			return "nothing. ";
		}
		return count + ((count == 1) ? " option. " : " options. ");
	}

	private string CurrentTabName
	{
		get
		{
			if (_currentTabIndex < 0 || _currentTabIndex >= TabNames.Length)
			{
				return "Disease";
			}
			return TabName(_currentTabIndex);
		}
	}

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_gameScreen = gameScreen;
		_screen = new AccessibleScreen("Disease Evolution", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		try
		{
			_guard = new CActionMgrGuard();
			_guard.Detach(new string[8] { "INPUT_EXIT", "INPUT_GOBACK", "INPUT_LEFT", "INPUT_RIGHT", "INPUT_CONTINUE", "INPUT_ACCEPT", "SC_INPUT_EVOLVE", "SC_INPUT_DEVOLVE" });
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		_screen.BackAction = delegate
		{
			_core?.Output("Backspace disabled here. Press Ctrl+Tab to return to the world map.", SpeechPriority.UI, null, interrupt: true);
		};
		_screen.Context.Bind(276, LogicalAction.PrevLocalTab);
		_screen.Context.Bind(275, LogicalAction.NextLocalTab);
		_screen.Context.Bind(9, LogicalAction.NudgeRight);
		_screen.Context.BindShift(9, LogicalAction.NudgeLeft);
		_screen.Context.Bind(49, LogicalAction.OpenEvolutionTransmissions);
		_screen.Context.Bind(50, LogicalAction.OpenEvolutionSymptoms);
		_screen.Context.Bind(51, LogicalAction.OpenEvolutionAbilities);
		core.Input.OnAction += OnAction;
		DiscoverActiveTab();
		if (GameplayCycle.PendingDiseaseTab >= 0)
		{
			int num = ResolveTabCount();
			int num2 = ((GameplayCycle.PendingDiseaseTab >= num) ? (num - 1) : GameplayCycle.PendingDiseaseTab);
			GameplayCycle.PendingDiseaseTab = -1;
			if (num2 >= 0 && num2 != _currentTabIndex)
			{
				SwitchTab(num2);
				DiscoverActiveTab();
			}
		}
		BuildTechItems();
		core.SetActiveScreen(_screen);
		core.Output("Disease evolution, " + CurrentTabName + ". " + DnaSummary() + " Left and Right change tabs, Up and Down read, Enter evolves, Tab shows what you already have. Ctrl+Tab returns to the map.");
		AccessibilityHost.RunNextFrame(delegate
		{
			try
			{
				if (_screen != null && !(_gameScreen == null))
				{
					int itemCount = _screen.ItemCount;
					DiscoverActiveTab();
					BuildTechItems();
					int itemCount2 = _screen.ItemCount;
					if (itemCount2 > itemCount)
					{
						_core?.Output(CurrentTabName + ". " + Options(itemCount2) + DnaSummary(), SpeechPriority.UI, null, interrupt: true);
					}
				}
			}
			catch (Exception e2)
			{
				AccessibilityUtils.LogFatalError(e2);
			}
		});
	}

	public void Refresh()
	{
		DiscoverActiveTab();
		BuildTechItems();
	}

	public void Unbind()
	{
		try
		{
			_guard?.Restore();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		_guard = null;
		if (_core != null)
		{
			_core.Input.OnAction -= OnAction;
		}
		_core = null;
		_gameScreen = null;
		_screen = null;
		_activeTab = null;
		_upgradePanel = null;
		_currentTabIndex = -1;
	}

	private void OnAction(LogicalAction action)
	{
		if (_core == null)
		{
			return;
		}
		try
		{
			switch (action)
			{
			case LogicalAction.OpenEvolutionTransmissions:
				CycleTabLocal(1 - _currentTabIndex);
				break;
			case LogicalAction.OpenEvolutionSymptoms:
				CycleTabLocal(2 - _currentTabIndex);
				break;
			case LogicalAction.OpenEvolutionAbilities:
				CycleTabLocal(3 - _currentTabIndex);
				break;
			case LogicalAction.NextLocalTab:
				CycleTabLocal(1);
				break;
			case LogicalAction.PrevLocalTab:
				CycleTabLocal(-1);
				break;
			case LogicalAction.NudgeRight:
				ToggleTechView();
				break;
			case LogicalAction.NudgeLeft:
				ToggleTechView();
				break;
			case LogicalAction.NextScreenTab:
				CycleTab(1);
				break;
			case LogicalAction.PrevScreenTab:
				CycleTab(-1);
				break;
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private void ToggleTechView()
	{
		if (_currentTabIndex == 0)
		{
			_core?.Output(CurrentTabName + " has statistics only. Left and Right arrows change tabs.", SpeechPriority.UI, null, interrupt: true);
			return;
		}
		_techView = ((_techView == TechView.Available) ? TechView.Purchased : TechView.Available);
		BuildTechItems();
		string text = ((_techView == TechView.Available) ? Loc.T("tech.available") : Loc.T("tech.purchased"));
		string text2 = text + " " + CurrentTabName + ". " + _screen.ItemCount + ((_screen.ItemCount == 1) ? " item" : " items");
		if (_screen.ItemCount == 0)
		{
			text2 = text2 + ". " + ((_techView == TechView.Purchased) ? Loc.T("tech.none_evolved_back_avail") : Loc.T("tech.none_available_see_purch"));
		}
		_core?.Output(text2, SpeechPriority.UI, null, interrupt: true);
	}

	private void CycleTabLocal(int delta)
	{
		if (_currentTabIndex < 0)
		{
			DiscoverActiveTab();
		}
		int num = ResolveTabCount();
		int num2 = _currentTabIndex + delta;
		if (num2 < 0 || num2 >= num || num2 == _currentTabIndex)
		{
			return;
		}
		SwitchTab(num2);
		_currentTabIndex = num2;
		string currentTabName = CurrentTabName;
		_core?.Output(currentTabName + ".", SpeechPriority.UI, null, interrupt: true);
		AccessibilityHost.RunNextFrame(delegate
		{
			try
			{
				DiscoverActiveTab();
				BuildTechItems();
				string text = ((_techView == TechView.Purchased) ? Loc.T("tech.purchased") : Loc.T("tech.available"));
				if (_screen.ItemCount > 0)
				{
					_core?.Output(((_currentTabIndex == 0) ? "Statistics, up and down to read them. " : (text + ", ")) + ((_currentTabIndex == 0) ? "" : Options(_screen.ItemCount)) + DnaSummary());
				}
				else if (_techView == TechView.Purchased)
				{
					_core?.Output(Loc.T("tech.purchased_none_evolved"));
				}
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		});
	}

	private void CycleTab(int delta)
	{
		try
		{
			PIALog.Info("CycleTab dispatched delta=" + delta + " from tab " + _currentTabIndex);
			GameplayCycle.PendingHudView = GameplayCycle.HudView.Countries;
			if (!GameplayCycle.CloseDiseaseScreen(_gameScreen))
			{
				if (_currentTabIndex < 0)
				{
					DiscoverActiveTab();
				}
				int num = ResolveTabCount();
				int num2 = _currentTabIndex + delta;
				if (num2 >= num)
				{
					num2 = 0;
				}
				else if (num2 < 0)
				{
					num2 = num - 1;
				}
				SwitchTab(num2);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			_core?.Output("Tab cycle failed. Try again.", SpeechPriority.UI, null, interrupt: true);
		}
	}

	private int ResolveTabCount()
	{
		try
		{
			if (_gameScreen.GetType().GetField("diseaseToggles", BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen) is Array { Length: var length } && length > 0)
			{
				return length;
			}
		}
		catch
		{
		}
		return TabNames.Length;
	}

	private void DiscoverActiveTab()
	{
		try
		{
			if (_gameScreen.GetType().GetField("diseaseToggles", BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen) is Array array)
			{
				bool flag = false;
				for (int i = 0; i < array.Length; i++)
				{
					object value = array.GetValue(i);
					if (value == null)
					{
						continue;
					}
					PropertyInfo property = value.GetType().GetProperty("value");
					if (!(property == null))
					{
						object value2 = property.GetValue(value, null);
						int num;
						if (value2 is bool)
						{
							flag = (bool)value2;
							num = 1;
						}
						else
						{
							num = 0;
						}
						if (((uint)num & (flag ? 1u : 0u)) != 0)
						{
							_currentTabIndex = i;
							break;
						}
					}
				}
			}
		}
		catch
		{
		}
		if (_gameScreen == null)
		{
			return;
		}
		try
		{
			_activeTab = FindFirstActiveOfType(_gameScreen.transform, "CTechTreeSubScreen");
		}
		catch
		{
			_activeTab = null;
		}
		try
		{
			ref MonoBehaviour upgradePanel = ref _upgradePanel;
			object obj3 = (_gameScreen.GetType().GetField("diseaseUpgradeScreen", BindingFlags.Instance | BindingFlags.Public) ?? _gameScreen.GetType().GetField("diseaseUpgradeDefault", BindingFlags.Instance | BindingFlags.Public))?.GetValue(_gameScreen);
			upgradePanel = (MonoBehaviour)((obj3 is MonoBehaviour) ? obj3 : null);
		}
		catch
		{
		}
	}

	private void SwitchTab(int idx)
	{
		try
		{
			if (_gameScreen.GetType().GetField("diseaseToggles", BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen) is Array array && idx >= 0 && idx < array.Length)
			{
				object value = array.GetValue(idx);
				Component component = (Component)((value is Component) ? value : null);
				if (!(component == null))
				{
					NguiClick.Click(component);
				}
			}
		}
		catch
		{
		}
	}

	private bool TryBuildTechItemsFromData()
	{
		try
		{
			bool purchased = _techView == TechView.Purchased;
			Model.SetEvolvedView(purchased);
			if (!Model.SetTabIndex(_currentTabIndex - 1))
			{
				return false;
			}
			Model.ExternalCommit = delegate(object tech)
			{
				object obj = FindHexForTech(tech);
				if (obj == null)
				{
					_core?.Output("That upgrade is not available on this tab right now.", SpeechPriority.UI, null, interrupt: true);
				}
				else if (purchased)
				{
					DevolveTech(tech, obj);
				}
				else
				{
					SelectTech(tech, obj);
				}
			};
			Model.Attach(_core);
			Model.Refresh();
			if (Model.Count == 0)
			{
				_screen.AddItem(new AccessibleItem(CurrentTabName + ", " + ((_techView == TechView.Purchased) ? "evolved" : "available") + ". Nothing here. Tab switches between available and evolved.", ItemRole.StaticText));
				return true;
			}
			foreach (ModelRow row in Model.Rows)
			{
				ModelRow captured = row;
				_screen.AddItem(new AccessibleItem(captured.Label)
				{
					DescriptionProvider = () => (captured.Detail != null) ? captured.Detail() : null,
					OnActivate = delegate
					{
						if (captured.Commit != null)
						{
							captured.Commit();
						}
					},
					OnFocus = delegate
					{
						PreviewTech(captured.Tag);
					}
				});
			}
			return true;
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			return false;
		}
	}

	private object FindHexForTech(object tech)
	{
		try
		{
			if (_activeTab == null || tech == null)
			{
				return null;
			}
			if (!(_activeTab.GetType().GetField("hexes", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_activeTab) is IDictionary dictionary))
			{
				return null;
			}
			foreach (object value in dictionary.Values)
			{
				if (value != null && value.GetType().GetField("technology", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(value) == tech)
				{
					return value;
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		return null;
	}

	private void BuildTechItems()
	{
		_screen.ClearItems();
		if (_currentTabIndex == 0)
		{
			Stats.Refresh();
			foreach (ModelRow row in Stats.Rows)
			{
				Func<string> detail = row.Detail;
				_screen.AddItem(new AccessibleItem(row.Label, ItemRole.StaticText)
				{
					DescriptionProvider = () => detail?.Invoke()
				});
			}
		}
		else
		{
			if (_activeTab == null || TryBuildTechItemsFromData())
			{
				return;
			}
			PIALog.Warn("Disease: data-driven tech list unavailable, using legacy hex walk.");
			try
			{
				if (!(_activeTab.GetType().GetField("hexes", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_activeTab) is IDictionary dictionary))
				{
					return;
				}
				List<(object, object)> list = new List<(object, object)>();
				object obj = ResolveTabDisease() ?? GetPlayerDisease();
				int num = 0;
				MethodInfo methodInfo = null;
				MethodInfo methodInfo2 = null;
				if (obj != null)
				{
					Type type = FindGameType("Technology");
					if (type != null)
					{
						MethodInfo[] methods = obj.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public);
						foreach (MethodInfo methodInfo3 in methods)
						{
							ParameterInfo[] parameters = methodInfo3.GetParameters();
							if (parameters.Length == 1 && !(parameters[0].ParameterType != type))
							{
								if (methodInfo3.Name == "IsTechEvolved" && methodInfo == null)
								{
									methodInfo = methodInfo3;
								}
								else if (methodInfo3.Name == "CanEvolve" && methodInfo2 == null)
								{
									methodInfo2 = methodInfo3;
								}
							}
						}
					}
				}
				ForceRefreshActiveTab();
				foreach (object value in dictionary.Values)
				{
					if (value == null)
					{
						continue;
					}
					object obj2 = value.GetType().GetField("technology", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(value);
					if (obj2 == null)
					{
						continue;
					}
					bool boolField = GetBoolField(value, "visible");
					bool flag = false;
					bool flag2 = false;
					if (obj != null)
					{
						if (methodInfo != null)
						{
							try
							{
								flag = (bool)methodInfo.Invoke(obj, new object[1] { obj2 });
							}
							catch
							{
							}
						}
						if (methodInfo2 != null)
						{
							try
							{
								flag2 = (bool)methodInfo2.Invoke(obj, new object[1] { obj2 });
							}
							catch
							{
							}
						}
					}
					if (!boolField && !flag && !flag2)
					{
						num++;
					}
					else if (!(_techView == TechView.Available && flag) && (_techView != TechView.Purchased || flag))
					{
						list.Add((obj2, value));
					}
				}
				try
				{
					int num2 = -1;
					if (obj != null && obj.GetType().GetField("techEvolved", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) is ICollection collection)
					{
						num2 = collection.Count;
					}
					PIALog.Info("BuildTechItems tab=" + CurrentTabName + " view=" + _techView.ToString() + " diseaseHash=" + (obj?.GetHashCode() ?? 0) + " techEvolvedCount=" + num2 + " hexes=" + dictionary.Count + " droppedStale=" + num + " kept=" + list.Count);
				}
				catch
				{
				}
				list.Sort(delegate((object tech, object hex) a, (object tech, object hex) b)
				{
					int intField = GetIntField(a.tech, "level");
					int intField2 = GetIntField(b.tech, "level");
					return (intField != intField2) ? (intField - intField2) : (GetIntField(a.tech, "gridPosition") - GetIntField(b.tech, "gridPosition"));
				});
				MethodInfo methodInfo4 = null;
				int num3 = 0;
				if (obj != null)
				{
					Type type2 = FindGameType("Technology");
					if (type2 != null)
					{
						MethodInfo[] methods = obj.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public);
						foreach (MethodInfo methodInfo5 in methods)
						{
							if (!(methodInfo5.Name != "GetEvolveCost"))
							{
								ParameterInfo[] parameters2 = methodInfo5.GetParameters();
								if (parameters2.Length == 1 && parameters2[0].ParameterType == type2)
								{
									methodInfo4 = methodInfo5;
									break;
								}
							}
						}
					}
					try
					{
						PropertyInfo property = obj.GetType().GetProperty("evoPoints", BindingFlags.Instance | BindingFlags.Public);
						if (property != null)
						{
							num3 = Convert.ToInt32(property.GetValue(obj, null));
						}
					}
					catch
					{
					}
				}
				foreach (var item3 in list)
				{
					object item = item3.Item1;
					object item2 = item3.Item2;
					int num4 = -1;
					if (methodInfo4 != null)
					{
						try
						{
							num4 = (int)methodInfo4.Invoke(obj, new object[1] { item });
						}
						catch
						{
						}
					}
					if (num4 < 0)
					{
						num4 = GetIntField(item, "cost");
					}
					bool canAfford = num3 >= num4;
					AccessibleItem accessibleItem = BuildTechItem(item, item2, num4, canAfford);
					if (accessibleItem != null)
					{
						_screen.AddItem(accessibleItem);
					}
				}
			}
			catch (Exception ex)
			{
				_core?.Output("Could not list techs: " + ex.Message, SpeechPriority.Critical, null, interrupt: true);
			}
		}
	}

	private AccessibleItem BuildTechItem(object tech, object hex, int cost, bool canAfford)
	{
		if (tech == null)
		{
			return null;
		}
		string text = GetStringField(tech, "name") ?? "Tech";
		string text2 = TryLocalise(text) ?? text;
		string text3 = GetStringField(tech, "description") ?? "";
		string description = TryLocalise(text3) ?? text3;
		bool boolField = GetBoolField(tech, "padlocked");
		bool boolField2 = GetBoolField(tech, "eventLocked");
		bool isPurchasedView = _techView == TechView.Purchased;
		object capturedTech = tech;
		object capturedHex = hex;
		string text4;
		if (!isPurchasedView)
		{
			text4 = (boolField ? ", locked" : (boolField2 ? ", locked by event" : (canAfford ? "" : ", cannot afford")));
		}
		else
		{
			int num = TryGetDevolveCost(capturedTech);
			text4 = ((num == int.MinValue) ? Loc.T("tech.evolved_cannot_devolve") : ((num < 0) ? Loc.T("tech.evolved_refunds", -num) : ((num <= 0) ? Loc.T("tech.evolved_enter_devolve") : Loc.T("tech.evolved_costs", num))));
		}
		string text5 = "";
		if (!isPurchasedView && !boolField && !boolField2)
		{
			text5 = TryFormatDeltas(tech);
		}
		AccessibleItem accessibleItem = new AccessibleItem((cost > 0 && !isPurchasedView) ? $"{text2}, {cost} DNA{text4}{text5}" : (text2 + text4 + text5))
		{
			IsDisabled = (boolField || boolField2),
			Description = description,
			OnActivate = delegate
			{
				if (isPurchasedView)
				{
					DevolveTech(capturedTech, capturedHex);
				}
				else
				{
					int num2 = ReadCurrentDna();
					if (cost > 0 && num2 >= 0 && num2 < cost)
					{
						_core?.Output($"Cannot afford. {cost} DNA needed, you have {num2}.", SpeechPriority.UI, null, interrupt: true);
					}
					else
					{
						SelectTech(capturedTech, capturedHex);
					}
				}
			},
			OnFocus = delegate
			{
				PreviewTech(capturedTech);
			}
		};
		if (boolField || boolField2)
		{
			string text6 = TryFormatPrereqs(tech);
			string text7 = (boolField ? "Locked." : "Locked by event.");
			accessibleItem.Description = text7 + (string.IsNullOrEmpty(text6) ? "" : (" " + text6)) + (string.IsNullOrEmpty(accessibleItem.Description) ? "" : (" " + accessibleItem.Description));
		}
		return accessibleItem;
	}

	private static string TryFormatPrereqs(object tech)
	{
		if (tech == null)
		{
			return "";
		}
		try
		{
			FieldInfo field = tech.GetType().GetField("requiredTechAND", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			FieldInfo field2 = tech.GetType().GetField("requiredTechOR", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			string[] ids = field?.GetValue(tech) as string[];
			string[] ids2 = field2?.GetValue(tech) as string[];
			string value = JoinPrereqs(ids, " and ");
			string value2 = JoinPrereqs(ids2, " or ");
			if (string.IsNullOrEmpty(value) && string.IsNullOrEmpty(value2))
			{
				return "";
			}
			StringBuilder stringBuilder = new StringBuilder("Requires: ");
			if (!string.IsNullOrEmpty(value))
			{
				stringBuilder.Append(value);
			}
			if (!string.IsNullOrEmpty(value) && !string.IsNullOrEmpty(value2))
			{
				stringBuilder.Append(", or ");
			}
			if (!string.IsNullOrEmpty(value2))
			{
				stringBuilder.Append(value2);
			}
			stringBuilder.Append('.');
			return stringBuilder.ToString();
		}
		catch
		{
			return "";
		}
	}

	private static string JoinPrereqs(string[] ids, string joiner)
	{
		if (ids == null || ids.Length == 0)
		{
			return "";
		}
		List<string> list = new List<string>();
		foreach (string text in ids)
		{
			if (!string.IsNullOrEmpty(text))
			{
				string text2 = text.Replace('_', ' ');
				if (text2.Length > 0)
				{
					text2 = char.ToUpperInvariant(text2[0]) + text2.Substring(1);
				}
				list.Add(text2);
			}
		}
		if (list.Count == 0)
		{
			return "";
		}
		return string.Join(joiner, list.ToArray());
	}

	private static string TryLocalise(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return null;
		}
		if (!key.Contains("_"))
		{
			return key;
		}
		try
		{
			Type type = FindGameType("CLocalisationManager");
			if (type == null)
			{
				return null;
			}
			MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public);
			foreach (MethodInfo methodInfo in methods)
			{
				if (methodInfo.Name != "GetText")
				{
					continue;
				}
				ParameterInfo[] parameters = methodInfo.GetParameters();
				if (parameters.Length != 0 && !(parameters[0].ParameterType != typeof(string)))
				{
					object[] array = new object[parameters.Length];
					array[0] = key;
					for (int j = 1; j < parameters.Length; j++)
					{
						array[j] = (parameters[j].ParameterType.IsValueType ? Activator.CreateInstance(parameters[j].ParameterType) : null);
					}
					string text = methodInfo.Invoke(null, array) as string;
					if (!string.IsNullOrEmpty(text) && text != key)
					{
						return text;
					}
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static Type FindGameType(string name)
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

	private static string TryFormatDeltas(object tech)
	{
		if (tech == null)
		{
			return "";
		}
		try
		{
			Type type = FindGameType("World");
			object obj = type?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			if (!(type?.GetField("diseases", BindingFlags.Instance | BindingFlags.Public)?.GetValue(obj) is IList { Count: not 0 } list))
			{
				return "";
			}
			object obj2 = list[0];
			if (obj2 == null)
			{
				return "";
			}
			Type type2 = FindGameType("Technology");
			if (type2 == null)
			{
				return "";
			}
			MethodInfo methodInfo = null;
			MethodInfo[] methods = obj2.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public);
			foreach (MethodInfo methodInfo2 in methods)
			{
				if (!(methodInfo2.Name != "GetInfSevLethChange"))
				{
					ParameterInfo[] parameters = methodInfo2.GetParameters();
					if (parameters.Length == 2 && !(parameters[0].ParameterType != type2) && !(parameters[1].ParameterType != typeof(bool)))
					{
						methodInfo = methodInfo2;
						break;
					}
				}
			}
			if (methodInfo == null)
			{
				return "";
			}
			if (!(methodInfo.Invoke(obj2, new object[2] { tech, true }) is float[] array) || array.Length < 3)
			{
				return "";
			}
			bool any = false;
			StringBuilder stringBuilder = new StringBuilder();
			AppendDelta(stringBuilder, "infectivity", array[0], ref any);
			AppendDelta(stringBuilder, "severity", array[1], ref any);
			AppendDelta(stringBuilder, "lethality", array[2], ref any);
			return any ? (", " + stringBuilder.ToString()) : "";
		}
		catch
		{
			return "";
		}
	}

	private static void AppendDelta(StringBuilder sb, string label, float delta, ref bool any)
	{
		if (!(Math.Abs(delta) < 0.05f))
		{
			if (any)
			{
				sb.Append(", ");
			}
			string value = ((delta >= 0f) ? "plus " : "minus ");
			sb.Append(label).Append(' ').Append(value)
				.Append(Math.Abs(delta).ToString("0.#"));
			any = true;
		}
	}

	private void DevolveTech(object tech, object hex)
	{
		try
		{
			if (_activeTab != null)
			{
				MethodInfo method = _activeTab.GetType().GetMethod("TechSelected", BindingFlags.Instance | BindingFlags.Public);
				if (method != null)
				{
					method.Invoke(_activeTab, new object[2] { tech, hex });
				}
			}
			if (_upgradePanel == null)
			{
				_core?.Output("Cannot devolve: upgrade panel unavailable.", SpeechPriority.Critical, null, interrupt: true);
				return;
			}
			MethodInfo method2 = _upgradePanel.GetType().GetMethod("OnClickDeEvolve", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (method2 == null)
			{
				_core?.Output("Cannot devolve: method not found.", SpeechPriority.Critical, null, interrupt: true);
				return;
			}
			bool wasEvolved = IsTechEvolved(tech);
			int dnaBefore = ReadCurrentDna();
			string text = GetStringField(tech, "name") ?? "tech";
			string text2 = TryLocalise(text) ?? text;
			method2.Invoke(_upgradePanel, new object[1] { _gameScreen.gameObject });
			if (DevolveConfirmOpen())
			{
				PIALog.Info("DevolveTech: confirmation raised for " + text2 + "; deferring the verdict.");
				AwaitDevolveOutcome(tech, text2, wasEvolved, dnaBefore, 0);
			}
			else
			{
				AnnounceDevolveOutcome(tech, text2, wasEvolved, dnaBefore);
				BuildTechItems();
			}
		}
		catch (Exception ex)
		{
			AccessibilityUtils.LogFatalError(ex);
			_core?.Output("Devolve failed: " + ex.Message, SpeechPriority.Critical, null, interrupt: true);
		}
	}

	private void AwaitEvolveOutcome(object tech, string techName, int dnaBefore, int attempt)
	{
		if (attempt > 40)
		{
			string text = TryLocalise(techName) ?? techName;
			_core?.Output(text + " was not evolved. The host did not confirm it.", SpeechPriority.Critical, null, interrupt: true);
			return;
		}
		AccessibilityMgr.RunAfterDelay(0.25f, delegate
		{
			try
			{
				if (_screen != null && !(_gameScreen == null))
				{
					string arg = TryLocalise(techName) ?? techName;
					if (!IsTechEvolved(tech))
					{
						AwaitEvolveOutcome(tech, techName, dnaBefore, attempt + 1);
					}
					else
					{
						int num = ReadCurrentDna();
						string arg2 = ((dnaBefore >= 0 && num >= 0 && dnaBefore > num) ? $", {dnaBefore - num} DNA spent" : "");
						_core?.Output($"Evolved {arg}{arg2}. {num} DNA left.", SpeechPriority.Critical, null, interrupt: true);
						BuildTechItems();
					}
				}
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		});
	}

	private void AwaitDevolveOutcome(object tech, string label, bool wasEvolved, int dnaBefore, int attempt)
	{
		if (attempt > 240)
		{
			PIALog.Warn("DevolveTech: confirmation for " + label + " never closed; giving up on the verdict.");
			return;
		}
		AccessibilityMgr.RunAfterDelay(0.25f, delegate
		{
			try
			{
				if (_screen != null && !(_gameScreen == null))
				{
					if (DevolveConfirmOpen())
					{
						AwaitDevolveOutcome(tech, label, wasEvolved, dnaBefore, attempt + 1);
					}
					else
					{
						AnnounceDevolveOutcome(tech, label, wasEvolved, dnaBefore);
						BuildTechItems();
					}
				}
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		});
	}

	private void AnnounceDevolveOutcome(object tech, string label, bool wasEvolved, int dnaBefore)
	{
		bool flag = IsTechEvolved(tech);
		int num = ReadCurrentDna();
		if (wasEvolved && !flag)
		{
			string arg = ((dnaBefore < 0 || num < 0 || num == dnaBefore) ? "" : ((num > dnaBefore) ? $", {num - dnaBefore} DNA refunded" : $", {dnaBefore - num} DNA spent"));
			_core?.Output($"Devolved {label}{arg}. {num} DNA left.", SpeechPriority.Critical, null, interrupt: true);
		}
		else if (!wasEvolved)
		{
			_core?.Output(label + " was not evolved, so there is nothing to devolve.", SpeechPriority.UI, null, interrupt: true);
		}
		else
		{
			_core?.Output(label + " is still evolved.", SpeechPriority.UI, null, interrupt: true);
		}
	}

	private bool DevolveConfirmOpen()
	{
		try
		{
			object obj = ReflCache.ReadMember(_upgradePanel, "mpConfirm");
			Component component = (Component)((obj is Component) ? obj : null);
			if (component != null)
			{
				return component.gameObject.activeInHierarchy;
			}
		}
		catch
		{
		}
		try
		{
			object obj3 = FindGameType("CUIManager")?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			if (obj3 == null)
			{
				return false;
			}
			string[] array = new string[2] { "redSmallConfirmOverlay", "redSmallConfirmOverlayCure" };
			foreach (string name in array)
			{
				object obj4 = ReflCache.ReadMember(obj3, name);
				Component component2 = (Component)((obj4 is Component) ? obj4 : null);
				if (component2 != null && component2.gameObject.activeInHierarchy)
				{
					return true;
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private static object LivePlayerDisease()
	{
		try
		{
			Type type = TypeCache.Resolve("CGameManager");
			object obj = type?.GetProperty("localPlayerInfo", BindingFlags.Static | BindingFlags.Public)?.GetValue(null, null) ?? type?.GetField("localPlayerInfo", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			if (obj == null)
			{
				return null;
			}
			return obj.GetType().GetField("disease", BindingFlags.Instance | BindingFlags.Public)?.GetValue(obj) ?? obj.GetType().GetProperty("disease", BindingFlags.Instance | BindingFlags.Public)?.GetValue(obj, null);
		}
		catch
		{
			return null;
		}
	}

	private static int ReadCurrentDna()
	{
		try
		{
			object obj = LivePlayerDisease();
			if (obj == null)
			{
				return -1;
			}
			PropertyInfo property = obj.GetType().GetProperty("evoPoints", BindingFlags.Instance | BindingFlags.Public);
			return (property != null) ? Convert.ToInt32(property.GetValue(obj, null)) : (-1);
		}
		catch
		{
			return -1;
		}
	}

	private static int TryGetEvolveCost(object tech)
	{
		if (tech == null)
		{
			return -1;
		}
		try
		{
			object obj = LivePlayerDisease();
			if (obj != null)
			{
				MethodInfo[] methods = obj.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				foreach (MethodInfo methodInfo in methods)
				{
					if (!(methodInfo.Name != "GetEvolveCost"))
					{
						ParameterInfo[] parameters = methodInfo.GetParameters();
						if (parameters.Length == 1 && parameters[0].ParameterType.IsInstanceOfType(tech))
						{
							return Convert.ToInt32(methodInfo.Invoke(obj, new object[1] { tech }));
						}
					}
				}
			}
			return GetIntField(tech, "cost");
		}
		catch
		{
			return -1;
		}
	}

	private static bool CannotAfford(object tech)
	{
		int num = TryGetEvolveCost(tech);
		int num2 = ReadCurrentDna();
		if (num > 0 && num2 >= 0)
		{
			return num2 < num;
		}
		return false;
	}

	private static bool IsTechEvolved(object tech)
	{
		try
		{
			object obj = LivePlayerDisease();
			if (obj == null || tech == null)
			{
				return false;
			}
			MethodInfo methodInfo = null;
			MethodInfo methodInfo2 = null;
			MethodInfo[] methods = obj.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo3 in methods)
			{
				if (methodInfo3.Name != "IsTechEvolved" && methodInfo3.Name != "IsEvolved")
				{
					continue;
				}
				ParameterInfo[] parameters = methodInfo3.GetParameters();
				if (parameters.Length == 1)
				{
					if (parameters[0].ParameterType.IsInstanceOfType(tech))
					{
						methodInfo = methodInfo3;
						break;
					}
					if (methodInfo2 == null && parameters[0].ParameterType == typeof(string))
					{
						methodInfo2 = methodInfo3;
					}
				}
			}
			if (methodInfo != null)
			{
				return Convert.ToBoolean(methodInfo.Invoke(obj, new object[1] { tech }));
			}
			if (methodInfo2 != null)
			{
				string stringField = GetStringField(tech, "id");
				if (!string.IsNullOrEmpty(stringField))
				{
					return Convert.ToBoolean(methodInfo2.Invoke(obj, new object[1] { stringField }));
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private void SelectTech(object tech, object hex)
	{
		try
		{
			if (CannotAfford(tech))
			{
				_core?.Output("Not enough DNA.", SpeechPriority.UI, null, interrupt: true);
				return;
			}
			if (_activeTab != null)
			{
				MethodInfo method = _activeTab.GetType().GetMethod("TechSelected", BindingFlags.Instance | BindingFlags.Public);
				if (method != null)
				{
					method.Invoke(_activeTab, new object[2] { tech, hex });
				}
			}
			if (_upgradePanel != null)
			{
				MethodInfo method2 = _upgradePanel.GetType().GetMethod("OnClickEvolve", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (method2 != null)
				{
					bool flag = IsTechEvolved(tech);
					int num = ReadCurrentDna();
					method2.Invoke(_upgradePanel, new object[1] { _gameScreen.gameObject });
					bool flag2 = IsTechEvolved(tech);
					int num2 = ReadCurrentDna();
					string text = GetStringField(tech, "name") ?? "tech";
					if (flag2 && !flag)
					{
						string arg = ((num >= 0 && num2 >= 0 && num > num2) ? $", {num - num2} DNA spent" : "");
						_core?.Output($"Evolved {text}{arg}. {num2} DNA left.", SpeechPriority.Critical, null, interrupt: true);
					}
					else if (flag2 && flag)
					{
						_core?.Output(text + " was already evolved.", SpeechPriority.UI, null, interrupt: true);
					}
					else if (CannotAfford(tech))
					{
						_core?.Output("Not enough DNA.", SpeechPriority.UI, null, interrupt: true);
					}
					else if (MpInfo.IsMultiplayer)
					{
						AwaitEvolveOutcome(tech, text, num, 0);
					}
					else
					{
						_core?.Output(text + " was not evolved. The game refused it. " + ((num2 >= 0) ? $"You have {num2} DNA." : ""), SpeechPriority.Critical, null, interrupt: true);
					}
					BuildTechItems();
					return;
				}
			}
			_core?.Output("Could not evolve: upgrade panel unavailable", SpeechPriority.Critical, null, interrupt: true);
		}
		catch (Exception ex)
		{
			_core?.Output("Evolve failed: " + ex.Message, SpeechPriority.Critical, null, interrupt: true);
		}
	}

	private void PreviewTech(object tech)
	{
		try
		{
			MethodInfo method = _gameScreen.GetType().GetMethod("PreviewTech", BindingFlags.Instance | BindingFlags.Public);
			if (method != null)
			{
				method.Invoke(_gameScreen, new object[1] { tech });
			}
		}
		catch
		{
		}
	}

	private string DnaSummary()
	{
		try
		{
			object playerDisease = GetPlayerDisease();
			PropertyInfo propertyInfo = playerDisease?.GetType().GetProperty("evoPoints", BindingFlags.Instance | BindingFlags.Public);
			if (propertyInfo != null)
			{
				return Convert.ToInt32(propertyInfo.GetValue(playerDisease, null)) + " DNA available.";
			}
		}
		catch
		{
		}
		try
		{
			object obj2 = _gameScreen.GetType().GetField("dnaPoints", BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen);
			Component component = (Component)((obj2 is Component) ? obj2 : null);
			if (component == null)
			{
				return "";
			}
			string text = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
			if (string.IsNullOrEmpty(text))
			{
				return "";
			}
			return text + " DNA available.";
		}
		catch
		{
			return "";
		}
	}

	private void ForceRefreshActiveTab()
	{
		try
		{
			if (!(_activeTab == null))
			{
				_activeTab.GetType().GetMethod("Refresh", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null)?.Invoke(_activeTab, null);
			}
		}
		catch (Exception ex)
		{
			PIALog.Info("ForceRefreshActiveTab failed: " + ex.Message);
		}
	}

	private object ResolveTabDisease()
	{
		try
		{
			if (_activeTab == null)
			{
				return null;
			}
			object obj = _activeTab.GetType().GetField("diseaseScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_activeTab);
			MonoBehaviour monoBehaviour = (MonoBehaviour)((obj is MonoBehaviour) ? obj : null);
			if (monoBehaviour == null)
			{
				return null;
			}
			Type type = monoBehaviour.GetType();
			while (type != null && type != typeof(MonoBehaviour))
			{
				FieldInfo field = type.GetField("disease", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (!(field == null))
				{
					object value = field.GetValue(monoBehaviour);
					if (value != null)
					{
						return value;
					}
				}
				type = type.BaseType;
			}
		}
		catch
		{
		}
		return null;
	}

	private object GetPlayerDisease()
	{
		try
		{
			if (_gameScreen != null)
			{
				Type type = _gameScreen.GetType();
				while (type != null && type != typeof(MonoBehaviour))
				{
					FieldInfo field = type.GetField("disease", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
					if (!(field == null))
					{
						object value = field.GetValue(_gameScreen);
						if (value != null)
						{
							return value;
						}
					}
					type = type.BaseType;
				}
			}
		}
		catch
		{
		}
		try
		{
			Type type2 = FindGameType("CInterfaceManager");
			object obj2 = null;
			FieldInfo fieldInfo = type2?.GetField("instance", BindingFlags.Static | BindingFlags.Public);
			if (fieldInfo != null)
			{
				obj2 = fieldInfo.GetValue(null);
			}
			if (obj2 == null)
			{
				PropertyInfo propertyInfo = type2?.GetProperty("instance", BindingFlags.Static | BindingFlags.Public);
				if (propertyInfo != null)
				{
					obj2 = propertyInfo.GetValue(null, null);
				}
			}
			if (obj2 != null)
			{
				object obj3 = obj2.GetType().GetProperty("localPlayerDisease", BindingFlags.Instance | BindingFlags.Public)?.GetValue(obj2, null);
				if (obj3 == null)
				{
					obj3 = obj2.GetType().GetField("localPlayerDisease", BindingFlags.Instance | BindingFlags.Public)?.GetValue(obj2);
				}
				if (obj3 != null)
				{
					return obj3;
				}
			}
		}
		catch
		{
		}
		try
		{
			Type type3 = FindGameType("World");
			object obj5 = type3?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			if (type3?.GetField("diseases", BindingFlags.Instance | BindingFlags.Public)?.GetValue(obj5) is IList { Count: >0 } list)
			{
				return list[0];
			}
		}
		catch
		{
		}
		return null;
	}

	private static int GetIntField(object obj, string name)
	{
		if (obj == null)
		{
			return 0;
		}
		try
		{
			FieldInfo field = obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (field == null)
			{
				return 0;
			}
			return Convert.ToInt32(field.GetValue(obj));
		}
		catch
		{
			return 0;
		}
	}

	private static bool GetBoolField(object obj, string name)
	{
		if (obj == null)
		{
			return false;
		}
		try
		{
			FieldInfo field = obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (field == null)
			{
				return false;
			}
			return Convert.ToBoolean(field.GetValue(obj));
		}
		catch
		{
			return false;
		}
	}

	private static string GetStringField(object obj, string name)
	{
		if (obj == null)
		{
			return null;
		}
		try
		{
			FieldInfo field = obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (field == null)
			{
				return null;
			}
			return field.GetValue(obj) as string;
		}
		catch
		{
			return null;
		}
	}

	private static string GetStringProperty(object obj, string name)
	{
		if (obj == null)
		{
			return null;
		}
		try
		{
			PropertyInfo property = obj.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
			if (property == null)
			{
				return null;
			}
			return property.GetValue(obj, null) as string;
		}
		catch
		{
			return null;
		}
	}

	private object ResolvePlayerDisease()
	{
		try
		{
			Type type = FindGameType("World");
			object obj = type?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			if (type?.GetField("diseases", BindingFlags.Instance | BindingFlags.Public)?.GetValue(obj) is IList { Count: >0 } list)
			{
				return list[0];
			}
		}
		catch
		{
		}
		return null;
	}

	private int TryGetDevolveCost(object tech)
	{
		if (tech == null)
		{
			return 0;
		}
		try
		{
			if (GetBoolField(tech, "cantDevolve"))
			{
				return int.MinValue;
			}
			if (GetIntField(tech, "devolveCostMultipler") == -1)
			{
				return int.MinValue;
			}
			object obj = ResolvePlayerDisease();
			if (obj != null)
			{
				MethodInfo[] methods = obj.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public);
				foreach (MethodInfo methodInfo in methods)
				{
					if (!(methodInfo.Name != "GetDeEvolveCost") && methodInfo.GetParameters().Length == 1)
					{
						try
						{
							return Convert.ToInt32(methodInfo.Invoke(obj, new object[1] { tech }));
						}
						catch
						{
						}
					}
				}
			}
			return GetIntField(tech, "devolveCost");
		}
		catch
		{
			return 0;
		}
	}

	private static MonoBehaviour FindFirstActiveOfType(Transform root, string typeName)
	{
		if (root == null)
		{
			return null;
		}
		Stack<Transform> stack = new Stack<Transform>();
		stack.Push(root);
		while (stack.Count > 0)
		{
			Transform transform = stack.Pop();
			if (!transform.gameObject.activeInHierarchy)
			{
				continue;
			}
			Component[] components = transform.GetComponents<Component>();
			foreach (Component component in components)
			{
				if (!(component == null) && component.GetType().Name == typeName)
				{
					return (MonoBehaviour)((component is MonoBehaviour) ? component : null);
				}
			}
			for (int j = 0; j < transform.childCount; j++)
			{
				stack.Push(transform.GetChild(j));
			}
		}
		return null;
	}
}
