using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Plugin.Binders;
using UnityEngine;

namespace PlagueIncAccess.Windowless;

public sealed class WindowlessLobbyScreen : WindowlessScreen
{
	private struct Gate
	{
		public bool Ok;

		public string Reason;

		public static Gate Yes()
		{
			Gate result = default(Gate);
			result.Ok = true;
			result.Reason = null;
			return result;
		}

		public static Gate No(string why)
		{
			Gate result = default(Gate);
			result.Ok = false;
			result.Reason = why;
			return result;
		}
	}

	private sealed class LobbyAction
	{
		public Func<string> Label;

		public string What;

		public Func<Gate> Available;

		public Action Run;
	}

	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private const BindingFlags SF = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private static readonly string TagPhase = "lobby.row.phase";

	private static readonly string TagMe = "lobby.row.me";

	private static readonly string TagOpponent = "lobby.row.opponent";

	private static readonly string TagSettings = "lobby.row.settings";

	private const string SInit = "Init";

	private const string SEntrance = "LobbyEntrance";

	private const string SSearching = "SearchingForPlayers";

	private const string SWaitFriends = "WaitingForFriends";

	private const string SConnecting = "ConnectingToFriend";

	private const string SWaitStart = "WaitingToStart";

	private const string SBothReady = "PlayersReadied";

	private const string SStarting = "StartingGame";

	private const string SPractice = "StartingPractice";

	private readonly List<LobbyAction> _actions = new List<LobbyAction>();

	private const string ReadyHandlerName = "<InitUIHandlers>b__112_16";

	public override string Title => "Multiplayer lobby";

	public WindowlessLobbyScreen()
	{
		_actions.Add(new LobbyAction
		{
			Label = () => (!MeReady()) ? "Ready up" : "Cancel ready",
			What = "Tells your opponent you are ready. The match begins once both of you are ready, or when the lobby countdown runs out and readies you automatically.",
			Available = ReadyGate,
			Run = CommitReady
		});
		_actions.Add(new LobbyAction
		{
			Label = () => "Start the match",
			What = "Starts a practice match against the computer. In a match against a real player there is no start button: the game begins by itself once both of you are ready.",
			Available = delegate
			{
				switch (Phase())
				{
				case "StartingPractice":
					return Gate.Yes();
				case "WaitingToStart":
					return Gate.No("the match starts by itself once both players are ready");
				case "LobbyEntrance":
				case "Init":
					return Gate.No("you are not in a match yet");
				default:
					return Gate.No("waiting for an opponent");
				case "PlayersReadied":
				case "StartingGame":
					return Gate.No("the match is already starting");
				}
			},
			Run = delegate
			{
				InvokeOnLobby("StartPracticeMatch");
			}
		});
		_actions.Add(new LobbyAction
		{
			Label = () => "Find a quick match",
			What = "Searches for a random opponent of a similar rating.",
			Available = () => LiveOnly("LobbyEntrance", "you are already in a match"),
			Run = delegate
			{
				InvokeOnLobby("PressQuickMatch");
			}
		});
		_actions.Add(new LobbyAction
		{
			Label = () => "Invite a friend",
			What = "Creates a private lobby and lets you invite a Steam friend.",
			Available = () => LiveOnly("LobbyEntrance", "you are already in a match"),
			Run = delegate
			{
				InvokeOnLobby("InviteFriend");
			}
		});
		_actions.Add(new LobbyAction
		{
			Label = () => "Send the Steam invite",
			What = "Opens the Steam overlay so you can pick which friend to invite to this lobby.",
			Available = delegate
			{
				if (Phase() != "WaitingForFriends")
				{
					return Gate.No("choose Invite a friend first");
				}
				bool? flag = LobbyIsOwner();
				return (!flag.HasValue || flag.Value) ? Gate.Yes() : Gate.No("only the player who created the lobby can invite");
			},
			Run = delegate
			{
				InvokeOnLobby("ShowInviteDialogue");
			}
		});
		_actions.Add(new LobbyAction
		{
			Label = () => "Practice against the computer",
			What = "Sets up an offline practice match against an AI plague. Nothing is sent over the network and your rating is not affected.",
			Available = delegate
			{
				if (Phase() != "LobbyEntrance")
				{
					return Gate.No("you are already in a match");
				}
				return (!IsCoop()) ? Gate.Yes() : Gate.No("co-op has no practice mode");
			},
			Run = delegate
			{
				InvokeOnLobby("ClickPracticeMatch");
			}
		});
		_actions.Add(new LobbyAction
		{
			Label = () => "Edit my plague",
			What = "Opens the plague editor to choose your disease type and your three genes. Leave it again with Finish and close, or with Backspace.",
			Available = delegate
			{
				if (PlagueEditorOpen())
				{
					return Gate.No("the editor is already open");
				}
				switch (Phase())
				{
				case "PlayersReadied":
				case "StartingGame":
					return Gate.No("your plague is locked in, the match is starting");
				default:
					return Gate.Yes();
				case "LobbyEntrance":
				case "Init":
					return Gate.No("start looking for a match first");
				}
			},
			Run = delegate
			{
				InvokeOnLobby("EditPlague");
			}
		});
		_actions.Add(new LobbyAction
		{
			Label = () => "Finish editing my plague",
			What = "Closes the plague editor and saves your choices. You cannot ready up until the editor is closed.",
			Available = () => (!PlagueEditorOpen()) ? Gate.No("the plague editor is not open") : Gate.Yes(),
			Run = delegate
			{
				InvokeOnLobby("FinishEditPlague");
			}
		});
		_actions.Add(new LobbyAction
		{
			Label = () => (!(Phase() == "SearchingForPlayers") && !(Phase() == "WaitingForFriends")) ? "Leave the match" : "Stop searching",
			What = "Disconnects from this lobby and returns you to the multiplayer entry screen.",
			Available = () => Phase() switch
			{
				"LobbyEntrance" => Gate.No("you are not in a match, use Back to leave multiplayer"), 
				"Init" => Gate.No("the lobby is still starting up"), 
				"StartingGame" => Gate.No("the match has already started"), 
				_ => Gate.Yes(), 
			},
			Run = delegate
			{
				InvokeOnLobby("CancelFromLobby");
			}
		});
		_actions.Add(new LobbyAction
		{
			Label = () => "Back to the multiplayer menu",
			What = "Leaves the lobby entirely and returns to the versus and co-op chooser.",
			Available = () => LiveOnly("LobbyEntrance", "leave the match first"),
			Run = delegate
			{
				InvokeOnLobby("PressGoBack");
			}
		});
	}

