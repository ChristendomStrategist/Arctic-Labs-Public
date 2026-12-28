using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using PlagueIncAccess.Plugin.Binders;

namespace PlagueIncAccess.Windowless;

public sealed class WindowlessGraphScreen : WindowlessScreen
{
	private enum Fmt
	{
		People,
		Percent100,
		Fraction01,
		Points,
		Figure
	}

	private sealed class SeriesDef
	{
		public string Key;

		public string Name;

		public string CureName;

		public string Group;

		public string Field;

		public Fmt Format;

		public bool Core;

		public bool CoreOnCure;

		public Func<object, double> Computed;
	}

	private sealed class Track
	{
		public string Key;

		public SeriesDef Def;

		public string DisplayName;

		public string PlayerName;

		public string Group;

		public int[] Days;

		public double[] Values;

		public int PeakIndex = -1;

		public int LowIndex = -1;

		public bool AnyNonZero;
	}

	private sealed class SampleTag
	{
		public readonly int Index;

		public SampleTag(int i)
		{
			Index = i;
		}
	}

	private sealed class Player
	{
		public object Disease;

		public string Name;

		public int Index;
	}

	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private const BindingFlags SF = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private static readonly SeriesDef[] Catalogue = new SeriesDef[23]
	{
		new SeriesDef
		{
			Key = "healthy",
			Name = "Healthy",
			Group = "Population",
			Field = "totalHealthy",
			Format = Fmt.People,
			Core = true
		},
		new SeriesDef
		{
			Key = "infected",
			Name = "Infected",
			Group = "Population",
			Field = "totalInfected",
			Format = Fmt.People,
			Core = true
		},
		new SeriesDef
		{
			Key = "dead",
			Name = "Dead",
			Group = "Population",
			Field = "totalDead",
			Format = Fmt.People,
			Core = true
		},
		new SeriesDef
		{
			Key = "zombie",
			Name = "Zombies",
			CureName = "Recovered",
			Group = "Population",
			Field = "totalZombie",
			Format = Fmt.People,
			CoreOnCure = true
		},
		new SeriesDef
		{
			Key = "nointel",
			Name = "Unknown, no intelligence",
			Group = "Population",
			Field = "totalNoIntel",
			Format = Fmt.People
		},
		new SeriesDef
		{
			Key = "inf",
			Name = "Infectivity",
			Group = "Disease",
			Field = "infectiousness",
			Format = Fmt.Percent100,
			Core = true
		},
		new SeriesDef
		{
			Key = "sev",
			Name = "Severity",
			Group = "Disease",
			Field = "severity",
			Format = Fmt.Percent100,
			Core = true
		},
		new SeriesDef
		{
			Key = "leth",
			Name = "Lethality",
			Group = "Disease",
			Field = "lethality",
			Format = Fmt.Percent100,
			Core = true
		},
		new SeriesDef
		{
			Key = "curepct",
			Name = "Cure completion",
			Group = "Cure",
			Format = Fmt.Percent100,
			Core = true,
			Computed = CureCompletion
		},
		new SeriesDef
		{
			Key = "cureres",
			Name = "Cure research done",
			Group = "Cure",
			Field = "cureProgress",
			Format = Fmt.Figure
		},
		new SeriesDef
		{
			Key = "curereq",
			Name = "Cure research required",
			Group = "Cure",
			Field = "cureRequirements",
			Format = Fmt.Figure
		},
		new SeriesDef
		{
			Key = "dnaget",
			Name = "DNA earned",
			Group = "DNA",
			Field = "totalDNAEarned",
			Format = Fmt.Points,
			Core = true
		},
		new SeriesDef
		{
			Key = "dnaspend",
			Name = "DNA spent",
			Group = "DNA",
			Field = "dnaPointsSpent",
			Format = Fmt.Points,
			Core = true
		},
		new SeriesDef
		{
			Key = "apewild",
			Name = "Wild apes",
			Group = "Apes",
			Field = "apeTotalHealthy",
			Format = Fmt.People
		},
		new SeriesDef
		{
			Key = "apeint",
			Name = "Intelligent apes",
			Group = "Apes",
			Field = "apeTotalInfected",
			Format = Fmt.People
		},
		new SeriesDef
		{
			Key = "apedead",
			Name = "Dead apes",
			Group = "Apes",
			Field = "apeTotalDead",
			Format = Fmt.People
		},
		new SeriesDef
		{
			Key = "free",
			Name = "Free population",
			Group = "Society",
			Field = "freePopulation",
			Format = Fmt.People
		},
		new SeriesDef
		{
			Key = "lock",
			Name = "Locked down population",
			Group = "Society",
			Field = "lockdownPopulation",
			Format = Fmt.People
		},
		new SeriesDef
		{
			Key = "auth",
			Name = "Authority",
			Group = "Society",
			Field = "authority",
			Format = Fmt.Figure
		},
		new SeriesDef
		{
			Key = "vres",
			Name = "Vaccine research",
			Group = "Society",
			Field = "vaccineResearch",
			Format = Fmt.Fraction01
		},
		new SeriesDef
		{
			Key = "vprod",
			Name = "Vaccine production",
			Group = "Society",
			Field = "vaccineProduction",
			Format = Fmt.Fraction01
		},
		new SeriesDef
		{
			Key = "xeno",
			Name = "Xeno-forming",
			Group = "Xenolith",
			Field = "crystalTerrainWeightedAvg",
			Format = Fmt.Percent100
		},
		new SeriesDef
		{
			Key = "gendom",
			Name = "Genetic domination",
			Group = "Multiplayer",
			Field = "geneticDomination",
			Format = Fmt.Points
		}
	};

