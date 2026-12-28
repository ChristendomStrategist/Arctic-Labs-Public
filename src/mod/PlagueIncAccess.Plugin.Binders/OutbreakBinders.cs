using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using PlagueIncAccess.Menu;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

internal static class Outbreak
{
	public static readonly string[] Bars = new string[3] { "Emergence", "Genotype", "Pathogenesis" };

	public static object Controller => GameRef.Static("MissionController", "Instance");

	public static object Rewards => GameRef.Get(Controller, "rewards");

	public static string BarName(int bar)
	{
		return GameRef.Clean(GameRef.TryCall(Rewards, "GetRewardBarName", bar) as string) ?? Bars[bar];
	}

	public static int Available(int bar)
	{
		return GameRef.TryCall(Rewards, "CalculateAvailable", bar) is int count ? Math.Max(0, count) : 0;
	}

	public static string Progress(int bar)
	{
		string level = GameRef.TryCall(Rewards, "CalculateRewardBarLevelText", bar) as string;
		string text = "level " + level;
		if (GameRef.TryCall(Rewards, "CalculateRewardBarParams", bar, -1) is float[] values && values.Length > 1)
		{
			text += ", " + Mathf.RoundToInt(values[1] * 100f) + " percent of the way to the next";
		}
		int available = Available(bar);
		return text + ((available == 0) ? ", no reward to choose yet" : (", " + GameRef.Count(available, "reward") + " to choose"));
	}
}

public sealed class OutbreakBinder : SetupListBinder
{
	public override string TargetTypeName => "CGSOutbreakSubScreen";

	public override string[] RequiredGameMembers => new string[]
	{
		"CGSOutbreakSubScreen.missionButtons", "CGSOutbreakSubScreen.OnClickMission", "CGSOutbreakSubScreen.OnClickScore", "CGSOutbreakSubScreen.OnClickRewards", "CGSOutbreakSubScreen.selectedSeed", "MissionButton.seed", "MissionController.Instance", "MissionController.GetMission", "MissionController.GetTimeRemainingForSeedAsText", "MissionController.GetTable", "MissionController.rewards",
		"Mission.name", "Mission.ambition", "Mission.mapmods", "Mission.IsPlayable", "Mission.IsBonus", "Mission.GetCachedWins", "Mission.GetTable", "Mission.GetXpForBar", "Mission.CalculateRelativePowerLevel", "Mission.GenerateDescription", "Mission.GetDiseaseType", "MapMod.GetTitle", "MapMod.GetDescription", "MapMod.display_hide",
		"RewardController.CalculateAvailable", "RewardController.CalculateRewardBarLevelText", "RewardController.CalculateRewardBarParams", "RewardController.GetRewardBarName"
	};

	protected override string Title => "Outbreaks";

	private List<object> Missions()
	{
		List<object> missions = new List<object>();
		foreach (object found in GameRef.Get(Target, "missionButtons") as IEnumerable ?? new object[0])
		{
			if (found is Component button && button != null && button.gameObject.activeSelf)
			{
				object mission = GameRef.TryCall(Outbreak.Controller, "GetMission", GameRef.Int(button, "seed"));
				if (mission != null)
				{
					missions.Add(mission);
				}
			}
		}
		return missions;
	}

	protected override bool Ready => Missions().Count > 0;

	private static bool Playable(object mission)
	{
		return GameRef.TryCall(mission, "IsPlayable") is bool playable && playable;
	}

	private static bool Won(object mission)
	{
		return GameRef.TryCall(mission, "GetCachedWins") is int wins && wins > 0;
	}

	protected override string Signature()
	{
		StringBuilder all = new StringBuilder();
		foreach (object mission in Missions())
		{
			all.Append(GameRef.Int(mission, "seed")).Append(Won(mission)).Append(Playable(mission)).Append(',');
		}
		for (int bar = 0; bar < 3; bar++)
		{
			all.Append(Outbreak.Available(bar)).Append(',');
		}
		return all.ToString();
	}

