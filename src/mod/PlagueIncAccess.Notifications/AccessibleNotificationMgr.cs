using System;
using PlagueIncAccess.Speech;

namespace PlagueIncAccess.Notifications;

public sealed class AccessibleNotificationMgr
{
	private readonly AccessibilityCore _core;

	public AccessibleNotificationMgr(AccessibilityCore core)
	{
		_core = core ?? throw new ArgumentNullException("core");
	}

	public void OnCreateNotificationWithoutSound(string text)
	{
		ReadNotification(text);
	}

	public void OnCreateNotificationWithSound(string text)
	{
		if (!_core.Config.CanHear)
		{
			ReadNotification(text);
		}
	}

	public void RegisterModalNotification(string text, Action onDismiss)
	{
		ReadNotification(text);
		ReadNotification("Press Enter to continue.");
		_core.SetNotification(onDismiss);
	}

	private void ReadNotification(string text)
	{
		if (!string.IsNullOrEmpty(text))
		{
			_core.Output(text, SpeechPriority.Gameplay, "notification");
		}
	}
}
