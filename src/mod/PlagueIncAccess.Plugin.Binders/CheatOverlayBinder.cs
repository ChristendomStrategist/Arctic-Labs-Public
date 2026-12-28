using System;
using Accessibility;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class CheatOverlayBinder : IScreenBinder, IBinderContract
{
	private readonly WindowlessCheatScreen _model = new WindowlessCheatScreen();

	private AccessibleScreen _screen;

	private MonoBehaviour _overlay;

	private AccessibilityCore _core;

	public string TargetTypeName => "CGSCheatOverlay";

	public string[] RequiredGameMembers => new string[5] { "CGSCheatOverlay.selectedCheats", "CGSCheatOverlay.toggles", "CGSCheatOverlay.cheatSelected", "CGameManager.CheatDescriptions", "CGameManager.localPlayerInfo" };

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_overlay = gameScreen;
		_screen = new AccessibleScreen("Cheats", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen, tabCyclesGroups: true);
		_model.Attach(core);
		_model.Overlay = gameScreen;
		BuildItems();
		core.SetActiveScreen(_screen);
		core.Output("Cheats. Up and Down move, Enter turns a cheat on or off, Space explains it. Cheats forfeit your score and XP.", SpeechPriority.UI, null, interrupt: true);
		AccessibilityHost.RunNextFrame(delegate
		{
			try
			{
				if (_screen != null && _overlay != null)
				{
					BuildItems();
				}
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		});
	}

	public void Refresh()
	{
		BuildItems();
	}

	public void Unbind()
	{
		try
		{
			_model.Overlay = null;
		}
		catch
		{
		}
		_screen = null;
		_overlay = null;
		_core = null;
	}

	private void BuildItems()
	{
		if (_screen == null || _overlay == null)
		{
			return;
		}
		_model.Overlay = _overlay;
		_model.Refresh();
		_screen.ClearItems();
		foreach (ModelRow row in _model.Rows)
		{
			ModelRow captured = row;
			_screen.AddItem(new AccessibleItem(captured.Label, (captured.Commit != null) ? ItemRole.Toggle : ItemRole.StaticText)
			{
				Group = captured.Group,
				IsDisabled = false,
				DescriptionProvider = () => (captured.Detail == null) ? null : captured.Detail(),
				OnActivate = ((captured.Commit == null) ? null : ((Action)delegate
				{
					captured.Commit();
					BuildItems();
				}))
			});
		}
		if (_screen.ItemCount == 0 || !_screen.HasFocusableItem())
		{
			_screen.ClearItems();
			_screen.AddItem(new AccessibleItem("No cheats are available on this screen.", ItemRole.StaticText));
			PIALog.Warn("CheatOverlayBinder: model produced no focusable rows.");
			return;
		}
		int cursor = _model.Cursor;
		if (cursor >= 0 && cursor < _model.Rows.Count)
		{
			_screen.TryFocusLabel(_model.Rows[cursor].Label);
		}
	}
}
