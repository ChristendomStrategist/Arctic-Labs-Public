using System;
using PlagueIncAccess.Input;
using PlagueIncAccess.Speech;

namespace PlagueIncAccess.Menu;

public class AccessibleMenu : AccessibleScreen
{
	private readonly Action _goBackAction;

	public AccessibleMenu(string name, SpeechMgr speech, InputMgr input, Action goBackAction = null)
		: base(name, speech, input)
	{
		_goBackAction = goBackAction;
	}

	public void AddOption(string label, Action onClick, Action onRead = null)
	{
		AccessibleItem accessibleItem = new AccessibleItem(label, ItemRole.Button, onClick);
		if (onRead != null)
		{
			accessibleItem.OnActivate = onClick;
			accessibleItem.OnFocus = onRead;
		}
		AddItem(accessibleItem);
	}

	public override void HandleAction(LogicalAction action)
	{
		if (action == LogicalAction.Back && _goBackAction != null)
		{
			try
			{
				_goBackAction();
				return;
			}
			catch (Exception ex)
			{
				base.Speech.Speak("Back failed: " + ex.Message, SpeechPriority.Critical, null, interrupt: true);
				return;
			}
		}
		base.HandleAction(action);
	}
}
