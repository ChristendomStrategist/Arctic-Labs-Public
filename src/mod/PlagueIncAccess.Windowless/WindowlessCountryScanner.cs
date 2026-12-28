using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Plugin;
using PlagueIncAccess.Plugin.Binders;

namespace PlagueIncAccess.Windowless;

public sealed class WindowlessCountryScanner : WindowlessScreen
{
	private ScannerCategory _category = Categories[0];

	private ScannerCategory _beforeTargets;

	private static readonly BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private static readonly ScannerCategory[] Categories = new ScannerCategory[11]
	{
		new ScannerCategory("All countries", (object _) => true, StatusText),
		new ScannerCategory("Valid targets", (object c) => AbilityTargeting.IsValidTarget(c), StatusText),
		new ScannerCategory("Infected", (object c) => Known(c) && Infected(c) > 0f, StatusText),
		new ScannerCategory("Uninfected", (object c) => Known(c) && Infected(c) <= 0f, (object c) => string.Format("{0:n0} people", Num(c, "currentPopulation"))),
		new ScannerCategory("Wiped out", (object c) => Known(c) && Num(c, "originalPopulation") > 0 && Num(c, "currentPopulation") <= 0, (object c) => string.Format("{0:n0} dead", Num(c, "totalDead"))),
		new ScannerCategory("Fully infected", (object c) => Known(c) && Num(c, "totalHealthy") <= 0 && Num(c, "currentPopulation") > 0, (object c) => string.Format("{0:n0} alive, {1:n0} dead", Num(c, "currentPopulation"), Num(c, "totalDead"))),
		new ScannerCategory("Borders closed", (object c) => !Flag(c, "borderStatus")),
		new ScannerCategory("Ports closed", (object c) => Flag(c, "hasPorts") && !Flag(c, "portStatus")),
		new ScannerCategory("Airports closed", (object c) => Flag(c, "hasAirports") && !Flag(c, "airportStatus")),
		new ScannerCategory("Open sea or air links", (object c) => (Flag(c, "hasPorts") && Flag(c, "portStatus")) || (Flag(c, "hasAirports") && Flag(c, "airportStatus")), (object c) => RouteSummaryShort(c)),
		new ScannerCategory("Largest population", (object _) => true, (object c) => string.Format("{0:n0} people", Num(c, "currentPopulation")))
	};

	private static readonly List<KeyValuePair<string, string>> TraitLabels = new List<KeyValuePair<string, string>>
	{
		new KeyValuePair<string, string>("wealthy", "wealthy"),
		new KeyValuePair<string, string>("poverty", "poor"),
		new KeyValuePair<string, string>("urban", "urban"),
		new KeyValuePair<string, string>("rural", "rural"),
		new KeyValuePair<string, string>("hot", "hot"),
		new KeyValuePair<string, string>("cold", "cold"),
		new KeyValuePair<string, string>("humid", "humid"),
		new KeyValuePair<string, string>("arid", "arid")
	};

	public override string Title => "Countries";

	/// <summary>In cure mode the game hides a country's figures until there is intel.</summary>
	internal static bool Known(object c)
	{
		if (!IsCureGame())
		{
			return true;
		}
		object obj = LocalDiseaseFor(c);
		return obj == null || Bool(obj, "hasIntel");
	}

	internal static int KnownInfectedCountries()
	{
		int n = 0;
		foreach (object c in GetCountries() ?? new object[0])
		{
			n += (c != null && Known(c) && Infected(c) > 0f) ? 1 : 0;
		}
		return n;
	}

	/// <summary>Against another player, whether the game shows who is infected here.</summary>
	internal static bool SeesOpponent(object c)
	{
		if (!MpInfo.IsMultiplayer)
		{
			return true;
		}
		object game = GameRef.Static("CGameManager", "game");
		MethodInfo method = game?.GetType().GetMethod("CanSeeDots", BindingFlags.Instance | BindingFlags.Public, null, new Type[1] { TypeCache.Resolve("Country") }, null);
		return !(method?.Invoke(game, new object[1] { c }) is bool sees) || sees;
	}

	/// <summary>The infected share the game would show: only your own where the opponent is hidden.</summary>
	private static float Infected(object c)
	{
		return SeesOpponent(c) ? Pct(c, "infectedPercent") : LocalPercent(MpInfo.MyDisease(), c);
	}

	/// <summary>A share as spoken: a trace of infection is never read as zero.</summary>
	internal static string Share(float percent)
	{
		return (percent <= 0f) ? "0%" : ((percent < 0.1f) ? "under 0.1%" : string.Format("{0:0.#}%", percent));
	}