	private readonly Dictionary<string, Track> _tracks = new Dictionary<string, Track>(StringComparer.Ordinal);

	private readonly List<SampleTag> _sampleTags = new List<SampleTag>();

	private static readonly object BackTag = new object();

	private static readonly object EmptyTag = new object();

	private static readonly Dictionary<string, FieldInfo> _fields = new Dictionary<string, FieldInfo>(StringComparer.Ordinal);

	private Track _open;

	private string _lastClosedKey;

	private string _preferredFocus;

	public bool InDetail => _open != null;

	public string PreferredFocusLabel => _preferredFocus;

	public override string Title
	{
		get
		{
			if (_open == null)
			{
				return "Graphs";
			}
			if (!string.IsNullOrEmpty(_open.PlayerName))
			{
				return _open.PlayerName + ", " + _open.DisplayName + " by day";
			}
			return _open.DisplayName + " by day";
		}
	}

	public void ResetToSeriesList()
	{
		_open = null;
		_lastClosedKey = null;
	}

	public bool TryCloseDetail()
	{
		if (_open == null)
		{
			return false;
		}
		CloseDetail();
		Refresh();
		return true;
	}

	private void CloseDetail()
	{
		if (_open != null)
		{
			_lastClosedKey = _open.Key;
		}
		_open = null;
	}

	protected override bool PopulationWords => true;

	protected override void BuildRows(List<ModelRow> rows)
	{
		_preferredFocus = null;
		if (_open != null)
		{
			BuildDayRows(rows, _open);
			return;
		}
		BuildSeriesRows(rows);
		_lastClosedKey = null;
	}

