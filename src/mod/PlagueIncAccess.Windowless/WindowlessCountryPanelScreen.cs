using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Plugin.Binders;

namespace PlagueIncAccess.Windowless;

public sealed class WindowlessCountryPanelScreen : WindowlessScreen
{
	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private const BindingFlags SF = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private static readonly string TagInfection = "country.panel.infection";

	private static readonly string TagDeaths = "country.panel.deaths";

	private static readonly string TagPopulation = "country.panel.population";

	private static readonly string TagRoutes = "country.panel.routes";

	private static readonly string TagBorders = "country.panel.borders";

	private static readonly string TagCure = "country.panel.cure";

	private static readonly string TagProfile = "country.panel.profile";

	private static readonly string TagStatus = "country.panel.status";

	private const string GOutbreak = "Outbreak";

	private const string GGeography = "Geography";

	private const string GCure = "Cure";

	private const string GProfile = "Profile";

	private const string GStatus = "Status";

	public object Country { get; set; }

	public override string Title
	{
		get
		{
			object country = Country;
			if (country == null)
			{
				return "Country details";
			}
			return DisplayName(country) + ", country details";
		}
	}

	protected override bool PopulationWords => true;

	protected override void BuildRows(List<ModelRow> rows)
	{
		object country = Country;
		if (country == null)
		{
			return;
		}
		bool flag = IntelDenied(country);
		bool flag2 = Num(country, "originalPopulation") > 0;
		if (flag2 && flag)
		{
			rows.Add(new ModelRow
			{
				Label = "No intelligence on this country",
				Group = "Outbreak",
				Tag = TagInfection,
				Detail = () => PlagueIncAccess.Plugin.MpInfo.IsMultiplayer ? "The game shows only totals here until you can see the other plague." : "You have no intelligence here, so infection and death figures are unavailable. Gather intel to reveal them."
			});
		}
		else if (flag2)
		{
			AddInfection(rows, country);
			AddDeaths(rows, country);
			AddPopulation(rows, country);
		}
		AddRoutes(rows, country);
		AddBorders(rows, country);
		AddCure(rows, country);
		AddProfile(rows, country);
		AddStatus(rows, country);
	}

	private static void AddInfection(List<ModelRow> rows, object c)
	{
		float pct = Ratio(c, "infectedPercent");
		long total = Num(c, "totalInfected");
		long zombies = Num(c, "totalZombie");
		float zpct = Ratio(c, "zombiePercent");
		StringBuilder stringBuilder = new StringBuilder("Infection, ");
		if (total <= 0 && pct <= 0f)
		{
			stringBuilder.Append("none");
		}
		else
		{
			stringBuilder.Append(Percent(pct)).Append(", ").Append(Pop(total))
				.Append(" infected");
		}
		if (zombies > 0)
		{
			stringBuilder.Append(", ").Append(Pop(zombies)).Append(" zombies");
		}
		rows.Add(new ModelRow
		{
			Label = stringBuilder.ToString(),
			Group = "Outbreak",
			Tag = TagInfection,
			Detail = delegate
			{
				StringBuilder stringBuilder2 = new StringBuilder();
				if (total <= 0 && pct <= 0f)
				{
					stringBuilder2.Append("No infection here yet.");
				}
				else
				{
					stringBuilder2.Append(Percent(pct)).Append(" of the population is infected, ").Append(Exact(total))
						.Append(" people.");
				}
				if (zombies > 0)
				{
					stringBuilder2.Append(" Zombies, ").Append(Percent(zpct)).Append(", ")
						.Append(Exact(zombies))
						.Append(".");
				}
				return stringBuilder2.ToString();
			}
		});
	}

	private static void AddDeaths(List<ModelRow> rows, object c)
	{
		float pct = Ratio(c, "deadPercent");
		long total = Num(c, "totalDead");
		rows.Add(new ModelRow
		{
			Label = ((total <= 0 && pct <= 0f) ? "Deaths, none" : ("Deaths, " + Percent(pct) + ", " + Pop(total) + " dead")),
			Group = "Outbreak",
			Tag = TagDeaths,
			Detail = () => (total > 0 || !(pct <= 0f)) ? (Percent(pct) + " of the original population has died, " + Exact(total) + " people.") : "Nobody has died here."
		});
	}

