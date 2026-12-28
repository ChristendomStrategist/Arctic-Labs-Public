using Accessibility;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class MultiplayerPauseBinder : SetupListBinder
{
	public override string TargetTypeName => "CPauseMPSubScreen";

	public override string[] RequiredGameMembers => new string[] { "CPauseMPSubScreen.buttonQuit", "CPauseMPSubScreen.buttonBack", "CChatOverlay.muteChatTgl", "CGameManager.IsAIGame" };

	protected override string Title => "Match menu";

	protected override string Signature()
	{
		return "";
	}

	protected override string Header()
	{
		bool practice = GameRef.Static("CGameManager", "IsAIGame") is bool ai && ai;
		return practice ? "Match menu. Up and Down move, Backspace goes back to the match." : "Match menu. The match carries on while this is open. Up and Down move, Backspace goes back to it.";
	}

	protected override void AddRows()
	{
		Row("resume", "Back to the match", ItemRole.Button, delegate
		{
			NguiClick.Click(GameRef.Get(Target, "buttonBack") as Component);
		});
		MonoBehaviour chat = MpChat.Find();
		if (chat != null)
		{
			Row("mute", "Mute the chat", ItemRole.Toggle, delegate
			{
				MpChat.SetMuted(chat, !MpChat.IsMuted(chat));
				Say(MpChat.IsMuted(chat) ? "Chat muted. Messages are no longer shown or read." : "Chat on.");
			}).ValueProvider = () => MpChat.IsMuted(chat) ? "on" : "off";
		}
		Row("quit", "Leave the match", ItemRole.Button, delegate
		{
			NguiClick.Click(GameRef.Get(Target, "buttonQuit") as Component);
		}, () => "Ends the match for you, after asking.");
	}
}

public sealed class MultiplayerEndBinder : SetupListBinder
{
	private readonly WindowlessGraphScreen _graphs = new WindowlessGraphScreen();

	public override string TargetTypeName => "MultiplayerEndScreen";

	public override string[] RequiredGameMembers => new string[]
	{
		"MultiplayerEndScreen.mainTitle", "MultiplayerEndScreen.resultTitle", "MultiplayerEndScreen.resultDescription", "IGame.GetMyDisease", "IGame.GetTheirDisease", "MultiplayerEndScreen.OnClickExit",
		"Disease.totalInfected", "Disease.totalKilled", "Disease.totalUninfected", "MPWorld.allHistory", "CoopWorld.allHistory", "TechHistory.evolved", "AbilityHistory.ability"
	};

	protected override string Title => "Match result";

	protected override string[] GuardedActions => new string[7] { "INPUT_ACCEPT", "INPUT_GOBACK", "INPUT_CONTINUE", "INPUT_EXIT", "INPUT_DISEASE", "INPUT_WORLD", "INPUT_TAB" };

	// The game starts a replay on this screen at once, in a new world with new diseases, so the
	// result is taken down as the screen opens.
	private readonly List<string[]> _players = new List<string[]>();

	private readonly List<string> _history = new List<string>();

	protected override bool Ready => !string.IsNullOrEmpty(GameRef.Text(Target, "mainTitle.text"));

	protected override void OnBound()
	{
		AccessibilityMgr.ReplayWanted = false;
		_graphs.Attach(Core);
		_graphs.ResetToSeriesList();
		_players.Clear();
		_history.Clear();
		object game = GameRef.Static("CGameManager", "game");
		object mine = GameRef.TryCall(game, "GetMyDisease");
		foreach (object disease in new object[2] { mine, GameRef.TryCall(game, "GetTheirDisease") })
		{
			if (disease != null)
			{
				_players.Add(new string[2] { (ReferenceEquals(disease, mine) ? "You, " : "The other player, ") + (GameRef.Text(disease, "name") ?? "unnamed plague"), People(disease, "totalInfected") + " infected, " + People(disease, "totalKilled") + " killed, " + People(disease, "totalUninfected") + " never infected" });
			}
		}
		foreach (object entry in GameRef.Get(GameRef.Static("World", "instance"), "allHistory") as IEnumerable ?? new object[0])
		{
			string what = Evolved(entry);
			if (!string.IsNullOrEmpty(what))
			{
				_history.Add("Day " + GameRef.Int(entry, "turn") + ", " + (ReferenceEquals(GameRef.Get(entry, "disease"), mine) ? "you" : "the other player") + " " + what);
			}
		}
	}