	private void BuildSeriesRows(List<ModelRow> rows)
	{
		List<Player> list = ResolvePlayers();
		if (list.Count == 0)
		{
			rows.Add(new ModelRow
			{
				Label = "No game in progress",
				Tag = EmptyTag,
				Detail = () => "There is no plague to graph. Graphs are recorded during a game and are available from the world map, the disease screen and the end-of-game screen."
			});
			return;
		}
		bool flag = list.Count > 1;
		int num = 0;
		foreach (Player item in list)
		{
			IList list2 = HistoryOf(item.Disease);
			if (list2 == null || list2.Count == 0)
			{
				rows.Add(new ModelRow
				{
					Label = (flag ? (item.Name + ", nothing recorded yet") : "Nothing recorded yet"),
					Group = (flag ? item.Name : null),
					Tag = TagFor(item, "empty"),
					Detail = () => "The game has not recorded any days for this plague yet. One entry is written per day, so come back after the first day has passed."
				});
				continue;
			}
			bool flag2 = Flag(item.Disease, "isCure");
			SeriesDef[] catalogue = Catalogue;
			foreach (SeriesDef seriesDef in catalogue)
			{
				Track track = BuildTrack(item, seriesDef, list2, flag2, flag);
				if (track == null)
				{
					continue;
				}
				bool flag3;
				if (!flag2)
				{
					flag3 = seriesDef.Core;
				}
				else
				{
					if (seriesDef.Core)
					{
						goto IL_018f;
					}
					flag3 = seriesDef.CoreOnCure;
				}
				if (!flag3 && !track.AnyNonZero)
				{
					continue;
				}
				goto IL_018f;
				IL_018f:
				Track captured = track;
				string text = SeriesLabel(captured, flag);
				if (_lastClosedKey != null && captured.Key == _lastClosedKey)
				{
					_preferredFocus = text;
				}
				rows.Add(new ModelRow
				{
					Label = text,
					Group = captured.Group,
					Tag = captured,
					Detail = () => SeriesDetail(captured),
					Commit = delegate
					{
						_open = captured;
					}
				});
				num++;
			}
		}
		if (num == 0 && rows.Count == 0)
		{
			rows.Add(new ModelRow
			{
				Label = "No series recorded",
				Tag = EmptyTag,
				Detail = () => "The game recorded days for this plague but every series was empty. Nothing can be reported."
			});
		}
	}

	private static string SeriesLabel(Track t, bool multi)
	{
		StringBuilder stringBuilder = new StringBuilder();
		if (multi && !string.IsNullOrEmpty(t.PlayerName))
		{
			stringBuilder.Append(t.PlayerName).Append(", ");
		}
		stringBuilder.Append(t.DisplayName).Append(", ");
		int num = t.Values.Length - 1;
		stringBuilder.Append(Format(t.Values[num], t.Def.Format));
		if (t.PeakIndex >= 0 && t.PeakIndex != num && t.Values[t.PeakIndex] > t.Values[num])
		{
			stringBuilder.Append(", peak ").Append(Format(t.Values[t.PeakIndex], t.Def.Format)).Append(" on day ")
				.Append(t.Days[t.PeakIndex]);
		}
		return stringBuilder.ToString();
	}

	private static string SeriesDetail(Track t)
	{
		try
		{
			int num = t.Values.Length - 1;
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.Append(t.DisplayName);
			if (!string.IsNullOrEmpty(t.PlayerName))
			{
				stringBuilder.Append(", ").Append(t.PlayerName);
			}
			stringBuilder.Append(". ");
			stringBuilder.Append("Day ").Append(t.Days[0]).Append(", ")
				.Append(Format(t.Values[0], t.Def.Format))
				.Append(". ");
			if (t.PeakIndex >= 0 && t.Values[t.PeakIndex] != t.Values[0])
			{
				stringBuilder.Append("Highest ").Append(Format(t.Values[t.PeakIndex], t.Def.Format)).Append(" on day ")
					.Append(t.Days[t.PeakIndex])
					.Append(". ");
			}
			if (t.LowIndex >= 0 && t.Values[t.LowIndex] != t.Values[t.PeakIndex])
			{
				stringBuilder.Append("Lowest ").Append(Format(t.Values[t.LowIndex], t.Def.Format)).Append(" on day ")
					.Append(t.Days[t.LowIndex])
					.Append(". ");
			}
			stringBuilder.Append("Latest, day ").Append(t.Days[num]).Append(", ")
				.Append(Format(t.Values[num], t.Def.Format))
				.Append(". ");
			string text = Trend(t);
			if (text != null)
			{
				stringBuilder.Append(text).Append(". ");
			}
			stringBuilder.Append(t.Values.Length).Append((t.Values.Length == 1) ? " day recorded. " : " days recorded. ").Append("Press Enter to read it day by day.");
			return stringBuilder.ToString();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			return t.DisplayName + ".";
		}
	}

