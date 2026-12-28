using PlagueIncAccess.Menu;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class LoadGameBinder : IScreenBinder
{
	private static readonly WindowlessSaveMenuScreen Model = new WindowlessSaveMenuScreen();

	private AccessibleScreen _screen;

	private AccessibilityCore _core;

	public string TargetTypeName => "CMainLoadSubScreen";

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_screen = new AccessibleScreen("Load Game", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		_screen.BackAction = BackButtonHelper.ResolveClickBack(gameScreen);
		Model.Attach(core);
		Model.ClearConfirm();
		BuildItems();
		core.SetActiveScreen(_screen);
		int itemCount = _screen.ItemCount;
		core.Output((itemCount == 0) ? "Load game. No saved games found." : ("Load game. " + itemCount + " slot" + ((itemCount == 1) ? "" : "s") + ". Up and Down arrows move, Space reads details, Enter loads."));
	}

	private void BuildItems()
	{
		if (_screen == null)
		{
			return;
		}
		Model.Refresh();
		_screen.ClearItems();
		foreach (ModelRow row in Model.Rows)
		{
			ModelRow captured = row;
			_screen.AddItem(new AccessibleItem(captured.Label, ItemRole.ListItem)
			{
				DescriptionProvider = () => (captured.Detail == null) ? null : captured.Detail(),
				OnActivate = delegate
				{
					if (captured.Commit != null)
					{
						captured.Commit();
					}
					BuildItems();
				}
			});
		}
		if (_screen.ItemCount == 0)
		{
			_screen.AddItem(new AccessibleItem("No saved games. Start a game from the main menu first.", ItemRole.StaticText));
		}
	}

	public void Refresh()
	{
		BuildItems();
	}

	public void Unbind()
	{
		try
		{
			Model.ClearConfirm();
		}
		catch
		{
		}
		_screen = null;
		_core = null;
	}
}