	protected override void BuildRows(List<ModelRow> rows)
	{
		rows.Add(new ModelRow
		{
			Label = PhaseRowLabel(),
			Tag = TagPhase,
			Group = "Lobby",
			Detail = StatusLine
		});
		foreach (LobbyAction action in _actions)
		{
			LobbyAction a = action;
			Gate gate = Evaluate(a);
			// Only what can be done now is listed. Ready stays while a match is being set up, and says
			// why when it is not available, because it is the one everybody looks for.
			if (!gate.Ok && !(a.Run == (Action)CommitReady && InMatchSetup()))
			{
				continue;
			}
			string text = SafeLabel(a);
			rows.Add(new ModelRow
			{
				Label = (gate.Ok ? text : (text + ", unavailable, " + (gate.Reason ?? "not available right now"))),
				Tag = a,
				Group = "Actions",
				Detail = () => Describe(a),
				Commit = delegate
				{
					Commit(a);
				}
			});
		}
		rows.Add(new ModelRow
		{
			Label = MeRowLabel(),
			Tag = TagMe,
			Group = "Players",
			Detail = MeDetail
		});
		rows.Add(new ModelRow
		{
			Label = OpponentRowLabel(),
			Tag = TagOpponent,
			Group = "Players",
			Detail = OpponentDetail
		});
		rows.Add(new ModelRow
		{
			Label = SettingsRowLabel(),
			Tag = TagSettings,
			Group = "Match",
			Detail = SettingsDetail
		});
	}

	// The row the player most likely wants when the lobby moves on.
	public object MainTag()
	{
		foreach (ModelRow row in Rows)
		{
			if (row.Tag is LobbyAction)
			{
				return row.Tag;
			}
		}
		return TagPhase;
	}

	// Who is here and who is ready, so the rows are rebuilt as that changes. Not the countdown.
	public string RowSignature()
	{
		return MeRowLabel() + OpponentRowLabel() + SettingsRowLabel();
	}

	private bool InMatchSetup()
	{
		string phase = Phase();
		return !IsAiGame() && (phase == "WaitingToStart" || phase == "PlayersReadied");
	}

