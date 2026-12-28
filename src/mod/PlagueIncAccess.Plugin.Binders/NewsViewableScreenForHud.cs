using System;
using Accessibility;
using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;

namespace PlagueIncAccess.Plugin.Binders;

internal sealed class NewsViewableScreenForHud : AccessibleScreen
{
	private readonly Action<bool> _cycleSection;

	private readonly Action<bool> _cycleFilter;

	private readonly Action _keepListCurrent;

	public NewsViewableScreenForHud(string name, SpeechMgr speech, InputMgr input, Action<bool> cycleSection, Action<bool> cycleFilter = null, Action keepListCurrent = null)
		: base(name, speech, input)
	{
		_cycleSection = cycleSection;
		_cycleFilter = cycleFilter;
		_keepListCurrent = keepListCurrent;
	}

	public override void HandleAction(LogicalAction action)
	{
		_keepListCurrent?.Invoke();
		Handle(action);
		_keepListCurrent?.Invoke();
	}

	private void Handle(LogicalAction action)
	{
		switch (action)
		{
		case LogicalAction.NextScreenTab:
			try
			{
				_cycleSection?.Invoke(obj: true);
				return;
			}
			catch
			{
				return;
			}
		case LogicalAction.PrevScreenTab:
			try
			{
				_cycleSection?.Invoke(obj: false);
				return;
			}
			catch
			{
				return;
			}
		case LogicalAction.NudgeRight:
			try
			{
				_cycleFilter?.Invoke(obj: true);
				return;
			}
			catch
			{
				return;
			}
		case LogicalAction.NudgeLeft:
			try
			{
				_cycleFilter?.Invoke(obj: false);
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
		case LogicalAction.DescribeArmedAbility:
			try
			{
				AbilityTargeting.Describe();
				return;
			}
			catch
			{
				return;
			}
		case LogicalAction.CancelArmedAbility:
			try
			{
				AbilityTargeting.Cancel();
				return;
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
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
			catch (Exception e2)
			{
				AccessibilityUtils.LogFatalError(e2);
				return;
			}
		}
		base.HandleAction(action);
	}
}
