using System;
using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;

namespace PlagueIncAccess.Plugin.Binders;

internal sealed class AchievementsTabScreen : AccessibleScreen
{
	private readonly Action _cycle;

	public AchievementsTabScreen(string name, SpeechMgr speech, InputMgr input, Action cycle)
		: base(name, speech, input)
	{
		_cycle = cycle;
	}

	public override void HandleAction(LogicalAction action)
	{
		if (action == LogicalAction.NextScreenTab || action == LogicalAction.PrevScreenTab || action == LogicalAction.NextLocalTab || action == LogicalAction.PrevLocalTab)
		{
			try
			{
				_cycle?.Invoke();
				return;
			}
			catch
			{
				return;
			}
		}
		base.HandleAction(action);
	}
}