	// Backspace undoes one step: the editor, then the match, then the lobby itself.
	public bool Back(bool confirmed)
	{
		if (PlagueEditorOpen())
		{
			InvokeOnLobby("FinishEditPlague");
			return true;
		}
		switch (Phase())
		{
		case "LobbyEntrance":
		case "Init":
			InvokeOnLobby("PressGoBack");
			return true;
		case "StartingGame":
			Say("The match is already starting.", interrupt: true);
			return true;
		case "WaitingToStart":
		case "PlayersReadied":
			if (!confirmed)
			{
				Say("Press Backspace again to leave this match.", interrupt: true);
				return false;
			}
			break;
		}
		InvokeOnLobby("CancelFromLobby");
		return true;
	}

	public bool CanSetDifficulty()
	{
		if (!IsCoop() || PlagueEditorOpen() || (!IsAiGame() && FriendModeName() == "public match"))
		{
			return false;
		}
		switch (Phase())
		{
		case "WaitingForFriends":
		case "ConnectingToFriend":
		case "WaitingToStart":
		case "StartingPractice":
			return true;
		default:
			return false;
		}
	}

	public string MyDifficulty()
	{
		return GameDifficulty(Int(Lobby(), "p1Difficulty"));
	}

	public void ChangeDifficulty(int step)
	{
		int wanted = Math.Max(0, Math.Min(2, Int(Lobby(), "p1Difficulty") + step));
		if (Get(Get(Lobby(), "gameModeStatusUI"), "difficultyToggles") is Array toggles && wanted < toggles.Length)
		{
			object toggle = Get(toggles.GetValue(wanted), "mainToggle");
			toggle?.GetType().GetProperty("value")?.SetValue(toggle, true, null);
		}
	}

	private static string GameDifficulty(int level)
	{
		string text = GameRef.Clean(ReflCache.Method(TypeCache.Resolve("CGameManager"), "GetDifficultyLocalisedString", 2)?.Invoke(null, new object[2] { level, false }) as string);
		return string.IsNullOrEmpty(text) ? ("difficulty " + level) : text;
	}

	public string StatusLine()
	{
		StringBuilder stringBuilder = new StringBuilder(224);
		try
		{
			if (Lobby() == null)
			{
				return "The multiplayer lobby is not open.";
			}
			stringBuilder.Append(PhaseSentence());
			// Before looking for a match there is nobody to talk about.
			if (Phase() == "LobbyEntrance" || Phase() == "Init")
			{
				return stringBuilder.Append(IsCoop() ? " Co-op." : " Versus.").ToString();
			}
			string value = OpponentName();
			if (string.IsNullOrEmpty(value))
			{
				stringBuilder.Append(" No opponent yet.");
			}
			else if (ReadyIsMeaningful())
			{
				stringBuilder.Append(" Opponent ").Append(value).Append(", ");
				stringBuilder.Append(OppReady() ? "ready." : "not ready.");
			}
			else
			{
				stringBuilder.Append(" Opponent ").Append(value).Append('.');
			}
			if (ReadyIsMeaningful())
			{
				stringBuilder.Append(" You are ").Append(MeReady() ? "ready." : "not ready.");
			}
			int num = CountdownSeconds();
			if (num >= 0)
			{
				stringBuilder.Append(' ').Append(CountdownSentence(num));
			}
			string value2 = SettingsRowLabel();
			if (!string.IsNullOrEmpty(value2))
			{
				stringBuilder.Append(' ').Append(value2).Append('.');
			}
		}
		catch (Exception e)
		{
			PIALog.Error("WindowlessLobby StatusLine", e);
			if (stringBuilder.Length == 0)
			{
				return "Lobby status could not be read.";
			}
		}
		return stringBuilder.ToString();
	}

	private string PhaseRowLabel()
	{
		// The countdown is spoken as it passes and is in the detail; here it would go stale.
		return "Status, " + PhaseName();
	}

	private string MeRowLabel()
	{
		string text = MeName();
		return "You" + (string.IsNullOrEmpty(text) ? "" : (", " + text)) + (ReadyIsMeaningful() ? (", " + (MeReady() ? "ready" : "not ready")) : "") + (PlagueEditorOpen() ? ", editing your plague" : "");
	}

	private bool ReadyIsMeaningful()
	{
		if (IsAiGame())
		{
			return false;
		}
		string text = Phase();
		if (!(text == "WaitingToStart") && !(text == "PlayersReadied"))
		{
			return text == "StartingGame";
		}
		return true;
	}

