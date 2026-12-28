using System;
using System.Collections;
using System.Text;
using PlagueIncAccess.Menu;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class SpeedRunBinder : SetupListBinder
{
	public override string TargetTypeName => "CMainSpeedSubScreen";

	public override string[] RequiredGameMembers => new string[]
	{
		"CMainSpeedSubScreen.buttons", "CMainSpeedSubScreen.SetCurrentDisease", "CMainSpeedSubScreen.Continue", "CMainSpeedSubScreen.ChangeRank", "CMainSpeedSubScreen.rankSelector", "CMainSpeedSubScreen.ranks", "CMainSpeedSubScreen.diseaseType",
		"CMainDiseaseSelectButton.score", "CMainDiseaseSelectButton.stars", "CMainDiseaseSelectButton.locked", "CMainDiseaseSelectButton.diseaseType", "CMainDiseaseSelectButton.unlockText", "OptionsSelector.optionCurrent"
	};

	protected override string Title => "Speed Run";

	private IList Diseases => GameRef.Get(Target, "buttons") as IList;

	private object Chosen => GameRef.Get(Target, "diseaseType");

	protected override bool Ready => Diseases != null && Diseases.Count > 0;

	protected override string Signature()
	{
		StringBuilder all = new StringBuilder();
		if (Diseases != null)
		{
			foreach (object button in Diseases)
			{
				all.Append(GameRef.Int(button, "score")).Append(GameRef.Bool(button, "locked")).Append(',');
			}
		}
		if (GameRef.Get(Target, "ranks") is IEnumerable ranks)
		{
			foreach (object rank in ranks)
			{
				all.Append(GameRef.Text(rank, "rankName.text")).Append(GameRef.Text(rank, "rankDays.text")).Append(',');
			}
		}
		return all.Append(LeaderboardName()).Append(Chosen).ToString();
	}

	protected override string Header()
	{
		int unlocked = 0;
		int played = 0;
		foreach (object button in Diseases ?? new object[0])
		{
			unlocked += GameRef.Bool(button, "locked") ? 0 : 1;
			played += (GameRef.Int(button, "score") > 0) ? 1 : 0;
		}
		return "Speed Run. End the world in as few days as you can. " + GameRef.Count(Diseases?.Count ?? 0, "disease") + ", " + unlocked + " unlocked, " + played + " with a best time. Up and Down choose a disease, Enter starts, Space reads the details. Tab moves to the leaderboard.";
	}

	protected override void AddRows()
	{
		Group("Diseases");
		foreach (object found in Diseases ?? new object[0])
		{
			object button = found;
			object type = GameRef.Get(button, "diseaseType");
			string name = GameRef.DiseaseName(type) ?? type?.ToString() ?? "Unknown disease";
			AccessibleItem item = Row("disease " + type, name, ItemRole.ListItem, delegate
			{
				Start(button, name);
			}, () => Detail(button, name));
			item.ValueProvider = () => Best(button);
			item.OnFocus = delegate
			{
				Choose(button);
			};
		}
		Group("Leaderboard");
		Row("board", "Leaderboard for " + (GameRef.DiseaseName(Chosen) ?? "this disease"), ItemRole.Slider, null, () => "Left and Right change whose times are listed below: your friends, everyone, or around your own.").ValueProvider = LeaderboardName;
		AccessibleItem board = Screen.GetItemAt(Screen.ItemCount - 1);
		board.OnLeft = delegate
		{
			Guarded(() => GameRef.Call(Target, "ChangeRank", false));
		};
		board.OnRight = delegate
		{
			Guarded(() => GameRef.Call(Target, "ChangeRank", true));
		};
		board.OnActivate = board.OnRight;
		int listed = 0;
		foreach (object rank in GameRef.Get(Target, "ranks") as IEnumerable ?? new object[0])
		{
			string who = GameRef.Text(rank, "rankName.text");
			string days = GameRef.Text(rank, "rankDays.text");
			if (!string.IsNullOrEmpty(days))
			{
				listed++;
				Text("rank " + listed, GameRef.Text(rank, "rankNum.text") + ", " + who + ", " + days + ((days == "1") ? " day" : " days"));
			}
		}
		if (listed == 0)
		{
			Text("rank none", "No times on this leaderboard");
		}
	}

	private string LeaderboardName()
	{
		Component label = GameRef.Get(Target, "rankSelector.optionCurrent") as Component;
		Component shown = (label == null) ? null : label.GetComponent("UILabel");
		return GameRef.Text(shown, "text");
	}

	private static string Best(object button)
	{
		if (GameRef.Bool(button, "locked"))
		{
			return "locked";
		}
		int days = GameRef.Int(button, "score");
		return (days > 0) ? ("best " + GameRef.Count(days, "day") + ", " + GameRef.Count(GameRef.Int(button, "stars"), "biohazard") + " of 5") : "no time yet";
	}

	private static string Detail(object button, string name)
	{
		if (GameRef.Bool(button, "locked"))
		{
			return GameRef.Sentence(name + ", locked", GameRef.Text(button, "unlockText.text"));
		}
		return GameRef.Sentence(name + ", " + Best(button), "Fewer days earn more biohazards", "Enter starts the speed run");
	}

	private void Choose(object button)
	{
		if (!Equals(GameRef.Get(button, "diseaseType"), Chosen))
		{
			Guarded(() => GameRef.Call(Target, "SetCurrentDisease", button));
		}
	}

	private void Start(object button, string name)
	{
		if (GameRef.Bool(button, "locked"))
		{
			Say(GameRef.Sentence(name + " is locked", GameRef.Text(button, "unlockText.text")));
			return;
		}
		GameRef.Call(Target, "SetCurrentDisease", button);
		GameRef.Call(Target, "Continue");
	}
}
