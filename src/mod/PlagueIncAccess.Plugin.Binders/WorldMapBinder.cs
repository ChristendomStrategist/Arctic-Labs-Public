using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Accessibility;
using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class WorldMapBinder : IScreenBinder
{
	private enum ViewMode
	{
		Countries,
		News,
		Achievements
	}

	private NewsViewableScreen _screen;

	private AccessibilityCore _core;

	private MonoBehaviour _gameScreen;

	private int _lastBoundCountryCount;

	private int _lastReadyCount = -1;

	private CActionMgrGuard _abilityGuard;

	public string TargetTypeName => "CWorldScreen";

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

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_gameScreen = gameScreen;
		if (GameplayCycle.PendingHudView.HasValue)
		{
			_viewMode = (GameplayCycle.PendingHudView.Value == GameplayCycle.HudView.News) ? ViewMode.News : ViewMode.Countries;
			GameplayCycle.PendingHudView = null;
		}
		_screen = new NewsViewableScreen("World Map", core.Speech, core.Input, this);
		DefaultKeyMap.Apply(_screen, gameScreen, tabCyclesGroups: true);
		_screen.BackAction = CountryScreenBinder.ToMap;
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
		BuildItems();
		core.SetActiveScreen(_screen);
		float unscaledTime = Time.unscaledTime;
		if (unscaledTime - GameplayCycle.LastCountryArrivalAnnounce > 1.5f)
		{
			GameplayCycle.LastCountryArrivalAnnounce = unscaledTime;
			string text = ((HudInfoHotkeys.ReadCurrentSpeed() == 0) ? " Game paused. Escape or Backspace goes back to it." : "");
			core.Output("World map. " + _screen.ItemCount + ((_viewMode == ViewMode.Achievements) ? " achievements." : ((_viewMode == ViewMode.News) ? " news items." : " countries.")) + text);
		}
	}

	internal void CycleSection(bool forward)
	{
		if (forward)
		{
			switch (_viewMode)
			{
			case ViewMode.Countries:
			case ViewMode.News:
				_viewMode = ViewMode.Achievements;
				RebuildAndAnnounce("Achievements. ");
				break;
			case ViewMode.Achievements:
				GameplayCycle.PendingDiseaseTab = 0;
				if (!GameplayCycle.OpenDiseaseScreen())
				{
					GameplayCycle.PendingDiseaseTab = -1;
					_viewMode = ViewMode.Countries;
					RebuildAndAnnounce("Disease unavailable. Countries. ");
				}
				break;
			}
			return;
		}
		switch (_viewMode)
		{
		case ViewMode.News:
		case ViewMode.Achievements:
			_viewMode = ViewMode.Countries;
			RebuildAndAnnounce("Country list. ");
			break;
		case ViewMode.Countries:
			GameplayCycle.PendingDiseaseTab = int.MaxValue;
			if (!GameplayCycle.OpenDiseaseScreen())
			{
				GameplayCycle.PendingDiseaseTab = -1;
				_viewMode = ViewMode.Achievements;
				RebuildAndAnnounce("Disease unavailable. Achievements. ");
			}
			break;
		}
	}

	private void RebuildAndAnnounce(string prefix)
	{
		_lastBoundCountryCount = -1;
		BuildItems();
		_core?.Output(prefix + _screen.ItemCount + " items.", SpeechPriority.UI, null, interrupt: true);
	}

	private void BuildItems()
	{
		if (_screen == null)
		{
			return;
		}
		if (_viewMode == ViewMode.Achievements)
		{
			_screen.ClearItems();
			HUDScreenBinder.BuildAchievementsList(_screen, _core);
			return;
		}
		if (_viewMode == ViewMode.News)
		{
			_screen.ClearItems();
			IReadOnlyCollection<AccessibilityMgr.NewsEntry> recentNews = AccessibilityMgr.GetRecentNews();
			if (recentNews == null || recentNews.Count == 0)
			{
				_screen.AddItem(new AccessibleItem("No news yet. The screen will fill as your plague spreads.", ItemRole.StaticText));
				return;
			}
			{
				foreach (AccessibilityMgr.NewsEntry item2 in recentNews)
				{
					string text = ((item2.Day > 0) ? ("Day " + item2.Day + ": ") : "");
					_screen.AddItem(new AccessibleItem(text + item2.Text, ItemRole.ListItem));
				}
				return;
			}
		}
		Type type = TypeCache.Resolve("World");
		object obj = type?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
		IList list = type?.GetField("countries", BindingFlags.Instance | BindingFlags.Public)?.GetValue(obj) as IList;
		int num = (_lastBoundCountryCount = list?.Count ?? 0);
		PIALog.Info("WorldMap BuildItems: countries=" + num + " speed=" + HudInfoHotkeys.ReadCurrentSpeed());
		_screen.ClearItems();
		if (_gameScreen != null && _gameScreen.GetType().Name == "CWorldScreenMP")
		{
			MonoBehaviour ws = _gameScreen;
			Func<string> viewName = delegate
			{
				try
				{
					FieldInfo field = ws.GetType().GetField("stateToggleState", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
					return ((field != null) ? ((int)field.GetValue(ws)) : 0) switch
					{
						1 => "your disease", 
						2 => "the opponent's disease", 
						3 => "both diseases", 
						_ => "unknown", 
					};
				}
				catch
				{
					return "unknown";
				}
			};
			_screen.AddItem(new AccessibleItem("Map view", ItemRole.Button, delegate
			{
				try
				{
					ws.GetType().GetMethod("ToggleCountryListRight", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(ws, null);
					_core?.Output("Map now shows " + viewName() + ".", SpeechPriority.UI, null, interrupt: true);
					BuildItems();
				}
				catch (Exception e)
				{
					AccessibilityUtils.LogFatalError(e);
				}
			})
			{
				ValueProvider = () => "showing " + viewName() + ". Press Enter to switch"
			});
		}
		if (list == null || list.Count == 0)
		{
			_screen.AddItem(new AccessibleItem("World not yet populated. Wait for the game to start.", ItemRole.StaticText));
			return;
		}
		List<(string, string, object)> list2 = new List<(string, string, object)>(list.Count);
		foreach (object item3 in list)
		{
			if (item3 != null)
			{
				string text2 = WindowlessCountryScanner.DisplayNameOf(item3);
				string text3 = WindowlessCountryScanner.ContinentOf(item3);
				list2.Add((text3, text2, item3));
			}
		}
		list2.Sort(delegate((string continent, string name, object country) a, (string continent, string name, object country) b)
		{
			int num2 = CountryContinentMap.ContinentRank(a.continent);
			int num3 = CountryContinentMap.ContinentRank(b.continent);
			return (num2 != num3) ? num2.CompareTo(num3) : string.Compare(a.name, b.name, StringComparison.Ordinal);
		});
		foreach (var item4 in list2)
		{
			object captured = item4.Item3;
			AccessibleItem item = new AccessibleItem(item4.Item2, ItemRole.ListItem, delegate
			{
				OpenCountryPanel(captured);
			})
			{
				Group = item4.Item1,
				ValueProvider = () => WindowlessCountryScanner.StatusText(captured),
				DescriptionProvider = () => WindowlessCountryScanner.Dossier(captured)
			};
			_screen.AddItem(item);
		}
		if (list2.Count != _lastReadyCount)
		{
			_lastReadyCount = list2.Count;
			_core?.Output("Country list ready. " + list2.Count + " countries.", SpeechPriority.UI, "country-list-ready");
		}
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

	public void Refresh()
	{
		BuildItems();
	}

	private static float GetFloat(object obj, string propName)
	{
		try
		{
			object obj2 = obj.GetType().GetProperty(propName)?.GetValue(obj, null);
			return (obj2 == null) ? 0f : Convert.ToSingle(obj2);
		}
		catch
		{
			return 0f;
		}
	}

	private static bool GetBool(object obj, string propName)
	{
		try
		{
			object obj2 = obj.GetType().GetProperty(propName)?.GetValue(obj, null);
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

	private static void OpenCountryPanel(object country)
	{
		try
		{
			GameRef.Call(GameRef.Static("CUIManager", "instance"), "OpenCountryScreen", country, null);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			AccessibilityMgr.Say(WindowlessCountryScanner.DisplayNameOf(country) + " could not be opened.", interrupt: true);
		}
	}
}