	protected override string Header()
	{
		List<object> missions = Missions();
		int playable = missions.FindAll(Playable).Count;
		int completed = missions.FindAll(Won).Count;
		int rewards = Outbreak.Available(0) + Outbreak.Available(1) + Outbreak.Available(2);
		return "Outbreaks. A new disease every day, each with its own mutators. " + GameRef.Count(playable, "outbreak") + " to play" + ((completed > 0) ? (", " + completed + " completed") : "") + ((missions.Count > playable) ? (", " + (missions.Count - playable) + " on the way") : "") + ". " + ((rewards > 0) ? ("You have " + GameRef.Count(rewards, "reward") + " to choose. ") : "") + "Enter plays an outbreak, Space reads its disease, mutators and time left. Tab moves to your rewards.";
	}

	protected override void AddRows()
	{
		Group("Outbreaks");
		List<object> missions = Missions();
		if (missions.Count == 0)
		{
			Text("none", "No outbreaks listed");
		}
		foreach (object found in missions)
		{
			object mission = found;
			int seed = GameRef.Int(mission, "seed");
			AccessibleItem item = Row("mission " + seed, GameRef.Text(mission, "name") ?? ("Outbreak " + seed), ItemRole.ListItem, delegate
			{
				Play(mission);
			}, () => Detail(mission));
			item.ValueProvider = () => Summary(mission);
			item.OnFocus = delegate
			{
				GameRef.TryCall(Target, "OnClickMission", seed);
			};
		}
		Group("Rewards");
		for (int i = 0; i < 3; i++)
		{
			int bar = i;
			Row("bar " + bar, Outbreak.BarName(bar), ItemRole.Button, delegate
			{
				GameRef.Call(Target, "OnClickRewards", bar);
			}, () => GameRef.Sentence(Outbreak.BarName(bar), Outbreak.Progress(bar), "Winning outbreaks earns points here. Each reward permanently improves your plague in outbreaks", "Enter opens it")).ValueProvider = () => Outbreak.Progress(bar);
		}
		Group("Records");
		if (GameRef.TryCall(Outbreak.Controller, "GetTable") is IList table && table.Count > 5)
		{
			Text("total", GameRef.Clean(table[1] + " " + table[2]));
			Text("completed", GameRef.Clean(table[4] + " " + table[5]));
		}
		Row("report", "Global report for the outbreak you last moved to", ItemRole.Button, delegate
		{
			if (GameRef.Int(Target, "selectedSeed", -1) < 0)
			{
				Say("Move to an outbreak you can play first.");
				return;
			}
			GameRef.Call(Target, "OnClickScore");
		}, () => "Shows how your score on that outbreak compares with everyone else's.");
	}

	private static string TimeLeft(object mission)
	{
		return GameRef.Clean(GameRef.TryCall(Outbreak.Controller, "GetTimeRemainingForSeedAsText", GameRef.Int(mission, "seed"), true) as string);
	}

	private static string Hardness(object mission)
	{
		return (GameRef.TryCall(mission, "CalculateRelativePowerLevel") as int?) switch
		{
			1 => "easy for you", 
			2 => "a fair match for you", 
			3 => "hard for you", 
			_ => null, 
		};
	}

	private static string Summary(object mission)
	{
		string disease = GameRef.DiseaseName(GameRef.TryCall(mission, "GetDiseaseType"));
		if (!Playable(mission))
		{
			return disease + ", not open yet";
		}
		string bonus = (GameRef.TryCall(mission, "IsBonus") is bool isBonus && isBonus) ? ", bonus" : "";
		if (Won(mission))
		{
			return disease + bonus + ", completed, score " + GameRef.TryCall(mission, "GetCachedScore");
		}
		return disease + bonus + ", biosecurity level " + GameRef.Int(mission, "ambition") + ", " + Hardness(mission);
	}

