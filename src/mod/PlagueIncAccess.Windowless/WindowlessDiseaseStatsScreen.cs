using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Plugin.Binders;

namespace PlagueIncAccess.Windowless;

public sealed class WindowlessDiseaseStatsScreen : WindowlessScreen
{
	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private const BindingFlags SF = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private static readonly string TagRun = "diseasestats.run";

	private static readonly string TagOrigin = "diseasestats.origin";

	private static readonly string TagTraits = "diseasestats.traits";

	private static readonly string TagTransmit = "diseasestats.transmission";

	private static readonly string TagInfected = "diseasestats.infected";

	private static readonly string TagDead = "diseasestats.dead";

	private static readonly string TagHealthy = "diseasestats.healthy";

	private static readonly string TagCountries = "diseasestats.countries";

	private static readonly string TagCure = "diseasestats.cure";

	private static readonly string TagDna = "diseasestats.dna";

	private static readonly string TagZombies = "diseasestats.zombies";

	private static readonly string TagApes = "diseasestats.apes";

	private const string GRun = "Run";

	private const string GDisease = "Disease";

	private const string GOutbreak = "Outbreak";

	private const string GCure = "Cure";

	public object Disease { get; set; }

	public override string Title => "Disease statistics";

	protected override bool PopulationWords => true;

	protected override void BuildRows(List<ModelRow> rows)
	{
		object obj = Disease ?? ResolveDisease();
		if (obj != null)
		{
			bool flag = Flag(obj, "isCure");
			bool blind = flag && !Flag(obj, "diseaseNoticed");
			AddRun(rows, obj, flag);
			AddOrigin(rows, obj, flag);
			if (flag)
			{
				AddCureLethality(rows, obj, blind);
			}
			else
			{
				AddTraits(rows, obj);
				AddTransmission(rows, obj);
			}
			AddInfected(rows, obj, flag, blind);
			AddDead(rows, obj, flag, blind);
			if (!flag)
			{
				AddHealthy(rows, obj);
			}
			AddCountries(rows, obj);
			AddCureProgress(rows, obj);
			AddDna(rows, obj, flag);
			AddZombies(rows, obj);
			AddApes(rows, obj);
		}
	}

	private static void AddRun(List<ModelRow> rows, object d, bool cure)
	{
		string type = PlagueTypeName(d, cure);
		string diff = DifficultyName(d);
		int day = (int)Num(d, "turnNumber");
		string scenario = Str(d, "scenario");
		StringBuilder stringBuilder = new StringBuilder(cure ? "Cure, " : "Plague, ");
		stringBuilder.Append(type);
		if (!string.IsNullOrEmpty(diff))
		{
			stringBuilder.Append(", ").Append(diff);
		}
		if (day > 0)
		{
			stringBuilder.Append(", day ").Append(day.ToString(CultureInfo.InvariantCulture));
		}
		rows.Add(new ModelRow
		{
			Label = stringBuilder.ToString(),
			Group = "Run",
			Tag = TagRun,
			Detail = delegate
			{
				StringBuilder stringBuilder2 = new StringBuilder();
				stringBuilder2.Append(cure ? "You are running the cure effort against " : "You are playing ").Append(type).Append(".");
				if (!string.IsNullOrEmpty(diff))
				{
					stringBuilder2.Append(" Difficulty ").Append(diff).Append(".");
				}
				if (day > 0)
				{
					stringBuilder2.Append(" It is day ").Append(day.ToString(CultureInfo.InvariantCulture)).Append(".");
				}
				if (!string.IsNullOrEmpty(scenario))
				{
					stringBuilder2.Append(" Scenario ").Append(Prettify(scenario)).Append(".");
				}
				return stringBuilder2.ToString();
			}
		});
	}

