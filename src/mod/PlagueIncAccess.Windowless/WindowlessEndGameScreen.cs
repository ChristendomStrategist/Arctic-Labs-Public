using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Plugin.Binders;
using UnityEngine;

namespace PlagueIncAccess.Windowless;

public sealed class WindowlessEndGameScreen : WindowlessScreen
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

	private sealed class EndAction
	{
		public string Label;

		public string What;

		public Func<Gate> Available;

		public Func<string> Note;

		public Action Run;

		public string Group;

		public bool EndsTheGame;
	}

	private sealed class Result
	{
		public WeakReference Source;

		public bool WonKnown;

		public bool Won;

		public string Why;

		public string WhyExtra;

		public bool ScoreKnown;

		public long Score;

		public string ScoreLabel = "Final score,";

		public string ScoreExplain;

		public bool RatingKnown;

		public int Rating;

		public int RatingMax;

		public string RatingWhy;

		public int Days;

		public long Infected;

		public long Dead;

		public long Healthy;

		public long Killed;

		public bool HasCasualties;

		public string ThirdCounterLabel;

		public long ThirdCounter;

		public bool HasApes;

		public long ApeHealthy;

		public long ApeInfected;

		public long ApeDead;

		public string CureLabel = "Cure progress";

		public float CureRatio;

		public string CureDetail = "";

		public string ComplexityLabel = "Genetic complexity";

		public string ComplexityValue = "unknown";

		public string ComplexityDetail = "";

		public string RunDetail = "";

		public object SourceTarget
		{
			get
			{
				try
				{
					return (Source != null && Source.IsAlive) ? Source.Target : null;
				}
				catch
				{
					return null;
				}
			}
		}
	}

	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private const BindingFlags SF = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private static readonly string TagOutcome = "endgame.outcome";

	private static readonly string TagScore = "endgame.score";

	private static readonly string TagRating = "endgame.rating";

	private static readonly string TagDays = "endgame.days";

	private static readonly string TagInfected = "endgame.infected";

	private static readonly string TagDead = "endgame.dead";

	private static readonly string TagHealthy = "endgame.healthy";

	private static readonly string TagZombie = "endgame.zombie";

	private static readonly string TagApes = "endgame.apes";

	private static readonly string TagCure = "endgame.cure";

	private static readonly string TagComplexity = "endgame.complexity";

	private static readonly string TagRun = "endgame.run";

	private const string GResult = "Result";

	private const string GStats = "Statistics";

	private const string GActions = "Actions";

	private const string GReplay = "Replay";

	private const string GShare = "Share";

	private const string GLeave = "Leave";

	private const int SpeedPaused = 0;

	private const int SpeedPlay = 4;

	private const int SpeedFast = 8;

	private const int SpeedSuperFast = 15;

	private static readonly int[] ClassicScoreThresholds = new int[5] { 40, 2500, 5000, 30000, 100000 };

	private readonly List<EndAction> _actions = new List<EndAction>();

	private Result _result;

	public override string Title
	{
		get
		{
			try
			{
				Result result = Snapshot();
				if (result == null || !result.WonKnown)
				{
					return "Game results";
				}
				return result.Won ? "Victory, game results" : "Defeat, game results";
			}
			catch
			{
				return "Game results";
			}
		}
	}

	public WindowlessEndGameScreen()
	{
		_actions.Add(new EndAction
		{
			Label = "Retry",
			Group = "Actions",
			What = "Starts the same game type again with the same scenario, skipping straight past disease, genes and naming.",
			Available = RetryGate,
			EndsTheGame = true,
			Run = delegate
			{
				InvokeOnEndScreen("OnClickRetry");
			}
		});
		_actions.Add(new EndAction
		{
			Label = "Play the replay",
			Group = "Replay",
			What = "Runs the replay at normal speed.",
			Available = ReplayGate,
			Note = SpeedNote,
			Run = delegate
			{
				SetReplaySpeed(4, "OnClickPlayReplay", "Playing the replay");
			}
		});
		_actions.Add(new EndAction
		{
			Label = "Pause the replay",
			Group = "Replay",
			What = "Stops the replay where it is.",
			Available = ReplayGate,
			Note = SpeedNote,
			Run = delegate
			{
				SetReplaySpeed(0, "OnClickPauseReplay", "Replay paused");
			}
		});
		_actions.Add(new EndAction
		{
			Label = "Fast replay",
			Group = "Replay",
			What = "Runs the replay at double speed.",
			Available = ReplayGate,
			Note = SpeedNote,
			Run = delegate
			{
				SetReplaySpeed(8, "OnClickFastReplay", "Fast replay");
			}
		});
		_actions.Add(new EndAction
		{
			Label = "Super fast replay",
			Group = "Replay",
			What = "Runs the replay at the fastest speed.",
			Available = ReplayGate,
			Note = SpeedNote,
			Run = delegate
			{
				SetReplaySpeed(15, "OnClickSuperFastReplay", "Super fast replay");
			}
		});
		_actions.Add(new EndAction
		{
			Label = "Restart the replay",
			Group = "Replay",
			What = "Rewinds the replay to day zero and plays it again.",
			Available = ReplayGate,
			Note = () => "If nothing happens, wait a second and press Enter again: the game ignores a restart within one second of the last one.",
			Run = delegate
			{
				AccessibilityMgr.ReplayWanted = true;
				InvokeOnEndScreen("OnClickRestartReplay");
			}
		});
		_actions.Add(new EndAction
		{
			Label = "Share to Facebook",
			Group = "Share",
			What = "Opens Facebook in your browser with a message about this run.",
			Available = ShareGate,
			Note = ShareNote,
			Run = delegate
			{
				InvokeOnEndScreen("OnClickShareFacebook");
			}
		});
		_actions.Add(new EndAction
		{
			Label = "Share to Twitter",
			Group = "Share",
			What = "Opens Twitter in your browser with a message about this run.",
			Available = ShareGate,
			Note = ShareNote,
			Run = delegate
			{
				InvokeOnEndScreen("OnClickShareTwitter");
			}
		});
		_actions.Add(new EndAction
		{
			Label = "Share by email",
			Group = "Share",
			What = "Opens your email program with a message about this run.",
			Available = ShareGate,
			Note = ShareNote,
			Run = delegate
			{
				InvokeOnEndScreen("OnClickShareEmail");
			}
		});
		_actions.Add(new EndAction
		{
			Label = "Main menu",
			Group = "Leave",
			What = "Ends the run and returns to the menu you started it from. Custom scenarios may ask you to rate them on the way out.",
			Available = ExitGate,
			EndsTheGame = true,
			Run = delegate
			{
				InvokeOnEndScreen("OnClickExit");
			}
		});
	}

	public string Outcome()
	{
		try
		{
			Result result = Snapshot();
			if (result == null)
			{
				return "The game has ended. The result could not be read.";
			}
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.Append((!result.WonKnown) ? "Game over." : (result.Won ? "Victory." : "Defeat."));
			if (!string.IsNullOrEmpty(result.Why))
			{
				stringBuilder.Append(' ');
				stringBuilder.Append(result.Why);
				Punctuate(stringBuilder);
			}
			if (result.Days > 0)
			{
				stringBuilder.Append(" Day ").Append(result.Days).Append('.');
			}
			if (result.ScoreKnown)
			{
				stringBuilder.Append(' ').Append(result.ScoreLabel).Append(' ')
					.Append(result.Score.ToString("n0", CultureInfo.InvariantCulture))
					.Append('.');
			}
			if (result.HasCasualties)
			{
				stringBuilder.Append(' ').Append(Pop(result.Dead)).Append(" dead, ")
					.Append(Pop(result.Infected))
					.Append(" infected.");
			}
			return stringBuilder.ToString();
		}
		catch (Exception e)
		{
			PIALog.Error("WindowlessEndGameScreen.Outcome", e);
			return "The game has ended.";
		}
	}

	protected override bool PopulationWords => true;

	protected override void BuildRows(List<ModelRow> rows)
	{
		Result r = Snapshot();
		BuildResultRows(rows, r);
		foreach (EndAction action in _actions)
		{
			EndAction a = action;
			Gate gate = Evaluate(a);
			string label = (gate.Ok ? a.Label : (a.Label + ", unavailable, " + (gate.Reason ?? "not available right now")));
			rows.Add(new ModelRow
			{
				Label = label,
				Group = a.Group,
				Tag = a,
				Detail = () => Describe(a),
				Commit = delegate
				{
					Commit(a);
				}
			});
		}
	}

	private void BuildResultRows(List<ModelRow> rows, Result r)
	{
		if (r == null)
		{
			rows.Add(new ModelRow
			{
				Label = "The game has ended. The result could not be read",
				Group = "Result",
				Tag = TagOutcome,
				Detail = () => "The run's data was not readable, so no statistics can be shown. The actions below still work."
			});
			return;
		}
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append((!r.WonKnown) ? "Game over" : (r.Won ? "Victory" : "Defeat"));
		if (!string.IsNullOrEmpty(r.Why))
		{
			stringBuilder.Append(". ");
			stringBuilder.Append(r.Why);
		}
		rows.Add(new ModelRow
		{
			Label = Trim(stringBuilder.ToString()),
			Group = "Result",
			Tag = TagOutcome,
			Detail = () => OutcomeDetail(r)
		});
		rows.Add(new ModelRow
		{
			Label = (r.ScoreKnown ? (r.ScoreLabel + " " + r.Score.ToString("n0", CultureInfo.InvariantCulture)) : (r.ScoreLabel + " not recorded")),
			Group = "Statistics",
			Tag = TagScore,
			Detail = () => ScoreDetail(r)
		});
		rows.Add(new ModelRow
		{
			Label = (r.RatingKnown ? ("Rating, " + r.Rating + " of " + r.RatingMax + " biohazards") : ("Rating, " + (r.RatingWhy ?? "not recorded for this mode"))),
			Group = "Statistics",
			Tag = TagRating,
			Detail = () => (!r.RatingKnown) ? ("This game mode does not award biohazard marks." + ((r.RatingWhy == null) ? "" : (" " + r.RatingWhy + "."))) : ("The end screen shows " + r.Rating + " of " + r.RatingMax + " biohazard marks lit. " + ((r.WonKnown && !r.Won) ? "A lost run only ever lights the first mark." : "More marks need a higher score."))
		});
		if (r.ScoreLabel?.StartsWith("Time in days") != true)
		{
			rows.Add(new ModelRow
			{
				Label = ((r.Days > 0) ? ("Days, " + r.Days) : "Days, not recorded"),
				Group = "Statistics",
				Tag = TagDays,
				Detail = () => (r.Days <= 0) ? "The length of the run was not recorded." : ("The run lasted " + r.Days + ((r.Days == 1) ? " day." : " days."))
			});
		}
		rows.Add(new ModelRow
		{
			Label = "Infected, " + Pop(r.Infected),
			Group = "Statistics",
			Tag = TagInfected,
			Detail = () => "Total infected: " + Exact(r.Infected) + "."
		});
		rows.Add(new ModelRow
		{
			Label = "Dead, " + Pop(r.Dead),
			Group = "Statistics",
			Tag = TagDead,
			Detail = () => "Total dead: " + Exact(r.Dead) + "." + ((r.Killed > 0 && r.Killed != r.Dead) ? (" Killed by your disease: " + Exact(r.Killed) + ".") : string.Empty)
		});
		rows.Add(new ModelRow
		{
			Label = "Healthy, " + Pop(r.Healthy),
			Group = "Statistics",
			Tag = TagHealthy,
			Detail = () => "Still healthy: " + Exact(r.Healthy) + "."
		});
		if (r.ThirdCounterLabel != null)
		{
			rows.Add(new ModelRow
			{
				Label = r.ThirdCounterLabel + ", " + Pop(r.ThirdCounter),
				Group = "Statistics",
				Tag = TagZombie,
				Detail = () => r.ThirdCounterLabel + ": " + Exact(r.ThirdCounter) + "."
			});
		}
		if (r.HasApes)
		{
			rows.Add(new ModelRow
			{
				Label = "Apes, " + Pop(r.ApeInfected) + " infected",
				Group = "Statistics",
				Tag = TagApes,
				Detail = () => "Apes: " + Exact(r.ApeHealthy) + " healthy, " + Exact(r.ApeInfected) + " infected, " + Exact(r.ApeDead) + " dead."
			});
		}
		rows.Add(new ModelRow
		{
			Label = r.CureLabel + ", " + Percent(r.CureRatio),
			Group = "Statistics",
			Tag = TagCure,
			Detail = () => r.CureDetail
		});
		rows.Add(new ModelRow
		{
			Label = r.ComplexityLabel + ", " + r.ComplexityValue,
			Group = "Statistics",
			Tag = TagComplexity,
			Detail = () => r.ComplexityDetail
		});
		rows.Add(new ModelRow
		{
			Label = "Run details",
			Group = "Statistics",
			Tag = TagRun,
			Detail = () => r.RunDetail
		});
	}

	private static string OutcomeDetail(Result r)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append((!r.WonKnown) ? "The game has ended; whether you won could not be read." : (r.Won ? "You won this run." : "You lost this run."));
		if (!string.IsNullOrEmpty(r.Why))
		{
			stringBuilder.Append(' ');
			stringBuilder.Append(r.Why);
			Punctuate(stringBuilder);
		}
		if (!string.IsNullOrEmpty(r.WhyExtra))
		{
			stringBuilder.Append(' ');
			stringBuilder.Append(r.WhyExtra);
			Punctuate(stringBuilder);
		}
		if (r.WonKnown && !r.Won && string.IsNullOrEmpty(r.Why))
		{
			stringBuilder.Append(" This game does not record a reason for a single player defeat, so only the figures above are known.");
		}
		return stringBuilder.ToString();
	}

	private static string ScoreDetail(Result r)
	{
		StringBuilder stringBuilder = new StringBuilder();
		if (r.ScoreKnown)
		{
			stringBuilder.Append(r.ScoreLabel).Append(' ').Append(r.Score.ToString("n0", CultureInfo.InvariantCulture))
				.Append('.');
		}
		else
		{
			stringBuilder.Append("No score was recorded for this run.");
		}
		if (!string.IsNullOrEmpty(r.ScoreExplain))
		{
			stringBuilder.Append(' ');
			stringBuilder.Append(r.ScoreExplain);
		}
		return stringBuilder.ToString();
	}

	private Result Snapshot()
	{
		try
		{
			object obj = MyDisease();
			if (obj == null)
			{
				return _result;
			}
			if (_result != null && _result.SourceTarget == obj)
			{
				return _result;
			}
			if (_result == null || Flag(WorldObj(), "gameEnded"))
			{
				_result = Capture(obj);
			}
		}
		catch (Exception e)
		{
			PIALog.Error("WindowlessEndGameScreen.Snapshot", e);
		}
		return _result;
	}

	private static Result Capture(object d)
	{
		Result result = new Result
		{
			Source = new WeakReference(d)
		};
		object world = WorldObj();
		bool? flag = Won(world, d);
		result.WonKnown = flag.HasValue;
		result.Won = flag == true;
		result.Why = WhyText(world, d, result.Won);
		result.WhyExtra = WhyExtra(d, result.Won);
		result.Days = (int)Num(d, "turnNumber");
		result.Infected = Num(d, "totalInfected");
		result.Dead = Num(d, "totalDead");
		result.Healthy = Num(d, "totalUninfected");
		result.Killed = Num(d, "totalKilled");
		result.HasCasualties = result.Infected > 0 || result.Dead > 0;
		string text = EnumName(Get(d, "diseaseType"));
		bool flag2 = Flag(d, "isCure") || text == "CURE";
		if (flag2)
		{
			result.ThirdCounterLabel = "Recovered";
			result.ThirdCounter = Num(d, "totalHealthyRecovered");
		}
		else if (text == "NECROA")
		{
			result.ThirdCounterLabel = "Zombies";
			result.ThirdCounter = Num(d, "totalZombie");
		}
		if (text == "SIMIAN_FLU")
		{
			result.HasApes = true;
			result.ApeHealthy = (long)Real(d, "apeTotalHealthy");
			result.ApeInfected = (long)Real(d, "apeTotalInfected");
			result.ApeDead = (long)Real(d, "apeTotalDead");
		}
		CaptureCureBar(result, d, flag2);
		CaptureComplexity(result, d, flag2);
		CaptureScore(result, world, d);
		result.RunDetail = RunDetail(d, flag2);
		return result;
	}

	private static void CaptureCureBar(Result r, object d, bool isCure)
	{
		if (isCure)
		{
			r.CureLabel = "Authority";
			r.CureRatio = Clamp01(Real(d, "authority"));
			r.CureDetail = "Authority left when the run ended: " + Percent(r.CureRatio) + ". Authority reaching zero is how a Cure run is lost.";
		}
		else if (Flag(d, "isXenolithType"))
		{
			r.CureLabel = "Resonance disruption";
			r.CureRatio = Clamp01(Real(d, "xenolithDeployment"));
			r.CureDetail = "Resonance disruption reached " + Percent(r.CureRatio) + ".";
		}
		else
		{
			r.CureLabel = "Cure progress";
			r.CureRatio = Clamp01(Real(d, "cureCompletePercent"));
			r.CureDetail = "The cure reached " + Percent(r.CureRatio) + "." + ((r.CureRatio >= 0.999f) ? " The cure was completed." : string.Empty);
		}
	}

	private static void CaptureComplexity(Result r, object d, bool isCure)
	{
		if (isCure)
		{
			float ratio = Clamp01(Real(d, "estimatedDeathRate"));
			r.ComplexityLabel = "Estimated death rate";
			r.ComplexityValue = Percent(ratio);
			r.ComplexityDetail = "The estimated death rate of the outbreak was " + Percent(ratio) + ".";
			return;
		}
		bool flag = Flag(d, "isXenolithType");
		float num = Real(d, flag ? "globalLethality" : "globalSeverity");
		long num2 = Num(d, "evoPoints") * 2 + Num(d, "evoPointsSpent");
		long num3 = (long)Math.Floor(num * (float)num2);
		string text = ((num3 > 18000) ? "Complex" : ((num3 > 6000) ? "Standard" : "Simple"));
		r.ComplexityLabel = (flag ? "XNA sequence" : "Genetic complexity");
		r.ComplexityValue = text;
		r.ComplexityDetail = r.ComplexityLabel + ": " + text + ". The game bands this from how severe your disease became and how much DNA it used; over eighteen thousand is complex, over six thousand is standard.";
	}

	private static void CaptureScore(Result r, object world, object d)
	{
		string text = EnumName(GameTypeValue());
		bool flag = Flag(world, "gameWon");
		object obj = CurrentScenario();
		if (text == "Outbreak")
		{
			object obj2 = Invoke(Get(world, "Mission"), "GetCachedScore");
			if (obj2 != null)
			{
				r.Score = Convert.ToInt64(obj2, CultureInfo.InvariantCulture);
				r.ScoreKnown = true;
			}
			r.ScoreLabel = "Total score,";
			r.ScoreExplain = "Outbreak scores come from the mission objectives.";
			r.RatingWhy = "outbreak mode does not use biohazard marks";
			return;
		}
		if (text == "SpeedRun")
		{
			r.Score = r.Days;
			r.ScoreKnown = r.Days > 0;
			r.ScoreLabel = "Time in days,";
			r.ScoreExplain = "In a speed run the score IS the number of days: fewer is better.";
			object obj3 = InvokeStatic("CGameManager", "GetSpeedrunScore", new object[2]
			{
				Get(d, "diseaseType"),
				r.Score
			});
			if (obj3 != null)
			{
				r.RatingMax = 5;
				r.Rating = (flag ? Convert.ToInt32(obj3, CultureInfo.InvariantCulture) : 0);
				r.RatingKnown = true;
			}
			return;
		}
		long? score = GetScore(d, flag, obj != null);
		if (score.HasValue)
		{
			r.Score = score.Value;
			r.ScoreKnown = true;
		}
		r.ScoreLabel = "Total score,";
		if (obj != null)
		{
			int[] array = RatingBands(Str(d, "scenario"));
			r.ScoreExplain = "Scenario runs are scored against the scenario's own bands.";
			if (array != null && r.ScoreKnown)
			{
				r.RatingMax = array.Length;
				r.Rating = (flag ? CountBands(r.Score, array) : 0);
				r.RatingKnown = true;
			}
		}
		else
		{
			r.ScoreExplain = "Score rises with how fast, how far and how lethally the disease spread, and with the difficulty.";
			if (r.ScoreKnown)
			{
				r.RatingMax = ClassicScoreThresholds.Length;
				r.Rating = (flag ? CountBands(r.Score, ClassicScoreThresholds) : ((r.Score >= ClassicScoreThresholds[0]) ? 1 : 0));
				r.RatingKnown = true;
			}
		}
	}

	private static int CountBands(long score, int[] bands)
	{
		int num = 0;
		for (int i = 0; i < bands.Length; i++)
		{
			if (i == 0 || score >= bands[i])
			{
				num++;
			}
		}
		return num;
	}

	private static int[] RatingBands(string scenarioId)
	{
		string name = "ScenarioRatingBands";
		switch (scenarioId)
		{
		case "board_game":
			name = "BoardGameRatingBands";
			break;
		case "fake_news":
			name = "FakeNewsRatingBands";
			break;
		case "mad_cow_disease":
			name = "MadCowDiseaseRatingBands";
			break;
		}
		try
		{
			return TypeOf("CGameManager")?.GetField(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) as int[];
		}
		catch
		{
			return null;
		}
	}

	private static long? GetScore(object d, bool won, bool scenario)
	{
		try
		{
			MethodInfo[] methods = d.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo in methods)
			{
				if (!(methodInfo.Name != "GetScore") && methodInfo.GetParameters().Length == 2)
				{
					object obj = methodInfo.Invoke(d, new object[2] { won, scenario });
					if (obj == null)
					{
						return null;
					}
					return Convert.ToInt64(obj, CultureInfo.InvariantCulture);
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static string RunDetail(object d, bool isCure)
	{
		List<string> list = new List<string>();
		string text = GameTypeName();
		if (!string.IsNullOrEmpty(text))
		{
			list.Add("Game type: " + text);
		}
		string text2 = CommittedDifficulty();
		if (!string.IsNullOrEmpty(text2))
		{
			list.Add("Difficulty: " + text2);
		}
		string text3 = PlagueName(d, isCure);
		if (!string.IsNullOrEmpty(text3))
		{
			list.Add("Plague: " + text3);
		}
		string text4 = Str(d, "name");
		if (!string.IsNullOrEmpty(text4))
		{
			list.Add("Named: " + text4);
		}
		string text5 = ScenarioTitle();
		if (!string.IsNullOrEmpty(text5))
		{
			list.Add("Scenario: " + text5);
		}
		if (list.Count != 0)
		{
			return string.Join(". ", list.ToArray()) + ".";
		}
		return "No details were recorded for this run.";
	}

	private static bool? Won(object world, object disease)
	{
		if (world == null)
		{
			return null;
		}
		bool flag;
		try
		{
			object obj = Get(world, "gameWon");
			if (obj == null)
			{
				return null;
			}
			flag = Convert.ToBoolean(obj);
		}
		catch
		{
			return null;
		}
		if (!flag)
		{
			return false;
		}
		try
		{
			if (TypeIs(world, "MPWorld"))
			{
				object obj3 = Get(world, "winner");
				if (obj3 != null && disease != null && obj3 != disease)
				{
					return false;
				}
			}
		}
		catch
		{
		}
		return true;
	}

	private static string WhyText(object world, object d, bool won)
	{
		string text = Str(d, "winLossScreenText");
		if (IsValidScenarioText(text))
		{
			string text2 = Localise(text);
			if (!string.IsNullOrEmpty(text2))
			{
				return FillTokens(text2, d);
			}
		}
		string text3 = ParamString(Get(d, "endMessageTitle"));
		if (!string.IsNullOrEmpty(text3))
		{
			return FillTokens(text3, d);
		}
		if (!won && EnumName(Get(d, "diseaseType")) == "CURE")
		{
			string text4 = AuthorityLossReason(d);
			if (!string.IsNullOrEmpty(text4))
			{
				return text4;
			}
		}
		if (!won)
		{
			string text5 = EnumName(Get(d, "defeatType"));
			if (text5 == "DEAD")
			{
				return "Your disease was wiped out";
			}
			if (text5 == "CURED")
			{
				return "Your disease was cured";
			}
		}
		return EnumName(Get(world, "gameEndResult")) switch
		{
			"Infected" => "The world was infected", 
			"Dead" => "The world's population was killed", 
			"Cured" => "The disease was cured", 
			"Disconnected" => "The game ended on a lost connection", 
			"Resigned" => "A player resigned", 
			"Destroyed" => "The disease was destroyed", 
			_ => null, 
		};
	}

	private static string WhyExtra(object d, bool won)
	{
		List<string> list = new List<string>();
		try
		{
			if (!won)
			{
				if (Clamp01(Real(d, "cureCompletePercent")) >= 0.999f)
				{
					list.Add("The cure was completed");
				}
				if (Num(d, "totalInfected") <= 0 && Num(d, "totalDead") > 0)
				{
					list.Add("Your disease had no hosts left");
				}
				if (Flag(d, "authorityFailFlag"))
				{
					list.Add("Your authority collapsed");
				}
			}
			else
			{
				if (Flag(d, "winInfectWorld"))
				{
					list.Add("Every host on Earth was infected");
				}
				if (Num(d, "totalUninfected") <= 0 && Num(d, "totalInfected") <= 0)
				{
					list.Add("Nobody healthy was left");
				}
			}
		}
		catch
		{
		}
		if (list.Count != 0)
		{
			return string.Join(". ", list.ToArray());
		}
		return null;
	}

	private static string AuthorityLossReason(object d)
	{
		try
		{
			if (!(d.GetType().GetMethod("GetAuthorityLossReasons", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { typeof(int) }, null)?.Invoke(d, new object[1] { 0 }) is IList { Count: not 0 } list))
			{
				return null;
			}
			object obj = list[0];
			if (obj == null)
			{
				return null;
			}
			string text;
			switch (EnumName(Get(obj, "type")))
			{
			case "AUTH_LOSS_PANIC":
				text = "Your authority collapsed, mostly from people panicking about the disease";
				break;
			case "AUTH_LOSS_DEATHS":
				text = "Your authority collapsed, mostly from too many people dying";
				break;
			case "AUTH_LOSS_SPREAD":
				text = "Your authority collapsed, mostly from too many countries being infected";
				break;
			case "AUTH_LOSS_COMPLIANCE":
				text = "Your authority collapsed, mostly from non-compliance";
				break;
			default:
				text = Str(obj, "description");
				if (string.IsNullOrEmpty(text))
				{
					return null;
				}
				text = "Your authority collapsed. Main cause: " + text;
				break;
			}
			float num = Real(obj, "total");
			if (num > 0f)
			{
				text = text + ", costing " + num.ToString("0", CultureInfo.InvariantCulture) + " points of authority";
			}
			return text;
		}
		catch
		{
			return null;
		}
	}

	private static Gate RetryGate()
	{
		if (StaticFlag("CGameManager", "IsMultiplayerGame"))
		{
			return Gate.No("retry is not offered in multiplayer");
		}
		if (StaticFlag("CGameManager", "IsOutbreakGame"))
		{
			return Gate.No("retry is not offered in outbreak mode");
		}
		if (TutorialHoldingButtons())
		{
			return Gate.No("a tutorial step is holding the buttons, finish it first");
		}
		if (EndScreenObj() == null)
		{
			return Gate.No("the results screen has not loaded yet");
		}
		return Gate.Yes();
	}

	private static Gate ReplayGate()
	{
		if (!OnStatsScreen())
		{
			return Gate.No("open the statistics screen first");
		}
		object obj = GameObj();
		if (obj == null)
		{
			return Gate.Yes();
		}
		try
		{
			object obj2 = Get(obj, "HasReplayData");
			if (obj2 != null && !Convert.ToBoolean(obj2))
			{
				return Gate.No("this run has no replay data saved");
			}
		}
		catch
		{
		}
		return Gate.Yes();
	}

	private static Gate ShareGate()
	{
		if (!OnStatsScreen())
		{
			return Gate.No("open the statistics screen first");
		}
		if (TutorialActive())
		{
			return Gate.No("a tutorial step is in progress");
		}
		if (!Alive(StaticField("CSocialShare", "instance")))
		{
			return Gate.No("sharing is not available in this build");
		}
		return Gate.Yes();
	}

	private static Gate ExitGate()
	{
		if (OnResultSplash())
		{
			return Gate.No("press Continue first, then use Main menu");
		}
		if (EndScreenObj() == null)
		{
			return Gate.No("the results screen has not loaded yet");
		}
		return Gate.Yes();
	}

	private static string SpeedNote()
	{
		int? num = CurrentSpeed();
		if (!num.HasValue)
		{
			return null;
		}
		if (num.Value <= 0)
		{
			return "The replay is paused.";
		}
		if (num.Value >= 15)
		{
			return "The replay is running super fast.";
		}
		if (num.Value >= 8)
		{
			return "The replay is running fast.";
		}
		return "The replay is running at normal speed.";
	}

	private static string ShareNote()
	{
		return "The message the game shares is written by the game and names your plague, the game mode and how long the run took.";
	}

	private static Gate Evaluate(EndAction a)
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
			PIALog.Error("WindowlessEndGame gate " + a.Label, e);
			return Gate.Yes();
		}
	}

	private static string Describe(EndAction a)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(a.Label).Append(". ");
		Gate gate = Evaluate(a);
		if (!gate.Ok)
		{
			stringBuilder.Append("Unavailable: ").Append(gate.Reason ?? "not available right now").Append(". ");
		}
		if (!string.IsNullOrEmpty(a.What))
		{
			stringBuilder.Append(a.What);
		}
		if (a.Note != null)
		{
			string value = null;
			try
			{
				value = a.Note();
			}
			catch
			{
			}
			if (!string.IsNullOrEmpty(value))
			{
				stringBuilder.Append(' ');
				stringBuilder.Append(value);
			}
		}
		return stringBuilder.ToString();
	}

	private void Commit(EndAction a)
	{
		Gate gate = Evaluate(a);
		if (!gate.Ok)
		{
			Say(a.Label + " is unavailable. " + (gate.Reason ?? "It cannot be used right now") + ".", interrupt: true);
			return;
		}
		if (a.Run == null)
		{
			Say(a.Label + " cannot be used from here.", interrupt: true);
			return;
		}
		object obj = (a.EndsTheGame ? GameObj() : null);
		try
		{
			a.Run();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			Say(a.Label + " failed.", interrupt: true);
			return;
		}
		if (a.EndsTheGame)
		{
			// A retry keeps the same game object, so the way to tell is whether this page is still up.
			object obj2 = GameObj();
			if (obj == obj2 && obj != null && EndScreenObj() is MonoBehaviour page && page != null && page.gameObject.activeInHierarchy)
			{
				Say(a.Label + " did not take effect.", interrupt: true);
			}
		}
	}

	private void InvokeOnEndScreen(string method)
	{
		object obj = EndScreenObj();
		if (obj == null)
		{
			Say("The results screen is not ready yet.", interrupt: true);
		}
		else
		{
			Invoke0(obj, method);
		}
	}

	private void InvokeOnResultScreen(string method)
	{
		object obj = ResultScreenObj();
		if (obj == null)
		{
			Say("The result screen is not ready yet.", interrupt: true);
		}
		else
		{
			Invoke0(obj, method);
		}
	}

	private void SetReplaySpeed(int speed, string publicFallback, string spoken)
	{
		AccessibilityMgr.ReplayWanted = speed > 0;
		object obj = EndScreenObj();
		if (obj == null)
		{
			Say("The results screen is not ready yet.", interrupt: true);
			return;
		}
		bool flag = false;
		try
		{
			Type type = obj.GetType();
			Type nestedType = type.GetNestedType("ReplaySpeed", BindingFlags.Public | BindingFlags.NonPublic);
			MethodInfo method = type.GetMethod("SetReplaySpeed", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (nestedType != null && nestedType.IsEnum && method != null)
			{
				method.Invoke(obj, new object[1] { Enum.ToObject(nestedType, speed) });
				flag = true;
			}
		}
		catch
		{
			flag = false;
		}
		if (!flag)
		{
			try
			{
				Invoke0(obj, publicFallback);
				flag = true;
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
				Say("The replay speed could not be changed.", interrupt: true);
				return;
			}
		}
		int? num = CurrentSpeed();
		if (num.HasValue && num.Value != speed)
		{
			Say("The replay speed did not change.", interrupt: true);
		}
		else
		{
			Say(spoken + ".", interrupt: true);
		}
	}

	private static void Invoke0(object target, string method)
	{
		if (target != null)
		{
			MethodInfo method2 = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
			if (method2 == null)
			{
				throw new MissingMethodException(target.GetType().Name + "." + method);
			}
			method2.Invoke(target, null);
		}
	}

	private static Type TypeOf(string name)
	{
		try
		{
			return TypeCache.Resolve(name);
		}
		catch
		{
			return null;
		}
	}

	private static object Cui()
	{
		try
		{
			return TypeOf("CUIManager")?.GetField("instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
		}
		catch
		{
			return null;
		}
	}

	private static object CurrentScreen()
	{
		try
		{
			object obj = Cui();
			if (obj == null)
			{
				return null;
			}
			object obj2 = obj.GetType().GetMethod("GetCurrentScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null)?.Invoke(obj, null);
			return Alive(obj2) ? obj2 : null;
		}
		catch
		{
			return null;
		}
	}

	private static bool OnResultSplash()
	{
		object obj = CurrentScreen();
		if (obj != null)
		{
			return obj.GetType().Name == "CResultScreen";
		}
		return false;
	}

	private static bool OnStatsScreen()
	{
		object obj = CurrentScreen();
		if (obj != null)
		{
			return obj.GetType().Name == "CEndGameScreen";
		}
		return false;
	}

	private static object EndScreenObj()
	{
		object obj = CurrentScreen();
		if (obj != null && obj.GetType().Name == "CEndGameScreen")
		{
			return obj;
		}
		object obj2 = ScreenByName(StaticFlag("CGameManager", "IsMultiplayerGame") ? "MP_EndScreen" : "EndScreen");
		if (Alive(obj2) && obj2.GetType().Name == "CEndGameScreen")
		{
			return obj2;
		}
		object obj3 = ScreenByType("CEndGameScreen");
		if (obj3 != null)
		{
			return obj3;
		}
		return FindInScene("CEndGameScreen");
	}

	private static object ResultScreenObj()
	{
		object obj = CurrentScreen();
		if (obj != null && obj.GetType().Name == "CResultScreen")
		{
			return obj;
		}
		object obj2 = ScreenByType("CResultScreen");
		if (obj2 != null)
		{
			return obj2;
		}
		return FindInScene("CResultScreen");
	}

	private static object ScreenByName(string screenName)
	{
		try
		{
			object obj = Cui();
			if (obj == null)
			{
				return null;
			}
			object obj2 = obj.GetType().GetMethod("GetScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { typeof(string) }, null)?.Invoke(obj, new object[1] { screenName });
			return Alive(obj2) ? obj2 : null;
		}
		catch
		{
			return null;
		}
	}

	private static object ScreenByType(string typeName)
	{
		try
		{
			object obj = Cui();
			if (!(obj?.GetType().GetField("mGameScreens", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) is IDictionary dictionary))
			{
				return null;
			}
			foreach (DictionaryEntry item in dictionary)
			{
				if (Alive(item.Value) && item.Value.GetType().Name == typeName)
				{
					return item.Value;
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static object FindInScene(string typeName)
	{
		try
		{
			Type type = TypeOf(typeName);
			if (type == null)
			{
				return null;
			}
			UnityEngine.Object @object = PlagueIncAccess.SceneFind.First(type);
			return (@object == null) ? null : @object;
		}
		catch
		{
			return null;
		}
	}

	private static Type GameOwnedType(string name)
	{
		try
		{
			Type type = TypeOf("CGameManager")?.Assembly.GetType(name, throwOnError: false);
			if (type != null)
			{
				return type;
			}
		}
		catch
		{
		}
		return TypeOf(name);
	}

	private static object WorldObj()
	{
		try
		{
			return GameOwnedType("World")?.GetField("instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
		}
		catch
		{
			return null;
		}
	}

	private static object GameObj()
	{
		try
		{
			return TypeOf("CGameManager")?.GetField("game", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
		}
		catch
		{
			return null;
		}
	}

	private static object MyDisease()
	{
		try
		{
			object o = TypeOf("CNetworkManager")?.GetField("network", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
			if (Alive(o))
			{
				object obj = Get(Get(o, "LocalPlayerInfo"), "disease");
				if (obj != null)
				{
					return obj;
				}
			}
		}
		catch
		{
		}
		try
		{
			return Get(TypeOf("CGameManager")?.GetField("localPlayerInfo", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null), "disease");
		}
		catch
		{
			return null;
		}
	}

	private static object CurrentScenario()
	{
		try
		{
			return Get(GameObj(), "CurrentLoadedScenario");
		}
		catch
		{
			return null;
		}
	}

	private static string ScenarioTitle()
	{
		try
		{
			string text = Str(Get(CurrentScenario(), "scenarioInformation"), "scenTitle");
			if (!IsValidScenarioText(text))
			{
				return null;
			}
			string text2 = Localise(text);
			return string.IsNullOrEmpty(text2) ? text : text2;
		}
		catch
		{
			return null;
		}
	}

	private static object GameTypeValue()
	{
		try
		{
			return TypeOf("CGameManager")?.GetField("gameType", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
		}
		catch
		{
			return null;
		}
	}

	private static string GameTypeName()
	{
		try
		{
			object obj = GameTypeValue();
			if (obj == null)
			{
				return null;
			}
			if (TypeOf("CGameManager")?.GetField("GameTypeNames", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) is IDictionary dictionary && dictionary.Contains(obj))
			{
				string text = dictionary[obj] as string;
				string text2 = Localise(text);
				if (!string.IsNullOrEmpty(text2))
				{
					return text2;
				}
				if (!string.IsNullOrEmpty(text))
				{
					return text;
				}
			}
			return Prettify(EnumName(obj));
		}
		catch
		{
			return null;
		}
	}

	private static string CommittedDifficulty()
	{
		try
		{
			object obj = Get(GameObj(), "Difficulty");
			if (obj == null)
			{
				return null;
			}
			int num = Convert.ToInt32(obj, CultureInfo.InvariantCulture);
			string text = InvokeStatic("CGameManager", "GetDifficultyLocalisedString", new object[2] { num, false }) as string;
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
			return num switch
			{
				0 => "Casual", 
				1 => "Normal", 
				2 => "Brutal", 
				3 => "Mega Brutal", 
				_ => null, 
			};
		}
		catch
		{
			return null;
		}
	}

	private static string PlagueName(object d, bool isCure)
	{
		try
		{
			object obj = (isCure ? Get(d, "cureScenario") : d);
			if (obj == null)
			{
				obj = d;
			}
			string text = InvokeStatic("CGameManager", "GetDiseaseNameLoc", new object[1] { obj }) as string;
			if (string.IsNullOrEmpty(text))
			{
				text = Prettify(EnumName(Get(d, "diseaseType")));
			}
			if (string.IsNullOrEmpty(text))
			{
				return null;
			}
			if (isCure && StaticFlag("CGameManager", "usingDiseaseX"))
			{
				text += " X";
			}
			return text;
		}
		catch
		{
			return null;
		}
	}

	private static int? CurrentSpeed()
	{
		try
		{
			object obj = GameObj();
			if (obj == null)
			{
				return null;
			}
			object obj2 = Get(obj, "WantedSpeed") ?? Get(obj, "ActualSpeed");
			if (obj2 == null)
			{
				return null;
			}
			return Convert.ToInt32(obj2, CultureInfo.InvariantCulture);
		}
		catch
		{
			return null;
		}
	}

	private static bool TutorialActive()
	{
		try
		{
			object obj = InvokeStatic("TutorialSystem", "IsModuleActive", new object[1] { "" });
			return obj != null && Convert.ToBoolean(obj);
		}
		catch
		{
			return false;
		}
	}

	private static bool TutorialHoldingButtons()
	{
		try
		{
			if (!StaticFlag("CGameManager", "IsTutorialGame"))
			{
				return false;
			}
			string[] array = new string[2] { "31A", "29A" };
			foreach (string text in array)
			{
				object obj = InvokeStatic("TutorialSystem", "IsModuleActive", new object[1] { text });
				if (obj != null && Convert.ToBoolean(obj))
				{
					return true;
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private static object Get(object o, string member)
	{
		if (o == null)
		{
			return null;
		}
		try
		{
			Type type = o.GetType();
			PropertyInfo property = type.GetProperty(member, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null && property.CanRead)
			{
				return property.GetValue(o, null);
			}
			return type.GetField(member, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(o);
		}
		catch
		{
			return null;
		}
	}

	private static long Num(object o, string member)
	{
		try
		{
			object obj = Get(o, member);
			return (obj == null) ? 0 : Convert.ToInt64(obj, CultureInfo.InvariantCulture);
		}
		catch
		{
			return 0L;
		}
	}

	private static float Real(object o, string member)
	{
		try
		{
			object obj = Get(o, member);
			return (obj == null) ? 0f : Convert.ToSingle(obj, CultureInfo.InvariantCulture);
		}
		catch
		{
			return 0f;
		}
	}

	private static bool Flag(object o, string member)
	{
		try
		{
			object obj = Get(o, member);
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

	private static string Str(object o, string member)
	{
		try
		{
			return Get(o, member) as string;
		}
		catch
		{
			return null;
		}
	}

	private static object Invoke(object target, string method)
	{
		try
		{
			return target?.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null)?.Invoke(target, null);
		}
		catch
		{
			return null;
		}
	}

	private static object InvokeStatic(string typeName, string method, object[] args)
	{
		try
		{
			Type type = TypeOf(typeName);
			if (type == null)
			{
				return null;
			}
			MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo in methods)
			{
				if (methodInfo.Name != method)
				{
					continue;
				}
				ParameterInfo[] parameters = methodInfo.GetParameters();
				if (parameters.Length != args.Length)
				{
					continue;
				}
				object[] array = new object[args.Length];
				bool flag = true;
				for (int j = 0; j < parameters.Length && flag; j++)
				{
					Type parameterType = parameters[j].ParameterType;
					object obj = args[j];
					if (obj == null)
					{
						flag = !parameterType.IsValueType;
					}
					else if (parameterType.IsInstanceOfType(obj))
					{
						array[j] = obj;
					}
					else if (parameterType.IsPrimitive && obj is IConvertible)
					{
						try
						{
							array[j] = Convert.ChangeType(obj, parameterType, CultureInfo.InvariantCulture);
						}
						catch
						{
							flag = false;
						}
					}
					else
					{
						flag = false;
					}
				}
				if (flag)
				{
					return methodInfo.Invoke(null, array);
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static object StaticField(string typeName, string member)
	{
		try
		{
			Type type = TypeOf(typeName);
			if (type == null)
			{
				return null;
			}
			PropertyInfo property = type.GetProperty(member, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null && property.CanRead)
			{
				return property.GetValue(null, null);
			}
			return type.GetField(member, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
		}
		catch
		{
			return null;
		}
	}

	private static bool StaticFlag(string typeName, string member)
	{
		try
		{
			object obj = StaticField(typeName, member);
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

	private static bool TypeIs(object o, string typeName)
	{
		if (o == null)
		{
			return false;
		}
		Type type = o.GetType();
		while (type != null)
		{
			if (type.Name == typeName)
			{
				return true;
			}
			type = type.BaseType;
		}
		return false;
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

	private static string EnumName(object boxedEnum)
	{
		try
		{
			if (boxedEnum == null)
			{
				return null;
			}
			if (!boxedEnum.GetType().IsEnum)
			{
				return null;
			}
			return boxedEnum.ToString();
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
			return string.IsNullOrEmpty(text) ? key : text;
		}
		catch
		{
			return key;
		}
	}

	private static string ParamString(object ps)
	{
		try
		{
			if (ps == null)
			{
				return null;
			}
			string text = Str(ps, "text");
			if (!IsValidScenarioText(text))
			{
				return null;
			}
			return Flag(ps, "useLocalisation") ? Localise(text) : text;
		}
		catch
		{
			return null;
		}
	}

	private static bool IsValidScenarioText(string s)
	{
		if (!string.IsNullOrEmpty(s))
		{
			return s != "0";
		}
		return false;
	}

	private static string FillTokens(string text, object d)
	{
		if (string.IsNullOrEmpty(text))
		{
			return text;
		}
		try
		{
			string newValue = Str(d, "name") ?? "your plague";
			string newValue2 = Num(d, "turnNumber").ToString(CultureInfo.InvariantCulture);
			text = text.Replace("%name", newValue).Replace("%plague", newValue).Replace("%days", newValue2)
				.Replace("%s", newValue)
				.Replace("%@", newValue);
			text = text.Replace("\\n", ". ").Replace("\n", ". ");
			return Trim(text);
		}
		catch
		{
			return text;
		}
	}

	private static string Prettify(string raw)
	{
		if (string.IsNullOrEmpty(raw))
		{
			return raw;
		}
		if (raw.IndexOf('_') < 0)
		{
			return raw;
		}
		string[] array = raw.Split('_');
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].Length != 0)
			{
				array[i] = char.ToUpperInvariant(array[i][0]) + array[i].Substring(1).ToLowerInvariant();
			}
		}
		return string.Join(" ", array);
	}

	private static string Trim(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return s;
		}
		return s.Trim().TrimEnd('.', ' ');
	}

	private static void Punctuate(StringBuilder sb)
	{
		if (sb.Length != 0)
		{
			char c = sb[sb.Length - 1];
			if (c != '.' && c != '!' && c != '?')
			{
				sb.Append('.');
			}
		}
	}

	private static string Percent(float ratio)
	{
		float num = ratio * 100f;
		if (num <= 0f)
		{
			return "0 percent";
		}
		if (num < 0.1f)
		{
			return "less than 0.1 percent";
		}
		if (num < 1f)
		{
			return num.ToString("0.0", CultureInfo.InvariantCulture) + " percent";
		}
		return num.ToString("0", CultureInfo.InvariantCulture) + " percent";
	}

	private static string Pop(long n)
	{
		if (n >= 1000000000)
		{
			return ((double)n / 1000000000.0).ToString("0.0", CultureInfo.InvariantCulture) + " billion";
		}
		if (n >= 1000000)
		{
			return ((double)n / 1000000.0).ToString("0.0", CultureInfo.InvariantCulture) + " million";
		}
		if (n >= 1000)
		{
			return ((double)n / 1000.0).ToString("0", CultureInfo.InvariantCulture) + " thousand";
		}
		return n.ToString(CultureInfo.InvariantCulture);
	}

	private static string Exact(long n)
	{
		return n.ToString("n0", CultureInfo.InvariantCulture);
	}

	private static float Clamp01(float v)
	{
		if (v < 0f)
		{
			return 0f;
		}
		if (v > 1f)
		{
			return 1f;
		}
		return v;
	}
}