	private string OpponentRowLabel()
	{
		if (IsAiGame())
		{
			return "Opponent, the computer, always ready";
		}
		string text = OpponentName();
		if (string.IsNullOrEmpty(text))
		{
			return Phase() switch
			{
				"SearchingForPlayers" => "Opponent, none yet, searching", 
				"WaitingForFriends" => "Opponent, none yet, waiting for your friend", 
				"ConnectingToFriend" => "Opponent, connecting", 
				_ => "Opponent, none yet", 
			};
		}
		if (!ReadyIsMeaningful())
		{
			return "Opponent, " + text;
		}
		return "Opponent, " + text + ", " + (OppReady() ? "ready" : "not ready");
	}

	private string SettingsRowLabel()
	{
		List<string> list = new List<string>(4);
		list.Add(IsCoop() ? "Co-op" : "Versus");
		string text = DifficultyName();
		if (!string.IsNullOrEmpty(text))
		{
			list.Add(text);
		}
		if (IsAiGame())
		{
			list.Add("practice against the computer");
		}
		else
		{
			string text2 = FriendModeName();
			if (!string.IsNullOrEmpty(text2))
			{
				list.Add(text2);
			}
		}
		return "Match, " + string.Join(", ", list.ToArray());
	}

	private string MeDetail()
	{
		List<string> list = new List<string>(5);
		string text = MeName();
		list.Add(string.IsNullOrEmpty(text) ? "You" : text);
		if (ReadyIsMeaningful())
		{
			list.Add(MeReady() ? "ready" : "not ready");
		}
		string text2 = MyPlagueName();
		if (!string.IsNullOrEmpty(text2))
		{
			list.Add("plague " + text2);
		}
		string text3 = MyDiseaseTypeName();
		if (!string.IsNullOrEmpty(text3))
		{
			list.Add(text3);
		}
		string text4 = RatingSummary(MePlayer());
		if (!string.IsNullOrEmpty(text4))
		{
			list.Add(text4);
		}
		if (PlagueEditorOpen())
		{
			list.Add("the plague editor is open; close it before you ready up");
		}
		return string.Join(". ", list.ToArray()) + ".";
	}

	private string OpponentDetail()
	{
		if (IsAiGame())
		{
			return "Your opponent is the computer. Practice matches do not change your rating.";
		}
		string text = OpponentName();
		if (string.IsNullOrEmpty(text))
		{
			return "No opponent has joined yet. " + PhaseSentence();
		}
		List<string> list = new List<string>(5);
		list.Add(text);
		if (ReadyIsMeaningful())
		{
			list.Add(OppReady() ? "ready" : "not ready yet");
		}
		string text2 = RatingSummary(OpponentPlayer());
		if (!string.IsNullOrEmpty(text2))
		{
			list.Add(text2);
		}
		string text3 = OppPlagueName();
		if (!string.IsNullOrEmpty(text3))
		{
			list.Add("plague " + text3);
		}
		string text4 = OppDiseaseTypeName();
		if (!string.IsNullOrEmpty(text4))
		{
			list.Add(text4);
		}
		if (!OppReady() && string.IsNullOrEmpty(text3))
		{
			list.Add("their plague is not revealed until they ready up");
		}
		return string.Join(". ", list.ToArray()) + ".";
	}

	private string SettingsDetail()
	{
		StringBuilder stringBuilder = new StringBuilder(160);
		stringBuilder.Append(IsCoop() ? "Co-op: you and your opponent play the same plague against the world." : "Versus: two plagues racing each other.");
		string value = DifficultyName();
		if (!string.IsNullOrEmpty(value))
		{
			stringBuilder.Append(" Difficulty ").Append(value);
			int num = Int(Lobby(), "p1Difficulty");
			int num2 = Int(Lobby(), "p2Difficulty");
			if (IsCoop() && !IsAiGame() && num != num2)
			{
				stringBuilder.Append(", the easier of the two players' choices");
			}
			stringBuilder.Append('.');
		}
		if (!IsAiGame())
		{
			string value2 = FriendModeName();
			if (!string.IsNullOrEmpty(value2))
			{
				stringBuilder.Append(' ').Append(value2).Append('.');
			}
		}
		int num3 = CountdownSeconds();
		if (num3 >= 0)
		{
			stringBuilder.Append(' ').Append(CountdownSentence(num3));
		}
		return stringBuilder.ToString();
	}