	private static string Detail(object mission)
	{
		List<string> parts = new List<string>
		{
			GameRef.Text(mission, "name"),
			GameRef.DiseaseName(GameRef.TryCall(mission, "GetDiseaseType")),
			GameRef.Clean(GameRef.TryCall(mission, "GenerateDescription") as string),
			"Biosecurity level " + GameRef.Int(mission, "ambition") + ", " + Hardness(mission)
		};
		foreach (object mod in GameRef.Get(mission, "mapmods") as IEnumerable ?? new object[0])
		{
			if (!GameRef.Bool(mod, "display_hide"))
			{
				parts.Add("Mutator: " + GameRef.Clean(GameRef.TryCall(mod, "GetTitle") as string));
				parts.Add(GameRef.Clean(GameRef.TryCall(mod, "GetDescription") as string));
			}
		}
		if (GameRef.TryCall(mission, "GetTable") is IList table)
		{
			for (int i = 0; i + 2 < table.Count; i += 3)
			{
				string value = table[i + 2] as string;
				parts.Add(table[i + 1] + " " + ((value == "-") ? "none yet" : value));
			}
		}
		if (Playable(mission))
		{
			parts.Add(TimeLeft(mission));
		}
		List<string> points = new List<string>();
		for (int bar = 0; bar < 3; bar++)
		{
			if (GameRef.TryCall(mission, "GetXpForBar", bar) is int xp && xp > 0)
			{
				points.Add(xp + " for " + Outbreak.BarName(bar));
			}
		}
		if (points.Count > 0 && !Won(mission))
		{
			parts.Add("Winning earns reward points: " + string.Join(", ", points.ToArray()));
		}
		return GameRef.Sentence(parts.ToArray());
	}

	private void Play(object mission)
	{
		if (!Playable(mission))
		{
			IList table = GameRef.TryCall(mission, "GetTable") as IList;
			Say(GameRef.Sentence("This outbreak is not open yet", (table != null && table.Count > 2) ? (table[1] + " " + table[2]) : null));
			return;
		}
		GameRef.Call(Target, "OnClickMission", GameRef.Int(mission, "seed"));
		GsContinue.ResolveContinue(Target)?.Invoke();
	}
}

public sealed class OutbreakLoadoutBinder : SetupListBinder
{
	public override string TargetTypeName => "CGSOutbreakLoadoutSubScreen";

	public override string[] RequiredGameMembers => new string[] { "CGSOutbreakLoadoutSubScreen.buttons", "CGSOutbreakLoadoutSubScreen.OnClickLoadout", "LoadoutButton.loadoutIndex", "LoadoutButton.loadoutTitle", "LoadoutButton.loadoutText" };

	protected override string Title => "Outbreak starting point";

	private List<Component> Loadouts()
	{
		List<Component> shown = new List<Component>();
		foreach (object found in GameRef.Get(Target, "buttons") as IEnumerable ?? new object[0])
		{
			if (found is Component button && button != null && button.gameObject.activeSelf)
			{
				shown.Add(button);
			}
		}
		return shown;
	}

	private static string Bonuses(Component button)
	{
		string text = GameRef.Get(button, "loadoutText.text") as string ?? "";
		List<string> lines = new List<string>();
		foreach (string line in text.Split('\n'))
		{
			string clean = GameRef.Clean(line)?.TrimEnd('!', ' ');
			if (!string.IsNullOrEmpty(clean))
			{
				lines.Add(clean);
			}
		}
		return string.Join(", ", lines.ToArray());
	}

	protected override bool Ready => Loadouts().Count > 0;

	protected override string Signature()
	{
		StringBuilder all = new StringBuilder();
		foreach (Component button in Loadouts())
		{
			all.Append(GameRef.Text(button, "loadoutTitle.text")).Append(Bonuses(button)).Append(';');
		}
		return all.ToString();
	}

	protected override string Header()
	{
		return "Choose where the outbreak starts. " + GameRef.Count(Loadouts().Count, "choice") + ", each a country with its own bonuses. Enter picks one and carries on.";
	}

	protected override void AddRows()
	{
		foreach (Component found in Loadouts())
		{
			Component button = found;
			int index = GameRef.Int(button, "loadoutIndex");
			string bonuses = Bonuses(button);
			Row("loadout " + index, GameRef.Text(button, "loadoutTitle.text") ?? ("Choice " + (index + 1)), ItemRole.ListItem, delegate
			{
				GameRef.Call(Target, "OnClickLoadout", index);
			}, () => GameRef.Sentence(GameRef.Text(button, "loadoutTitle.text"), bonuses, "Enter starts here")).Value = (bonuses.Length > 0) ? bonuses : "no bonuses";
		}
	}
}

public sealed class OutbreakRewardsBinder : SetupListBinder
{
	public override string TargetTypeName => "CGSOutbreakRewardsSubScreen";

