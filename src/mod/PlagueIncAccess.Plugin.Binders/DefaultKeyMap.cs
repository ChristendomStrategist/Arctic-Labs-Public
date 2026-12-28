using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

internal static class DefaultKeyMap
{
	public static void Apply(AccessibleScreen s, MonoBehaviour gameScreen = null, bool tabCyclesGroups = false, bool horizontalArrows = false)
	{
		InputContext context = s.Context;
		context.Bind(273, LogicalAction.MovePrev);
		context.Bind(274, LogicalAction.MoveNext);
		if (horizontalArrows)
		{
			context.Bind(276, LogicalAction.MovePrev);
			context.Bind(275, LogicalAction.MoveNext);
		}
		context.Bind(278, LogicalAction.MoveFirst);
		context.Bind(279, LogicalAction.MoveLast);
		context.Bind(9, tabCyclesGroups ? LogicalAction.NextGroup : LogicalAction.MoveNext);
		context.BindShift(9, (!tabCyclesGroups) ? LogicalAction.MovePrev : LogicalAction.PrevGroup);
		context.Bind(new KeyChord(9, shift: false, ctrl: true), LogicalAction.NextScreenTab);
		context.Bind(new KeyChord(9, shift: true, ctrl: true), LogicalAction.PrevScreenTab);
		context.Bind(13, LogicalAction.Activate);
		context.Bind(271, LogicalAction.Activate);
		context.Bind(32, LogicalAction.ReadContext);
		context.BindShift(32, LogicalAction.ReadCurrent);
		context.Bind(8, LogicalAction.Back);
		context.BindShift(273, LogicalAction.ReadCurrent);
		context.BindShift(274, LogicalAction.ReadContext);
		context.Bind(292, LogicalAction.ToggleHelp);
		context.Bind(306, LogicalAction.SilenceSpeech);
		context.Bind(305, LogicalAction.SilenceSpeech);
		if (gameScreen != null && s.BackAction == null)
		{
			s.BackAction = GsBack.ResolveBack(gameScreen) ?? BackButtonHelper.ResolveClickBack(gameScreen);
		}
	}
}