	private static void AddOrigin(List<ModelRow> rows, object d, bool cure)
	{
		string where = NexusName(d, cure);
		string when = StartDateText(d, cure);
		List<string> list = new List<string>();
		if (!string.IsNullOrEmpty(where))
		{
			list.Add(where);
		}
		if (!string.IsNullOrEmpty(when))
		{
			list.Add(when);
		}
		if (list.Count == 0)
		{
			return;
		}
		rows.Add(new ModelRow
		{
			Label = "Origin, " + string.Join(", ", list.ToArray()),
			Group = "Run",
			Tag = TagOrigin,
			Detail = delegate
			{
				StringBuilder stringBuilder = new StringBuilder();
				if (cure)
				{
					stringBuilder.Append("The disease was first identified");
				}
				else
				{
					stringBuilder.Append("The outbreak began");
				}
				if (!string.IsNullOrEmpty(where))
				{
					stringBuilder.Append(" in ").Append(where);
				}
				if (!string.IsNullOrEmpty(when))
				{
					stringBuilder.Append(" on ").Append(when);
				}
				stringBuilder.Append(".");
				return stringBuilder.ToString();
			}
		});
	}

	private static void AddTraits(List<ModelRow> rows, object d)
	{
		float inf = Real(d, "globalInfectiousness");
		float sev = Real(d, "globalSeverity");
		float let = Real(d, "globalLethality");
		float infMax = Real(d, "globalInfectiousnessMax");
		float sevMax = Real(d, "globalSeverityMax");
		float letMax = Real(d, "globalLethalityMax");
		rows.Add(new ModelRow
		{
			Label = "Infectivity " + Figure(inf) + ", severity " + Figure(sev) + ", lethality " + Figure(let),
			Group = "Disease",
			Tag = TagTraits,
			Detail = delegate
			{
				StringBuilder stringBuilder = new StringBuilder();
				stringBuilder.Append("Infectivity ").Append(Figure(inf));
				if (infMax > 0f)
				{
					stringBuilder.Append(" of ").Append(Figure(infMax));
				}
				stringBuilder.Append(". Severity ").Append(Figure(sev));
				if (sevMax > 0f)
				{
					stringBuilder.Append(" of ").Append(Figure(sevMax));
				}
				stringBuilder.Append(". Lethality ").Append(Figure(let));
				if (letMax > 0f)
				{
					stringBuilder.Append(" of ").Append(Figure(letMax));
				}
				stringBuilder.Append(". Infectivity spreads the plague, severity drives DNA and public awareness, lethality kills. The second figure is the ceiling your evolutions have bought.");
				return stringBuilder.ToString();
			}
		});
	}

	private static void AddTransmission(List<ModelRow> rows, object d)
	{
		float land = Real(d, "globalLandRate");
		float sea = Real(d, "globalSeaRate");
		float air = Real(d, "globalAirRate");
		if (!(land <= 0f) || !(sea <= 0f) || !(air <= 0f))
		{
			rows.Add(new ModelRow
			{
				Label = "Transmission, land " + Figure(land) + ", sea " + Figure(sea) + ", air " + Figure(air),
				Group = "Disease",
				Tag = TagTransmit,
				Detail = () => "Land " + Figure(land) + ", sea " + Figure(sea) + ", air " + Figure(air) + ". These are how fast the plague crosses borders, ports and airports."
			});
		}
	}

	private static void AddCureLethality(List<ModelRow> rows, object d, bool blind)
	{
		if (blind)
		{
			rows.Add(new ModelRow
			{
				Label = "Estimated death rate, no data",
				Group = "Disease",
				Tag = TagTraits,
				Detail = () => "The disease has not been noticed yet, so no estimate exists."
			});
			return;
		}
		float rate = Real(d, "estimatedDeathRate") * 100f;
		rows.Add(new ModelRow
		{
			Label = "Estimated death rate, " + Figure(rate) + " percent",
			Group = "Disease",
			Tag = TagTraits,
			Detail = () => "Of everyone infected, an estimated " + Figure(rate) + " percent will die. This is the figure the game shows in the slot labelled genetic complexity during a cure game."
		});
	}