	private static void AddPopulation(List<ModelRow> rows, object c)
	{
		long cur = Num(c, "currentPopulation");
		long orig = Num(c, "originalPopulation");
		long healthy = Num(c, "totalHealthy");
		float hpct = Ratio(c, "healthyPercent");
		rows.Add(new ModelRow
		{
			Label = "Population, " + Pop(cur) + " alive of " + Pop(orig) + ", " + Pop(healthy) + " healthy",
			Group = "Outbreak",
			Tag = TagPopulation,
			Detail = delegate
			{
				StringBuilder stringBuilder = new StringBuilder();
				stringBuilder.Append(Exact(cur)).Append(" people are still alive, out of ").Append(Exact(orig))
					.Append(" originally. ")
					.Append(Exact(healthy))
					.Append(" are healthy, ")
					.Append(Percent(hpct))
					.Append(".");
				string text = SizeWord(c);
				if (text != null)
				{
					stringBuilder.Append(" This is a ").Append(text).Append(" country.");
				}
				return stringBuilder.ToString();
			}
		});
	}

	private static void AddRoutes(List<ModelRow> rows, object c)
	{
		int num = CountOf(c, "landRoutes");
		int num2 = CountOf(c, "seaRoutes");
		int num3 = CountOf(c, "airRoutes");
		List<string> parts = new List<string>();
		if (num > 0)
		{
			parts.Add(num + ((num == 1) ? " land route" : " land routes"));
		}
		if (num2 > 0)
		{
			parts.Add(num2 + ((num2 == 1) ? " sea route" : " sea routes"));
		}
		if (num3 > 0)
		{
			parts.Add(num3 + ((num3 == 1) ? " air route" : " air routes"));
		}
		rows.Add(new ModelRow
		{
			Label = ((parts.Count == 0) ? "Transmission routes, none, isolated" : ("Transmission routes, " + string.Join(", ", parts.ToArray()))),
			Group = "Geography",
			Tag = TagRoutes,
			Detail = delegate
			{
				if (parts.Count == 0)
				{
					return "This country has no outbound routes. Nothing spreads in or out of here by land, sea or air.";
				}
				StringBuilder stringBuilder = new StringBuilder();
				stringBuilder.Append(string.Join(", ", parts.ToArray())).Append(".");
				AppendDestinations(stringBuilder, c, "seaRoutes", "By sea to");
				AppendDestinations(stringBuilder, c, "airRoutes", "By air to");
				AppendDestinations(stringBuilder, c, "landRoutes", "By land to");
				return stringBuilder.ToString();
			}
		});
	}

	private static void AddBorders(List<ModelRow> rows, object c)
	{
		bool borders = Flag(c, "borderStatus");
		bool ports = Flag(c, "hasPorts");
		bool airports = Flag(c, "hasAirports");
		bool portsOpen = Flag(c, "portStatus");
		bool airOpen = Flag(c, "airportStatus");
		List<string> list = new List<string> { "borders " + (borders ? "open" : "closed") };
		if (ports)
		{
			list.Add("ports " + (portsOpen ? "open" : "closed"));
		}
		if (airports)
		{
			list.Add("airports " + (airOpen ? "open" : "closed"));
		}
		rows.Add(new ModelRow
		{
			Label = "Crossings, " + string.Join(", ", list.ToArray()),
			Group = "Geography",
			Tag = TagBorders,
			Detail = delegate
			{
				StringBuilder stringBuilder = new StringBuilder();
				stringBuilder.Append("Land borders are ").Append(borders ? "open" : "closed").Append(". ");
				if (ports)
				{
					stringBuilder.Append("Sea ports are ").Append(portsOpen ? "open" : "closed").Append(". ");
				}
				else
				{
					stringBuilder.Append("This country has no sea ports. ");
				}
				if (airports)
				{
					stringBuilder.Append("Airports are ").Append(airOpen ? "open" : "closed").Append(".");
				}
				else
				{
					stringBuilder.Append("This country has no airports.");
				}
				return stringBuilder.ToString();
			}
		});
	}