	public override string[] RequiredGameMembers => new string[] { "CGSOutbreakRewardsSubScreen.buttons", "CGSOutbreakRewardsSubScreen.OnClickReward", "CGSOutbreakRewardsSubScreen.rewardBar", "CGSOutbreakRewardsSubScreen.titleLabel", "CGSOutbreakRewardsSubScreen.descriptionLabel", "RewardButton.reward", "RewardButton.rewardName", "RewardButton.rewardDescription", "RewardController.CanAffordReward" };

	protected override string Title => "Outbreak rewards";

	private int Bar => GameRef.Int(Target, "rewardBar");

	internal static List<Component> Shown(MonoBehaviour target)
	{
		List<Component> shown = new List<Component>();
		foreach (object found in GameRef.Get(target, "buttons") as IEnumerable ?? new object[0])
		{
			if (found is Component button && button != null && button.gameObject.activeSelf)
			{
				shown.Add(button);
			}
		}
		return shown;
	}

	// The arrow marks a stronger version of a gene.
	internal static string RewardName(Component button)
	{
		return (GameRef.Text(button, "rewardName.text") ?? "Reward").Replace("\u2191", "upgrade");
	}

	private static bool Affordable(Component button)
	{
		return GameRef.TryCall(Outbreak.Rewards, "CanAffordReward", GameRef.Int(button, "reward.id")) is bool can && can;
	}

	protected override string Signature()
	{
		StringBuilder all = new StringBuilder().Append(Bar);
		foreach (Component button in Shown(Target))
		{
			all.Append(GameRef.Text(button, "rewardName.text")).Append(Affordable(button)).Append(';');
		}
		return all.ToString();
	}

	protected override string Header()
	{
		int rewards = Shown(Target).Count;
		return GameRef.Sentence(GameRef.Text(Target, "titleLabel.text"), GameRef.Text(Target, "descriptionLabel.text"), "You are at " + Outbreak.Progress(Bar), (rewards == 0) ? "You have every reward here" : (GameRef.Count(rewards, "reward") + " on offer. Enter chooses one, after asking"));
	}

	protected override void OnRowsChanged()
	{
		Say(Header());
	}

	protected override void AddRows()
	{
		foreach (Component found in Shown(Target))
		{
			Component button = found;
			string name = RewardName(button);
			string what = GameRef.Text(button, "rewardDescription.text");
			Row("reward " + GameRef.Int(button, "reward.id"), name, ItemRole.ListItem, delegate
			{
				GameRef.Call(Target, "OnClickReward", GameRef.Get(button, "reward"));
			}, () => GameRef.Sentence(name, what, Affordable(button) ? "Enter chooses it" : "Win more outbreaks to afford it")).ValueProvider = () => what + (Affordable(button) ? "" : ", not enough points yet");
		}
		Row("chosen", "Show the rewards you already have", ItemRole.Button, GsContinue.ResolveContinue(Target));
	}
}

public sealed class OutbreakRewardsListBinder : SetupListBinder
{
	public override string TargetTypeName => "CGSOutbreakRewardsListSubScreen";

	public override string[] RequiredGameMembers => new string[] { "CGSOutbreakRewardsListSubScreen.buttons", "CGSOutbreakRewardsListSubScreen.titleLabel" };

	protected override string Title => "Rewards you have";

	protected override string Signature()
	{
		return GameRef.Text(Target, "titleLabel.text") + OutbreakRewardsBinder.Shown(Target).Count;
	}

	protected override string Header()
	{
		int rewards = OutbreakRewardsBinder.Shown(Target).Count;
		return GameRef.Sentence(GameRef.Text(Target, "titleLabel.text"), (rewards == 0) ? "You have not chosen any rewards here yet. Backspace goes back" : ("You have " + GameRef.Count(rewards, "reward")));
	}

	protected override void AddRows()
	{
		int n = 0;
		foreach (Component button in OutbreakRewardsBinder.Shown(Target))
		{
			Text("reward " + n++, OutbreakRewardsBinder.RewardName(button)).Value = GameRef.Text(button, "rewardDescription.text");
		}
		if (n == 0)
		{
			Text("none", "No rewards yet");
		}
	}
}