	private static void AddInfected(List<ModelRow> rows, object d, bool cure, bool blind)
	{
		if (blind)
		{
			rows.Add(new ModelRow
			{
				Label = "Infected, no data",
				Group = "Outbreak",
				Tag = TagInfected,
				Detail = () => "The disease has not been noticed yet, so infection figures are unavailable."
			});
			return;
		}
		long total = (cure ? Num(d, "totalInfectedIntelGUI") : Num(d, "totalInfected"));
		long today = (cure ? (Num(d, "totalInfectedIntelGUI") - Num(d, "lastTotalInfectedIntelGUI")) : Num(d, "infectedThisTurn"));
		if (today < 0)
		{
			today = 0L;
		}
		float pct = Ratio(d, "globalInfectedPercent");
		double avg = Dbl(d, "averageInfected");
		float weekly = Real(d, "infectedWeekly");
		rows.Add(new ModelRow
		{
			Label = "Infected, " + Pop(total) + ", " + Percent(pct) + " of the world",
			Group = "Outbreak",
			Tag = TagInfected,
			Detail = delegate
			{
				StringBuilder stringBuilder = new StringBuilder();
				stringBuilder.Append(Exact(total)).Append(" people are infected, ").Append(Percent(pct))
					.Append(" of the world. ");
				stringBuilder.Append(Exact(today)).Append((today == 1) ? " new infection today. " : " new infections today. ");
				if (cure)
				{
					if (weekly > 0f)
					{
						stringBuilder.Append("Weekly infection ").Append(Figure(weekly)).Append(" percent.");
					}
				}
				else if (avg > 0.0)
				{
					stringBuilder.Append(Exact((long)avg)).Append(" per day on average.");
				}
				return stringBuilder.ToString().TrimEnd();
			}
		});
	}

	private static void AddDead(List<ModelRow> rows, object d, bool cure, bool blind)
	{
		if (blind)
		{
			rows.Add(new ModelRow
			{
				Label = "Dead, no data",
				Group = "Outbreak",
				Tag = TagDead,
				Detail = () => "The disease has not been noticed yet, so death figures are unavailable."
			});
			return;
		}
		long total = (cure ? Num(d, "totalDeadIntelGUI") : Num(d, "totalDead"));
		long today = (cure ? (Num(d, "totalDeadIntelGUI") - Num(d, "lastTotalDeadIntelGUI")) : Num(d, "deadThisTurn"));
		if (today < 0)
		{
			today = 0L;
		}
		float pct = Ratio(d, "globalDeadPercent");
		double avg = Dbl(d, "averageDead");
		float weekly = Real(d, "deadWeekly");
		rows.Add(new ModelRow
		{
			Label = "Dead, " + Pop(total) + ", " + Percent(pct) + " of the world",
			Group = "Outbreak",
			Tag = TagDead,
			Detail = delegate
			{
				StringBuilder stringBuilder = new StringBuilder();
				stringBuilder.Append(Exact(total)).Append(" people have died, ").Append(Percent(pct))
					.Append(" of the world. ");
				stringBuilder.Append(Exact(today)).Append((today == 1) ? " death today. " : " deaths today. ");
				if (cure)
				{
					if (weekly > 0f)
					{
						stringBuilder.Append("Weekly deaths ").Append(Figure(weekly)).Append(" percent.");
					}
				}
				else if (avg > 0.0)
				{
					stringBuilder.Append(Exact((long)avg)).Append(" per day on average.");
				}
				return stringBuilder.ToString().TrimEnd();
			}
		});
	}

	private static void AddHealthy(List<ModelRow> rows, object d)
	{
		long healthy = Num(d, "totalHealthy");
		float pct = Ratio(d, "globalHealthyPercent");
		if (healthy > 0 || !(pct <= 0f))
		{
			rows.Add(new ModelRow
			{
				Label = "Healthy, " + Pop(healthy) + ", " + Percent(pct) + " of the world",
				Group = "Outbreak",
				Tag = TagHealthy,
				Detail = () => Exact(healthy) + " people are still healthy, " + Percent(pct) + " of the world."
			});
		}
	}

	private static void AddCountries(List<ModelRow> rows, object d)
	{
		int infected = (int)Num(d, "infectedCountryCount");
		int clean = (int)Num(d, "uninfectedCountryCount");
		if (WindowlessCountryScanner.IsCureGame())
		{
			// Only what the player's own teams have found.
			infected = WindowlessCountryScanner.KnownInfectedCountries();
			rows.Add(new ModelRow
			{
				Label = "Countries known to be infected, " + infected.ToString(CultureInfo.InvariantCulture),
				Group = "Outbreak",
				Tag = TagCountries,
				Detail = () => "You have intelligence on " + ((int)Num(d, "numCountriesIntel")).ToString(CultureInfo.InvariantCulture) + " countries."
			});
			return;
		}
		int num = infected + clean;
		if (num > 0)
		{
			rows.Add(new ModelRow
			{
				Label = "Countries infected, " + infected.ToString(CultureInfo.InvariantCulture) + " of " + num.ToString(CultureInfo.InvariantCulture),
				Group = "Outbreak",
				Tag = TagCountries,
				Detail = () => infected.ToString(CultureInfo.InvariantCulture) + " countries have the plague, " + clean.ToString(CultureInfo.InvariantCulture) + ((clean == 1) ? " is still clean." : " are still clean.")
			});
		}
	}

