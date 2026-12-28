using System;
using PlagueIncAccess.Input;

namespace PlagueIncAccess.Menu;

public sealed class TutorialPopupUI : AccessibleUI
{
	private readonly string _body;

	private readonly string _buttonTitle;

	private readonly Action _dismiss;

	public TutorialPopupUI(string body, string buttonTitle, Action dismiss)
	{
		_body = body ?? "";
		_buttonTitle = (string.IsNullOrEmpty(buttonTitle) ? "OK" : buttonTitle);
		_dismiss = dismiss;
	}

	public string GetFocusAnnouncement()
	{
		return _body + " Press Enter to " + _buttonTitle.ToLowerInvariant() + ".";
	}

	public string GetAccessibleHelp()
	{
		return "Tutorial popup. Press Enter or Backspace to dismiss and continue.";
	}

	public bool HandleAccessibleInput(LogicalAction action)
	{
		switch (action)
		{
		case LogicalAction.Activate:
		case LogicalAction.Back:
			try
			{
				_dismiss?.Invoke();
			}
			catch
			{
			}
			return true;
		case LogicalAction.ReadCurrent:
		case LogicalAction.ReadContext:
			return false;
		default:
			return false;
		}
	}

	public void HandleAccessibleText(char ch)
	{
	}
}
