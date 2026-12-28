using System.Collections.Generic;
using System.Reflection;
using PlagueIncAccess.Menu;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class ScoresBinder : IScreenBinder
{
	private AccessibleScreen _screen;

	private MonoBehaviour _gameScreen;

	public string TargetTypeName => "CMainScoresSubScreen";

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_gameScreen = gameScreen;
		_screen = new AccessibleScreen("Leaderboards", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		Rebuild();
		core.SetActiveScreen(_screen);
	}

	public void Refresh()
	{
		Rebuild();
	}

	public void Unbind()
	{
		_screen = null;
		_gameScreen = null;
	}

	private void Rebuild()
	{
		if (_screen != null && !(_gameScreen == null))
		{
			_screen.ClearItems();
			_screen.AddItem(new AccessibleItem("Filters", ItemRole.GroupHeader));
			AddDropdownItem("Mode", "modeList", "modeParent");
			AddDropdownItem("Plague", "plagueList", "plagueParent");
			AddDropdownItem("Cure plague", "curePlagueList", "curePlagueParent");
			AddDropdownItem("Scenario", "scenarioList", "scenarioParent");
			AddDropdownItem("Difficulty", "difficultyList", "difficultyParent");
			AddDropdownItem("Rank", "rankList", "rankingParent");
			AddButtonItem("Refresh", "mpRefreshButton");
			AddButtonItem("Go to my rank", "mpGoToRankButton");
			AddButtonItem("Previous page", "mpPrevPageButton");
			AddButtonItem("Next page", "mpNextPageButton");
			AddLabelItem("My rank", "mpRankLabel");
			AddLabelItem("Current page", "mpCurrentPageLabel");
			AddLabelItem("Total pages", "mpTotalPagesLabel");
			_screen.AddItem(new AccessibleItem("Scores", ItemRole.GroupHeader));
			int num = TryRenderScoreTable("scoreParent");
			if (num == 0)
			{
				num = TryRenderScoreTable("cureScoreParent");
			}
			if (num == 0)
			{
				_screen.AddItem(new AccessibleItem("No scores for this filter.", ItemRole.StaticText));
			}
		}
	}

	private void AddDropdownItem(string label, string dropdownField, string parentField)
	{
		object obj = _gameScreen.GetType().GetField(parentField, BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen);
		GameObject gameObject = (GameObject)((obj is GameObject) ? obj : null);
		if (gameObject == null || !gameObject.activeInHierarchy)
		{
			return;
		}
		Component dropdown = null;
		ref Component reference = ref dropdown;
		object obj2 = _gameScreen.GetType().GetField(dropdownField, BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen);
		reference = (Component)((obj2 is Component) ? obj2 : null);
		if (dropdown == null)
		{
			return;
		}
		AccessibleItem item = new AccessibleItem(label, ItemRole.Button, delegate
		{
			try
			{
				MethodInfo method = dropdown.GetType().GetMethod("OnClickToggle", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (method != null)
				{
					method.Invoke(dropdown, null);
					return;
				}
			}
			catch
			{
			}
			try
			{
				object obj4 = dropdown.GetType().GetField("toggleButton", BindingFlags.Instance | BindingFlags.Public)?.GetValue(dropdown);
				if (obj4 != null)
				{
					NguiClick.Click(obj4);
					return;
				}
			}
			catch
			{
			}
			NguiClick.Click(dropdown);
		})
		{
			ValueProvider = delegate
			{
				try
				{
					object obj6 = dropdown.GetType().GetField("titleLabel", BindingFlags.Instance | BindingFlags.Public)?.GetValue(dropdown);
					Component component = (Component)((obj6 is Component) ? obj6 : null);
					if (component == null)
					{
						return "";
					}
					return (component.GetType().GetProperty("text")?.GetValue(component, null) as string) ?? "";
				}
				catch
				{
					return "";
				}
			},
			Description = "Opens the dropdown — use the dropdown's own up/down keys or click an entry."
		};
		_screen.AddItem(item);
	}

	private int TryRenderScoreTable(string parentField)
	{
		object obj = _gameScreen.GetType().GetField(parentField, BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen);
		Component component = (Component)((obj is Component) ? obj : null);
		if (component == null)
		{
			return 0;
		}
		if (!component.gameObject.activeInHierarchy)
		{
			return 0;
		}
		int num = 0;
		foreach (Transform item in component.transform)
		{
			if (item == null || !item.gameObject.activeInHierarchy)
			{
				continue;
			}
			Component component2 = item.GetComponent("ScoreObject");
			if (!(component2 == null))
			{
				string text = ReadLabel(component2, "mpRank");
				string text2 = ReadLabel(component2, "mpName");
				string text3 = ReadLabel(component2, "mpDate");
				string text4 = ReadLabel(component2, "mpScore");
				List<string> list = new List<string>(4);
				if (!string.IsNullOrEmpty(text))
				{
					list.Add("Rank " + text);
				}
				if (!string.IsNullOrEmpty(text2))
				{
					list.Add(text2);
				}
				if (!string.IsNullOrEmpty(text4))
				{
					list.Add(text4 + " score");
				}
				if (!string.IsNullOrEmpty(text3))
				{
					list.Add(text3);
				}
				if (list.Count != 0)
				{
					_screen.AddItem(new AccessibleItem(string.Join(", ", list.ToArray()), ItemRole.ListItem));
					num++;
				}
			}
		}
		return num;
	}

	private void AddButtonItem(string label, string fieldName)
	{
		Component btn = null;
		ref Component reference = ref btn;
		object obj = _gameScreen.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen);
		reference = (Component)((obj is Component) ? obj : null);
		if (!(btn == null) && btn.gameObject.activeInHierarchy)
		{
			_screen.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
			{
				NguiClick.Click(btn);
			}));
		}
	}

	private void AddLabelItem(string display, string fieldName)
	{
		FieldInfo f = _gameScreen.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public);
		if (f == null)
		{
			return;
		}
		_screen.AddItem(new AccessibleItem(display, ItemRole.StaticText)
		{
			ValueProvider = delegate
			{
				try
				{
					object value = f.GetValue(_gameScreen);
					Component component = (Component)((value is Component) ? value : null);
					if (component == null)
					{
						return "";
					}
					if (!component.gameObject.activeInHierarchy)
					{
						return "";
					}
					return (component.GetType().GetProperty("text")?.GetValue(component, null) as string) ?? "";
				}
				catch
				{
					return "";
				}
			}
		});
	}

	private static string ReadLabel(object obj, string fieldName)
	{
		if (obj == null)
		{
			return null;
		}
		try
		{
			object obj2 = obj.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
			Component component = (Component)((obj2 is Component) ? obj2 : null);
			if (component == null)
			{
				return null;
			}
			return component.GetType().GetProperty("text")?.GetValue(component, null) as string;
		}
		catch
		{
			return null;
		}
	}
}