	protected override Action ResolveBack()
	{
		return delegate
		{
			if (_graphs.TryCloseDetail())
			{
				Rebuild();
				Say(_graphs.Summary());
			}
			else
			{
				Exit();
			}
		};
	}

	protected override string Signature()
	{
		return GameRef.Text(Target, "mainTitle.text") + _graphs.InDetail;
	}

	protected override string Header()
	{
		return GameRef.Sentence(GameRef.Text(Target, "mainTitle.text"), GameRef.Text(Target, "resultTitle.text"), "Up and Down read the result, Tab moves to the graphs, what each side evolved, and the way out");
	}

	protected override void AddRows()
	{
		Group("Result");
		Text("title", GameRef.Sentence(GameRef.Text(Target, "mainTitle.text"), GameRef.Text(Target, "resultTitle.text")));
		if (GameRef.Shown(Target, "resultDescription") && !string.IsNullOrEmpty(GameRef.Text(Target, "resultDescription.text")))
		{
			Text("description", GameRef.Text(Target, "resultDescription.text"));
		}
		int number = 0;
		foreach (string[] player in _players)
		{
			Text("player " + number++, player[0]).Value = player[1];
		}
		Group("What next");
		// The game's retry button is left out: it throws the match away and never starts another.
		if (MpChat.Find() != null)
		{
			Row("chat", "Chat with the other player", ItemRole.Button, MpChat.Toggle);
		}
		Row("exit", "Back to the lobby", ItemRole.Button, Exit);
		AddGraphs();
		AddHistory();
	}

	private static string People(object disease, string member)
	{
		object value = GameRef.Get(disease, member);
		return (value == null) ? "unknown" : string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:N0}", value);
	}

	private void Exit()
	{
		Say("Leaving.");
		Guarded(() => GameRef.Call(Target, "OnClickExit"));
	}

	private void AddGraphs()
	{
		_graphs.Refresh();
		if (_graphs.Rows.Count == 0)
		{
			return;
		}
		Group("Graphs");
		int n = 0;
		foreach (ModelRow found in _graphs.Rows)
		{
			ModelRow row = found;
			Row((_graphs.InDetail ? "point " : "graph ") + n++, row.Label, ItemRole.ListItem, (row.Commit == null) ? null : (Action)delegate
			{
				bool detail = _graphs.InDetail;
				row.Commit();
				Rebuild();
				if (_graphs.InDetail != detail)
				{
					Say(_graphs.Summary());
				}
			}, row.Detail);
		}
	}

	private void AddHistory()
	{
		if (_history.Count == 0)
		{
			return;
		}
		Group("What was evolved, in order");
		for (int i = 0; i < _history.Count; i++)
		{
			Text("history " + i, _history[i]);
		}
	}

	private static string Evolved(object entry)
	{
		object ability = GameRef.Get(entry, "ability");
		if (ability != null)
		{
			return "used " + ability.ToString().Replace('_', ' ');
		}
		object tech = GameRef.TryCall(GameRef.Get(entry, "disease"), "GetTechnology", GameRef.Get(entry, "id"));
		string key = GameRef.Get(tech, "name") as string;
		if (string.IsNullOrEmpty(key))
		{
			return null;
		}
		return (GameRef.Bool(entry, "evolved") ? "evolved " : "devolved ") + (GameRef.Clean(Accessibility.AccessibilityMgr.LocaliseGameKey(key)) ?? key);
	}
}