	private static void AddCureProgress(List<ModelRow> rows, object d)
	{
		float done = Ratio(d, "cureCompletePercent");
		float research = Real(d, "globalCureResearch");
		float need = Real(d, "cureRequirements");
		float perDay = Real(d, "globalCureResearchThisTurn");
		bool complete = Flag(d, "cureFlag");
		if (GameRef.Bool(d, "isXenolithType"))
		{
			string land = GameRef.Call(d, "GetCrystalTerrainWeightedAvgString") as string;
			rows.Add(new ModelRow
			{
				Label = "Planet transformed, " + ((land == "-") ? "nothing yet" : land),
				Group = "Outbreak",
				Tag = TagCure + ".land"
			});
			object bar = GameRef.Call(d, "GetXenolithResearchBarParameters");
			string about = GameRef.Get(bar, "overviewDescription") as string;
			rows.Add(new ModelRow
			{
				Label = AccessibilityMgr.LocaliseGameKey(GameRef.Get(bar, "displayText") as string) + ", " + GameRef.Text(bar, "valueText"),
				Group = "Cure",
				Tag = TagCure,
				Detail = () => string.IsNullOrEmpty(about) ? null : GameRef.Clean((AccessibilityMgr.LocaliseGameKey(about) ?? about).Replace("%s", GameRef.Text(d, "name")))
			});
			return;
		}
		rows.Add(new ModelRow
		{
			Label = (complete ? "Cure, complete" : ("Cure, " + Percent(done) + " researched")),
			Group = "Cure",
			Tag = TagCure,
			Detail = delegate
			{
				StringBuilder stringBuilder = new StringBuilder();
				if (complete)
				{
					stringBuilder.Append("The cure is finished. ");
				}
				else
				{
					stringBuilder.Append("The cure is ").Append(Percent(done)).Append(" complete. ");
				}
				if (need > 0f)
				{
					stringBuilder.Append(Figure(research)).Append(" of ").Append(Figure(need))
						.Append(" research points. ");
				}
				if (perDay > 0f)
				{
					stringBuilder.Append(Figure(perDay)).Append(" points added today.");
				}
				return stringBuilder.ToString().TrimEnd();
			}
		});
	}

	private static void AddDna(List<ModelRow> rows, object d, bool cure)
	{
		int unspent = (int)Num(d, "evoPoints");
		int spent = Math.Max(0, (int)Num(d, "evoPointsSpent"));
		float num = Real(d, "globalSeverity");
		long complexity = (long)Math.Floor(num * (float)(unspent * 2 + spent));
		string band = ((complexity > 18000) ? "complex" : ((complexity > 6000) ? "standard" : "simple"));
		rows.Add(new ModelRow
		{
			Label = (cure ? "Resources, " : "DNA, ") + unspent.ToString(CultureInfo.InvariantCulture) + " unspent, " + spent.ToString(CultureInfo.InvariantCulture) + " spent",
			Group = "Disease",
			Tag = TagDna,
			Detail = delegate
			{
				StringBuilder stringBuilder = new StringBuilder();
				stringBuilder.Append("You have ").Append(unspent.ToString(CultureInfo.InvariantCulture)).Append(cure ? " resources to spend, and have spent " : ((unspent == 1) ? " DNA point to spend, and have spent " : " DNA points to spend, and have spent "))
					.Append(spent.ToString(CultureInfo.InvariantCulture))
					.Append(". ");
				if (!cure)
				{
					stringBuilder.Append("Genetic complexity ").Append(band).Append(", ")
						.Append(complexity.ToString(CultureInfo.InvariantCulture))
						.Append(".");
				}
				return stringBuilder.ToString().TrimEnd();
			}
		});
	}