	private static void AddCure(List<ModelRow> rows, object c)
	{
		float cap = Real(c, "labCapacity");
		float daily = Real(c, "labDailyResearch");
		if (cap <= 0f && daily <= 0f)
		{
			return;
		}
		StringBuilder stringBuilder = new StringBuilder("Cure research");
		if (cap > 0f)
		{
			stringBuilder.Append(", lab capacity ").Append(Figure(cap));
		}
		if (daily > 0f)
		{
			stringBuilder.Append(", ").Append(Figure(daily)).Append(" per day");
		}
		rows.Add(new ModelRow
		{
			Label = stringBuilder.ToString(),
			Group = "Cure",
			Tag = TagCure,
			Detail = delegate
			{
				StringBuilder stringBuilder2 = new StringBuilder();
				stringBuilder2.Append("This country contributes to the cure. ");
				if (cap > 0f)
				{
					stringBuilder2.Append("Lab capacity ").Append(Figure(cap)).Append(". ");
				}
				if (daily > 0f)
				{
					stringBuilder2.Append("Daily research ").Append(Figure(daily)).Append(". ");
				}
				float num = Real(c, "medicalCapacity");
				if (num > 0f)
				{
					stringBuilder2.Append("Medical capacity ").Append(Figure(num)).Append(".");
				}
				return stringBuilder2.ToString();
			}
		});
	}

	private static void AddProfile(List<ModelRow> rows, object c)
	{
		List<string> traits = new List<string>();
		if (Flag(c, "hot"))
		{
			traits.Add("hot");
		}
		else if (Flag(c, "cold"))
		{
			traits.Add("cold");
		}
		if (Flag(c, "arid"))
		{
			traits.Add("arid");
		}
		else if (Flag(c, "humid"))
		{
			traits.Add("humid");
		}
		if (Flag(c, "urban"))
		{
			traits.Add("urban");
		}
		else if (Flag(c, "rural"))
		{
			traits.Add("rural");
		}
		if (Flag(c, "wealthy"))
		{
			traits.Add("wealthy");
		}
		else if (Flag(c, "poverty"))
		{
			traits.Add("poor");
		}
		if (traits.Count == 0)
		{
			return;
		}
		rows.Add(new ModelRow
		{
			Label = "Climate and wealth, " + string.Join(", ", traits.ToArray()),
			Group = "Profile",
			Tag = TagProfile,
			Detail = delegate
			{
				StringBuilder stringBuilder = new StringBuilder();
				stringBuilder.Append("This country is ").Append(JoinWithAnd(traits)).Append(".");
				string text = ContinentName(c);
				if (text != null)
				{
					stringBuilder.Append(" It is in ").Append(text).Append(".");
				}
				stringBuilder.Append(" These traits decide which transmissions and symptoms work well here.");
				return stringBuilder.ToString();
			}
		});
	}

	private static void AddStatus(List<ModelRow> rows, object c)
	{
		bool nuked = Flag(c, "nuked");
		bool destroyed = Flag(c, "isDestroyed");
		if (!nuked && !destroyed)
		{
			return;
		}
		List<string> list = new List<string>();
		if (destroyed)
		{
			list.Add("destroyed");
		}
		if (nuked)
		{
			list.Add("nuked");
		}
		rows.Add(new ModelRow
		{
			Label = "Status, " + string.Join(", ", list.ToArray()),
			Group = "Status",
			Tag = TagStatus,
			Detail = delegate
			{
				StringBuilder stringBuilder = new StringBuilder();
				if (destroyed)
				{
					stringBuilder.Append("This country is destroyed. Its entire population is dead or turned. ");
				}
				if (nuked)
				{
					stringBuilder.Append("It has been hit by a nuclear strike");
					string value = Str(c, "nukedBy");
					if (!string.IsNullOrEmpty(value))
					{
						stringBuilder.Append(" from ").Append(value);
					}
					stringBuilder.Append(".");
				}
				return stringBuilder.ToString().TrimEnd();
			}
		});
	}

