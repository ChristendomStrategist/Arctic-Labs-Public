using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class MultiplayerLobbyBinder : IScreenBinder, IBinderContract
{
	private sealed class LobbyScreen : AccessibleScreen
	{
		private readonly MultiplayerLobbyBinder _owner;

		public LobbyScreen(MultiplayerLobbyBinder owner, SpeechMgr speech, InputMgr input)
			: base("Multiplayer Lobby", speech, input)
		{
			_owner = owner;
		}

		public override void HandleAction(LogicalAction action)
		{
			if (action == LogicalAction.ReadMpStatus)
			{
				_owner.SpeakLobbyStatus();
			}
			else
			{
				base.HandleAction(action);
			}
		}

		public override void HandleText(char ch)
		{
			if (ch == 't' || ch == 'T')
			{
				_owner.SpeakLobbyStatus();
			}
			else
			{
				base.HandleText(ch);
			}
		}
	}

	private AccessibilityCore _core;

	private LobbyScreen _screen;

	private MonoBehaviour _gameScreen;

	private Component _mySlot;

	private Component _oppSlot;

	private Component _statusUi;

	private Component _nameInput;

	private Component _nameBtn;

	private PropertyInfo _nameValueProp;

	private PropertyInfo _nameDefaultProp;

	private PropertyInfo _nameSelectProp;

	private PropertyInfo _nameIsSelProp;

	private string _lastState = "";

	private string _lastSig = "";

	private int _lastMilestone = int.MaxValue;

	private float _leaveAskedAt = -100f;

	private readonly List<object> _tags = new List<object>();

	private static readonly WindowlessLobbyScreen LobbyModel = new WindowlessLobbyScreen();

	private static readonly string[] s_oppStateFields = new string[4] { "readyInfo", "editingInfo", "searchingInfo", "preFriendInfo" };

	private static readonly string[] s_oppStateTexts = new string[4] { "Opponent is ready", "Opponent is editing their plague", "Searching for an opponent", "Waiting for your friend to join" };

	public string TargetTypeName => "MultiplayerLobbyScreen";

	public string[] RequiredGameMembers => new string[28]
	{
		"MultiplayerLobbyScreen.currentUIState", "MultiplayerLobbyScreen.myPlayerSlotUI", "MultiplayerLobbyScreen.opponentPlayerSlotUI", "MultiplayerLobbyScreen.gameModeStatusUI", "MultiplayerLobbyScreen.activeGamesLabel", "LobbyGameModeStatusUI.p1StatusToggle", "LobbyGameModeStatusUI.quickMatchButton", "LobbyGameModeStatusUI.practiceMatchButton", "LobbyGameModeStatusUI.startPracticeGameButton", "LobbyGameModeStatusUI.inviteFriendButton",
		"LobbyGameModeStatusUI.sendInviteButton", "LobbyGameModeStatusUI.cancelSearchButton", "LobbyGameModeStatusUI.quitGameButton", "LobbyGameModeStatusUI.backToMenuButton", "LobbyGameModeStatusUI.gameStatusLabel", "LobbyGameModeStatusUI.gameStatusTimerLabel", "LobbyGameModeStatusUI.difficultyToggles", "LobbyGameModeStatusUI.difficultyTogglesRoot", "LobbyGameModeStatusUI.difficultyStatusLabel", "LobbyGameModeStatusUI.difficultyPresetLabel",
		"LobbyPlayerMySlotUI.diseaseNameInput", "LobbyPlayerMySlotUI.diseaseNameBtn", "LobbyPlayerMySlotUI.editPlagueBtn", "LobbyPlayerBaseSlotUI.headerLabel", "LobbyPlayerOpponentSlotUI.readyInfo", "LobbyPlayerOpponentSlotUI.editingInfo", "LobbyPlayerOpponentSlotUI.searchingInfo", "LobbyPlayerOpponentSlotUI.preFriendInfo"
	};

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_gameScreen = gameScreen;
		_mySlot = GetField<Component>(gameScreen, "myPlayerSlotUI");
		_oppSlot = GetField<Component>(gameScreen, "opponentPlayerSlotUI");
		_statusUi = GetField<Component>(gameScreen, "gameModeStatusUI");
		ResolveNameBox();
		try
		{
			MpLobbyEnterGuard.Arm((gameScreen != null) ? gameScreen.gameObject : null);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		_screen = new LobbyScreen(this, core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		_screen.Context.Bind(new KeyChord(32, shift: false, ctrl: true), LogicalAction.ReadMpStatus);
		_screen.Context.Bind(276, LogicalAction.NudgeLeft);
		_screen.Context.Bind(275, LogicalAction.NudgeRight);
		_screen.BackAction = Back;
		_lastState = ReadStateName();
		_lastSig = "";
		_lastMilestone = int.MaxValue;
		_leaveAskedAt = -100f;
		Rebuild();
		core.SetActiveScreen(_screen);
		core.Output(LobbyModel.StatusLine() + " Up and Down move, Enter chooses, T reads the status, Backspace goes back.", SpeechPriority.UI, null, interrupt: true);
	}

	public void Refresh()
	{
		RebuildInPlace();
	}

	private void Back()
	{
		bool confirmed = Time.realtimeSinceStartup - _leaveAskedAt < 4f;
		_leaveAskedAt = LobbyModel.Back(confirmed) ? (-100f) : Time.realtimeSinceStartup;
	}

	private bool FocusTag(object tag)
	{
		return tag != null && _screen.TryFocusIndex(_tags.IndexOf(tag));
	}

	// True when the row the player was on is still there.
	private bool RebuildInPlace()
	{
		int index = _screen.FocusedIndex;
		object tag = (index >= 0 && index < _tags.Count) ? _tags[index] : null;
		Rebuild();
		if (FocusTag(tag))
		{
			return true;
		}
		FocusTag(LobbyModel.MainTag());
		return false;
	}

	public void Unbind()
	{
		MpLobbyEnterGuard.ScheduleRelease();
		_screen = null;
		_gameScreen = null;
		_core = null;
		_mySlot = null;
		_oppSlot = null;
		_statusUi = null;
		_nameInput = null;
		_nameBtn = null;
		_nameValueProp = null;
		_nameDefaultProp = null;
		_nameSelectProp = null;
		_nameIsSelProp = null;
	}

	public void LobbyTick()
	{
		if (_screen == null || _gameScreen == null)
		{
			return;
		}
		string text = ReadStateName();
		bool moved = text != _lastState;
		_lastState = text;
		int num = ReadTimerSeconds();
		if (num >= 0)
		{
			int num2 = ((num > 30) ? int.MaxValue : ((num > 10) ? 30 : ((num > 5) ? 10 : 5)));
			if (num2 < _lastMilestone && num <= num2)
			{
				_lastMilestone = num2;
				_core.Speech.Speak(num2 + " seconds.", SpeechPriority.UI, "mp-timer");
			}
			if (num > 30)
			{
				_lastMilestone = int.MaxValue;
			}
		}
		string text3 = ComputeSignature();
		if (moved || text3 != _lastSig)
		{
			_lastSig = text3;
			bool kept = RebuildInPlace();
			string said = moved ? LobbyModel.StatusLine() : null;
			if (moved)
			{
				_lastMilestone = int.MaxValue;
			}
			if (!kept && _screen.Current != null)
			{
				said = (said ?? "") + " " + _screen.Current.Label + ".";
			}
			if (!string.IsNullOrEmpty(said))
			{
				_core.Output(said.Trim(), SpeechPriority.UI, "mp-state");
			}
		}
	}

	private bool TryBuildFromModel()
	{
		try
		{
			LobbyModel.Attach(_core);
			LobbyModel.Refresh();
			if (LobbyModel.Count == 0)
			{
				return false;
			}
			foreach (ModelRow row in LobbyModel.Rows)
			{
				ModelRow captured = row;
				_tags.Add(captured.Tag);
				_screen.AddItem(new AccessibleItem(captured.Label, (captured.Commit == null) ? ItemRole.StaticText : ItemRole.Button)
				{
					DescriptionProvider = () => (captured.Detail == null) ? null : captured.Detail(),
					OnActivate = delegate
					{
						if (captured.Commit != null)
						{
							captured.Commit();
						}
					}
				});
			}
			return true;
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			return false;
		}
	}

	internal string ModelStatusLine()
	{
		try
		{
			return LobbyModel.StatusLine();
		}
		catch
		{
			return null;
		}
	}

	private void Rebuild()
	{
		if (_screen != null && !(_gameScreen == null))
		{
			_screen.ClearItems();
			_tags.Clear();
			_lastSig = ComputeSignature();
			if (TryBuildFromModel())
			{
				if (NameGateReason() == null)
				{
					AddDiseaseNameItem();
					_tags.Add("name");
				}
				if (LobbyModel.CanSetDifficulty())
				{
					_screen.AddItem(new AccessibleItem("Difficulty you want", ItemRole.Slider)
					{
						ValueProvider = LobbyModel.MyDifficulty,
						Description = "Left and Right change it. If you and your friend choose differently, the easier one is used.",
						OnLeft = delegate
						{
							LobbyModel.ChangeDifficulty(-1);
						},
						OnRight = delegate
						{
							LobbyModel.ChangeDifficulty(1);
						}
					});
					_tags.Add("difficulty");
				}
				return;
			}
			_tags.Clear();
			AddReadyItem();
			_screen.AddItem(new AccessibleItem("My disease", ItemRole.GroupHeader));
			AddDiseaseNameItem();
			AddButtonItem("Edit plague", _mySlot, "editPlagueBtn");
			_screen.AddItem(new AccessibleItem("Opponent", ItemRole.GroupHeader));
			AddOpponentStateItem();
			EnumerateDifficultyToggles();
			_screen.AddItem(new AccessibleItem("Actions", ItemRole.GroupHeader));
			AddButtonItem("Quick match", _statusUi, "quickMatchButton");
			AddButtonItem("Practice match", _statusUi, "practiceMatchButton");
			AddButtonItem("Start practice game", _statusUi, "startPracticeGameButton");
			AddButtonItem("Invite friend", _statusUi, "inviteFriendButton");
			AddButtonItem("Send invite", _statusUi, "sendInviteButton");
			AddButtonItem("Cancel search", _statusUi, "cancelSearchButton");
			AddButtonItem("Quit game", _statusUi, "quitGameButton");
			AddButtonItem("Back to menu", _statusUi, "backToMenuButton");
			AddStatusLabel("Status", _statusUi, "gameStatusLabel");
		}
	}

	private string ComputeSignature()
	{
		StringBuilder stringBuilder = new StringBuilder(64);
		stringBuilder.Append(ReadStateName());
		stringBuilder.Append(LobbyModel.RowSignature());
		AppendLive(stringBuilder, _statusUi, "p1StatusToggle");
		AppendLive(stringBuilder, _statusUi, "quickMatchButton");
		AppendLive(stringBuilder, _statusUi, "practiceMatchButton");
		AppendLive(stringBuilder, _statusUi, "startPracticeGameButton");
		AppendLive(stringBuilder, _statusUi, "inviteFriendButton");
		AppendLive(stringBuilder, _statusUi, "sendInviteButton");
		AppendLive(stringBuilder, _statusUi, "cancelSearchButton");
		AppendLive(stringBuilder, _statusUi, "quitGameButton");
		AppendLive(stringBuilder, _statusUi, "backToMenuButton");
		AppendLive(stringBuilder, _statusUi, "difficultyTogglesRoot");
		AppendLive(stringBuilder, _mySlot, "editPlagueBtn");
		try
		{
			Component nameInput = _nameInput;
			Behaviour behaviour = (Behaviour)((nameInput is Behaviour) ? nameInput : null);
			stringBuilder.Append((behaviour != null && behaviour.enabled && behaviour.gameObject.activeInHierarchy) ? '1' : '0');
		}
		catch
		{
			stringBuilder.Append('0');
		}
		return stringBuilder.ToString();
	}

	private static void AppendLive(StringBuilder sb, Component owner, string fieldName)
	{
		bool flag = false;
		try
		{
			object obj = (owner?.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))?.GetValue(owner);
			object obj2 = ((obj is GameObject) ? obj : null);
			if (obj2 == null)
			{
				object obj3 = ((obj is Component) ? obj : null);
				obj2 = ((obj3 != null) ? ((Component)obj3).gameObject : null);
			}
			GameObject gameObject = (GameObject)obj2;
			flag = gameObject != null && gameObject.activeInHierarchy;
		}
		catch
		{
		}
		sb.Append(flag ? '1' : '0');
	}

	private void AddReadyItem()
	{
		Component field = GetField<Component>(_statusUi, "p1StatusToggle");
		if (field == null || !field.gameObject.activeInHierarchy)
		{
			return;
		}
		Component captured = field;
		AccessibleItem item = new AccessibleItem("Ready up", ItemRole.Toggle, delegate
		{
			Component component = captured;
			Behaviour behaviour = (Behaviour)((component is Behaviour) ? component : null);
			if (behaviour != null && !behaviour.enabled)
			{
				_core.Speech.Speak("Finish editing your plague first, then ready up.", SpeechPriority.UI, null, interrupt: true);
			}
			else
			{
				bool flag = !ReadToggleValue(captured);
				try
				{
					captured.GetType().GetProperty("value")?.SetValue(captured, flag, null);
				}
				catch
				{
					NguiClick.Click(captured);
				}
				_core.Speech.Speak(flag ? "Ready. Waiting for your opponent." : "Ready cancelled.", SpeechPriority.UI, null, interrupt: true);
			}
		})
		{
			ValueProvider = () => (!ReadToggleValue(captured)) ? "off" : "on",
			Description = "Marks you ready to start. The match begins when both players are ready, or when the lobby countdown runs out."
		};
		_screen.AddItem(item);
	}

	private static bool ReadToggleValue(Component toggle)
	{
		try
		{
			object obj = toggle.GetType().GetProperty("value")?.GetValue(toggle, null);
			bool flag = false;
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
			return (byte)(num & (flag ? 1 : 0)) != 0;
		}
		catch
		{
			return false;
		}
	}

	private string ReadStateName()
	{
		try
		{
			return (_gameScreen?.GetType().GetField("currentUIState", BindingFlags.Instance | BindingFlags.NonPublic))?.GetValue(_gameScreen)?.ToString() ?? "";
		}
		catch
		{
			return "";
		}
	}

	private static string FriendlyState(string state)
	{
		return state switch
		{
			"LobbyEntrance" => "Lobby. Set up your plague, then press Enter on Ready up.", 
			"SearchingForPlayers" => "Searching for an opponent.", 
			"WaitingForFriends" => "Waiting for your friend to join.", 
			"ConnectingToFriend" => "Connecting.", 
			"WaitingToStart" => "Opponent found. Edit your plague, then press Enter on Ready up.", 
			"PlayersReadied" => "Both players ready. Match starting soon.", 
			"StartingGame" => "Match starting now.", 
			"StartingPractice" => "Practice match starting now.", 
			_ => null, 
		};
	}

	private int ReadTimerSeconds()
	{
		try
		{
			object obj = (_statusUi?.GetType().GetField("gameStatusTimerLabel", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))?.GetValue(_statusUi);
			Component component = (Component)((obj is Component) ? obj : null);
			if (component == null || !component.gameObject.activeInHierarchy)
			{
				return -1;
			}
			string text = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
			if (string.IsNullOrEmpty(text))
			{
				return -1;
			}
			int num = 0;
			bool flag = false;
			string text2 = text;
			foreach (char c in text2)
			{
				if (c >= '0' && c <= '9')
				{
					num = num * 10 + (c - 48);
					flag = true;
				}
			}
			return flag ? num : (-1);
		}
		catch
		{
			return -1;
		}
	}

	internal void SpeakLobbyStatus()
	{
		string line = ModelStatusLine();
		if (!string.IsNullOrEmpty(line))
		{
			_core.Output(line, SpeechPriority.UI, null, interrupt: true);
			return;
		}
		StringBuilder stringBuilder = new StringBuilder(192);
		string value = FriendlyState(ReadStateName());
		if (!string.IsNullOrEmpty(value))
		{
			stringBuilder.Append(value);
		}
		int num = ReadTimerSeconds();
		if (num >= 0)
		{
			stringBuilder.Append(' ').Append(num).Append(" seconds on the clock.");
		}
		string value2 = ReadLiveLabel(_oppSlot, "headerLabel");
		if (!string.IsNullOrEmpty(value2))
		{
			stringBuilder.Append(" Opponent: ").Append(value2).Append('.');
		}
		string value3 = OpponentStateText();
		if (!string.IsNullOrEmpty(value3))
		{
			stringBuilder.Append(' ').Append(value3).Append('.');
		}
		string value4 = ReadLiveLabel(_statusUi, "difficultyStatusLabel");
		if (string.IsNullOrEmpty(value4))
		{
			value4 = ReadLiveLabel(_statusUi, "difficultyPresetLabel");
		}
		if (!string.IsNullOrEmpty(value4))
		{
			stringBuilder.Append(" Difficulty: ").Append(value4).Append('.');
		}
		string value5 = ReadLiveLabel(_statusUi, "gameStatusLabel");
		if (!string.IsNullOrEmpty(value5))
		{
			stringBuilder.Append(' ').Append(value5).Append('.');
		}
		string value6 = ReadLiveLabel(_gameScreen, "activeGamesLabel");
		if (!string.IsNullOrEmpty(value6))
		{
			stringBuilder.Append(' ').Append(value6).Append('.');
		}
		if (stringBuilder.Length == 0)
		{
			stringBuilder.Append("Lobby status unavailable.");
		}
		_core.Speech.Speak(stringBuilder.ToString(), SpeechPriority.UI, null, interrupt: true);
	}

	private static string ReadLiveLabel(Component owner, string fieldName)
	{
		try
		{
			object obj = (owner?.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))?.GetValue(owner);
			Component component = (Component)((obj is Component) ? obj : null);
			if (component == null || !component.gameObject.activeInHierarchy)
			{
				return null;
			}
			string text = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
			return string.IsNullOrEmpty(text) ? null : text.Trim();
		}
		catch
		{
			return null;
		}
	}

	private string OpponentStateText()
	{
		try
		{
			Component oppSlot = _oppSlot;
			if (oppSlot == null)
			{
				return "";
			}
			Type type = oppSlot.GetType();
			for (int i = 0; i < s_oppStateFields.Length; i++)
			{
				object obj = type.GetField(s_oppStateFields[i], BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(oppSlot);
				GameObject gameObject = (GameObject)((obj is GameObject) ? obj : null);
				if (gameObject != null && gameObject.activeInHierarchy)
				{
					return s_oppStateTexts[i];
				}
			}
		}
		catch
		{
		}
		return "";
	}

	private void AddOpponentStateItem()
	{
		if (!(_oppSlot == null))
		{
			_screen.AddItem(new AccessibleItem("Opponent status", ItemRole.StaticText)
			{
				ValueProvider = OpponentStateText
			});
		}
	}

	private void EnumerateDifficultyToggles()
	{
		if (_statusUi == null)
		{
			return;
		}
		GameObject field = GetField<GameObject>(_statusUi, "difficultyTogglesRoot");
		if (field != null && !field.activeInHierarchy)
		{
			return;
		}
		Array field2 = GetField<Array>(_statusUi, "difficultyToggles");
		if (field2 == null || field2.Length == 0)
		{
			return;
		}
		_screen.AddItem(new AccessibleItem("Difficulty", ItemRole.GroupHeader));
		for (int i = 0; i < field2.Length; i++)
		{
			object value = field2.GetValue(i);
			Component component = (Component)((value is Component) ? value : null);
			if (component == null || !component.gameObject.activeInHierarchy)
			{
				continue;
			}
			string label = FindFirstActiveLabel(component.transform) ?? ("Difficulty " + (i + 1));
			Component captured = component;
			AccessibleItem item = new AccessibleItem(label, ItemRole.Button, delegate
			{
				try
				{
					PropertyInfo property = captured.GetType().GetProperty("value");
					if (property != null)
					{
						property.SetValue(captured, true, null);
						Rebuild();
						return;
					}
				}
				catch
				{
				}
				NguiClick.Click(captured);
				Rebuild();
			})
			{
				ValueProvider = delegate
				{
					try
					{
						object obj2 = captured.GetType().GetProperty("value")?.GetValue(captured, null);
						bool flag = false;
						int num;
						if (obj2 is bool)
						{
							flag = (bool)obj2;
							num = 1;
						}
						else
						{
							num = 0;
						}
						return (((uint)num & (flag ? 1u : 0u)) != 0) ? "selected" : null;
					}
					catch
					{
						return (string)null;
					}
				}
			};
			_screen.AddItem(item);
		}
	}

	private void AddStatusLabel(string display, Component owner, string fieldName)
	{
		if (owner == null)
		{
			return;
		}
		FieldInfo f = owner.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		if (f == null)
		{
			return;
		}
		_screen.AddItem(new AccessibleItem(display, ItemRole.StaticText)
		{
			ValueProvider = delegate
			{
				try
				{
					object value = f.GetValue(owner);
					Component component = (Component)((value is Component) ? value : null);
					if (component == null)
					{
						return "";
					}
					if (!component.gameObject.activeInHierarchy)
					{
						return "";
					}
					return (component.GetType().GetProperty("text")?.GetValue(component, null) as string) ?? "";
				}
				catch
				{
					return "";
				}
			}
		});
	}

	private void ResolveNameBox()
	{
		_nameInput = GetField<Component>(_mySlot, "diseaseNameInput");
		_nameBtn = GetField<Component>(_mySlot, "diseaseNameBtn");
		_nameValueProp = (_nameDefaultProp = (_nameSelectProp = (_nameIsSelProp = null)));
		if (_nameInput == null)
		{
			return;
		}
		try
		{
			Type type = _nameInput.GetType();
			_nameValueProp = type.GetProperty("value");
			_nameDefaultProp = type.GetProperty("defaultText");
			_nameSelectProp = type.GetProperty("selected");
			_nameIsSelProp = type.GetProperty("isSelected");
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private string NameGateReason()
	{
		if (_nameInput == null)
		{
			return "the name box is not on this screen";
		}
		switch (ReadStateName())
		{
		case "LobbyEntrance":
		case "Init":
			return "start looking for a match first";
		case "PlayersReadied":
		case "StartingGame":
			return "your plague is locked in, the match is starting";
		default:
			try
			{
				Component nameInput = _nameInput;
				Behaviour behaviour = (Behaviour)((nameInput is Behaviour) ? nameInput : null);
				if (behaviour != null && !behaviour.enabled)
				{
					return "the game has locked the name box";
				}
				if (!_nameInput.gameObject.activeInHierarchy)
				{
					return "the name box is not on screen yet";
				}
			}
			catch
			{
			}
			return null;
		}
	}

	private string TypedDiseaseName()
	{
		try
		{
			if (_nameInput == null || _nameValueProp == null)
			{
				return null;
			}
			string text = _nameValueProp.GetValue(_nameInput, null) as string;
			if (string.IsNullOrEmpty(text))
			{
				return null;
			}
			string text2 = _nameDefaultProp?.GetValue(_nameInput, null) as string;
			if (!string.IsNullOrEmpty(text2) && string.Equals(text.Trim(), text2.Trim(), StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}
			return text.Trim();
		}
		catch
		{
			return null;
		}
	}

	private bool NameBoxHasFocus()
	{
		try
		{
			if (_nameInput == null || _nameIsSelProp == null)
			{
				return false;
			}
			object value = _nameIsSelProp.GetValue(_nameInput, null);
			bool flag = false;
			int num;
			if (value is bool)
			{
				flag = (bool)value;
				num = 1;
			}
			else
			{
				num = 0;
			}
			return (byte)(num & (flag ? 1 : 0)) != 0;
		}
		catch
		{
			return false;
		}
	}

	private void AddDiseaseNameItem()
	{
		string text = NameGateReason();
		_screen.AddItem(new AccessibleItem((text == null) ? "Disease name" : ("Disease name, unavailable, " + text), ItemRole.TextInput)
		{
			ValueProvider = () => TypedDiseaseName() ?? "not named yet",
			Description = "Press Enter to start typing your plague's name, then press Enter again to finish. Until you name it, the game uses a default name.",
			OnActivate = FocusDiseaseName
		});
	}

	private void FocusDiseaseName()
	{
		string text = NameGateReason();
		if (text != null)
		{
			_core.Speech.Speak("The disease name cannot be changed right now: " + text + ".", SpeechPriority.UI, null, interrupt: true);
			return;
		}
		try
		{
			_nameSelectProp?.SetValue(_nameInput, true, null);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		if (!NameBoxHasFocus())
		{
			try
			{
				_nameInput.SendMessage("OnSelect", true, SendMessageOptions.DontRequireReceiver);
			}
			catch (Exception e2)
			{
				AccessibilityUtils.LogFatalError(e2);
			}
		}
		if (!NameBoxHasFocus() && _nameBtn != null)
		{
			try
			{
				NguiClick.Click(_nameBtn);
			}
			catch (Exception e3)
			{
				AccessibilityUtils.LogFatalError(e3);
			}
		}
		if (!NameBoxHasFocus())
		{
			_core.Speech.Speak("The name box would not take focus. Your plague will use its default name.", SpeechPriority.UI, null, interrupt: true);
			return;
		}
		try
		{
			UnityEngine.Input.ResetInputAxes();
		}
		catch
		{
		}
		string text2 = TypedDiseaseName();
		_core.Speech.Speak("Editing the disease name. " + ((text2 == null) ? "Not named yet. " : ("Currently " + text2 + ". ")) + "Type the name, then press Enter to finish.", SpeechPriority.UI, null, interrupt: true);
	}

	private void AddButtonItem(string label, Component owner, string fieldName)
	{
		if (owner == null)
		{
			return;
		}
		Component btn = null;
		ref Component reference = ref btn;
		object obj = owner.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(owner);
		reference = (Component)((obj is Component) ? obj : null);
		if (!(btn == null) && btn.gameObject.activeInHierarchy)
		{
			_screen.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
			{
				NguiClick.Click(btn);
			}));
		}
	}

	private static T GetField<T>(object owner, string fieldName) where T : class
	{
		if (owner == null)
		{
			return null;
		}
		try
		{
			return owner.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(owner) as T;
		}
		catch
		{
			return null;
		}
	}

	private static string FindFirstActiveLabel(Transform root)
	{
		if (root == null)
		{
			return null;
		}
		Stack<Transform> stack = new Stack<Transform>();
		stack.Push(root);
		while (stack.Count > 0)
		{
			Transform transform = stack.Pop();
			if (!transform.gameObject.activeInHierarchy)
			{
				continue;
			}
			Component[] components = transform.GetComponents<Component>();
			foreach (Component component in components)
			{
				if (component == null || component.GetType().Name != "UILabel")
				{
					continue;
				}
				try
				{
					string text = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
					if (!string.IsNullOrEmpty(text) && text.Trim().Length > 1)
					{
						return text.Trim();
					}
				}
				catch
				{
				}
			}
			for (int j = 0; j < transform.childCount; j++)
			{
				stack.Push(transform.GetChild(j));
			}
		}
		return null;
	}
}