	private static string Trend(Track t)
	{
		try
		{
			int num = t.Values.Length - 1;
			for (int num2 = num - 1; num2 >= 0; num2--)
			{
				if (t.Values[num2] != t.Values[num])
				{
					double num3 = t.Values[num] - t.Values[num2];
					string text = ((num3 > 0.0) ? "Rising" : "Falling");
					return text + " since day " + t.Days[num2] + ", " + ((num3 > 0.0) ? "up " : "down ") + Format(Math.Abs(num3), t.Def.Format);
				}
			}
			return "Unchanged for the whole game";
		}
		catch
		{
			return null;
		}
	}

	private void BuildDayRows(List<ModelRow> rows, Track t)
	{
		rows.Add(new ModelRow
		{
			Label = "Back to the list of series",
			Tag = BackTag,
			Detail = () => "Returns to the list of graphs.",
			Commit = CloseDetail
		});
		for (int i = 0; i < t.Values.Length; i++)
		{
			int idx = i;
			rows.Add(new ModelRow
			{
				Label = "Day " + t.Days[idx] + ", " + Format(t.Values[idx], t.Def.Format),
				Group = t.DisplayName,
				Tag = SampleTagAt(idx),
				Detail = () => DayDetail(t, idx)
			});
		}
		if (rows.Count > 1)
		{
			_preferredFocus = rows[rows.Count - 1].Label;
		}
	}

	private static string DayDetail(Track t, int i)
	{
		try
		{
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.Append("Day ").Append(t.Days[i]).Append(". ")
				.Append(t.DisplayName)
				.Append(", ")
				.Append(Exact(t.Values[i], t.Def.Format))
				.Append(".");
			if (i > 0)
			{
				double num = t.Values[i] - t.Values[i - 1];
				if (num > 0.0)
				{
					stringBuilder.Append(" Up ").Append(Format(num, t.Def.Format)).Append(" from day ")
						.Append(t.Days[i - 1])
						.Append(".");
				}
				else if (num < 0.0)
				{
					stringBuilder.Append(" Down ").Append(Format(0.0 - num, t.Def.Format)).Append(" from day ")
						.Append(t.Days[i - 1])
						.Append(".");
				}
				else
				{
					stringBuilder.Append(" No change from day ").Append(t.Days[i - 1]).Append(".");
				}
			}
			stringBuilder.Append(" ").Append(i + 1).Append(" of ")
				.Append(t.Values.Length)
				.Append(" days.");
			return stringBuilder.ToString();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			return null;
		}
	}

	private SampleTag SampleTagAt(int i)
	{
		while (_sampleTags.Count <= i)
		{
			_sampleTags.Add(new SampleTag(_sampleTags.Count));
		}
		return _sampleTags[i];
	}

	public string Summary()
	{
		try
		{
			if (_open != null)
			{
				return _open.DisplayName + " day by day, " + _open.Values.Length + ((_open.Values.Length == 1) ? " day" : " days") + ". Up and Down move through the days, Space gives the exact figure and the change, Backspace returns to the list.";
			}
			int num = 0;
			foreach (ModelRow row in base.Rows)
			{
				if (row.Tag is Track { Values: not null } track && track.Values.Length != 0)
				{
					num++;
				}
			}
			if (num == 0)
			{
				return "Graphs. Nothing has been recorded yet.";
			}
			return "Graphs. " + num + " series. Up and Down move, Space describes the whole curve, Enter reads it day by day.";
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			return "Graphs.";
		}
	}

