using System.Reflection;
using Accessibility;
using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class MultiplayerGameModeBinder : IScreenBinder, IBinderContract
{
	private sealed class ModeScreen : AccessibleScreen
	{
		public ModeScreen(SpeechMgr speech, InputMgr input)
			: base("Multiplayer", speech, input)
		{
		}

		public override void HandleAction(LogicalAction action)
		{
			if ((action == LogicalAction.NudgeLeft || action == LogicalAction.NudgeRight) && base.Current == null)
			{
				TryFocusLabel("Game mode");
			}
			base.HandleAction(action);
		}
	}

	private static readonly string[] s_modeLabels = new string[3] { "Versus", "Co-op", "How to play" };

	private static readonly string[] s_modeFields = new string[3] { "quickMatch", "coop", "howToPlay" };

	private AccessibilityCore _core;

	private AccessibleScreen _screen;

	private MonoBehaviour _gameScreen;

	private int _modeIndex;

	public string TargetTypeName => "MultiplayerGameModeScreen";

	public string[] RequiredGameMembers => new string[8] { "MultiplayerGameModeScreen.quickMatch", "MultiplayerGameModeScreen.coop", "MultiplayerGameModeScreen.howToPlay", "MultiplayerGameModeScreen.play", "MultiplayerGameModeScreen.next", "MultiplayerGameModeScreen.back", "MultiplayerGameModeScreen.gameModeTitle", "MultiplayerGameModeScreen.gameModeText" };

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_gameScreen = gameScreen;
		_screen = new ModeScreen(core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		_screen.Context.Bind(276, LogicalAction.NudgeLeft);
		_screen.Context.Bind(275, LogicalAction.NudgeRight);
		Rebuild();
		core.SetActiveScreen(_screen);
		core.Output("Multiplayer. Left and Right choose versus, co-op or how to play, Enter opens it, Space reads the details. You can practise versus against the computer.", SpeechPriority.UI, null, interrupt: true);
	}

	public void Refresh()
	{
		Rebuild();
	}

	public void Unbind()
	{
		_screen = null;
		_gameScreen = null;
		_core = null;
	}

	private void Rebuild()
	{
		if (_screen != null && !(_gameScreen == null))
		{
			_screen.ClearItems();
			SyncModeIndexFromGame();
			AccessibleItem item = new AccessibleItem("Game mode", ItemRole.Slider, ClickPlay)
			{
				ValueProvider = () => s_modeLabels[_modeIndex],
				OnLeft = delegate
				{
					CycleMode(-1);
				},
				OnRight = delegate
				{
					CycleMode(1);
				},
				DescriptionProvider = ReadModeDetails,
				Description = "Left and Right arrows change the mode. Enter starts it."
			};
			_screen.AddItem(item);
			AddButton("Play", "play");
			AddButton("Back", "back");
		}
	}

	private void SyncModeIndexFromGame()
	{
		bool flag = false;
		for (int i = 0; i < s_modeFields.Length; i++)
		{
			Component componentField = GetComponentField(s_modeFields[i]);
			if (componentField == null)
			{
				continue;
			}
			try
			{
				object obj = componentField.GetType().GetProperty("value")?.GetValue(componentField, null);
				int num;
				if (obj is bool)
				{
					flag = (bool)obj;
					num = 1;
				}
				else
				{
					num = 0;
				}
				if (((uint)num & (flag ? 1u : 0u)) != 0)
				{
					_modeIndex = i;
					break;
				}
			}
			catch
			{
			}
		}
	}

	private void CycleMode(int dir)
	{
		int num = _modeIndex + dir;
		if (num < 0 || num >= s_modeFields.Length)
		{
			return;
		}
		_modeIndex = num;
		Component componentField = GetComponentField(s_modeFields[_modeIndex]);
		if (componentField != null)
		{
			try
			{
				componentField.GetType().GetProperty("value")?.SetValue(componentField, true, null);
			}
			catch
			{
			}
		}
		AccessibilityHost.RunNextFrame(delegate
		{
			SpeechMgr speechMgr = _core?.Speech;
			if (speechMgr != null)
			{
				string text = ReadModeDetails();
				if (!string.IsNullOrEmpty(text))
				{
					speechMgr.Speak(text, SpeechPriority.UI, "mp-mode");
				}
			}
		});
	}

	private void ClickPlay()
	{
		Component componentField = GetComponentField("play");
		if (componentField != null && componentField.gameObject.activeInHierarchy)
		{
			NguiClick.Click(componentField);
			return;
		}
		Component componentField2 = GetComponentField("next");
		if (componentField2 != null && componentField2.gameObject.activeInHierarchy)
		{
			NguiClick.Click(componentField2);
		}
		else
		{
			_core?.Speech.Speak("Play is not available yet.", SpeechPriority.UI, null, interrupt: true);
		}
	}

	private string ReadModeDetails()
	{
		string text = ReadLabelText("gameModeTitle");
		string text2 = ReadLabelText("gameModeText");
		if (string.IsNullOrEmpty(text))
		{
			return text2 ?? "";
		}
		if (!string.IsNullOrEmpty(text2))
		{
			return text + ". " + text2;
		}
		return text;
	}

	private string ReadLabelText(string fieldName)
	{
		try
		{
			Component componentField = GetComponentField(fieldName);
			return componentField?.GetType().GetProperty("text")?.GetValue(componentField, null) as string;
		}
		catch
		{
			return null;
		}
	}

	private Component GetComponentField(string fieldName)
	{
		try
		{
			object obj = _gameScreen.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen);
			return (Component)((obj is Component) ? obj : null);
		}
		catch
		{
			return null;
		}
	}

	private void AddButton(string label, string fieldName)
	{
		Component btn = GetComponentField(fieldName);
		if (!(btn == null) && btn.gameObject.activeInHierarchy)
		{
			_screen.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
			{
				NguiClick.Click(btn);
			}));
		}
	}
}