	/// <summary>What only one disease puts on the map.</summary>
	private static void AddOwn(List<string> list, object c)
	{
		object local = LocalDiseaseFor(c);
		switch (ReflCache.ReadMember(PlayerDisease(), "diseaseType")?.ToString())
		{
		case "SIMIAN_FLU":
			long apes = Num(local, "apeInfectedPopulation");
			if (apes > 0)
			{
				list.Add(string.Format((apes == 1) ? "{0:n0} intelligent ape" : "{0:n0} intelligent apes", apes));
			}
			if (Flag(c, "hasApeColony"))
			{
				list.Add("colony");
			}
			if (Flag(c, "hasApeLab"))
			{
				list.Add("Gen-Sys lab");
			}
			break;
		case "VAMPIRE":
			if (ReflCache.ReadMember(local, "castleState")?.ToString() == "CASTLE_ALIVE")
			{
				list.Add("lair");
			}
			break;
		case "XENOLITH_TYPE":
			if (Bool(local, "isNexus"))
			{
				list.Add("nexus");
			}
			if (ReflCache.ReadMember(c, "inertState")?.ToString() == "IS_INERT")
			{
				list.Add("transformation disrupted");
			}
			else if (Num(c, "crystalTerrain") > 0 || GameRef.Get(c, "crystalTerrain") is float terrain && terrain > 0f)
			{
				list.Add(GameRef.TryCall(local, "GetCrystalTerrainPercentString") + " transformed");
			}
			break;
		}
		if (Flag(c, "hasAliveFort"))
		{
			list.Add("enemy base");
		}
	}

	/// <summary>How a country is doing now, in a few words.</summary>
	internal static string StatusText(object c)
	{
		if (!Known(c))
		{
			return "no intelligence";
		}
		List<string> list = new List<string>();
		if (IsCureGame())
		{
			object local = LocalDiseaseFor(c);
			if (Bool(local, "isHeadquarters"))
			{
				list.Add("headquarters");
			}
			if (Bool(local, "unrestActive"))
			{
				list.Add("unrest");
			}
		}
		if (Num(c, "totalDead") > 0 && Num(c, "currentPopulation") <= 0)
		{
			list.Add("everyone dead");
		}
		else
		{
			float infected = Infected(c);
			float zombies = Pct(c, "zombiePercent");
			float dead = Pct(c, "deadPercent");
			if (infected > 0f)
			{
				list.Add(Share(infected) + " infected");
			}
			if (zombies > 0f)
			{
				list.Add(((Num(c, "totalZombie") < 1000) ? Num(c, "totalZombie").ToString() : Share(zombies)) + " zombies");
			}
			if (dead > 0f)
			{
				list.Add(Share(dead) + " dead");
			}
		}
		if (!IsCureGame())
		{
			AddOwn(list, c);
		}
		if (list.Count == 0)
		{
			list.Add("clean");
		}
		return PopWords.Adjust(string.Join(", ", list.ToArray()));
	}

	internal static string ContinentOf(object c)
	{
		string text = CountryContinentMap.ContinentOf(DisplayNameOf(c));
		if (text == "Other")
		{
			text = CountryContinentMap.ContinentOf(NameOf(c));
		}
		if (text == "Other")
		{
			switch (ReflCache.ReadMember(c, "continentType")?.ToString())
			{
			case "NORTH_AMERICA":
				return "North America";
			case "SOUTH_AMERICA":
				return "South America";
			case "AFRICA":
				return "Africa";
			case "EUROPE":
				return "Europe";
			case "ASIA":
				return "East Asia";
			}
		}
		return text;
	}

	public string CategoryName => CurrentCategory().Name;

	private static bool TargetingLive()
	{
		try
		{
			return AbilityTargeting.IsArmed;
		}
		catch
		{
			return false;
		}
	}

	private static bool IsTargetCategory(ScannerCategory c)
	{
		if (c != null)
		{
			return c.Name == "Valid targets";
		}
		return false;
	}

	private List<ScannerCategory> Live()
	{
		List<ScannerCategory> list = new List<ScannerCategory>(Categories.Length);
		bool flag = TargetingLive();
		ScannerCategory[] categories = Categories;
		foreach (ScannerCategory scannerCategory in categories)
		{
			if (!IsTargetCategory(scannerCategory) || flag)
			{
				list.Add(scannerCategory);
			}
		}
		return list;
	}