	private Track BuildTrack(Player p, SeriesDef def, IList history, bool cure, bool multi)
	{
		try
		{
			string displayName = ((cure && !string.IsNullOrEmpty(def.CureName)) ? def.CureName : def.Name);
			string key = p.Index + "|" + def.Key;
			FieldInfo fieldInfo = null;
			if (def.Computed == null)
			{
				fieldInfo = FieldOf(def.Field);
				if (fieldInfo == null)
				{
					return null;
				}
			}
			int count = history.Count;
			int[] array = new int[count];
			double[] array2 = new double[count];
			int num = -1;
			int num2 = -1;
			bool anyNonZero = false;
			for (int i = 0; i < count; i++)
			{
				object obj = history[i];
				if (obj == null)
				{
					array[i] = i;
					array2[i] = 0.0;
					continue;
				}
				array[i] = ReadInt(obj, "turn", i);
				double num3 = (array2[i] = ((def.Computed == null) ? ToDouble(fieldInfo.GetValue(obj)) : def.Computed(obj)));
				if (num3 != 0.0)
				{
					anyNonZero = true;
				}
				if (num < 0 || num3 > array2[num])
				{
					num = i;
				}
				if (num2 < 0 || num3 < array2[num2])
				{
					num2 = i;
				}
			}
			if (!_tracks.TryGetValue(key, out var value))
			{
				value = new Track
				{
					Key = key
				};
				_tracks[key] = value;
			}
			value.Def = def;
			value.DisplayName = displayName;
			value.PlayerName = (multi ? p.Name : null);
			value.Group = (multi ? (p.Name + ", " + def.Group) : def.Group);
			value.Days = array;
			value.Values = array2;
			value.PeakIndex = num;
			value.LowIndex = num2;
			value.AnyNonZero = anyNonZero;
			return value;
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			return null;
		}
	}

	private static double CureCompletion(object stats)
	{
		try
		{
			FieldInfo fieldInfo = FieldOf("cureProgress");
			FieldInfo fieldInfo2 = FieldOf("cureRequirements");
			if (fieldInfo == null || fieldInfo2 == null)
			{
				return 0.0;
			}
			double num = ToDouble(fieldInfo2.GetValue(stats));
			if (num <= 0.0)
			{
				return 0.0;
			}
			double num2 = ToDouble(fieldInfo.GetValue(stats)) / num * 100.0;
			if (num2 < 0.0)
			{
				return 0.0;
			}
			return (num2 > 100.0) ? 100.0 : num2;
		}
		catch
		{
			return 0.0;
		}
	}

