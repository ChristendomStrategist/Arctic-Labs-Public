using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using Accessibility;
using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class HUDScreenBinder : IScreenBinder
{
	private enum ViewMode
	{
		Countries,
		News,
		Achievements
	}

	private NewsViewableScreenForHud _screen;

	private AccessibilityCore _core;

	private MonoBehaviour _gameScreen;

	private int _lastBoundCountryCount;

	private static bool s_verboseAnnounceSpokenThisSession = false;

	internal static readonly WindowlessCountryScanner Scanner = new WindowlessCountryScanner();

	private readonly List<object> _countries = new List<object>();

	private CActionMgrGuard _abilityGuard;

	private static readonly WindowlessAchievementsScreen SharedAchievements = new WindowlessAchievementsScreen();

	public string TargetTypeName => "CHUDScreen";

	private ViewMode _viewMode
	{
		get
		{
			return (ViewMode)GameplayCycle.MapSection;
		}
		set
		{
			GameplayCycle.MapSection = (int)value;
		}
	}

	private string _aimedAt = "";

	private float _builtAt;

	/// <summary>
	/// Called before and after every key: while something is aimed the list holds only the
	/// countries that will do, and a filtered list takes in what has changed on the map.
	/// </summary>
	private void KeepListCurrent()
	{
		if (_viewMode != ViewMode.Countries || _screen == null)
		{
			return;
		}
		string aimed = AbilityTargeting.State;
		bool changed = aimed != _aimedAt;
		if (changed)
		{
			_aimedAt = aimed;
			Scanner.ShowTargets(aimed != "");
		}
		if (changed || (Scanner.IsFiltered && Time.unscaledTime - _builtAt > 3f))
		{
			int index = _screen.FocusedIndex;
			object country = (index >= 0 && index < _countries.Count) ? _countries[index] : null;
			BuildItems();
			// A new list of targets is read from its top.
			if (country != null && (!changed || aimed == ""))
			{
				int now = _countries.IndexOf(country);
				_screen.TryFocusIndex((now >= 0) ? now : Math.Min(index, _countries.Count - 1));
			}
		}
	}

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_gameScreen = gameScreen;
		if (GameplayCycle.PendingHudView.HasValue)
		{
			_viewMode = ((GameplayCycle.PendingHudView.Value == GameplayCycle.HudView.News) ? ViewMode.News : ViewMode.Countries);
			GameplayCycle.PendingHudView = null;
		}
		_screen = new NewsViewableScreenForHud("Game", core.Speech, core.Input, CycleSection, CycleFilter, KeepListCurrent);
		DefaultKeyMap.Apply(_screen, gameScreen, tabCyclesGroups: true);
		_screen.BackAction = _screen.BackAction ?? (() => core.Output("This is the map. Escape opens the game menu.", SpeechPriority.UI, null, interrupt: true));
		_screen.Context.Bind(275, LogicalAction.NudgeRight);
		_screen.Context.Bind(276, LogicalAction.NudgeLeft);
		_abilityGuard = new CActionMgrGuard();
		try
		{
			_abilityGuard.Detach(new string[3] { "INPUT_ABILITY1", "INPUT_ABILITY2", "INPUT_ABILITY3" });
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		_screen.Context.Bind(49, LogicalAction.FireAbility1);
		_screen.Context.Bind(50, LogicalAction.FireAbility2);
		_screen.Context.Bind(51, LogicalAction.FireAbility3);
		_screen.Context.Bind(52, LogicalAction.FireAbility4);
		_screen.Context.Bind(53, LogicalAction.FireAbility5);
		_screen.Context.Bind(257, LogicalAction.FireAbility1);
		_screen.Context.Bind(258, LogicalAction.FireAbility2);
		_screen.Context.Bind(259, LogicalAction.FireAbility3);
		_screen.Context.Bind(260, LogicalAction.FireAbility4);
		_screen.Context.Bind(261, LogicalAction.FireAbility5);
		_screen.Context.Bind(new KeyChord(103, shift: true), LogicalAction.OpenGemList);
		_screen.Context.Bind(new KeyChord(97, shift: true), LogicalAction.DescribeArmedAbility);
		_screen.Context.Bind(8, LogicalAction.CancelArmedAbility);
		_aimedAt = AbilityTargeting.State;
		Scanner.ShowTargets(_aimedAt != "");
		BuildItems();
		core.SetActiveScreen(_screen);
		if (_viewMode == ViewMode.Countries)
		{
			if (s_verboseAnnounceSpokenThisSession)
			{
				float unscaledTime = Time.unscaledTime;
				if (unscaledTime - GameplayCycle.LastCountryArrivalAnnounce > 1.5f)
				{
					GameplayCycle.LastCountryArrivalAnnounce = unscaledTime;
					AccessibleScreen arrived = _screen;
					// The game starts its clock again a moment after coming back, so ask it then.
					AccessibilityMgr.RunAfterDelay(0.3f, delegate
					{
						if (arrived == _screen)
						{
							_core?.Output("World. " + CountryCount() + "." + ((HudInfoHotkeys.ReadCurrentSpeed() == 0) ? " Game paused." : ""));
						}
					});
				}
			}
			else
			{
				core.Output("Game world. " + CountryCount() + ". Up and Down move by country, Tab by continent, Enter opens a country. Left and Right filter the list. Control Tab goes on to the disease screen. F2 to F7 read your figures, F1 pops bubbles, F11 lists every key.");
				s_verboseAnnounceSpokenThisSession = true;
			}
		}
		else
		{
			core.Output("News headlines. " + _screen.ItemCount + " items.");
		}
	}

	// Ctrl+Tab goes to the disease screen, which goes on to the world map and back here.
	// Ctrl+Shift+Tab goes the other way, by way of the achievements.
	internal void CycleSection(bool forward)
	{
		bool achievements = _viewMode == ViewMode.Achievements;
		if (forward == achievements)
		{
			if (achievements || _viewMode == ViewMode.News)
			{
				_viewMode = ViewMode.Countries;
				RebuildAndAnnounce("Country list. ");
				return;
			}
		}
		if (!forward && !achievements)
		{
			_viewMode = ViewMode.Achievements;
			RebuildAndAnnounce("Achievements. ");
			return;
		}
		GameplayCycle.PendingDiseaseTab = forward ? 0 : int.MaxValue;
		if (!GameplayCycle.OpenDiseaseScreen())
		{
			GameplayCycle.PendingDiseaseTab = -1;
			_viewMode = ViewMode.Countries;
			RebuildAndAnnounce("The disease screen will not open right now. Country list. ");
		}
	}

	private static string CountryCount()
	{
		return Scanner.Count + ((Scanner.Count == 1) ? " country" : " countries");
	}

	private void RebuildAndAnnounce(string prefix)
	{
		_lastBoundCountryCount = -1;
		BuildItems();
		_core?.Output(prefix + _screen.ItemCount + " items.", SpeechPriority.UI, null, interrupt: true);
	}

	internal void CycleFilter(bool forward)
	{
		if (_viewMode == ViewMode.Countries && Scanner.CycleCategory(forward))
		{
			_lastBoundCountryCount = -1;
			BuildItems();
			_core?.Output(Scanner.CategoryHeader(), SpeechPriority.UI, null, interrupt: true);
		}
	}

	public void Refresh()
	{
	}

	public void Unbind()
	{
		try
		{
			_abilityGuard?.Restore();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		_abilityGuard = null;
		_screen = null;
		_core = null;
		_gameScreen = null;
		_lastBoundCountryCount = 0;
	}

	private void BuildItems()
	{
		if (_screen == null)
		{
			return;
		}
		_countries.Clear();
		_builtAt = Time.unscaledTime;
		if (_viewMode == ViewMode.News)
		{
			_screen.ClearItems();
			IReadOnlyCollection<AccessibilityMgr.NewsEntry> recentNews = AccessibilityMgr.GetRecentNews();
			if (recentNews == null || recentNews.Count == 0)
			{
				_screen.AddItem(new AccessibleItem("No news yet. The buffer fills as your plague spreads.", ItemRole.StaticText));
				return;
			}
			{
				foreach (AccessibilityMgr.NewsEntry item in recentNews)
				{
					string text = ((item.Day > 0) ? ("Day " + item.Day + ": ") : "");
					_screen.AddItem(new AccessibleItem(text + item.Text, ItemRole.ListItem));
				}
				return;
			}
		}
		if (_viewMode == ViewMode.Achievements)
		{
			_screen.ClearItems();
			BuildAchievementsList(_screen, _core);
			return;
		}
		Stopwatch stopwatch = Stopwatch.StartNew();
		Scanner.Attach(_core);
		Scanner.Refresh();
		stopwatch.Stop();
		if (stopwatch.ElapsedMilliseconds > 50)
		{
			PIALog.Warn("PERF: Scanner.Refresh took " + stopwatch.ElapsedMilliseconds + " ms for " + Scanner.Count + " rows — this is the world-map stall.");
		}
		int num = (_lastBoundCountryCount = Scanner.Count);
		PIALog.Info("HUD BuildItems: category=" + Scanner.CategoryName + " rows=" + num + " speed=" + HudInfoHotkeys.ReadCurrentSpeed());
		_screen.ClearItems();
		if (num == 0)
		{
			_screen.AddItem(new AccessibleItem(Scanner.EmptyMessage(), ItemRole.StaticText));
			return;
		}
		foreach (ModelRow row in Scanner.Rows)
		{
			object captured = row.Tag;
			Func<string> detail = row.Detail;
			AccessibleItem accessibleItem = new AccessibleItem(row.Label, ItemRole.ListItem, delegate
			{
				OpenCountryPanel(captured);
			})
			{
				Group = row.Group,
				ValueProvider = row.Live,
				TypeAheadText = WindowlessCountryScanner.DisplayNameOf(captured),
				DescriptionProvider = () => (detail != null) ? detail() : null
			};
			_countries.Add(captured);
			_screen.AddItem(accessibleItem);
		}
	}

	private void OpenCountryPanel(object country)
	{
		try
		{
			if (AbilityTargeting.IsArmed)
			{
				AbilityTargeting.Choose(country);
			}
			else
			{
				// The game opens a country on a double click, and holds that back where the tutorial needs to.
				ClickCountry(country);
				ClickCountry(country);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private void ClickCountry(object country)
	{
		try
		{
			Type type = TypeCache.Resolve("CountryView");
			if (type == null)
			{
				return;
			}
			Component component = null;
			UnityEngine.Object[] array = PlagueIncAccess.SceneFind.All(type);
			foreach (UnityEngine.Object @object in array)
			{
				Component component2 = (Component)((@object is Component) ? @object : null);
				if (!(component2 == null))
				{
					FieldInfo field = component2.GetType().GetField("country", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
					if (field != null && field.GetValue(component2) == country)
					{
						component = component2;
						break;
					}
				}
			}
			if (!(component == null) && !(_gameScreen == null))
			{
				MethodInfo method = _gameScreen.GetType().GetMethod("OnCountryClick", BindingFlags.Instance | BindingFlags.Public);
				if (!(method == null))
				{
					method.Invoke(_gameScreen, new object[3]
					{
						component,
						component.transform.position,
						true
					});
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static float GetFloat(object obj, string prop)
	{
		try
		{
			object obj2 = obj.GetType().GetProperty(prop)?.GetValue(obj, null);
			return (obj2 == null) ? 0f : Convert.ToSingle(obj2);
		}
		catch
		{
			return 0f;
		}
	}

	private static bool GetBool(object obj, string prop)
	{
		try
		{
			object obj2 = obj.GetType().GetProperty(prop)?.GetValue(obj, null);
			bool flag = false;
			int num;
			if (obj2 is bool)
			{
				flag = (bool)obj2;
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

	internal static void BuildAchievementsList(AccessibleScreen screen, AccessibilityCore core)
	{
		try
		{
			if (core != null)
			{
				SharedAchievements.Attach(core);
				SharedAchievements.Refresh();
				if (SharedAchievements.Count > 0)
				{
					foreach (ModelRow row in SharedAchievements.Rows)
					{
						ModelRow captured = row;
						screen.AddItem(new AccessibleItem(captured.Label, ItemRole.ListItem)
						{
							Group = captured.Group,
							DescriptionProvider = () => (captured.Detail != null) ? captured.Detail() : null
						});
					}
					return;
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		BuildAchievementsListLegacy(screen);
	}

	private static void BuildAchievementsListLegacy(AccessibleScreen screen)
	{
		try
		{
			Type type = TypeCache.Resolve("CGameManager");
			Type type2 = TypeCache.Resolve("EAchievement");
			if (type == null || type2 == null)
			{
				screen.AddItem(new AccessibleItem("Achievement data unavailable (game type lookup failed).", ItemRole.StaticText));
				return;
			}
			MethodInfo method = type.GetMethod("GetAchievementTitle", BindingFlags.Static | BindingFlags.Public);
			MethodInfo method2 = type.GetMethod("GetAchievementDescription", BindingFlags.Static | BindingFlags.Public);
			object obj = TypeCache.Resolve("CNetworkManager")?.GetField("network", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
			object obj2 = obj?.GetType().GetProperty("LocalPlayerInfo")?.GetValue(obj, null) ?? obj?.GetType().GetField("LocalPlayerInfo")?.GetValue(obj);
			MethodInfo methodInfo = obj2?.GetType().GetMethod("GetAchievement");
			Array values = Enum.GetValues(type2);
			int num = 0;
			int num2 = 0;
			List<AccessibleItem> list = new List<AccessibleItem>();
			List<AccessibleItem> list2 = new List<AccessibleItem>();
			foreach (object item2 in values)
			{
				string text = item2?.ToString() ?? "";
				if (!(text == "None"))
				{
					string key = null;
					string key2 = null;
					try
					{
						key = method?.Invoke(null, new object[1] { item2 }) as string;
					}
					catch
					{
					}
					try
					{
						key2 = method2?.Invoke(null, new object[1] { item2 }) as string;
					}
					catch
					{
					}
					string label = LocaliseOrFallback(key, text);
					string description = LocaliseOrFallback(key2, "");
					bool flag = false;
					try
					{
						flag = (bool)(methodInfo?.Invoke(obj2, new object[1] { item2 }) ?? ((object)false));
					}
					catch
					{
					}
					AccessibleItem item = new AccessibleItem(label, ItemRole.ListItem)
					{
						Description = description,
						Group = (flag ? "Unlocked" : "Locked")
					};
					if (flag)
					{
						list.Add(item);
						num++;
					}
					else
					{
						list2.Add(item);
						num2++;
					}
				}
			}
			foreach (AccessibleItem item3 in list)
			{
				screen.AddItem(item3);
			}
			foreach (AccessibleItem item4 in list2)
			{
				screen.AddItem(item4);
			}
			if (screen.ItemCount == 0)
			{
				screen.AddItem(new AccessibleItem("No achievements registered yet.", ItemRole.StaticText));
			}
		}
		catch (Exception ex)
		{
			AccessibilityUtils.LogFatalError(ex);
			screen.AddItem(new AccessibleItem("Achievement read failed: " + ex.Message, ItemRole.StaticText));
		}
	}

	private static string LocaliseOrFallback(string key, string fallback)
	{
		if (string.IsNullOrEmpty(key))
		{
			return fallback;
		}
		try
		{
			MethodInfo[] array = TypeCache.Resolve("CLocalisationManager")?.GetMethods(BindingFlags.Static | BindingFlags.Public) ?? new MethodInfo[0];
			foreach (MethodInfo methodInfo in array)
			{
				if (methodInfo.Name != "GetText")
				{
					continue;
				}
				ParameterInfo[] parameters = methodInfo.GetParameters();
				if (parameters.Length != 0 && !(parameters[0].ParameterType != typeof(string)))
				{
					object[] array2 = new object[parameters.Length];
					array2[0] = key;
					for (int j = 1; j < parameters.Length; j++)
					{
						array2[j] = (parameters[j].ParameterType.IsValueType ? Activator.CreateInstance(parameters[j].ParameterType) : null);
					}
					string text = methodInfo.Invoke(null, array2) as string;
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
		return key;
	}
}