	private static void AddZombies(List<ModelRow> rows, object d)
	{
		long z = Num(d, "totalZombie");
		if (z > 0)
		{
			float pct = Ratio(d, "globalZombiePercent");
			long today = Num(d, "zombiesThisTurn");
			rows.Add(new ModelRow
			{
				Label = "Zombies, " + Pop(z) + ", " + Percent(pct) + " of the world",
				Group = "Outbreak",
				Tag = TagZombies,
				Detail = () => Exact(z) + " zombies, " + Percent(pct) + " of the world. " + Exact((today < 0) ? 0 : today) + " raised today."
			});
		}
	}

	private static void AddApes(List<ModelRow> rows, object d)
	{
		float healthy = Real(d, "apeTotalHealthy");
		float infected = Real(d, "apeTotalInfected");
		float dead = Real(d, "apeTotalDead");
		if (!(healthy <= 0f) || !(infected <= 0f) || !(dead <= 0f))
		{
			rows.Add(new ModelRow
			{
				Label = "Apes, " + Pop((long)infected) + " infected, " + Pop((long)healthy) + " healthy",
				Group = "Outbreak",
				Tag = TagApes,
				Detail = () => Exact((long)infected) + " infected apes, " + Exact((long)healthy) + " healthy, " + Exact((long)dead) + " dead. Colonies " + ((int)Num(d, "apeTotalColonies")).ToString(CultureInfo.InvariantCulture) + ", labs " + ((int)Num(d, "apeTotalLabs")).ToString(CultureInfo.InvariantCulture) + "."
			});
		}
	}

	public string Summary()
	{
		try
		{
			object obj = Disease ?? ResolveDisease();
			if (obj == null)
			{
				return "Disease statistics unavailable.";
			}
			bool flag = Flag(obj, "isCure");
			bool num = flag && !Flag(obj, "diseaseNoticed");
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.Append(PlagueTypeName(obj, flag));
			int num2 = (int)Num(obj, "turnNumber");
			if (num2 > 0)
			{
				stringBuilder.Append(", day ").Append(num2.ToString(CultureInfo.InvariantCulture));
			}
			stringBuilder.Append(". ");
			if (num)
			{
				stringBuilder.Append("No data yet.");
			}
			else
			{
				long n = (flag ? Num(obj, "totalInfectedIntelGUI") : Num(obj, "totalInfected"));
				long n2 = (flag ? Num(obj, "totalDeadIntelGUI") : Num(obj, "totalDead"));
				stringBuilder.Append(Pop(n)).Append(" infected, ").Append(Pop(n2))
					.Append(" dead. ");
				stringBuilder.Append("Cure ").Append(Percent(Ratio(obj, "cureCompletePercent"))).Append(".");
			}
			int num3 = (int)Num(obj, "evoPoints");
			if (num3 > 0)
			{
				stringBuilder.Append(" ").Append(num3.ToString(CultureInfo.InvariantCulture)).Append((num3 == 1) ? " DNA unspent." : " DNA unspent.");
			}
			if (base.Count > 0)
			{
				stringBuilder.Append(" ").Append(base.Count).Append((base.Count == 1) ? " layer." : " layers.");
			}
			return stringBuilder.ToString();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			return "Disease statistics unavailable.";
		}
	}

	internal static object ResolveDisease()
	{
		try
		{
			Type type = TypeCache.Resolve("CGameManager");
			if (type == null)
			{
				return null;
			}
			object obj = type.GetField("game", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) ?? type.GetProperty("game", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null, null);
			if (obj != null)
			{
				try
				{
					object obj2 = obj.GetType().GetMethod("GetMyDisease", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(obj, null);
					if (obj2 != null)
					{
						return obj2;
					}
				}
				catch
				{
				}
			}
			object obj4 = type.GetField("localPlayerInfo", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) ?? type.GetProperty("localPlayerInfo", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null, null);
			if (obj4 == null)
			{
				return null;
			}
			return obj4.GetType().GetField("disease", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj4) ?? obj4.GetType().GetProperty("disease", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj4, null);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			return null;
		}
	}

