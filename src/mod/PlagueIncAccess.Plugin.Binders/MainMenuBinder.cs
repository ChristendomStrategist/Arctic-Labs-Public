using PlagueIncAccess.Menu;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class MainMenuBinder : IScreenBinder
{
	private static readonly WindowlessMainMenuScreen Model = new WindowlessMainMenuScreen();

	private AccessibleScreen _screen;

	private AccessibilityCore _core;

	private static bool s_orientationSpoken;

	public string TargetTypeName => "CMainStartSubScreen";

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_screen = new AccessibleScreen("Main Menu", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		Model.Attach(core);
		BuildItems();
		core.SetActiveScreen(_screen);
		if (!s_orientationSpoken)
		{
			s_orientationSpoken = true;
			core.Output(Model.Header() + " Up and Down arrows navigate, Enter selects, type a letter to jump. Space reads what an option does.");
		}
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
			_screen.AddItem(new AccessibleItem(captured.Label)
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
	}

	public void Unbind()
	{
		_screen = null;
		_core = null;
	}

	public void Refresh()
	{
		BuildItems();
	}
}