	private List<Player> ResolvePlayers()
	{
		List<Player> list = new List<Player>();
		try
		{
			if (IsMultiplayer())
			{
				object target = Game();
				object obj = InvokeNoArg(target, "GetMyDisease");
				object obj2 = InvokeNoArg(target, "GetTheirDisease");
				if (obj != null)
				{
					list.Add(new Player
					{
						Disease = obj,
						Index = 0,
						Name = PlayerName(obj, "Your plague")
					});
				}
				if (obj2 != null && obj2 != obj)
				{
					list.Add(new Player
					{
						Disease = obj2,
						Index = 1,
						Name = PlayerName(obj2, "Opponent")
					});
				}
				if (list.Count > 0)
				{
					return list;
				}
			}
			object obj3 = LocalDisease();
			if (obj3 != null)
			{
				list.Add(new Player
				{
					Disease = obj3,
					Index = 0,
					Name = PlayerName(obj3, "Your plague")
				});
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		return list;
	}

	private static string PlayerName(object disease, string fallback)
	{
		try
		{
			string text = disease.GetType().GetField("name", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(disease) as string;
			return string.IsNullOrEmpty(text) ? fallback : text;
		}
		catch
		{
			return fallback;
		}
	}

	private static object Game()
	{
		return StaticValue("CGameManager", "game");
	}

	private static bool IsMultiplayer()
	{
		try
		{
			object obj = TypeCache.Resolve("CGameManager")?.GetProperty("IsMultiplayerGame", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null, null);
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

	private static object LocalDisease()
	{
		try
		{
			object obj = StaticValue("CGameManager", "localPlayerInfo");
			if (obj == null)
			{
				return null;
			}
			return obj.GetType().GetField("disease", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) ?? obj.GetType().GetProperty("disease", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj, null);
		}
		catch
		{
			return null;
		}
	}

	private static IList HistoryOf(object disease)
	{
		try
		{
			object obj = Game();
			if (obj == null || disease == null)
			{
				return null;
			}
			MethodInfo[] methods = obj.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo in methods)
			{
				if (!(methodInfo.Name != "GetHistory"))
				{
					ParameterInfo[] parameters = methodInfo.GetParameters();
					if (parameters.Length == 1 && parameters[0].ParameterType.IsInstanceOfType(disease))
					{
						return methodInfo.Invoke(obj, new object[1] { disease }) as IList;
					}
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		return null;
	}

	private static object InvokeNoArg(object target, string method)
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

	private static object StaticValue(string typeName, string member)
	{
		try
		{
			Type type = TypeCache.Resolve(typeName);
			if (type == null)
			{
				return null;
			}
			return type.GetField(member, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) ?? type.GetProperty(member, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null, null);
		}
		catch
		{
			return null;
		}
	}

	private static FieldInfo FieldOf(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return null;
		}
		if (_fields.TryGetValue(name, out var value))
		{
			return value;
		}
		try
		{
			value = TypeCache.Resolve("GameStats")?.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			value = null;
		}
		_fields[name] = value;
		return value;
	}

	private static int ReadInt(object o, string field, int fallback)
	{
		try
		{
			FieldInfo fieldInfo = FieldOf(field);
			if (fieldInfo == null)
			{
				return fallback;
			}
			object value = fieldInfo.GetValue(o);
			return (value == null) ? fallback : Convert.ToInt32(value, CultureInfo.InvariantCulture);
		}
		catch
		{
			return fallback;
		}
	}

	private static double ToDouble(object v)
	{
		try
		{
			return (v == null) ? 0.0 : Convert.ToDouble(v, CultureInfo.InvariantCulture);
		}
		catch
		{
			return 0.0;
		}
	}

	private static bool Flag(object o, string member)
	{
		try
		{
			if (o == null)
			{
				return false;
			}
			Type type = o.GetType();
			PropertyInfo property = type.GetProperty(member, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			object obj = ((property != null && property.CanRead) ? property.GetValue(o, null) : type.GetField(member, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(o));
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

	private static string Format(double v, Fmt f)
	{
		return f switch
		{
			Fmt.People => Pop(v), 
			Fmt.Percent100 => Percent(v), 
			Fmt.Fraction01 => Percent(v * 100.0), 
			Fmt.Points => Math.Round(v).ToString("n0", CultureInfo.InvariantCulture), 
			_ => Figure(v), 
		};
	}

	private static string Exact(double v, Fmt f)
	{
		switch (f)
		{
		case Fmt.People:
		case Fmt.Points:
			return Math.Round(v).ToString("n0", CultureInfo.InvariantCulture);
		case Fmt.Percent100:
			return Percent(v);
		case Fmt.Fraction01:
			return Percent(v * 100.0);
		default:
			return Figure(v);
		}
	}

	private static string Pop(double n)
	{
		if (n >= 1000000000.0)
		{
			return (n / 1000000000.0).ToString("0.0", CultureInfo.InvariantCulture) + " billion";
		}
		if (n >= 1000000.0)
		{
			return (n / 1000000.0).ToString("0.0", CultureInfo.InvariantCulture) + " million";
		}
		if (n >= 1000.0)
		{
			return (n / 1000.0).ToString("0", CultureInfo.InvariantCulture) + " thousand";
		}
		if (n <= 0.0)
		{
			return "none";
		}
		return Math.Round(n).ToString("0", CultureInfo.InvariantCulture);
	}

	private static string Percent(double p)
	{
		if (p <= 0.0)
		{
			return "0 percent";
		}
		if (p < 0.1)
		{
			return "less than 0.1 percent";
		}
		if (p < 1.0)
		{
			return p.ToString("0.0", CultureInfo.InvariantCulture) + " percent";
		}
		return p.ToString("0", CultureInfo.InvariantCulture) + " percent";
	}

	private static string Figure(double v)
	{
		if (Math.Abs(v) >= 10.0)
		{
			return v.ToString("0", CultureInfo.InvariantCulture);
		}
		return v.ToString("0.0", CultureInfo.InvariantCulture);
	}

	private object TagFor(Player p, string what)
	{
		string key = p.Index + "|" + what;
		if (!_tracks.TryGetValue(key, out var value))
		{
			value = new Track
			{
				Key = key,
				DisplayName = what,
				Days = new int[0],
				Values = new double[0]
			};
			_tracks[key] = value;
		}
		return value;
	}
}
