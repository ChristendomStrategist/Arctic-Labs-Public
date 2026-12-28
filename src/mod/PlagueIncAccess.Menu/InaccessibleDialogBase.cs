using System;
using PlagueIncAccess.Input;

namespace PlagueIncAccess.Menu;

public class InaccessibleDialogBase : AccessibleUI
{
	private readonly Action _onDismiss;

	private readonly string _name;

	public InaccessibleDialogBase(string name, Action onDismiss = null)
	{
		_name = name ?? "Dialog";
		_onDismiss = onDismiss;
	}

	public string GetFocusAnnouncement()
	{
		return "Unimplemented dialog: " + _name + ". Press F1 for help.";
	}

	public string GetAccessibleHelp()
	{
		return "This dialog has not been made accessible yet. Get help from someone sighted, or report this to the Plague Inc Access mod authors. Press Enter or Escape to attempt to close.";
	}

	public bool HandleAccessibleInput(LogicalAction action)
	{
		if (action == LogicalAction.Activate || action == LogicalAction.Back)
		{
			try
			{
				_onDismiss?.Invoke();
			}
			catch
			{
			}
			return true;
		}
		return false;
	}

	public void HandleAccessibleText(char ch)
	{
	}
}