	public string Summary()
	{
		try
		{
			object country = Country;
			if (country == null)
			{
				return "No country selected.";
			}
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.Append(DisplayName(country));
			string text = ContinentName(country);
			if (text != null)
			{
				stringBuilder.Append(", ").Append(text);
			}
			stringBuilder.Append(". ");
			if (Num(country, "originalPopulation") <= 0)
			{
				stringBuilder.Append("No population.");
			}
			else if (IntelDenied(country))
			{
				stringBuilder.Append("No intelligence on this country.");
			}
			else
			{
				stringBuilder.Append(Pop(Num(country, "currentPopulation"))).Append(" alive, ").Append(Percent(Ratio(country, "infectedPercent")))
					.Append(" infected, ")
					.Append(Percent(Ratio(country, "deadPercent")))
					.Append(" dead.");
			}
			stringBuilder.Append(" Borders ").Append(Flag(country, "borderStatus") ? "open" : "closed").Append(".");
			if (Flag(country, "nuked"))
			{
				stringBuilder.Append(" Nuked.");
			}
			else if (Flag(country, "isDestroyed"))
			{
				stringBuilder.Append(" Destroyed.");
			}
			return stringBuilder.ToString();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			return "Country details unavailable.";
		}
	}

	private static bool IntelDenied(object c)
	{
		return !WindowlessCountryScanner.Known(c) || !WindowlessCountryScanner.SeesOpponent(c);
	}

	private static string DisplayName(object c)
	{
		try
		{
			string text = WindowlessCountryScanner.NameOf(c);
			if (string.IsNullOrEmpty(text))
			{
				return "This country";
			}
			string text2 = AccessibilityMgr.LocaliseGameKey(text);
			return string.IsNullOrEmpty(text2) ? text : text2;
		}
		catch
		{
			return "This country";
		}
	}

	private static string ContinentName(object c)
	{
		string text = WindowlessCountryScanner.ContinentOf(c);
		return (text == "Other" || text == DisplayName(c)) ? null : text;
	}

	private static string SizeWord(object c)
	{
		try
		{
			object obj = Get(c, "countrySize");
			if (obj == null)
			{
				return null;
			}
			string text = obj.ToString();
			if (string.IsNullOrEmpty(text))
			{
				return null;
			}
			if (text.StartsWith("GC_", StringComparison.OrdinalIgnoreCase))
			{
				text = text.Substring(3);
			}
			return text.ToLowerInvariant();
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

	private static void AppendDestinations(StringBuilder sb, object c, string listField, string lead)
	{
		try
		{
			if (!(Get(c, listField) is IEnumerable enumerable))
			{
				return;
			}
			List<string> list = new List<string>();
			foreach (object item in enumerable)
			{
				if (item == null)
				{
					continue;
				}
				object obj = item.GetType().GetField("destination", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(item) ?? item.GetType().GetProperty("destination", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(item, null);
				if (obj != null)
				{
					string text = DisplayName(obj);
					if (!string.IsNullOrEmpty(text) && text != "This country" && !list.Contains(text))
					{
						list.Add(text);
					}
					if (list.Count >= 4)
					{
						break;
					}
				}
			}
			if (list.Count != 0)
			{
				sb.Append(" ").Append(lead).Append(" ")
					.Append(JoinWithAnd(list))
					.Append(".");
			}
		}
		catch
		{
		}
	}

	private static string JoinWithAnd(List<string> items)
	{
		if (items == null || items.Count == 0)
		{
			return string.Empty;
		}
		if (items.Count == 1)
		{
			return items[0];
		}
		List<string> range = items.GetRange(0, items.Count - 1);
		return string.Join(", ", range.ToArray()) + " and " + items[items.Count - 1];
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
		if (v >= 10f)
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

	private static int CountOf(object o, string member)
	{
		try
		{
			return (Get(o, member) as ICollection)?.Count ?? 0;
		}
		catch
		{
			return 0;
		}
	}
}
