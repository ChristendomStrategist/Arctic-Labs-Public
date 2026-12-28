using Accessibility;
using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;

namespace PlagueIncAccess.Plugin.Binders;

internal sealed class NewsViewableScreen : AccessibleScreen
{
	private readonly WorldMapBinder _owner;

	public NewsViewableScreen(string name, SpeechMgr speech, InputMgr input, WorldMapBinder owner)
		: base(name, speech, input)
	{
		_owner = owner;
	}

	public override void HandleAction(LogicalAction action)
	{
		switch (action)
		{
		case LogicalAction.NextScreenTab:
			try
			{
				_owner?.CycleSection(forward: true);
				return;
			}
			catch
			{
				return;
			}
		case LogicalAction.PrevScreenTab:
			try
			{
				_owner?.CycleSection(forward: false);
				return;
			}
			catch
			{
				return;
			}
		case LogicalAction.OpenGemList:
			try
			{
				AccessibilityMgr.OpenGemList();
				return;
			}
			catch
			{
				return;
			}
		}
		int num = -1;
		switch (action)
		{
		case LogicalAction.FireAbility1:
			num = 0;
			break;
		case LogicalAction.FireAbility2:
			num = 1;
			break;
		case LogicalAction.FireAbility3:
			num = 2;
			break;
		case LogicalAction.FireAbility4:
			num = 3;
			break;
		case LogicalAction.FireAbility5:
			num = 4;
			break;
		}
		if (num >= 0)
		{
			try
			{
				AccessibilityMgr.FireAbility(num);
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