	private static string PlagueTypeName(object d, bool cure)
	{
		try
		{
			Type type = TypeCache.Resolve("CGameManager");
			if (type != null)
			{
				if (cure)
				{
					object obj = Get(d, "cureScenario");
					if (obj != null)
					{
						string text = type.GetMethod("GetDiseaseNameLoc", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { obj.GetType() }, null)?.Invoke(null, new object[1] { obj }) as string;
						if (!string.IsNullOrEmpty(text))
						{
							return text;
						}
					}
				}
				MethodInfo methodInfo = type.GetMethod("GetDiseaseNameLoc", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { d.GetType() }, null);
				if (methodInfo == null)
				{
					MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
					foreach (MethodInfo methodInfo2 in methods)
					{
						if (!(methodInfo2.Name != "GetDiseaseNameLoc"))
						{
							ParameterInfo[] parameters = methodInfo2.GetParameters();
							if (parameters.Length == 1 && parameters[0].ParameterType.IsInstanceOfType(d))
							{
								methodInfo = methodInfo2;
								break;
							}
						}
					}
				}
				string text2 = methodInfo?.Invoke(null, new object[1] { d }) as string;
				if (!string.IsNullOrEmpty(text2))
				{
					return text2;
				}
			}
		}
		catch
		{
		}
		try
		{
			object obj3 = Get(d, "diseaseType");
			if (obj3 != null)
			{
				return Prettify(obj3.ToString());
			}
		}
		catch
		{
		}
		if (!cure)
		{
			return "Plague";
		}
		return "Cure";
	}

	private static string DifficultyName(object d)
	{
		try
		{
			int num = (int)Num(d, "difficulty");
			Type type = TypeCache.Resolve("CGameManager");
			if (type != null)
			{
				MethodInfo method = type.GetMethod("GetDifficultyLocalisedString", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				if (method != null)
				{
					try
					{
						ParameterInfo[] parameters = method.GetParameters();
						object[] array = new object[parameters.Length];
						array[0] = num;
						for (int i = 1; i < parameters.Length; i++)
						{
							array[i] = (parameters[i].ParameterType.IsValueType ? Activator.CreateInstance(parameters[i].ParameterType) : null);
						}
						string text = method.Invoke(null, array) as string;
						if (!string.IsNullOrEmpty(text))
						{
							return text;
						}
					}
					catch
					{
					}
				}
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

	private static string NexusName(object d, bool cure)
	{
		try
		{
			object obj = Get(d, "nexus");
			if (obj == null)
			{
				return null;
			}
			if (cure && !NexusIntel(obj, d))
			{
				return "unknown";
			}
			string text = Str(obj, "name");
			if (string.IsNullOrEmpty(text))
			{
				return null;
			}
			string text2 = AccessibilityMgr.LocaliseGameKey(text);
			return string.IsNullOrEmpty(text2) ? text : text2;
		}
		catch
		{
			return null;
		}
	}

	private static bool NexusIntel(object nexus, object d)
	{
		try
		{
			object obj = nexus.GetType().GetMethod("GetLocalDisease", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(nexus, new object[1] { d });
			if (obj == null)
			{
				return true;
			}
			object obj2 = obj.GetType().GetProperty("hasIntel", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj, null) ?? obj.GetType().GetField("hasIntel", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
			bool flag = false;
			int num;
			if (obj2 is bool)
			{
				flag = (bool)obj2;
				num = 0;
			}
			else
			{
				num = 1;
			}
			return (byte)(num | (flag ? 1 : 0)) != 0;
		}
		catch
		{
			return true;
		}
	}

	private static string StartDateText(object d, bool cure)
	{
		try
		{
			object obj = TypeCache.Resolve("World")?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			if (obj == null)
			{
				return null;
			}
			long num = Num(obj, "startDate");
			if (num <= 0)
			{
				return null;
			}
			DateTime dateTime = new DateTime(num);
			if (cure)
			{
				int num2 = (int)Num(d, "cureDiseaseDiscoveredTurn");
				if (num2 <= 0)
				{
					return null;
				}
				dateTime = dateTime.AddDays(num2);
			}
			return dateTime.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);
		}
		catch
		{
			return null;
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

	private static string Figure(float v)
	{
		if (v >= 100f)
		{
			return v.ToString("0", CultureInfo.InvariantCulture);
		}
		return v.ToString("0.0", CultureInfo.InvariantCulture);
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

	private static float Ratio(object o, string member)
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

	private static float Real(object o, string member)
	{
		return Ratio(o, member);
	}

	private static double Dbl(object o, string member)
	{
		try
		{
			object obj = Get(o, member);
			return (obj == null) ? 0.0 : Convert.ToDouble(obj, CultureInfo.InvariantCulture);
		}
		catch
		{
			return 0.0;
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
}
