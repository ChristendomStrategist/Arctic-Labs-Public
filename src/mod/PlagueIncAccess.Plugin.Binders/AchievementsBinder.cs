using System;
using System.Reflection;
using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class AchievementsBinder : IScreenBinder
{
	private enum View
	{
		Completed,
		Incomplete
	}

	private AchievementsTabScreen _screen;

	private MonoBehaviour _gameScreen;

	private AccessibilityCore _core;

	private View _view;

	private static readonly WindowlessAchievementsScreen Model = new WindowlessAchievementsScreen();

	public string TargetTypeName => "CMainAchievementsSubScreen";

	private string ViewName
	{
		get
		{
			if (_view != 0)
			{
				return "Locked";
			}
			return "Completed";
		}
	}

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_gameScreen = gameScreen;
		_screen = new AchievementsTabScreen("Achievements", core.Speech, core.Input, CycleView);
		DefaultKeyMap.Apply(_screen, gameScreen);
		_screen.BackAction = BackButtonHelper.ResolveClickBack(gameScreen);
		_screen.Context.Bind(9, LogicalAction.NextLocalTab);
		_screen.Context.BindShift(9, LogicalAction.PrevLocalTab);
		ApplyToggle();
		Rebuild();
		core.SetActiveScreen(_screen);
		core.Output("Achievements, " + ViewName + " view. " + _screen.ItemCount + " items. Ctrl+Tab switches between Completed and Locked.");
	}

	public void Refresh()
	{
		Rebuild();
	}

	public void Unbind()
	{
		_screen = null;
		_gameScreen = null;
		_core = null;
	}

	internal void CycleView()
	{
		Model.ToggleView();
		_view = ((_view == View.Completed) ? View.Incomplete : View.Completed);
		ApplyToggle();
		Rebuild();
		_core?.Output(ViewName + " view. " + _screen.ItemCount + " items.", SpeechPriority.UI, null, interrupt: true);
	}

	private void ApplyToggle()
	{
		try
		{
			Type type = _gameScreen.GetType();
			string name = ((_view == View.Completed) ? "toggleComplete" : "toggleIncomplete");
			string name2 = ((_view == View.Completed) ? "toggleIncomplete" : "toggleComplete");
			object obj = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_gameScreen);
			Component component = (Component)((obj is Component) ? obj : null);
			object obj2 = type.GetField(name2, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_gameScreen);
			Component component2 = (Component)((obj2 is Component) ? obj2 : null);
			if (component2 != null)
			{
				component2.GetType().GetProperty("value")?.SetValue(component2, false, null);
			}
			if (component != null)
			{
				component.GetType().GetProperty("value")?.SetValue(component, true, null);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private void Rebuild()
	{
		if (_screen == null)
		{
			return;
		}
		Model.Attach(_core);
		Model.Refresh();
		_screen.ClearItems();
		foreach (ModelRow row in Model.Rows)
		{
			ModelRow captured = row;
			_screen.AddItem(new AccessibleItem(captured.Label, ItemRole.ListItem)
			{
				Group = captured.Group,
				DescriptionProvider = () => (captured.Detail == null) ? null : captured.Detail()
			});
		}
		if (Model.Count == 0)
		{
			_screen.AddItem(new AccessibleItem(Model.ViewHeader(), ItemRole.StaticText));
		}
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
