using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Accessibility;
using PlagueIncAccess.Windowless;

namespace PlagueIncAccess.Plugin;

/// <summary>
/// The game redraws its population icons for some modes: in Fake News the "dead" are the
/// informed and the "healthy" are the unaware, and a scenario can put its own name on the
/// zombie counter. These say what the icons show.
/// </summary>
public static class PopWords
{
	public static bool FakeNews => ReflCache.ReadMember(WindowlessCountryScanner.PlayerDisease(), "diseaseType")?.ToString() == "FAKE_NEWS";

	/// <summary>The scenario's own name for the zombie counter, or null.</summary>
	public static string ExtraName
	{
		get
		{
			try
			{
				string key = ReflCache.ReadMember(WindowlessCountryScanner.PlayerDisease(), "scenExtraPopName") as string;
				if (string.IsNullOrEmpty(key))
				{
					return null;
				}
				string text = AccessibilityMgr.LocaliseGameKey(key);
				return string.IsNullOrEmpty(text) ? key : text;
			}
			catch
			{
				return null;
			}
		}
	}

	private static string Kind()
	{
		return (ReflCache.ReadMember(WindowlessCountryScanner.PlayerDisease(), "diseaseType")?.ToString() == "VAMPIRE") ? "vampires" : null;
	}

	public static string Adjust(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return text;
		}
		if (FakeNews)
		{
			text = Swap(text, "Nobody has died here", "Nobody has learned the truth here");
			text = Swap(text, "(has|have) died", "$1 learned the truth");
			text = Swap(text, "still alive", "still not informed");
			text = Swap(text, "alive", "not informed");
			text = Swap(text, "uninfected", "undeceived");
			text = Swap(text, "infected", "deceived");
			text = Swap(text, "infection", "deception");
			text = Swap(text, "dead|deaths", "informed");
			text = Swap(text, "healthy", "unaware");
		}
		foreach (KeyValuePair<string, string> term in Terms())
		{
			if (term.Key != "dna")
			{
				text = Swap(text, term.Key, term.Value.Replace("$", "$$"));
			}
		}
		string extra = ExtraName ?? Kind();
		if (extra != null)
		{
			text = Swap(text, "zombies", extra.Replace("$", "$$"));
		}
		text = Regex.Replace(text, @"(?<![\d.,])1 (zombie|vampire)s\b", "1 $1");
		return text;
	}

	// What the mod says, against the game's own key for it. A scenario may give the key another
	// text: sin for DNA, The Ritual for the cure.
	private static readonly string[,] TermKeys = new string[,]
	{
		{ "cure progress", "Cure Progress" },
		{ "cure", "Cure" },
		{ "infected", "Infected" },
		{ "dead", "Dead" },
		{ "infectivity|infectiousness", "Infectivity" },
		{ "severity", "Severity" },
		{ "lethality", "Lethality" },
		{ "dna", "DNA" }
	};

	private static List<KeyValuePair<string, string>> s_terms = new List<KeyValuePair<string, string>>();

	private static string s_termsFor;

	private static List<KeyValuePair<string, string>> Terms()
	{
		string state = GameRef.Static("CLocalisationManager", "ActiveLocalisationIteration") + "/" + GameRef.Static("CLocalisationManager", "ActiveLanguage") + "/" + (WindowlessCountryScanner.PlayerDisease() == null) + WindowlessCountryScanner.IsCureGame();
		if (state != s_termsFor)
		{
			s_termsFor = state;
			s_terms = new List<KeyValuePair<string, string>>();
			for (int i = 0; i < TermKeys.GetLength(0); i++)
			{
				string text = Renamed(TermKeys[i, 1]);
				if (text != null)
				{
					s_terms.Add(new KeyValuePair<string, string>(TermKeys[i, 0], text));
				}
			}
		}
		return s_terms;
	}

	/// <summary>What this scenario calls one of the game's own terms, or null when it keeps the usual name.</summary>
	public static string Renamed(string key)
	{
		if (WindowlessCountryScanner.PlayerDisease() == null || WindowlessCountryScanner.IsCureGame() || GameRef.Static("CLocalisationManager", "ActiveLanguage") as string != "English")
		{
			return null;
		}
		string text = GameRef.Clean(AccessibilityMgr.LocaliseGameKey(key))?.Trim();
		if (string.IsNullOrEmpty(text) || string.Equals(text, key, StringComparison.OrdinalIgnoreCase) || string.Equals(text + "s", key, StringComparison.OrdinalIgnoreCase) || string.Equals(text, key + "s", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		if (text.StartsWith("The "))
		{
			text = text.Substring(4);
		}
		return (text == text.ToUpperInvariant() && text.Length > 4) ? text[0] + text.Substring(1).ToLowerInvariant() : text;
	}

	/// <summary>Cure mode spends resources, and a scenario may have its own name for the points.</summary>
	public static string NamePoints(string text)
	{
		if (text == null || !text.Contains("DNA"))
		{
			return text;
		}
		string points = WindowlessCountryScanner.IsCureGame() ? "resources" : Points;
		return (points == "DNA") ? text : Regex.Replace(text, "(?<=\\d )DNA\\b|(?<=[Nn]ot enough )DNA\\b|\\bDNA(?= (left|available|spent|needed|points)|, [\\d])", points.Replace("$", "$$"));
	}

	/// <summary>The name of the points you spend, in this scenario.</summary>
	public static string Points
	{
		get
		{
			foreach (KeyValuePair<string, string> term in Terms())
			{
				if (term.Key == "dna")
				{
					return term.Value;
				}
			}
			return "DNA";
		}
	}

	private static string Swap(string text, string word, string with)
	{
		return Regex.Replace(text, "\\b(?:" + word + ")\\b", delegate(Match m)
		{
			string result = m.Result(with);
			if (char.IsUpper(m.Value[0]))
			{
				return char.ToUpperInvariant(result[0]) + result.Substring(1);
			}
			return (result == result.ToUpperInvariant()) ? result : result.ToLowerInvariant();
		}, RegexOptions.IgnoreCase);
	}
}
