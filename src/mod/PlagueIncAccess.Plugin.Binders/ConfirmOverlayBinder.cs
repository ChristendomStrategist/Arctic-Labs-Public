using System;
using System.Collections.Generic;
using Accessibility;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class ConfirmOverlayBinder : IScreenBinder, IBinderContract
{
	private sealed class Choice
	{
		public Component Button;

		public string Label;
	}

	private readonly string _typeName;

	private AccessibleScreen _screen;

	private MonoBehaviour _overlay;

	private AccessibilityCore _core;

	private CActionMgrGuard _guard;

	private bool _pushed;

	public string TargetTypeName => _typeName;

	public string[] RequiredGameMembers => new string[6] { "CConfirmOverlay.buttonA", "CConfirmOverlay.buttonB", "CConfirmOverlay.buttonAText", "CConfirmOverlay.buttonBText", "CConfirmOverlay.msgTitle", "CConfirmOverlay.msgText" };

	public ConfirmOverlayBinder(string typeName = "CConfirmOverlay")
	{
		_typeName = typeName;
	}

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_overlay = gameScreen;
		_guard = new CActionMgrGuard();
		_guard.Detach(new string[3] { "INPUT_CONTINUE", "SC_INPUT_EVOLVE", "INPUT_ACCEPT" }, gameScreen.gameObject);
		_screen = new AccessibleScreen("Dialog", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen);
		Build();
		_pushed = AccessibilityMgr.OverlayStackEnabled;
		if (_pushed)
		{
			core.PushOverlayScreen(_screen);
		}
		else
		{
			core.SetActiveScreen(_screen);
		}
		// Some dialogs fill in names and numbers just after they appear, so read it a frame later.
		AccessibleScreen bound = _screen;
		AccessibilityHost.RunNextFrame(delegate
		{
			if (_screen == bound && _screen != null && _overlay != null)
			{
				Announce(Build());
			}
		});
	}

	public void Unbind()
	{
		_guard?.Restore();
		_guard = null;
		if (_pushed && _screen != null)
		{
			_core?.PopOverlayScreen(_screen);
		}
		_pushed = false;
		_screen = null;
		_overlay = null;
		_core = null;
	}

	public void Refresh()
	{
		if (_screen != null && _overlay != null)
		{
			int focused = _screen.FocusedIndex;
			Build();
			_screen.TryFocusIndex(focused);
		}
	}

	private string Message()
	{
		string title = ReadLabel("msgTitle");
		string text = ReadLabel("msgText");
		return string.IsNullOrEmpty(title) ? text : (string.IsNullOrEmpty(text) ? title : (title.TrimEnd('.', ' ') + ". " + text));
	}

	private List<Choice> Build()
	{
		_screen.ClearItems();
		string message = Message();
		if (!string.IsNullOrEmpty(message))
		{
			_screen.AddItem(new AccessibleItem(message, ItemRole.StaticText));
		}
		List<Choice> choices = new List<Choice>();
		AddChoice(choices, "buttonA", "buttonAText", "No");
		AddChoice(choices, "buttonB", "buttonBText", "Yes");
		foreach (Choice choice in choices)
		{
			Choice captured = choice;
			_screen.AddItem(new AccessibleItem(captured.Label, ItemRole.Button, delegate
			{
				Click(captured);
			}));
		}
		// The first button is always the harmless one, and a lone button is the way out.
		_screen.BackAction = ((choices.Count == 0) ? null : (Action)delegate
		{
			Click(choices[0]);
		});
		if (choices.Count == 1)
		{
			// Enter answers a message with one button without having to find the button first.
			_screen.TryFocusLabel(choices[0].Label);
		}
		return choices;
	}

	// A dialog without a use for one of its two buttons hides it and labels it "unset".
	private void AddChoice(List<Choice> choices, string buttonField, string labelField, string fallback)
	{
		Component button = ReflCache.ReadMember(_overlay, buttonField) as Component;
		if (button == null || !button.gameObject.activeSelf)
		{
			return;
		}
		string label = ReadLabel(labelField);
		choices.Add(new Choice
		{
			Button = button,
			Label = (string.IsNullOrEmpty(label) || label == "unset") ? fallback : label
		});
	}

	private void Announce(List<Choice> choices)
	{
		string message = (Message() ?? "").TrimEnd();
		if (message.Length > 0 && ".!?".IndexOf(message[message.Length - 1]) < 0)
		{
			message += ".";
		}
		string hint = choices.Count switch
		{
			0 => "", 
			1 => " Press Enter for " + choices[0].Label + ".", 
			_ => " " + choices[0].Label + " or " + choices[1].Label + ". Arrow keys choose, Enter confirms, Backspace is " + choices[0].Label + "."
		};
		_core.Output(message + hint, SpeechPriority.Critical, null, interrupt: true);
		PIALog.Info("ConfirmOverlayBinder: " + _typeName + " with " + choices.Count + " button(s)." + hint);
	}

	private void Click(Choice choice)
	{
		PIALog.Info("ConfirmOverlayBinder: clicked " + choice.Label);
		NguiClick.Click(choice.Button);
	}

	private string ReadLabel(string fieldName)
	{
		string text = ReflCache.ReadMember(ReflCache.ReadMember(_overlay, fieldName), "text") as string;
		return string.IsNullOrEmpty(text) ? null : text.Trim();
	}
}
