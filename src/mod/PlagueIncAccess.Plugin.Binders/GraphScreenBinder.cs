using System;
using System.Reflection;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class GraphScreenBinder : IScreenBinder, IBinderContract
{
	private readonly string _target;

	private readonly string _screenName;

	private readonly WindowlessGraphScreen _model = new WindowlessGraphScreen();

	private AccessibleScreen _screen;

	private MonoBehaviour _target_mb;

	private AccessibilityCore _core;

	private Action _exit;

	public string TargetTypeName => _target;

	public string[] RequiredGameMembers => new string[7] { "CGameManager.game", "CGameManager.localPlayerInfo", "IGame.gameHistory", "GameStats.turn", "GameStats.totalInfected", "GameStats.cureProgress", "GameStats.cureRequirements" };

	public GraphScreenBinder(string targetTypeName = "CGraphScreen", string screenName = "Graphs")
	{
		_target = targetTypeName;
		_screenName = screenName;
	}

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_target_mb = gameScreen;
		_screen = new AccessibleScreen(_screenName, core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen, tabCyclesGroups: true);
		_exit = BackButtonHelper.ResolveClickBack(gameScreen) ?? GoBackFallback();
		_model.Attach(core);
		_model.ResetToSeriesList();
		BuildItems();
		core.SetActiveScreen(_screen);
		core.Output(_model.Summary(), SpeechPriority.UI, null, interrupt: true);
	}

	public void Refresh()
	{
	}

	public void Unbind()
	{
		_screen = null;
		_target_mb = null;
		_core = null;
		_exit = null;
	}

	private void BuildItems()
	{
		if (_screen == null)
		{
			return;
		}
		_model.Refresh();
		_screen.ClearItems();
		foreach (ModelRow row in _model.Rows)
		{
			ModelRow captured = row;
			_screen.AddItem(new AccessibleItem(captured.Label, ItemRole.ListItem)
			{
				Group = captured.Group,
				DescriptionProvider = () => (captured.Detail == null) ? null : captured.Detail(),
				OnActivate = ((captured.Commit == null) ? null : ((Action)delegate
				{
					bool inDetail = _model.InDetail;
					captured.Commit();
					BuildItems();
					if (_model.InDetail != inDetail)
					{
						Say(_model.Summary());
					}
				}))
			});
		}
		_screen.BackAction = delegate
		{
			if (_model.TryCloseDetail())
			{
				BuildItems();
				Say(_model.Summary());
			}
			else if (_exit != null)
			{
				_exit();
			}
			else
			{
				Say("There is no way out of this screen from here. Press Escape.");
			}
		};
		if (_screen.ItemCount == 0 || !_screen.HasFocusableItem())
		{
			_screen.ClearItems();
			_screen.AddItem(new AccessibleItem("No graph data. The game has not recorded any days yet.", ItemRole.StaticText));
			PIALog.Warn("GraphScreenBinder: model produced no focusable rows for " + _target);
			return;
		}
		string text = _model.PreferredFocusLabel;
		if (string.IsNullOrEmpty(text))
		{
			int cursor = _model.Cursor;
			if (cursor >= 0 && cursor < _model.Rows.Count)
			{
				text = _model.Rows[cursor].Label;
			}
		}
		if (!string.IsNullOrEmpty(text))
		{
			_screen.TryFocusLabel(text);
		}
	}

	private void Say(string text)
	{
		try
		{
			_core?.Output(text, SpeechPriority.UI, null, interrupt: true);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static Action GoBackFallback()
	{
		return delegate
		{
			try
			{
				object obj = TypeCache.Resolve("CUIManager")?.GetField("instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
				obj?.GetType().GetMethod("GoBack", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null)?.Invoke(obj, null);
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		};
	}
}