	private ScannerCategory CurrentCategory()
	{
		return Live().Contains(_category) ? _category : Categories[0];
	}

	public bool IsFiltered => _category != Categories[0] && CategoryName != "Largest population";

	/// <summary>Puts up only the countries that can be chosen, or the list there was before.</summary>
	public void ShowTargets(bool targeting)
	{
		if (targeting != IsTargetCategory(_category))
		{
			if (targeting)
			{
				_beforeTargets = _category;
			}
			_category = targeting ? Categories[1] : (_beforeTargets ?? Categories[0]);
		}
	}

	public bool CycleCategory(bool forward)
	{
		List<ScannerCategory> live = Live();
		int num = live.IndexOf(CurrentCategory()) + (forward ? 1 : (-1));
		if (num < 0 || num >= live.Count)
		{
			return false;
		}
		_category = live[num];
		Refresh();
		return true;
	}

	public string CategoryHeader()
	{
		if (base.Count == 0)
		{
			return EmptyMessage();
		}
		return string.Format("{0}. {1} countr{2}.", PopWords.Adjust(CategoryName), base.Count, (base.Count == 1) ? "y" : "ies");
	}

	public string EmptyMessage()
	{
		if (CategoryName == "Valid targets")
		{
			return "Valid targets, none for " + AbilityTargeting.ArmedName + " right now. Backspace cancels it.";
		}
		return PopWords.Adjust(CategoryName) + ": no countries. Left or Right arrow changes category.";
	}

	protected override void BuildRows(List<ModelRow> rows)
	{
		IEnumerable countries = GetCountries();
		if (countries == null)
		{
			return;
		}
		ScannerCategory scannerCategory = CurrentCategory();
		List<object> list = new List<object>();
		foreach (object item in countries)
		{
			if (item != null)
			{
				bool flag;
				try
				{
					flag = scannerCategory.Match(item);
				}
				catch
				{
					flag = false;
				}
				if (flag)
				{
					list.Add(item);
				}
			}
		}
		List<KeyValuePair<object, string>> list2 = new List<KeyValuePair<object, string>>(list.Count);
		foreach (object item2 in list)
		{
			list2.Add(new KeyValuePair<object, string>(item2, DisplayNameOf(item2)));
		}
		bool byPopulation = scannerCategory.Name == "Largest population";
		if (byPopulation)
		{
			list2.Sort((KeyValuePair<object, string> a, KeyValuePair<object, string> b) => Num(b.Key, "currentPopulation").CompareTo(Num(a.Key, "currentPopulation")));
		}
		else
		{
			// Same order as choosing a start country, so Tab can move by continent.
			list2.Sort(delegate(KeyValuePair<object, string> a, KeyValuePair<object, string> b)
			{
				int rank = CountryContinentMap.ContinentRank(ContinentOf(a.Key)).CompareTo(CountryContinentMap.ContinentRank(ContinentOf(b.Key)));
				return (rank != 0) ? rank : string.Compare(a.Value, b.Value, StringComparison.CurrentCultureIgnoreCase);
			});
		}
		foreach (KeyValuePair<object, string> item3 in list2)
		{
			object captured = item3.Key;
			Func<object, string> annotate = scannerCategory.Annotate;
			rows.Add(new ModelRow
			{
				Label = item3.Value,
				Live = () => (annotate != null) ? PopWords.Adjust(annotate(captured)) : null,
				Group = byPopulation ? null : ContinentOf(captured),
				Tag = captured,
				Detail = () => Dossier(captured)
			});
		}
	}