	private void Commit(LobbyAction a)
	{
		Gate gate = Evaluate(a);
		if (!gate.Ok)
		{
			Say(SafeLabel(a) + " is unavailable. " + (gate.Reason ?? "It cannot be used right now") + ".", interrupt: true);
			return;
		}
		if (a.Run == null)
		{
			Say(SafeLabel(a) + " cannot be used from here.", interrupt: true);
			return;
		}
		try
		{
			a.Run();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			Say(SafeLabel(a) + " failed.", interrupt: true);
		}
	}

	private void CommitReady()
	{
		object obj = Lobby();
		if (obj == null)
		{
			Say("The lobby is not ready yet.", interrupt: true);
			return;
		}
		bool flag = !MeReady();
		object obj2 = ReadyToggle(obj);
		if (obj2 == null)
		{
			Say("The ready control is not on screen yet. Wait for your opponent to finish joining.", interrupt: true);
			return;
		}
		bool flag2 = false;
		try
		{
			PropertyInfo property = obj2.GetType().GetProperty("value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (property == null)
			{
				Say("The ready control could not be used.", interrupt: true);
				return;
			}
			property.SetValue(obj2, flag, null);
		}
		catch (Exception e)
		{
			flag2 = true;
			AccessibilityUtils.LogFatalError(e);
		}
		bool flag3 = MeReady();
		if (flag3 != flag && ToggleValue(obj2) == flag && InvokeReadyHandler(obj))
		{
			flag3 = MeReady();
		}
		if (flag3 == flag)
		{
			if (flag2)
			{
				Say(flag ? "You are ready, but your opponent may not have been told." : "Ready cancelled, but your opponent may not have been told.", interrupt: true);
			}
			else if (flag)
			{
				Say(OppReady() ? "You are ready. Both players ready, the match is starting." : "You are ready. Waiting for your opponent.", interrupt: true);
			}
			else
			{
				Say("Ready cancelled.", interrupt: true);
			}
		}
		else if (!flag && ClearIsRefused(obj2))
		{
			Say("Ready cannot be cancelled here; the game does not allow it. You are still ready.", interrupt: true);
		}
		else
		{
			Say(flag ? "Ready did not register, and retrying will not help. The lobby's ready control is not accepting input yet." : "Ready could not be cancelled. You are still ready.", interrupt: true);
		}
	}

	private Gate ReadyGate()
	{
		if (Lobby() == null)
		{
			return Gate.No("the lobby is not open");
		}
		if (PlagueEditorOpen())
		{
			return Gate.No("finish editing your plague first");
		}
		switch (Phase())
		{
		case "WaitingToStart":
			return Gate.Yes();
		case "PlayersReadied":
		case "StartingGame":
			return Gate.No("both players are ready, the match is starting");
		case "StartingPractice":
			return Gate.No("practice matches use Start the match instead");
		case "SearchingForPlayers":
			return Gate.No("still searching for an opponent");
		case "WaitingForFriends":
			return Gate.No("waiting for your friend to join");
		case "ConnectingToFriend":
			return Gate.No("still connecting to your opponent");
		default:
			return Gate.No("not available in this phase");
		case "LobbyEntrance":
		case "Init":
			return Gate.No("you are not in a match yet");
		}
	}

	private Gate LiveOnly(string state, string why)
	{
		if (!(Phase() == state))
		{
			return Gate.No(why);
		}
		return Gate.Yes();
	}

	private static Gate Evaluate(LobbyAction a)
	{
		if (a.Available == null)
		{
			return Gate.Yes();
		}
		try
		{
			return a.Available();
		}
		catch (Exception e)
		{
			PIALog.Error("WindowlessLobby gate", e);
			return Gate.Yes();
		}
	}

	private static string SafeLabel(LobbyAction a)
	{
		try
		{
			return (a.Label != null) ? (a.Label() ?? "Action") : "Action";
		}
		catch
		{
			return "Action";
		}
	}

	private string Describe(LobbyAction a)
	{
		StringBuilder stringBuilder = new StringBuilder(192);
		stringBuilder.Append(SafeLabel(a)).Append(". ");
		Gate gate = Evaluate(a);
		if (!gate.Ok)
		{
			stringBuilder.Append("Unavailable: ").Append(gate.Reason ?? "not available right now").Append(". ");
		}
		if (!string.IsNullOrEmpty(a.What))
		{
			stringBuilder.Append(a.What);
		}
		return stringBuilder.ToString();
	}

	private string Phase()
	{
		try
		{
			object obj = Lobby();
			object obj2 = obj?.GetType().GetField("currentUIState", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
			return (obj2 == null) ? "" : obj2.ToString();
		}
		catch
		{
			return "";
		}
	}

	private string PhaseName()
	{
		return Phase() switch
		{
			"Init" => "starting up", 
			"LobbyEntrance" => "choosing how to play", 
			"SearchingForPlayers" => "searching for an opponent", 
			"WaitingForFriends" => "waiting for a friend to join", 
			"ConnectingToFriend" => "connecting to your friend", 
			"WaitingToStart" => "opponent found, get ready", 
			"PlayersReadied" => "both players ready, match starting", 
			"StartingGame" => "match starting", 
			"StartingPractice" => "practice match ready to start", 
			"" => "unknown", 
			_ => "unrecognised phase " + Phase(), 
		};
	}

	private string PhaseSentence()
	{
		return Phase() switch
		{
			"Init" => "The lobby is still starting up.", 
			"LobbyEntrance" => "Lobby. Choose quick match, invite a friend, or practice.", 
			"SearchingForPlayers" => "Searching for an opponent.", 
			"WaitingForFriends" => "Waiting for your friend to join.", 
			"ConnectingToFriend" => "Connecting to your friend.", 
			"WaitingToStart" => "Opponent found. Edit your plague, then ready up.", 
			"PlayersReadied" => "Both players ready. The match is starting.", 
			"StartingGame" => "The match is starting now.", 
			"StartingPractice" => "Practice match ready. Choose Start the match.", 
			_ => "Lobby.", 
		};
	}

	public int CountdownSeconds()
	{
		try
		{
			object obj = Lobby();
			if (obj == null)
			{
				return -1;
			}
			if (Flag(obj, "hasGameStarted"))
			{
				return -1;
			}
			bool flag = MeReady() && OppReady();
			DateTime dateTime = (flag ? Date(obj, "startFinalReadiedCountdownTimeStamp") : Date(obj, "startEditingCountdownTimeStamp"));
			if (dateTime == DateTime.MaxValue || dateTime == default(DateTime))
			{
				return -1;
			}
			double num = (flag ? Span(obj, "readyDuration", "READY_DURATION_SECS", 10) : Span(obj, "editingDuration", "EDITING_DURATION_SECS", 60)).TotalSeconds - (DateTime.Now - dateTime).TotalSeconds;
			if (num > 6000.0)
			{
				return -1;
			}
			if (num < 0.0)
			{
				num = 0.0;
			}
			return (int)Math.Ceiling(num);
		}
		catch
		{
			return -1;
		}
	}

	private string CountdownSentence(int secs)
	{
		string text = secs + ((secs == 1) ? " second" : " seconds");
		if (MeReady() && OppReady())
		{
			return "The match starts in " + text + ".";
		}
		return text + " left to finish editing; you will be readied automatically when it runs out.";
	}

	private bool MeReady()
	{
		return Flag(Lobby(), "hasMeReadied");
	}

	private bool OppReady()
	{
		if (IsAiGame())
		{
			return true;
		}
		return Flag(Lobby(), "hasOppReadied");
	}

	private object MePlayer()
	{
		object obj = Get(Lobby(), "myPlayer");
		if (obj != null)
		{
			return obj;
		}
		return NetProp("LocalPlayerInfo");
	}

	private object OpponentPlayer()
	{
		object obj = Get(Lobby(), "opponentPlayer");
		if (obj != null)
		{
			return obj;
		}
		obj = NetProp("OpponentPlayerInfo");
		if (obj != null)
		{
			return obj;
		}
		try
		{
			if (NetProp("PlayerInfos") is IList { Count: >1 } list)
			{
				return list[1];
			}
		}
		catch
		{
		}
		return null;
	}

	private string MeName()
	{
		return Str(MePlayer(), "name");
	}

	private string OpponentName()
	{
		if (IsAiGame())
		{
			return Localise("MP_AI_Name") ?? "the computer";
		}
		return Str(OpponentPlayer(), "name");
	}

	private string RatingSummary(object player)
	{
		try
		{
			object obj = Get(player, "playerStats");
			if (obj == null)
			{
				return null;
			}
			int num = Int(obj, "MP_Rating");
			int num2 = Int(obj, IsCoop() ? "MP_Coop_GamesPlayed" : "MP_GamesPlayed");
			List<string> list = new List<string>(2);
			if (num > 0)
			{
				list.Add("rating " + num);
			}
			if (num2 > 0)
			{
				list.Add(num2 + ((num2 == 1) ? " match played" : " matches played"));
			}
			return (list.Count == 0) ? null : string.Join(", ", list.ToArray());
		}
		catch
		{
			return null;
		}
	}

	private string MyPlagueName()
	{
		try
		{
			object obj = Lobby();
			return (obj?.GetType().GetMethod("GetDiseaseName", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null))?.Invoke(obj, null) as string;
		}
		catch
		{
			return null;
		}
	}

	private string MyDiseaseTypeName()
	{
		try
		{
			object obj = Get(Lobby(), "plagueEditorUI");
			return DiseaseDisplayName(obj?.GetType().GetProperty("insertedDiseaseType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj, null));
		}
		catch
		{
			return null;
		}
	}

	private string OppPlagueName()
	{
		return Str(Lobby(), "previewOpponentName");
	}

	private string OppDiseaseTypeName()
	{
		if (!OppReady() && !IsAiGame())
		{
			return null;
		}
		return DiseaseDisplayName(Get(Lobby(), "previewOpponentDisease"));
	}

	private static string DiseaseDisplayName(object diseaseTypeEnum)
	{
		if (diseaseTypeEnum == null)
		{
			return null;
		}
		try
		{
			string text = InvokeStatic1("CGameManager", "GetDiseaseNameLoc", diseaseTypeEnum) as string;
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
			string text2 = InvokeStatic1("CGameManager", "GetDiseaseName", diseaseTypeEnum) as string;
			if (string.IsNullOrEmpty(text2))
			{
				return null;
			}
			return Localise(text2) ?? text2;
		}
		catch
		{
			return null;
		}
	}

	private bool IsCoop()
	{
		try
		{
			object obj = Get(Lobby(), "gameType");
			return obj != null && string.Equals(obj.ToString(), "CoopMP", StringComparison.Ordinal);
		}
		catch
		{
			return false;
		}
	}

	private bool IsAiGame()
	{
		return Flag(Lobby(), "isAIGame");
	}

	private string DifficultyName()
	{
		if (!IsCoop())
		{
			return null;
		}
		try
		{
			object obj = Lobby();
			if (obj == null)
			{
				return null;
			}
			int num = Int(obj, "p1Difficulty");
			int val = Int(obj, "p2Difficulty");
			int num2 = (IsAiGame() ? num : Math.Min(num, val));
			string text = (TypeCache.Resolve("CGameManager")?.GetMethod("GetDifficultyLocalisedString", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[2]
			{
				typeof(int),
				typeof(bool)
			}, null))?.Invoke(null, new object[2] { num2, false }) as string;
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
			return "difficulty " + num2;
		}
		catch
		{
			return null;
		}
	}

	private string FriendModeName()
	{
		try
		{
			object obj = Get(Get(Lobby(), "lobbyParams"), "friendMode");
			if (obj == null)
			{
				return null;
			}
			return obj.ToString() switch
			{
				"Public" => "public match", 
				"Friends" => "friends only", 
				"Private" => "private", 
				_ => null, 
			};
		}
		catch
		{
			return null;
		}
	}

	private bool PlagueEditorOpen()
	{
		return Flag(Get(Lobby(), "plagueEditorUI"), "isActive");
	}

	private static object ReadyToggle(object lobby)
	{
		try
		{
			object obj = Get(Get(lobby, "gameModeStatusUI"), "p1StatusToggle");
			return Alive(obj) ? obj : null;
		}
		catch
		{
			return null;
		}
	}

	private static bool? ToggleValue(object toggle)
	{
		try
		{
			if (toggle == null)
			{
				return null;
			}
			PropertyInfo property = toggle.GetType().GetProperty("value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (property == null)
			{
				return null;
			}
			return Convert.ToBoolean(property.GetValue(toggle, null));
		}
		catch
		{
			return null;
		}
	}

	private static bool InvokeReadyHandler(object lobby)
	{
		try
		{
			if (lobby == null)
			{
				return false;
			}
			MethodInfo method = lobby.GetType().GetMethod("<InitUIHandlers>b__112_16", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (method == null || method.GetParameters().Length != 0)
			{
				return false;
			}
			method.Invoke(lobby, null);
			return true;
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			return false;
		}
	}

	private static bool ClearIsRefused(object toggle)
	{
		try
		{
			if (toggle == null)
			{
				return false;
			}
			Type type = toggle.GetType();
			if (Convert.ToInt32(type.GetField("group", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(toggle) ?? ((object)0)) == 0)
			{
				return false;
			}
			if (Convert.ToBoolean(type.GetField("optionCanBeNone", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(toggle) ?? ((object)false)))
			{
				return false;
			}
			return Convert.ToBoolean(type.GetField("mStarted", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(toggle) ?? ((object)false));
		}
		catch
		{
			return false;
		}
	}

	private void InvokeOnLobby(string method)
	{
		object obj = Lobby();
		if (obj == null)
		{
			Say("The lobby is not ready yet.", interrupt: true);
			return;
		}
		MethodInfo method2 = obj.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
		if (method2 == null)
		{
			throw new MissingMethodException("MultiplayerLobbyScreen." + method);
		}
		method2.Invoke(obj, null);
	}

	private static object Lobby()
	{
		try
		{
			Type type = TypeCache.Resolve("MultiplayerLobbyScreen");
			if (type == null)
			{
				return null;
			}
			object obj = type.GetField("instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
			if (Alive(obj))
			{
				return obj;
			}
			UnityEngine.Object @object = PlagueIncAccess.SceneFind.First(type);
			return (@object == null) ? null : @object;
		}
		catch
		{
			return null;
		}
	}

	private static object NetProp(string prop)
	{
		try
		{
			object obj = TypeCache.Resolve("CNetworkManager")?.GetField("network", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
			if (!Alive(obj))
			{
				return null;
			}
			return obj.GetType().GetProperty(prop, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj, null);
		}
		catch
		{
			return null;
		}
	}

	private static bool? LobbyIsOwner()
	{
		try
		{
			object obj = TypeCache.Resolve("CNetworkManager")?.GetField("network", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
			if (!Alive(obj))
			{
				return null;
			}
			object obj2 = obj.GetType().GetProperty("LobbyHandler", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj, null);
			if (obj2 == null)
			{
				return null;
			}
			object obj3 = obj2.GetType().GetProperty("IsOwner", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj2, null);
			return (obj3 == null) ? ((bool?)null) : new bool?(Convert.ToBoolean(obj3));
		}
		catch
		{
			return null;
		}
	}

	private static object Get(object owner, string field)
	{
		try
		{
			return owner?.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(owner);
		}
		catch
		{
			return null;
		}
	}

	private static string Str(object owner, string field)
	{
		try
		{
			string text = owner?.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(owner) as string;
			return string.IsNullOrEmpty(text) ? null : text.Trim();
		}
		catch
		{
			return null;
		}
	}

	private static bool Flag(object owner, string field)
	{
		try
		{
			object obj = owner?.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(owner);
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

	private static int Int(object owner, string field)
	{
		try
		{
			object obj = owner?.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(owner);
			return (obj != null) ? Convert.ToInt32(obj) : 0;
		}
		catch
		{
			return 0;
		}
	}

	private static DateTime Date(object owner, string field)
	{
		try
		{
			return (owner?.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(owner) is DateTime dateTime) ? dateTime : default(DateTime);
		}
		catch
		{
			return default(DateTime);
		}
	}

	private static TimeSpan Span(object owner, string field, string constName, int fallbackSecs)
	{
		try
		{
			if (owner?.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(owner) is TimeSpan { TotalSeconds: >0.0 } result)
			{
				return result;
			}
			object obj = owner?.GetType().GetField(constName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
			if (obj != null)
			{
				int num = Convert.ToInt32(obj);
				if (num > 0)
				{
					return TimeSpan.FromSeconds(num);
				}
			}
		}
		catch
		{
		}
		return TimeSpan.FromSeconds(fallbackSecs);
	}

	private static object InvokeStatic1(string typeName, string method, object arg)
	{
		try
		{
			Type type = TypeCache.Resolve(typeName);
			if (type == null || arg == null)
			{
				return null;
			}
			return type.GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { arg.GetType() }, null)?.Invoke(null, new object[1] { arg });
		}
		catch
		{
			return null;
		}
	}

	private static string Localise(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return null;
		}
		try
		{
			string text = AccessibilityMgr.LocaliseGameKey(key);
			return string.IsNullOrEmpty(text) ? null : text;
		}
		catch
		{
			return null;
		}
	}

	private static bool Alive(object o)
	{
		if (o == null)
		{
			return false;
		}
		UnityEngine.Object @object = (UnityEngine.Object)((o is UnityEngine.Object) ? o : null);
		if (@object != null)
		{
			return @object != null;
		}
		return true;
	}
}