	private static IEnumerable GetCountries()
	{
		try
		{
			Type type = TypeCache.Resolve("World");
			object obj = type?.GetProperty("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null, null) ?? type?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			if (obj == null)
			{
				return null;
			}
			return (obj.GetType().GetField("countries", BF)?.GetValue(obj) ?? obj.GetType().GetProperty("countries", BF)?.GetValue(obj, null)) as IEnumerable;
		}
		catch
		{
			return null;
		}
	}

	public static string Dossier(object c)
	{
		if (c == null)
		{
			return null;
		}
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(DisplayNameOf(c)).Append(". ");
		if (!Known(c))
		{
			string profile = TraitSummary(c);
			stringBuilder.Append("No intelligence on this country yet. ");
			stringBuilder.Append(string.Format("Population {0:n0}. ", Num(c, "originalPopulation")));
			if (!string.IsNullOrEmpty(profile))
			{
				stringBuilder.Append(profile).Append(". ");
			}
			return stringBuilder.Append(RouteSummary(c)).ToString();
		}
		stringBuilder.Append(PopWords.Adjust(Share(Infected(c)) + " infected, "));
		if (Pct(c, "zombiePercent") > 0f)
		{
			stringBuilder.Append(PopWords.Adjust(Share(Pct(c, "zombiePercent")) + " zombies, "));
		}
		stringBuilder.Append(PopWords.Adjust(Share(Pct(c, "deadPercent")) + " dead. "));
		long num = Num(c, "currentPopulation");
		if (num <= 0 && Pct(c, "infectedPercent") <= 0f && Pct(c, "deadPercent") <= 0f)
		{
			num = Num(c, "originalPopulation");
		}
		stringBuilder.Append($"Population {num:n0}. ");
		string value = TraitSummary(c);
		if (!string.IsNullOrEmpty(value))
		{
			stringBuilder.Append(value).Append(". ");
		}
		stringBuilder.Append("Borders ").Append(Flag(c, "borderStatus") ? "open" : "closed");
		if (Flag(c, "hasPorts"))
		{
			stringBuilder.Append(", ports ").Append(Flag(c, "portStatus") ? "open" : "closed");
		}
		if (Flag(c, "hasAirports"))
		{
			stringBuilder.Append(", airports ").Append(Flag(c, "airportStatus") ? "open" : "closed");
		}
		stringBuilder.Append(". ");
		if (Flag(c, "nuked"))
		{
			stringBuilder.Append("This country has been nuked. ");
		}
		stringBuilder.Append(RouteSummary(c));
		string value2 = SituationOf(c);
		if (!string.IsNullOrEmpty(value2))
		{
			stringBuilder.Append(" ").Append(value2);
		}
		return stringBuilder.ToString();
	}

	internal static string TraitSummary(object c)
	{
		List<string> list = new List<string>();
		foreach (KeyValuePair<string, string> traitLabel in TraitLabels)
		{
			if (Flag(c, traitLabel.Key))
			{
				list.Add(traitLabel.Value);
			}
		}
		if (Flag(c, "isIsland"))
		{
			list.Add("island");
		}
		if (list.Count != 0)
		{
			return string.Join(", ", list.ToArray());
		}
		return null;
	}

	public static string RouteSummary(object c)
	{
		int num = CountOf(c, "landRoutes");
		int num2 = CountOf(c, "seaRoutes");
		int num3 = CountOf(c, "airRoutes");
		List<string> list = NeighbourNames(c, 4);
		List<string> list2 = new List<string>();
		if (num > 0)
		{
			list2.Add(string.Format("{0} land route{1}", num, (num == 1) ? "" : "s"));
		}
		if (num2 > 0)
		{
			list2.Add(string.Format("{0} sea route{1}", num2, (num2 == 1) ? "" : "s"));
		}
		if (num3 > 0)
		{
			list2.Add(string.Format("{0} air route{1}", num3, (num3 == 1) ? "" : "s"));
		}
		if (list2.Count == 0)
		{
			return "No outbound routes; this country is isolated.";
		}
		string text = "Routes: " + string.Join(", ", list2.ToArray()) + ".";
		if (list.Count > 0)
		{
			text = text + " Land neighbours: " + string.Join(", ", list.ToArray()) + ".";
		}
		return text;
	}

	private static string RouteSummaryShort(object c)
	{
		int num = CountOf(c, "seaRoutes");
		int num2 = CountOf(c, "airRoutes");
		if (num > 0 && num2 > 0)
		{
			return $"{num} sea, {num2} air";
		}
		if (num > 0)
		{
			return $"{num} sea";
		}
		if (num2 > 0)
		{
			return $"{num2} air";
		}
		return null;
	}

	private static List<string> NeighbourNames(object c, int max)
	{
		List<string> list = new List<string>();
		try
		{
			if (!(c.GetType().GetField("neighbours", BF)?.GetValue(c) is IEnumerable enumerable))
			{
				return list;
			}
			foreach (object item in enumerable)
			{
				if (item != null)
				{
					string text = DisplayNameOf(item);
					if (!string.IsNullOrEmpty(text) && text != "(unknown)")
					{
						list.Add(text);
					}
					if (list.Count >= max)
					{
						break;
					}
				}
			}
		}
		catch
		{
		}
		return list;
	}

	internal static string DisplayNameOf(object c)
	{
		try
		{
			string text = NameOf(c);
			if (string.IsNullOrEmpty(text))
			{
				return "(unknown)";
			}
			string text2 = AccessibilityMgr.LocaliseGameKey(text);
			return string.IsNullOrEmpty(text2) ? text : text2;
		}
		catch
		{
			return "(unknown)";
		}
	}

	internal static string NameOf(object c)
	{
		try
		{
			return (c.GetType().GetField("name", BF)?.GetValue(c) as string) ?? (c.GetType().GetProperty("name", BF)?.GetValue(c, null) as string) ?? "(unknown)";
		}
		catch
		{
			return "(unknown)";
		}
	}

	private static string StrOf(object c, string member)
	{
		try
		{
			return c.GetType().GetProperty(member, BF)?.GetValue(c, null) as string;
		}
		catch
		{
			return null;
		}
	}

	private static float Pct(object c, string prop)
	{
		try
		{
			object obj = c.GetType().GetProperty(prop, BF)?.GetValue(c, null);
			return (obj == null) ? 0f : (Convert.ToSingle(obj) * 100f);
		}
		catch
		{
			return 0f;
		}
	}

	private static long Num(object c, string prop)
	{
		try
		{
			object obj = c.GetType().GetProperty(prop, BF)?.GetValue(c, null);
			return (obj == null) ? 0 : Convert.ToInt64(obj);
		}
		catch
		{
			return 0L;
		}
	}

	private static bool Flag(object c, string prop)
	{
		try
		{
			object obj = c.GetType().GetProperty(prop, BF)?.GetValue(c, null);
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

	private static int CountOf(object c, string field)
	{
		try
		{
			return (c.GetType().GetField(field, BF)?.GetValue(c) is ICollection collection) ? collection.Count : 0;
		}
		catch
		{
			return 0;
		}
	}

	public static string SituationOf(object c)
	{
		if (c == null)
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder();
		string value = StatusCaption(c);
		if (!string.IsNullOrEmpty(value))
		{
			stringBuilder.Append(value).Append(". ");
		}
		foreach (string item in SitesIn(c))
		{
			stringBuilder.Append(Capitalise(item)).Append(". ");
		}
		string value2 = MpSplit(c);
		if (!string.IsNullOrEmpty(value2))
		{
			stringBuilder.Append(value2).Append(' ');
		}
		string value3 = CureIntel(c);
		if (!string.IsNullOrEmpty(value3))
		{
			stringBuilder.Append(value3).Append(' ');
		}
		return stringBuilder.ToString();
	}

	private static string MpSplit(object c)
	{
		try
		{
			if (!MpInfo.IsMultiplayer)
			{
				return null;
			}
			object obj = MpInfo.MyDisease();
			object obj2 = MpInfo.TheirDisease();
			if (obj == null || obj2 == null)
			{
				return null;
			}
			if (!SeesOpponent(c))
			{
				return "Whether " + MpInfo.OtherWord + " is here is hidden from you.";
			}
			float num = LocalPercent(obj, c);
			float num2 = LocalPercent(obj2, c);
			if (num <= 0f && num2 <= 0f)
			{
				return null;
			}
			return $"You {num:0.#} percent here, {MpInfo.OtherWord} {num2:0.#} percent.";
		}
		catch
		{
			return null;
		}
	}

	private static float LocalPercent(object disease, object country)
	{
		try
		{
			return Ratio(ReflCache.Method(disease?.GetType(), "GetLocalDisease", 1)?.Invoke(disease, new object[1] { country }), "infectedPercent") * 100f;
		}
		catch
		{
			return 0f;
		}
	}

	private static string StatusCaption(object c)
	{
		try
		{
			object obj = PlayerDisease();
			if (obj == null)
			{
				return null;
			}
			MethodInfo methodInfo = ReflCache.Method(TypeCache.Resolve("CGameManager"), "GetDefconText", 4);
			if (methodInfo == null)
			{
				return null;
			}
			return methodInfo.Invoke(null, new object[4]
			{
				Bool(obj, "zdayDone"),
				Ratio(c, "zombiePercent"),
				Ratio(c, "publicOrder"),
				Bool(c, "isDestroyed")
			}) as string;
		}
		catch
		{
			return null;
		}
	}

	private static List<string> SitesIn(object c)
	{
		List<string> list = new List<string>();
		try
		{
			string text = ReflCache.ReadMember(c, "fortState")?.ToString();
			if (!(text == "FORT_ALIVE"))
			{
				if (text == "FORT_DESTROYED")
				{
					list.Add(FortLabel() + " base here, destroyed");
				}
			}
			else
			{
				list.Add(FortLabel() + " base here");
			}
			if (IsCureGame() && Bool(LocalDiseaseFor(c), "isHeadquarters"))
			{
				list.Add("your headquarters");
			}
			if (Bool(c, "hasApeColony"))
			{
				list.Add("ape colony here");
			}
			if (Bool(c, "hasApeLab"))
			{
				list.Add("research lab here");
			}
			object obj = LocalDiseaseFor(c);
			if (obj != null && Bool(obj, "HasCastle"))
			{
				list.Add("vampire lair here");
			}
			if (VampireIn(c))
			{
				list.Add("your vampire is here");
			}
			float num = Ratio(c, "crystalTerrain") * 100f;
			if (num > 0f)
			{
				list.Add($"{num:0.#} percent transformed");
			}
		}
		catch
		{
		}
		return list;
	}

	private static string FortLabel()
	{
		if (!(ReflCache.ReadMember(PlayerDisease(), "diseaseType")?.ToString() == "VAMPIRE"))
		{
			return "Z Com";
		}
		return "Templar";
	}

	private static bool VampireIn(object c)
	{
		try
		{
			if (!(ReflCache.ReadMember(PlayerDisease(), "vampires") is IEnumerable enumerable))
			{
				return false;
			}
			foreach (object item in enumerable)
			{
				if (item != null && ReflCache.ReadMember(item, "currentCountry") == c)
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

	private static string CureIntel(object c)
	{
		try
		{
			if (!IsCureGame())
			{
				return null;
			}
			object obj = LocalDiseaseFor(c);
			if (obj == null)
			{
				return null;
			}
			if (!Bool(obj, "hasIntel"))
			{
				return "No intelligence on this country yet.";
			}
			double a = Math.Max(0.0, Math.Min(100.0, (1f - Ratio(obj, "compliance")) * 100f));
			float num = Ratio(obj, "localEstimatedDeathRate") * 100f;
			string marks = "";
			if (Bool(obj, "unrestActive"))
			{
				marks += "Unrest here. ";
			}
			else if (Ratio(c, "localDanger") >= 1f || Ratio(obj, "tempLockdownTimer") > 0f)
			{
				marks += "In lockdown. ";
			}
			if (Bool(obj, "supportActive"))
			{
				marks += "Receiving aid. ";
			}
			return marks + $"Non-compliance {Math.Round(a)} percent, mortality {num:0.0} percent.";
		}
		catch
		{
			return null;
		}
	}

	internal static bool IsCureGame()
	{
		try
		{
			object obj = TypeCache.Resolve("CGameManager")?.GetProperty("IsCureGame", BindingFlags.Static | BindingFlags.Public)?.GetValue(null, null);
			if (obj is bool)
			{
				return (bool)obj;
			}
		}
		catch
		{
		}
		return Bool(PlayerDisease(), "isCure");
	}

	private static object LocalDiseaseFor(object country)
	{
		try
		{
			object obj = PlayerDisease();
			if (obj == null || country == null)
			{
				return null;
			}
			return ReflCache.Method(obj.GetType(), "GetLocalDisease", 1)?.Invoke(obj, new object[1] { country });
		}
		catch
		{
			return null;
		}
	}

	internal static object PlayerDisease()
	{
		try
		{
			object obj = ReflCache.ReadMember(TypeCache.Resolve("CGameManager")?.GetField("localPlayerInfo", BindingFlags.Static | BindingFlags.Public)?.GetValue(null), "disease");
			if (obj != null)
			{
				return obj;
			}
		}
		catch
		{
		}
		try
		{
			if (ReflCache.ReadMember(TypeCache.Resolve("World")?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null), "diseases") is IList { Count: not 0 } list)
			{
				return list[0];
			}
		}
		catch
		{
		}
		return null;
	}

	private static float Ratio(object o, string member)
	{
		try
		{
			object obj = ReflCache.ReadMember(o, member);
			return (obj == null) ? 0f : Convert.ToSingle(obj);
		}
		catch
		{
			return 0f;
		}
	}

	private static bool Bool(object o, string member)
	{
		try
		{
			object obj = ReflCache.ReadMember(o, member);
			return obj != null && Convert.ToBoolean(obj);
		}
		catch
		{
			return false;
		}
	}

	private static string Capitalise(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return s;
		}
		return char.ToUpperInvariant(s[0]) + s.Substring(1);
	}
}
